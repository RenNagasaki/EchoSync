# Echosync protocol v2

Normative contract between the Echosync plugin (client) and the Echosync server. Source of the rules: work package
[2026-12-13-server-protocol-v2](workpackages/archive/2026-12-13-server-protocol-v2.md). The shared C# contracts live in
`Echosync-Data/Protocol` (records, `ProtocolCodec`, `ProtocolLimits`, `ProtocolConstants`, `ProtocolCloseCodes`).

v2 breaks 0.10 clients. Incompatible clients get a clear error (see Connection rules and Legacy endpoint).

## Transport

- WebSocket, text frames, one JSON message per frame, UTF-8.
- Endpoint: `/ws` on port 2053. TLS is terminated at the reverse proxy.
- Legacy endpoint `/main` (the 0.10 client): the server accepts the upgrade and closes at once with status 1008 and
  reason `Echosync protocol v2 required, update the plugin`.
- Protocol version: `2`.

## Envelope

Every message is a JSON object with a string discriminator `type`; all other fields sit next to it at the top level
(no nested payload object).

```json
{"type":"ready","lineIndex":3,"kind":"line"}
```

- Field names are camelCase. `type` values are the names in the message table, case-sensitive.
- `type` may appear at any position in the object. Senders put it first.
- Fields not defined for a message are ignored (forward compatibility). Messages without fields are `{"type":"..."}`.
- Every field of the message table is required unless marked optional. A missing required field, `null` for a
  non-optional field, a value of the wrong JSON type, or an enum value outside the listed names is a `badMessage`.
- Optional fields are omitted when not set (never sent as `null`).
- Enums are JSON strings with exactly the lowercase names listed (`line`, `choice`, `skip`, `free`, `synced`, the error
  codes); numbers are not accepted for enums.
- Numbers: `int` = 32-bit signed, `uint` = 32-bit unsigned (negative is a `badMessage`), `float` = 32-bit IEEE,
  unix ms = 64-bit signed integer.
- Decoding outcome: a message is either decoded completely or rejected as `badMessage`. Reasons: invalid JSON, not a
  JSON object, unknown or missing `type`, over the size limit (measured in UTF-8 bytes), missing required field, wrong
  field type, `npcKey`, `eventKey`, `textHash` or `language` longer than 64 characters, `lineKey` present but empty or
  longer than 64 characters.
- Size limit: client messages at most 4 KiB (enforced by the server). Server messages are decoded by the client with a
  64 KiB limit, because `members` and `groupState` of large channels exceed 4 KiB.

## Messages

All JSON objects with `type`; strings unless noted.

| Direction | type | fields |
|---|---|---|
| C->S | `hello` | `protocol` (int), `clientVersion` |
| S->C | `welcome` | `protocol` (int), `serverVersion` |
| C->S | `join` | `channel`, `password`, `displayName`, `settings` (optional `{cutsceneSkip: "free"|"synced"}`, used only when the channel is created), `resumeToken` (optional) |
| S->C | `joined` | `channel`, `memberId`, `resumeToken`, `resumed` (bool), `settings` |
| C->S | `leave` | - |
| C->S | `location` | `worldId`, `territoryId`, `instanceId` (uint), `x`, `y`, `z` (float); sent on change at most 2/s and at least every 2 s while joined |
| C->S | `dialogueEnter` | `npcKey`, `eventKey`, `language` |
| C->S | `line` | `lineIndex` (int), `kind` (`line`|`choice`; `skip` -> `badMessage`), `textHash`, `lineKey` (optional, 1-64 characters, language-independent line identity) |
| C->S | `skipPrompt` | `open` (bool); the cutscene skip prompt opened or closed |
| C->S | `cutscene` | `active` (bool); the member watches a cutscene |
| C->S | `ready` | `lineIndex`, `kind` (`line`|`choice`|`skip`) |
| C->S | `continueWithoutWaiting` | `lineIndex`, `kind` |
| C->S | `dialogueExit` | - |
| C->S | `ping` | - (when no server message was received for 15 s) |
| S->C | `members` | `members`: [`memberId`, `displayName`, `connected` (bool)] |
| S->C | `groupState` | `lineIndex`, `kind`, `members`: [`memberId`, `displayName`, `ready`, `connected`], `holdUntil` (optional, unix ms), `nearbyCount` (int), `others` (optional): [`memberId`, `displayName`, `connected`, `released`, `lineIndex` (int, omitted when the member has no line yet)] |
| S->C | `release` | `lineIndex`, `kind` |
| S->C | `pong` | - |
| S->C | `error` | `code` (`protocolMismatch`, `authFailed`, `invalidChannel`, `rateLimited`, `notReady`, `notJoined`, `badMessage`), `message`, `kind` (optional; for `notReady` the `kind` of the rejected `ready` or `continueWithoutWaiting`) |

