# Echosync

Inherits all conventions from the parent `../CLAUDE.md`.

## Build

- Solution: `Echosync.sln`
- **Always build the full solution** (client + server together). Never build individual projects.
- Check command: `node .claude/verify.js` (build + tests, gitignored/machine-local like in Echokraut;
  replaced the old `verify.ps1` on 2026-11-23). Needs `git submodule update --init --recursive` first; on macOS
  the same `DALAMUD_HOME` + x64 test host setup as Echokraut (`../echokraut/CLAUDE.md` › Build).
- Old checkouts: delete any root `KamiToolKit/` (even a partial one) after pulling; two copies give incompatible
  assemblies. The root `Directory.Build.targets` (target `NoRootKamiToolKit`, BeforeBuild of every project, UI
  included) fails the build and verify.js stops first. Limits: restore runs before it and resolves UI against the
  leftover (it did not fail, measured 2026-12-17); design-time IDE builds skip it; a Directory.Build file added
  inside Echotools would stop the import there.

## Submodules (Echotools + echodata, never edit in place)
- KamiToolKit comes only from `Echotools/KamiToolKit` (no root copy since 2026-12-17): Echotools' gitlink pins the one
  version for every plugin, so a KamiToolKit bump is an Echotools pointer move. As of 2026-12-20: Echotools `ee7642b`
  (shared release tool), KamiToolKit `2e5f35e` (built unchanged; UI rerun block R1-R6 in `docs/release-testplan.md`).
  An Echotools pointer move also moves the release template include `ref` and `ECHOTOOLS_REF` (CI section).
- Echosync references `Echotools/Logging` and `Echotools/UI`; the latter for `ScrollingListNode`, which
  KamiToolKit removed (Echotools keeps the old names `RecalculateLayout`/`FitWidth` and maps them).
- KamiToolKit namespace map (`15ef2f4`, unchanged in `2e5f35e`): nodes such as `TextNode`, `ResNode`, `TabBarNode` in
  `KamiToolKit.UI.Nodes`; `CheckboxNode`, `TextButtonNode`, `TextInputNode` in `KamiToolKit.UI.Nodes.Components`;
  list layouts in `KamiToolKit.UI.Nodes.Layout`; `NativeAddon` and `NodeBase` in `KamiToolKit.Core.Primitives`;
  `AddonController` in `KamiToolKit.Services.Controllers` (init callbacks `OnPostSetup`/`OnPostUpdate`/`OnFinalize`;
  `OnFinalize` and the update callbacks are skipped while the addon is not ready).
  Find a type with `grep -rn "class <Type>\b" Echotools/KamiToolKit --include='*.cs'`.
- `echodata` (shared game data library, GitHub mirror with full history; pinned 2026-12-21 `21a73cb`): plugin uses
  `EchoData.Dialogue` (`NpcDialogueLookup`, `DialogueRowKeys`, `CutsceneTextShare`), Core uses `DialogueText`/`PlayerName`
  (Core references echodata but never a Lumina-typed API, CS0012 otherwise); API notes in
  `echodata/EchoData/Dialogue/CLAUDE.md` (section "Cutscene text lookup") and `echodata/EchoData/Sharing/CLAUDE.md`.
  It references Lumina with `PrivateAssets=all`, so Dalamud's Lumina is used at runtime; `check-plugin-zip.js` fails
  on any bundled `Lumina*.dll`. The CI clones submodules, so bump the pointer only to a commit already on GitHub.
- KamiToolKit API notes (renames, init/dispose contract, workarounds): `../echokraut/docs/claude/windows/kamitoolkit.md`.
  Applied here: `InitializeAsync(...).GetAwaiter().GetResult()` in the ctor, sync `Dispose()` at unload,
  `AddonController` with init-only callbacks (`OnPostSetup`/`OnPostUpdate`) and `Enable()` via `IFramework.RunOnFrameworkThread`,
  `CheckboxNode.OnChecked`, `NativeAddon.OnSetup(addon, atkValueSpan)`.
- UI is native KamiToolKit only; the legacy ImGui windows were removed 2026-12-13.

