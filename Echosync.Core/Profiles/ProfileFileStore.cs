using System.Text.Json;
using Echosync.Core.Presentation;
using Echosync.Data.Protocol;

namespace Echosync.Core.Profiles;

// One file per character, so game instances sharing one plugin configuration never overwrite each other's profile.
public sealed class ProfileFileStore : IProfileFileStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string directory;
    private readonly ICoreLog log;

    public ProfileFileStore(string directory, ICoreLog log)
    {
        this.directory = directory;
        this.log = log;
    }

    public ConnectionProfile? Read(ulong contentId)
    {
        var path = PathOf(contentId);
        if (!File.Exists(path))
            return null;

        try
        {
            var file = JsonSerializer.Deserialize<ProfileFile>(File.ReadAllText(path), Options);
            if (file is { ServerUrl: { } server, Channel: { } channel, Password: { } password, DisplayName: { } name })
                return new ConnectionProfile(new ConnectionSettings(server, channel, password, name, file.CutsceneSkip), file.ConnectAtStart);
            log.Error(nameof(Read), $"Profile {path} misses a field; using the shared settings.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            log.Error(nameof(Read), $"Profile {path} is unreadable ({exception.Message}); using the shared settings.");
        }

        return null;
    }

    public void Write(ulong contentId, ConnectionProfile profile)
    {
        Directory.CreateDirectory(directory);
        var path = PathOf(contentId);
        var temporary = path + ".tmp";
        var settings = profile.Settings;
        var file = new ProfileFile
        {
            ServerUrl = settings.ServerUrl,
            Channel = settings.Channel,
            Password = settings.Password,
            DisplayName = settings.DisplayName,
            CutsceneSkip = settings.CutsceneSkip,
            ConnectAtStart = profile.ConnectAtStart,
        };
        File.WriteAllText(temporary, JsonSerializer.Serialize(file, Options));
        File.Move(temporary, path, overwrite: true);
    }

    private string PathOf(ulong contentId) => Path.Combine(directory, $"{contentId}.json");

    private sealed class ProfileFile
    {
        public string? ServerUrl { get; set; }
        public string? Channel { get; set; }
        public string? Password { get; set; }
        public string? DisplayName { get; set; }
        public CutsceneSkipMode CutsceneSkip { get; set; }
        public bool ConnectAtStart { get; set; }
    }
}