`memberId` is a server-assigned random id; display names may repeat, the client tells members apart by `memberId`.

In `settings`, `cutsceneSkip` is required when `settings` is present. In `ready`, `continueWithoutWaiting` and
`release`, `lineIndex` is an int and `kind` is one of `line`, `choice`, `skip`; for `kind` `skip`, `lineIndex` is the
member's line counter when it was sent, -1 before its first line (informational: the server does not compare it). `skipPrompt.open` and `cutscene.active` are required bools. In `groupState.members`, `ready` and
`connected` are bool; in `groupState.others`, `connected` and `released` are bool.

### Examples

`hello` (C->S)
```json
{"type":"hello","protocol":2,"clientVersion":"1.0.0.0"}
```

`welcome` (S->C)
```json
{"type":"welcome","protocol":2,"serverVersion":"2.0.0"}
```

`join` (C->S), creating a channel with synced cutscene skip; `settings` and `resumeToken` are optional
```json
{"type":"join","channel":"my-group_1","password":"secret","displayName":"Alice","settings":{"cutsceneSkip":"synced"},"resumeToken":"tok123"}
```

`joined` (S->C)
```json
{"type":"joined","channel":"my-group_1","memberId":"m-42","resumeToken":"tok-9","resumed":false,"settings":{"cutsceneSkip":"synced"}}
```

`leave` (C->S)
```json
{"type":"leave"}
```

`location` (C->S)
```json
{"type":"location","worldId":40,"territoryId":132,"instanceId":1,"x":12.5,"y":-3.25,"z":100}
```

`dialogueEnter` (C->S)
```json
{"type":"dialogueEnter","npcKey":"npc:1003","eventKey":"event:66045","language":"de"}
```

`line` (C->S); `lineKey` only when the client resolved one
```json
{"type":"line","lineIndex":3,"kind":"line","textHash":"ab12cd","lineKey":"0F1E2D3C4B5A6978"}
```

`skipPrompt` (C->S)
```json
{"type":"skipPrompt","open":true}
```

`cutscene` (C->S)
```json
{"type":"cutscene","active":true}
```

`ready` (C->S)
```json
{"type":"ready","lineIndex":3,"kind":"line"}
```

`continueWithoutWaiting` (C->S)
```json
{"type":"continueWithoutWaiting","lineIndex":3,"kind":"line"}
```

`dialogueExit` (C->S)
```json
{"type":"dialogueExit"}
```

`ping` (C->S)
```json
{"type":"ping"}
```

`members` (S->C)
```json
{"type":"members","members":[{"memberId":"m1","displayName":"Alice","connected":true},{"memberId":"m2","displayName":"","connected":false}]}
```

`groupState` (S->C); `holdUntil` only during a start hold
```json
{"type":"groupState","lineIndex":0,"kind":"line","members":[{"memberId":"m1","displayName":"Alice","ready":true,"connected":true},{"memberId":"m2","displayName":"Bob","ready":false,"connected":false}],"nearbyCount":1,"holdUntil":1765620000000,"others":[]}
```

`groupState` (S->C) with others: Carol is behind on line 1, Dave entered the dialogue without a line yet
```json
{"type":"groupState","lineIndex":3,"kind":"line","members":[{"memberId":"m1","displayName":"Alice","ready":true,"connected":true}],"nearbyCount":0,"others":[{"memberId":"m3","displayName":"Carol","connected":true,"released":false,"lineIndex":1},{"memberId":"m4","displayName":"Dave","connected":true,"released":false}]}
```

`release` (S->C)
```json
{"type":"release","lineIndex":3,"kind":"line"}
```