## CI
- GitLab job `verify` (stage `verify`, every branch and tag pipeline, submodules cloned recursively for
  `Echotools/KamiToolKit`) mirrors `.claude/verify.js`: hook test, then
  build and test of `Echosync.sln` (Debug, x64, `EnableWindowsTargeting`) against the unpinned
  `dalamud-distrib/latest.zip`; it logs the zip sha256 and the Dalamud version. Job `echotools-ref-check` (stage
  `verify`, branches and tags) fails unless the Echotools gitlink, `ECHOTOOLS_REF` and the include `ref` are the same
  full SHA. `privacy-gate` and the template job `mirror-to-github` need both (repo keys set only `needs:`).
- Qualified CI (2026-12-20): `verify` runs everything `.claude/verify.js` runs (no level split); every mirror,
  release and `.post` job waits for it directly or through `mirror-to-github`/stage order. No local full run.
ci-verify: full
- Release jobs come from Echotools `ci/plugin-release.gitlab-ci.yml` (include `project: echotools/echotools`, `ref` =
  literal full SHA of the Echotools submodule commit, same value in the global `ECHOTOOLS_REF`; README of Echotools >
  Release tool). Global `RELEASE_*` variables configure it (`RELEASE_CHECKLIST_ARGS` empty; `*_ARGS` without quotes or
  spaces inside one argument). Stage `release`, four-number tags only (`server-v*` never matches):
  `release-build` (template build + `nodejs`, then `check-plugin-zip.js`; artifact `latest.zip` + `tool/`, dotenv
  `RELEASE_API_LEVEL`) and `github-release` (manual, needs `release-build` and `mirror-to-github`). No promote job:
  Echokraut's daily schedule promotes every rollout file in the pluginmaster repo.
- `.github/workflows/build-server-image.yml` publishes the ghcr image only on tags `server-v*` or manual dispatch,
  never on branch pushes (the mirror would publish every unreleased server change as `:latest`).

