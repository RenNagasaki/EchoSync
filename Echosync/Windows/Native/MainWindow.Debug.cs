#if DEBUG
using System.Numerics;
using Echosync.Core.Debugging;
using Echosync.Core.Sync;
using Echotools.UI.Nodes;
using KamiToolKit.UI.Nodes.Layout;

using static Echosync.Windows.Native.NativeNodes;

namespace Echosync.Windows.Native;

// Debug builds only. Plain English on purpose: the fake member section is exempt from localization.
public sealed partial class MainWindow
{
    private readonly IFakeMember _fakeMember;
    private LiveText? _fakeStatus;

    partial void BuildDebugSection(ScrollingListNode list)
    {
        var w = _contentWidth;
        list.AddNode(Separator(w));
        list.AddNode(Label("Debug: fake member", w));

        var buttons = new HorizontalListNode { Size = new Vector2(w, RowHeight), ItemSpacing = 6 };
        buttons.AddNode(Button("Start", StartFakeMember));
        buttons.AddNode(Button("Ready", () => _fakeMember.Ready()));
        buttons.AddNode(Button("Continue", () => _fakeMember.Continue()));
        buttons.AddNode(Button("Drop", _fakeMember.Drop));
        buttons.AddNode(Button("Leave", _fakeMember.Leave));
        list.AddNode(buttons);

        _fakeStatus = AddLive(list, w, wrap: true);
    }

    partial void RefreshDebugSection(ref bool relayout)
    {
        if (_fakeStatus != null)
            relayout |= _fakeStatus.Set(_fakeMember.StatusText);
    }

    private void StartFakeMember()
    {
        var stored = _configuration;
        _fakeMember.Start(new ChannelOptions(
            stored.SyncServer, stored.SyncChannel, stored.SyncPassword, stored.DisplayName, stored.CutsceneSkip));
    }
}
#endif
