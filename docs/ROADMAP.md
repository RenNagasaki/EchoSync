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
- [x] Separate log window, fake-user tools only in debug builds

## M4: Release
- [ ] Release test plan written and run in-game with two clients and the bot
- [ ] Plugin and server released

## Backlog
