# Roadmap

Done: the full duel with destruction, gadgets, breakable props, free movement in three stances, twelve maps that open with trophies and sudden death; 20 heroes with sixteen outfits each and 34 pieces of gear, twelve rifles and rifle skins; menus, player profile, shop, daily rewards, missions, leagues and leaderboards; bot duels with rivals that adapt to the player; the matching Nakama server (online is switched off in the client for now).

## Next
1. **First real online test (parked until the bot game feels right).** Turn on `NakamaSettings.onlineEnabled`. Known client problems to fix first: the versus card never shows online, connecting twice at once opens two sockets, a changed server address is ignored while connected, and a saved login from another server blocks connecting. The server bot (`server/src/bot.ts`) is still the old simple one: port the behaviour of `Runtime/Bot/BotController.cs`. Then install Docker Desktop, `docker compose up -d` in `server/`, then Editor against a phone on the same Wi-Fi. So far the server is only verified with the mock runtime in `server/test/simulate.js`. Tune `HitValidationRadius`, chunk settle times and interpolation on real latency.
2. **Phone pass.** Frame rate, heat, memory and touch feel on a mid-range Android device. Add level-of-detail meshes if heroes are too heavy.
3. **First-time tutorial.** The first two duels already explain themselves with hints and an easy rival; watch new players and add guided steps where they get stuck.
4. **Balance** with real players: grenade and medkit strength, rifle prices, how fast coins arrive.
5. **Hardening:** server-side wall grids for line-of-sight checks, rate limits, session refresh on resume, account linking (Google Play Games, Game Center).
6. **Release:** hosted Nakama with TLS, `scheme=https` in `NakamaSettings`, remove `insecureHttpOption`, new server key and console password, an analytics service, crash reports, store listing. Ads and purchases: [MONETIZATION.md](MONETIZATION.md).