`pong` (S->C)
```json
{"type":"pong"}
```

`error` (S->C)
```json
{"type":"error","code":"authFailed","message":"Wrong password."}
```

`error` (S->C) for a rejected skip ready
```json
{"type":"error","code":"notReady","message":"Skip ready needs an open skip prompt.","kind":"skip"}
```

## Error codes

| code | meaning |
|---|---|
| `protocolMismatch` | `hello` with a protocol other than 2; followed by close 1008 |
| `authFailed` | `join` with a wrong password or a password outside 1-64 characters; connection stays open |
| `invalidChannel` | `join` with a channel name outside the limits; connection stays open |
| `rateLimited` | too many failed joins from this client IP (5 per minute, then for the rest of that minute); connection stays open |
| `notReady` | `continueWithoutWaiting` from a member that is not ready, or `ready kind=skip` without an open skip prompt; nothing changes; `kind` names the rejected kind |
| `notJoined` | a message other than `hello`/`ping` before `join`; connection stays open |
| `badMessage` | a message that cannot be decoded (see Envelope), or a first message that is not `hello` (then close 1008); after `join` the connection stays open |

## Connection rules (normative)

- The first message must be `hello`; anything else -> `error badMessage` and close 1008. Protocol other than 2 ->
  `error protocolMismatch` and close 1008. Before `join` only `hello` and `ping` are accepted; others ->
  `error notJoined` (connection stays open). `authFailed`, `invalidChannel`, `rateLimited` keep the connection open
  so the client can retry `join`. `badMessage` after `join` keeps it open.
- A `join` from an already joined connection switches channels: the new `join` is checked first; on success it
  acts as `leave` of the old channel followed by the new `join`, on failure the connection stays in its old channel.
- Without `settings` in the creating `join`, the channel uses `cutsceneSkip: free`.
- Limits: channel `^[A-Za-z0-9_-]{1,32}$`; password 1-64 characters (outside -> `authFailed`); `displayName` trimmed, control (Cc) and format (Cf) characters
  removed, 0-24 characters (longer is cut); `npcKey`, `eventKey`, `textHash`, `language` at most 64 characters;
  message at most 4 KiB (over -> `badMessage`, the message is dropped).
- Close codes: 1000 on `leave`; 1001 server shutdown; 1008 policy (above); 4000 idle (45 s without a client
  message); 4001 replaced (same member resumed on a new connection); 4002 send queue overflow.
- `members` is sent to every member of the channel after each join, resume, leave, disconnect and channel removal.
- A `join` with a valid `resumeToken` while the old connection is still open closes the old one with 4001 and moves
  the member to the new connection without a disconnect phase.

Notes on the limits (as implemented in `ProtocolLimits`):
- "Characters" are Unicode scalar values (a surrogate pair counts as one character and is never split).
- The channel pattern matches the whole string; a trailing newline is not allowed.
- `displayName` normalization order: remove control characters (Unicode category Cc), trim, cut to 24 characters,
  trim the end again. An empty result means anonymous.
- Too-long `npcKey`, `eventKey`, `textHash` or `language` are rejected by the codec as `badMessage`.

Server-side connection limits: send queue of 256 messages per connection (overflow closes with 4002; the client
resumes); idle close after 45 s without any client message.

## Sync semantics (normative)

- Participants of a dialogue = joined members with equal `worldId`, `territoryId`, `instanceId`, `npcKey`, `eventKey`
  in a dialogue. A member's current position = its last `line` (`lineIndex`, `kind`, `textHash`, `lineKey`).
- Groups exclude released members (below). A participant whose position has a `lineKey` belongs to the key group
  (`kind`, `lineKey`) of its dialogue regardless of `lineIndex` and language. A participant without `lineKey` belongs to
  the index group (`lineIndex`, `kind`); if all members of that index group report the same `language`, members with a
  different `textHash` form their own group, with mixed languages only `lineIndex` and `kind` count.
- Mixed key presence: a key group whose members all share one `lineIndex` merges into the index group of the
  participants without `lineKey` on that `lineIndex`/`kind`, when such a group exists (both within the same world,
  territory, instance, `npcKey` and `eventKey`).
