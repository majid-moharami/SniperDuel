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
| 16 | `PROP_STATE` (server → clients) | Hits left in a piece of cover; `broken` once. |

Other details:
- `STATE_SYNC` is built **per player**: while the defender is hiding or behind smoke, the shooter's copy holds the last position they were allowed to see. Keep it that way when adding fields.
- `WALL_IMPACT` carries `impactIndex`. Chunk ids are `wallId_impactIndex_componentIndex`, which is deterministic on every client.
- `SHOT_RESULT` carries `origin`/`worldHit`/`hitType` so the opponent sees the tracer.
- `STATE_SYNC` carries `walls` (full sync only), so the server is the source of truth for arena geometry. It also carries `chunkAuthorityId`, which names who simulates falling chunks: the shooter, or the human player when the bot is shooting.
- `MATCH_OVER.rewards` is a map from userId to `{coins, trophies}`.
- `SHOT_FIRED.pierced` lists everything the bullet went through. Only barrels stop one.

## Profile and economy

`MetaService` holds the profile. Connected, every change is a server RPC and the client shows the server's answer. Offline, the same rules (`Core/Meta/Economy.cs`, a mirror of `server/src/meta.ts`) run on a separate practice profile stored on the device. The two are never merged, because a local save can be edited, and practice pays nothing to the online profile.

## Menus and match

`GameApp` switches between two worlds: the menu (`MenuShell` pages over `LobbyStage`, the chosen map with the equipped hero) and a duel (`MatchController`, `HudScreen`, `ArenaView`). Only one exists at a time. All UI is built in code from `UIFactory` ([DESIGN_SYSTEM.md](DESIGN_SYSTEM.md)). `MenuShell.Back` is the way back for the arrow and the Android back button. Sounds are played by name through `Sfx` (a piece that breaks off a wall is heard when it lands, see `Clatter`), effects are pooled in `Fx`.

## Art made in code

The art pack has one rifle model, one outfit per hero and no environments. The rest is built by the game, so it is original and can be committed:
- `MeshKit` joins simple solids into one vertex-coloured mesh. `RifleFactory` builds eleven rifles with it, from the parts in `GunKit`. `ArenaEnvironment` lays out a map; `Scenery`, `Places` and `Quarter` build what surrounds it. `GearModels` and `BootModels` make the worn pieces, measured on each hero (`BodyFit`). Never use `Vector3.normalized` on tiny vectors there: Unity returns zero below 1e-5; use `MeshKit.Unit`.
- `OutfitPainter` repaints a hero's own texture on the GPU, using a map of body positions baked by `ArtBuilder`. The result is copied into an ordinary texture and checked. While a phone is still starting it can come out empty: the hero then keeps their own clothes and the painting is repeated.
- `Thumbs` photographs rifles, gear and dressed heroes for the menu cards with the same models, one per frame, and keeps the pictures. Phones may return empty copies, so each picture is checked, and if copying fails the rendered target itself is shown. After changing what a skinned mesh wears, wait a frame before photographing it.
- **Rifle size:** all rifles share the grip as origin and the same stock length (`RifleFactory.Butt`). The pack's aiming pose leaves too little room behind the grip for a full stock, so `HeroModel.FitArms` moves both hands forward while the rifle is shouldered.

- **Hands:** every rifle carries its own hold points (`GunGrip`). The fingers are bent joint by joint until they touch the shape of that rifle, so new rifles need no hand-made poses.

## Look

