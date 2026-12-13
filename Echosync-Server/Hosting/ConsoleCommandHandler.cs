using System.Globalization;
using Echosync.Server.Bot;
using Echosync.Server.Sync;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Echosync.Server.Hosting;

public interface IConsoleCommandHandler
{
    void Execute(string commandLine);
}

public sealed class ConsoleCommandHandler(
    ISyncEngine engine,
    IBotManager bots,
    IHostApplicationLifetime lifetime,
    ILogger<ConsoleCommandHandler> logger) : IConsoleCommandHandler
{
    public const int DefaultBotDelayMs = 500;
    private const string Usage = "Commands: bot <channel> <password> [delayMs] | botoff | channels | quit";

    public void Execute(string commandLine)
    {
        ArgumentNullException.ThrowIfNull(commandLine);
        var parts = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return;

        var command = parts[0].ToLowerInvariant();
        switch (command)
        {
            case "bot" when parts.Length >= 3:
                StartBot(parts);
                break;
            case "botoff":
                if (bots.Stop())
                    logger.LogInformation("Bot removed");
                else
                    logger.LogInformation("No active bot");
                break;
            case "channels":
                ListChannels();
                break;
            case "quit":
                logger.LogInformation("Shutdown requested from the console");
                lifetime.StopApplication();
                break;
            default:
                logger.LogInformation(Usage);
                break;
        }
    }

    private void StartBot(string[] parts)
    {
        var delayMs = DefaultBotDelayMs;
        if (parts.Length >= 4 && !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out delayMs))
        {
            logger.LogInformation(Usage);
            return;
        }

        var result = bots.Start(parts[1], parts[2], TimeSpan.FromMilliseconds(delayMs));
        if (result is null)
            logger.LogInformation("Bot joined channel {Channel} with {DelayMs} ms delay", parts[1], delayMs);
        else
            logger.LogWarning("Bot could not join channel {Channel}: {Reason}", parts[1], result);
    }

    private void ListChannels()
    {
        var channels = engine.GetChannels();
        if (channels.Count == 0)
        {
            logger.LogInformation("No channels");
            return;
        }

        foreach (var channel in channels)
        {
            logger.LogInformation("Channel {Channel}: {Connected}/{Members} connected, cutscene skip {Skip}",
                channel.Name, channel.ConnectedCount, channel.MemberCount, channel.Settings.CutsceneSkip);
        }
    }
}
