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

- `Echosync/` — Main Dalamud plugin project.
- `Echosync-Data/` — Data/assets submodule or folder.
- `Echosync-Server/` — Server-side component.
- `Data/` — Shared data.

## Git-Remotes
- `origin` → privates GitLab, Projekt `echotools/echosync` (Hauptremote, hierhin pushen).
- `github` → `https://github.com/RenNagasaki/Echosync.git`: Nur-Lese-Spiegel, den der CI-Job `mirror-to-github` (`.gitlab-ci.yml`) bei jedem Push auf den Default-Branch `main` oder einem Tag als Snapshot befüllt (seit 2026-11-23: ein elternloser Commit des aktuellen Baums, keine Historie; `privacy-gate` im `tree`-Modus; alte Refs auf GitHub behalten die alte Historie; nie `--mirror`, sonst gehen GitHub-Release-Tags verloren). Nicht direkt nach GitHub pushen: der Job pusht mit `--force` und überschreibt das.
