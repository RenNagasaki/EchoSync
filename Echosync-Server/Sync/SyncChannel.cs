using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Echosync.Data.Protocol;

namespace Echosync.Server.Sync;

internal sealed class SyncChannel(string name, ChannelSettings settings, PasswordHash passwordHash, DateTimeOffset createdAt)
{
    private readonly List<SyncMember> members = [];

    public object Gate { get; } = new();
    public string Name { get; } = name;
    public ChannelSettings Settings { get; } = settings;
    public PasswordHash PasswordHash { get; } = passwordHash;
    public bool Removed { get; private set; }
    public DateTimeOffset? NoConnectedSince { get; private set; } = createdAt;
    public IReadOnlyList<SyncMember> Members => members;

    public SyncMember AddMember(ISyncClient client, string displayName, DateTimeOffset now, OutputBuffer output)
    {
        var member = new SyncMember(this, NewMemberId(), NewResumeToken(), displayName) { Client = client };
        Apply(now, output, () =>
        {
            members.Add(member);
            output.Send(member, new JoinedMessage(Name, member.Id, member.ResumeToken, false, Settings));
            SendMembers(output);
        });
        return member;
    }

    public SyncMember? FindByResumeToken(string resumeToken)
    {
        var candidate = Encoding.UTF8.GetBytes(resumeToken);
        foreach (var member in members)
        {
            if (CryptographicOperations.FixedTimeEquals(candidate, Encoding.UTF8.GetBytes(member.ResumeToken)))
                return member;
        }
        return null;
    }

    public ISyncClient? Resume(SyncMember member, ISyncClient client, string displayName, DateTimeOffset now, OutputBuffer output)
    {
        var replaced = ReferenceEquals(member.Client, client) ? null : member.Client;
        Apply(now, output, () =>
        {
            member.Client = client;
            member.DisplayName = displayName;
            output.Send(member, new JoinedMessage(Name, member.Id, member.ResumeToken, true, Settings));
            SendMembers(output);
        });

        if (!output.HasMessageFor(member, typeof(GroupStateMessage)))
        {
            foreach (var group in ComputeGroups().Where(g => g.Recipients.Contains(member)))
                output.Send(member, GroupStateFor(View(group), member));
        }

        if (member.SkipReleased)
        {
            if (member.SkipPromptOpen)
                output.Send(member, new ReleaseMessage(member.SkipLineIndex, LineKind.Skip));
        }
        else if (member is { Released: true, Position: { } position })
        {
            output.Send(member, new ReleaseMessage(position.LineIndex, position.Kind));
        }

        return replaced;
    }

    public void Leave(SyncMember member, DateTimeOffset now, OutputBuffer output) =>
        Apply(now, output, () =>
        {
            members.Remove(member);
            member.Client = null;
            SendMembers(output);
        });

    public void Disconnect(SyncMember member, DateTimeOffset now, OutputBuffer output) =>
        Apply(now, output, () =>
        {
            member.Client = null;
            member.ClearSkipPrompt();
            SendMembers(output);
        });

    public void Handle(SyncMember member, ProtocolMessage message, DateTimeOffset now, OutputBuffer output) =>
        Apply(now, output, () =>
        {
            switch (message)
            {
                case LocationMessage location:
                    member.Location = location;
                    member.LocationAt = now;
                    break;
                case DialogueEnterMessage enter:
                    if (member.Dialogue == enter)
                        break;
                    member.Dialogue = enter;
                    member.ClearDialogueProgress();
                    break;
                case DialogueExitMessage:
                    member.Dialogue = null;
                    member.ClearDialogueProgress();
                    break;
                case LineMessage line:
                    var position = new LinePosition(line.LineIndex, line.Kind, line.TextHash, line.LineKey);
                    if (member.Position == position)
                        break;
                    member.Position = position;
                    member.Ready = false;
                    member.Released = false;
                    // The skip vote lasts while the prompt is open; only a done skip ends with the line.
                    member.SkipReleased = false;
                    break;
                case SkipPromptMessage prompt:
                    HandleSkipPrompt(member, prompt);
                    break;
                case CutsceneMessage cutscene:
                    if (member.Dialogue is not null)
                        member.InCutscene = cutscene.Active;
                    break;
                case ReadyMessage ready:
                    HandleReady(member, ready, output);
                    break;
                case ContinueWithoutWaitingMessage continueMessage:
                    HandleContinue(member, continueMessage, output);
                    break;
                default:
                    throw new ArgumentException($"Message type {message.GetType().Name} is not handled by the sync engine.", nameof(message));
            }
        });

