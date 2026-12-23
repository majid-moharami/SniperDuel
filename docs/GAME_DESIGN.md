# Game design and rules contract

Sniper Duel is a 1v1 sniper duel across a gap. One player hides behind breakable cover, the other shoots, then they swap. A match should take 2 to 4 minutes on a phone in portrait.

This file is the contract between `server/src` (online authority) and `client/Assets/_Project/Scripts/Core` (offline authority). Both must implement exactly this.

## Pillars
1. **Cover is temporary.** Walls get holes, props break, barrels explode. Every turn there is less to hide behind.
2. **Both roles have decisions.** The defender moves, changes stance, smokes or heals. The shooter reads sounds and holes, and picks what to shoot through.
3. **Fair.** Heroes, outfits, rifle skins and profile items are cosmetic only. Same health, same hitboxes. Gadgets are the same for everyone.

## Match rules
100 HP. Prep 3 s, hide 6 s, aim 12 s, blind hiding, 30-round cap (higher HP wins).

| Rule | Value |
|---|---|
| Bullets per turn | the rifle's `shots` (2 to 5) |
| One hit per turn | the first shot, barrel or grenade that hurts the defender ends the turn. `hitPauseSeconds` 1.3, then the roles swap |
| `suddenDeathRound` / `suddenDeathMultiplier` | 9 / 1.5 (applied last, then rounded) |
| `fragDamage` / `fragRadius` / `fragFuseSeconds` | 45 / 2.6 m / 1.4 s |
| `barrelDamage` / `barrelHurtRadius` | 60 / 4.2 m, falling to 5 at the edge. Walls and props break within 2.6 m |
| `smokeSeconds` / `medkitHeal` | 6 / 30 |
| Charges per match | 1 frag, 1 smoke, 1 medkit |

### Moving and stances
The defender walks freely in a zone on their own side: `|x| <= 5`, `|z|` from 11.2 to 17.5, around cover but not through it (`MoveRules.cs` = `resolveMove` in `arena.ts`). Radius 0.32 m.

| Stance | Speed | Heard |
|---|---|---|
| Standing | 3.8 m/s | clearly while running |
| Crouching | 2.1 m/s | roughly, less often |
| Prone | 1.1 m/s | not at all |

**Noise** (`NoiseRules.cs`): the shooter gets one rough ping when the turn opens, then more when the defender moves loudly. A person sees rings on the screen and a bot hears the same pings, so neither knows more.

### Bullets and cover
- A bullet flies along the laser: both come from the same ray, from the same muzzle (`ShotCaster`).
- It goes through walls, fallen wall pieces, crates, sandbags, barriers and air units, damages each of them, and can hit whoever is behind.
- Each layer leaves it `pierceKeep` of its damage, never less than 40% in total.
- **Armoured cover** (`plate`, `bunker`) stops every bullet. There is one on each side. Enough hits or a barrel destroy it.
- A barrel stops the bullet and explodes. When one goes up out of view, the player gets a banner, a direction arc, a sound and vibration.

### Rifles
| id | damage | head | hole (m) | bullets | keeps per layer | cycle | scope fov | coins |
|---|---|---|---|---|---|---|---|---|
| `rifle_scout` | 40 | 2.0x | 0.25 | 3 | 75% | 0.6 s | 14 | 0 |
| `rifle_viper` | 28 | 1.8x | 0.18 | 5 | 65% | 0.4 s | 20 | 700 |
| `rifle_breaker` | 55 | 1.6x | 0.42 | 2 | 90% | 1.1 s | 18 | 1200 |
| `rifle_hawk` | 36 | 2.6x | 0.16 | 3 | 65% | 0.8 s | 9 | 1800 |
| `rifle_longbow` | 48 | 2.0x | 0.28 | 2 | 75% | 0.9 s | 12 | 2600 |
| `rifle_arc` | 45 | 1.5x | 0.12 | 2 | 100% | 1.2 s | 13 | 4000 |

Five upgrade levels, each +8% damage and +5% hole size.

### Gadgets
- **FRAG** (shooter, AIMING only). Client sends `x` and `z`. The server clamps them to the defender's zone. Detonates after the fuse. Damage to the defender is `max(5, round(fragDamage * (1 - d / fragRadius)))` with `d` = distance on the ground at detonation, nothing if `d > fragRadius`. Does not cost a shot. The landing point is announced immediately, so the defender can run. While a frag is in the air the turn does not swap (aim timer clamps at 0, RESOLVE waits).
- **SMOKE** (defender, HIDING or AIMING or RESOLVE). A screen in front of the defender's whole lane. `smokeLeft = smokeSeconds`; it only counts down in AIMING and RESOLVE, and is cleared on swap. While `smokeLeft > 0` in AIMING/RESOLVE the server does **not** send the defender's moves to the shooter; when it runs out it sends one position update.
- **MEDKIT** (defender, HIDING or AIMING or RESOLVE). `hp = min(maxHp, hp + medkitHeal)`. Denied at full health.

A denied use costs nothing and is answered only to the sender.

### Breakable props
Props are cover with health. A shot deals the weapon's damage to every prop it passes. A barrel explosion deals `round(110 * (1 - d / blastRadius))` to each prop whose centre is within the radius (`d` = horizontal distance to prop centre, minimum 0). At 0 HP it breaks and no longer blocks anything.

