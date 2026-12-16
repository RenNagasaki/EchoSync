namespace Echosync.Core.Game;

public interface IDialogueKeys
{
    string EventKey(uint eventState1Id, uint eventState2Id);

    // The speaking NPC's ENpcBase id: the event object, else the target; 0 when neither is known.
    uint NpcBaseId(uint eventObjectBaseId, uint targetBaseId);

    string NpcKey(uint eventObjectBaseId, uint targetBaseId);

    string LanguageCode(GameLanguage language);
}
