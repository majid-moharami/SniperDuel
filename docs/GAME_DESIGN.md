# Game design and rules contract

Sniper Duel is a 1v1 rooftop duel. One player hides behind breakable cover, the other shoots, then they swap. A match should take 2 to 4 minutes on a phone in portrait.

This file is the contract between `server/src` (online authority) and `client/Assets/_Project/Scripts/Core` (offline authority). Both must implement exactly this.

## Pillars
1. **Cover is temporary.** Walls get holes, props break, barrels explode. Every turn there is less to hide behind.
2. **Both roles have decisions.** The defender moves, crouches, smokes or heals. The shooter picks body, head, wall, prop, barrel or grenade.
3. **Fair.** Heroes and rifle skins are cosmetic only. Same health, same hitboxes. Gadgets are the same for everyone.

## Match rules
Existing rules stay (100 HP, 3 shots per turn, prep 3 s, hide 6 s, aim 12 s, blind hiding, 30-round cap). New:

| Rule | Value |
|---|---|
| `suddenDeathRound` | 9: from this round on all shot and grenade damage is multiplied |
| `suddenDeathMultiplier` | 1.5 (applied last, then `Math.round`) |
| `fragDamage` / `fragRadius` / `fragFuseSeconds` | 45 / 2.6 m / 1.4 s |
| `smokeSeconds` | 6 |
| `medkitHeal` | 30 |
| Charges per match | 1 frag, 1 smoke, 1 medkit |

### Gadgets
- **FRAG** (shooter, AIMING only). Client sends lane `x`. Server clamps it to the lane; it lands at the defender's line (`z = sideZ(defender.side)`). Detonates after the fuse. Damage to the defender is `max(5, round(fragDamage * (1 - d / fragRadius)))` with `d = |defender.x - x|` at detonation, nothing if `d > fragRadius`. Does not cost a shot. The landing point is announced immediately, so the defender can run. While a frag is in the air the turn does not swap (aim timer clamps at 0, RESOLVE waits).
- **SMOKE** (defender, HIDING or AIMING or RESOLVE). A screen in front of the defender's whole lane. `smokeLeft = smokeSeconds`; it only counts down in AIMING and RESOLVE, and is cleared on swap. While `smokeLeft > 0` in AIMING/RESOLVE the server does **not** send the defender's moves to the shooter; when it runs out it sends one position update.
- **MEDKIT** (defender, HIDING or AIMING or RESOLVE). `hp = min(maxHp, hp + medkitHeal)`. Denied at full health.

A denied use costs nothing and is answered only to the sender.

### Breakable props
Props are cover with health. A shot at a prop deals the weapon's normal (level-scaled, sudden-death-scaled) damage to it. A barrel explosion deals `round(110 * (1 - d / blastRadius))` to each prop whose centre is within the radius (`d` = horizontal distance to prop centre, minimum 0). At 0 HP it breaks and no longer blocks anything.

| kind | hp | width | height | depth |
|---|---|---|---|---|
| `crate` | 60 | 1.0 | 1.0 | 1.0 |
| `sandbags` | 120 | 1.8 | 1.0 | 0.7 |
| `barrier` | 100 | 1.8 | 1.0 | 0.6 |
| `airunit` | 80 | 1.4 | 1.2 | 1.0 |

(Sizes are used by the bot for cover height and by offline checks; the client collides with the real model bounds.)

### Arenas
The match picks one at random at creation. Values are for side 0; side 1 mirrors `(x, z) -> (-x, -z)`. Wall ids `w0_*`/`w1_*`, barrel ids `b0_n`/`b1_n`, prop ids `p0_n`/`p1_n`. Yaw is 0 for side 0 and 180 for side 1. All barrels have `y = 0.55`, `blastRadius = 2.6`.

| arena | walls (name x z w h) | props (kind x z) | barrels (x z) |
|---|---|---|---|
| `rooftop` (default) | tall_l -2.8 -13 2.4 2.3; mid_c 0 -11.2 1.6 1.7 | sandbags 2.3 -13.2; crate 4.3 -13 | 1.1 -12.4; -4.6 -12.6 |
| `sunset` | tall_r 2.9 -12.9 2.2 2.3; low_l -2.6 -13.2 2.8 1.4 | airunit 0.2 -12.8; crate -4.6 -12.4 | 1.4 -11.8; 4.6 -12.4 |
| `dusk` | mid_l -1.7 -12.6 1.8 2.0; mid_r 1.9 -13 1.8 1.6 | barrier 4.1 -12.8; sandbags -4 -13 | 0.1 -12; -2.9 -11.9 |

