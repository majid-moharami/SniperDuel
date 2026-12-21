# Sniper Duel

A 1v1 online cover-shooter for mobile: one player hides behind destructible cover, the other aims through a scope and shoots, then roles swap. Walls take real holes, undercut walls collapse into new cover, and oil barrels explode (and chain).

- **Client:** Unity 6000.3.30f1 (URP, Input System, uGUI) — `client/`
- **Server:** Nakama 3.43 authoritative match handler in TypeScript — `server/`
- **Design spec:** [docs/nakama-implementation-guide.md](docs/nakama-implementation-guide.md) · architecture notes: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)

## Status

| Area | State |
|---|---|
| Core loop (prep → hide → aim/shoot → resolve → swap) | Done, offline + online |
| Destructible walls (micro-grid, marching squares, deterministic carving) | Done |
| Structural collapse (flood fill, chunk physics, settle lock) | Done |
| Explosive barrels with chain reactions | Done |
| Offline practice vs bot (runs the same match rules locally) | Done |
| Nakama: matchmaking (trophy range) + 7 s bot fallback | Done, verified with the mock-runtime simulation |
| Reconnect with 15 s grace and full state replay | Done |
| Wallet / storage / weapon upgrades / leaderboards | Done (server RPCs); shop UI is minimal |
| Your 3D characters, weapons, skins, environment | **Waiting for assets** → [docs/ASSET_INTEGRATION.md](docs/ASSET_INTEGRATION.md) |

## Quick start

### 1. Play offline right away
1. Open `client/` in Unity Hub with **Unity 6000.3.30f1**.
2. Menu **Sniper Duel → Setup Project** (already run once; safe to re-run).
3. Open `Assets/_Project/Scenes/Main.unity`, set the Game view to a portrait resolution (e.g. 1080×2340), press Play, tap **PRACTICE VS BOT**.

Controls: drag to move (hiding) or aim (shooting), **CROUCH**, **ZOOM**, **FIRE**. Editor keys: A/D or arrows, C crouch, Z zoom, Space fire.

### 2. Play online
1. Install Docker Desktop.
2. In `server/`: `npm install`, `npm run build`, `docker compose up -d`.
3. In Unity, Play → **PLAY ONLINE**. With nobody else searching, you get a server bot after 7 seconds.
4. Two humans: build to a phone (menu **Sniper Duel → Build Android APK (Development)**), enter your PC's LAN IP in the menu's server field, and search from the Editor and the phone together. In the Editor you can also run a second instance with `-sdProfile 2` to get a separate account.

## Tests

| Suite | Command | Covers |
|---|---|---|
| Unity EditMode (26) | Test Runner → EditMode, or `Unity -batchmode -projectPath client -runTests -testPlatform EditMode` | Grid carving determinism, flood fill, mesher winding/bounds, match rules, protocol JSON |
| Unity PlayMode (2) | Test Runner → PlayMode | Chunk falls and settles; full practice match with bot for 4 rounds |
| Server (8) | `cd server && npm test` | PvP flow + KO + rewards, validation, walls/barrels, chunk settle window, reconnect/forfeit, bot match, meta RPCs |

## Repository layout

```
client/                          Unity project
  Assets/_Project/
    Scripts/Core/                engine-light logic: protocol, rules (DuelAuthority), WallGrid, mesher, arena layout
    Scripts/Runtime/             gameplay, destruction, Nakama networking, match controller, bot, UI
    Scripts/Editor/              Setup Project + Android build menu
    Tests/EditMode, Tests/PlayMode
    Content/                     Character/Weapon definitions  <- plug your prefabs in here
    Resources/                   GameContent + NakamaSettings
    Art/                         drop your imported models/textures/audio here
server/                          Nakama TypeScript module, docker-compose, simulation tests
docs/                            spec, architecture, asset integration guide
```
