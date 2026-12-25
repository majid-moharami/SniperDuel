# Sniper Duel

A 1v1 online sniper duel for mobile. One player hides behind cover that really breaks, the other aims through a scope and shoots, then roles swap. Bullets go through any cover, leave real holes and hit whoever is behind. Crates and sandbags wear down, fuel barrels blow up, and each side has a grenade, a smoke screen and a medkit to spend.

- **Client:** Unity 6000.3.30f1 (URP, Input System, uGUI) — `client/`
- **Server:** Nakama 3.43 authoritative match handler in TypeScript — `server/`
- **Design spec:** [docs/nakama-implementation-guide.md](docs/nakama-implementation-guide.md) · rules, economy and screens: [docs/GAME_DESIGN.md](docs/GAME_DESIGN.md) · look and controls: [docs/DESIGN_SYSTEM.md](docs/DESIGN_SYSTEM.md) · architecture: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)

## Status

| Area | State |
|---|---|
| Duel: hide, aim, shoot, swap, knockout, sudden death from round 9 | Done, offline and online rules |
| Free movement in cover; standing, crouching and prone | Done |
| Destruction: bullets through all cover, wall holes, collapse, chain explosions, breakable props | Done |
| Gadgets: grenade, smoke (server hides the defender), medkit | Done |
| 20 heroes with 16 outfits each and 34 pieces of gear to mix, 12 rifles with upgrades, 20 rifle skins, 12 maps that open with trophies | Done |
| Menus: lobby, heroes, armory, missions and daily reward, trophies, maps, player profile, settings | Done |
| Economy: coins, gems, trophies, leagues, win streaks | Done, server-side online and local for practice |
| Bot duels: PLAY finds a bot rival for trophies, PRACTICE has nothing at stake; bots get harder as you win and easier as you lose | Done |
| Online play | **Switched off for now** (`onlineEnabled` in `Resources/NakamaSettings`). The server passes its tests on a mock runtime only |
| Performance on a phone | **Not tested yet** |

The art pack is not in this public repository. A fresh clone needs it copied in: see [docs/ASSET_INTEGRATION.md](docs/ASSET_INTEGRATION.md).

## Quick start

### 1. Play offline right away
1. Open `client/` in Unity Hub with **Unity 6000.3.30f1**.
2. Menu **Sniper Duel → Setup Project** (already run once; safe to re-run).
3. Open `Assets/_Project/Scenes/Main.unity`, set the Game view to a portrait resolution (e.g. 1080×2340), press Play, tap **PLAY**.

Controls: hiding, drag anywhere (or use the stick on the right) to walk and the three buttons on the left to stand, crouch or lie down. Shooting, drag to aim, then **ZOOM** and **FIRE**. Editor keys: WASD or arrows, C crouch, X prone, Z zoom, Space fire, 1 and 2 gadgets.

### 2. Android build
Menu **Sniper Duel → Build Android APK** writes `client/Builds/Android/SniperDuel.apk` (64-bit ARM phones, Android 8 or newer, signed with the debug key). Test on a real phone: x86 emulators crash at start, because their ARM translation lacks the SEVL instruction that Unity uses.

### 3. Play online (parked)
0. Tick `onlineEnabled` in `Assets/_Project/Resources/NakamaSettings`.
1. Install Docker Desktop.
2. In `server/`: `npm install`, `npm run build`, `docker compose up -d`.
3. In Unity, Play → **PLAY ONLINE**. With nobody else searching, you get a server bot after 7 seconds.
4. Two humans: build to a phone (menu **Sniper Duel → Build Android APK (Development)**), enter your PC's LAN IP under Settings → Test server address, and search from the Editor and the phone together. In the Editor you can also run a second instance with `-sdProfile 2` to get a separate account.

## Tests

| Suite | Command | Covers |
|---|---|---|
| Unity EditMode (56) | Test Runner → EditMode, or `Unity -batchmode -projectPath client -runTests -testPlatform EditMode` | Wall carving determinism, collapse, mesher, match rules, gadgets, props, smoke secrecy, sudden death, movement zone, stances, one hit per turn, outfits and profile items, economy, protocol JSON, bot skill and rivals |
| Unity PlayMode (11) | Test Runner → PlayMode | Every visible body part can be hit in every stance; bullets pass every kind of cover; hitboxes move with the body; bot bullets follow their laser; chunk falls and settles; a saved outfit is worn again after a restart and never black; every menu card gets a picture; practice duel with the bot for 4 rounds; a strong bot beats a weak one in 8 full duels; leaving a duel costs trophies and ends a slow-motion head shot cleanly. `BotDuelTests.MeasureBalance` (run by name) prints bot win rates and pace |
| Server (41) | `cd server && npm test` | The same rules online, reconnect and forfeit, bot matches, shop, missions, daily rewards, leaderboards |

## Repository layout

```
client/                          Unity project
  Assets/_Project/
    Scripts/Core/                engine-light logic: protocol, rules (DuelAuthority), WallGrid, mesher, arena layout
    Scripts/Runtime/             gameplay, destruction, Nakama networking, match controller, bot, UI
    Scripts/Editor/              project setup, art builder, build menu
    Tests/EditMode, Tests/PlayMode
    Content/                     weapon and body definitions
    Resources/                   GameContent, hero prefabs, portraits, UI, audio
  Assets/BreaklineAssets/        the art pack (models and textures are git-ignored)
server/                          Nakama TypeScript module, docker-compose, simulation tests
tools/media/                     generators for sounds, music, the app icon, interface shapes and tiling textures
docs/                            game design, architecture, art guide, roadmap
```
