namespace Echosync.Core.Game;

public enum ListAddonKind
{
    None,
    DialogueChoice,
    SkipPrompt,
}

public interface IListAddonClassifier
{
    ListAddonKind Classify(nint address, string addonName, bool questEvent, bool cutscene);

    void Forget(nint address);
}

// Classified once per addon instance: a cutscene flag that drops or flickers while the skip prompt
// is open must not turn it into a dialogue choice.
public sealed class ListAddonClassifier : IListAddonClassifier
{
    public const string SelectString = "SelectString";
    public const string CutSceneSelectString = "CutSceneSelectString";

    private readonly Dictionary<nint, ListAddonKind> _latched = new();

    public static ListAddonKind Rule(string addonName, bool questEvent, bool cutscene) => addonName switch
    {
        CutSceneSelectString => ListAddonKind.DialogueChoice,
        SelectString when cutscene => ListAddonKind.SkipPrompt,
        SelectString when questEvent => ListAddonKind.DialogueChoice,
        _ => ListAddonKind.None,
    };

    public ListAddonKind Classify(nint address, string addonName, bool questEvent, bool cutscene)
    {
        if (address == 0)
            return ListAddonKind.None;

        if (_latched.TryGetValue(address, out var kind))
            return kind;

        kind = Rule(addonName, questEvent, cutscene);
        _latched[address] = kind;
        return kind;
    }

    public void Forget(nint address) => _latched.Remove(address);
}
