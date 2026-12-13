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
  JSON object, unknown or missing `type`, over 4 KiB (measured in UTF-8 bytes), missing required field, wrong field
  type, `npcKey`, `eventKey`, `textHash` or `language` longer than 64 characters.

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
| C->S | `line` | `lineIndex` (int), `kind` (`line`|`choice`|`skip`), `textHash` (empty for `skip`) |
| C->S | `ready` | `lineIndex`, `kind` (`line`|`choice`|`skip`) |
| C->S | `continueWithoutWaiting` | `lineIndex`, `kind` |
| C->S | `dialogueExit` | - |
| C->S | `ping` | - (every 15 s when nothing else was sent) |
| S->C | `members` | `members`: [`memberId`, `displayName`, `connected` (bool)] |
| S->C | `groupState` | `lineIndex`, `kind`, `members`: [`memberId`, `displayName`, `ready`, `connected`], `holdUntil` (optional, unix ms), `nearbyCount` (int) |
| S->C | `release` | `lineIndex`, `kind` |
| S->C | `pong` | - |
| S->C | `error` | `code` (`protocolMismatch`, `authFailed`, `invalidChannel`, `rateLimited`, `notReady`, `notJoined`, `badMessage`), `message` |

`memberId` is a server-assigned random id; display names may repeat, the client tells members apart by `memberId`.

In `settings`, `cutsceneSkip` is required when `settings` is present. In `ready`, `continueWithoutWaiting` and
`release`, `lineIndex` is an int and `kind` is one of `line`, `choice`, `skip`. In `groupState.members`, `ready` and
`connected` are bool.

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

`line` (C->S); for `kind` `skip` the `textHash` is `""`
```json
{"type":"line","lineIndex":3,"kind":"line","textHash":"ab12cd"}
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
{"type":"groupState","lineIndex":0,"kind":"line","members":[{"memberId":"m1","displayName":"Alice","ready":true,"connected":true},{"memberId":"m2","displayName":"Bob","ready":false,"connected":false}],"nearbyCount":1,"holdUntil":1765620000000}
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

## Error codes

| code | meaning |
|---|---|
| `protocolMismatch` | `hello` with a protocol other than 2; followed by close 1008 |
| `authFailed` | `join` with a wrong password or a password outside 1-64 characters; connection stays open |
| `invalidChannel` | `join` with a channel name outside the limits; connection stays open |
| `rateLimited` | too many failed joins from this client IP (5 per minute, then for the rest of that minute); connection stays open |
| `notReady` | `continueWithoutWaiting` from a member that is not ready; nothing changes |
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
  in a dialogue. A member's current position = its last `line` (`lineIndex`, `kind`, `textHash`).
- Group = participants with equal `lineIndex` and `kind`, excluding released members (below). If all of them report
  the same `language`, members with a different `textHash` form their own group; with mixed languages only
  `lineIndex` and `kind` count.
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
- `groupState` goes to every member of each affected group whenever membership, ready, connected or hold changes.
- Start hold (catch-up window) is the only clock-driven release: when a group of one becomes complete at
  `lineIndex` 0 with kind `line` (never for `choice` or `skip`), and at least one joined member that is either in no
  dialogue or in the same dialogue without a reported line yet is in the same world/territory/instance within the
  proximity range of the requester with a location not older than 5 s, the release is held until `holdUntil` =
  now + window (`groupState.holdUntil`, `nearbyCount`). It ends with release when the window elapses or no such
  member remains; it ends without release when one of them joins the group (normal barrier then). Later lines never
  hold: a newcomer always starts at line 0 and could not join a later line's group.
- No timer ever releases a member or removes a member from a group, apart from the start hold release above and the
  removal of a channel without connected members.
- `continueWithoutWaiting` from a ready member with matching position: `release` to all ready members of its group;
  non-ready members keep their position and stay. From a non-ready member: `error notReady`, nothing changes.
- A behind member forms its own group and joins the others' group when its position (and hash rule) matches theirs.
- Disconnect without `leave`: the member stays in its groups as `connected: false`; no timer removes it from a
  group (developer decision: nobody is dropped automatically; the others use continue-without-waiting once, after
  which the disconnected member is simply behind). `join` with its `resumeToken` restores the same `memberId`
  (`resumed: true`) as long as the channel exists. The server then sends the current `groupState` and, if the member
  was released and has not reported a new position since, that `release` again (the client ignores a release that
  does not match its current position). The client re-sends `location`, `dialogueEnter`, `line` and `ready` of its
  current state; repeated identical messages are no-ops. On `leave`/`dialogueExit` the member leaves its groups and
  those are re-evaluated. A channel with no connected member for 120 s is removed together with its disconnected
  members (resource cleanup; no connected member is waiting then).
- Skip: when the skip prompt of a cutscene appears, the client reports it as its position with `line kind=skip`
  (`lineIndex` = its current counter, empty `textHash`). Skip groups = members with position kind `skip` and equal
  `worldId`, `territoryId`, `instanceId`, `eventKey`; `npcKey` and `lineIndex` are ignored for them, members on a Talk
  line are not in a skip group. In a `synced` channel skip is a barrier like a line (`ready kind=skip`, release when
  all are ready, continue-without-waiting applies). In a `free` channel the client does not report skip positions;
  if it sends `ready kind=skip`, the server answers `release` with that `lineIndex` and `kind` at once. After a free
  skip the line counters of the members may differ for the rest of that event; they meet again at the next event
  (counters are per `eventKey`, defined by the client in M2).

Decided values (developer, 2026-12-13): proximity range 10 yalms Euclidean (x, y, z) around the requesting member's
last location; start hold window 5 s; location staleness 5 s; empty-channel removal 120 s; synced skip = barrier.