- Rejoin after diverging branches is voluntary: the server never holds a member that is ahead. Members on branches of
  different length meet again in a key group when the ahead member is still unreleased on a shared line when the
  others reach it; an ahead member that readies first is released alone and stays ahead. Members with different
  client languages split at the end of a line whose number of Talk boxes differs per language.
- `ready`, `continueWithoutWaiting`, `release` and `groupState` always use the receiving member's own `lineIndex`.
  Exception: `groupState.others[].lineIndex` is that other member's own counter (counters may differ after a skip
  released by continue-without-waiting or branches of different length).
- `ready` whose `lineIndex`/`kind` differs from the member's current position is stale and ignored (no error).
  Otherwise it sets ready on (member, kind, lineIndex).
- Ready is cleared for every member included in a `release`, when the member reports a new `line`, and on
  `dialogueEnter`/`dialogueExit`.
- A released member is excluded from every group until its next `line` with a different position; then it joins the
  group of that position.
- Evaluation: after every input that changes a group's membership or ready flags (line, ready, continue, enter,
  exit, leave, disconnect, resume, location change during a start hold, tick), every affected old and new
  group is evaluated. A group whose members are all ready gets `release` (same `lineIndex`/`kind`) to each member.
  Members joining a group whose members are all ready make it incomplete again (they are not ready).
- `groupState` goes to every member of each affected group whenever membership, ready, connected or hold changes,
  or when its `others` list changes (membership, `displayName`, `connected`, `lineIndex` or `released` of an other). An identical
  state is not sent again; a location update inside the same world/territory/instance changes nothing.
- `others` (information only, never part of the barrier): for a line or choice group, the members in a dialogue with
  the same world, territory, instance, `npcKey` and `eventKey` that are not in the group: members without a reported
  line (`lineIndex` omitted), members released on their position (`released: true`) and members in other groups of
  that dialogue; an open skip prompt does not change a member's line group. A skip group has no `others` (always
  empty). A member without a location is never listed. Sorted by `memberId` (ordinal). The server always sends the field (possibly empty); a client treats a
  missing field as empty. `others` grows with the channel (no cap); channels are expected to be small and the 64 KiB
  client decode limit holds for well over 100 members.
- Start hold (catch-up window) is the only clock-driven release: when a group of one becomes complete at
  `lineIndex` 0 with kind `line` (never for `choice` or a skip group), and at least one joined member that is either in
  no dialogue or in the same dialogue without a reported line yet and not watching a cutscene is in the same
  world/territory/instance within the
  proximity range of the requester with a location not older than 5 s, the release is held until `holdUntil` =
  now + window (`groupState.holdUntil`, `nearbyCount`). It ends with release when the window elapses or no such
  member remains; it ends without release when one of them joins the group (normal barrier then). Later lines never
  hold.
- No timer ever releases a member or removes a member from a group, apart from the start hold release above and the
  removal of a channel without connected members.
- `continueWithoutWaiting` from a ready member with matching position: `release` to all ready members of its group;
  non-ready members keep their position and stay. From a non-ready member: `error notReady`, nothing changes.
- A behind member forms its own group and joins the others' group when its position (and hash rule) matches theirs.
- Disconnect without `leave`: the member stays in its groups as `connected: false`; no timer removes it from a
  group (developer decision: nobody is dropped automatically; the others use continue-without-waiting once, after
  which the disconnected member is simply behind). `join` with its `resumeToken` restores the same `memberId`
  (`resumed: true`) as long as the channel exists. The server then sends the current `groupState` of every group the
  member belongs to or waits in and, if the member was released and has not reported a new position since, that
  `release` again; a skip-released member gets the skip `release` again only while its prompt is open (the client
  ignores a release that does not match its current position or hold). After every `joined` the client re-sends
  `location`, then `dialogueEnter` and its current `line` (or `dialogueExit` when it is in no dialogue), then
  `skipPrompt open=true` when its prompt is open in a `synced` channel, then `cutscene` with its current value, never
  `ready`; repeated identical messages are no-ops. On `leave`/`dialogueExit` the member leaves its groups and
  those are re-evaluated. A channel with no connected member for 120 s is removed together with its disconnected
  members (resource cleanup; no connected member is waiting then).