    public void Tick(DateTimeOffset now, OutputBuffer output) => Apply(now, output, () => { });

    public bool ShouldBeRemoved(DateTimeOffset now, TimeSpan removalDelay) =>
        NoConnectedSince is { } since && now - since >= removalDelay;

    public IReadOnlyList<SyncMember> MarkRemoved()
    {
        Removed = true;
        var removed = members.ToList();
        members.Clear();
        return removed;
    }

    private void HandleSkipPrompt(SyncMember member, SkipPromptMessage prompt)
    {
        if (member.Dialogue is null || Settings.CutsceneSkip == CutsceneSkipMode.Free)
            return;

        if (prompt.Open)
            member.SkipPromptOpen = true;
        else
            member.ClearSkipPrompt();
    }

    private void HandleReady(SyncMember member, ReadyMessage ready, OutputBuffer output)
    {
        if (ready.Kind == LineKind.Skip)
        {
            HandleSkipReady(member, ready, output);
            return;
        }

        var matches = member.Position is { } position && position.LineIndex == ready.LineIndex && position.Kind == ready.Kind;
        if (member.Released && matches)
            return;

        if (matches)
            member.Ready = true;
    }

    private void HandleSkipReady(SyncMember member, ReadyMessage ready, OutputBuffer output)
    {
        if (Settings.CutsceneSkip == CutsceneSkipMode.Free || member.SkipReleased)
        {
            output.Send(member, new ReleaseMessage(ready.LineIndex, LineKind.Skip));
            return;
        }

        if (!member.SkipPromptOpen)
        {
            output.Send(member, new ErrorMessage(ErrorCode.NotReady, "Skip ready needs an open skip prompt.", LineKind.Skip));
            return;
        }

        member.SkipReady = true;
    }

    private void HandleContinue(SyncMember member, ContinueWithoutWaitingMessage message, OutputBuffer output)
    {
        if (message.Kind == LineKind.Skip)
        {
            HandleSkipContinue(member, message, output);
            return;
        }

        var matches = member.Position is { } position && position.LineIndex == message.LineIndex && position.Kind == message.Kind;
        if (member.Released && matches)
            return;

        if (!matches || !member.Ready)
        {
            output.Send(member, new ErrorMessage(ErrorCode.NotReady, "Continue without waiting needs a ready member on this line.", message.Kind));
            return;
        }

        var group = ComputeGroups().FirstOrDefault(g => g.Key.Kind != LineKind.Skip && g.Members.Contains(member));
        if (group is null)
            return;

        foreach (var groupMember in group.Members.Where(m => m.Ready))
            Release(groupMember, output);
    }

    private void HandleSkipContinue(SyncMember member, ContinueWithoutWaitingMessage message, OutputBuffer output)
    {
        if (member.SkipReleased)
            return;

        if (!member.SkipReady)
        {
            output.Send(member, new ErrorMessage(ErrorCode.NotReady, "Continue without waiting needs a ready skip member.", LineKind.Skip));
            return;
        }

        var group = ComputeGroups().FirstOrDefault(g => g.Key.Kind == LineKind.Skip && g.Members.Contains(member));
        if (group is null)
            return;

        foreach (var groupMember in group.Members.Where(m => m.SkipReady))
            ReleaseSkip(groupMember, output);
    }

    private void Apply(DateTimeOffset now, OutputBuffer output, Action mutate)
    {
        var before = Snapshot();
        mutate();
        Evaluate(now, output);
        EmitChangedGroupStates(before, output);
        NoConnectedSince = members.Exists(m => m.Connected) ? null : NoConnectedSince ?? now;
    }

