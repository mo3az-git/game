# Crash Bandicoot: Arctic Antics (`RunnerProject_UnityUpgrade`)

A single-level 3D Crash Bandicoot-style platformer built in **Unity 6 (`6000.6.9f1`)** on the original **Arctic Antics (`arctic.obj`)** environment, featuring custom **V2 Blender skeletal animations**, reusable gameplay prefabs, all **seven classic crate types**, and simple C# scripts structured after **Labs 1–6**.

---

## Project Overview

- **Playable Scene Flow:** `MainMenu.unity` → `ArcticAntics.unity`
- **Engine:** Unity `6000.6.9f1` (Standard Built-in Render Pipeline, `Standard` shader, `Rigidbody` physics with **Apply Root Motion = false**)
- **Movement & Feel:** Speed `8.0 m/s`, variable jump height (`jumpForce = 9.5`, short tap vs. held jump), coyote time, no mid-air double jump, single-source V2 spin attack (`0.35 s`) with tornado swirl VFX, crab stomp/spin combat, all 7 crate mechanics, checkpoint respawning, and Clear Gem award (`All Counted Crates Broken` + `0 Deaths`).

---

## Repository Contents & Public Redistribution Notice

Because `https://github.com/mo3az-git/game` is currently **public**, copyrighted third-party models and textures (*Crash Bandicoot: The Wrath of Cortex* / *N. Sane Trilogy*) are excluded from Git tracking via `.gitignore` and documented in [`RESTORE_ASSETS.md`](RESTORE_ASSETS.md).

- **Tracked in Git:** All C# scripts (`Assets/Scripts/`, `Assets/Editor/`), scenes (`Assets/Scenes/`), Animator Controllers, optimized `.anim` clips (`Assets/Animations/`), prefabs (`Assets/Prefabs/`, `Assets/Resources/`), materials, documentation (`docs/`, `RESTORE_ASSETS.md`), `Packages/`, and `ProjectSettings/`.
- **Restoring Locally:** See [`RESTORE_ASSETS.md`](RESTORE_ASSETS.md) for exact paths and the one-click Editor rebuild command (`Crash Runner/Arctic Antics/2. Build Single-Level Project & Capture Screenshots`). If repository visibility is changed to **Private**, `.gitattributes` (Git LFS) is already configured.

---

## Scene & Environment (`ArcticAntics.unity`)

Built directly on the original Dolphin-rip `arctic.obj` mesh (`Assets/Art/ArcticAntics/arctic.obj`, `509,026` vertices, `36` materials):

- Preserves original snow canyon, wooden log chutes, cobblestone gorge, fortress gate archway, frozen waterfall overlook, and background watchtower bridge.
- Normalizes Dolphin-rip inverted triangle winding (`+Y` vs `-Y` normals) into oriented visual submeshes and a continuous `+Y` walkable `MeshCollider` (`Assets/Art/ArcticAntics/ArcticWalkableCollider.asset`), plus `Cutout` foliage (`3fd4a39d.png`, `4aa31b5c.png`) and `Fade` alpha ice (`f83a0a5b.png`). See [`docs/ARCTIC_ANTICS_MAP_AUDIT.md`](docs/ARCTIC_ANTICS_MAP_AUDIT.md).
- Gameplay elements placed along the true `arctic.obj` canyon (`Z = 0..95 m`): player spawn, Wumpa Fruit lines/arcs, all 7 crate types (`10` counted crates + `2` non-gem Nitro crates), 3 patrolling crabs, checkpoint at the fortress approach (`Z = 56 m`), canyon drop-off pit trigger, collectible gem relics, and finish `GOAL` crystal (`Z = 94.5 m`).

---

## Controls

- **`W/A/S/D` or Arrow Keys:** Move forward / strafe / backward
- **`Space`:** Jump (hold for full jump height; release early for short hop; coyote time supported; single jump only)
- **`X` or `Left Ctrl` / `Fire1`:** Spin Attack (`0.35 s`, breaks crates & defeats crabs)
- **`P` or `Esc`:** Pause / Resume menu

---

## Scripts & Lab 1–6 Mapping (`Assets/Scripts/`)

| Script | Responsibility | Lab Concept |
|---|---|---|
| `RunnerPlayerController.cs` | Rigidbody locomotion (`speed=8`), variable jump, coyote time, Animator speed sync, Spin attack & VFX, death states | Labs 3 & 6 |
| `RunnerCrabPatrol.cs` | Sideways crab patrol (`speed=2.6`), endpoint pause, `Crab_Walk`/`Crab_Idle` switching, stomp & spin defeat | Lab 4 & 6 |
| `CrashCrate.cs` | Single reusable script for all 7 crates (`Basic`, `Wumpa`, `Life`, `AkuAku`, `Checkpoint`, `TNT`, `Nitro`), Rigidbody debris, VFX | Lab 4 |
| `RunnerCoin.cs` | Rotating/bobbing Wumpa Fruit pickup & `+1` life at 100 Wumpa | Lab 4 |
| `RunnerHazard.cs` | Valley pit & hazard trigger (`Pit` falls dynamically without freezing in mid-air) | Lab 4 |
| `RunnerGame.cs` | Singleton game state (`Playing`/`Paused`/`GameOver`/`LevelComplete`), HUD, lives, masks, Gem evaluation, `PlayerPrefs` save, SFX/BGM | Lab 5 |
| `RunnerCameraFollow.cs` | Smooth 3rd-person chase camera framing the canyon trail | Lab 3 |
| `MainMenuController.cs` | 3D Logo title screen, Main Menu (`New Game`/`Load Game`), single-level Arctic Antics launch & Clear Gem summary | Lab 5 |
| `PromptTrigger.cs` / `RunnerBootstrap.cs` | In-world tutorial prompts & scene bootstrap safety | Labs 4–5 |

