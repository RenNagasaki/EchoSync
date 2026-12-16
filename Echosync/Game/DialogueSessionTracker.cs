using System;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using Echosync.Core;
using Echosync.Core.Game;
using Echosync.Core.Identity;
using Echosync.Core.Sync;
using Echosync.DataClasses;
using FFXIVClientStructs.FFXIV.Client.Game.Event;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace Echosync.Game;

public sealed unsafe class DialogueSessionTracker : IDialogueSessionTracker
{
    private readonly IDialogueSessionRules _rules;
    private readonly IDialogueKeys _keys;
    private readonly ISyncClient _client;
    private readonly ICondition _condition;
    private readonly IObjectTable _objectTable;
    private readonly IClientState _clientState;
    private readonly IGameGui _gameGui;
    private readonly IAddonLifecycle _addonLifecycle;
    private readonly Configuration _configuration;
    private readonly ICoreLog _log;

    private bool _talkTeardown;

    public DialogueSessionTracker(
        IDialogueSessionRules rules,
        IDialogueKeys keys,
        ISyncClient client,
        ICondition condition,
        IObjectTable objectTable,
        IClientState clientState,
        IGameGui gameGui,
        IAddonLifecycle addonLifecycle,
        Configuration configuration,
        ICoreLog log)
    {
        _rules = rules;
        _keys = keys;
        _client = client;
        _condition = condition;
        _objectTable = objectTable;
        _clientState = clientState;
        _gameGui = gameGui;
        _addonLifecycle = addonLifecycle;
        _configuration = configuration;
        _log = log;

        _addonLifecycle.RegisterListener(AddonEvent.PreFinalize, DialogueAddons.Talk, OnTalkFinalize);
    }

    public DialogueContext? Current { get; private set; }

    public event Action<DialogueContext>? DialogueEntered;

    public event Action? DialogueEnded;

    public void Update()
    {
        var teardown = _talkTeardown;
        _talkTeardown = false;

        var player = _objectTable.LocalPlayer;
        if (!_configuration.Enabled || player == null)
        {
            if (_rules.InSession)
            {
                _rules.Reset();
                End();
            }
            return;
        }

        var target = player.TargetObject;
        var input = new DialogueSessionInput(
            _condition[ConditionFlag.OccupiedInQuestEvent],
            _condition[ConditionFlag.OccupiedInCutSceneEvent],
            _condition[ConditionFlag.OccupiedInEvent],
            _condition[ConditionFlag.WatchingCutscene],
            _condition[ConditionFlag.OccupiedSummoningBell],
            DialogueAddons.IsVisible(_gameGui, DialogueAddons.Talk),
            teardown,
            IsChoiceVisible(),
            DialogueAddons.SelectYesnoIsSkipPrompt(_condition) && DialogueAddons.IsVisible(_gameGui, DialogueAddons.SelectYesno),
            target != null,
            target != null && ((GameObjectStruct*)target.Address)->NamePlateIconId != 0,
            _configuration.OnlySpecialNpcs);

        switch (_rules.Update(input))
        {
            case DialogueSessionSignal.Start:
                Enter(player.Name.TextValue, target?.BaseId ?? 0);
                break;
            case DialogueSessionSignal.End:
                End();
                break;
            default:
                if (_rules.InSession && Current is { } current && ReadEventKey() != current.EventKey)
                    Enter(player.Name.TextValue, target?.BaseId ?? 0);
                break;
        }
    }

    public void Dispose()
    {
        _addonLifecycle.UnregisterListener(AddonEvent.PreFinalize, DialogueAddons.Talk, OnTalkFinalize);
    }

    private void OnTalkFinalize(AddonEvent type, AddonArgs args) => _talkTeardown = true;

    private bool IsChoiceVisible() =>
        (DialogueAddons.SelectStringIsDialogueChoice(_condition) && DialogueAddons.IsVisible(_gameGui, DialogueAddons.SelectString))
        || DialogueAddons.IsVisible(_gameGui, DialogueAddons.CutSceneSelectString);

    private void Enter(string characterName, uint targetBaseId)
    {
        var framework = EventFramework.Instance();
        var state1 = framework != null ? framework->EventState1 : default;
        var state2 = framework != null ? framework->EventState2 : default;
        _log.Info(nameof(Enter), $"event state1 id={state1.EventId.Id:X8} content={(ushort)state1.EventId.ContentId:X4} state2 id={state2.EventId.Id:X8} content={(ushort)state2.EventId.ContentId:X4}");

        var eventState = state1.EventId.Id != 0 ? state1 : state2;
        var eventObjectBaseId = eventState.EventId.Id != 0 ? BaseIdOf(eventState) : 0;
        var context = new DialogueContext(
            _keys.NpcKey(eventObjectBaseId, targetBaseId),
            _keys.EventKey(state1.EventId.Id, state2.EventId.Id),
            _keys.NpcBaseId(eventObjectBaseId, targetBaseId),
            _keys.LanguageCode((GameLanguage)(int)_clientState.ClientLanguage),
            new LocalCharacterName(characterName));

        Current = context;
        _client.EnterDialogue(new DialogueInfo(context.NpcKey, context.EventKey, context.Language, context.Character));
        DialogueEntered?.Invoke(context);
    }

    private void End()
    {
        Current = null;
        _client.ExitDialogue();
        DialogueEnded?.Invoke();
    }

    private string ReadEventKey()
    {
        var framework = EventFramework.Instance();
        if (framework == null)
            return _keys.EventKey(0, 0);
        return _keys.EventKey(framework->EventState1.EventId.Id, framework->EventState2.EventId.Id);
    }

    // The object id only looks the object up; the key itself is built from the BaseId.
    private uint BaseIdOf(EventState state)
    {
        var gameObject = _objectTable.SearchById(state.ObjectId.Id);
        return gameObject?.BaseId ?? 0;
    }
}
