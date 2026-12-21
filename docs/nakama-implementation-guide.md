# Technical Implementation Guide: 1v1 Destructible Cover Shooter (Unity + Nakama)

> **Purpose:** This document is the complete architectural specification and implementation guide for building a 1v1 online multiplayer cover-shooter mobile game (similar to *Shoot & Hide*) using **Unity (C#)** for the client and **Nakama** for the authoritative backend. It includes dynamic wall destruction, structural collapse (creating new cover), explosive barrels, and client-side debris.

---

## 1. Core Gameplay & Network Profile

* **Genre:** 1v1 Turn-Based / Semi-Realtime Cover Shooter with Dynamic Destruction.
* **Core Loop:** Players alternate between **Hiding** (moving behind destructible walls/covers) and **Shooting** (aiming with a visible laser/sight and firing to carve holes in walls, detonate explosive barrels, collapse structures, or hit the opponent).
* **Network Characteristics:** Low bandwidth (2 players per match). Standard Nakama WebSockets running at **10–20 ticks/sec** combined with client-side interpolation are sufficient for smooth aiming, laser tracking, movement, and falling wall chunks.

---

## 2. System Architecture

| Layer | Technology | Responsibilities |
| :--- | :--- | :--- |
| **Game Client** | Unity (C#) + Nakama Unity SDK | 3D rendering, UI, input, client-side interpolation, Raycast hit detection, Micro-Grid wall carving (Marching Squares), Flood Fill detachment detection, active-shooter chunk physics, and cosmetic debris pooling. |
| **Game Server** | Nakama (Authoritative Match Handler - TypeScript or Go) | Match state machine, turn management, timers, HP/damage/radius validation, barrel states, destruction event history (for reconnects), chunk final-transform locking, anti-cheat sanity checks, and match resolution. |
| **Meta-Game** | Nakama Built-in Services | Authentication, Matchmaking + Bot Fallback, Wallets (soft/hard currency), Storage (weapons, upgrades, skins), and Leaderboards (trophies/arenas). |

---

## 3. Authoritative Match State Machine (Server-Side)

Implement a Nakama **Authoritative Match Handler** (`matchInit`, `matchJoinAttempt`, `matchJoin`, `matchLeave`, `matchLoop`, `matchTerminate`).

### Match States

1. **`WAITING_FOR_PLAYERS`**: Waiting for 2 players to join (or 1 player + 1 bot).
2. **`ROUND_PREP`**: Short countdown (2–3 seconds) to sync arena layout, barrel IDs, and initial wall states.
3. **`HIDING_PHASE`**:
   * Defender moves behind covers within a strict server-enforced timer (e.g., 5–8 seconds).
   * Server broadcasts defender movement updates (or hides them if blind-hiding is desired).
4. **`AIMING_SHOOTING_PHASE`**:
   * Shooter aims (laser/aim vector streamed to the opponent) and fires before the turn timer expires.
   * If the timer expires without a shot, the server forfeits the turn and swaps roles.
5. **`RESOLVE_SHOT`**:
   * Server validates the shot payload (player hit, wall impact, or barrel hit), calculates authoritative damage/blast radius, updates match history, and broadcasts results.
   * **Physics Settle Window:** If a shot detaches a large wall chunk, the server briefly waits (max 2–3 seconds) for `CHUNK_SETTLED` before ending the turn so the new cover position is locked for the next round.
   * Checks win condition (`HP <= 0`). If no winner, swaps Shooter/Defender roles and loops back.
6. **`MATCH_END`**: Awards trophies/coins via Nakama Wallet & Leaderboard APIs, sends final match summary, and closes the match.

---

## 4. Network Protocol (OpCodes & Payloads)

Define a shared set of integer OpCodes between Unity (C#) and Nakama (TS/Go):

| OpCode | Name | Direction | Payload (JSON) |
| :--- | :--- | :--- | :--- |
| `1` | `STATE_SYNC` | Server -> Client | `{ state, round, activeShooterId, timer, players, barrels, impactHistory: [...], settledChunks: [...] }` |
| `2` | `PLAYER_MOVE` | Client -> Server -> Client | `{ x, y, z, stance }` (Throttled to 10–15Hz) |
| `3` | `AIM_UPDATE` | Client -> Server -> Client | `{ origin: [x,y,z], dir: [x,y,z] }` (Throttled to 15–20Hz) |
| `4` | `SHOT_FIRED` | Client -> Server | `{ hitType: "BODY" \| "HEAD" \| "WALL" \| "BARREL" \| "MISS", targetId, wallId, barrelId, localHit: [x,y], worldHit: [x,y,z] }` |
| `5` | `SHOT_RESULT` | Server -> Client | `{ valid, damageDealt, remainingHp, isHeadshot }` |
| `6` | `WALL_IMPACT` | Server -> Client | `{ wallId, localX, localY, radius, seed }` |
| `7` | `BARREL_EXPLODE` | Server -> Client | `{ barrelId, blastRadius, seed, affectedWalls: [{ wallId, localX, localY, radius }], playerDamages: [...] }` |
| `8` | `CHUNK_TRANSFORM` | Active Shooter -> Server -> Opponent | `{ chunkId, wallId, pos: [x,y,z], rot: [x,y,z,w] }` (Throttled to 10–15Hz while falling) |
| `9` | `CHUNK_SETTLED` | Active Shooter -> Server -> Client | `{ chunkId, wallId, pos: [x,y,z], rot: [x,y,z,w] }` (Locks chunk as permanent cover) |
| `10` | `TURN_TIMEOUT` | Server -> Client | `{ nextShooterId, nextState }` |
| `11` | `MATCH_OVER` | Server -> Client | `{ winnerId, rewards: { coins, trophies } }` |

---

## 5. Dynamic Destruction, Structural Collapse & Barrels

**Golden Rule:** Never send 3D meshes over the network. Send compact impact/event data so both clients deterministically reconstruct identical geometry.

### A. Variable-Size Wall Holes (Micro-Grid + Marching Squares)

* **Representation:** Each destructible wall is backed by a 2D boolean/float micro-grid (e.g., `40x20` cells) extruded to wall thickness.
* **Carving:** When `WALL_IMPACT` (OpCode `6`) arrives, both clients clear grid cells within `radius` around `(localX, localY)`, using the server-provided `seed` to add identical jagged edge noise.
* **Mesh & Collider Rebuild:** Re-generate the wall mesh using **Marching Squares** (for smooth, natural holes) and update the `MeshCollider` so subsequent bullets can pass through the hole.
* **Server Authority:** Nakama **never trusts client-reported hole sizes**. It looks up the shooter's weapon destruction radius from Nakama Storage, generates a random `seed`, appends the event to `impactHistory` (for reconnects), and broadcasts `WALL_IMPACT`.

### B. Cosmetic Small Debris (Client-Side Only)

* **No Network Sync:** Small rubble/chunks flying off a wall impact are strictly **local and cosmetic**.
* **Deterministic Feel:** Spawn debris locally on `WALL_IMPACT` / `BARREL_EXPLODE` proportional to `radius`, using the server `seed` for directional scatter.
* **Physics Isolation (CRITICAL):** Assign all cosmetic debris to a dedicated Unity Layer (`Debris`). In Unity's Physics Layer Collision Matrix, `Debris` must **only collide with Ground and Walls**—**NEVER** with Bullets, Raycasts, or Players.
* **Mobile Optimization:** Use **Object Pooling** (pool of 30–50 pieces). Fade out/scale down and return pieces to the pool 2–4 seconds after impact.
* **Reconnect Rule:** Do **not** spawn cosmetic debris when replaying `impactHistory` during a reconnect.

### C. Structural Collapse (Detached Wall Chunks Becoming New Cover)

When the base of a wall is shot away, the unsupported upper section must fall naturally (potentially leaning at an angle) and remain usable as **synchronized cover** for both players.

1. **Detachment Detection (Flood Fill):** After every `WALL_IMPACT`, both clients run a fast 2D **Flood Fill (BFS/DFS)** starting from the bottom row of the wall's micro-grid (grounded cells). Any remaining solid cells not reached by the Flood Fill are detached.
2. **Chunk Extraction:** Remove the detached cells from the main wall grid and instantiate them as a separate GameObject with a deterministic `chunkId` (e.g., `wallId + "_" + impactIndex`).
3. **Active-Shooter-Simulated Physics:**
   * **On the Active Shooter's Client:** Enable a non-kinematic `Rigidbody` on the chunk so it falls naturally, collides with the ground/remaining wall, and comes to rest (e.g., leaning against the base). Stream `CHUNK_TRANSFORM` (OpCode `8`) at 10–15Hz.
   * **On the Opponent's Client:** Keep the chunk `isKinematic = true` and smoothly interpolate its position/rotation using incoming `CHUNK_TRANSFORM` packets.
4. **Server Lock (`CHUNK_SETTLED`):**
   * Once the chunk's linear and angular velocity drop below a threshold (or after a 2.5-second max timeout), the active shooter sends `CHUNK_SETTLED` (OpCode `9`) with the final `pos` and `rot`.
   * Nakama performs a sanity check (ensuring the chunk stayed within arena bounds and didn't teleport upward), saves the final transform in `settledChunks`, and broadcasts `CHUNK_SETTLED`.
   * **Both clients** snap to the exact final transform, set `isKinematic = true`, and keep the chunk's collider active as permanent, identical cover.

### D. Explosive Oil Barrels

* **Server State:** Nakama tracks each barrel's `barrelId`, world position, blast radius, and `isExploded` flag.
* **Trigger:** When `SHOT_FIRED` hits a barrel, Nakama verifies `!isExploded`, marks it exploded, and calculates:
  1. Nearby walls within `blastRadius` (generating wall impact coordinates and a larger blast `radius`).
  2. Splash damage to any player within `blastRadius`.
  3. **Chain Reactions:** If another unexploded barrel is within `blastRadius`, schedule a secondary `BARREL_EXPLODE` event after a \~150ms delay.
* **Broadcast:** Server sends `BARREL_EXPLODE` (OpCode `7`). Both clients trigger the explosion VFX/SFX, apply the wall holes, and spawn local debris.

---

## 6. Hybrid Physics & Anti-Cheat Strategy

Because Nakama has no built-in 3D physics engine, use a **Hybrid Authoritative Model**:

1. **Client-Side Raycasting (Unity):** Unity handles exact 3D Raycasting through carved wall colliders, headshot colliders, and barrel hits, then sends `SHOT_FIRED` (OpCode `4`).
2. **Server-Side Validation (Nakama):**
   * **Turn & Timer Authority:** Reject `SHOT_FIRED` if the sender is not `activeShooterId` or if the turn timer has expired.
   * **Damage & Radius Authority:** Look up the shooter's equipped weapon stats from Nakama Storage to compute exact damage, headshot multiplier, and wall destruction `radius`.
   * **Chunk Sanity Checks:** Validate that `CHUNK_SETTLED` coordinates are within arena bounds and below the original wall height.

---

## 7. Matchmaking & Bot Fallback

Mobile 1v1 games require fast queue times:

1. Client submits a matchmaking ticket via Nakama Matchmaker with a trophy range query (e.g., `+properties.trophies:>=800 +properties.trophies:<=1200`).
2. **Timeout (5–7 seconds):** If no human opponent is found, cancel the ticket and call a custom Nakama RPC (`create_bot_match`).
3. The server creates a match with 1 human and 1 simulated bot matching the player's trophy tier. Bot AI runs as a lightweight state machine inside Nakama's `matchLoop`.

---

## 8. Meta-Game Systems (Nakama Built-ins)

* **Authentication:** Device ID for frictionless onboarding, with Google Play Games / Apple Game Center linking.
* **Wallet (`nk.walletUpdate`):** Store `coins` and `gems`. Always grant match rewards and deduct upgrade costs inside server-side RPCs.
* **Storage Engine (`nk.storageWrite` / `nk.storageRead`):**
  * `player_loadout`: Equipped weapon ID, character skin.
  * `player_inventory`: Unlocked weapons and upgrade levels (defining damage and destruction `radius`).
* **Leaderboards (`nk.leaderboardRecordWrite`):** Global and weekly trophy leaderboards for Arena progression.

---

## 9. Unity Client Implementation Guidelines

* **SDK:** Use the official `Nakama-Unity` package.
* **Connection Manager:** Singleton `NetworkManager` handling auth, socket connection, and reconnection.
* **Interpolation:** Use `Vector3.Lerp` / `Quaternion.Slerp` for opponent movement, laser aim, and falling wall chunks (`CHUNK_TRANSFORM`).
* **Reconnect Replay:** On rejoining mid-match (`STATE_SYNC`), immediately replay `impactHistory` (without cosmetic debris or live physics) and apply `settledChunks` transforms so the arena state matches 100%.
* **Disconnect Grace Period:** Allow 15 seconds for a disconnected player to rejoin via `matchJoin`; otherwise, award a forfeit victory.

---

## 10. Recommended Step-by-Step Implementation Plan

Follow this build order:

1. **Step 1 (Local Destruction Prototype in Unity):** Build the Micro-Grid + Marching Squares destructible wall, Flood Fill detachment detection, explosive barrel chain reaction, and pooled cosmetic debris locally.
2. **Step 2 (Nakama Setup):** Spin up Nakama locally using Docker (`docker-compose.yml` with CockroachDB/PostgreSQL) and connect Unity via Device ID auth.
3. **Step 3 (Authoritative Match & Sync):** Implement the Nakama Match Handler with the State Machine, OpCodes `1–11`, `impactHistory`, and `settledChunks`.
4. **Step 4 (Networked Destruction & Collapse):** Wire up `WALL_IMPACT`, `BARREL_EXPLODE`, and the Active-Shooter-Simulated `CHUNK_TRANSFORM` -> `CHUNK_SETTLED` flow.
5. **Step 5 (Matchmaking & Bots):** Add trophy-based Matchmaking and the 5-second Bot Fallback RPC.
6. **Step 6 (Meta-Game):** Integrate Nakama Wallet, Storage (weapon upgrades/destruction stats), and Leaderboards.