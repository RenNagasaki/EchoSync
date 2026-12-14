using System;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using Echosync.Core;
using Echosync.Core.Identity;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using Lumina.Text.ReadOnly;

namespace Echosync.Game;

// Handler types, row ids and sheet paths below are not verified in game yet (M4 check list in CLAUDE.md).
public sealed class LineCandidateSource : ILineCandidateSource
{
    public const ushort QuestHandlerType = 0x0001;
    public const ushort DefaultTalkHandlerType = 0x0009;
    public const ushort CustomTalkHandlerType = 0x000B;

    public const string QuestSheetRoot = "quest";
    public const string CustomTalkSheetRoot = "custom";
    public const string DefaultTalkSheetName = "DefaultTalk";

    // quest/<dir>/<Quest.Id>: dir = (quest row id - QuestRowIdBase) / SheetDirectorySize, three digits.
    public const uint QuestRowIdBase = 0x10000;

    // custom/<dir>/<CustomTalk.Name>: dir = (CustomTalk row id & EventEntryMask) / SheetDirectorySize, three digits.
    // DefaultTalk row id = event id & EventEntryMask.
    public const uint EventEntryMask = 0xFFFF;
    public const uint SheetDirectorySize = 100;

    // Script text sheets: column 0 = text key, column 1 = text.
    public const int ScriptSheetTextColumn = 1;

    public const int MaxCachedEvents = 256;

    private readonly IDataManager _dataManager;
    private readonly ISeStringEvaluator _evaluator;
    private readonly ICoreLog _log;
    private readonly Dictionary<string, IReadOnlyList<LineCandidate>> _cache = new(StringComparer.Ordinal);

    public LineCandidateSource(IDataManager dataManager, ISeStringEvaluator evaluator, ICoreLog log)
    {
        _dataManager = dataManager;
        _evaluator = evaluator;
        _log = log;
    }

    public IReadOnlyList<LineCandidate> GetCandidates(DialogueContext dialogue)
    {
        // Rows are evaluated for the local character (name, gender), so a character switch needs its own entry.
        var cacheKey = $"{dialogue.EventKey}|{dialogue.Character.Full}";
        if (_cache.TryGetValue(cacheKey, out var cached))
            return cached;

        var candidates = Load(dialogue.EventId);
        if (_cache.Count >= MaxCachedEvents)
            _cache.Clear();
        _cache[cacheKey] = candidates;
        return candidates;
    }

    public static string QuestSheetName(uint questRowId, string questId) =>
        $"{QuestSheetRoot}/{Directory(questRowId - QuestRowIdBase)}/{questId}";

    public static string CustomTalkSheetName(uint customTalkRowId, string name) =>
        $"{CustomTalkSheetRoot}/{Directory(customTalkRowId & EventEntryMask)}/{name}";

    private static string Directory(uint entry) => (entry / SheetDirectorySize).ToString("D3");

    private IReadOnlyList<LineCandidate> Load(uint eventId)
    {
        if (eventId == 0)
            return [];

        var handlerType = (ushort)(eventId >> 16);
        try
        {
            IReadOnlyList<LineCandidate> candidates = handlerType switch
            {
                QuestHandlerType => LoadQuest(eventId),
                CustomTalkHandlerType => LoadCustomTalk(eventId),
                DefaultTalkHandlerType => LoadDefaultTalk(eventId & EventEntryMask),
                _ => [],
            };
            _log.Debug(nameof(Load), $"event {eventId:X8} handler {handlerType:X4}: {candidates.Count} candidates");
            return candidates;
        }
        catch (Exception ex)
        {
            _log.Error(nameof(Load), $"loading candidates of event {eventId:X8} failed: {ex.Message}");
            return [];
        }
    }

    private IReadOnlyList<LineCandidate> LoadQuest(uint questRowId)
    {
        var quest = _dataManager.GetExcelSheet<Quest>().GetRowOrDefault(questRowId);
        var questId = quest?.Id.ExtractText();
        if (string.IsNullOrEmpty(questId))
        {
            _log.Info(nameof(LoadQuest), $"quest row {questRowId} not found");
            return [];
        }

        return LoadScriptSheet(QuestSheetName(questRowId, questId));
    }

    private IReadOnlyList<LineCandidate> LoadCustomTalk(uint customTalkRowId)
    {
        var customTalk = _dataManager.GetExcelSheet<CustomTalk>().GetRowOrDefault(customTalkRowId);
        var name = customTalk?.Name.ExtractText();
        if (string.IsNullOrEmpty(name))
        {
            _log.Info(nameof(LoadCustomTalk), $"CustomTalk row {customTalkRowId} has no script sheet");
            return [];
        }

        return LoadScriptSheet(CustomTalkSheetName(customTalkRowId, name));
    }

    private IReadOnlyList<LineCandidate> LoadScriptSheet(string sheetName)
    {
        var candidates = new List<LineCandidate>();
        foreach (var row in _dataManager.GetExcelSheet<RawRow>(null, sheetName))
        {
            var text = Evaluate(row.ReadStringColumn(ScriptSheetTextColumn));
            if (text.Length > 0)
                candidates.Add(new LineCandidate($"{sheetName}/{row.RowId}", text));
        }
        return candidates;
    }

    // Every Text column is its own Talk box, so the column is part of the row key.
    private IReadOnlyList<LineCandidate> LoadDefaultTalk(uint rowId)
    {
        var row = _dataManager.GetExcelSheet<DefaultTalk>().GetRowOrDefault(rowId);
        if (row is not { } defaultTalk)
        {
            _log.Info(nameof(LoadDefaultTalk), $"DefaultTalk row {rowId} not found");
            return [];
        }

        var candidates = new List<LineCandidate>();
        for (var column = 0; column < defaultTalk.Text.Count; column++)
        {
            var text = Evaluate(defaultTalk.Text[column]);
            if (text.Length > 0)
                candidates.Add(new LineCandidate($"{DefaultTalkSheetName}/{rowId}/{column}", text));
        }
        return candidates;
    }

    private string Evaluate(ReadOnlySeString text) =>
        text.IsEmpty ? string.Empty : _evaluator.Evaluate(text).ExtractText();
}