## Release
release-check: testplan=docs/release-testplan.md live=Echosync.png,docker-compose.yml,.github/workflows/build-server-image.yml,Echosync-Server/Dockerfile,README.md,site/**,.gitlab-ci.yml
- Plugin releases run through the tag pipeline: tag `<a.b.c.d>` equal to `<Version>` in `Echosync/Echosync.csproj` and
  the first line `# Echosync <tag>` of `Echosync/Changelog.md` (one file, replaced per release, body of the GitHub
  release); `release-build` checks both and the zip; the release owner starts `github-release` (GitHub release
  `Echosync - v.<tag>` with asset `latest.zip`, pluginmaster testing channel). `RELEASE_ALSO_STABLE=1` on that job
  writes stable too (used once, for 1.0.0.1); otherwise testing is promoted after 3 days. CI variables:
  `RELEASE_ALLOWED_USER`, `PLUGINMASTER_PROJECT`, `MYDALAMUDPLUGINS_TOKEN`, `PLUGINMASTER_TRIGGER_TOKEN`; group
  `GITHUB_USER`/`GITHUB_PAT`.
- Test plan, rollout order and rollback in `docs/release-testplan.md`; the pluginmaster lives in `../mydalamudplugins`.
  Tag `1.0.0.0` exists but was never released; 1.0.0.1 is the first 1.0 release.

## Project Structure

- `Echosync/` - Dalamud plugin, protocol v2 client. `Game/` = thin Dalamud wrappers, one interface each:
  `DialogueSessionTracker` (conditions/addons -> Core session rules, eventKey re-read every update), `TalkAdapter`,
  `ChoiceAdapter`, `SkipPromptAdapter` (suppress the input with `PreventOriginal()` on `Hold`, act on the matching
  `AdvanceReleased` in the next framework update only if the addon and position are unchanged; never inside PostDraw
  or an ATK event; SelectString picks (mouse and keyboard) reach only `PopupMenu.ReceiveEvent`, so `ListPickHook`
  hooks it (vtable slot 2) and lets `ChoiceAdapter`/`SkipPromptAdapter` suppress a pick; `ListAddonTracker` classifies
  each SelectString/CutSceneSelectString once per instance with `Core/Game/ListAddonClassifier` (skip prompt = a
  SelectString under a cutscene flag, Yes 0 / No 1; latched until PreFinalize); `ListWindowHitTest` feeds the visible
  list windows to `TalkClickPolicy`, because a list click also reaches Talk below it; `TalkAdapter` re-clicks once via `Core/Game/ReleasedAdvanceCheck` when Talk still shows the
  released line after 750 ms, and `SyncClient` lets an advance on an already released line pass), `LineCandidateSource` (echodata `NpcDialogueLookup` on the speaking NPC's ENpcBase id
  `DialogueContext.NpcBaseId` (event object, else target), rows evaluated with `ISeStringEvaluator`, empty and
  placeholder texts dropped by `Core/Game/CandidateTextFilter`, cached per NPC + language + character; logs
  `UnresolvedRefs`/`Diagnostics`), `DalamudDataShare` (`IDataShare` over `GetOrCreateData`/`RelinquishData`),
  `CutsceneTextIndexAdapter` (echodata `ICutsceneTextLookup` -> Core `ICutsceneTextIndex`, async `Adapt` keeps fault and
  cancellation), `LocationReader`, `DalamudCoreLog`. `Plugin.cs` wires everything by
  constructor injection; at load it acquires the shared cutscene text index (one `SharedBuildRegistry` instance field,
  `CutsceneTextShare.Acquire`, tag `EchoData.CutsceneText.v1.<Language>`, built in the background, about 65-110 MB per
  language while held, independent of the character; a throwing `Acquire` falls back to `NoCutsceneRowKeys`); `IFramework.Update` runs tracker, adapters, `UpdateLocation`, then `ISyncClient.Pump()`.
  `Windows/Native/` (M3, KamiToolKit only, all decisions from `Echosync.Core/Presentation`): `MainWindow` (single page;
  inputs feed `ConnectionSettingsEditor` on Enter, unfocus or Connect/Apply, never per keystroke; fixed node pools,
  no dropdown), `LogWindow` (only data rows rebuilt),
  `SyncOverlayController` + `SyncOverlayPanel` (Talk, and the SelectString skip prompt by the latched classification;
  fixed pool of 8 rows plus a skip hint line, icons in `OverlayIcons`; the nodes live in KamiToolKit's `OverlayController`
  layer BehindUserInterface and follow the addon's position and scale, because the game routes mouse input to a node
  only inside the bounds of the addon it hangs on; Talk uses the parchment, the skip prompt a `WindowFrameNode`), `OwnWindowHitTest` (own windows + overlay button -> `TalkAdapter`
  suppresses those clicks via `TalkClickPolicy`). Commands: `/es` main window, `/es log`, `/es continue`.
  Connection settings and "connect at start" are per character (`Echosync.Core/Profiles`: `CharacterProfiles`, one
  JSON file per content id in `<config dir>/profiles/`, activated on `IClientState.Login`, cleared on `Logout`);
  the old `Configuration` connection fields only seed a new character (display name empty). `CharacterTaggedLog` prefixes every
  core log line with the active display name (two instances can share one Dalamud log; under XIV on Mac only the first
  started instance writes `dalamud.log`, so the instance that has to be traced starts first).
  Unload: framework/UiBuilder/command handlers off, windows `Close()`, adapters, tracker, overlay, `Disconnect()`,
  client `Dispose()` (the transport flushes `leave` in the background), index holder `Dispose()`, index handle
  `Dispose()` in try/catch (never waits for the build), windows `Dispose()`, KamiToolKit.
  No `#if DEBUG` code (decision 2026-12-14): the auto-deployed Debug build runs the same code as the release; solo
  barrier tests use the server bot.
- `Echosync.Core/` - plain `net10.0`, no Dalamud; all client decisions live here:
  - `Transport/` - `WebSocketSyncTransport` (`ClientWebSocket`, hello/welcome, single send loop, inbox drained by the
    consumer, generation numbers, ping after 15 s server silence, backoff 1/2/5/10/30 s, graceful close on dispose).
  - `Sync/` - `SyncClient` state machine, single-threaded (driven by `Pump()` on the consumer's thread, no timers),
    fail-open rules, state sync after every `joined`, line counter and row-key occurrence (restarts at every choice line, so a hub menu
    loop keeps its keys).
  - `Identity/` - `LineIdentity` (`Normalize` = echodata `DialogueText.Normalize`, incl. the game's hyphenation rule
    `-` + lone `\r`; `textHash`, NPC row key resolution, `lineKey`). `Identity/Cutscene/` (echodata type = lookup,
    Core port = index): `ICutsceneTextIndex` (BCL only), `CutsceneTextIndexHolder` (`Current` only after a successful
    build, logs the outcome once), `CutsceneRowKeyResolver`: for a Talk line without NPC key (`SyncClient.Identify`,
    choices never) exact lookup, else the Talk box lookup (echodata "page") intersected with the continuation set,
    which only a previous box's page match seeds (an exact hit, NPC key, choice, enter/exit clear it); several keys
    keep the one in the last resolved row key's sheet path, else no key. Known limits: macro rows unindexed,
    `pc-adjacent` rows and a player name equal to a sheet word never match, a short unindexed line after a multi-box row can inherit its key, page lookup
    6-9 ms per exact miss on the framework thread (Debug measurement), a key-less member on the line splits the
    others by textHash; an unload while another plugin holds the tag keeps our load context alive until the build ends.
  - `Game/` - pure game rules (`DialogueSessionRules`: a cutscene flag alone starts a session and bypasses the
    special NPC filter; `TalkLineDetector`, `DialogueKeys`, `ListAddonClassifier`, `DialogueReentry`: a new eventKey, a cutscene
    flag turning on, or a changed npcKey at the first Talk box before any line re-enters the dialogue).
  - `Presentation/` - UI decisions as tested plain classes returning `UiText` (Loc key + args, resolved via
    `Loc.S`/`Loc.F`): `ConnectionStatusView`, `MemberListView`, `SyncOverlayView`, `ConnectionSettingsEditor`
    (active options = stored config; apply precedence server > channel > name/password rejoin > skip-only save),
    `WindowHitTest`, `TalkClickPolicy`. Each view has `AllKeys`.
  - `Localization/Loc.cs` - all translations (de/fr/ja, `\u` escapes, `{n}` placeholders); `LocCoverageTests` fails
    on a missing translation or placeholder mismatch.
- `Echosync.Core.Tests/` - xunit: unit tests per folder (`Support/TestClock` + `FakeTransport`) and `Integration/`
  (real transport + `SyncClient` against `EchosyncServerHost` on port 0).
- `Echosync-Data/` - shared contracts. `Protocol/` holds protocol v2: message records, source-generated
  `ProtocolJsonContext`, `ProtocolCodec` (flat JSON with `type` discriminator, 4 KiB limit for client messages, the
  client decodes server messages with 64 KiB, `badMessage` on any malformed input), `ProtocolLimits`, close codes.
- `Echosync-Server/` - server, protocol v2 (spec: `docs/protocol-v2.md`, binding):
  - `Sync/` - pure, clock-driven engine (`ISyncEngine`: `Join`, `Handle`, `Disconnect`, `Tick`, `GetChannels`).
    Registry with atomic create/remove, PBKDF2 passwords, one lock per channel (a channel switch locks both in
    ordinal name order). Outputs are enqueued to `ISyncClient`s under the channel lock in engine order.
    Rule constants in `SyncConstants`; the empty-channel delay in `SyncEngineOptions`. Groups by `lineKey`
    (language-independent) or by `lineIndex`. The cutscene skip is a vote beside the line groups: skip groups =
    members with an open `skipPrompt` (area + eventKey), their `Waiting` list = members of that area/event with
    `cutscene active` and no open prompt; a skip ready lasts across lines while the prompt is open (its lineIndex is
    not compared); a skip release also releases the member's current line.
    `groupState.others` lists the same-dialogue participants outside a group (re-sent when that list changes).
  - `Hosting/` - Kestrel host (`EchosyncServerHost.Build`), `/ws` endpoint, `/main` closes v1 clients with 1008,
    `ProtocolSession` enforces the connection rules, `WebSocketConnection` = bounded send queue + idle close,
    `JoinThrottle` per client IP, forwarded headers only from configured proxies, 1 s `SyncTickService`,
    console commands (reader stops when stdin returns null). Options: section `Echosync` (`EchosyncServerOptions`).
  - `Bot/` - in-process test bot on the engine API (`bot <channel> <password> [delayMs]`).
  - `Logging/` - daily file logger; never log display names or passwords.
- `Echosync-Server.Tests/` - xunit: `Protocol/`, `Sync/` (engine rules, injected `TimeProvider`), `Hosting/`
  (integration over real `ClientWebSocket`, app on port 0, options shortened per test).
- The ghcr image is published only on `server-v*` tags; `:latest` stays the 0.10 server until the M4 release.

## In-game facts (M4 test run 2026-12-16..20, results in `docs/release-testplan.md`)
- T10 (2026-12-16): EventState1/2, scene object and event handlers are empty during Talk; only the targeted NPC's
  base id is reliable, so candidates come from that NPC's ENpcData via echodata. Row keys: `quest/<NNN>/<Quest.Id>/<row>`,
  `custom/<NNN>/<CustomTalk.Name>/<row>`, `DefaultTalk/<row>/<column>` with the full DefaultTalk row id (0x90000..).
- `ISeStringEvaluator` resolves name and gender macros, so row keys match across names and genders (T6); a row spread
  over several boxes resolves by containment; the event wraps the cutscene (same eventKey before and after a skip).
- `PreventOriginal()` suppresses the Talk advance; the synthetic Talk click passes PreReceiveEvent; controller confirm
  is `InputReceived` InputId 1 on Talk. Esc on Talk is InputId 3: it opens the skip prompt in a skippable cutscene but
  advances Talk elsewhere (also with a "cannot skip" warning), so `TalkInputRule` holds it like a confirm outside
  cutscene flags (K8); `FireCallbackInt(index)` picks an option.
- Measured 2026-12-17: the cutscene skip prompt is a SelectString (options Yes 0 / No 1) opened by Esc on Talk, with
  `OccupiedInCutSceneEvent` set and `OccupiedInQuestEvent` either way; mouse and numpad picks of any SelectString
  arrive only at `PopupMenu.ReceiveEvent` as `ListItemClick`; suppressing it keeps the prompt open and
  `FireCallbackInt(0)` skips later; the same mouse click also reaches Talk below. The cutscene flag is set several
  seconds before the first Talk box. Talk raises PostRefresh per box; choice options are filled at PostSetup.
- A non-v2 server (HTTP answer without 101) shows "The server refused the connection" (W9).
- UI: overlays live in KamiToolKit's overlay layer (O1, U5); `OverlayIcons` ids checked against the game data; the
  overlay button and clicks in own windows never advance Talk (O2, M*); unload with open windows and a focused
  input is safe because `MainWindow`/`LogWindow` skip `OnUpdate` after `Dispose` and drop node refs in `OnFinalize`
  (KamiToolKit force-disposes nodes of a still-closing addon at unload; U1 rerun 2026-12-20).
- Still unverified (skipped by developer decision 2026-12-20, risk accepted): CutSceneSelectString picks (C-2),
  controller picks on list windows (C-3, assumed PopupMenu like keyboard), Esc in an unskippable cutscene (K8, may
  advance; changelog limitation), cross-language grouping (T5), auto-advance (T12), CustomTalk/quest-id row keys
  (T3/T4), long error texts in other languages (W7), 24+ members (W8), 9+ group rows (O3, only 2 members reached), log window filters (L1).

## Git-Remotes
- `origin` → privates GitLab, Projekt `echotools/echosync` (Hauptremote, hierhin pushen).
- `github` → `https://github.com/RenNagasaki/Echosync.git`: read-only full-history mirror (since 2026-12-18; history rewritten by the privacy cleanup, all SHAs and the 19 tags changed). The shared template `tools/ci/github-mirror.gitlab-ci.yml` of private/claude pushes the default branch fast-forward and new tags without force after `privacy-gate` (history mode); an existing GitHub tag is never moved. Never push to GitHub directly.
