# M0 foundation: green build on current KTK, main branch, CI build and test

Implementation plan: [2026-12-13-foundation](../plans/2026-12-13-foundation.md)

## Goal

Get Echosync back to a green, CI-checked baseline so the revival milestones (M1 server and protocol v2,
M2 client core, M3 KamiToolKit UI) can start from a working tree. Part of the session decisions of
2026-12-13 (`.claude/sessions/2026-12-13_wird-zeit-das-plugin-mal.md`).

## Starting point

- The submodule pointers are staged at KamiToolKit `ed99707` / Echotools `9b3f553`. KamiToolKit reorganised its
  namespaces (`KamiToolKit.Nodes` -> `KamiToolKit.UI.Nodes`, `NativeAddon` in `KamiToolKit.Core.Primitives.NativeAddon`,
  controllers in `KamiToolKit.Services.Controllers`, ...). `VERIFY_LEVEL=quick node .claude/verify.js` fails with 26 CS0234/CS0246 errors,
  all in `Echosync/Windows/Native/*`.
- `Plugin.cs` still constructs the legacy ImGui windows `Windows/ConfigWindow.cs` and `Windows/ReadyStateWindow.cs`
  (never drawn; `ReadyStateWindow` loads a texture).
- The local branch was renamed `master` -> `main` on 2026-12-13; GitLab and the GitHub mirror still use `master`.
  `.github/workflows/build-server-image.yml` triggers on `master`.
- `.gitlab-ci.yml` only has `privacy-gate` and `mirror-to-github`; no build or test job. `.claude/verify.js` is gitignored
  (machine-local), so CI cannot call it.

## Scope

- Bump both submodule pointers together (staged in the main checkout's index) and adapt the plugin's `using`
  directives and any renamed KamiToolKit API so the full solution builds.
- Delete `Windows/ConfigWindow.cs` and `Windows/ReadyStateWindow.cs`, their wiring in `Plugin.cs`, constructor
  services left unused (`ITextureProvider`, `IDataManager` if unused afterwards) and code only those windows used
  (`AddonTalkHelper.AddonPos/AddonWidth/AddonScale/OnDialogueVisibilityChanged`, `Configuration.IsConfigWindowMovable`,
  `Loc` keys referenced nowhere else).
- `.github/workflows/build-server-image.yml`: until M4 no automatic image publish on branch pushes. Trigger on tags
  `server-v*` and `workflow_dispatch` only (plugin hotfix tags `v*` must not publish the unreleased server) (the snapshot mirror would otherwise publish every server change, including the
  unreleased v2 server of M1, as `:latest`).
- `.gitlab-ci.yml`: stage `verify` before `privacy`, job `verify` with `rules` `$CI_COMMIT_BRANCH` and `$CI_COMMIT_TAG`
  (so it exists in every pipeline where `privacy-gate`/`mirror-to-github` run), image `mcr.microsoft.com/dotnet/sdk:10.0`
  plus `nodejs` (apt), `GIT_SUBMODULE_STRATEGY: normal`. Steps mirror `.claude/verify.js`: the hook test
  `node .claude/hooks/dalamud-log-method-warn.test.js`, then `dotnet build Echosync.sln` and `dotnet test --no-build`
  (Debug, `-p:Platform=x64`, `-p:EnableWindowsTargeting=true`, `-m:$(( $(nproc) * 8 / 10 ))` at least 1). Dalamud
  references: `curl -fsSL https://goatcorp.github.io/dalamud-distrib/latest.zip` (external service named here per the
  dependency rule, same unpinned source as the Echokraut release pipeline) into `DALAMUD_HOME`; the job logs the zip's
  sha256 and the `Dalamud.dll` version. `privacy-gate` gets `needs: [verify]`, `mirror-to-github` gets
  `needs: [verify, privacy-gate]` (`needs` replaces stage ordering, the mirror must still wait for the gate).
- `CLAUDE.md`: pointer pins, KamiToolKit namespace map, branch name, CI section updated.

## Out of scope

- Any behaviour change of sync, server or UI (M1-M3).
- Setting the `ci-verify: full` marker: the developer decides after a green pipeline (rules/verify.md).
- Switching the default branch on GitLab and GitHub and pushing `main`: the developer does it (Post-merge checks).
- `docs/project.yml`: the portal only reads the GitLab group `private`; echosync lives in `echotools`.

## Acceptance criteria

- [x] `VERIFY_LEVEL=quick node .claude/verify.js` green on the final tree, with `git ls-tree HEAD KamiToolKit Echotools` (after the commit) or `git diff --cached` showing KamiToolKit `ed99707` and Echotools `9b3f553`.
- [x] CI-equivalent build green before the commit: `dotnet build Echosync.sln -c Debug -p:Platform=x64` with `DALAMUD_HOME` set to the extracted `dalamud-distrib/latest.zip` (sha256 and Dalamud version noted in the plan's verification log).
- [x] `grep -rnwE "ConfigWindow|ReadyStateWindow|ImGui|Dalamud\.Interface\.Windowing" Echosync --include=*.cs --exclude-dir=obj --exclude-dir=bin` prints nothing.
- [x] `.gitlab-ci.yml` contains the `verify` job and the `needs` of Scope; `glab ci lint` reports it valid.
- [x] `.github/workflows/build-server-image.yml` has no branch trigger; only tags `server-v*` and `workflow_dispatch`.
- [x] `CLAUDE.md` names the new submodule pins, the namespace map, the `main` branch and the CI verify job.

## Post-merge checks

Ordered steps for the developer, reported back after each:
1. Confirm the GitHub token used by `mirror-to-github` may push workflow files (`Workflows: write`); otherwise the
   mirror push of the changed workflow is rejected.
2. On GitLab: push `main`, protect `main` (protected variables such as the GitHub token are only exposed on
   protected branches), switch the default branch to `main`, start a pipeline (`glab ci run -b main`), then delete
   `master` there. Locally: `git branch -u origin/main`.
3. First pipeline on `main`: `verify` green, `privacy-gate` and `mirror-to-github` ran after it.
4. GitHub: snapshot landed on `main`; switch the GitHub default branch to `main`; no image was published.
5. Then tick the M0 roadmap tasks "Default branch `main` everywhere" and "GitLab CI runs build and tests" on `main`.
6. In-game smoke test: plugin loads, `/es` opens the native window, Talk counter appears, unload without "not disposed" warnings.

## Open questions

None.
