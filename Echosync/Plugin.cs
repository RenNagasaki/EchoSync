using System;
using System.IO;
using System.Reflection;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using EchoData.Dialogue;
using EchoData.Sharing;
using Echosync.Core;
using Echosync.Core.Game;
using Echosync.Core.Identity;
using Echosync.Core.Identity.Cutscene;
using Echosync.Core.Presentation;
using Echosync.Core.Profiles;
using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;
using Echosync.DataClasses;
using Echosync.Game;
using Echosync.Helper;
using Echosync.Core.Localization;
using Echosync.Windows.Native;
using Echotools.Logging.Services;
using KamiToolKit;

namespace Echosync;

public sealed class Plugin : IDalamudPlugin
{
    public static readonly string PluginVersion = $"v{Assembly.GetExecutingAssembly().GetName().Version!.ToString(3)}";

    private const string CommandName = "/es";
    private const string ContinueArgument = "continue";
    private const string LogArgument = "log";

    private readonly ICommandManager _commandManager;
    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly IFramework _framework;
    private readonly IChatGui _chatGui;
    private readonly IClientState _clientState;
    private readonly IPlayerState _playerState;
    private readonly ICharacterProfiles _profiles;
    private readonly IConnectionSettingsEditor _settingsEditor;
    private readonly ISyncClient _syncClient;
    private readonly ILocationReader _locationReader;
    private readonly IListAddonTracker _listAddons;
    private readonly IListPickHook _listPicks;
    private readonly IDialogueSessionTracker _sessionTracker;
    private readonly ITalkAdapter _talkAdapter;
    private readonly IChoiceAdapter _choiceAdapter;
    private readonly ISkipPromptAdapter _skipPromptAdapter;
    private readonly MainWindow _mainWindow;
    private readonly LogWindow _logWindow;
    private readonly ISyncOverlayController _overlay;
    private readonly ICoreLog _log;
    private readonly SharedBuildRegistry _sharedBuilds = new();
    private readonly ICutsceneTextLookupHandle? _cutsceneText;
    private readonly CutsceneTextIndexHolder? _cutsceneIndex;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        IPluginLog log,
        IFramework framework,
        ICondition condition,
        IObjectTable objectTable,
        IAddonLifecycle addonLifecycle,
        ICommandManager commandManager,
        IClientState clientState,
        IGameGui gameGui,
        IDataManager dataManager,
        ISeStringEvaluator seStringEvaluator,
        IChatGui chatGui,
        IPlayerState playerState,
        IGameInteropProvider gameInterop)
    {
        _pluginInterface = pluginInterface;
        _commandManager = commandManager;
        _framework = framework;
        _chatGui = chatGui;
        _clientState = clientState;
        _playerState = playerState;

        // Blocking is intended: everything built below assumes KamiToolKit is ready, and the
        // plugin ctor runs off the framework thread (on it, this would deadlock).
        KamiToolKitLibrary.InitializeAsync(pluginInterface, $"Echosync {PluginVersion}").GetAwaiter().GetResult();

        var configuration = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        configuration.Initialize(pluginInterface);

        Loc.Initialize((GameLanguage)(int)clientState.ClientLanguage);

        var logService = new LogService(log);
        var dalamudLog = new DalamudCoreLog(logService);
        _profiles = new CharacterProfiles(
            new ConfigurationSharedSettings(configuration),
            new ProfileFileStore(Path.Combine(pluginInterface.GetPluginConfigDirectory(), "profiles"), dalamudLog));
        var coreLog = new CharacterTaggedLog(dalamudLog, _profiles);
        _log = coreLog;

        ISyncTransport CreateTransport() => new WebSocketSyncTransport(
            new ProtocolCodec(),
            TimeProvider.System,
            new RandomJitterSource(),
            new ClientWebSocketConnector(),
            coreLog,
            PluginVersion);
        ICutsceneRowKeyResolver cutsceneRowKeys;
        try
        {
            _cutsceneText = CutsceneTextShare.Acquire(
                _sharedBuilds, new DalamudDataShare(pluginInterface), dataManager.GameData, dataManager.Language.ToLumina());
            _cutsceneIndex = new CutsceneTextIndexHolder(CutsceneTextIndexAdapter.Adapt(_cutsceneText.Ready), coreLog);
            cutsceneRowKeys = new CutsceneRowKeyResolver(_cutsceneIndex, TimeProvider.System, coreLog);
        }
        catch (Exception ex)
        {
            coreLog.Error(nameof(Plugin), $"cutscene text index unavailable: {ex.Message}");
            cutsceneRowKeys = NoCutsceneRowKeys.Instance;
        }

        _syncClient = new SyncClient(CreateTransport(), new LineIdentity(), cutsceneRowKeys, TimeProvider.System, coreLog);
        _locationReader = new LocationReader(objectTable, clientState);

        _listAddons = new ListAddonTracker(new ListAddonClassifier(), addonLifecycle, gameGui, condition);
        _sessionTracker = new DialogueSessionTracker(
            new DialogueSessionRules(), new DialogueKeys(), _syncClient, condition, objectTable,
            clientState, gameGui, addonLifecycle, _listAddons, configuration, coreLog);
        var candidates = new LineCandidateSource(dataManager, seStringEvaluator, coreLog);
        _listPicks = new ListPickHook(gameInterop, addonLifecycle, gameGui, coreLog);
        _choiceAdapter = new ChoiceAdapter(_syncClient, _sessionTracker, candidates, addonLifecycle, gameGui, _listAddons, _listPicks, coreLog);
        _skipPromptAdapter = new SkipPromptAdapter(_syncClient, _sessionTracker, _listAddons, _listPicks, coreLog);

        _settingsEditor = new ConnectionSettingsEditor(_profiles, _syncClient);
        _mainWindow = new MainWindow(
            configuration,
            _settingsEditor,
            _profiles,
            _syncClient,
            logService);
        _logWindow = new LogWindow(configuration, logService);
        _mainWindow.OpenLogRequested += ToggleLogWindow;
        _overlay = new SyncOverlayController(_syncClient, new SyncOverlayView(TimeProvider.System), _listAddons, framework);

        // The Talk click guard reads the windows and the overlay, so they exist before the adapter.
        _talkAdapter = new TalkAdapter(
            _syncClient, _sessionTracker, candidates, new TalkLineDetector(), new ReleasedAdvanceCheck(TimeProvider.System), addonLifecycle, gameGui,
            condition, new EchokrautIpcClient(pluginInterface), new OwnWindowHitTest(_mainWindow, _logWindow, _overlay),
            new ListWindowHitTest(gameGui), coreLog);

        _commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = Loc.S("Toggles the main window. /es log toggles the log window, /es continue stops waiting for the group.")
        });

        _pluginInterface.UiBuilder.OpenConfigUi += ToggleMainWindow;
        _pluginInterface.UiBuilder.OpenMainUi += ToggleMainWindow;

        // The client is single-threaded on the framework thread; the ctor runs off it.
        _framework.RunOnFrameworkThread(() =>
        {
            _framework.Update += OnFrameworkUpdate;
            _clientState.Login += OnLogin;
            _clientState.Logout += OnLogout;
            if (_clientState.IsLoggedIn)
                OnLogin();
        });
    }

    public void Dispose()
    {
        _framework.Update -= OnFrameworkUpdate;
        _clientState.Login -= OnLogin;
        _clientState.Logout -= OnLogout;
        _pluginInterface.UiBuilder.OpenConfigUi -= ToggleMainWindow;
        _pluginInterface.UiBuilder.OpenMainUi -= ToggleMainWindow;
        _commandManager.RemoveHandler(CommandName);
        _mainWindow.OpenLogRequested -= ToggleLogWindow;
        // Close first so the framework thread starts the native detach before any managed cleanup.
        CloseIfOpen(_mainWindow);
        CloseIfOpen(_logWindow);
        _skipPromptAdapter.Dispose();
        _choiceAdapter.Dispose();
        _listPicks.Dispose();
        _talkAdapter.Dispose();
        _sessionTracker.Dispose();
        _listAddons.Dispose();
        _overlay.Dispose();
        // Disconnect queues the leave; Dispose lets the transport deliver it in the background.
        _syncClient.Disconnect();
        _syncClient.Dispose();
        _cutsceneIndex?.Dispose();
        try
        {
            _cutsceneText?.Dispose();
        }
        catch (Exception ex)
        {
            _log.Error(nameof(Dispose), $"cutscene text release failed: {ex.Message}");
        }

        _mainWindow.Dispose();
        _logWindow.Dispose();
        // Sync overload on purpose: Dalamud disposes plugins on the framework thread, which
        // KamiToolKit requires (it refuses and leaks the nodes anywhere else).
        KamiToolKitLibrary.Dispose();
    }

    // Adapters run before the pump, so a release raised by the pump is acted on one update later.
    private void OnFrameworkUpdate(IFramework framework)
    {
        _listPicks.Update();
        _sessionTracker.Update();
        _talkAdapter.Update();
        _choiceAdapter.Update();
        _skipPromptAdapter.Update();
        _syncClient.UpdateLocation(_locationReader.Read());
        _syncClient.Pump();
    }

    private void OnLogin()
    {
        var contentId = _playerState.ContentId;
        if (contentId == 0)
            return;

        _profiles.Activate(contentId);
        if (_profiles.ConnectAtStart)
            _settingsEditor.ConnectStored();
    }

    private void OnLogout(int type, int code)
    {
        _syncClient.Disconnect();
        _profiles.Deactivate();
    }

    private void OnCommand(string command, string args)
    {
        var argument = args.Trim();
        if (string.Equals(argument, ContinueArgument, StringComparison.OrdinalIgnoreCase))
        {
            _chatGui.Print(_syncClient.ContinueWithoutWaiting()
                ? Loc.S("Continuing without waiting for the group.")
                : Loc.S("Nothing to continue: you are not waiting for the group."));
            return;
        }

        if (string.Equals(argument, LogArgument, StringComparison.OrdinalIgnoreCase))
        {
            ToggleLogWindow();
            return;
        }

        ToggleMainWindow();
    }

    private void ToggleMainWindow() => _mainWindow.Toggle();

    private void ToggleLogWindow() => _logWindow.Toggle();

    private static void CloseIfOpen(KamiToolKit.Core.Primitives.NativeAddon window)
    {
        if (window.IsOpen)
            window.Close();
    }
}