Editor automation scripts live strictly in `Assets/Editor/` (`BuildEnvironmentsV3.cs`, `IntegrateV2Animations.cs`, `PlayModeGameplayVerifier.cs`, `EndToEndWalkthroughVerifier.cs`, `BuildCrashProject.cs`).

---

## Animation Optimization (`Assets/Animations/`)

V2 Blender animations were remapped from `Armature` (`scale = 2.54`) to the original `CrashSkylanders.FBX` (`Bone_Root`) and `Crab.fbx` (`Visual/root`) skeletons and compressed with static-channel pruning + error-bounded Ramer–Douglas–Peucker decimation:

- **Before:** `~329.31 MiB` (dense 60 Hz baked YAML curves; `Crash_Idle_Special ~120 MiB`, `Crash_Idle ~90 MiB`)
- **After:** **`16.27 MiB`** across all 10 clips (`95.1%` reduction) with zero bone binding loss. See [`docs/ANIMATION_OPTIMIZATION_REPORT.md`](docs/ANIMATION_OPTIMIZATION_REPORT.md).

---

## Supplied Asset Inventory

### Used
- **Map:** `arctic.obj` + all 36 `arctic.mtl` PNG textures (`Assets/Art/ArcticAntics/`)
- **Characters & Items:** `CrashSkylanders.FBX`, `Crab.fbx`, `WumpaFruitGameplay.FBX`, `AkuAku.dae`, `Logo.obj` + respective texture maps
- **Animations & VFX:** All 10 V2 animation FBXs (`Crash_*_V2.fbx`, `Crab_*_V2.fbx`), `Crash_Spin_Swirl_V2.fbx`, `Crate_Debris_V2.fbx`
- **Crates & Gems:** `standard.obj`, `qmark.obj`, `1up.obj`, `akuaku.obj`, `checkpoint.obj`, `tnt.obj` (+ `tnt_countdown_1.png`), `nitro.obj`, `protected_crate.obj`, `t0023_0.png`, `Clear Gem.obj`, `Blue Gem.obj`, `Green Gem.obj`, `Red Gem.obj`, `gems.png`

### Unused / Superseded
- **Alternate Export Formats:** `CrashSkylanders.obj/.DAE`, `CrashSkylanders_TPose.fbx`, `Crab.dae/.obj`, `WumpaFruitCutscene.*`, `WumpaFruitGameplay.obj/.DAE`
- **Unused Props / Variants:** `bounce_crate.obj`, `nitro_detonator.obj`, `Gray Gem.obj`, `Purple Gem.obj`, `Yellow Gem.obj`
- **Superseded V1 Clips & Legacy Texture:** `animations/V1/*.fbx`, `Crate_Break.fbx`, `Crate_Break_V2.fbx`, legacy `JungleTempleStone.png`

### Incompatible (Native Unity)
- `SM_GP_Wumpa.glb` & `MI_GP_Wumpa.json` (glTF/Unreal material format not imported by Unity built-in pipeline without external packages; replaced by `WumpaFruitGameplay.FBX`).

---

## Verification Summary (Unity 6 `6000.6.9f1`)

- **Play Mode Suite (`PlayModeGameplayVerifier.VerifyLogicOnly`):** **8 / 8 PASS (`Failures = 0`, `ExitCode = 0`)** covering Idle/IdleSpecial bone motion, 4-direction Run (`8.11 m/s`) & Animator speed sync, Short/Full Jump (`2.41 m` vs `4.17 m`), Spin Attack + VFX (`0.35 s`), all 7 crate types + debris cleanup (`10` gem-counted, Nitro excluded), Crab patrol/pause/stomp/spin, Enemy & Pit deaths + checkpoint respawn, and `PlayerPrefs` save/Gem logic.
- **Full Walkthrough (`EndToEndWalkthroughVerifier.RunWithVideoRecording`):** **`Level1_PASS (time = 18.7 s, lives = 5, wumpa = 18, crates = 8/10, frames = 374, ExitCode = 0)`** on `ArcticAntics.unity` with natural input from start to `LEVEL COMPLETE!`.
- **Scene Validation (`PlayModeGameplayVerifier.VerifyAllScenes`):** **`ExitCode = 0`** (`MainMenu` & `ArcticAntics`, `0` errors/warnings).
