# Echosync 1.0.0.1 / server 2.0.0 release test plan

Plans: `docs/plans/archive/2026-12-14-release.md` (cases, 1.0.0.0) and `docs/plans/archive/2026-12-20-release-pipeline.md`
(release pipeline, 1.0.0.1). Tag `1.0.0.0` exists on GitLab and GitHub but was never released; 1.0.0.1 is the first
1.0 release and the first one through the release pipeline. Pre-release cases run before the release; rollout cases
(S*) run in the release window.

Result field per case: `open` (not run), `pass`, `fail: <note>`, `not checkable: <reason>`. Only the tester fills a
result, and only for a case that ran. Results are committed and mirrored: never write host names, IP addresses,
character, account or Discord names into them; say "test server", "client A", "client B".

## 1. Setup

- **Build under test.** The plugin has no DEBUG-only code, so the Debug build that is deployed to the game PC
  automatically after each green build runs the same code as the release. The release zip is built by the tag
  pipeline's `release-build` job (checklist step 3): a fresh clone of the tagged commit with all submodules
  (Echotools, Echotools/KamiToolKit, echodata), the Echotools ref check, `dotnet build Echosync.sln -c Release
  -p:Platform=x64 -p:EnableWindowsTargeting=true`, all tests, `check-inputs` of the shared release tool (tag equals
  `<Version>` and the manifest, changelog heading `# Echosync <tag>`, writes the API level) and
  `node tools/release/check-plugin-zip.js`. The zip stays at `Echosync/bin/x64/Release/Echosync/latest.zip` and is
  kept as a job artifact for 30 days; S1 runs with that artifact. A local reproduction uses a clean tree,
  `git submodule status --recursive` without `+` or `-`, and deletes `Echosync/bin` and `Echosync/obj` first.
  - Dalamud track and API level of client A and client B (installer > settings): not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted)
- **Test server.** Run `Echosync-Server` from this tree on a host both clients reach. Use `dotnet run --project
  Echosync-Server`, or the image built from `Echosync-Server/Dockerfile` on the Docker host with `./logs` writable for
  UID 1654. Do not use the public server for pre-release cases except P1. Clients connect with `ws://<test server>:2053`
  (the plugin appends `/ws`).
- **Clients.** Client A runs on the game PC with the auto-deployed dev plugin. Client B runs on a second machine with
  its own game configuration (for example macOS with XIV on Mac, which ships Dalamud) and a second account such as a
  free trial; its Dalamud loads the locally built `Echosync/bin/x64/Debug/Echosync.dll` as a dev plugin, so B always
  runs the current build. Under XIV on Mac Dalamud's dev watcher does not see a build overwriting the
  DLL: delete the DLL and write it again as a new file (or reload the plugin by hand) after each build. A second instance on the game PC would share the game's system configuration (resolution)
  with A. Where a case says "different languages",
  B's client language is switched in the launcher (for example English and German).
- **Helpers.**
  - Server console: `bot <channel> <password> [delayMs]` (the bot mirrors a real member), `botoff`, `channels`,
    `quit`.
  - `/es` opens the main window, `/es log` the log window, `/es continue` continues without waiting.
- **When to use the bot.** The bot joins one channel as member "Bot", follows the first member that enters a
  dialogue, and repeats its location, lines, ready messages (lines, choices and skips), skip prompt and cutscene state after `delayMs`. It never
  answers No, never leaves on its own and has no own game language or name. Start it once per channel and leave it
  running; only the cases below change it.

  | Cases | Bot |
  |---|---|
  | W1-W7, W9, L1, U1, U4, T11, P1 | off (`botoff`) or ignore it; T11 needs it off |
  | T1-T4, T7-T10, C-1-C-4, K1, K3, K5, M3, O1, O4, U2 | `bot <channel> <password> 2000`: stands in for client B |
  | M1, M2, O2 (waiting icon) | `bot <channel> <password> 60000`: stays "not ready" long enough to press continue |
  | W8, O3 | bot plus every client available (one bot per server) |
  | B1-B6 | as the case says |
  | T5, T6, T12, K2, K4, K6, O2 (disconnected icon), U3 | client B needed (other language/name, a No answer, a killed process, a leave) |
- **0.10 has no users** (developer statement 2026-12-14): neither the 0.10 plugin nor a 0.10 server is in use, so
  there are no 0.10 compatibility cases and no rollback to 0.10. A 0.10.0.1 server container only serves as a
  "wrong server" target for W9.

## 2. Pre-release in-game cases

### Connection and main window