    private void Evaluate(DateTimeOffset now, OutputBuffer output)
    {
        var held = new HashSet<SyncMember>();
        foreach (var group in ComputeGroups())
        {
            if (group.Key.Kind == LineKind.Skip)
            {
                if (group.Members.TrueForAll(m => m.SkipReady) && group.Waiting.Count == 0)
                {
                    foreach (var member in group.Members)
                        ReleaseSkip(member, output);
                }
                continue;
            }

            if (!group.Members.TrueForAll(m => m.Ready))
                continue;

            if (group.Members.Count == 1 && TryHold(group.Members[0], now))
            {
                held.Add(group.Members[0]);
                continue;
            }

            foreach (var member in group.Members)
                Release(member, output);
        }

        foreach (var member in members.Where(m => !held.Contains(m)))
        {
            member.HoldUntil = null;
            member.HoldNearbyCount = 0;
        }
    }

    private bool TryHold(SyncMember member, DateTimeOffset now)
    {
        if (member.Position is not { LineIndex: 0, Kind: LineKind.Line })
            return false;

        var nearby = CountNearbyIdleMembers(member, now);
        if (nearby == 0)
            return false;

        if (member.HoldUntil is { } holdUntil)
        {
            if (now >= holdUntil)
                return false;
        }
        else
        {
            member.HoldUntil = now + SyncConstants.StartHoldWindow;
        }

        member.HoldNearbyCount = nearby;
        return true;
    }

    private int CountNearbyIdleMembers(SyncMember requester, DateTimeOffset now)
    {
        if (requester.Location is not { } origin)
            return 0;

        const double rangeSquared = (double)SyncConstants.ProximityRangeYalms * SyncConstants.ProximityRangeYalms;
        return members.Count(m =>
            m != requester
            && (m.Dialogue is null || IsAboutToJoin(m, requester))
            && m.Location is { } location
            && location.WorldId == origin.WorldId
            && location.TerritoryId == origin.TerritoryId
            && location.InstanceId == origin.InstanceId
            && now - m.LocationAt <= SyncConstants.LocationStaleness
            && DistanceSquared(origin, location) <= rangeSquared);
    }

    private static bool IsAboutToJoin(SyncMember candidate, SyncMember requester) =>
        candidate.Position is null
        && !candidate.InCutscene
        && candidate.Dialogue is { } dialogue
        && requester.Dialogue is { } target
        && dialogue.NpcKey == target.NpcKey
        && dialogue.EventKey == target.EventKey;

    private static double DistanceSquared(LocationMessage a, LocationMessage b)
    {
        var dx = (double)a.X - b.X;
        var dy = (double)a.Y - b.Y;
        var dz = (double)a.Z - b.Z;
        return dx * dx + dy * dy + dz * dz;
    }

    private static void Release(SyncMember member, OutputBuffer output)
    {
        if (member.Position is not { } position)
            return;
        output.Send(member, new ReleaseMessage(position.LineIndex, position.Kind));
        member.Ready = false;
        member.Released = true;
        member.HoldUntil = null;
        member.HoldNearbyCount = 0;
    }

    // The skipped line counts as released, so the others never wait for it in a line group.
    private static void ReleaseSkip(SyncMember member, OutputBuffer output)
    {
        output.Send(member, new ReleaseMessage(member.SkipLineIndex, LineKind.Skip));
        member.SkipReady = false;
        member.SkipReleased = true;
        if (member.Position is not null)
        {
            member.Ready = false;
            member.Released = true;
        }
        member.HoldUntil = null;
        member.HoldNearbyCount = 0;
    }

    private void SendMembers(OutputBuffer output)
    {
        var message = new MembersMessage(members.ConvertAll(m => new MemberInfo(m.Id, m.DisplayName, m.Connected)));
        foreach (var member in members)
            output.Send(member, message);
    }

