# Echosync Roadmap

## M0: Foundation
- [x] Build green on the current KamiToolKit/Echotools pointers, legacy ImGui windows removed
- [ ] Default branch `main` everywhere (local, GitLab, GitHub mirror, GitHub workflows)
- [ ] GitLab CI runs build and tests; mirror depends on it

## M1: Server and protocol v2
- [x] Protocol v2 specified and shared contracts in Echosync-Data
- [x] Server on ASP.NET Core Kestrel WebSockets with the sync logic of protocol v2
- [x] Server bugs fixed (stdin busy loop, timer leak, zone-blind proximity, channel creation race)

## M2: Client core
- [x] Echosync.Core client state machine with tests (fail-open, choice barrier, manual continue, catch-up)
- [x] ClientWebSocket transport with reconnect and version handshake
- [x] Game adapter: Talk, choices, cutscene skip, stable NPC and line identity
- [x] Protocol v2: lineKey grouping and synced skip barrier on the server

## M3: Native UI (KamiToolKit)
- [x] Single-page main window with connection status
- [x] Talk overlay with ready-check icons and "continue without waiting"
- [x] Separate log window (the debug-only fake-user tools were removed again in M4: no DEBUG-only code)

## M4: Release
- [ ] Release test plan written and run in-game with two clients and the bot
- [ ] Plugin and server released

## Backlog
- Shared game data library (rename the echoscd repo; dialogue line lookup NPC -> sheet rows in the style of Echokraut's harvest, moved out of `LineCandidateSource`), then use it here as a submodule. Blocks the M4 release: without it no line gets a row key (T6, T10 failed).
- Cutscene lines with gender-dependent text (Er/Sie) get no row key (no NPC, so no candidates) and split by text
  hash between same-language members. Fix: use the echodata cutscene text lookup (echodata Backlog "Cutscene text
  lookup") as candidates for cutscene lines without a speaker.