| ID | Steps | Expected | Result |
|---|---|---|---|
| W1 | A: enter server, channel, password, display name, press Connect. | Status shows connected; member list shows A with its display name. | pass; 2026-12-20: name and state overlapped in the member rows (HorizontalListNode layout), rows now use fixed positions: rerun pass 2026-12-20 (Mac, two members, disconnect and reconnect) |
| W2 | A connected. Change only the cutscene skip option and press Apply; then the display name and Apply; then the channel and Apply; then the server and Apply. | Skip only: saved, no rejoin. Name/password: leave + rejoin same channel. Channel: switch channel. Server: reconnect to the new server. Precedence server > channel > name/password > skip-only. | pass |
| W3 | Type into the server, channel and name inputs without pressing Enter, then press Connect (disconnected) and, in a second run, Apply (connected). | The typed values are used in both runs. | pass |
| W4 | Type new values, press Revert. | Inputs show the stored values again; nothing is applied. | pass |
| W5 | Connect with a wrong password to an existing channel. | Clear error text in the game language; no crash; channel members unaffected. | pass |
| W6 | Server address of a host where nothing listens. Connect, then start a dialogue. | Error/reconnecting status; dialogue advances normally (fail-open). | pass |
| W7 | Switch the game language (or use client B with another language) and trigger W5 and W6. Use the longest error text. | Errors in the game language; long error texts wrap inside the window and are not clipped. | not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted) |
| W8 | Get 24+ members into the channel. The server runs one bot at a time, so more members need extra clients. | Member list shows all members, scrolls, no overlap or crash. If 24 members cannot be reached: `not checkable` with the count reached. | not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted) |
| W9 | Point the server address at a server that answers HTTP but is not an Echosync v2 server (the 0.10.0.1 container), press Connect, wait a minute. | Main window shows "The server refused the connection. Check the server address." (or the game-language text); no crash; reconnect attempts slow down (1, 2, 5, 10, 30 s), no tight loop. | pass |
| W10 | Two game instances on one machine with different characters (one Dalamud configuration). In each, set a different display name and channel and press Apply; reload the plugin in both; log out one and log in with a third character. | Each instance keeps its own values after Apply and after the reload; the third character starts with the shared values and an empty display name; logging out disconnects. | pass (cutscene skip label wraps inside the window after a fix) |

### Talk sync

| ID | Steps | Expected | Result |
|---|---|---|---|
| T1 | A and B in the same channel, same zone/instance, talk to the same quest NPC. | Each Talk box advances only after both clicked. The overlay shows ready/waiting per member and the ready count. | pass 2026-12-19 (client A and B, Mac) |
| T2 | As T1 with a DefaultTalk NPC (a generic NPC with a multi-box text). | Synced per box; the log shows row keys `DefaultTalk/<row>/<column>` with one column per box. | pass 2026-12-20 (client A and B, Mac; an NPC whose SelectString menu loops back: after the occurrence restart at choices the menu and its option texts keep their lineKey per loop and both members stay grouped, also after one looped alone before) |
| T3 | As T1 with a CustomTalk NPC (e.g. an aetheryte/attendant style talk). | Synced; log shows a `custom/<NNN>/<name>` row key. | not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted) |
| T4 | Quest lines from a quest with id >= 100 and one with id < 100 (check the ids in the log). | Row keys use sheet dirs `quest/<NNN>/<Quest.Id>` in folders of 100; both resolve. | not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted) |
| T5 | A and B on different client languages, T1 again. | Lines group by lineKey (log shows the same key on both clients); sync works across languages. | not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted) |
| T6 | A dialogue that contains the player name or gender-dependent text, A and B with different names/genders. | Same row key on both clients; synced. | pass (2026-12-16, echodata build): Silberne Nessel (ENpcBase 1004331, Ul'dah Steps of Nald; gendered DefaultTalk `DefaultTalk/590600/0`), A and B with different genders: A's lineKey 3216E72EBEB8112B (= that row key, occurrence 0), one group `ready 0/2`, released together. An earlier run on another character (lineKey 3BD7B5831F89AA67, NPC not identified) also formed one group of 2 |
| T7 | A row spread over several Talk boxes. | The line counter advances once per box (PostRefresh per box); each box resolves to its row by containment; no desync. | pass (2026-12-17, client A and B) |
| T8 | Advance with mouse click, keyboard confirm and controller confirm. | All three are held until the group is ready, then advance once. | pass (2026-12-17, client A and B) |
| T9 | Release after a held click. | The synthetic Talk click advances exactly one box; no double advance. | pass (2026-12-17, client A and B) |
| T10 | Identity: in T1-T3 check the log for the event and NPC. | Event found in EventState1 (else EventState2); its ObjectId is the speaking NPC; handler types quest 0x0001, DefaultTalk 0x0009, CustomTalk 0x000B. Record the real values if not. | pass (2026-12-16, echodata build): event states stay empty; lines come from the targeted NPC's ENpcData. CustomTalk: Lehrmeister (ENpcBase 1017072, 000B0147), Talk lines and the choice got a lineKey. DefaultTalk + quest: Botulf (1001313; DefaultTalk 00090169 = keys `DefaultTalk/590185/<column>`, quests 00010186, 000104B5, 000100EE), two dialogues, all 6 lines got a lineKey, no unresolved refs. Not covered (no lineKey, handed to echodata): Eustace (1001794) speaks from guildleve handler 0x0006 (logged as unresolved); Otopa Pottopa (1001976) has only Warp 00020009 without a DefaultTalk link (0 rows, not reported as unresolved) |
| T11 | Solo: A alone, no other member nearby. | Dialogue advances normally (passthrough). | pass (2026-12-17) |
| T12 | Auto-advance: game auto-advance on, then Echokraut auto-advance, each with A and B synced. | Observe only. Record whether the barrier holds. A bypass is not a fail; it goes to the roadmap Backlog and stays in the changelog's known limitations. | not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted) |

### Choices

| ID | Steps | Expected | Result |
|---|---|---|---|
| C-1 | SelectString choice with A and B; A picks first, with the mouse and in a second run with the keyboard. | A waits until B picked (the pick is held at the list, the list stays open); then each client applies its own pick (`FireCallbackInt(index)`). | pass 2026-12-19 (client A and B, Mac; mouse and keyboard) |
| C-2 | CutSceneSelectString (choice inside a cutscene). | As C-1. | not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted) |
| C-3 | Pick with the controller. | Held and released like a mouse pick (`ListItemClick` at the list). | not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted) |
| C-4 | Choice that opens directly after a Talk line, and one without Talk visible. | Options are known at PostSetup (log). The Talk overlay shows during the choice only while Talk is visible. | pass 2026-12-19 (client A and B, Mac) |
| C-5 | Talk visible behind a SelectString choice and behind the skip prompt; click an option with the mouse. | The click picks the option (held as in C-1) and never advances Talk below it. | SelectString choice: pass 2026-12-19 (client A and B, Mac); behind the skip prompt: pass 2026-12-19 (client A and B, Mac) |

