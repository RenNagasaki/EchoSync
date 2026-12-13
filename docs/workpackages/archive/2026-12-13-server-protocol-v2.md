# M1: protocol v2 and Kestrel server

Implementation plan: [2026-12-13-server-protocol-v2](../plans/2026-12-13-server-protocol-v2.md)

## Goal

Replace the v1 server (WebSocketSharp alpha, dynamic per-channel services, string protocol) with an ASP.NET Core
Kestrel WebSocket server that speaks a versioned JSON protocol v2 and implements the sync behaviour decided on
2026-12-13 (session file `.claude/sessions/2026-12-13_wird-zeit-das-plugin-mal.md`):
- no AFK kick and no automatic advance timeout;
- "continue without waiting": one click by any ready member releases all ready members of the group, the
  non-ready member stays on its line;
- a member left behind catches up solo and rejoins sync automatically once on the same line as the group;
- choice dialogues are a barrier (everyone chooses, continue when all have chosen);
- line identity = per-event line counter, text hash compared only between members with the same client language;
- cutscene skip mode (free or synced) is a channel setting chosen at channel creation;
- others see a self-chosen display name, empty = anonymous;
- v2 breaks 0.10 clients; incompatible clients get a clear error.

## Starting point

- Server: `Program.cs` (WebSocketSharp `HttpServer` on port 2053, `/main` creates `/<channel>` services),
  `Behaviours/*`, `ChannelState.cs`, `UserState.cs`, `BotUser.cs`, `Helper/LogHelper.cs`; 47 xunit tests in
  `Echosync-Server.Tests` against `ChannelState`/`UserState`/`SyncMessages`.
- Known bugs: `Console.ReadLine()` returns null without stdin and the command loop spins a core (Docker);
  every session creates its own channel-wide 1 s timer, only the last one is disposed; the 30 s timeout releases
  the waiting user without advancing its index; proximity ignores territory/instance/world; channel creation is a
  check-then-add race; channel names become URL paths unvalidated; passwords are compared and kept in plain text.
- Shared contracts: `Echosync-Data/SyncMessages.cs` (v1 enum, used by the plugin until M2).
- Dockerfile on `10.0-preview` images; `docker-compose.yml` mounts `./logs:/app/Logs`.

## Scope

1. `docs/protocol-v2.md`: the protocol specification, built from the message table and the sync semantics below
   (normative). It is the contract M2 implements on the client.
2. `Echosync-Data/Protocol`: v2 message records, a `System.Text.Json` codec (source-generated context, `type`
   discriminator, camelCase), protocol constants. `SyncMessages.cs` stays until M2 removes the v1 client.
3. Sync engine (`Echosync-Server/Sync`), pure logic with an injected clock, no sockets, no timers: channel registry
   (atomic create/remove, settings, PBKDF2 password hash via `Rfc2898DeriveBytes.Pbkdf2`, name validation), members,
   participants, groups, barrier, continue-without-waiting, catch-up, start hold, skip, resume. Inputs are method
   calls (message from member, connect/disconnect, tick(now)); output is an ordered list of (memberId, message).
4. Hosting (`Echosync-Server/Hosting`): `WebApplication`, Kestrel listening on port 2053 (explicitly, not the image
   default 8080), endpoint `/ws`; endpoint `/main` (the 0.10 client) accepts the upgrade and closes with status 1008
   and reason `Echosync protocol v2 required, update the plugin`. Connection handler: receive loop, max message
   4 KiB, bounded send queue of 256 per connection (overflow closes that connection; the client resumes), outputs are
   enqueued in engine order while the channel lock is held, close after 45 s without any client message.
   Forwarded headers with configurable trusted proxies and forward limit (`Echosync__TrustedProxies`,
   `Echosync__ForwardLimit`); the client IP after that is used for logs and throttling. Join throttling: 5 failed
   joins per client IP per minute -> `rateLimited` for the rest of that minute. One server-wide 1 s tick service.
   Console commands (`bot <channel> <password> [delayMs]`, `botoff`, `channels`, `quit`) only while stdin delivers lines
   (null = stop reading, host runs until SIGTERM). Bot = in-process member on the engine API that mirrors the first
   real participant's messages with a delay.
