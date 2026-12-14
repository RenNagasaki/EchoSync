namespace Echosync.Core.Game;

public interface IDialogueKeys
{
    string EventKey(uint eventState1Id, uint eventState2Id);

    string NpcKey(uint eventObjectBaseId, uint targetBaseId);

    string LanguageCode(GameLanguage language);
}
