# Sniper Duel — notes for Claude

1v1 online destructible-cover shooter. Unity client in `client/`, Nakama TypeScript server in `server/`. Read `docs/ARCHITECTURE.md` before changing gameplay or protocol.

## Invariants
- **Rules live twice:** `server/src/match.ts` (online authority) and `client/Assets/_Project/Scripts/Core/Rules/DuelAuthority.cs` (offline authority). Keep them in sync. The same goes for `config.ts` ↔ `DuelConfig.cs`/`WeaponCatalog.cs`, `arena.ts` ↔ `ArenaLayouts.cs`/`MoveRules.cs`, `protocol.ts` ↔ `Protocol/*.cs`, and `meta.ts` ↔ `Core/Meta/Economy.cs`/`ProfileStyle.cs`/`Gear.cs`.
- Wire format: camelCase JSON (`Wire` helper in C#). New fields must be added on both sides.
- Anything that must match across clients (wall carving, chunk ids) uses integer maths and `DeterministicRandom`, never `UnityEngine.Random`.
- Gameplay code talks only to `MatchSession`. Never call Nakama from gameplay classes.
- Content is data-driven (`CharacterDefinition`, `WeaponDefinition`, `GameContent`). Placeholders are used when prefabs are missing, so don't hard-code art. `ArtBuilder` builds hero prefabs, portraits and `GameContent` from `Assets/BreaklineAssets`.
- Online is switched off (`NakamaSettings.onlineEnabled`). PLAY and PRACTICE both run `GameApp.StartBotDuel`. Bots must stay fair: `BotController` may only use the enemy position it can see. After changing bots or balance, run `BotDuelTests.MeasureBalance` by name.
- `STATE_SYNC` is built per player so the shooter never learns a hidden defender's position. Don't broadcast it.
- UI is built only from `UIFactory` pieces, by the rules in `docs/DESIGN_SYSTEM.md`. Yellow is for the one main action per screen.
- Laser, bullets and bot shots all go through `ShotCaster`. Never add a second ray for any of them.
- No cover takes more than three bullets and none stops one; nothing on screen may reveal where a hidden player is.
- Sounds, music, textures, UI shapes and the app icon come from `tools/media` (`node verify.js` checks them). Change the generator, not the file.
- The aim never moves by itself, and an enemy laser always leaves their rifle (`GameplayPlayTests` checks both). In the scope the camera cuts, it never glides.
- After changing rewards, prices, levels or maps run `ProgressionTests`: something new must open all the time. Ads and purchases only through `Shop` (docs/MONETIZATION.md): no pay to win, no paid random boxes, no energy.
- Phones are limited by pixels: no noise worked out per pixel in shaders (use `vnoise`, it reads `NoiseTexture`), and no pixel far above white. Every duel logs fps, `cpuMs` and `gpuMs` to `events.jsonl` on the phone.
- Every build writes what it is made of to `client/Logs/size_*.txt`. Keep the APK small: check it after adding art.
- The repo is public: the art pack's models, textures and anything baked or rendered from them (portraits, map pictures, `Resources/Weapons`, `Resources/OutfitMaps`, `Baked`) are git-ignored. Don't commit them.

## Tooling
- Unity: `F:\GameDev\Unity\Editors\6000.3.30f1\Editor\Unity.exe`
  - Setup/compile: `Unity.exe -batchmode -quit -nographics -projectPath client -executeMethod SniperDuel.EditorTools.ProjectSetup.RunBatch -logFile client/Logs/setup.log`
  - Tests: `Unity.exe -batchmode -force-d3d11 -projectPath client -runTests -testPlatform EditMode|PlayMode -testResults client/Logs/<name>.xml -logFile client/Logs/tests.log` (no `-quit` with `-runTests`; no `-nographics` for PlayMode: Unity crashes drawing lines without a device)
  - Visual check: `-executeMethod SniperDuel.EditorTools.ProjectSetup.BuildWindowsDev`, then run the exe with `-sdAutoplay 60 -sdSpeed 2 -sdShots <dir>` (screenshots of menus, a duel and results). Add `-force-d3d11`: under D3D12 the player crashes while quitting. `-sdMenus` = menus only, `-sdHead` = head shots, to see the slow motion, `-sdMap <id>` = straight to a duel there (two bots, so no buttons on screen), `-sdRanked` = a duel for rewards with level-up and crate, `-sdGraphics 1` = high quality (the PC profile may be on low, without glow and mirrors), `-sdNan` = names whatever draws broken or absurdly bright pixels, `-sdSpeedTest <id>` = what each effect costs the graphics chip, written to `speedtest.txt` (two minutes; for a phone see `SpeedTest.cs`, ask before starting it there).
- Server: `cd server && npm test` (builds `build/index.js` and runs `test/simulate.js` against a mock Nakama). `docker compose up -d` needs Docker Desktop.
- Python is not on PATH on this machine. Use Node or PowerShell for scripting.

## Run all checks before committing
EditMode + PlayMode tests in Unity, and `npm test` in `server/`.
