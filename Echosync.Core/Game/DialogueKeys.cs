namespace Echosync.Core.Game;

public sealed class DialogueKeys : IDialogueKeys
{
    public const string NoEvent = "event:none";
    public const string NoNpc = "npc:none";

    public string EventKey(uint eventState1Id, uint eventState2Id)
    {
        var id = eventState1Id != 0 ? eventState1Id : eventState2Id;
        return id != 0 ? $"event:{id}" : NoEvent;
    }

    public uint NpcBaseId(uint eventObjectBaseId, uint targetBaseId) =>
        eventObjectBaseId != 0 ? eventObjectBaseId : targetBaseId;

    public string NpcKey(uint eventObjectBaseId, uint targetBaseId)
    {
        var id = NpcBaseId(eventObjectBaseId, targetBaseId);
        return id != 0 ? $"npc:{id}" : NoNpc;
    }

    public string LanguageCode(GameLanguage language) => language switch
    {
        GameLanguage.Japanese => "ja",
        GameLanguage.English => "en",
        GameLanguage.German => "de",
        GameLanguage.French => "fr",
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    };
}
