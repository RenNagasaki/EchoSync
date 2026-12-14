using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Echosync.Core.Localization;
using Echosync.DataClasses;
using Echotools.Logging.DataClasses;
using Echotools.Logging.Enums;
using Echotools.Logging.Services;
using Echotools.UI.Nodes;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives.NativeAddon;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.ComponentNode;
using KamiToolKit.UI.Nodes.Layout;

namespace Echosync.Windows.Native;

// Tab bar, filter checkboxes and filter inputs are built once per open and never rebuilt;
// only the data rows below them are (a disposed focused input crashes the game).
public sealed unsafe class LogWindow : NativeAddon
{
    private const int MaxRows = 200;
    private const float ColTimestamp = 85f;
    private const float ColMethod = 120f;
    private const float ColId = 40f;
    private const float ColSpacing = 4f;
    private const float TabHeight = 32f;
    private const float RowHeight = 28f;

    private static readonly TextSource[] Sources = [TextSource.None, TextSource.Sync];

    private readonly Configuration _configuration;
    private readonly ILogService _log;
    private readonly bool[] _dirty = new bool[Sources.Length];

    private ScrollingListNode? _rows;
    private CheckboxNode? _debugCheck;
    private CheckboxNode? _errorCheck;
    private CheckboxNode? _id0Check;
    private CheckboxNode? _jumpCheck;
    private float _contentWidth;
    private int _activeTab;

    private string _filterMethod = "";
    private string _filterMessage = "";
    private string _filterId = "";

    [SetsRequiredMembers]
    public LogWindow(Configuration configuration, ILogService log)
    {
        InternalName = "EchosyncLog";
        Title = $"Echosync {Plugin.PluginVersion}";
        Size = new Vector2(720, 520);
        RespectCloseAll = false;

        _configuration = configuration;
        _log = log;
        _log.LogUpdated += OnLogUpdated;
    }

    private float ColMessage => _contentWidth - ColTimestamp - ColMethod - ColId - 3 * ColSpacing - 20;

