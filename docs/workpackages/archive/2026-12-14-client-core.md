# M2: client core

Implementation plan: [2026-12-14-client-core](../plans/2026-12-14-client-core.md)

## Goal

The plugin speaks protocol v2 (`docs/protocol-v2.md`, binding) with the server and syncs Talk lines, choices and the
cutscene skip prompt following the behaviour decided on 2026-12-13/14 (session files
`.claude/sessions/2026-12-13_wird-zeit-das-plugin-mal.md`, `.claude/sessions/2026-12-14_plan-and-implement-milestone-client.md`).
The sync logic lives in a plain `net10.0` library `Echosync.Core` that is tested without Dalamud; the plugin keeps only
the game memory reads and writes. A lost release, a dead server or a disabled plugin never blocks the player's dialogue
(fail-open). Two protocol gaps found in planning are closed in the same milestone: diverging choice branches rejoin
through a language-independent line key, and a synced skip waits for every participant of the event.
This covers all three M2 roadmap tasks and the added task "Protocol v2: lineKey grouping and synced skip barrier on
the server".

## Starting point

- `main` at 0cbd638 (M1). The server speaks v2 only; `/main` closes 0.10 clients with 1008. v2 is not released yet.
- Plugin (`Echosync/`, `net10.0-windows`, Dalamud.NET.Sdk 15): v1 client `Helper/SyncClientHelper.cs` on
  `WebSocketSharp.NetCore 1.0.1-alpha.4` with a blocking `Connect()`, string protocol `Echosync-Data/SyncMessages.cs`,
  `Helper/AddonTalkHelper.cs` (NPC id = `GameObjectId` of the target, no enter without a target, blocks clicks by
  setting `AtkEventType = 0`, which does not suppress the original handler per Echokraut's finding), `Helper/ClickHelper.cs`
  (synthetic Talk click), `Helper/EchokrautIpcClient.cs` (toolbar hit test), `Windows/Native/NativeConfigWindow*.cs`
  (config window with v1 fake debug buttons; text inputs fire per keystroke), `Windows/Native/ReadyStateTalkController.cs`.
- Server (M1): groups = participants with equal `lineIndex` + `kind` (+ `textHash` when all share a language);
  `release` and `groupState` already carry each recipient's own `lineIndex`; a skip group contains only members on a
  skip position, so the first skip presser is released alone (`Echosync-Server/Sync/SyncChannel.cs` `ComputeGroups`).
- FFXIVClientStructs offers `EventFramework.EventState1/EventState2` (`EventId` with `ContentId`/`EntryId`, `ObjectId`),
  `GameObject.BaseId`, `AddonSelectString`, `AddonCutSceneSelectString`, `AddonSelectYesno`; Dalamud offers
  `ISeStringEvaluator` and `IDataManager`. Which event state holds the dialogue's event, the handler type values and the
  sheet paths are not verified in game.

## Scope

1. **Protocol and server changes** (v2 changed in place, no version bump; `docs/protocol-v2.md`, `Echosync-Data/Protocol`,
   `Echosync-Server/Sync`):
   - `line` gets an optional field `lineKey`: omitted when unknown, otherwise 1-64 characters (`""` or longer is a
     `badMessage`). Position = (`lineIndex`, `kind`, `textHash`, `lineKey`). The server bot relays `lineKey` unchanged.
   - Grouping: a participant whose position has a `lineKey` belongs to the group (area, `npcKey`, `eventKey`, `kind`,
     `lineKey`) regardless of `lineIndex` and language. Exception (mixed key presence): a key group whose members all
     share one `lineIndex` merges into the group of participants without `lineKey` on that `lineIndex`/`kind`, when
     such a group exists (all within the same area, `npcKey` and `eventKey`). Mixed-language members split at the end
     of a row whose Talk box count differs per language (documented limitation). A participant without `lineKey` keeps the M1 rule (`lineIndex` + `kind`; `textHash` only when
     all participants of that index group share a language, counting only the members of that index group).
     `ready`, `continueWithoutWaiting`, `release` and `groupState` keep using each member's own `lineIndex`/`kind`.
   - Rejoin is voluntary (developer decision 2026-12-14): the server never holds an ahead member. Members on diverged
     branches meet again when the ahead member is still unreleased on a shared row when the others reach it; a member
     that readies first is released alone and stays ahead. This limitation is written into the spec.
   - Synced skip (only when `cutsceneSkip` is `synced`): a skip group (area + `eventKey`, kind `skip`) keeps its members
     (participants on a skip position) and gets a separate waiting list: participants of the same area and `eventKey`
     whose position is a Talk or choice line (released on it or not) with a `lineIndex` not greater than the highest
     `lineIndex` of the skip members (a higher index counts as past the cutscene), excluding members already released
     from a skip position in that `eventKey` since their last `dialogueEnter`/`dialogueExit`. Complete = all members ready and the waiting list empty. Waiting participants are
     listed in the skip group's `groupState` with `ready: false`, are sent only their own line group's `groupState`,
     stay in their line group, are never released by the skip group, and a group lookup for a member finds only the
     group it is a member of. Continue-without-waiting from a ready skip member releases the ready skip members only.
     Members in a dialogue without a reported line are not participants and do not wait. Free skip is unchanged.
   - Start hold keeps `lineIndex` 0, kind `line`.
   - Size: client messages keep the 4 KiB limit; server messages are decoded by the client with a 64 KiB limit
     (`groupState`/`members` of large channels exceed 4 KiB).
2. **`Echosync.Core`** (new, `net10.0`, references `Echosync-Data`, no Dalamud, no new NuGet package) and
   **`Echosync.Core.Tests`** (xunit, same package versions as `Echosync-Server.Tests`), both in `Echosync.sln`.
3. **Transport** (`Echosync.Core/Transport`): `System.Net.WebSockets.ClientWebSocket`, fully async; `Start`/`Stop`/
   `Dispose` never block the caller.
   - URL: configured base; scheme `ws`/`wss` (also accepted: `http`->`ws`, `https`->`wss`), trailing `/` removed,
     path `/ws` appended unless it already ends in `/ws`. An invalid URL fails with `InvalidUrl` (no retry).
   - Handshake: `hello` (protocol 2, client version) first; `welcome` with protocol 2 within 10 s, else the attempt
     fails (`HandshakeTimeout`). An HTTP upgrade answered without 101 (e.g. a 0.10 server) fails with
     `UpgradeRejected` and keeps the backoff.
   - One send loop (single writer), one receive loop that reads whole frames up to 64 KiB (larger: dropped and logged);
     frames are decoded with `ProtocolCodec`; undecodable frames are logged and dropped.
   - Events reach the consumer through a thread-safe inbox drained on the consumer's thread. Each socket attempt has a
     generation number; events of older generations are dropped. Nothing is queued after `Dispose`.
   - `Dispose()` while connected performs a bounded graceful close in the background: flush messages already queued
     (e.g. a pending `leave`), close with 1000, abort after 2 s at the latest. The caller never waits and the loops
     reference no consumer object afterwards. This makes `leave` reach the server on plugin unload.
   - Liveness: `ping` when no server message was received for 15 s (independent of client sends); dead when no server
     message arrived within 15 s after that ping (`DeadConnection`, abort, reconnect).
   - Reconnect with backoff 1, 2, 5, 10, 30 s (then 30 s), +-20 % jitter from an injected source; reset after a
     successful handshake.
   - No reconnect after: `error protocolMismatch`, close 1008, close 4001, close 1000 after a sent `leave`, `Stop`,
     invalid URL. Reconnect after every other close or error.
4. **Sync client state machine** (`Echosync.Core/Sync`), single-threaded, driven by `Pump()` and the public methods on
   the consumer's thread; time via `TimeProvider.GetUtcNow()` only, no timers in the client. Connection state comes only
   from dequeued transport events.
   - Channel: `Connect(options)` starts the transport and sends `join` (channel, password, display name,
     `settings {cutsceneSkip}`) after `welcome`; the resume token of this plugin session (memory only) is sent only when
     rejoining the same channel. Channel and password are checked with `ProtocolLimits` before sending (invalid: error
     state, no join). `authFailed`/`invalidChannel`: `Disconnect` and expose the error. `rateLimited`: retry the `join`
     after 60 s. `Connect` with a different channel while connected sends a new `join` on the open connection; a
     different server URL = `Disconnect` + `Connect`. A changed display name applies at the next `join`.
   - `Disconnect()` (button, disable, unload, server change): when joined, sends `leave`, then stops the transport after
     the server's close or after 2 s (checked in `Pump()`), never blocking; holding -> fail-open at once. On unload the
     following `Dispose` relies on the transport's graceful close to deliver `leave`.
   - State sync: after every `joined` (first join, resume, channel switch, rejoin after `rateLimited`, `resumed` true
     or false) the client sends `location` (when a snapshot exists), then `dialogueEnter` + current `line` when in a
     dialogue, else `dialogueExit`. Never `ready`. Dialogue messages are sent only while joined; before that they only
     update local state.
   - Location: `UpdateLocation(LocationSnapshot?)` every frame (`null` = no local player, e.g. logout: also ends a
     dialogue); `location` is sent when any component changed, at most 2/s, and at least every 2 s while joined.
   - Dialogue: `EnterDialogue(npcKey, eventKey, language)` sends `dialogueEnter`, resets the line counter and the
     line-key occurrence counts; calling it again with another `eventKey` during a dialogue is a new enter.
     `ShowLine(kind, text, rowKeys)` takes the next index (first line 0) and sends `line` with `textHash` and `lineKey`
     from the line identity (below); the row-key occurrence counter is kept per dialogue (reset on every enter).
     `ExitDialogue()` sends `dialogueExit`. Counting continues while disconnected.
   - Advance: `RequestAdvance()` returns `Proceed` when not joined, when disconnected, or for a skip in a `free` channel
     (free: `ShowLine(Skip)` consumes no index, sends nothing and returns -1); otherwise sends `ready` for the current position and
     returns `Hold`. While holding, another `RequestAdvance()` returns `Hold` and sends nothing. A `release` matching the
     held position raises `AdvanceReleased(position)` once; a non-matching release is ignored. While holding:
     transport loss, `Disconnect`, or disposal raise `AdvanceReleased` at once (fail-open); `error notReady` or
     `notJoined` triggers one state sync plus `ready`, and on a second such error fail-open. A new line, a new enter,
     `ExitDialogue` or `CancelHold()` (skip prompt answered No or closed) end the hold without the event.
   - Manual continue: `ContinueWithoutWaiting()` sends `continueWithoutWaiting` for the held position and returns true;
     without a hold it returns false and logs.
   - State snapshot for UI: connection state, last error (code + message), channel, member id, `members`, own group
     state = last `groupState` whose `lineIndex`/`kind` equal the current position (ready count, total, hold until),
     holding flag, current position. Changes raise
     `StateChanged`.
   - Logs never contain `password`, `resumeToken` or display names; `join` is logged as channel + settings.
5. **Line identity** (`Echosync.Core/Identity`), pure:
   - Normalize: drop `\r`/`\n`, remove soft hyphens, trim, collapse whitespace runs to one space, then replace the local
     character's full name, then last name, then first name by `<pc>` (ordinal; a match counts when the neighbouring
     characters are not ASCII letters or digits, so Japanese text next to a Latin name is replaced too).
   - `textHash` = first 16 uppercase hex chars of SHA-256 over UTF-8 `text:<normalized text>`; empty for skip. Choice:
     the normalized option texts joined by `\n`.
   - Row key resolution: given the displayed text and candidate rows (`<sheet>/<rowId>`, text evaluated for the local
     character), the unique exact normalized match, else the unique row whose normalized text contains the displayed
     text (a row spread over several Talk boxes), else none. Choice: every option must resolve, the keys are joined by `\n`.
   - `lineKey` = first 16 uppercase hex chars of SHA-256 over UTF-8 `key:<rowKey>#<n>`, where `n` counts the earlier
     separate runs of the same row key in this dialogue; consecutive Talk boxes of one row share the key (box counts
     differ per language), so the first run is 0 and a later reappearance of the row is 1; a key-less line inside a run
     does not end it; none when no key resolved.
