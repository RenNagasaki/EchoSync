<p align="center"><img src="site/images/icon.png" width="96" height="96" alt=""></p>
<h1 align="center">Echosync - Sync the Story, Together</h1>

<p align="center"><a href="https://discord.gg/5gesjDfDBr"><img src="https://img.shields.io/badge/Join-Discord-blue" alt="Discord"></a></p>

Echosync synchronises FFXIV dialogue progression between players. When you and your friends talk to the same NPC, the dialogue only advances once everyone has clicked — so nobody accidentally skips ahead.

## Features

- **Dialogue sync** — dialogue boxes (Talk), choice dialogues and, per channel, the cutscene skip prompt are gated. Clicking advance sends a ready signal to the server; the dialogue only progresses once every player in the sync group has clicked.
- **Sync overlay** - above the Talk box (and above the cutscene skip prompt in channels with synced skip) a panel lists your sync group with a ready / waiting / disconnected icon per player, the ready count (e.g. `1/2 ready`), who else in the same dialogue is behind, ahead or elsewhere, the short start wait for nearby players, and a **Continue without waiting** button.
- **Main window** - one page to set up the connection, see its status and errors in your game language, and see the channel members with their connection state.
- **Server-side sync groups** — players in the same world, zone and instance are grouped by NPC, event and line (a language-independent line key where the game text can be matched, else the line number). Nearby idle players trigger a short catch-up window at the first line.
- **Nobody is dropped automatically** — there is no timeout. Waiting players use `/es continue` to release everyone who is ready; a player left behind catches up alone and rejoins the group on a shared line.
- **Never blocks the game** — when the server is unreachable or the connection drops, dialogue advances normally.
- **Solo passthrough** — if you start a dialogue alone and no synced players are nearby, dialogue advances normally.
- **Special NPC filter** — optionally restrict syncing to NPCs with a marker above their head (quest givers, etc.).
  Cutscenes and the cutscene skip prompt are always synced.
- **Connect at start** — auto-connect to the sync server when the plugin loads.
- **Password-protected channels** — each channel requires a password so only your group can join.
- **Server bot** — the server can spawn a bot that mirrors a real player's dialogue, useful for solo testing.
- **Localization** — UI supports English, German, French, and Japanese.

## Plugin Setup

1. Install the plugin via the Dalamud plugin installer.
2. Open the main window with `/es` or via the Dalamud plugin list.
3. Enter the **Sync server** address (default: `wss://echosync.rennagasaki.dev`).
4. Enter a **Sync channel** name and **Sync password** — share both with your friends. Optionally enter a
   **Display name** (up to 24 characters) that the others see; without one you show up as "Anonymous".
5. (Optional) Tick **Synced cutscene skip** if everyone should skip cutscenes together. The mode is set when a channel
   is created, so it only takes effect for the player who creates the channel.
6. Click **Connect**.
7. (Optional) Enable **Connect at start** to auto-connect on plugin load.
8. Start a dialogue with any NPC — the plugin handles the rest.

Typed values only take effect through the buttons: **Connect** while disconnected, **Apply** while connected (a new
server or channel switches the connection, a new display name or password leaves and rejoins the channel), **Revert**
restores the saved values, **Disconnect** leaves the channel.

> **Note:** the password field is plain text, the game's native text input cannot hide it. Keep that in mind when you
> stream or share screenshots of the main window.

> **Note:** versions after 1.0.0.1 keep a cutscene text index in memory while the plugin is loaded (about 65-110 MB
> for your game language, built in the background at load and shared with other plugins that use the same index).
> It lets cutscene lines with gender- or name-dependent text sync for players of different genders.

### Windows

| Window | Opened with | Content |
|--------|-------------|---------|
| Main window | `/es`, the Dalamud plugin list (settings or main UI button) | Enabled, Only special NPCs, Connect at start, server, channel, password, display name, synced cutscene skip, Connect / Apply / Revert / Disconnect, connection status and error, the channel's cutscene skip mode, channel members, **Open log** |
| Log window | `/es log` or **Open log** in the main window | Plugin logs (General and Sync tabs) with filters |

