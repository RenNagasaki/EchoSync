# Echosync

Inherits all conventions from the parent `../CLAUDE.md`.

## Build

- Solution: `Echosync.sln`
- **Always build the full solution** (client + server together). Never build individual projects.
- Check command: `node .claude/verify.js` (build + tests, gitignored/machine-local like in Echokraut;
  replaced the old `verify.ps1` on 2026-11-23). Needs `git submodule update --init` first; on macOS
  the same `DALAMUD_HOME` + x64 test host setup as Echokraut (`../echokraut/CLAUDE.md` › Build).

## Submodules (KamiToolKit + Echotools, never edit in place)
- Pinned 2026-12-13: KamiToolKit `ed99707`, Echotools `9b3f553`. **Bump both together**: Echotools/UI
  builds against the KamiToolKit next to it (`..\..\KamiToolKit`), so a mismatch breaks the build.
- Echosync references `Echotools/Logging` and `Echotools/UI`; the latter for `ScrollingListNode`, which
  KamiToolKit removed (Echotools keeps the old names `RecalculateLayout`/`FitWidth` and maps them).
- KamiToolKit namespace map (reorg in `ed99707`): nodes such as `TextNode`, `ResNode`, `TabBarNode` in
  `KamiToolKit.UI.Nodes`; `CheckboxNode`, `TextButtonNode`, `TextInputNode` in `KamiToolKit.UI.Nodes.ComponentNode`;
  list layouts in `KamiToolKit.UI.Nodes.Layout`; `NativeAddon` in `KamiToolKit.Core.Primitives.NativeAddon`;
  `NodeBase` in `KamiToolKit.Core.Primitives.NodeBase`; `AddonController` in `KamiToolKit.Services.Controllers`.
  Find a type with `grep -rn "class <Type>\b" KamiToolKit --include='*.cs'`.
- KamiToolKit API notes (renames, init/dispose contract, workarounds): `../echokraut/docs/claude/windows/kamitoolkit.md`.
  Applied here: `InitializeAsync(...).GetAwaiter().GetResult()` in the ctor, sync `Dispose()` at unload,
  `AddonController` with init-only callbacks and `Enable()` via `IFramework.RunOnFrameworkThread`,
  `CheckboxNode.OnChecked`, `NativeAddon.OnSetup(addon, atkValueSpan)`.
- UI is native KamiToolKit only; the legacy ImGui windows were removed 2026-12-13.

## CI
- GitLab job `verify` (stage `verify`, every branch and tag pipeline) mirrors `.claude/verify.js`: hook test, then
  build and test of `Echosync.sln` (Debug, x64, `EnableWindowsTargeting`) against the unpinned
  `dalamud-distrib/latest.zip`; it logs the zip sha256 and the Dalamud version. `privacy-gate` and
  `mirror-to-github` need it. No `ci-verify: full` marker yet.
- `.github/workflows/build-server-image.yml` publishes the ghcr image only on tags `server-v*` or manual dispatch,
  never on branch pushes (the snapshot mirror would publish every unreleased server change as `:latest`).

## Project Structure

- `Echosync/` - Dalamud plugin, protocol v2 client. `Game/` = thin Dalamud wrappers, one interface each:
  `DialogueSessionTracker` (conditions/addons -> Core session rules, eventKey re-read every update), `TalkAdapter`,
  `ChoiceAdapter`, `SkipPromptAdapter` (suppress the input with `PreventOriginal()` on `Hold`, act on the matching
  `AdvanceReleased` in the next framework update only if the addon and position are unchanged; never inside PostDraw
  or an ATK event), `LineCandidateSource` (quest/CustomTalk/DefaultTalk sheet rows evaluated with
  `ISeStringEvaluator`, cached per eventKey), `LocationReader`, `DalamudCoreLog`. `Plugin.cs` wires everything by
  constructor injection; `IFramework.Update` runs tracker, adapters, `UpdateLocation`, then `ISyncClient.Pump()`.
  Unload: adapters, `Disconnect()`, `Dispose()` (transport flushes `leave` in the background). `/es continue` =
  continue without waiting. Config `DisplayName`/`CutsceneSkip` have no UI until M3.
