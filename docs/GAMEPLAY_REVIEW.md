# Critical Gameplay Review & Bug Inventory

**Reviewed Baseline Commit:** [`fac40f5d62f269e6e879df219f6a0efca7cf2fe3`](https://github.com/mo3az-git/game/commit/fac40f5d62f269e6e879df219f6a0efca7cf2fe3) (`Complete gameplay verification and visual polish`)  
**Repository / Branch:** `https://github.com/mo3az-git/game` (`main`)  
**Engine / Capture Spec:** Unity `6000.6.9f1` — `1920x1080` (`Full HD`), `30 FPS`, H.264 `.mp4`, unmodified gameplay code, real camera, real physics, and real level geometry (no teleports, temp objects, counter edits, or invincibility).  
**Recorder Harness:** [`Assets/Editor/GameplayReviewRecorder.cs`](../Assets/Editor/GameplayReviewRecorder.cs) (Editor-only).

---

## 1. Gameplay Review Recordings (`1920x1080`, `30 FPS`)

> [!IMPORTANT]
> **Public Repository & Third-Party Asset Notice:** `https://github.com/mo3az-git/game` is currently **public**, and the recorded gameplay depicts copyrighted third-party game models/maps (*Crash Bandicoot: N. Sane Trilogy* — Activision / Vicarious Visions / Naughty Dog; *The Wrath of Cortex* — Vivendi Universal / Traveler's Tales). No public redistribution license is present (`Tag.txt` / `info.txt`), and the installed Google Drive (`gdrive`) plugin is currently **not connected**. Therefore, the `.mp4` files have **not** been pushed to public GitHub yet; upload links below will be populated immediately once you either connect `gdrive` (for private shareable links), switch `mo3az-git/game` to Private (for Git LFS under `docs/gameplay-review/`), or explicitly authorize public coursework upload via Git LFS.

| # | Video File | Duration | Frames | Size | Commit Baseline | Accessible Link | Scenario Demonstrated |
|---|---|---:|---:|---:|---|---|---|
| 1 | `01_Full_Gameplay_Walkthrough.mp4` | `19.53 s` | 586 | `13.30 MiB` | `fac40f5` | *Pending upload choice* | Continuous run from `MainMenu` (`Title` → `New Game` → `ArcticAntics`) to `LEVEL COMPLETE!` including slope & wall bugs |
| 2 | `02_Movement_And_Camera.mp4` | `18.60 s` | 558 | `12.58 MiB` | `fac40f5` | *Pending upload choice* | Forward/back/left/right/diagonal locomotion, stopping, canyon slope run, wall snag (`Z=54.95`), foliage & cliff camera clipping |
| 3 | `03_Jump_And_Collisions.mp4` | `16.80 s` | 504 | `8.44 MiB` | `fac40f5` | *Pending upload choice* | Short tap hop vs. held full jump, angled snow-chute collision permanently wedging Crash mid-air (`Z=9.59`) |
| 4 | `04_Character_Animations.mp4` | `17.80 s` | 534 | `10.59 MiB` | `fac40f5` | *Pending upload choice* | `Idle` → `Idle_Special` → `Run` acceleration/turn/stop → `Jump/Fall/Land` → `Spin` → enemy `Death` & slope `Falling` lock |
| 5 | `05_Crates_And_Destruction.mp4` | `30.67 s` | 920 | `18.99 MiB` | `fac40f5` | *Pending upload choice* | `Wumpa`, `Basic`, `AkuAku`, `Checkpoint`, `TNT` (3-2-1 blast chain), `Nitro` green blast/protection bypass (`920` frames), and `Z=85.87` snag |
| 6 | `06_Enemies_And_Combat.mp4` | `17.10 s` | 513 | `12.22 MiB` | `fac40f5` | *Pending upload choice* | Crab patrol/idle pause, 0-mask contact death, Aku Aku mask hit absorption, spin defeat, and stomp bounce attempt on Crab 2 |
| 7 | `07_Death_And_Respawn.mp4` | `20.10 s` | 603 | `13.43 MiB` | `fac40f5` | *Pending upload choice* | Crab enemy death → start respawn, `Checkpoint` smash (`Z=56`), cliff pit fall (`Y=-18.58m`) with active mask → checkpoint respawn |
| 8 | `08_UI_And_Menus.mp4` | `42.27 s` | 1268 | `24.47 MiB` | `fac40f5` | *Pending upload choice* | `Title` → `MainMenu` → `LevelSelect` → `NewGame` → HUD → `Pause`/`Resume`/`Restart` → `GAME OVER`/`Retry` → `LEVEL COMPLETE` → `LoadGame` |
| 9 | `09_Map_Inspection.mp4` | `21.97 s` | 659 | `18.48 MiB` | `fac40f5` | *Pending upload choice* | Full `arctic.obj` inspection: Corridor A, tight fortress gate, waterfall ice, Corridor B tower bridge, sky-holes & floating pine cards |

**Local Generated Paths (`scratch/gameplay-review/`, ignored by Git):** `scratch/gameplay-review/01_Full_Gameplay_Walkthrough.mp4` .. `09_Map_Inspection.mp4` (Total: `132.50 MiB`, `6,145` frames).

---

## 2. Detailed Bug Inventory

### `BUG-01` — Uphill Slope Movement Breaks Grounded State & Blocks Normal Jumping
- **Severity:** **Critical**
- **Video & Timestamp:**
  - `01_Full_Gameplay_Walkthrough.mp4` (`00:04.25` – `00:14.49`)
  - `02_Movement_And_Camera.mp4` (`00:05.85` – `00:12.00`)
  - `04_Character_Animations.mp4` (`00:13.49` – `00:15.49`)
  - Re-confirmed in initial `06` (`00:01.57`+) & `08` (`00:10.47`) attempts where pressing Jump failed to clear the `Z=10` crates.
- **Steps to Reproduce:**
  1. Launch `ArcticAntics.unity` and run continuously uphill along Corridor A (`Z = 1..50`) at full `moveSpeed = 8`.
  2. Press `Space` while ascending the snow canyon ramp toward crates (`Z = 7..10`).
- **Expected Behavior:** Running up gentle playable terrain keeps Crash `isGrounded = true`, plays `Crash_Run`, and responds reliably when `Jump` is pressed.
- **Actual Behavior:** Running uphill produces upward vertical velocity `body.linearVelocity.y = +0.10` to `+0.34 m/s`. Because `grounded` requires `vel.y <= 0.05f`, Crash continuously enters `grounded = false` (`Falling` pose while sliding along the ground), `isRunning` drops to `false`, and pressing `Jump` mid-slope frequently fails once the 0.1s coyote buffer expires.
- **Suspected Cause:** Rigid `body.linearVelocity.y <= 0.05f` check ignores uphill surface-normal velocity when running up sloped `MeshCollider` triangles.
- **Related Code / Assets:** `Assets/Scripts/RunnerPlayerController.cs` (`L152–161` `IsGrounded()`, `L290–298`, `L517–520`); `Assets/Art/ArcticAntics/ArcticWalkableCollider.asset`.

---

### `BUG-02` — Permanent Mid-Air Falling Wedge on Angled Snow Banks
- **Severity:** **Critical**
- **Video & Timestamp:** `03_Jump_And_Collisions.mp4` (`00:03.19` – `00:16.79`, telemetry `pos = (3.74..4.11, 1.64..1.76, 9.17..9.60)`, `grd = False`, `vel = (0, 0, 0)`).
- **Steps to Reproduce:** Jump or steer diagonally toward the left snow log-chute bank beside the `Z = 10` crate trio.
- **Expected Behavior:** Character capsule slides smoothly back down onto the snow canyon floor (`grounded = true`), allowing normal movement and jumping.
- **Actual Behavior:** Crash's `CapsuleCollider` wedges between the slanted wall triangle and the adjacent snow/crate seam above the floor. His drop shadow rests on the snow underneath, `GroundCheck` (`0.14` radius) fails to touch the sloped wall, `grounded` remains `false`, Crash hovers in the `Falling` pose indefinitely for `13+ seconds`, and no jump or directional recovery works while directional input presses into the slope.
- **Suspected Cause:** Sharp non-convex seams in `ArcticWalkableCollider.asset` paired with tiny bottom `GroundCheck` sphere (`0.14f`), wall-pinning horizontal `linearVelocity`, and single-jump lockout when `grounded == false`.
- **Related Code / Assets:** `Assets/Scripts/RunnerPlayerController.cs` (`L155–160`, `L276–295`), `Assets/Prefabs/Player.prefab`, `Assets/Editor/BuildEnvironmentsV3.cs` (`BuildArcticOrientedWalkableMesh`).

---

### `BUG-03` — Narrow/Low Fortress Archway (`Z = 59.16`) & Bend Cliff Overhang (`Z = 85.87`) Snags
- **Severity:** **Critical**
- **Video & Timestamp:**
  - `02_Movement_And_Camera.mp4` (`00:14.99` – `00:20.25` at `pos = (4.92, 2.46, 54.95)`)
  - `05_Crates_And_Destruction.mp4` (`00:27.70` – `00:30.37` at `pos = (-4.92, 0.84, 85.87)`, plus earlier `08` capture at `pos = (6.76, 2.33, 59.16)`)
  - `01_Full_Gameplay_Walkthrough.mp4` (`00:16.00` – `00:17.20` cliff step bounce near `Z=85..89`)
- **Steps to Reproduce:**
  1. Approach the stone fortress gate (`Z = 58..61`) off-center (`X >= 6.6` or jumping near the gate).
  2. Approach the sharp left turn near `Z = 84..87` along the left cliff side (`X ≈ -4.9`).
- **Expected Behavior:** The main fortress archway and final canyon bend allow unobstructed running and jumping through the playable path.
- **Actual Behavior:** The fortress opening (`X ≈ 5.7..6.3`) is too narrow and low relative to Crash's capsule, blocking/bouncing him indefinitely at `Z = 59.16` if slightly off-center or airborne. At `Z = 85.87`, a jagged shelf/overhang (`pos.y` bouncing `0.25..1.27` over an invisible step) traps Crash mid-air until backing out completely.
- **Suspected Cause:** Original `arctic.obj` fortress doorway geometry at `1.95x` map scale remains tight for `Player.prefab` (`~2.0m` tall capsule + jump clearance), and `BuildArcticOrientedWalkableMesh` includes steep overhang triangles around the `Z = 84..88` S-bend.
- **Related Code / Assets:** `Assets/Editor/BuildEnvironmentsV3.cs` (`L850`, `BuildArcticOrientedWalkableMesh`), `Assets/Scenes/ArcticAntics.unity`, `Assets/Prefabs/Player.prefab`.

---

### `BUG-04` — Fixed-Orientation Chase Camera Lacks Yaw Tracking & Wall/Foliage Occlusion Avoidance
- **Severity:** **High**
- **Video & Timestamp:**
  - `02_Movement_And_Camera.mp4` (`00:14.50` – `00:20.25`)
  - `01_Full_Gameplay_Walkthrough.mp4` (`00:15.50` – `00:17.05`)
  - `08_UI_And_Menus.mp4` (`00:34.00` – `00:36.80`)
- **Steps to Reproduce:** Run near the left/right edges at `Z = 50..60` (snow pine + fortress wall) and around the sharp left bend at `Z = 75..92`.
- **Expected Behavior:** Camera rotates smoothly to face down the curving canyon and pulls forward/inward when cliffs or trees stand between camera and Crash.
- **Actual Behavior:** Camera stays locked at fixed world `+Z` pitch (`17°`), has zero raycast/spherecast occlusion avoidance, and lets pine branches (`Z = 52`) and rock cliff faces (`Z = 78..88`) clip straight into the lens, blocking Crash and upcoming obstacles across 30–50% of the screen.
- **Suspected Cause:** `RunnerCameraFollow` only lerps world position with `maxLateralOffset = 30f` and performs no `Linecast`/`SphereCast` or spline-tangent yaw alignment.
- **Related Code / Assets:** `Assets/Scripts/RunnerCameraFollow.cs` (`L45–72`), `Assets/Editor/BuildEnvironmentsV3.cs` (`L951`).

---

### `BUG-05` — Narrow-Corridor Crate Blockades, Buried Decorative Props & Crowded Gem Placement
- **Severity:** **High**
- **Video & Timestamp:**
  - `04_Character_Animations.mp4` (`00:05.33` left foreground)
  - `05_Crates_And_Destruction.mp4` (`00:17.03` – `00:21.30`, plus initial `06`/`08` captures pinned at `Z=8.95`)
- **Steps to Reproduce:** Spawn at `Z = 0` and walk forward along the trail at `Z = 10` or `Z = 56` without breaking/jumping crates; inspect `ArcticSupplyCrate_Start` (`Z = 3.8`) and `BlueGemRelic` (`Z = 57`).
- **Expected Behavior:** Crates remain reachable challenges without acting as an impassable wall; decorative crates and gems sit cleanly on visible terrain with zero intersection.
- **Actual Behavior:** Placing 3 crates across the narrow road width at `Z = 10` (`X ± 1.8`) and `Z = 56` (`X ± 1.8` right before the doorway) forms a near-wall blockade when uphill jumps are suppressed (`BUG-01`). `ArcticSupplyCrate_Start` (`(-2.4, y, 3.8)`) is buried halfway inside a snow pine skirt, `ArcticFortressArmoredCrate` (`(x56-3.0, y, 54.5)`) clips into the left wooden barrier, and `BlueGemRelic` hovers directly above the right `Wumpa` crate.
- **Suspected Cause:** Fixed lateral `±1.8m` / `±3.0m` offsets around `XAt(z)` did not account for narrow local canyon width and overhanging pine foliage.
- **Related Code / Assets:** `Assets/Editor/BuildEnvironmentsV3.cs` (`L955`, `L961–964`, `L988–995`).

---

### `BUG-06` — Frustum Void Sky-Holes, Detached Snow Tree Cards, Opaque Cyan Ice & `GOAL` Bleed-Through
- **Severity:** **High**
- **Video & Timestamp:**
  - `09_Map_Inspection.mp4` (`00:06.00` – `00:21.97`)
  - `02_Movement_And_Camera.mp4` (`00:16.00`)
  - `05_Crates_And_Destruction.mp4` (`00:23.90` `TNT` red circle buried inside cyan ice at `Z=71`)
  - `04_Character_Animations.mp4` (`00:05.33` cyan `GOAL` text visible through distant mountain)
- **Steps to Reproduce:** Inspect Corridor A walls (`Z = 50..88`), the icy stream bed (`Z = 65..74`), distant Corridor B trees (`X = 32..42`), and the `FinishPad` horizon from spawn.
- **Expected Behavior:** Continuous enclosed canyon walls without sky-void holes, properly sorted translucent ice showing TNT's danger circle cleanly on top, intact foliage, and `GOAL` visible only when in line of sight.
- **Actual Behavior:**
  1. Large rectangular sky-void openings appear beneath snow ledges (`Z = 50..65` right cliff, `Z = 72..88` behind fortress, Corridor B horizon) due to Dolphin camera-frustum clipping.
  2. Corridor B background trees show bare trunks surrounded by detached flat snow discs (`09_Map_Inspection.mp4` `00:18.30`).
  3. On the curved cyan ice at `Z = 71`, TNT's red `DangerCircle` partially sinks/clips underneath the ground slope (`05` `00:23.93`), and the ice material (`f83a0a5b`) renders visually bright opaque cyan rather than subtle translucent ice.
  4. `FinishPad`'s cyan `GOAL` `TextMesh` renders visibly straight across hills/pine trees (`04` `00:05.33`, `02` `00:16.00`, `08` `00:21.30`) through open/unoccluded frustum gaps.
- **Suspected Cause:** Inherited `arctic.obj` Dolphin frustum topology gaps, flat/single-sided billboard planes on distant trees, cyan `Fade` material specular/tint vs flat `DangerCircle` disc height (`y = -0.51`), and floating `GOAL` `TextMesh` scaling/altitude.
- **Related Code / Assets:** `Assets/Art/ArcticAntics/arctic.obj`, `Assets/Editor/BuildEnvironmentsV3.cs` (`ConfigureArcticObjAndMaterials`, `L280`), `Assets/Prefabs/FinishPad.prefab`.

---

### `BUG-07` — Post-Damage `Protection` Timer Nullifies Lethal `Nitro` Crate Explosion
- **Severity:** **High**
- **Video & Timestamp:** Recorded in first `05_Crates_And_Destruction` capture (`f=125..138`, `00:04.17` – `00:04.60`: `Crash` blinking at `Lives 3, Masks 0` touches `Nitro`; `Nitro` detonates and disappears while `Lives` stays `3` — re-verified directly in `CrashCrate.cs` + `RunnerGame.cs`). *(Wait-gate added in final `05` subStep 1 harness only avoided `IsProtected` coincidence; the bug remains live in runtime code.)*
- **Steps to Reproduce:** Lose an Aku Aku mask to a crab (activating the 2-second protection timer), then immediately walk/spin into a Green `Nitro` crate.
- **Expected Behavior:** Green `Nitro` is an instant hazard (or per `Homeplay 3` rules, check whether protection ignores all explosion hits vs whether Nitro should always detonate dangerously); currently, touching `Nitro` destroys the `Nitro` crate completely for **zero consequence** while leaving the player untouched.
- **Actual Behavior:** `CrashCrate.Explode()` calls `RunnerGame.Instance?.TakeHit()`, which immediately returns on `if (!IsPlaying || pendingRespawn || IsProtected) return;`. The `Nitro` crate is consumed harmlessly. *(Note: `Homeplay 3` p.4 says "Hits during the protection time are ignored", yet Nitro destroying itself cleanly removes the hazard instead of remaining dangerous or requiring avoidance.)*
- **Related Code / Assets:** `Assets/Scripts/CrashCrate.cs` (`L81–85`, `L261–285`), `Assets/Scripts/RunnerGame.cs` (`L234–248`).

---

### `BUG-08` — Protection Blink Makes Crash Disappear Completely at 16 Hz
- **Severity:** **Medium**
- **Video & Timestamp:** `06_Enemies_And_Combat.mp4` (`00:11.30`), `07_Death_And_Respawn.mp4` (`00:19.20`).
- **Steps to Reproduce:** Take a mask hit or respawn after death.
- **Expected Behavior:** Crisp cartoon damage flash / rim tint / semi-transparent flicker where Crash stays readable at all times.
- **Actual Behavior:** `UpdateProtectionBlink()` toggles `Renderer.enabled = false` every alternate `1/16 s` tick, making the entire character mesh completely vanish for half of every blink cycle.
- **Suspected Cause:** `RunnerPlayerController.UpdateProtectionBlink()` toggles `modelRenderers[i].enabled` directly instead of material tint/alpha or high-frequency subtle emission flash.
- **Related Code / Assets:** `Assets/Scripts/RunnerPlayerController.cs` (`L527–544`).

---

### `BUG-09` — Kinematized Crab Enemies Float / Clip Unevenly Over Sloped Canyon Ground
- **Severity:** **Medium**
- **Video & Timestamp:** `04_Character_Animations.mp4` (`00:16.17`), `06_Enemies_And_Combat.mp4` (`00:05.00`), `09_Map_Inspection.mp4` (`00:11.67`).
- **Steps to Reproduce:** Observe Crab 1 (`Z=20`), Crab 2 (`Z=45`), or Crab 3 (`Z=85`) patrolling horizontally (`X ± 2m`).
- **Expected Behavior:** Crabs follow terrain elevation smoothly across the curved snow canyon floor with grounded leg contact.
- **Actual Behavior:** `RunnerCrabPatrol` sets `body.isKinematic = true; body.useGravity = false;` and moves along a strictly horizontal world `X` line at fixed spawn `Y`, causing claws/legs to hover slightly above depressed snow pockets (`04` `00:16.17`) or dip into side snow banks.
- **Suspected Cause:** `RunnerCrabPatrol` never raycasts ground elevation beneath `nextPos` during horizontal patrol.
- **Related Code / Assets:** `Assets/Scripts/RunnerCrabPatrol.cs` (`L38–40`, `L56–57`, `L81–90`), `Assets/Prefabs/CrabEnemy.prefab`.

---

### `BUG-10` — Input Smoothing Coasting Drift (`Input.GetAxis`) & Duplicate/Lingering UI Feedback
- **Severity:** **Medium**
- **Video & Timestamp:**
  - `02_Movement_And_Camera.mp4` (`00:01.05` – `00:02.12` post-release velocity coasting)
  - `05_Crates_And_Destruction.mp4` (`00:23.93` dual `TNT` countdown `3` texture + floating yellow `3`; `00:27.70` – `00:30.37` `TNT` tutorial prompt lingering at `FinishPad`!)
  - `01_Full_Gameplay_Walkthrough.mp4` (`00:17.59`)
- **Steps to Reproduce:** Release directional keys after running (`02`), light the `TNT` crate at `Z = 71`, and run quickly to `Z = 90` (`05`/`01`).
- **Expected Behavior:** Crisp responsive stop when keys are released; single clean TNT countdown visual; tutorial prompt dismissed when advancing into the next zone (`Z >= 80`); enough Wumpa Fruit to reach 100 organically (`WUMPA x / 100`).
- **Actual Behavior:**
  1. `Input.GetAxis` applies smoothing gravity (`0.15–0.3 s` coasting drift on stops/reversals).
  2. Lit `TNT` displays both its box-face countdown texture (`3/2/1`) and an overlapping floating yellow `TextMesh` above the lid (`05` `00:23.93`).
  3. The `Z = 67` prompt (`Light TNT and step back!...`, 4s duration) remains glued across the bottom HUD right through the final combat section & finish line (`01` `00:17.59`, `05` `00:27.70`).
  4. Total reachable Wumpa in `ArcticAntics` (~16–18 in full walkthroughs vs. `100` target shown in `WUMPA x / 100`) prevents ever triggering the `100 fruit = +1 life` rule in a single run.
- **Related Code / Assets:** `Assets/Scripts/RunnerPlayerController.cs` (`L194–195`), `Assets/Scripts/CrashCrate.cs` (`L167–184`), `Assets/Scripts/PromptTrigger.cs`, `Assets/Editor/BuildEnvironmentsV3.cs`.

---

### `BUG-11` — Design Document (`GDD` / `Flowboard` / `Homeplay 3`) Deviations
- **Severity:** **Low / Medium (Scope & Polish)**
- **Video & Timestamp:** `08_UI_And_Menus.mp4` (`00:01.20` – `00:42.27`), `09_Map_Inspection.mp4` (`00:15.00` – `00:21.97`).
- **Documented Differences vs. `High_Concept_Document.pdf`, `Homeplay_3_Crash_Bandicoot.pdf`, & `Flowboard.jpeg`:**
  1. **Single-Level Scope (Intentional Owner Override):** `N. Sanity Beach`, `Level 2`, `Warp Room` hub, and multi-level unlock gating were intentionally removed to focus exclusively on `Arctic Antics`.
  2. **Missing `Options` Menu Button:** `Flowboard.jpeg` box #2 specifies `NEW GAME / LOAD GAME / OPTIONS`; current `MainMenu` has `NEW GAME / LOAD GAME / PLAY ARCTIC ANTICS / QUIT` with no `Options` screen.
  3. **Missing `Bonus Round`, `Rolling Log` Hazard & `Boss Fight`:** Marked *"if time allows"* (`Yellow Light` in GDD / `Homeplay 3`); absent in current build.
  4. **Playable vs. Scenic Divide on `arctic.obj`:** Corridor B (the 2-tower watchtower bridge and river shown in `09_Map_Inspection.mp4` `00:15.00`) is visible non-playable backdrop rather than a reachable path or secret entrance, and `Z < -3.2` / `Z > 99.2` use invisible collider walls (`BUG-06` frustum limits).
  5. **Wumpa Economy Calibration:** `Homeplay 3` p.9 states *"The real [level] will hold enough fruit to earn at least one life"* (`100` Wumpa); current `ArcticAntics.unity` holds `< 35` total even with all Wumpa crates.

---

## 3. Verification Conclusion

- Automated unit/logic tests (`8/8 PASS`) previously tested idealized input vectors and missed real player pain points: **slope velocity breaking `grounded` (`BUG-01`), permanent mid-air wall-chute wedging (`BUG-02`), tight `Z=59.16` doorway & `Z=85.87` overhang snags (`BUG-03`), foreground foliage/cliff camera clipping (`BUG-04`), crate/prop placement blockades (`BUG-05`), `arctic.obj` sky-void holes & `GOAL` bleed-through (`BUG-06`), and Nitro detonation during protection (`BUG-07`).**
- All code and scenes remain unmodified from commit `fac40f5d` so reviewers can verify every recorded video cleanly before a dedicated bug-fix milestone begins.