### Cutscene skip

| ID | Steps | Expected | Result |
|---|---|---|---|
| K1 | Channel created with synced cutscene skip. A and B in a cutscene; A opens the skip prompt (Esc on Talk) while B keeps clicking Talk; then both open it and pick Yes. | The skip prompt (SelectString, Yes 0 / No 1) shows the skip overlay; opening it changes no line group (A and B keep advancing Talk in sync, B sees the hint "Waiting for skip"); Yes is held until both picked Yes, then both skip (`FireCallbackInt(0)`). | pass 2026-12-17 (client A and B, Mac; after the T6 skip vote, list-pick hold and cutscene re-entry); rerun 2026-12-20 with the logging instance: pass) |
| K2 | K1, one answers No. | No is never held and closes the prompt (the member leaves the vote, its line stays in sync); the other Yes stays held until continue or until both picked Yes. | pass 2026-12-17 (client A and B, Mac; after the T6 skip vote, list-pick hold and cutscene re-entry) |
| K3 | Log around K1. | Same eventKey before and after the skip; the prompt was classified as skip prompt (SelectString during OccupiedInCutSceneEvent/WatchingCutscene). | pass 2026-12-20 (log of the K1 rerun: "Esc on Talk: inCutscene=True, passes for the skip prompt", the Yes pick taken as "skip Yes held" and answered with Yes after both readied; eventKey is event:none before and after, as measured in T10, and the skip caused no re-entry) |
| K4 | Teleport confirmation, an item discard SelectYesno and a SelectString menu outside cutscenes (for example an NPC shop menu) while connected. | No skip overlay, nothing is held. | pass 2026-12-19 (client A and B, Mac) |
| K5 | Open the skip prompt, then load (or reload) the plugin while it is open. | The skip overlay appears. | pass 2026-12-18 (client A and B, Mac) |
| K6 | Channel with free skip mode. | No skip overlay and no hint; Yes skips at once; Talk lines stay synced. | pass 2026-12-19 (client A and B, Mac) |
| K7 | Synced channel. A and B start the same cutscene; A opens the skip prompt before the first Talk box and picks Yes while B still watches. Then repeat with Talk advances while the vote is open (the other member keeps clicking Talk). | A is held until B also picks Yes (B sees the hint, its overlay shows the waiting count); continue on A releases A alone. The vote survives every Talk advance (ready count stays, no new Yes needed; decision 2026-12-18). | pass 2026-12-18 (client A and B, Mac; first run 2026-12-17 reset the vote on every Talk advance, fixed: the vote lasts while the prompt is open) |
| K8 | Synced channel. A and B in a Talk dialogue outside a cutscene and in a cutscene that cannot be skipped; A presses Esc on Talk while B is not ready. | Outside the cutscene Esc is held like a click (log "Esc on Talk: inCutscene=False") and A stays on the line until B is ready. Record the log line for the unskippable cutscene: with inCutscene=True Esc still advances there (known gap, second stage needed). | outside a cutscene: pass 2026-12-19 (client A and B, Mac; log "Esc on Talk: inCutscene=False, handled as advance"); unskippable cutscene: not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted) |
| K9 | Synced channel, cutscene replay (Unending Journey): A and B play two different cutscenes one after the other, then the same one. | At each cutscene start both log "enter (CutsceneStarted)" and start at line 0; in the shared cutscene they are in one line group from the first Talk box. | pass 2026-12-17 (client A and B, Mac; after the T6 skip vote, list-pick hold and cutscene re-entry) |