- **Planar reflections** (`PlanarReflection`, `Planar.hlsl`): the scene is drawn a second time from below the floor at reduced size, without small things, and read by the floor (`Ground.shader`) and water (`Water.shader`). Puddles and polished floors mirror the duel. Only the plane nearest the camera is drawn.
- **Surfaces:** `Kit.shader` paints code-built models: colour, metal, gloss and one of 16 detail layers per vertex. `Ground`, `Water`, `Lava`, `Sky`, `Skyline` and `Puff` (soft particles) do the rest.
- **Quality** (`GraphicsQuality`): Settings has Auto, High and Low. Auto starts by the phone's memory and steps down when duels do not run smoothly. The three steps change the resolution of the 3D picture (never of the UI), edge smoothing, shadows, model detail, mirrors and bloom. No phone draws more than 1080 points across. The settings asset is copied first, so playing in the editor never changes it.
- **Build size** (`SizeReport`): every build writes what it is made of to `client/Logs/size_*.txt` (a clean build lists every asset, `SizeReport.Study`). `BreaklineImport` keeps only the five face shapes the game uses, and halves the mask textures.
- **Numbers** (`Analytics`): each duel leaves a line in `events.jsonl` in the app's own folder: result, map, length, rival skill, frame rate. Nothing is sent anywhere.

## Aiming

`ShotCaster` traces the laser, the bullet and the bot's shots with the same ray and the same hitboxes. The hitboxes (`HitZone`) follow the animated bones in the same frame. In the scope the camera is the aim, so the crosshair cannot disagree with the bullet.

## Profile picture

`PhotoPickActivity.java` opens Android's photo picker, which needs no permission, and saves a 512 px square on the phone. `AndroidGradle` adds it to the manifest.

## Determinism (walls must match on both phones)

- Carving is **integer centimetre** maths (`WallGrid.Carve`) with a hash-based jitter seeded by the server, so it has no float drift across CPUs.
- The server rounds hit coordinates and radius to 0.01 m. Clients convert with `RoundToInt(v * 100)`.
- Flood fill and component ordering are deterministic (BFS, sorted by lowest cell index).
- Never use `UnityEngine.Random` or `System.Random` for shared geometry. `DeterministicRandom` is for anything that must match, `Random` only for cosmetics.
- Chunk **physics** is not deterministic, which is why one client simulates it and the server locks the final pose (`CHUNK_SETTLED`, sanity-clamped). If the simulating client goes silent, the server force-settles at the last streamed pose after 3 s.

## Turn structure

`ROUND_PREP` (3 s) → `HIDING_PHASE` (6 s, defender moves; *blind hiding*: the shooter receives no moves) → `AIMING_SHOOTING_PHASE` (15 s, 2 to 5 bullets by rifle, defender can still move) → `RESOLVE_SHOT` (≥0.4 s, waits up to 3 s for chunks, waits for chain explosions) → back to aiming if nobody was hurt and bullets and time remain, otherwise swap roles. A KO ends the match. From round 9 (sudden death) shots and grenades do 1.5x damage. A 30-round cap decides on HP.

The shooter "steps out" to a firing line (`|z| = 10.4`) in front of their own cover. Defenders walk anywhere from `|z|` 11.2 to 17.5, around cover at `|z|` ≈ 11 to 15.5.

## Anti-cheat already in place

- Turn and phase ownership is checked for every message. Shot count is server-side.
- Damage and hole radius come from server weapon stats and the stored upgrade level, never from the client.
- BODY/HEAD claims must land within 2.2 m of the defender's server-side position. Otherwise the shot is downgraded to MISS.
- Wall hits must fall inside the wall rectangle. Chunk poses are clamped to the arena and below the wall top.
- Currency only changes inside server RPCs or match end. Storage objects are server-write-only.

Known trust gaps (acceptable for launch, worth hardening later): the shooter's raycast is still client-side (a modified client could claim a hit through a wall that is plausible by position). The victim reports server-bot shots. Fixing either needs a server-side copy of the wall grids (the TS port of `WallGrid` is straightforward) plus segment-vs-grid tests.

## Physics layers

`Ground 6, Wall 7, Hitbox 8, Debris 9, Barrel 10, Chunk 11, Character 12` (see `Layers.cs` and `ProjectSettings/TagManager.asset`). Debris collides only with Ground, Wall and Chunk. Hitboxes are query-only triggers. Character visuals never collide.
