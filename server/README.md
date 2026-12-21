# Sniper Duel — Nakama server module

Authoritative TypeScript runtime for Nakama: duel match handler, matchmaker hook, bot fallback, wallet/storage/leaderboard RPCs.

```
src/protocol.ts   op codes + payload types (wire contract with the Unity client)
src/config.ts     match tuning, weapons, rewards (mirrors client DuelConfig/WeaponCatalog)
src/arena.ts      arena walls/barrels (mirrors client ArenaLayouts)
src/match.ts      authoritative state machine (WAITING -> PREP -> HIDING -> AIMING -> RESOLVE -> END)
src/bot.ts        server bot used by create_bot_match
src/meta.ts       profile storage, wallet, buy/upgrade/equip RPCs, rewards, leaderboards
src/main.ts       InitModule registration
test/simulate.js  runs build/index.js against a mock Nakama runtime (no Docker needed)
```

## Commands

| Command | What it does |
|---|---|
| `npm install` | Installs TypeScript and the Nakama runtime typings |
| `npm run build` | Compiles everything into `build/index.js` (ES5, single file — what Nakama loads) |
| `npm test` | Builds, then plays scripted PvP and bot matches against the compiled module |
| `docker compose up -d` | Starts Postgres + Nakama 3.43.1 with `build/` mounted as the module folder |
| `docker compose restart nakama` | Reload after `npm run build` |

Nakama console: http://127.0.0.1:7351 (admin / password). Client port 7350, server key `defaultkey`.
If your other `nakama_server` stack is running it also binds 7350/7351 — stop one before starting the other.

RPCs: `get_profile`, `equip_loadout {weaponId, characterId, skinId}`, `buy_weapon {weaponId}`, `upgrade_weapon {weaponId}`, `create_bot_match {trophies}`.
Leaderboards: `trophies` (all-time, set) and `weekly_wins` (resets Monday 00:00 UTC).