### Manual continue

| ID | Steps | Expected | Result |
|---|---|---|---|
| M1 | A ready, B not; A presses the overlay "Continue without waiting". | All ready members advance; B stays on its line, catches up alone and rejoins on a shared line. | pass 2026-12-20 (client A and B, Mac) |
| M2 | As M1 with `/es continue`. | Same as M1. | pass 2026-12-20 (client A and B, Mac) |
| M3 | Click the overlay button while Talk and, in a second run, the skip prompt (SelectString) is open. | The click never advances Talk and never picks an option itself; only the continue takes effect. | skip prompt part: pass 2026-12-18 (client A and B, Mac; only the clicking member skips, no option picked); Talk part: pass 2026-12-19 (client A and B, Mac) |

### Overlay and click guard

| ID | Steps | Expected | Result |
|---|---|---|---|
| O1 | Overlay above Talk and above the skip prompt (SelectString), with the Echokraut toolbar shown. | Overlay fully visible, not clipped, no overlap that hides buttons. Record the overlap if any. | Talk: pass after fixes (no background, then dark tooltip frame; now the Talk parchment, right-aligned behind Talk's top edge, dark text). Skip prompt: pass 2026-12-17 (window frame, centred above the prompt and tucked behind it). Overlay button: the overlays moved into a KamiToolKit overlay layer after the button only reacted where it overlapped the host addon; whole button clickable in cutscenes and normal talks, position unchanged, no Talk advance (in game 2026-12-17, Mac). |
| O2 | Ready, waiting and disconnected members (for disconnected, end B's game process during a dialogue: no leave is sent). | Icons show the intended meaning: blue check mark ready (60081), grey question mark waiting (60072), red cross disconnected (61502). Record better ids if not. | pass after fix (icons scaled to the node and sized by the measured glyph share) |
| O3 | 9+ members in one group (one bot, clients). | At most 8 rows, no crash. If 9 members cannot be reached: `not checkable` with the count reached. | not checkable: 2 members reached (client A and B, no bot) |
| O4 | Main and log window placed over the Talk box. Click inside them at HUD scale 100 % and the largest scale, including the right and bottom strip. | Talk never advances from these clicks. | pass (2026-12-17) |

### Log window

| ID | Steps | Expected | Result |
|---|---|---|---|
| L1 | `/es log`: switch tabs, change filters during a dialogue. | Only data rows update; filters apply; no flicker or crash. | not checkable: not run, skipped by developer decision 2026-12-20 (risk accepted) |

### Unload and reload

| ID | Steps | Expected | Result |
|---|---|---|---|
| U1 | Both windows open, cursor in a text input, disable the plugin. | No crash, no "not disposed" errors in the Dalamud log. | pass (2026-12-17); the NullReferenceException in `MainWindow.Refresh` seen 2026-12-17 on reload is fixed (no node access after `Dispose`/`OnFinalize`): rerun pass 2026-12-20 (Mac, no exception in the in-game log) |
| U2 | Disable while Talk is open and the overlay is shown. | No crash; Talk stays usable. | pass (2026-12-17, client A and B) |
| U3 | Disable while in a sync group with B. | B sees A leave; B's barrier no longer waits for A. | pass (2026-12-17, client A and B) |
| U4 | Enable again after U1-U3. | Connects (if connect at start is on), windows work. | pass (2026-12-17) |
| U5 | Overlay detach: (a) close Talk normally, then (b) the skip prompt (SelectString); (c) change zone (teleport or instance entry) right after a Talk line and while the skip prompt is open; after each, open the next Talk and the next skip prompt; finally disable the plugin. KamiToolKit 15ef2f4 skips `AddonController.OnFinalize` while the addon is not ready, so the overlay may stay bound to a freed addon. | No crash, no KamiToolKit or "not disposed" errors in the Dalamud log; the next Talk and skip prompt show the overlay again; clicks where the old overlay button was do not get swallowed once the addon is gone. | (b) skip prompt closed and reopened: pass 2026-12-18 (client A and B, Mac); (a), (c) after a Talk line and the final disable: pass 2026-12-19 (client A and B, Mac; no Echosync errors in the log); (c) while the skip prompt is open: pass 2026-12-19 (client A and B, Mac) |

A crash in U1, U2 or U5 is fixed by porting Echokraut's close-wait/focus guard (U5: detach on the addon's own close or close-wait instead of `OnFinalize`).

**Rerun on KamiToolKit 15ef2f4.** The native UI results dated 2026-12-17 (W*, O1-O4, L1, M*, U1-U4) ran on
KamiToolKit ed99707. Commit 11dc699 moved to 15ef2f4 (through Echotools f8047e5); rerun them on 15ef2f4 and add the
new result next to the old one. Result: rerun on 15ef2f4 pass 2026-12-20 (client A and B, Mac; main window, log window,
overlays, the M and U cases run in this pass).

### UI rerun after KamiToolKit 2e5f35e

The Echotools pointer of the release pipeline (Echotools `ee7642b`) moves KamiToolKit from 15ef2f4 to 2e5f35e
(`git -C Echotools/KamiToolKit log --oneline 15ef2f4..2e5f35e`):

- `909ef1e` Add INode interface to node interfaces (node interfaces, color nodes, `ListBoxNode`).
- `2e5f35e` Update collision when resetting list options (`ListNode` updates the addon's collision list).

Echosync builds unchanged against it. The list layouts are used by `MainWindow` (settings, status, member list) and
`LogWindow` (headers, filters, rows). Rerun the 15ef2f4 rerun set on a build with this pointer, before the tag; add
the result in this table, the results above stay.

| ID | Steps | Expected | Result |
|---|---|---|---|
| R1 | W1-W10 on 2e5f35e. | As W1-W10. | pass 2026-12-20 (developer, Debug build on ee7642b) |
| R2 | O1-O4 on 2e5f35e. | As O1-O4. | pass 2026-12-20 (developer, Debug build on ee7642b) |
| R3 | M1-M3 on 2e5f35e. | As M1-M3. | pass 2026-12-20 (developer, Debug build on ee7642b) |
| R4 | U1-U5 on 2e5f35e. | As U1-U5. | pass 2026-12-20 (developer, Debug build on ee7642b) |
| R5 | Member list: A and B connected; B leaves and rejoins, changes its display name (Apply), then B's game process ends during a dialogue. | Member rows follow each change; name and state never overlap (W1 fix); no stale row; the inputs and buttons above the list stay clickable. | pass 2026-12-20 (developer, Debug build on ee7642b) |
| R6 | Log window: `/es log` open during a synced dialogue; let rows arrive, scroll, switch tabs, change filters, click the filter inputs. | Rows update and scroll; filters apply; every input and tab stays clickable after rows are rebuilt; no crash. | pass 2026-12-20 (developer, Debug build on ee7642b) |

## 3. Pre-release server and bot cases

| ID | Steps | Expected | Result |
|---|---|---|---|
| B1 | `bot <channel> <password> 2000` and talk to an NPC alone. | The bot mirrors you and becomes ready after about 2 s; the barrier releases then. | not checkable: bot cases dropped by developer decision 2026-12-19 (bot too hard to steer; its barrier role is covered by client B) |
| B2 | `channels`, then `botoff`, then `channels`. | `channels` prints `connected/members` and the skip mode per channel; after `botoff` the bot is gone from the counts. | not checkable: bot cases dropped by developer decision 2026-12-19 (bot too hard to steer; its barrier role is covered by client B) |
| B3 | All members disconnect; wait 2 minutes; `channels`. | The channel is removed after 120 s, not before. | pass 2026-12-19 (test server; a probe client joined a fresh channel and closed: listed as 0/1 after 103 s, gone at 139 s) |
| B4 | Stop the server during a synced dialogue, wait, start it again. | Clients advance normally while it is down (fail-open), reconnect with growing delays, rejoin the channel. | pass 2026-12-20 (client A and B, Mac, test server stopped about 100 s: Talk advanced without waiting (log "advance Proceed: status=WaitingToReconnect"), retries after 1, 2, 5, 9, 31, 25 s with jitter, both rejoined, channel 2/2) |
| B5 | Read the server log file after the cases above. | No display names and no passwords in it. | pass 2026-12-19 (test server log files 2026-12-17 to 2026-12-19: no display names, no passwords; client IPs and member ids only) |
| B6 | `quit`. | Server stops; clients show disconnected and reconnect later. | pass 2026-12-19 (test server; container exits 0, client logs ServerShutdown, retries with growing delays, rejoins after the restart, channel 2/2) |

## 4. Pre-release compatibility and deployment cases

| ID | Steps | Expected | Result |
|---|---|---|---|
| P1 | Deploy the v2 image built from this tree as the new public server `wss://echosync.rennagasaki.dev` behind its reverse proxy, before the release (the address has no users until the plugin is published). Run it on the host and proxy path that serve the address after the release, not on an interim server: the checks below depend on that proxy. No registry holds a v2 image before the release (publishing to ghcr would move `:latest` for self-hosters), so the image is built locally and copied to the host without a registry (`docker save` / `docker load`) under a local tag. Settings: `Echosync__TrustedProxies` set to the proxy, `logs/` writable for UID 1654. | `/ws` upgrades; `/main` reaches the server and gets 1008; a connection stays open over 60 s without a dialogue (proxy timeouts longer than the 15 s ping and the 45 s idle close); the server log shows the real client IP, not the proxy's; log files are written. | pass 2026-12-20 (server commit 87b7661, image built locally from a clean archive, never pushed; on the host and proxy path that serve the public address after the release): `/ws` answered 101 through the proxy; `/main` got close 1008 with the update message; two clients stayed connected 79 s and 3.5 min without a dialogue, no close or reconnect; the server log shows the clients' public addresses, not the proxy's; daily log file written by uid 1654. Two clients synced a Talk line; idle CPU 0.1-0.2 %, memory 68-88 MiB, no restarts. Server and protocol code unchanged since 87b7661 (checked at 7cd5799); a release candidate that changes `Echosync-Server/` or `Echosync-Data/` needs P1 again |

## 5. Mixed-state matrix

Who sees which combination during and after the release. The evidence column names the case or test that
covers it.

| Plugin | Server | Who, when | Behaviour | Evidence | Risk |
|---|---|---|---|---|---|
| 0.10 | any | Nobody: 0.10 has no users (developer statement 2026-12-14) | A 0.10 plugin gets a 1008 close from the v2 server and stays disconnected | server tests `Hosting/` (`/main` 1008) | none |
| 1.0 | 0.10 or a wrong address | Nobody in the plan order; anyone with a mistyped server address | "Server refused the connection", reconnect with backoff | W9 | low |
| 1.0 | public 2.0 | Everyone after the window | Full sync | sections 2-3, S1 | covered by the test plan |
| 1.0 | self-hosted `:latest` | Self-hosters at their next pull after the `server-v2.0.0` tag | Like public 2.0 | docker-compose comment, changelog | none |
| any | any | README and website after the branch pipeline on `main` | Describe 1.0 while plugin and server may still be 0.10 | - | short when the branch step runs right before the window |
| tag `1.0.0.1`, no release | - | Anyone on GitHub between step 3 and step 5 | Tag visible, no GitHub release, pluginmaster unchanged | - | none |
| pluginmaster 0.10.0.0 (stable and testing) | - | Until `github-release` of 1.0.0.1 runs | Installer offers 0.10.0.0 with API 14, which does not load on API 15 | - | none beyond today |
| pluginmaster 1.0.0.1 (testing and stable) | 2.0 | After `github-release` with `RELEASE_ALSO_STABLE=1` (step 5) | Installer offers 1.0.0.1 on both channels at once; downloads `latest.zip` from the published GitHub release `Echosync - v.1.0.0.1`; the rollout file is written, so the daily promote prints "already promoted" | Echotools ReleaseTool tests (`pluginmaster-beta --also-stable`, promote after it), S2 | the job publishes the release before it writes the pluginmaster, so the links never point at a draft |
| pluginmaster 1.0.0.2 and later (testing, then stable) | 2.0 | After `github-release` without `RELEASE_ALSO_STABLE` | Testing users get the new version; stable keeps the previous one until Echokraut's daily schedule promotes it after 3 days; `hold` in the rollout file stops that | Echotools ReleaseTool tests (`pluginmaster-beta`, `pluginmaster-promote`) | the promotion depends on Echokraut's schedule, which promotes every rollout file |
| IconUrl on `master` | - | Until the manual pluginmaster commit of step 7 | GitHub `master` keeps the last snapshot, the icon still loads | S2 | broken icon if `master` is deleted before step 7 |

## 6. Release and rollout checklist (developer)

Run in this order. Each step names its check. Time budget for the window (step 4 to step 6): about 30 minutes.

1. **Pre-release done.** Every case in sections 1-4 and the UI rerun block (R1-R6) has a result, no `fail` open,
   the release pipeline plan is finished and the full verify on `main` is green. P1 ran on server commit 87b7661: if
   `Echosync-Server/` or `Echosync-Data/` changed since, run P1 again first. Already done 2026-12-20: default branch
   `main` on GitLab and GitHub, mirror pipeline green, tag `1.0.0.0` mirrored.
2. **CI variables on the Echosync project.** `RELEASE_ALLOWED_USER`, `PLUGINMASTER_PROJECT`,
   `MYDALAMUDPLUGINS_TOKEN`, `PLUGINMASTER_TRIGGER_TOKEN`; `GITHUB_USER` and `GITHUB_PAT` come from
   the group. Tags are protected by `*`, so protected variables reach tag pipelines. Track the token expiry dates per
   project like Echokraut's.
3. **Plugin tag.** Publish tag `1.0.0.1`. Check: the tag pipeline's `release-build` (ref check, build, tests,
   `check-inputs` with API level 15, `check-plugin-zip.js` ok) and `mirror-to-github` are green; the tag exists on
   GitHub. `github-release` waits as a manual job.
4. **Window.**
   1. Publish tag `server-v2.0.0`. Check: GitLab tag pipeline green, GitHub workflow "Build Server Image" green,
      ghcr has `:2.0.0`, and `:latest` has the same digest.
   2. Switch the public server `echosync.rennagasaki.dev` from the local P1 image to `:2.0.0` pinned by its digest,
      same settings (proxy timeouts, `Echosync__TrustedProxies`, writable log dir).
   3. S1 (below) with the `release-build` artifact zip.
5. **Publish.** Only after S1 passed: start `github-release` of the `1.0.0.1` tag pipeline with the variable
   `RELEASE_ALSO_STABLE=1`. It publishes the GitHub release (Discord post) and writes testing and stable into the
   pluginmaster, then starts the pluginmaster mirror. Not while Echokraut's daily promote schedule runs (both write
   the pluginmaster; the push retry covers one collision only).
