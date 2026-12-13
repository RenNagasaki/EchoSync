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

- `Echosync/` - Dalamud plugin (still speaks protocol v1 via `Echosync-Data/SyncMessages.cs` until M2).
- `Echosync-Data/` - shared contracts. `Protocol/` holds protocol v2: message records, source-generated
  `ProtocolJsonContext`, `ProtocolCodec` (flat JSON with `type` discriminator, 4 KiB limit, `badMessage` on any
  malformed input), `ProtocolLimits`, close codes. `SyncMessages.cs` is the v1 enum, removed with M2.
- `Echosync-Server/` - server, protocol v2 (spec: `docs/protocol-v2.md`, binding):
  - `Sync/` - pure, clock-driven engine (`ISyncEngine`: `Join`, `Handle`, `Disconnect`, `Tick`, `GetChannels`).
    Registry with atomic create/remove, PBKDF2 passwords, one lock per channel (a channel switch locks both in
    ordinal name order). Outputs are enqueued to `ISyncClient`s under the channel lock in engine order.
    Rule constants in `SyncConstants`; the empty-channel delay in `SyncEngineOptions`.
  - `Hosting/` - Kestrel host (`EchosyncServerHost.Build`), `/ws` endpoint, `/main` closes v1 clients with 1008,
    `ProtocolSession` enforces the connection rules, `WebSocketConnection` = bounded send queue + idle close,
    `JoinThrottle` per client IP, forwarded headers only from configured proxies, 1 s `SyncTickService`,
    console commands (reader stops when stdin returns null). Options: section `Echosync` (`EchosyncServerOptions`).
  - `Bot/` - in-process test bot on the engine API (`bot <channel> <password> [delayMs]`).
  - `Logging/` - daily file logger; never log display names or passwords.
- `Echosync-Server.Tests/` - xunit: `Protocol/`, `Sync/` (engine rules, injected `TimeProvider`), `Hosting/`
  (integration over real `ClientWebSocket`, app on port 0, options shortened per test).
- The ghcr image is published only on `server-v*` tags; `:latest` stays the 0.10 server until the M4 release.

## Git-Remotes
- `origin` → privates GitLab, Projekt `echotools/echosync` (Hauptremote, hierhin pushen).
- `github` → `https://github.com/RenNagasaki/Echosync.git`: Nur-Lese-Spiegel, den der CI-Job `mirror-to-github` (`.gitlab-ci.yml`) bei jedem Push auf den Default-Branch `main` oder einem Tag als Snapshot befüllt (seit 2026-11-23: ein elternloser Commit des aktuellen Baums, keine Historie; `privacy-gate` im `tree`-Modus; alte Refs auf GitHub behalten die alte Historie; nie `--mirror`, sonst gehen GitHub-Release-Tags verloren). Nicht direkt nach GitHub pushen: der Job pusht mit `--force` und überschreibt das.