6. **Game rules in Core** (`Echosync.Core/Game`, pure, tested): `DialogueSessionRules` (condition flags
   `OccupiedInQuestEvent`, `OccupiedInCutSceneEvent`, `OccupiedInEvent`, `WatchingCutscene`, `OccupiedSummoningBell`,
   Talk visible, Talk teardown, `OnlySpecialNpcs` + target has a marker -> start / end / none; end debounced by 10 frames;
   `OnlySpecialNpcs` filters only dialogues that have a target, target-less dialogues always sync),
   `TalkLineDetector` (speaker, text, advance passed -> new line or not), `DialogueKeys` (event state ids, object
   BaseId, target BaseId, client language -> `eventKey` `event:<id>` from state 1, then state 2, else `event:none`;
   `npcKey` `npc:<BaseId>` from the event object, else target, else `npc:none`; language `de`/`en`/`fr`/`ja`).
7. **Game adapter** (`Echosync/Game`, plugin), game reads on the framework thread, decisions through Core:
   - Session: feeds the condition flags and addon states into `DialogueSessionRules` every framework update; eventKey
     is re-read every update during a session (a change = new enter).
   - Talk: advance input on `PreReceiveEvent` (mouse click without modifier, controller confirm) is suppressed with
     `PreventOriginal()` on `Hold`; clicks already handled by another plugin and clicks in Echokraut's toolbar (IPC) are
     left alone. On `AdvanceReleased` for its pending position, and only when Talk is still visible and the client's
     position is still that one, the synthetic click runs on the next framework update (never inside `PostDraw`);
     exactly that click passes; the pass flag resets after one frame.
   - Choices: `SelectString` (only with `OccupiedInQuestEvent`) and `CutSceneSelectString`; options read on setup and
     reported as `kind=choice`; the pick (list item click or controller confirm) is suppressed on `Hold`, its index kept,
     and fired with `FireCallbackInt(index)` on the next framework update after the matching release, if the addon is
     still open; closing the addon drops the pending pick.
   - Skip prompt: `SelectYesno` opened during `OccupiedInCutSceneEvent` or `WatchingCutscene`; always reported with
     `ShowLine(Skip)` and Yes routed through `RequestAdvance()` (Core decides free/synced); No or close -> `CancelHold()`.
   - Line candidates per event, cached per eventKey, from `IDataManager` evaluated with `ISeStringEvaluator`: quest
     events (`ContentId` 0x0001, row id = `EventId.Id`) from the quest's dialogue sheet `quest/<dir>/<Quest.Id string>`;
     `CustomTalk` events (`ContentId` 0x000B) from `custom/<dir>/<CustomTalk.Name>`; `DefaultTalk` events (`ContentId`
     0x0009) from the row's `Text` columns. Other handler types, cutscenes and load failures: no candidates (logged).
     The exact `<dir>` derivation and handler values are written as code constants and listed as M4 checks.
   - Location from the local player (world, territory, public instance, position), `null` without a player.
   - `/es continue` calls `ContinueWithoutWaiting()` and prints a localized chat line for both results; `/es` keeps
     toggling the window.