6. **S2** (below).
7. **Pluginmaster follow-up.** A manual pluginmaster commit sets the Echosync `IconUrl` to `main` (and fixes the
   Punchline typo). Not while a pipeline writes the pluginmaster.
8. **Cleanup.** Delete GitHub `master`. Then the roadmap ticks "Default branch `main` everywhere" and "Plugin and
   server released" follow in a small commit.

Later plugin releases: tag, `release-build` green, start `github-release` without `RELEASE_ALSO_STABLE`; Echokraut's
schedule promotes to stable after 3 days.

### Rollback per phase

- **After step 3:** the tag `1.0.0.1` is public on GitHub, but nothing is released or offered. A fix needs 1.0.0.2;
  the tag stays (the mirror never moves an existing GitHub tag).
- **After step 4.1, before step 5 (S1 failed):** `github-release` is not started, so nothing is offered. The public
  server stays on 2.0 (no 0.10 users to serve); fix forward with `server-v2.0.1` and/or plugin 1.0.0.2, then
  repeat 4.3.
- **After step 5:** fix-forward only (1.0.0.2, `server-v2.0.1`); Dalamud never downgrades an installed plugin.
  `hold` in the rollout file stops later promotions of a testing version.

### Rollout cases

| ID | Steps | Expected | Result |
|---|---|---|---|
| S1 | Two 1.0 Release clients against `wss://echosync.rennagasaki.dev`: connect, one synced Talk line, one choice, manual continue. | As T1, C-1, M1. | pass 2026-12-20 (client A and B, Mac; `release-build` zip of tag 1.0.0.1 against the public 2.0.0 server) |
| S2 | In the plugin installer, after the pluginmaster publication (step 5). | 1.0.0.1 offered as stable and as testing version; install works; the icon shows; "Receive plugin testing versions" is not greyed out. | pass 2026-12-20 |

