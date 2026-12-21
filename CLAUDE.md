# Sniper Duel — notes for Claude

1v1 online destructible-cover shooter. Unity client in `client/`, Nakama TypeScript server in `server/`. Read `docs/ARCHITECTURE.md` before changing gameplay or protocol.

## Invariants
- **Rules live twice:** `server/src/match.ts` (online authority) and `client/Assets/_Project/Scripts/Core/Rules/DuelAuthority.cs` (offline authority). Keep them in sync. The same goes for `config.ts` ↔ `DuelConfig.cs`/`WeaponCatalog.cs`, `arena.ts` ↔ `ArenaLayouts.cs`, and `protocol.ts` ↔ `Protocol/*.cs`.
- Wire format: camelCase JSON (`Wire` helper in C#). New fields must be added on both sides.
- Anything that must match across clients (wall carving, chunk ids) uses integer maths and `DeterministicRandom`, never `UnityEngine.Random`.
- Gameplay code talks only to `MatchSession`. Never call Nakama from gameplay classes.
- Content is data-driven (`CharacterDefinition`, `WeaponDefinition`, `GameContent`). Placeholders are used when prefabs are missing, so don't hard-code art.

## Tooling
- Unity: `F:\GameDev\Unity\Editors\6000.3.30f1\Editor\Unity.exe`
  - Setup/compile: `Unity.exe -batchmode -quit -nographics -projectPath client -executeMethod SniperDuel.EditorTools.ProjectSetup.RunBatch -logFile client/Logs/setup.log`
  - Tests: `Unity.exe -batchmode -nographics -projectPath client -runTests -testPlatform EditMode|PlayMode -testResults client/Logs/<name>.xml -logFile client/Logs/tests.log` (no `-quit` with `-runTests`)
- Server: `cd server && npm test` (builds `build/index.js` and runs `test/simulate.js` against a mock Nakama). `docker compose up -d` needs Docker Desktop.
- Python is not on PATH on this machine. Use Node or PowerShell for scripting.

## Run all checks before committing
EditMode + PlayMode tests in Unity, and `npm test` in `server/`.