## Protocol additions
| Op | Name | Direction | Payload |
|---|---|---|---|
| 14 | `USE_GADGET` | client to server | `{ gadget: 'FRAG'|'SMOKE'|'MEDKIT', x?: number }` |
| 15 | `GADGET_EVENT` | server to client | `{ userId, gadget, stage: 'USED'|'DETONATED'|'DENIED', x, z, seconds, playerDamages: PlayerDamage[], hp, reason? }` (`seconds` = fuse or smoke time; `hp` = user's HP after a medkit) |
| 16 | `PROP_STATE` | server to client | `{ propId, hp, broken }` |

- New hit type `PROP`; `SHOT_FIRED` gains `propId`. `SHOT_RESULT` gains `propId`. An invalid or broken prop becomes `MISS`.
- `PlayerState` gains `frags`, `smokes`, `medkits` (charges left).
- `STATE_SYNC` gains `suddenDeath: boolean`, `smokeLeft: number` (always), and `props: PropState[]` (full sync only). `PropState = { propId, kind, side, x, z, yaw, hp, maxHp, broken }`.
- Every accepted `USE_GADGET` and every detonation is followed by a normal (non-full) `STATE_SYNC` broadcast.
- `MATCH_OVER.rewards[userId]` gains `gems`, `streak`, and `stats: { shots, hits, headshots, damage, coverBroken }`.

## Economy
Two currencies. **Coins** come from playing. **Gems** come from daily rewards, missions and league promotions. There are no real-money purchases yet: the prices leave room for them, but nothing that affects a duel can be bought with gems.

### Match rewards
Base values stay as in `REWARDS`. Added: `+5` coins per headshot; win streak bonus `+10%` of base coins per consecutive win after the first, at most `+50%` (streak counted including this win; a loss resets it). Rounded.

### Leagues
By trophies: Bronze 0, Silver 200, Gold 500, Platinum 900, Diamond 1400, Legend 2000. Reaching a league for the first time (tracked by `bestTrophies`) grants gems once: 10, 15, 20, 30, 50 for Silver to Legend.

### Heroes (all cosmetic)
| Tier | Price | Heroes |
|---|---|---|
| Starter | free | rook, reef |
| Common | 800 coins | ace, axel, rivet, nova, fern |
| Rare | 1800 coins | cove, flint, volt, blaze, lotus, mint |
| Epic | 60 gems | frost, onyx, echo, kestrel, sol |
| Legendary | 150 gems | bishop, marshal |

Hero ids are the lowercase names. Default hero is `rook`. Old ids (`operator`, `rival`) and anything unknown read as `rook`.

### Rifle skins (all cosmetic)
One per hero, same id as the hero. Owning a hero includes its skin. Otherwise a skin can be bought alone: starter 200 coins, common 300 coins, rare 600 coins, epic 25 gems, legendary 50 gems. `skinId = 'default'` means "the equipped hero's own skin" and is always allowed.

### Daily reward
One claim per UTC day. 7-day cycle: 100c, 150c, 10g, 250c, 300c, 15g, 500c+25g. Claiming on the next day continues the cycle, missing a day restarts at day 1. Stored as `dailyDay` (days since epoch of the last claim, 0 = never) and `dailyStreak` (position of the last claim, 1..7).

### Daily missions
Three per UTC day. With `d = dayNumber`, take the pool entries at indexes `d % 6`, `(d + 2) % 6`, `(d + 4) % 6`. Progress resets when the day changes.

| index | id | metric | target | reward |
|---|---|---|---|---|
| 0 | `play_3` | matches | 3 | 120 coins |
| 1 | `win_2` | wins | 2 | 200 coins |
| 2 | `headshots_3` | headshots | 3 | 5 gems |
| 3 | `break_5` | coverBroken (props broken + barrels detonated by own shots) | 5 | 150 coins |
| 4 | `damage_300` | damage | 300 | 180 coins |
| 5 | `hits_6` | hits (BODY + HEAD) | 6 | 5 gems |

### Profile JSON (`get_profile` and every RPC that changes it)
```
{ displayName, coins, gems, trophies, bestTrophies, wins, matches, winStreak,
  weaponId, characterId, skinId,
  unlockedWeapons: string[], weaponLevels: {id: level}, unlockedHeroes: string[], unlockedSkins: string[],
  dailyDay, dailyStreak, day,                      // day = today's UTC day number
  missions: [{ id, metric, target, progress, claimed, coins, gems }] }
```

### RPCs
Existing: `get_profile`, `equip_loadout`, `buy_weapon`, `upgrade_weapon`, `create_bot_match`. New: `buy_hero {characterId}`, `buy_skin {skinId}`, `claim_daily`, `claim_mission {missionId}`, `set_name {displayName}` (3 to 16 letters, digits, spaces, `_` or `-`), `get_leaderboard {board: 'trophies'|'weekly_wins'}` returning `{ entries: [{ rank, userId, displayName, score }], own: entry | null }` (top 50).

Claims must not pay twice when two requests race: write the claimed flag with the storage object's version first, then pay.

## Screens
Lobby (3D hero, league, play, daily badge) → Heroes, Armory, Missions, Ranks, Settings → Matchmaking → Versus intro → Match HUD → Results.

## Bots (client)

Early releases will have few players, so PLAY starts a duel against a bot after a short search. It pays the bot-match rewards (win 60 coins, +15 trophies; loss 15 coins, -10 trophies). Leaving counts as a loss. PRACTICE pays 40 or 10 coins and stakes no trophies.

- **Fair:** a bot aims at where it last saw the player. When a turn opens it gets one look, as the player does; after that it never reads the position of someone behind cover. It needs 0.28 to 0.9 s to react. Its rifle is never upgraded further than the player's.
- **Adaptive:** skill runs from 0 to 1, starts at 0.1, rises 0.08 per win and falls 0.07 per loss (saved on the device). It sets aim error, reaction, thinking time, use of cover, barrels and gadgets. See `BotProfile`.
- **Styles:** steady; rusher (shoots and throws early, shows itself more); ghost (keeps moving, smokes early).
- **Pace:** three shots per turn, because two mostly just opened the cover. Bots of equal skill (0.6 and up) finish in about 8 rounds, around 80 to 100 seconds.
