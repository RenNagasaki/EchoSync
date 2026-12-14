using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Echosync.Data.Protocol;

public static partial class ProtocolLimits
{
    public const int MaxMessageBytes = 4096;
    public const int MaxServerMessageBytes = 65536;
    public const int MaxChannelLength = 32;
    public const int MinPasswordLength = 1;
    public const int MaxPasswordLength = 64;
    public const int MaxDisplayNameLength = 24;
    public const int MaxKeyLength = 64;

    // \z instead of $: $ would also match before a trailing newline.
    [GeneratedRegex(@"^[A-Za-z0-9_-]{1,32}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ChannelPattern();

    public static bool IsValidChannel(string? channel) => channel is not null && ChannelPattern().IsMatch(channel);

    public static bool IsValidPassword(string? password)
    {
        if (password is null)
            return false;
        var length = CountCharacters(password);
        return length is >= MinPasswordLength and <= MaxPasswordLength;
    }

    public static bool IsValidKey(string? key) => key is not null && CountCharacters(key) <= MaxKeyLength;

    public static bool IsValidOptionalKey(string? key) => key is null || (key.Length > 0 && IsValidKey(key));

    public static string NormalizeDisplayName(string? displayName)
    {
        if (string.IsNullOrEmpty(displayName))
            return string.Empty;

        var visible = new StringBuilder(displayName.Length);
        foreach (var rune in displayName.EnumerateRunes())
        {
            if (!Rune.IsControl(rune) && Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format)
                visible.Append(rune.ToString());
        }

        var trimmed = visible.ToString().Trim();
        var cut = new StringBuilder(trimmed.Length);
        var count = 0;
        foreach (var rune in trimmed.EnumerateRunes())
        {
            if (count == MaxDisplayNameLength)
                break;
            cut.Append(rune.ToString());
            count++;
        }

        return cut.ToString().TrimEnd();
    }

    public static int CountCharacters(string value)
    {
        var count = 0;
        foreach (var _ in value.EnumerateRunes())
            count++;
        return count;
    }
}