8. **Plugin wiring and v1 removal**: `Plugin.cs` builds codec, transport, client, identity and adapters by constructor
   injection and pumps the client on `IFramework.Update`; `Configuration` gains `DisplayName` (default empty) and
   `CutsceneSkip` (default `free`), no UI. `NativeConfigWindow`: channel/password/server changes are never applied per
   keystroke; while connected only the Connect button applies them, while not connected also input completion (Enter); connect state from `ISyncClient.State`; the v1
   fake debug buttons are removed. `ReadyStateTalkController`: ready count/total from the own group state. Unload calls
   `Disconnect` then `Dispose`. Deleted: `Helper/SyncClientHelper.cs`, `Helper/AddonTalkHelper.cs`,
   `Echosync-Data/SyncMessages.cs`, the `WebSocketSharp.NetCore` reference (lock file refreshed). New UI strings carry
   German, French and Japanese (English is the key).
9. **Spec**: `docs/protocol-v2.md` updated for Scope 1 and a new section "Client behaviour" (npcKey, eventKey,
   textHash and lineKey formulas, line counter, state sync, reconnect, fail-open, leave on deliberate disconnect, a
   restarted server re-creates a channel with the settings of the first rejoining member).

## Out of scope

- New KamiToolKit main window, Talk overlay with ready icons and a "continue without waiting" button, log window,
  debug fake-user tools (M3).
