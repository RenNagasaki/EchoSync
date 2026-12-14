using System.Text.RegularExpressions;
using Echosync.Core.Game;
using Echosync.Core.Localization;
using Echosync.Core.Presentation;
using Echosync.Core.Sync;
using Echosync.Core.Tests.Presentation;
using Echosync.Core.Tests.Support;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Localization;

public partial class LocCoverageTests
{
    private static readonly GameLanguage[] Translated = [GameLanguage.German, GameLanguage.French, GameLanguage.Japanese];
    private static readonly string[] ScannedProjects = ["Echosync", "Echosync.Core"];

    [GeneratedRegex(@"\bLoc\.[SF]\(\s*""((?:[^""\\]|\\.)*)""")]
    private static partial Regex LocLiteral();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex Placeholder();

    [Fact]
    public void EveryUsedAndViewKey_HasGermanFrenchJapanese_WithTheSamePlaceholders()
    {
        var literals = SourceKeys();
        var keys = literals
            .Concat(ConnectionStatusView.AllKeys)
            .Concat(MemberListView.AllKeys)
            .Concat(SyncOverlayView.AllKeys)
            .Concat(ConnectionSettingsEditor.AllKeys)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        var problems = new List<string>();
        foreach (var key in keys)
        {
            if (!Loc.All.TryGetValue(key, out var translations))
            {
                problems.Add($"missing entry: \"{key}\"");
                continue;
            }

            var expected = Placeholders(key);
            foreach (var language in Translated)
            {
                if (!translations.TryGetValue(language, out var translated) || string.IsNullOrWhiteSpace(translated))
                    problems.Add($"missing {language}: \"{key}\"");
                else if (!Placeholders(translated).SetEquals(expected))
                    problems.Add($"placeholders differ in {language}: \"{key}\" -> \"{translated}\"");
            }
        }

        Assert.True(literals.Count > 0, "no Loc.S/Loc.F literal found; the source scan is broken");
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EveryKeyAViewReturns_IsInItsAllKeys()
    {
        var problems = new List<string>();

        foreach (var model in StatusModels())
            Check(problems, nameof(ConnectionStatusView), ConnectionStatusView.AllKeys, model.Status, model.Error, model.CutsceneSkip);

        foreach (var model in MemberListModels())
        {
            foreach (var row in model.Rows)
                Check(problems, nameof(MemberListView), MemberListView.AllKeys, row.Name, row.Marker, row.ConnectionState);
            Check(problems, nameof(MemberListView), MemberListView.AllKeys, model.More);
        }

        foreach (var model in OverlayModels())
        {
            Check(problems, nameof(SyncOverlayView), SyncOverlayView.AllKeys, model.Rows.Select(r => r.Name).ToArray());
            Check(problems, nameof(SyncOverlayView), SyncOverlayView.AllKeys, model.More, model.ReadyCount, model.StartHold);
            Check(problems, nameof(SyncOverlayView), SyncOverlayView.AllKeys, model.Behind.Concat(model.Ahead).Concat(model.Elsewhere).ToArray());
            Check(problems, nameof(SyncOverlayView), SyncOverlayView.AllKeys, model.OthersLines.ToArray());
        }
        Check(problems, nameof(SyncOverlayView), SyncOverlayView.AllKeys, UiText.Key(SyncOverlayView.ContinueKey));

        foreach (var notice in EditorNotices())
            Check(problems, nameof(ConnectionSettingsEditor), ConnectionSettingsEditor.AllKeys, notice);

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    private static void Check(List<string> problems, string view, IReadOnlyList<string> allKeys, params UiText?[] texts)
    {
        foreach (var key in texts.Where(t => t is not null).SelectMany(t => t!.Keys()))
        {
            if (!allKeys.Contains(key))
                problems.Add($"{view} returned \"{key}\", which is not in its AllKeys");
        }
    }

    private static IEnumerable<ConnectionStatusModel> StatusModels()
    {
        SyncError?[] errors =
        [
            null,
            .. Enum.GetValues<ErrorCode>().Select(code => new SyncError(code, null, "raw")),
            .. Enum.GetValues<DisconnectReason>().Select(reason => new SyncError(null, reason, "raw")),
        ];
        ChannelSettings?[] settings = [null, .. Enum.GetValues<CutsceneSkipMode>().Select(mode => new ChannelSettings(mode))];

        foreach (var status in Enum.GetValues<SyncConnectionStatus>())
        foreach (var error in errors)
        foreach (var setting in settings)
            yield return ConnectionStatusView.Build(SyncClientState.Initial with
            {
                Status = status, LastError = error, Settings = setting, Channel = "chan",
            });
    }

    private static IEnumerable<MemberListModel> MemberListModels()
    {
        foreach (var connected in new[] { true, false })
        foreach (var name in new[] { "", "Ann" })
        {
            var members = Enumerable.Range(0, MemberListView.MaxRows + 2)
                .Select(i => new MemberInfo($"m-{i:00}", i == 0 ? name : $"N{i}", connected))
                .ToArray();
            yield return MemberListView.Build(SyncClientState.Initial with { MemberId = "m-00", Members = members });
        }
    }

    private static IEnumerable<SyncOverlayModel> OverlayModels()
    {
        var clock = new TestClock();
        var view = new SyncOverlayView(clock);
        OtherParticipantInfo[] others =
        [
            new("o-1", "", true, false),
            new("o-2", "Ahead", true, true, 2),
            new("o-3", "Same", false, false, 2),
        ];

        foreach (var kind in Enum.GetValues<LineKind>())
        foreach (var status in Enum.GetValues<SyncConnectionStatus>())
        foreach (var holding in new[] { true, false })
        foreach (var memberState in Enum.GetValues<OverlayMemberState>())
        {
            var members = Enumerable.Range(0, SyncOverlayView.MaxRows + 1)
                .Select(i => new GroupMemberInfo(
                    $"m-{i}",
                    i == 1 ? "" : $"N{i}",
                    memberState == OverlayMemberState.Ready,
                    memberState != OverlayMemberState.Disconnected))
                .ToList();
            var group = new GroupSummary(1, members.Count, clock.GetUtcNow().AddSeconds(3), members, 2, others);
            yield return view.Build(SyncClientState.Initial with
            {
                Status = status, MemberId = "m-0", OwnGroup = group, Holding = holding, CurrentPosition = new LinePosition(2, kind),
            });
        }
    }

    private static IEnumerable<UiText?> EditorNotices()
    {
        var stored = new ConnectionSettings("wss://sync.example.org", "chan", "pass", "Ann", CutsceneSkipMode.Free);
        Action<ConnectionSettingsEditor>[] edits =
        [
            e => e.SetChannel("bad channel"),
            e => e.SetPassword(""),
            e => e.SetCutsceneSkip(CutsceneSkipMode.Synced),
            e => e.SetDisplayName("Bob"),
        ];

        foreach (var status in Enum.GetValues<SyncConnectionStatus>())
        foreach (var edit in edits)
        {
            var client = new RecordingSyncClient { State = SyncClientState.Initial with { Status = status } };
            var editor = new ConnectionSettingsEditor(new InMemorySettingsStore(stored), client);
            edit(editor);
            editor.Connect();
            yield return editor.Notice;
            editor.Apply();
            yield return editor.Notice;
        }
    }

    private static List<string> SourceKeys()
    {
        var root = RepositoryRoot();
        return ScannedProjects
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(root, project), "*.cs", SearchOption.AllDirectories))
            .Where(path => !IsBuildOutput(Path.GetRelativePath(root, path)))
            .SelectMany(path => LocLiteral().Matches(File.ReadAllText(path)).Select(match => Regex.Unescape(match.Groups[1].Value)))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static bool IsBuildOutput(string relativePath) =>
        relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj");

    private static HashSet<string> Placeholders(string text) =>
        Placeholder().Matches(text).Select(match => match.Value).ToHashSet(StringComparer.Ordinal);

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Echosync.sln")))
                return directory.FullName;
        }
        throw new InvalidOperationException("Echosync.sln not found above " + AppContext.BaseDirectory);
    }
}
