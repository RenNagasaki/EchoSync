# Cutscene row keys from the echodata cutscene text lookup

Implementation plan: [2026-12-21-cutscene-row-keys](../plans/2026-12-21-cutscene-row-keys.md)

## Goal

Cutscene and quest Talk lines that the speaking NPC's ENpcData does not cover (no NPC during cutscenes, ARR
cutscene Talk from `quest/*`) get a row key from echodata's cutscene text lookup, independent of the character's
gender and name. Members on the new version then group such lines by `lineKey` instead of splitting by text hash
(Backlog item "Cutscene lines with gender-dependent text get no row key", now roadmap M5).

## Starting point

- Row keys come only from `LineCandidateSource` (ENpcData of `DialogueContext.NpcBaseId` via echodata
  `NpcDialogueLookup`); `SyncClient.Identify` calls `LineIdentity.ResolveRowKey` (exact, then unique containment).
  Without an NPC there are no candidates, so cutscene lines carry only a `textHash`, and two same-language members
  with different genders split.
- echodata `21a73cb` (on GitHub and GitLab `main` since 2026-12-21) adds, in namespace `EchoData.Dialogue`
  (folders `Dialogue/Cutscene`, `Dialogue/Text`; folders are not namespaces), `CutsceneTextShare.Acquire`,
  `ICutsceneTextLookup` (`FindRowKeys*`/`FindRowKeysForPage*`, `EntryCount`), `DialogueText.Normalize`,
  `PlayerName`, and in namespace `EchoData.Sharing` `IDataShare`, `SharedBuildRegistry`. API and failure modes: `echodata/EchoData/Dialogue/CLAUDE.md` > Cutscene text lookup,
  `echodata/EchoData/Sharing/CLAUDE.md`. Echosync pins `cc86ca5`.
- `Echosync.Core` is plain net10.0 without an echodata reference; `LineIdentity.Normalize` is its own copy of
  the normalizer, which lacks echodata's hyphenation rule (`-` before a lone `\r` dropped).
- `ICutsceneTextLookup` exposes a Lumina `Language` property; `CutsceneTextShare.Acquire` takes Lumina
  `GameData`/`Language`. Lumina is only available to the plugin project (Dalamud), not to Core or its tests.

## Scope

- echodata pointer `cc86ca5` -> `21a73cb`.
- Core references echodata; `LineIdentity.Normalize` delegates to `DialogueText.Normalize`, the own copy and the
  duplicate name split go (developer decision 2026-12-21). `textHash` changes only for lines with the game's
  hyphenation (reviewed line by line, review 2026-12-21).
- Core port for the index with BCL types only (`ICutsceneTextIndex`: normalized exact lookup, normalized page
  lookup, entry count), a source interface `ICutsceneTextIndexSource` and its holder implementation that exposes
  the index once its build task completed successfully (fail-open while building, faulted or cancelled) and logs
  the outcome exactly once.
- Core cutscene row key resolver, used by `SyncClient.Identify` for `LineKind.Line` when the NPC candidates give
  no row key, for every Talk line (also outside cutscene flags; developer decision 2026-12-21). Rules (developer
  decision 2026-12-21, sharpened by the review): exact lookup first; on a miss the page lookup (echodata "page" =
  one Talk box), intersected with the continuation set when that intersection is not empty. The continuation
  set comes only from the previous Talk box's page path; an exact hit, an NPC-keyed line, a choice line, a
  missing index or a dialogue enter/exit clears it. One distinct key -> that key; several -> keep those in the
  "row key sheet path" (key up to its last `/`) of the dialogue's last resolved Talk row key (NPC or cutscene),
  take it if exactly one remains; otherwise no key.
- Plugin: `DalamudDataShare` (`IDataShare` over `GetOrCreateData`/`RelinquishData`), one `SharedBuildRegistry`
  per plugin instance created in `Plugin` (no static), `CutsceneTextShare.Acquire(registry, share,
  dataManager.GameData, dataManager.Language.ToLumina())` at plugin load (developer decision 2026-12-21), async
  adapter `ICutsceneTextLookup` -> Core port, handle released in `Plugin.Dispose` without being able to abort the
  rest of the unload.
- Docs: project `CLAUDE.md`, `README.md` (memory note), `docs/protocol-v2.md` (normalization rule, second row key source), new open in-game
  cases and mixed-state rows in `docs/release-testplan.md`, roadmap tick.

## Out of scope

- echodata changes (index rules, unindexed macro rows: echodata Backlog "Evaluate the remaining text macros").
- Echokraut changes; sharing the index with Echokraut happens through the tag once Echokraut acquires it.
- Speaker-based disambiguation with `DisplayedSpeakers`/`KeySpeaker` (not decided; the same-sheet rule is the
  only tie-breaker).