    private List<SyncGroup> ComputeGroups()
    {
        var lineParticipants = members.Where(m => m is { Dialogue: not null, Position: not null, Released: false }).ToList();

        var indexKeys = lineParticipants
            .Where(m => m.Position!.Value.LineKey is null)
            .Select(BaseKey)
            .ToHashSet();

        var mergeTargets = new Dictionary<GroupKey, GroupKey>();
        foreach (var keyGroup in lineParticipants.Where(m => m.Position!.Value.LineKey is not null).GroupBy(LineKeyGroupKey))
        {
            var indexes = keyGroup.Select(m => m.Position!.Value.LineIndex).Distinct().ToList();
            var target = keyGroup.Key with { LineIndex = indexes[0], LineKey = null };
            if (indexes.Count == 1 && indexKeys.Contains(target))
                mergeTargets.Add(keyGroup.Key, target);
        }

        GroupKey? IndexGroupOf(SyncMember member) => member.Position!.Value.LineKey is null
            ? BaseKey(member)
            : mergeTargets.TryGetValue(LineKeyGroupKey(member), out var target) ? target : null;

        var languagesByIndexGroup = new Dictionary<GroupKey, HashSet<string>>();
        foreach (var member in lineParticipants)
        {
            if (IndexGroupOf(member) is not { } indexKey)
                continue;
            if (!languagesByIndexGroup.TryGetValue(indexKey, out var languages))
                languagesByIndexGroup.Add(indexKey, languages = new HashSet<string>(StringComparer.Ordinal));
            languages.Add(member.Dialogue!.Language);
        }

        var groups = new List<SyncGroup>();
        var byGroupKey = new Dictionary<GroupKey, SyncGroup>();
        void AddTo(GroupKey groupKey, SyncMember member)
        {
            if (!byGroupKey.TryGetValue(groupKey, out var group))
            {
                group = new SyncGroup(groupKey, [], []);
                byGroupKey.Add(groupKey, group);
                groups.Add(group);
            }
            group.Members.Add(member);
        }

        foreach (var member in lineParticipants)
        {
            if (IndexGroupOf(member) is { } indexKey)
                AddTo(languagesByIndexGroup[indexKey].Count == 1 ? indexKey with { TextHash = member.Position!.Value.TextHash } : indexKey, member);
            else
                AddTo(LineKeyGroupKey(member), member);
        }

        if (Settings.CutsceneSkip == CutsceneSkipMode.Synced)
        {
            foreach (var member in members.Where(m => m is { Dialogue: not null, SkipPromptOpen: true, SkipReleased: false }))
                AddTo(SkipKey(member), member);

            foreach (var group in groups.Where(g => g.Key.Kind == LineKind.Skip))
                group.Waiting.AddRange(SkipWaiting(group.Key));
        }
        return groups;
    }

    private IEnumerable<SyncMember> SkipWaiting(GroupKey skipKey) =>
        members.Where(m =>
            m is { Dialogue: not null, InCutscene: true, SkipPromptOpen: false, SkipReleased: false }
            && SkipKey(m) == skipKey);

    private static GroupKey SkipKey(SyncMember member) =>
        new(AreaOf(member), null, member.Dialogue!.EventKey, LineKind.Skip, null, null, null);

    private static GroupKey BaseKey(SyncMember member)
    {
        var position = member.Position!.Value;
        return new GroupKey(AreaOf(member), member.Dialogue!.NpcKey, member.Dialogue.EventKey, position.Kind, position.LineIndex, null, null);
    }

    private static GroupKey LineKeyGroupKey(SyncMember member)
    {
        var position = member.Position!.Value;
        return new GroupKey(AreaOf(member), member.Dialogue!.NpcKey, member.Dialogue.EventKey, position.Kind, null, null, position.LineKey);
    }

    // A member without a location cannot be shown to share world/territory/instance with anyone.
    private static AreaKey AreaOf(SyncMember member) => member.Location is { } location
        ? new AreaKey(location.WorldId, location.TerritoryId, location.InstanceId, null)
        : new AreaKey(0, 0, 0, member.Id);

    private Dictionary<GroupKey, (GroupView View, List<SyncMember> Recipients)> Snapshot() =>
        ComputeGroups().ToDictionary(g => g.Key, g => (View(g), g.Recipients.ToList()));