- Release test plan, in-game tests, plugin release, public server switch (M4). In-game behaviour of the adapter is
  verified there, not before the M2 merge (developer decision 2026-12-14).
- Hash from SCD voice file paths; a game hook for the Talk text source.
- Server hosting changes; KamiToolKit/Echotools submodule bumps; CI changes (`ci-verify: full` marker).

## Acceptance criteria

- [x] `Echosync.Core` targets `net10.0`, references no Dalamud assembly and no new NuGet package; `Echosync.Core.Tests`
  runs in `node .claude/verify.js` (part of `Echosync.sln`).
- [x] Protocol/server tests: codec round-trip of `line` with and without `lineKey`, `lineKey` `""` and 65 characters ->
  `badMessage`, 64 accepted; client decode of a 5 KiB `groupState` succeeds, server decode of a 5 KiB message fails;
  different `lineIndex` + same `lineKey` -> one group, each released and sent `groupState` with its own index; same
  index, different `lineKey` -> two groups; mixed key presence joins the index group; mixed languages with `lineKey`;
  released exclusion with `lineKey` (new key re-enters, identical re-send stays a no-op); start hold with a `lineKey`
  member at index 0; a start hold ended without release by a newcomer reporting the same key at index 0; resume of
  a member in a `lineKey` group spanning two indexes gets its own index and a pending release; mixed key presence with
  a same-key member in another instance; synced skip: a participant on a Talk line blocks the skip release
  until it readies on skip, a participant ready on its own Talk line does not complete the skip, continue from the skip
  member releases only skip members, continue on the Talk line releases no skip member, a member already released
  from the skip does not block a behind member, a member released between boxes still blocks, a member on a higher
  `lineIndex` (watched the cutscene) does not block, waiting participants get only their own line `groupState`; free skip
  unchanged. `SyncSkipTests.SkipGroup_ExcludesMembersOnATalkLine_AndOtherEvents` changes its expectation intentionally
  (no release while b is on a Talk line of the same event); every other existing server test stays unchanged.