- Choice lines and the skip prompt (choice rows are not in the index).
- Running the new in-game cases, any release, tag or push; server code and protocol message changes (only the
  normalization and row key source text of `docs/protocol-v2.md` is updated).

## Acceptance criteria

- [x] The echodata gitlink is `21a73cb432d0caa7b6b973e2982c2ae5c8a96140` and
      `git -C echodata merge-base --is-ancestor 21a73cb origin/main` succeeds after a fetch from GitHub.
- [x] `LineIdentity` has no own whitespace/name normalization; `Normalize` returns `DialogueText.Normalize`
      output; tests show `ver-\rnachl` -> `vernachl` and `-\r\n` keeps the hyphen; the former normalize, hash
      and resolve tests keep their expected values.
- [x] `Echosync.Core` and `Echosync.Core.Tests` compile without a Lumina reference; the Core port uses BCL
      types only.
- [x] Resolver tests (fake index) cover: exact unique hit; exact miss + unique page hit; continuation box
      resolved by intersection with the previous box's page hits; an exact hit does not seed a continuation;
      an NPC-keyed line and a choice line clear the continuation; several hits narrowed by the last sheet path
      (from an NPC key and from a cutscene key); two hits left in that sheet path -> no key; duplicate keys in
      one hit list count once; a `DefaultTalk/<row>/<column>` NPC key does not narrow quest keys; empty text
      -> no key; index pending, faulted or cancelled -> no key; index becomes ready between two lines ->
      second line keyed, no stale continuation; reset on dialogue enter/exit drops continuation and sheet path.
- [x] Holder tests: pending -> null; completed -> index and one `Info` line with the entry count; faulted ->
      null and one `Error` with the base exception message; cancelled -> null and one `Info`; after `Dispose`
      a later completion logs nothing and throws nothing; the continuation reads `build.Exception` (observed).
- [x] `SyncClient` tests show: an NPC row key wins over the index; a Talk line without NPC key sends the
      `lineKey` of the index key; choice lines never consult the index. An integration test with the real
      `LineIdentity`, real server and two clients with different character names sends the same `lineKey`
      for a gender-dependent line pair and gets one `release` per client after both are ready.
- [x] `Plugin` creates one `SharedBuildRegistry` (instance field), acquires the handle once, releases it in
      `Dispose` after the sync client inside try/catch (a throwing release is logged and windows and
      KamiToolKit are still disposed); a throwing `Acquire` is logged and the plugin runs with
      `NoCutsceneRowKeys`; no static registry or share; logs contain no player names or line texts.
- [x] `docs/protocol-v2.md` states the hyphenation rule and the cutscene index as second row key source.
- [x] `README.md` states the memory cost for versions after 1.0.0.1.
- [x] `docs/release-testplan.md` has the open in-game cases listed in the plan (T5) and the mixed-version rows
      below in its new section "Next plugin release: cutscene row keys" (developer decision 2026-12-21).
- [x] Project `CLAUDE.md` describes the index wiring, the resolver rules, known limits and the new echodata
      pin; roadmap M5 task ticked.
- [x] Green `VERIFY_LEVEL=quick node .claude/verify.js` on the final plan tree.

Mixed-version matrix (server unchanged, grouping per `SyncChannel.ComputeGroups`; same dialogue, world,
territory, instance, `npcKey`, `eventKey`):

| Members on the line | Same language | Expected |
|---|---|---|
| 1.0.0.1 + 1.0.0.1 | no key, textHash | as today: same gender together, different gender split |
| 1.0.0.1 + new (key K) | B's key group merges into A's index group (same lineIndex), split by textHash | same gender together, different gender split (no regression); any line with hyphenation (NPC lines too) splits even with the same gender (new hash) |
| new (K) + new (K) | key group K | together across genders and names (goal) |
| new (K, female) + new (K, male) + 1.0.0.1 | the key group merges into the 1.0.0.1 index group, split by textHash | the two new members are NOT together (as today): the goal holds only without key-less members on the same line; known limitation |
| new (K) + new (no key: ambiguous, unindexed row, index still building) | the key group merges into the key-less member's index group, split by textHash | as today |
| new DE (K) + new FR (K) | key group K regardless of language | together while both see the same number of Talk boxes (existing rule) |
| new (K) + new (K), different `npcKey` | key group includes `npcKey` | split (existing behaviour) |

Known limit (accepted, checked in game by T18): after the last box of a row split over several Talk boxes the
continuation is still that row, so a following short line that the index lacks and that occurs inside that row
can get the same `lineKey`; echodata does not tell whether a box ends a row.

## Post-merge checks

- The origin/main pipeline after the developer's push is green (qualified CI, `ci-verify: full`).

## Open questions

None. Decided 2026-12-21: the new open in-game cases go into a new section "Next plugin release: cutscene row
keys" of `docs/release-testplan.md`; the memory cost is documented for users in `README.md` as well.
