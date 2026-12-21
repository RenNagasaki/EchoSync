using Echosync.Core.Identity.Cutscene;
using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

// Clients share world, territory and instance but stand 20 yalms apart, so the server's start hold never applies.
internal sealed class IntegrationCluster : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private const float Spacing = 20f;

    private readonly List<IntegrationClient> clients = [];

    private IntegrationCluster(IntegrationServer server, string channel)
    {
        Server = server;
        Channel = channel;
    }

    public IntegrationServer Server { get; }

    public string Channel { get; }

    public static async Task<IntegrationCluster> StartAsync() =>
        new(await IntegrationServer.StartAsync(), $"it-{Guid.NewGuid():N}"[..19]);

    public IntegrationClient AddClient(
        string firstName,
        IWebSocketConnector? connector = null,
        string lastName = "Tester",
        ICutsceneRowKeyResolver? cutsceneRowKeys = null)
    {
        var location = new LocationSnapshot(73, 132, 1, clients.Count * Spacing, 0f, 0f);
        var client = new IntegrationClient(
            firstName, location, connector ?? new ClientWebSocketConnector(), lastName, cutsceneRowKeys);
        clients.Add(client);
        return client;
    }

    public async Task ConnectAllAsync(CutsceneSkipMode skip = CutsceneSkipMode.Free)
    {
        foreach (var client in clients)
        {
            client.Connect(Server.Url, Channel, skip);
            await UntilAsync(() => client.State.Status == SyncConnectionStatus.Joined, $"{client.FirstName} joined");
        }

        await UntilAsync(
            () => clients.TrueForAll(c => c.State.Members.Count == clients.Count && c.State.Members.All(m => m.Connected)),
            "every client sees all members connected");
    }

    public void EnterAll()
    {
        foreach (var client in clients)
            client.Enter();
    }

    public Task WaitForGroupAsync(params IntegrationClient[] group)
    {
        var expected = group.Select(c => c.MemberId).Order(StringComparer.Ordinal).ToList();
        return UntilAsync(
            () => Array.TrueForAll(group, c => c.OwnGroupMemberIds.SequenceEqual(expected)),
            $"a group of {string.Join(", ", group.Select(c => c.FirstName))}");
    }

    // Waits for the group, then readies every member in order and waits for each one's release.
    public async Task AdvanceTogetherAsync(params IntegrationClient[] group)
    {
        await WaitForGroupAsync(group);
        var before = group.Select(c => c.Releases.Count).ToArray();
        foreach (var client in group)
            Assert.Equal(AdvanceDecision.Hold, client.Client.RequestAdvance());
        await UntilAsync(
            () => group.Select((c, i) => c.Releases.Count == before[i] + 1).All(released => released),
            "the group's release");
    }

    public async Task AdvanceAloneAsync(IntegrationClient client)
    {
        await WaitForGroupAsync(client);
        var before = client.Releases.Count;
        Assert.Equal(AdvanceDecision.Hold, client.Client.RequestAdvance());
        await UntilAsync(() => client.Releases.Count == before + 1, $"{client.FirstName}'s release");
    }

    public async Task UntilAsync(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (true)
        {
            foreach (var client in clients)
                client.Client.Pump();
            if (condition())
                return;
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"Timed out waiting for {what}.");
            await Task.Delay(5);
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients)
            client.Dispose();
        await Server.DisposeAsync();
    }
}