- [x] Transport tests: `hello` first, connected only after `welcome`; handshake timeout; non-101 upgrade ->
  `UpgradeRejected` with backoff; URL normalization cases and invalid URL; backoff delays 1, 2, 5, 10, 30, 30 s (fixed
  jitter); no reconnect after `protocolMismatch`, 1008, 4001, close after `leave`, `Stop`; reconnect after
  1001/4000/abnormal close; `ping` after 15 s without a server message even while the client sends every 2 s; dead
  connection 15 s after an unanswered ping; a late 4001 from an aborted older socket does not stop the transport;
  `Start` returns before the connection is open; `Dispose` during backoff returns at once and queues nothing;
  `Dispose` right after `Send(leave)` on an open connection returns at once and the server still receives `leave`.
- [x] State machine unit tests (fake transport, test clock), each with the exact sent messages and events: `Proceed`
  when not joined/disconnected; `Hold` + `ready` when joined; repeated request while holding sends nothing; matching
  release raises `AdvanceReleased` once with its position, non-matching release ignored; fail-open on transport loss,
  `Disconnect` and dispose while holding; new line, new enter, exit and `CancelHold` end a hold without the event;
  manual continue only while holding; free skip proceeds without messages and consumes no index, synced skip holds;
  counter starts at 0 per enter, continues while disconnected; state sync after first join mid-dialogue, after resume,
  after channel switch and after `resumed:false` (location, enter, line; `dialogueExit` when not in a dialogue; never
  `ready`); `notReady` while holding re-syncs once, then fails open; the same row key in a later run sends occurrence 1,
  consecutive boxes of one row share occurrence 0, a new enter resets to 0, a line without a resolved key omits
  `lineKey`; own group state ignores a `groupState` for another position; location rate; `authFailed`/`invalidChannel` stop
  without retry, `rateLimited` retries after 60 s; invalid channel/password not sent; `Disconnect` sends `leave` first;
  resume token only for the same channel; logs contain no password or token.
