using System.Globalization;
using Echosync.Core.Localization;

namespace Echosync.Core.Presentation;

public enum UiTextKind
{
    Key,
    Plain,
    List,
}

// A text a view hands to the UI: an English Loc key with arguments, a plain value (player names, channel names)
// or a comma-separated list of such texts. Equality is structural so tests can compare whole outputs.
public sealed class UiText : IEquatable<UiText>
{
    public const string ListSeparator = ", ";

    private UiText(UiTextKind kind, string value, IReadOnlyList<UiText> args)
    {
        Kind = kind;
        Value = value;
        Args = args;
    }

    public UiTextKind Kind { get; }

    public string Value { get; }

    public IReadOnlyList<UiText> Args { get; }

    public static UiText Key(string key, params UiText[] args) => new(UiTextKind.Key, key, args);

    public static UiText Plain(string text) => new(UiTextKind.Plain, text, []);

    public static UiText Number(int value) => Plain(value.ToString(CultureInfo.InvariantCulture));

    public static UiText List(IReadOnlyList<UiText> items) => new(UiTextKind.List, string.Empty, items.ToArray());

    public string Resolve() => Kind switch
    {
        UiTextKind.Plain => Value,
        UiTextKind.List => string.Join(ListSeparator, Args.Select(arg => arg.Resolve())),
        _ when Args.Count == 0 => Loc.S(Value),
        _ => Loc.F(Value, Args.Select(arg => (object)arg.Resolve()).ToArray()),
    };

    public IEnumerable<string> Keys()
    {
        if (Kind == UiTextKind.Key)
            yield return Value;
        foreach (var key in Args.SelectMany(arg => arg.Keys()))
            yield return key;
    }

    public bool Equals(UiText? other) =>
        other is not null && Kind == other.Kind && Value == other.Value && Args.SequenceEqual(other.Args);

    public override bool Equals(object? obj) => Equals(obj as UiText);

    public override int GetHashCode() => HashCode.Combine(Kind, Value, Args.Count);

    public override string ToString() => Kind switch
    {
        UiTextKind.Plain => $"'{Value}'",
        UiTextKind.List => $"[{string.Join(ListSeparator, Args)}]",
        _ when Args.Count == 0 => $"Key({Value})",
        _ => $"Key({Value}; {string.Join("; ", Args)})",
    };
}