| kind | hp | width | height | depth |
|---|---|---|---|---|
| `crate` | 60 | 1.0 | 1.0 | 1.0 |
| `sandbags` | 120 | 1.8 | 1.0 | 0.7 |
| `barrier` | 100 | 1.8 | 1.0 | 0.6 |
| `airunit` | 80 | 1.4 | 1.2 | 1.0 |
| `plate` (armoured) | 130 | 1.3 | 1.35 | 0.3 |
| `bunker` (armoured) | 160 | 1.6 | 1.25 | 0.7 |

(Sizes are used by the bot for cover height and by offline checks; the client collides with the real model bounds.)

### Maps
Maps open for good at a number of trophies. `bestTrophies` counts, so losing never closes one. The next duel after opening a map is played there. A player may choose an open map or leave it random.

| id | name | trophies |
|---|---|---|
| `rooftop` | Rooftops | 0 |
| `harbor` | Harbor | 30 |
| `desert` | Red Canyon | 100 |
| `snow` | Frost Station | 220 |
| `jungle` | Lost Temple | 400 |
| `neon` | Neon District | 650 |

The layouts (walls, props, barrels) are the tables in `ArenaLayouts.cs` and `arena.ts`; a test compares them. Values there are for side 0; side 1 mirrors `(x, z) -> (-x, -z)`. Every map has two walls, two breakable props, one armoured piece further back and two barrels a side.

## Protocol additions
| Op | Name | Direction | Payload |
|---|---|---|---|
| 14 | `USE_GADGET` | client to server | `{ gadget: 'FRAG'|'SMOKE'|'MEDKIT', x?: number, z?: number }` |
| 15 | `GADGET_EVENT` | server to client | `{ userId, gadget, stage: 'USED'|'DETONATED'|'DENIED', x, z, seconds, playerDamages: PlayerDamage[], hp, reason? }` (`seconds` = fuse or smoke time; `hp` = user's HP after a medkit) |
| 16 | `PROP_STATE` | server to client | `{ propId, hp, broken }` |

- `SHOT_FIRED.hitType` is where the bullet ended: `BODY`, `HEAD`, `BARREL`, `BLOCKED` (armour) or `MISS`. `pierced` lists the walls, pieces and props it went through, in order. `SHOT_RESULT.turnOver` says the hit ended the turn.
- `PLAYER_MOVE` carries `x`, `z` and `stance` (`STANDING`, `CROUCHING`, `PRONE`).
- `PlayerState` carries `outfitId` and `frameId`.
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

### Outfits (all cosmetic)
Bought per hero and owned as `hero:style`: Arctic Ops and Jungle Recon 400 coins, Night Shift and Street Racer 900 coins, Royal Guard 40 gems, Cyber Neon 60 gems. Each has its own pattern, colours and worn gear. `outfits` in the profile says what each hero wears.

### Profile card (all cosmetic)
- **Frames** open with trophies, one per league. **Titles** open with lifetime totals (duels, wins, head shots, broken cover, best streak). **Banners** are free.
- **Picture:** any owned hero (`hero:<id>`) or `photo`. A photo stays on the player's own phone. Rivals see the hero instead, because showing strangers uploaded pictures needs moderation first.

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
  bestStreak, shots, hits, headshots, damage, coverBroken,             // lifetime totals
  outfits: {hero: style}, unlockedOutfits: string[], frameId, titleId, bannerId, avatarId,
  dailyDay, dailyStreak, day,                      // day = today's UTC day number
  missions: [{ id, metric, target, progress, claimed, coins, gems }] }
```

### RPCs
Existing: `get_profile`, `equip_loadout`, `buy_weapon`, `upgrade_weapon`, `create_bot_match`. New: `buy_hero {characterId}`, `buy_skin {skinId}`, `buy_outfit {outfitId}`, `wear_outfit {outfitId}`, `set_profile {frameId, titleId, bannerId, avatarId}`, `claim_daily`, `claim_mission {missionId}`, `set_name {displayName}` (3 to 16 letters, digits, spaces, `_` or `-`), `get_leaderboard {board: 'trophies'|'weekly_wins'}` returning `{ entries: [{ rank, userId, displayName, score }], own: entry | null }` (top 50).

Claims must not pay twice when two requests race: write the claimed flag with the storage object's version first, then pay.

## Screens
Lobby (3D hero on the chosen map, player card, play) → Heroes and outfits, Armory (rifles and paint), Missions, Trophies (what each step opens), Maps, Profile, Settings → Matchmaking → Versus card → Match HUD → Results. Look and controls: [DESIGN_SYSTEM.md](DESIGN_SYSTEM.md).

## Bots (client)

Early releases will have few players, so PLAY starts a duel against a bot after a short search. It pays the bot-match rewards (win 60 coins, +15 trophies; loss 15 coins, -10 trophies). Leaving counts as a loss. PRACTICE pays 40 or 10 coins and stakes no trophies.

- **Fair:** a bot aims at where it last saw the player. Otherwise it only hears the same noise pings as a player and shoots through the cover around them. It needs 0.28 to 0.9 s to react. Its rifle is never upgraded further than the player's.
- **Adaptive:** skill runs from 0 to 1, starts at 0.1, rises 0.08 per win and falls 0.07 per loss (saved on the device). It sets aim error, reaction, thinking time, use of cover, barrels and gadgets. See `BotProfile`.
- **Styles:** steady; rusher (shoots and throws early, shows itself more); ghost (keeps moving, smokes early).
- **Pace:** bots against bots take about 12 rounds and 2.5 minutes, and hit with about one bullet in seven (`BotDuelTests.MeasureBalance`).
