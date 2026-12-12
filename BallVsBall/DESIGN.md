# BallVsBall (3D 球大戰) — Design & Architecture Rules

## 1. Project Overview
- **Engine:** Unity 6 (3D, URP)
- **Genre:** 3D physics-based auto-battler inspired by Roblox *Ball vs Ball*
- **Core Loop:** Players set an initial launch trajectory before the round starts, then balls battle automatically inside an enclosed 3D arena using real-time physics collisions. Collisions deal damage and trigger passive skills.
- **Match Format:** Best-of-3 (三戰兩勝) heart-deduction system.
- **MVP Scope:** Focus strictly on single-player (vs. AI) or local 2-player duels, C# OOP skill architecture, and physics stability. Do **not** implement online multiplayer or gacha systems.

## 2. Architecture & Coding Conventions
- **Separation of Concerns (關注點分離):** Keep physics/movement, combat/HP, round state management, and UI updates in separate, focused scripts.
- **Parent-Child Inheritance (父子類別繼承):** All playable balls must inherit from a single base class (`BallBase.cs`) with virtual hooks for passive skills (e.g., `OnBallCollision`, `OnTakeDamage`, `OnDealDamage`).
- **Unity 6 API:** Use `Rigidbody.linearVelocity` (not deprecated `Rigidbody.velocity`).
- **Clean Code:** Keep C# scripts clean and minimal; avoid unnecessary inline comments.
- **Modular Prefabs:** Organize prefabs under `Assets/Prefabs/`:
  - `Balls/` — Playable ball prefabs
  - `Environment/` — Arena, gyms, shops, buildings
  - `Characters/` — Protagonist, merchant, gym leaders
  - `Items/` — Coins, badges, props, interactive triggers

## 3. Core Physics & Boundary Rules
- **Zero-Energy-Loss Physics Material:**
  - `Dynamic Friction = 0`, `Static Friction = 0`
  - `Bounciness = 1`
  - `Bounce Combine = Maximum`, `Friction Combine = Minimum`
  - Apply to all arena walls, floor (if needed), and ball colliders.
- **Constant Speed Maintenance:**
  - In `FixedUpdate`, normalize the ball's velocity vector and scale by `moveSpeed` (`rb.linearVelocity = rb.linearVelocity.normalized * moveSpeed`) to prevent energy decay.
  - Lock Y-axis position (or constrain movement to the arena plane) if balls should stay grounded during combat.
- **Anti-Stuck Micro-Perturbation:**
  - On wall collision, apply a random `±3°` angle offset to the reflection vector to prevent infinite 90° back-and-forth bouncing loops.

## 4. Three-Phase MVP Roadmap

### Phase 1: Physics Verification
- Build an enclosed 3D arena (floor + 4 walls).
- Create and apply the zero-energy-loss Physics Material.
- Implement `BallBase.cs` with constant-speed `FixedUpdate` normalization and `±3°` wall-bounce perturbation.
- Spawn 2 test spheres to verify stable, indefinite high-speed bouncing.

### Phase 2: Aiming Launcher & Ball Subclasses
- Implement a `LineRenderer` aiming launcher for pre-round trajectory setup.
- Extend `BallBase.cs` with HP, base collision damage, and virtual skill hooks.
- Implement 3 derived ball classes and save each as a Prefab:
  1. **BerserkerBall (狂戰):** Gains bonus damage or speed as HP decreases. *(Tune exact multipliers in Inspector.)*
  2. **VampireBall (吸血):** Restores a percentage of collision damage dealt as HP.
  3. **SpikeTankBall (尖刺):** Higher max HP and reflects a portion of incoming collision damage back to the attacker.

### Phase 3: State Machine, UI & VFX
- Implement `ArenaManager.cs` as a Finite State Machine (`Aiming` → `Battling` → `RoundEnd` → `MatchEnd`) tracking Best-of-3 hearts/scores and round timer.
- **3D Battlefield UI:**
  - World-space floating health bars locked above each ball.
  - Floating collision damage numbers (e.g., `-20`) spawned at impact points.
  - Camera mode toggle buttons: **Top-Down (俯瞰)**, **Follow Ball (追蹤)**, and **Panoramic (全景)**.
- **VFX:** Trigger collision particle bursts and impact feedback on ball-to-ball hits.

## 5. Post-MVP Expansion (Do Not Build Until Phase 3 Is Complete)
- Modern city starting hub with interactive Gyms and Shop.
- Additional duel maps (Forest, Cave).
- Coin rewards, ball inventory/shop UI, and 3 Gym Leader progression.

## 6. AI Workflow Rules
1. Build **one phase or feature at a time**—do not skip ahead.
2. After creating or editing scripts, always check the **Unity Console** and fix all compile errors before finishing.
3. Wire required Inspector references on created Prefabs and Scene objects rather than leaving them null.
4. Keep changes verifiable in Play Mode so the user can test and commit to Git after each milestone.
