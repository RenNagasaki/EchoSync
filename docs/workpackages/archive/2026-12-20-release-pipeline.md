# Release pipeline through the shared Echotools release tool

Implementation plan: [2026-12-20-release-pipeline](../plans/2026-12-20-release-pipeline.md)

## Goal

Echosync plugin releases run through a GitLab tag pipeline like Echokraut's (`../echokraut/docs/claude/release-pipeline.md`):
a plugin tag builds and checks the Release zip, a manual job publishes the GitHub release and writes the version into the
pluginmaster testing channel, and the daily promote schedule moves it to stable after 3 days. The release logic lives
once, in a plugin-agnostic release tool in Echotools, used by Echokraut and Echosync through the Echotools submodule.
The first release through the pipeline is Echosync 1.0.0.1.

Developer decisions (2026-12-20):
- First pipeline release is `1.0.0.1`. Tag `1.0.0.0` is already mirrored to GitHub at `cf7fff2` and stays without a
  release (the mirror never moves an existing GitHub tag).
- Testing channel plus `pluginmaster-promote` after 3 days, like Echokraut.
- `Echokraut.ReleaseTool` moves to Echotools as a shared project; Echokraut switches to it in this plan.
- Echosync takes the tool through an Echotools pointer bump. That bump also moves KamiToolKit from `15ef2f4` to
  `2e5f35e` (Echotools `6a4351f`); the UI cases run again in game before 1.0.0.1.
- The first Echosync pipeline release writes testing and stable at once (`RELEASE_ALSO_STABLE=1`,
  `pluginmaster-beta --also-stable`): stable still holds 0.10.0.0 with API 14, which does not load, while Discord
  announces 1.0 at publish. Later releases use testing plus promote.

## Starting point

- Echosync `main` = `cf7fff2` (pushed), tag `1.0.0.0` on GitLab and GitHub, no GitHub release `1.0.0.0` (no draft).
  CI: `verify`, `privacy-gate`, `mirror-to-github`, `site-check`, `github-about`; no release jobs. Pluginmaster entry
  Echosync: `AssemblyVersion`/`TestingAssemblyVersion` 0.10.0.0, `DalamudApiLevel` 14, asset `Echosync.zip`, no rollout file.
- Echokraut `main` = `d39f4e4`: `Echokraut.ReleaseTool` + `Echokraut.ReleaseTool.Tests` (commands `check-inputs`,
  `github-release`, `pluginmaster-beta`, `pluginmaster-promote`), jobs `release-build`, `github-release`,
  `pluginmaster-promote` and the hidden `.pluginmaster-git` helpers in `.gitlab-ci.yml`; a daily schedule on `main`
  with `PLUGINMASTER_PROMOTE=1`. `pluginmaster-promote` already promotes every rollout file in the pluginmaster repo,
  not only Echokraut's.
- Echokraut-specific parts of the tool: `check-inputs` checks `Resources/Changelogs/v<tag>_{EN,DE}.txt` and their
  `EmbeddedResource` lines, `Testing/checklist.json`, and `Echokraut.dll`/`Echokraut.json` in the zip; `github-release`
  builds the body from the EN/DE text changelogs. Asset name is always `latest.zip`.
- Echotools `main` = `6a4351f` (KamiToolKit `2e5f35e`); Echosync and Echokraut both pin `f8047e5` (KamiToolKit `15ef2f4`).
  Echotools CI: `privacy-gate`, `mirror-to-github`, `github-about`; tests in `Echotools.Tests`, check command `.claude/verify.js`.
- Echosync changelog: one file `Echosync/Changelog.md`, first line `# Echosync <version>`, replaced per release.
  `tools/release/check-plugin-zip.js` checks InternalName, AssemblyVersion, RepoUrl and that no `Lumina*.dll` is bundled.

## Scope

1. **Echotools:** projects `ReleaseTool/` and `ReleaseTool.Tests/` (`Echotools.ReleaseTool`), moved from Echokraut
   and made plugin-agnostic (`--plugin`, two changelog modes, optional checklist, per-plugin release title,
   `--also-stable`); a CI `verify` job that runs the tool tests before the mirror; the CI template
   `ci/plugin-release.gitlab-ci.yml` (hidden jobs for ref check, build, GitHub release, promote, pluginmaster helpers).
2. **Echokraut:** delete its tool, Echotools pointer bump (KamiToolKit `2e5f35e`, build fixed if needed), jobs through
   the template with unchanged behaviour, docs.
3. **Echosync:** Echotools pointer bump (build fixed if needed), release jobs through the template, ref check in
   `verify`, version `1.0.0.1`, asset `latest.zip`, release test plan rewritten (UI rerun block, matrix, order,
   rollback, S2), `CLAUDE.md`.

Details per task in the implementation plan.

## Out of scope

- Server releases (`server-v*` tags, ghcr workflow) stay as they are.
- The release window itself (`server-v2.0.0`, public server pin switch, S1, S2): continues in this session after the plan.
- Running the in-game UI rerun cases (developer, before tagging 1.0.0.1); Echokraut's UI check for KamiToolKit
  `2e5f35e` happens before its next tag.
- The manual pluginmaster commit for IconUrl on `main` (release window step, pluginmaster repo).
- Creating CI variables, tokens and the trigger token for Echosync (developer; this plan lists them).
- Moving Echokraut's promote schedule elsewhere.
- Echokraut's orphaned plan `2026-12-11-npc-identity-suggestions` (shares `Echokraut.sln`; not touched beyond removing
  the two ReleaseTool projects).

## Acceptance criteria

- [x] Echotools (local `main`, T1 merged) has `ReleaseTool/`, `ReleaseTool.Tests/`, `ci/plugin-release.gitlab-ci.yml`
      and a CI `verify` job before the mirror; `grep -rn Echokraut ReleaseTool ci` is empty; Echotools verify green.
- [x] The tool tests listed in the plan's "Tests to add" exist and pass, and every moved Echokraut-mode test passes
      with its expectation unchanged.
- [x] Echokraut builds and tests green on the new Echotools pointer without `Echokraut.ReleaseTool*`; `glab ci lint`
      passes on a scratch copy with the template inlined; the before/after comparison of the merged YAML of its three
      release jobs differs only in the listed points (T2 report).
- [x] Echosync points Echotools at the T1 commit; `VERIFY_LEVEL=quick node .claude/verify.js` green; `glab ci lint`
      passes on a scratch copy with the template inlined; its merged YAML shows `release-build`/`github-release` only
      under the four-number tag rule.
- [x] The `release-build` script lines run locally on a clean Echosync tree: `check-inputs` for tag `1.0.0.1` passes
      with API level 15 and `check-plugin-zip.js` reports ok.
- [x] `docs/release-testplan.md` has the UI rerun block, the updated matrix, the new section 6 order, rollback and
      S2; `CLAUDE.md` CI, Release and Submodules match.
- [x] Roadmap task "Release pipeline: testing channel and promote through the shared Echotools release tool" ticked.

## Post-merge checks

- Developer pushes Echotools; its pipeline (verify, privacy-gate, mirror-to-github) is green and
  `git ls-remote https://github.com/RenNagasaki/Echotools.git refs/heads/main` shows the T1 commit.
- Only then the developer pushes Echokraut and Echosync; their `main` pipelines are green and `glab ci lint` passes on
  the real files (include resolved from GitLab).
- Developer runs Echokraut's promote schedule once by hand: the job log shows `nothing to promote` or a promotion,
  not a build or clone error.

## Open questions

None.