    private void EmitChangedGroupStates(Dictionary<GroupKey, (GroupView View, List<SyncMember> Recipients)> before, OutputBuffer output)
    {
        var after = ComputeGroups();
        foreach (var group in after)
        {
            var view = View(group);
            if (before.TryGetValue(group.Key, out var old) && old.View.SameAs(view))
                continue;
            foreach (var member in group.Recipients)
                output.Send(member, GroupStateFor(view, member));
        }

        // A member that leaves a skip vote gets one final state without itself, so its hint clears.
        foreach (var (skipKey, old) in before.Where(entry => entry.Key.Kind == LineKind.Skip))
        {
            var current = after.Find(g => g.Key == skipKey);
            foreach (var member in old.Recipients.Where(m => members.Contains(m) && current?.Recipients.Contains(m) != true))
            {
                output.Send(member, current is null
                    ? new GroupStateMessage(member.SkipLineIndex, LineKind.Skip, [], 0, null, [])
                    : GroupStateFor(View(current), member));
            }
        }
    }

    private GroupView View(SyncGroup group)
    {
        var isSkip = group.Key.Kind == LineKind.Skip;
        var memberViews = group.Members.ConvertAll(m =>
            new MemberView(m.Id, m.DisplayName, isSkip ? m.SkipReady : m.Ready, m.Connected, m.SkipLineIndex));
        var waitingViews = group.Waiting.ConvertAll(m => new WaitingView(m.Id, m.DisplayName, m.Connected));
        var holder = group.Members.Count == 1 ? group.Members[0] : null;
        return new GroupView(group.Key, memberViews, waitingViews, holder?.HoldUntil?.ToUnixTimeMilliseconds(),
            holder?.HoldNearbyCount ?? 0, isSkip ? [] : OthersOf(group));
    }

    private List<OtherParticipantInfo> OthersOf(SyncGroup group)
    {
        var groupKey = group.Key;
        return members
            .Where(m =>
                m.Dialogue is { } dialogue
                && dialogue.EventKey == groupKey.EventKey
                && dialogue.NpcKey == groupKey.NpcKey
                && AreaOf(m) == groupKey.Area
                && !group.Members.Contains(m)
                && !group.Waiting.Contains(m))
            .OrderBy(m => m.Id, StringComparer.Ordinal)
            .Select(m => new OtherParticipantInfo(m.Id, m.DisplayName, m.Connected, m.Released, m.Position?.LineIndex))
            .ToList();
    }

    private static GroupStateMessage GroupStateFor(GroupView view, SyncMember recipient) => new(
        recipient.SkipLineIndex,
        view.Key.Kind,
        [
            .. view.Members.Select(m => new GroupMemberInfo(m.MemberId, m.DisplayName, m.Ready, m.Connected)),
            .. view.Waiting.Select(m => new GroupMemberInfo(m.MemberId, m.DisplayName, false, m.Connected)),
        ],
        view.NearbyCount,
        view.HoldUntil,
        view.Others);

    private string NewMemberId()
    {
        while (true)
        {
            var id = RandomNumberGenerator.GetHexString(16, lowercase: true);
            if (!members.Exists(m => m.Id == id))
                return id;
        }
    }

    private static string NewResumeToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    private readonly record struct AreaKey(uint WorldId, uint TerritoryId, uint InstanceId, string? UnlocatedMemberId);

    private readonly record struct GroupKey(AreaKey Area, string? NpcKey, string EventKey, LineKind Kind, int? LineIndex, string? TextHash, string? LineKey);

    private sealed record SyncGroup(GroupKey Key, List<SyncMember> Members, List<SyncMember> Waiting)
    {
        public IEnumerable<SyncMember> Recipients => Members.Concat(Waiting);
    }

    private readonly record struct MemberView(string MemberId, string DisplayName, bool Ready, bool Connected, int LineIndex);

    private readonly record struct WaitingView(string MemberId, string DisplayName, bool Connected);

    private sealed record GroupView(GroupKey Key, List<MemberView> Members, List<WaitingView> Waiting, long? HoldUntil,
        int NearbyCount, List<OtherParticipantInfo> Others)
    {
        public bool SameAs(GroupView other) =>
            HoldUntil == other.HoldUntil && NearbyCount == other.NearbyCount
            && Members.SequenceEqual(other.Members) && Waiting.SequenceEqual(other.Waiting)
            && Others.SequenceEqual(other.Others);
    }
}
