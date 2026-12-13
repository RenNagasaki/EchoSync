using Echosync.Data.Protocol;

namespace Echosync.Server.Hosting;

public sealed class MemberMessageEventArgs(string channel, string memberId, ProtocolMessage message) : EventArgs
{
    public string Channel { get; } = channel;
    public string MemberId { get; } = memberId;
    public ProtocolMessage Message { get; } = message;
}

public sealed class MemberGoneEventArgs(string channel, string memberId) : EventArgs
{
    public string Channel { get; } = channel;
    public string MemberId { get; } = memberId;
}

public interface IMemberActivityFeed
{
    event EventHandler<MemberMessageEventArgs>? MessageHandled;

    event EventHandler<MemberGoneEventArgs>? MemberGone;

    void PublishMessage(string channel, string memberId, ProtocolMessage message);

    void PublishGone(string channel, string memberId);
}

public sealed class MemberActivityFeed : IMemberActivityFeed
{
    public event EventHandler<MemberMessageEventArgs>? MessageHandled;

    public event EventHandler<MemberGoneEventArgs>? MemberGone;

    public void PublishMessage(string channel, string memberId, ProtocolMessage message) =>
        MessageHandled?.Invoke(this, new MemberMessageEventArgs(channel, memberId, message));

    public void PublishGone(string channel, string memberId) =>
        MemberGone?.Invoke(this, new MemberGoneEventArgs(channel, memberId));
}
