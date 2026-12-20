# Echosync 1.0.0.1

The first 1.0 release. Version 1.0.0.0 was tagged but never released.

## Breaking change: update everyone, together
- Echosync 1.0 speaks the new sync protocol v2. It only connects to a v2 server, and 0.10 plugins can no longer
  connect to it. Everyone in your group has to update to 1.0.
- New public server address `wss://echosync.rennagasaki.dev` (v2). The old address is shut down. New installs use the new address;
  an existing configuration keeps its stored server, so enter the new address in `/es`.
- Self-hosted servers: use the image `ghcr.io/rennagasaki/echosync-server:2.0.0` (`:latest` is v2 from now on).
  Settings live in the `Echosync` configuration section; behind a reverse proxy set `Echosync__TrustedProxies`.

## New
- One-page main window (`/es`): connection settings, status and errors in your game language, channel members with
  their connection state. Typed values take effect with Connect / Apply; Revert restores the saved values.
- Display name (up to 24 characters) that the other members see.
- Sync overlay above the dialogue box: ready / waiting / disconnected per member, the ready count, who else in the
  same dialogue is behind or ahead, and a "Continue without waiting" button (also `/es continue`).
- Choice dialogues are synced: the group waits until everyone has picked. A menu the dialogue returns to stays in sync,
  however often each player went through it before.
- Synced cutscene skip per channel: everyone watching the cutscene picks Yes on the skip prompt, then all skip
  together. Opening the prompt does not stop the dialogue sync, and the others see who is waiting for the skip.
- Separate log window (`/es log`).

## Changed
- Nobody is dropped or advanced automatically any more (no 30 second timeout). Waiting players release everyone
  who is ready with "Continue without waiting"; a player left behind catches up alone and rejoins on a shared line.
- Lines are matched across different game languages where the game text allows it.
- Never blocks the game: when the server is unreachable or the connection drops, dialogue advances normally, and
  the plugin reconnects in the background.
- New native game UI; the old windows are gone.

## Known limitations
- Auto-advance (the game's own or another plugin's) is not synced yet.
- Different cutscenes in the same area and quest event wait for each other's skip.
- Cutscene lines whose text depends on the character's gender are not matched between players of different genders
  yet; such a line falls back to waiting only for players with the same text.
- In a cutscene that cannot be skipped, Esc on a dialogue box may still advance it without waiting.
- After a skip released with "Continue without waiting", the line counters of the skipped and the waiting players can
  differ for the rest of that quest event.