- [x] Integration tests (real transport against the real server host, two or three clients): barrier release, choice
  barrier, manual continue releases all ready members while the non-ready one stays, catch-up of a behind member,
  diverging choice branches of different length: (a) the ahead member waits unreleased on the shared row -> released
  together with the other, (b) the ahead member readies first -> released alone (documented limitation), synced skip
  waits for the member still on a line, fail-open when the server stops while holding, resume after a dropped connection keeps the member id.
- [x] Identity and game rule tests with literal expected values: normalizer (names incl. Japanese neighbour text,
  whitespace, newlines, soft hyphen), resolver (exact, unique containment, ambiguous -> none, no candidates -> none,
  choice with one unresolved option -> none), hashes (`textHash`, `lineKey` with occurrence 0 and 1, choice join, skip
  empty), session rules (start without target, end debounce, `OnlySpecialNpcs` only with a target, summoning bell),
  line detector, key fallback chains.
- [x] No `GameObjectId` in `npcKey`; no `.Result`, `.Wait()` or `GetAwaiter().GetResult()` on transport or client tasks
  in the plugin.
- [x] `WebSocketSharp` and `SyncMessages` appear in no `*.cs`, `*.csproj`, `packages.lock.json` or `CLAUDE.md`;
  `Echosync-Data/SyncMessages.cs`, `Echosync/Helper/SyncClientHelper.cs` and `Echosync/Helper/AddonTalkHelper.cs` are deleted.
- [x] `docs/protocol-v2.md` updated (Scope 1 and 9), `CLAUDE.md` structure, threading and M4 check list, the four M2
  roadmap tasks (three original plus the protocol task added by this plan) ticked.
- [x] `VERIFY_LEVEL=quick node .claude/verify.js` green on the final plan-branch tree.

## Post-merge checks

- Full `node .claude/verify.js` on `main` once the session's work there is done (repo has CI without the
  `ci-verify: full` marker, so the no-CI rule applies).

## Open questions

None. Known residual risks, not addressed in M2: a `ready` the server ignores silently (no `notReady`) is not
detected by the client (the player uses `/es continue`); after Yes then No on a synced skip prompt the server keeps the
member ready on the skip position (no un-ready message), so the others may skip while this member ignores the release
and keeps watching. Localized error texts by `ErrorCode` belong to M3. Unverified in-game assumptions (event state, handler type values, sheet paths, `PreventOriginal` and
`FireCallbackInt` behaviour, skip prompt detection, row keys equal across clients) are listed in `CLAUDE.md` and checked
in the M4 release test plan.