5. Logging via `Microsoft.Extensions.Logging` console plus a daily file under `Logs/` (compose mount kept, writable
   by the image's non-root user); IPs logged as before, display names and passwords never logged.
6. `Echosync-Server.csproj` on `Microsoft.NET.Sdk.Web`, WebSocketSharp removed from the server; Dockerfile on
   `mcr.microsoft.com/dotnet/sdk:10.0` / `aspnet:10.0`; server version 2.0.0; README and `docker-compose.yml` state that the v2 image is
   published only with the server release tag `server-v*` in M4 (image workflow of M0).
7. Tests: codec, engine, hosting integration (Kestrel on port 0 + `ClientWebSocket`, no new package). The v1 tests and
   v1 server files are deleted.

Message table (all JSON objects with `type`; strings unless noted):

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

Connection rules (normative):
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

Sync semantics (normative):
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

Decisions (developer, 2026-12-13): proximity range 10 yalms Euclidean (x, y, z) around the requesting member's last
location; start hold window 5 s; synced skip = barrier.

## Out of scope

- Client side (plugin transport, state machine, game adapter, UI): M2/M3. Until M2 the 0.10 plugin cannot talk to
  this server; nothing is released before M4.
- Deploying the new server to the public host: part of M4.
- Accounts, persistent channels, TLS in Kestrel (TLS stays at the reverse proxy).

## Acceptance criteria

- [x] `docs/protocol-v2.md` contains every message of the message table with its fields, all error codes and the sync semantics of this work package.
- [x] Codec round-trips every v2 message with concrete field values; unknown `type`, a message over 4 KiB and invalid JSON yield `badMessage` (tests).
- [x] Engine tests (concrete member states in, exact `release`/`groupState` outputs checked): barrier releases only when all are ready; after an arbitrary clock advance nobody is released or removed except by the start hold; continue-without-waiting releases exactly the ready members; afterwards the left-behind member becoming ready releases only itself; a stale `ready` for an old line changes nothing; a released member is not counted in its old group; a behind member joins the group when its position matches; joining a fully ready group makes it wait; same-language hash mismatch splits, mixed languages ignore the hash; `choice` and `line` on the same `lineIndex` are separate groups; start hold waits for a nearby idle member and ends on join, on leaving range, on stale location and after the window; no start hold on `lineIndex` > 0; other territory, instance or world is never nearby nor in the same group; disconnect keeps the member as not connected and in its group for any clock advance, resume restores it and re-sends a pending release and the groupState, a channel without connected members is removed after 120 s; leave and exit re-evaluate; synced skip waits for all and accepts continue-without-waiting, free skip releases at once, skip groups ignore `npcKey`.
- [x] Integration tests over real WebSockets: `hello` with protocol 1 -> `protocolMismatch`; a request to `/main` is closed with 1008 and the update reason; wrong password -> `authFailed`; invalid channel name -> `invalidChannel`; the 6th failed join within a minute from one client IP -> `rateLimited`, also behind a trusted proxy with distinct forwarded IPs no cross-client lockout; two clients joining the same new channel concurrently end in one channel; the creator's settings reach later joiners; two clients complete a 3-line dialogue in sync; a client that stops sending is closed with 4000 after 45 s (config injected) and resumes with its token; resuming while the old socket is open closes it with 4001; queue overflow closes with 4002; limits of the connection rules are enforced (`invalidChannel`, cut display name).
- [x] With stdin closed the server idles below 5 % of one core (verification step) and stops cleanly on SIGTERM.
- [x] No WebSocketSharp reference, no v1 `Behaviours/`, `ChannelState.cs`, `UserState.cs`, `BotUser.cs`, `Helper/` in `Echosync-Server`; Dockerfile on non-preview .NET 10 images listening on 2053.
- [x] `VERIFY_LEVEL=quick node .claude/verify.js` green; README server section, `docker-compose.yml` and `CLAUDE.md` describe the v2 server and when its image is published.

## Post-merge checks

- Docker image builds on the Docker host (`docker-host` context) and answers a v2 `hello` on port 2053.

## Open questions

None (decided 2026-12-13, see Decisions).