- Skip (developer decision 2026-12-17): the cutscene skip is a vote beside the synced dialogue, never a line. The
  client sends `skipPrompt open=true` when the skip prompt opens and `open=false` when it closes (No, Esc or any other
  close), and `cutscene active` whenever a cutscene starts or ends inside a dialogue; `dialogueEnter`,
  `dialogueExit`, `leave` and a disconnect clear both. Neither changes the member's position, ready flag, line group or
  line counter: Talk boxes behind an open prompt stay synced as usual. In a `free` channel the server ignores
  `skipPrompt` and answers every `ready kind=skip` with `release` at once.
  In a `synced` channel the skip group = the members with an open prompt that are not skip-released, with equal
  `worldId`, `territoryId`, `instanceId` and `eventKey` (`npcKey` and `lineIndex` are ignored). Its waiting list = the
  members in a dialogue in that area and `eventKey` that watch a cutscene (`cutscene active`), have no open prompt and
  are not skip-released. The group is released when every member sent `ready kind=skip` and the waiting list is empty;
  a skip ready lasts while the member's prompt stays open, across any number of `line` messages (developer decision
  2026-12-18: a vote counts for the whole cutscene); waiting members get the skip group's `groupState` (listed with `ready: false`) besides their
  own line group's and are never released by it. A member whose prompt closes leaves the vote and gets a final skip
  `groupState` (an empty `members` list when the group is gone). Continue-without-waiting with `kind` `skip` from a
  ready skip member releases the ready skip members only.
  A skip release (`release kind=skip`, `lineIndex` = the member's counter) also counts as a release of the member's
  current line: the member leaves its line group and nobody waits for that line. The member stays skip-released until
  its next `line` with a different position or its next `dialogueEnter`/`dialogueExit`; a skip-released member is in no
  skip group or waiting list, and its `ready kind=skip` is answered with `release` again.
  Members in different cutscenes of the same area and event wait for each other (no cutscene identity is available).

Decided values (developer, 2026-12-13): proximity range 10 yalms Euclidean (x, y, z) around the requesting member's
last location; start hold window 5 s; location staleness 5 s; empty-channel removal 120 s; synced skip = barrier.

## Client behaviour (normative for the Echosync plugin)

Implemented in `Echosync.Core` (`Transport/`, `Sync/`, `Identity/`, `Game/`); the plugin adapter in `Echosync/Game`
only reads and writes game memory.

Keys:
- `eventKey` = `event:<id>` with the decimal `EventId.Id` of `EventFramework.EventState1`, falling back to
  `EventState2`, else `event:none`. A change of the event id during a dialogue is a new `dialogueEnter`; so is a
  cutscene flag turning on inside a running dialogue (cutscenes carry no event id, and an event such as a cutscene
  replay menu keeps the dialogue open between two cutscenes).
- `npcKey` = `npc:<BaseId>` (ENpcBase id) of the event object, else of the target, else `npc:none`. Never the
  client-local `GameObjectId`. Territory is part of the participant rule, so it is not part of the key.
- `language` = `de`, `en`, `fr` or `ja` from the client language.

Line identity (`Echosync.Core/Identity/LineIdentity.cs`):
- Normalization = echodata `DialogueText.Normalize` (shared with echodata's indexes): a `-` directly before a lone
  `\r` (no `\n` after it) is the game's hyphenation and is dropped with it; then drop `\r`/`\n`, remove soft hyphens,
  trim, collapse whitespace runs, then replace the local character's full name, last name, first name by `<pc>`
  (ordinal; a match counts when the neighbouring characters are not ASCII letters or digits). The hyphenation rule
  is new after plugin 1.0.0.1, so a hyphenated line hashes differently on 1.0.0.1.
- `textHash` = first 16 uppercase hex characters of SHA-256 over UTF-8 `text:<normalized text>`; for a choice the
  normalized option texts are joined by `\n`.
- Row key = `<sheet>/<rowId>` (DefaultTalk: `DefaultTalk/<rowId>/<column>`, one column per Talk box) of the Excel
  row the displayed text comes from, found by evaluating the candidate rows of
  the event for the local character and matching the normalized text (unique exact match, else unique containment for a
  row spread over several Talk boxes); a choice needs every option resolved, keys joined by `\n`. A Talk line without
  such a key is looked up in echodata's cutscene text index (`cut_scene/*` and `quest/*` rows, evaluated for both
  genders with the player name as `<pc>`): exact text first, else the rows containing the Talk box (a row split over
  several boxes), narrowed by the previous box's hits when that box was itself matched as a part; several keys keep
  the one in the sheet (key up to its last `/`) of the dialogue's last resolved Talk row key; otherwise no key. Same
  key format, so the key is independent of gender, name and client language. Choice lines never use the index.
- `lineKey` = first 16 uppercase hex characters of SHA-256 over UTF-8 `key:<rowKey>#<n>`; `n` counts earlier separate
  runs of the same row key since the dialogue start or the last choice line (consecutive boxes of one row share `n`; a
  key-less line inside a run does not end it; every choice line, keyed or not, restarts the count before its own key, so
  a menu the dialogue loops back to and the texts behind it keep their keys however often a member looped, developer
  decision 2026-12-20); omitted when no row key was found.

Line counter: reset to 0 on every `dialogueEnter`; each reported Talk or choice line takes the next index. The skip
prompt never takes an index. Counting continues while disconnected.

Connection:
- URL: configured base, `http`/`https` mapped to `ws`/`wss`, trailing `/` removed, `/ws` appended unless present.
- `hello` first; `welcome` with protocol 2 within 10 s, else the attempt fails. `ping` when no server message arrived
  for 15 s; the connection is dead 15 s after an unanswered ping.
- Reconnect backoff 1, 2, 5, 10, 30 s (then 30 s), +-20 % jitter, reset after a successful handshake. No reconnect
  after `protocolMismatch`, close 1008, close 4001, the close after a sent `leave`, a requested stop, or an invalid URL.
- After every `joined` the client sends `location`, then `dialogueEnter` + current `line` (or `dialogueExit` outside a
  dialogue), then `skipPrompt open=true` when the prompt is open in a `synced` channel and `cutscene` with its current
  value, never `ready`. The resume token is used only to rejoin the same channel.
- A deliberate disconnect (button, disable, unload, server change, a display-name or password change on the same
  channel, which then joins again) sends `leave`; the transport flushes it and closes
  with 1000 within 2 s even when the plugin is disposed. Crashes and network loss keep the member (no `leave`).
- `location` on change at most 2/s and at least every 2 s while joined.

Advance and fail-open:
- The player's advance is held only while joined and connected: the client sends `ready` and waits for the matching
  `release`. Not joined or disconnected proceeds at once.
- Skip: the session starts with a cutscene flag even before the first Talk box, also when the "Only special NPCs"
  filter is on. Yes on the open skip prompt is held in a `synced` channel (`ready kind=skip` with the current counter,
  -1 before the first line) and picked when the skip `release` arrives; No and Esc are never held. The skip hold and a
  line hold are separate; a skip release ends both, the line without advancing Talk. A free channel, not joined or
  disconnected skips at once. `/es continue` targets the skip hold when one exists. When no line was reported yet, the
  first Talk box with a different `npcKey` re-sends `dialogueEnter` (a cutscene starts without the speaker).
- While holding, transport loss, a deliberate disconnect or disposal releases the hold at once. `notReady`/`notJoined`
  triggers one state sync plus `ready` (`kind` picks the line or the skip hold); a second one releases that hold. Any
  fail-open while a skip hold exists acts like a skip release. A new line ends the line hold only; a new enter or an
  exit end both holds without advancing; a closed skip prompt ends the skip hold only. A skip `release` answers the
  skip hold whatever its `lineIndex`.
- A repeated advance while holding is ignored. `/es continue` sends `continueWithoutWaiting` for the held position.
- An advance on a line the client already got `release` for proceeds without a new `ready` (the server ignores a
  second `ready` from a released member). If the Talk box still shows the released line 750 ms after the released
  advance, the client advances it once more (a click during the text animation only completes the text).
- Known limitations: a `ready` the server ignores without an error is not detected (use `/es continue`); a restarted
  server re-creates a channel with the settings of the first rejoining member; after a synced skip released by
  continue-without-waiting, the line counters of the skipped and the waiting members may differ for the rest of that
  event; different cutscenes of one area and event wait for each other.