Clicks inside these windows and on the overlay's button never advance the dialogue behind them.

## Commands

| Command | Description |
|---------|-------------|
| `/es` | Opens or closes the main window |
| `/es log` | Opens or closes the log window |
| `/es continue` | Continue without waiting: releases every player of your group who is ready (same as the overlay button) |

## Server

Echosync requires a server to coordinate dialogue sync between players. You can use the public server at `wss://echosync.rennagasaki.dev` or host your own.

The server listens on port **2053**. Make sure this port is reachable for your players (firewall/port forwarding).

### Option 1: Docker

Pull and run the pre-built image from GitHub Container Registry:

```bash
docker run -d -p 2053:2053 --name echosync-server ghcr.io/rennagasaki/echosync-server:latest
```

Or use `docker compose`:

```yaml
services:
  echosync-server:
    image: ghcr.io/rennagasaki/echosync-server:latest
    ports:
      - "2053:2053"
    restart: unless-stopped
```

To pin a version, use a release tag such as `:2.0.0` instead of `:latest`.

### Option 2: From source

With the .NET 10 SDK, from a clone of this repository (`git clone --recursive`):

```bash
dotnet run --project Echosync-Server -c Release
```

> **Protocol v2:** server 2.0 and plugin 1.0 speak protocol v2 on the WebSocket endpoint `/ws` (JSON messages, spec in
> [docs/protocol-v2.md](docs/protocol-v2.md)). Plugin 1.0 needs a 2.0 server; 0.10 plugins connecting to `/main` are
> closed with the message "Echosync protocol v2 required, update the plugin".

### Server Configuration

Settings come from environment variables (`Echosync__<Name>`) or `appsettings.json` (section `Echosync`):

| Setting | Default | Meaning |
|---------|---------|---------|
| `Port` | `2053` | Listening port. |
| `ListenAddress` | all interfaces | IP address to listen on. |
| `TrustedProxies` | empty | Reverse proxy IPs or CIDR networks, comma separated; only their `X-Forwarded-For` is trusted. |
| `ForwardLimit` | `1` | Number of proxy hops to evaluate. |
| `IdleTimeout` | `00:00:45` | A connection without any message for this long is closed. |
| `EmptyChannelRemovalDelay` | `00:02:00` | A channel without connected members is removed after this delay. |
| `FailedJoinLimit` / `FailedJoinWindow` | `5` / `00:01:00` | Failed joins per client IP before `rateLimited`. |
| `LogDirectory` | `Logs` | Daily log files; display names and passwords are never logged. |

### Server Commands

When running interactively (`docker run -it` or standalone), the server accepts these commands. With stdin closed
(for example a detached container) the server simply runs without a console.

| Command | Description |
|---------|-------------|
| `bot <channel> <password> [delayMs]` | Adds a bot to the channel. It joins like a player, mirrors the first real player's dialogue and becomes ready after the given delay (default 500 ms). Useful for solo testing. |
| `botoff` | Removes the active bot. |
| `channels` | Lists the channels with member counts. |
| `quit` | Shuts down the server gracefully. |

### Connecting to Your Own Server

In the main window, change the **Sync server** field to your server's address, e.g. `ws://your-server-ip:2053` (use `ws://` for unencrypted or `wss://` for TLS-terminated connections).

## Disclaimer

- This plugin connects to either the public server (`wss://echosync.rennagasaki.dev`) or a server you host yourself. The public server only logs connecting IP addresses — no character or game data is collected.
- This plugin is still in active development. Please report issues on [GitHub](https://github.com/RenNagasaki/Echosync/issues) or on [![Discord](https://img.shields.io/badge/Discord-blue)](https://discord.gg/5gesjDfDBr) (preferred).

## Thanks

- [MidoriKami](https://github.com/MidoriKami) for [KamiToolKit](https://github.com/MidoriKami/KamiToolKit) — the native UI framework that makes Echosync's in-game interface possible. An awesome library for building native FFXIV addon UIs.
- Everyone contributing on the plugin-dev and dalamud-dev channels on the official [Dalamud](https://github.com/goatcorp/Dalamud) discord!
