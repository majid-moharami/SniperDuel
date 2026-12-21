# Roadmap

Built so far (guide steps 1–6, base level): local destruction prototype, Nakama setup, authoritative match and sync, networked destruction and collapse, matchmaking with bot fallback, meta RPCs.

## Next
1. **Integrate your art** ([ASSET_INTEGRATION.md](ASSET_INTEGRATION.md)): characters, animator, guns, skins, environment, barrel, wall materials, SFX.
2. **First online test with Docker**: `server/` → `docker compose up -d`, Editor vs phone on LAN. Tune `HitValidationRadius`, chunk settle timings and interpolation on real latency.
3. **Production UI**: replace the code-built uGUI with designed prefabs (menu, loadout/shop using `buy_weapon` / `upgrade_weapon`, leaderboard screen, results with trophy animation).
4. **Feel**: scope sway/breath hold, hit markers, real VFX (muzzle flash, dust, explosion particles), camera polish, haptics.
5. **More arenas**: add layouts to `arena.ts` + `ArenaLayouts.cs`, then pick by trophy tier.
6. **Hardening**: server-side wall grids for line-of-sight validation, rate limiting, session refresh on resume, Google Play Games / Game Center account linking.
7. **Release infra**: hosted Nakama (Heroic Cloud or VPS with TLS), `scheme=https` in `NakamaSettings`, remove `insecureHttpOption`, change server key and console password, analytics, crash reporting, store builds.
