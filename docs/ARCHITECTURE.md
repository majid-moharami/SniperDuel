# Architecture

This implements [nakama-implementation-guide.md](nakama-implementation-guide.md). The notes below cover where the code differs from the guide or adds to it.

## One rule set, two hosts

`server/src/match.ts` (Nakama, TypeScript) and `client/.../Core/Rules/DuelAuthority.cs` (C#) implement the same authoritative state machine. Online, only the server's copy is authoritative. The C# copy runs practice matches locally through `OfflineMatchHost`, which round-trips every message through the same JSON wire format, so practice play also exercises the online protocol. **When you change a rule, change both** (tests on both sides cover the shared behaviour).

```
             MatchSession (typed events + Send)
            /                                  \
OnlineMatchSession (Nakama socket)        OfflineMatchHost.LocalLink
            |                                    |
     Nakama match.ts                        DuelAuthority.cs  <- BotController (offline bot is just another client)
```

`MatchController` only ever talks to a `MatchSession`, so gameplay code does not know whether it is online.

## Additions to the guide's protocol

| Op | Name | Why |
|---|---|---|
| 12 | `BOT_SHOT` (server → human) | Nakama has no physics. The server bot sends its ray, and the human client traces it against the real colliders… |
| 13 | `BOT_SHOT_REPORT` (human → server) | …and returns a `SHOT_FIRED`-shaped result. The server validates it exactly like a human shot. If no report arrives within 2 s, the shot counts as a miss. |
| 14 | `USE_GADGET` (client → server) | Grenade (with a landing `x`), smoke or medkit. |
| 15 | `GADGET_EVENT` (server → clients) | `used`, `exploded` or `denied`. A refusal goes only to the sender. Smoke and medkit events carry no position, so they don't give the defender away. |
| 16 | `PROP_STATE` (server → clients) | Health of a crate, sandbag pile, barrier or air unit; `broken` once. |

Other details:
- `STATE_SYNC` is built **per player**: while the defender is hiding or behind smoke, the shooter's copy holds the last position they were allowed to see. Keep it that way when adding fields.
- `WALL_IMPACT` carries `impactIndex`. Chunk ids are `wallId_impactIndex_componentIndex`, which is deterministic on every client.
- `SHOT_RESULT` carries `origin`/`worldHit`/`hitType` so the opponent sees the tracer.
- `STATE_SYNC` carries `walls` (full sync only), so the server is the source of truth for arena geometry. It also carries `chunkAuthorityId`, which names who simulates falling chunks: the shooter, or the human player when the bot is shooting.
- `MATCH_OVER.rewards` is a map from userId to `{coins, trophies}`.
- Hit type `COVER` is a shot stopped by a settled chunk (no damage).

## Profile and economy

`MetaService` holds the profile. Connected, every change is a server RPC and the client shows the server's answer. Offline, the same rules (`Core/Meta/Economy.cs`, a mirror of `server/src/meta.ts`) run on a separate practice profile stored on the device. The two are never merged, because a local save can be edited, and practice pays nothing to the online profile.

## Menus and match

`GameApp` switches between two worlds: the menu (`MenuShell` pages over `LobbyStage`, a 3D rooftop with the equipped hero) and a duel (`MatchController`, `HudScreen`, `ArenaView`). Only one exists at a time. All UI is built in code from `UIFactory`. Sounds are played by name through `Sfx`, effects are pooled in `Fx`.

## Determinism (walls must match on both phones)

- Carving is **integer centimetre** maths (`WallGrid.Carve`) with a hash-based jitter seeded by the server, so it has no float drift across CPUs.
- The server rounds hit coordinates and radius to 0.01 m. Clients convert with `RoundToInt(v * 100)`.
- Flood fill and component ordering are deterministic (BFS, sorted by lowest cell index).
- Never use `UnityEngine.Random` or `System.Random` for shared geometry. `DeterministicRandom` is for anything that must match, `Random` only for cosmetics.
- Chunk **physics** is not deterministic, which is why one client simulates it and the server locks the final pose (`CHUNK_SETTLED`, sanity-clamped). If the simulating client goes silent, the server force-settles at the last streamed pose after 3 s.

## Turn structure

`ROUND_PREP` (3 s) → `HIDING_PHASE` (6 s, defender moves; *blind hiding*: the shooter receives no moves) → `AIMING_SHOOTING_PHASE` (12 s, 3 shots, defender can still move) → `RESOLVE_SHOT` (≥0.6 s, waits up to 3 s for chunks, waits for chain explosions) → back to aiming if shots and time remain, otherwise swap roles. A KO ends the match. From round 9 (sudden death) shots and grenades do 1.5x damage. A 30-round cap decides on HP.

The shooter "steps out" to a firing line (`|z| = 10.4`) in front of their own cover. Defenders stand at `|z| = 16` behind cover at `|z| ≈ 11–13`.

## Anti-cheat already in place

- Turn and phase ownership is checked for every message. Shot count is server-side.
- Damage and hole radius come from server weapon stats and the stored upgrade level, never from the client.
- BODY/HEAD claims must land within 2.2 m of the defender's server-side position. Otherwise the shot is downgraded to MISS.
- Wall hits must fall inside the wall rectangle. Chunk poses are clamped to the arena and below the wall top.
- Currency only changes inside server RPCs or match end. Storage objects are server-write-only.

Known trust gaps (acceptable for launch, worth hardening later): the shooter's raycast is still client-side (a modified client could claim a hit through a wall that is plausible by position). The victim reports server-bot shots. Fixing either needs a server-side copy of the wall grids (the TS port of `WallGrid` is straightforward) plus segment-vs-grid tests.

## Physics layers

`Ground 6, Wall 7, Hitbox 8, Debris 9, Barrel 10, Chunk 11, Character 12` (see `Layers.cs` and `ProjectSettings/TagManager.asset`). Debris collides only with Ground, Wall and Chunk. Hitboxes are query-only triggers. Character visuals never collide.