    public override void Dispose()
    {
        _log.LogUpdated -= OnLogUpdated;
        base.Dispose();
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        try
        {
            var pos = ContentStartPosition;
            var size = ContentSize;
            var w = size.X;
            _contentWidth = w;

            var tabBar = new TabBarNode { Size = new Vector2(w, TabHeight), Position = pos };
            tabBar.AddTab(Loc.S("General"), () => ShowTab(0));
            tabBar.AddTab(Loc.S("Sync"), () => ShowTab(1));
            AddNode(tabBar);

            var y = pos.Y + TabHeight + 2;
            var half = (w - ColSpacing) / 2;
            _debugCheck = Check(Loc.S("Show debug logs"), half, v => UpdateConfig(c => c.ShowDebugLog = v));
            _errorCheck = Check(Loc.S("Show error logs"), half, v => UpdateConfig(c => c.ShowErrorLog = v));
            _id0Check = Check(Loc.S("Show ID 0 entries"), half, v => UpdateConfig(c => c.ShowId0 = v));
            _jumpCheck = Check(Loc.S("Always jump to bottom"), half, v => UpdateConfig(c => c.JumpToBottom = v));
            Place(_debugCheck, pos.X, y);
            Place(_errorCheck, pos.X + half + ColSpacing, y);
            y += 26;
            Place(_id0Check, pos.X, y);
            Place(_jumpCheck, pos.X + half + ColSpacing, y);
            y += 28;

            var headers = new HorizontalListNode { Size = new Vector2(w, 20), Position = new Vector2(pos.X, y), ItemSpacing = ColSpacing };
            headers.AddNode(Label(Loc.S("Timestamp"), ColTimestamp));
            headers.AddNode(Label(Loc.S("Method"), ColMethod));
            headers.AddNode(Label(Loc.S("Message"), ColMessage));
            headers.AddNode(Label(Loc.S("ID"), ColId));
            AddNode(headers);
            y += 22;

            var filters = new HorizontalListNode { Size = new Vector2(w, RowHeight), Position = new Vector2(pos.X, y), ItemSpacing = ColSpacing };
            filters.AddNode(new ResNode { Size = new Vector2(ColTimestamp, RowHeight), Alpha = 0 });
            filters.AddNode(FilterInput(ColMethod, 40, _filterMethod, v => _filterMethod = v));
            filters.AddNode(FilterInput(ColMessage, 80, _filterMessage, v => _filterMessage = v));
            filters.AddNode(FilterInput(ColId, 10, _filterId, v => _filterId = v));
            AddNode(filters);
            y += RowHeight + 2;

            AddNode(new HorizontalLineNode { Size = new Vector2(w, 4), Position = new Vector2(pos.X, y) });
            y += 6;

            _rows = new ScrollingListNode
            {
                Position = new Vector2(pos.X, y),
                Size = new Vector2(w, pos.Y + size.Y - y),
                FitWidth = true,
                ItemSpacing = 2,
            };
            AddNode(_rows);

            ShowTab(_activeTab);
        }
        catch (Exception ex)
        {
            _log.Error(nameof(OnSetup), $"Failed to set up the log window: {ex}", new EchoEventId(0, TextSource.None));
        }
    }

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        try
        {
            _log.UpdateMainThreadLogs();
            if (!_dirty[_activeTab])
                return;

            _dirty[_activeTab] = false;
            RebuildRows();
        }
        catch (Exception ex)
        {
            _log.Error(nameof(OnUpdate), $"Error in the log window update: {ex}", new EchoEventId(0, TextSource.None));
        }
    }

    private LogSourceConfig ActiveConfig => _configuration.GetLogConfig(Sources[_activeTab]);

    private void ShowTab(int index)
    {
        _activeTab = index;
        var config = ActiveConfig;
        _debugCheck?.SetValueSilent(config.ShowDebugLog);
        _errorCheck?.SetValueSilent(config.ShowErrorLog);
        _id0Check?.SetValueSilent(config.ShowId0);
        _jumpCheck?.SetValueSilent(config.JumpToBottom);
        _dirty[index] = true;
    }

    private void UpdateConfig(Action<LogSourceConfig> change)
    {
        change(ActiveConfig);
        _configuration.Save();
        _dirty[_activeTab] = true;
    }

    private void OnLogUpdated(TextSource source)
    {
        for (var i = 0; i < Sources.Length; i++)
        {
            if (Sources[i] == source)
                _dirty[i] = true;
        }
    }

    private void RebuildRows()
    {
        if (_rows == null)
            return;

        var config = ActiveConfig;
        IEnumerable<LogMessage> filtered = _log.GetLogsForSource(Sources[_activeTab]);
        if (!config.ShowDebugLog) filtered = filtered.Where(log => log.Type != LogType.Debug);
        if (!config.ShowErrorLog) filtered = filtered.Where(log => log.Type != LogType.Error);
        if (!config.ShowId0) filtered = filtered.Where(log => log.EventId.Id != 0);
        if (!string.IsNullOrEmpty(_filterMethod))
            filtered = filtered.Where(log => log.Method.Contains(_filterMethod, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(_filterMessage))
            filtered = filtered.Where(log => log.Message.Contains(_filterMessage, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(_filterId))
            filtered = filtered.Where(log => log.EventId.Id.ToString().Contains(_filterId));

        var list = filtered.OrderBy(log => log.TimeStamp).ToList();
        var toShow = list.Count > MaxRows ? list.Skip(list.Count - MaxRows).ToList() : list;

        _rows.Clear();
        foreach (var log in toShow)
            _rows.AddNode(Row(log));
        if (toShow.Count == 0)
            _rows.AddNode(Label(Loc.S("No log entries."), _contentWidth));

        _rows.RecalculateLayout();
        if (config.JumpToBottom)
            _rows.ScrollPosition = int.MaxValue;
    }

    private HorizontalListNode Row(LogMessage log)
    {
        var hasColor = log.Color != Vector4.Zero;

        var method = RowLabel(log.Method, ColMethod, hasColor, log.Color, wrap: true);
        var message = RowLabel(log.Message, ColMessage, hasColor, log.Color, wrap: true);
        var rowHeight = Math.Max(16f, Math.Max(method.GetTextDrawSize(false).Y, message.GetTextDrawSize(false).Y) + 2);
        method.Size = new Vector2(ColMethod, rowHeight);
        message.Size = new Vector2(ColMessage, rowHeight);

        var row = new HorizontalListNode { Size = new Vector2(_contentWidth, rowHeight), ItemSpacing = ColSpacing };
        var timestamp = RowLabel(log.TimeStamp.ToString("HH:mm:ss"), ColTimestamp, hasColor, log.Color, wrap: false);
        timestamp.Size = new Vector2(ColTimestamp, rowHeight);
        row.AddNode(timestamp);
        row.AddNode(method);
        row.AddNode(message);
        var id = RowLabel(log.EventId.Id.ToString(), ColId, hasColor, log.Color, wrap: false);
        id.Size = new Vector2(ColId, rowHeight);
        row.AddNode(id);
        return row;
    }

    private static TextNode RowLabel(string text, float width, bool hasColor, Vector4 color, bool wrap)
    {
        var node = Label(text, width);
        node.FontSize = 11;
        if (wrap)
        {
            node.AddTextFlags(TextFlags.WordWrap, TextFlags.MultiLine);
            node.Size = new Vector2(width, 14);
        }
        if (hasColor)
            node.TextColor = color;
        return node;
    }

    private void Place(CheckboxNode node, float x, float y)
    {
        node.Position = new Vector2(x, y);
        AddNode(node);
    }

    private TextInputNode FilterInput(float width, int maxCharacters, string initial, Action<string> onComplete)
    {
        var node = new TextInputNode
        {
            Size = new Vector2(width, RowHeight),
            MaxCharacters = maxCharacters,
            PlaceholderString = Loc.S("Filter"),
            String = initial,
        };
        node.OnInputComplete = s =>
        {
            onComplete(s.ToString());
            _dirty[_activeTab] = true;
        };
        return node;
    }

    private static CheckboxNode Check(string label, float width, Action<bool> onChange) => new()
    {
        Size = new Vector2(width, 24),
        String = label,
        OnChecked = onChange,
    };

    private static TextNode Label(string text, float width) => new()
    {
        Size = new Vector2(width, 18),
        String = text,
        FontType = FontType.Axis,
        FontSize = 12,
    };
}
