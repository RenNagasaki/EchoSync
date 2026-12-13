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

        if (!output.HasMessageFor(member, typeof(GroupStateMessage))
            && ComputeGroups().FirstOrDefault(g => g.Members.Contains(member)) is { } group)
        {
            var view = View(group);
            output.Send(member, GroupStateFor(view, member));
        }

        if (member is { Released: true, Position: { } position })
            output.Send(member, new ReleaseMessage(position.LineIndex, position.Kind));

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
                    var position = new LinePosition(line.LineIndex, line.Kind, line.TextHash);
                    if (member.Position == position)
                        break;
                    member.Position = position;
                    member.Ready = false;
                    member.Released = false;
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

    private void HandleReady(SyncMember member, ReadyMessage ready, OutputBuffer output)
    {
        var matches = member.Position is { } position && position.LineIndex == ready.LineIndex && position.Kind == ready.Kind;
        if (member.Released && matches)
            return;

        if (ready.Kind == LineKind.Skip && Settings.CutsceneSkip == CutsceneSkipMode.Free)
        {
            output.Send(member, new ReleaseMessage(ready.LineIndex, ready.Kind));
            if (matches)
            {
                member.Ready = false;
                member.Released = true;
            }
            return;
        }

        if (matches)
            member.Ready = true;
    }

    private void HandleContinue(SyncMember member, ContinueWithoutWaitingMessage message, OutputBuffer output)
    {
        var matches = member.Position is { } position && position.LineIndex == message.LineIndex && position.Kind == message.Kind;
        if (member.Released && matches)
            return;

        if (!matches || !member.Ready)
        {
            output.Send(member, new ErrorMessage(ErrorCode.NotReady, "Continue without waiting needs a ready member on this line."));
            return;
        }

        var group = ComputeGroups().FirstOrDefault(g => g.Members.Contains(member));
        if (group is null)
            return;

        foreach (var groupMember in group.Members.Where(m => m.Ready))
            Release(groupMember, output);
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

    private void SendMembers(OutputBuffer output)
    {
        var message = new MembersMessage(members.ConvertAll(m => new MemberInfo(m.Id, m.DisplayName, m.Connected)));
        foreach (var member in members)
            output.Send(member, message);
    }

    private List<SyncGroup> ComputeGroups()
    {
        var participants = members.Where(m => m is { Dialogue: not null, Position: not null, Released: false }).ToList();

        var singleLanguage = participants
            .Where(m => m.Position!.Value.Kind != LineKind.Skip)
            .GroupBy(m => BaseKey(m))
            .ToDictionary(g => g.Key, g => g.Select(m => m.Dialogue!.Language).Distinct(StringComparer.Ordinal).Count() == 1);

        var groups = new List<SyncGroup>();
        var byKey = new Dictionary<GroupKey, SyncGroup>();
        foreach (var member in participants)
        {
            var key = member.Position!.Value.Kind == LineKind.Skip
                ? new GroupKey(AreaOf(member), null, member.Dialogue!.EventKey, LineKind.Skip, null, null)
                : BaseKey(member) is var baseKey && singleLanguage[baseKey]
                    ? baseKey with { TextHash = member.Position.Value.TextHash }
                    : baseKey;

            if (!byKey.TryGetValue(key, out var group))
            {
                group = new SyncGroup(key, []);
                byKey.Add(key, group);
                groups.Add(group);
            }
            group.Members.Add(member);
        }
        return groups;
    }

    private static GroupKey BaseKey(SyncMember member)
    {
        var position = member.Position!.Value;
        return new GroupKey(AreaOf(member), member.Dialogue!.NpcKey, member.Dialogue.EventKey, position.Kind, position.LineIndex, null);
    }

    // A member without a location cannot be shown to share world/territory/instance with anyone.
    private static AreaKey AreaOf(SyncMember member) => member.Location is { } location
        ? new AreaKey(location.WorldId, location.TerritoryId, location.InstanceId, null)
        : new AreaKey(0, 0, 0, member.Id);

    private Dictionary<GroupKey, GroupView> Snapshot() => ComputeGroups().ToDictionary(g => g.Key, View);

    private void EmitChangedGroupStates(Dictionary<GroupKey, GroupView> before, OutputBuffer output)
    {
        foreach (var group in ComputeGroups())
        {
            var view = View(group);
            if (before.TryGetValue(group.Key, out var old) && old.SameAs(view))
                continue;
            foreach (var member in group.Members)
                output.Send(member, GroupStateFor(view, member));
        }
    }

    private static GroupView View(SyncGroup group)
    {
        var memberViews = group.Members.ConvertAll(m =>
            new MemberView(m.Id, m.DisplayName, m.Ready, m.Connected, m.Position!.Value.LineIndex));
        var holder = group.Members.Count == 1 ? group.Members[0] : null;
        return new GroupView(group.Key, memberViews, holder?.HoldUntil?.ToUnixTimeMilliseconds(), holder?.HoldNearbyCount ?? 0);
    }

    private static GroupStateMessage GroupStateFor(GroupView view, SyncMember recipient) => new(
        recipient.Position!.Value.LineIndex,
        view.Key.Kind,
        view.Members.ConvertAll(m => new GroupMemberInfo(m.MemberId, m.DisplayName, m.Ready, m.Connected)),
        view.NearbyCount,
        view.HoldUntil);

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

    private readonly record struct GroupKey(AreaKey Area, string? NpcKey, string EventKey, LineKind Kind, int? LineIndex, string? TextHash);

    private sealed record SyncGroup(GroupKey Key, List<SyncMember> Members);

    private readonly record struct MemberView(string MemberId, string DisplayName, bool Ready, bool Connected, int LineIndex);

    private sealed record GroupView(GroupKey Key, List<MemberView> Members, long? HoldUntil, int NearbyCount)
    {
        public bool SameAs(GroupView other) =>
            HoldUntil == other.HoldUntil && NearbyCount == other.NearbyCount && Members.SequenceEqual(other.Members);
    }
}
