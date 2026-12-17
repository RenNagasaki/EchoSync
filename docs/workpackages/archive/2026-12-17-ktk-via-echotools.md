# Plugin takes KamiToolKit through the Echotools submodule (no root KamiToolKit)

Implementation plan: [2026-12-17-ktk-via-echotools](../plans/2026-12-17-ktk-via-echotools.md)

## Goal

Echosync stops carrying its own root `KamiToolKit` submodule and builds against `Echotools/KamiToolKit`, so Echotools
pins the one KamiToolKit version for every plugin and a KamiToolKit bump is a single Echotools pointer move. Same
layout change as Echokraut plan `2026-12-17-ktk-via-echotools` (merged there as `331f8a9`). In the same step the
Echotools pointer moves to `f8047e5` (Echokraut's pin), which brings KamiToolKit `15ef2f4` (developer decision
2026-12-17: one KamiToolKit version across both plugins).

## Starting point

- Submodules: `KamiToolKit` (root, `ed99707`), `Echotools` (`8dbd19a`, its nested `KamiToolKit` gitlink also
  `ed99707`), `echodata` (`e7c08e8` in HEAD; the main checkout's index has an unrelated staged move to `df9ff1f`).
- Root copy referenced by `Echosync.sln` line 14 (project `KamiToolKit`, GUID `{3C2453E0-19BB-480F-9F84-66654501CD68}`,
  not nested in a solution folder) and by `Echosync/Echosync.csproj` line 23 (`..\KamiToolKit\KamiToolKit.csproj`).
  The sln has a solution folder `Echotools` `{C8200D7B-9960-DD89-7DEB-8237A04214D6}` that today nests only `UI`.
- `Echotools/UI/UI.csproj` prefers `..\..\KamiToolKit` when it exists and falls back to `Echotools/KamiToolKit`, so
  without a root copy it uses the nested one. It lives in the Echotools repo and is not changed here.
- Echotools `f8047e5` (on GitHub `main`, descendant of `8dbd19a`): KamiToolKit `ed99707 -> 15ef2f4` and Echotools/UI
  usings adapted. KamiToolKit `15ef2f4` moved namespaces (`KamiToolKit.UI.Nodes.ComponentNode` ->
  `KamiToolKit.UI.Nodes.Components`, `KamiToolKit.Core.Primitives.<Type>` (NodeBase, NativeAddon, ComponentNode) ->
  `KamiToolKit.Core.Primitives`) and renamed the `AddonController` init callbacks (Echokraut's bump `1b9cc83`:
  `OnSetup`/`OnUpdate` -> `OnPostSetup`/`OnPostUpdate`). Echosync files using the old names: all under
  `Echosync/Windows/Native/` (`MainWindow`, `LogWindow`, `NativeNodes`, `SyncOverlayPanel`, `OwnWindowHitTest`,
  `SyncOverlayController`, `LiveText`) and `Echosync/Plugin.cs` (`CloseIfOpen(KamiToolKit.Core.Primitives.NativeAddon.NativeAddon)`,
  already in HEAD).
- KamiToolKit `15ef2f4` `AddonEventController` skips `OnFinalize`/update/refresh/draw callbacks while
  `!args.Addon.IsReady` (only PreSetup/PostSetup always run) and registers listeners only for handlers that are set.
  `SyncOverlayController` relies on `OnFinalize` -> `SyncOverlayPanel.Detach`; so the overlay detach is a runtime
  change that only an in-game run can prove.
- CI: job `verify` uses `GIT_SUBMODULE_STRATEGY: normal` (not recursive), so it would not clone
  `Echotools/KamiToolKit`. `privacy-gate`/`mirror-to-github` need no submodules. No sonar setup in this repo.
  `.github/workflows/build-server-image.yml` and `Echosync-Server/Dockerfile` do not use KamiToolKit.
- `.claude/verify.js` (gitignored, machine-local) checks the marker `KamiToolKit/KamiToolKit.csproj` and hints
  `git submodule update --init` (not recursive).
- `CLAUDE.md` section "Submodules" says "Bump both together", names a stale Echotools pin `9b3f553` (real: `8dbd19a`)
  and lists the `ed99707` namespace map. `CLAUDE.md` `release-check` lists `.gitlab-ci.yml` as a live file.
- `docs/release-testplan.md` (release plan) uses `git submodule status`, which no longer shows the nested KamiToolKit
  without `--recursive`.
- The orphaned release plan `2026-12-14-release` held `Echosync/**`; its claims were narrowed on 2026-12-17 (developer
  decision) to free `Echosync/Echosync.csproj`, `Echosync/packages.lock.json`, `Echosync/Windows/**` and
  `Echosync/Plugin.cs`. Its uncommitted work (`SkipPromptAdapter.cs`, `Plugin.cs`, release docs) sits in the main
  checkout; release fixes in these files wait until this plan merges.

## Scope

- In the plan worktree: `git submodule update --init --recursive`, move `Echotools` to `f8047e5` (pointer move only,
  then `git submodule update --recursive Echotools` so `Echotools/KamiToolKit` is `15ef2f4`), `git rm KamiToolKit`
  (gitlink, folder, `.gitmodules` entry). The common git dir keeps `modules/KamiToolKit`; harmless, stays.
- `Echosync.sln`: project path `Echotools\KamiToolKit\KamiToolKit.csproj`, same GUID, nested under the `Echotools`
  solution folder. `Echosync/Echosync.csproj`: ProjectReference `..\Echotools\KamiToolKit\KamiToolKit.csproj`.
- Migrate `Echosync/Windows/Native/*` and the one type path in `Echosync/Plugin.cs` to KamiToolKit `15ef2f4`
  (namespaces, renamed `AddonController` callbacks `OnSetup`/`OnUpdate` -> `OnPostSetup`/`OnPostUpdate`, any further
  compile break inside the claimed files). No intended code-level behaviour change; KamiToolKit's own runtime changes
  (e.g. `OnFinalize` only while the addon is ready) are handed to the release plan's in-game run.
- Main checkout around `plan-cli merge` (developer decision 2026-12-17): stash the release plan's uncommitted work
  (only `Echosync/Plugin.cs` and the staged echodata pointer, by pathspec), merge, `git stash pop --index`, resolve a
  possible conflict in `Plugin.cs` (`CloseIfOpen` vs. the release plan's ctor change) by keeping both sides. Ask the
  developer for the stash and the root `KamiToolKit/` deletion together with the merge OK (verify-on-stop hits the
  guard while the leftover exists).
- Build guard: new root `Directory.Build.targets`, target `NoRootKamiToolKit` (BeforeTargets="BeforeBuild"), `<Error>`
  when `$(MSBuildThisFileDirectory)KamiToolKit` exists, text naming the found path and the fix; same file content as
  Echokraut's. Why: a leftover root folder in an old checkout would make `UI.csproj` pick it while Echosync uses the
  nested one (two incompatible KamiToolKit assemblies).
- `Echosync/packages.lock.json`: expected unchanged (lock files hold project names, and `KamiToolKit.csproj` is the
  same at `ed99707` and `15ef2f4`); any diff: stop and investigate.
- `.gitlab-ci.yml` job `verify`: `GIT_SUBMODULE_STRATEGY: recursive`.
- Local `.claude/verify.js` (plan worktree copy and main checkout copy): marker
  `Echotools/KamiToolKit/KamiToolKit.csproj` instead of the root one, hint `git submodule update --init --recursive`,
  precondition that fails fast when a root `KamiToolKit/` exists. In the main checkout the marker and precondition
  change only right after the merge (until then the main checkout still has the root submodule).
- `CLAUDE.md` (see the plan's doc artifacts).
- Build proof before the merge: a fresh recursive clone of the plan branch builds and tests Release.

## Out of scope

- KamiToolKit versions beyond `15ef2f4` (Echotools `f8047e5` is the target pin).
- Any edit inside a submodule, including `Echotools/UI/UI.csproj`: its condition and comment are simplified later in
  its own Echotools session, once no plugin has a root KamiToolKit.
- Echokraut changes; the release plan's own work (skip adapter, test plan, `Plugin.cs` changes); the staged echodata
  pointer move in the main checkout.
- Editing `docs/release-testplan.md` (claimed by the release plan): the in-game re-check of the native UI under
  KamiToolKit `15ef2f4` is handed to the release plan as a post-merge note.
- Changelog entry: none (`Echosync/Changelog.md` describes 1.0.0.0 user-visible changes; a dependency bump without a
  user-visible change gets none).

## Acceptance criteria

- [x] `git submodule status` lists no root `KamiToolKit`; `.gitmodules` has no KamiToolKit entry; `git ls-tree HEAD
  Echotools` shows `f8047e5`, and `git -C Echotools ls-tree HEAD KamiToolKit` shows `15ef2f4`.
- [x] `git grep -n "KamiToolKit[\\/]KamiToolKit.csproj" -- ':!docs/plans' ':!docs/workpackages' ':!CLAUDE.md'` shows only
  the sln line and the csproj ProjectReference, both with `Echotools\KamiToolKit`; the sln nests GUID `{3C2453E0-...}` under
  `{C8200D7B-...}`.
- [x] `grep -rnE "UI\.Nodes\.ComponentNode|Core\.Primitives\.(NodeBase|NativeAddon|ComponentNode)[.;]|OnSetup =|OnUpdate =" Echosync --include=*.cs --exclude-dir=obj --exclude-dir=bin`
  is empty; `Echosync.sln` Debug x64 builds with 0 errors.
- [x] Guard red/green with a realistic leftover: `dotnet restore Echosync.sln` first, then `rsync -a --exclude obj
  --exclude bin --exclude .git Echotools/KamiToolKit/ KamiToolKit/` at the root; `dotnet build Echotools/UI/UI.csproj`
  fails with the guard's message (naming the root path), and `dotnet build Echosync.sln` fails with it too (if the
  sln restore already fails, run with `--no-restore` and record the restore behaviour in the CLAUDE.md guard limits);
  after `rm -rf KamiToolKit` (only that copied folder) and a fresh restore both build.
- [x] `Echosync/obj/project.assets.json` and `Echotools/UI/obj/project.assets.json` both reference the same
  `.../Echotools/KamiToolKit/KamiToolKit.csproj`; no root `KamiToolKit/` exists.
- [x] `git diff --exit-code main -- Echosync/packages.lock.json` on the plan branch after the green rebuild.
- [x] Fresh clone proof (it fetches Echotools `f8047e5`, its KamiToolKit `15ef2f4` and echodata `e7c08e8` from the
  GitHub URLs in `.gitmodules`, so a pointer missing on GitHub fails here):
  `git -c protocol.file.allow=always clone --branch plan/ktk-via-echotools --recurse-submodules <main checkout>
  <scratchpad dir>` (submodule URLs from `.gitmodules`, i.e. GitHub), run with `DALAMUD_HOME=~/DalamudRef/dev/` and
  `DOTNET_ROOT_X64=~/.dotnet-x64`: `dotnet build Echosync.sln -c Release -p:Platform=x64 -m:<80 % cap>` and `dotnet test
  Echosync.sln -c Release -p:Platform=x64 --no-build` green (no test filter, like `.claude/verify.js`).
- [x] Plan worktree `.claude/verify.js` checks `Echotools/KamiToolKit`, names `--recursive`, fails fast (exit 3) on a
  root `KamiToolKit/`; green `VERIFY_LEVEL=quick node .claude/verify.js` on the final plan tree.
- [x] `.gitlab-ci.yml` job `verify` has `GIT_SUBMODULE_STRATEGY: recursive`; `glab ci lint` passes.
- [x] `CLAUDE.md` names `git submodule update --init --recursive`, the leftover-folder rule and guard limits, the pin
  as Echotools' KamiToolKit gitlink (`15ef2f4`, Echotools `f8047e5`), no "Bump both together", and the namespace map
  for `15ef2f4`; `wc -c CLAUDE.md` <= 25000.

## Post-merge checks

- Main checkout, right after `plan-cli merge` (covered by the merge OK, no second question): delete the leftover root
  `KamiToolKit/`, update Echotools recursively, restore the stashed release work, apply the marker/precondition change
  to its `.claude/verify.js`, green quick verify (plan step 13). Report stale `.claude/worktrees/agent-*` folders with a root copy; remove only on request.
- Release plan `2026-12-14-release`: tell the developer that the native UI now runs on KamiToolKit `15ef2f4` and the
  M3 UI checks (windows, overlay, inputs, unload) need an in-game re-run before the 1.0.0.0 release, in particular the
  overlay detach on Talk/SelectYesno close, zone change and unload (`OnFinalize` now skipped while the addon is not
  ready), and its uncommitted release work rebuilt against `15ef2f4`; `docs/release-testplan.md` should use
  `git submodule status --recursive`. Add these to the next prompt for that plan. Its claims can be widened back to
  `Echosync/**` after the merge.
- Before proposing the push: git-guard's release-check report (`.gitlab-ci.yml` is a live file) and the release check
  of the global rules (the change affects only CI and the build layout; no running client reads it).
- After the developer's push: the `verify` pipeline job log shows `Echotools/KamiToolKit` cloned and no root
  KamiToolKit, build and tests green.
- Other machines' checkouts (e.g. a Windows PC): after their pull, delete the leftover root `KamiToolKit/`, run
  `git submodule update --init --recursive`, give the gitignored `.claude/verify.js` the same change.
- Full `node .claude/verify.js` on `main` (no qualified CI) when the session's work is done.
- Next prompt for the Echotools session (simplify `UI.csproj` to always `../KamiToolKit` and fix its comment, now that
  neither plugin has a root KamiToolKit).

## Open questions

None.