## Next plugin release: cutscene row keys

Cases for the first release after 1.0.0.1 with the cutscene text index (plan
`docs/plans/archive/2026-12-21-cutscene-row-keys.md`; work package of the same name). Same result field rules as
above. Clients A and B run the new version; C runs 1.0.0.1 where a case says so. The log lines
`line <n> Line key=<lineKey> source=npc|cutscene|none` and `exact=.. page=.. cont=.. picked=.. ms=..` show how a line
was keyed.

| ID | Steps | Expected | Result |
|---|---|---|---|
| T13 | A female and B male character, same language, a cutscene line whose text differs by gender (Er/Sie, er/sie). | Both log `source=cutscene` with the same lineKey; one group, released together. | open |
| T14 | A cutscene or quest row long enough to be split over two Talk boxes. | Both boxes keyed (`source=cutscene`); the second box via the continuation (`cont>0`); A and B stay grouped on both. | open |
| T15 | An ARR quest Talk line outside a cutscene whose NPC candidates do not cover it (log `source=cutscene` expected). | Keyed from the index; A and B grouped. | open |
| T16 | A SYSTEM notice shown in Talk without a speaker. | Keyed from the index (`source=cutscene`). | open |
| T17 | A line from a row with a noun or sheet macro (e.g. an item or place name inserted by the game). | No key (`source=none`, textHash only); no other row's key. | open |
| T18 | A short generic line ("...", "Yes.") right after a single-box row, and right after the last box of a two-box row. | Record whether it gets the previous row's key (known limit: after a multi-box row it may). | open |
| T19 | Idle NPC Talk (DefaultTalk/CustomTalk NPC) whose NPC candidates miss a line. | No false cutscene key (`source=none`). | open |
| T20 | Release build on the gaming PC: play a cutscene and quest Talk with several lines that miss the exact lookup. | No noticeable hitch per Talk box; record the `ms=` values (Debug measurement in echodata: 6-9 ms per miss). | open |
| T21 | Japanese client: T13 and T14 again. | As T13/T14; record the page hit counts. | open |
| T22 | A gender-dependent row whose number of Talk boxes differs between the female and the male text. | Record how A and B group after that row (expected: they split at the end of the row like members of different languages). | open |
| T23 | A female and B male (new version) and C on 1.0.0.1, same language, a gender-dependent cutscene line. | A and B are not grouped together (split by textHash after merging into C's group, documented limitation); nobody hangs. | open |
| U6 | Disable the plugin within 2 s of enabling it (index still building). | No error in the Dalamud log (the holder is disposed before the release, so no "build cancelled" line appears); enabling again logs "cutscene text index ready" again. | open |
| U7 | Note the game's memory use with the plugin loaded (index ready), then disable it. | Memory drops by roughly the index size (65-110 MB) after unload. | open |

Mixed states for this release (server unchanged):

| Members on the line | Behaviour | Evidence | Risk |
|---|---|---|---|
| 1.0.0.1 + 1.0.0.1 | as today: same gender together, different gender split | M4 cases | none |
| 1.0.0.1 + new | the new member's key group merges into the 1.0.0.1 index group and splits by textHash: same gender together, different gender split; any hyphenated line splits even with the same gender | `SyncChannel.ComputeGroups`, T23 | low, ends when all update |
| new + new | grouped by the cutscene key across genders and names | `CutsceneKeyIntegrationTests`, T13 | covered |
| new (female) + new (male) + 1.0.0.1 | the two new members are not together (merge into the key-less group, split by textHash) | T23 | as today |
| new + new, one without a key (ambiguous, unindexed row, index still building) | merge into the key-less member's group, split by textHash | `CutsceneKeyIntegrationTests` | as today |
| new DE + new FR | grouped by key while both see the same number of Talk boxes | protocol rule | existing |
| new + new, different `npcKey` | split (the key group includes `npcKey`) | `SyncChannel.LineKeyGroupKey` | existing |

## 7. Mapping: M4 assumptions and UI checks to cases

| CLAUDE.md item | Cases |
|---|---|
| EventState1/EventState2 holds the event, ObjectId finds the NPC | T10 |
| Handler types quest/DefaultTalk/CustomTalk, row ids | T1-T3, T10 |
| DefaultTalk key and one column per box | T2 |
| Sheet dirs quest/custom in folders of 100, script text column 1 | T3, T4 |
| ISeStringEvaluator resolves name and gender macros | T5, T6 |
| Row spread over several boxes resolves by containment | T7 |
| Event wraps the cutscene (same eventKey before and after a skip) | K3 |
| PreventOriginal suppresses Talk advance and CutSceneSelectString picks; suppressing the PopupMenu ListItemClick holds SelectString picks (mouse, keyboard; measured 2026-12-17) | T8, C-1, C-2, K1 |
| Synthetic Talk click passes PreReceiveEvent | T9 |
| Controller confirm InputReceived InputId 1 / ListItemClick | T8, C-3 |
| FireCallbackInt(index) picks, FireCallbackInt(0) answers Yes | C-1, K1 |
| SelectString in cutscene states is the skip prompt (Yes 0 / No 1; measured 2026-12-17) | K1-K4 |
| Talk PostRefresh per box | T7 |
| Choice options filled at PostSetup | C-4 |
| Non-101 upgrade detection (real socket; through the proxy the v2 server upgrades) | W9, P1 |
| Overlay placement above Talk and the skip prompt (SelectString), Echokraut toolbar, clipping | O1 |
| Icon ids in OverlayIcons (60082 did not exist; now 60081/60072/61502) | O2 |
| Overlay Continue never advances Talk or picks a list option, does call continue | M1, M3 |
| Own-window clicks over Talk at HUD scale 100 % and above | O4 |
| Skip overlay only on the cutscene skip prompt, also when open at load | K4, K5 |
| A list click never reaches Talk below the list (measured 2026-12-17: it did) | C-5 |
| Esc on Talk advances Talk outside a skippable cutscene (measured 2026-12-17); whether an unskippable cutscene sets a cutscene flag is unmeasured | K8 |
| Controller picks on the skip prompt and on choices arrive at the PopupMenu like keyboard picks (not measured: no controller on 2026-12-17) | C-3, K1 |
| Choices show the Talk overlay only while Talk is visible | C-4 |
| Unload with both windows open and a focused input, and while Talk is open | U1, U2 |
| Overlay detach on Talk/skip prompt close, zone change and unload (KamiToolKit 15ef2f4 OnFinalize) | U5 |
| Inputs: typed without Enter then Connect/Apply; Revert | W3, W4 |
| Log tab switch and filters | L1 |
| Error text wrapping; member list with 24+ members | W7, W8 |