- `Echosync.Core/` - plain `net10.0`, no Dalamud; all client decisions live here:
  - `Transport/` - `WebSocketSyncTransport` (`ClientWebSocket`, hello/welcome, single send loop, inbox drained by the
    consumer, generation numbers, ping after 15 s server silence, backoff 1/2/5/10/30 s, graceful close on dispose).
  - `Sync/` - `SyncClient` state machine, single-threaded (driven by `Pump()` on the consumer's thread, no timers),
    fail-open rules, state sync after every `joined`, line counter and row-key occurrence.
  - `Identity/` - `LineIdentity` (normalization, `textHash`, row key resolution, `lineKey`).
  - `Game/` - pure game rules (`DialogueSessionRules`, `TalkLineDetector`, `DialogueKeys`).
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
    (language-independent) or by `lineIndex`; synced skip groups have a `Waiting` list of event participants.
  - `Hosting/` - Kestrel host (`EchosyncServerHost.Build`), `/ws` endpoint, `/main` closes v1 clients with 1008,
    `ProtocolSession` enforces the connection rules, `WebSocketConnection` = bounded send queue + idle close,
    `JoinThrottle` per client IP, forwarded headers only from configured proxies, 1 s `SyncTickService`,
    console commands (reader stops when stdin returns null). Options: section `Echosync` (`EchosyncServerOptions`).
  - `Bot/` - in-process test bot on the engine API (`bot <channel> <password> [delayMs]`).
  - `Logging/` - daily file logger; never log display names or passwords.
- `Echosync-Server.Tests/` - xunit: `Protocol/`, `Sync/` (engine rules, injected `TimeProvider`), `Hosting/`
  (integration over real `ClientWebSocket`, app on port 0, options shortened per test).
- The ghcr image is published only on `server-v*` tags; `:latest` stays the 0.10 server until the M4 release.

## In-game assumptions to verify in M4 (unverified, set in M2 without game access)
- `EventFramework.EventState1` (else `EventState2`) holds the dialogue's event; its `ObjectId` finds the speaking NPC.
- Handler types in `LineCandidateSource`: quest 0x0001 (row = `EventId.Id`), DefaultTalk 0x0009 (row = `Id & 0xFFFF`,
  key `DefaultTalk/<row>/<column>`, one column per box), CustomTalk 0x000B; sheet dirs `quest/<NNN>/<Quest.Id>` and
  `custom/<NNN>/<CustomTalk.Name>` in folders of 100; script text in column 1.
- `ISeStringEvaluator` resolves name and gender macros so row keys match across clients and languages; a row spread
  over several boxes resolves by containment; the event wraps the cutscene (same eventKey before and after a skip).
- `PreventOriginal()` suppresses the Talk advance, the SelectString/CutSceneSelectString pick and SelectYesno Yes;
  the synthetic Talk click passes PreReceiveEvent; controller confirm is `InputReceived` InputId 1 on Talk and
  `ListItemClick` on choices; `FireCallbackInt(index)` picks an option, `FireCallbackInt(0)` answers Yes.
- SelectYesno during `OccupiedInCutSceneEvent`/`WatchingCutscene` is the skip prompt (params Yes 0 / No 1); Talk raises
  PostRefresh per box; choice options are filled at PostSetup.
- Non-101 upgrade detection against the real 0.10 server / reverse proxy.

## Git-Remotes
- `origin` → privates GitLab, Projekt `echotools/echosync` (Hauptremote, hierhin pushen).
- `github` → `https://github.com/RenNagasaki/Echosync.git`: Nur-Lese-Spiegel, den der CI-Job `mirror-to-github` (`.gitlab-ci.yml`) bei jedem Push auf den Default-Branch `main` oder einem Tag als Snapshot befüllt (seit 2026-11-23: ein elternloser Commit des aktuellen Baums, keine Historie; `privacy-gate` im `tree`-Modus; alte Refs auf GitHub behalten die alte Historie; nie `--mirror`, sonst gehen GitHub-Release-Tags verloren). Nicht direkt nach GitHub pushen: der Job pusht mit `--force` und überschreibt das.
