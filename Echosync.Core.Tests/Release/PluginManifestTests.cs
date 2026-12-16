using System.Text.Json;

namespace Echosync.Core.Tests.Release;

public class PluginManifestTests
{
    // Dalamud pairs the installed plugin with its pluginmaster entry by InternalName + RepoUrl; a mismatch
    // greys out "Receive plugin testing versions".
    private const string PluginmasterRepoUrl = "https://github.com/RenNagasaki/Echosync";

    private static JsonElement Manifest()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Release", "Echosync.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.Clone();
    }

    [Fact]
    public void RepoUrl_MatchesThePluginmasterEntryExactly()
    {
        Assert.Equal(PluginmasterRepoUrl, Manifest().GetProperty("RepoUrl").GetString());
    }

    [Fact]
    public void Name_IsEchosync()
    {
        Assert.Equal("Echosync", Manifest().GetProperty("Name").GetString());
    }
}
