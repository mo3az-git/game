# Crash Bandicoot: Arctic Antics (`RunnerProject_UnityUpgrade`)

A single-level 3D Crash Bandicoot-style platformer built in **Unity 6 (`6000.6.9f1`)** on the original **Arctic Antics (`arctic.obj`)** environment, featuring **V3 / V3 Plus / `07_Integration_Verification` Blender skeletal animations**, **`V3Motion.SpinRibbon` attack trails**, reusable gameplay prefabs, all **seven classic crate types**, and clean C# scripts structured after **Labs 1–6**.

---

## Project Overview

- **Playable Scene Flow:** `MainMenu.unity` → `ArcticAntics.unity`
- **Engine:** Unity `6000.6.9f1` (Standard Built-in Render Pipeline, `Standard` shader, `Rigidbody` physics with **Apply Root Motion = false**)
- **Movement & Feel:** Speed `8.0 m/s`, variable jump height (`jumpForce = 9.5`, short tap vs. held jump), coyote time, no mid-air double jump (`DoubleJump` clips kept optional in `Assets/Animations/Optional/`), standing vs. running Jump (`Crash_Jump_Stand` / `Crash_Jump_Run`), single-source V3 spin attack (`0.35 s`) with standing/running/air variants (`Crash_Spin` / `Crash_Spin_Run` / `Crash_Spin_Air`) + `V3Motion.SpinRibbon` VFX, direction- and speed-matched Crab patrol (`Crab_Walk_26`, `Crab_Walk_Patrol`, `Crab_Walk_Left`, `Crab_Idle`), `Crash_Death_Quick` (`0.883 s` inside `1.0 s` respawn), all 7 crate mechanics, checkpoint respawning, `100 Wumpa = +1 Life`, and Clear Gem award (`19/19` counted crates + `0 Deaths`).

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
- Gameplay elements placed along the true `arctic.obj` canyon (`Z = 0..95 m`): player spawn, `51` loose Wumpa Fruits + `12` Wumpa Crates (`111` total Wumpa achievable so `+1 Life` at `100 Wumpa` is legitimately earnable in one run), all 7 crate types (`19` gem-counted crates + `2` non-gem Nitro crates = `21` total crates), 3 patrolling crabs, checkpoint at the fortress approach (`Z = 56 m`), unobstructed fortress doorway (`doorCenterX = 5.43`), canyon drop-off pit trigger, collectible gem relics, and depth-tested finish `GOAL` crystal (`Z = 94.5 m`).

---

## Controls

- **`W/A/S/D` or Arrow Keys:** Move forward / strafe / backward (`Input.GetAxisRaw`)
- **`Space`:** Jump (hold for full jump height; release early for short hop; coyote time supported; single jump only)
- **`X`, `E`, `J`, or `Left Ctrl` / `Fire1`:** Spin Attack (`0.35 s`, breaks crates & defeats crabs)
- **`P` or `Esc`:** Pause / Resume menu

---

## Scripts & Lab 1–6 Mapping (`Assets/Scripts/` & `Assets/V3Motion/`)

| Script | Responsibility | Lab Concept |
|---|---|---|
| `RunnerPlayerController.cs` | Rigidbody locomotion (`speed=8`), `SphereCast` uphill grounding & wall-wedge projection, variable jump, coyote time, Animator speed sync, Spin attack (`0.35 s`), `MaterialPropertyBlock` protection flash, death states | Labs 3 & 6 |
| `RunnerCrabPatrol.cs` | Ground-snapped sideways crab patrol (`speed=2.6`/`2.8`), endpoint pause, directional `Crab_Walk_26`/`Crab_Walk_Patrol`/`Crab_Walk_Left`/`Crab_Idle` state parameters, stomp & spin defeat | Lab 4 & 6 |
| `CrashCrate.cs` | Single reusable script for all 7 crates (`Basic`, `Wumpa`, `Life`, `AkuAku`, `Checkpoint`, `TNT`, `Nitro`), Rigidbody debris, VFX | Lab 4 |
| `RunnerCoin.cs` | Rotating/bobbing Wumpa Fruit pickup & `+1` life at 100 Wumpa | Lab 4 |
| `RunnerHazard.cs` | Valley pit & hazard trigger (`Pit` falls dynamically without freezing in mid-air) | Lab 4 |
| `RunnerGame.cs` | Singleton game state (`Playing`/`Paused`/`GameOver`/`LevelComplete`), HUD, lives, masks, Gem evaluation, `PlayerPrefs` save, SFX/BGM | Lab 5 |
| `RunnerCameraFollow.cs` | Smooth 3rd-person canyon chase camera with `SphereCast` occlusion pullback | Lab 3 |
| `MainMenuController.cs` | 3D Logo title screen, Main Menu (`New Game`/`Load Game`), single-level Arctic Antics launch & Clear Gem summary | Lab 5 |
| `PromptTrigger.cs` / `RunnerBootstrap.cs` | In-world tutorial prompts & scene bootstrap safety | Labs 4–5 |
| `Assets/V3Motion/SpinRibbon.cs` | Shader-driven V3 Spin VFX ribbon selector synced to `Crash_Spin`, `Crash_Spin_Run`, and `Crash_Spin_Air` | Lab 6 / VFX |

Editor automation scripts live strictly in `Assets/Editor/` (`BuildEnvironmentsV3.cs`, `IntegrateV3Animations.cs`, `IntegrateV2Animations.cs`, `Phase1PostFixVerifier.cs`, `PlayModeGameplayVerifier.cs`, `EndToEndWalkthroughVerifier.cs`, `GameplayReviewRecorder.cs`, `BuildCrashProject.cs`).

---

## Animation Optimization (`Assets/Animations/`)

V3 / V3 Plus / `07_Integration_Verification` Blender animations were remapped to `CrashSkylanders.FBX` (`Bone_Root`) and `Crab.fbx` (`Visual/root`) with `missing = 0` bindings and compressed via static-channel pruning + error-bounded Ramer–Douglas–Peucker decimation (`V2_Backup` preserved locally; V2 FBXs intact under `AnimationsV2/`):

- **All 17 Extracted `.anim` Clips Total:** **`44.76 MiB`** (down from ~`330 MiB` unoptimized YAML curves, with `0` unresolved paths and active bone motion verified on every clip). See [`docs/FINAL_VERIFICATION.md`](docs/FINAL_VERIFICATION.md).

---

## Supplied Asset Inventory

### Used
- **Map:** `arctic.obj` + all 36 `arctic.mtl` PNG textures (`Assets/Art/ArcticAntics/`)
- **Characters & Items:** `CrashSkylanders.FBX`, `Crab.fbx`, `WumpaFruitGameplay.FBX`, `AkuAku.dae`, `Logo.obj` + respective texture maps
- **Animations & VFX:** Approved V3 Suite clips (`Crash_Idle`, `Crash_Idle_Special`, `Crash_Run`, `Crash_Fall`, `Crash_Land`, `Crab_Idle`), V3 Plus (`Crash_Jump_Stand`, `Crash_Jump_Run`, `Crash_Spin`, `Crash_Spin_Run`, `Crash_Spin_Air`, `V3Motion.unitypackage` `SpinSwirlVFX`), `07_Integration_Verification` (`Crash_Death_Quick`, `Crab_Walk_26`, `Crab_Walk_Patrol`, `Crab_Walk_Left`), V2 baseline preserved (`AnimationsV2/`), `Crate_Debris_V2.fbx`
- **Crates & Gems:** `standard.obj`, `qmark.obj`, `1up.obj`, `akuaku.obj`, `checkpoint.obj`, `tnt.obj` (+ `tnt_countdown_1..3.png`), `nitro.obj`, `protected_crate.obj`, `t0023_0.png`, `Clear Gem.obj`, `Blue Gem.obj`, `Green Gem.obj`, `Red Gem.obj`, `gems.png`

### Unused / Superseded / Optional
- **Optional (Not Enabled in Gameplay):** `Crash_DoubleJump`, `Crash_DoubleJump_Run` (`Assets/Animations/Optional/`)
- **Alternate Export Formats:** `CrashSkylanders.obj/.DAE`, `CrashSkylanders_TPose.fbx`, `Crab.dae/.obj`, `WumpaFruitCutscene.*`, `WumpaFruitGameplay.obj/.DAE`
- **Unused Props / Variants:** `bounce_crate.obj`, `nitro_detonator.obj`, `Gray Gem.obj`, `Purple Gem.obj`, `Yellow Gem.obj`
- **Superseded V1/V2 Clips & Legacy Texture:** `animations/V1/*.fbx`, `Crash_Death.fbx` (1.6 s replaced by `Crash_Death_Quick`), `Crate_Break.fbx`, `Crate_Break_V2.fbx`, legacy `JungleTempleStone.png`

### Incompatible (Native Unity)
- `SM_GP_Wumpa.glb` & `MI_GP_Wumpa.json` (glTF/Unreal material format not imported by Unity built-in pipeline without external packages; replaced by `WumpaFruitGameplay.FBX`).

---

## Verification & Standalone Build Summary (Unity 6 `6000.6.9f1`)

- **Play Mode Suite (`PlayModeGameplayVerifier.VerifyLogicOnly` / `RunAndQuit`):** **8 / 8 PASS (`Failures = 0`, `ExitCode = 0`)** covering Idle/IdleSpecial, Run (`8.03–8.08 m/s`), Jump/Fall/Land, V3 Spin + `SpinRibbon` VFX (`0.33–0.35 s`), all 7 crate types + debris cleanup (`19` counted, Nitro excluded), V3 directional Crab patrol/pause/stomp/spin, `Crash_Death_Quick` + Pit death (`-25.29 m`) + Checkpoint respawn, and live `MainMenu -> NewGame -> ArcticAntics` flow.
- **Genuine OS-Keyboard Full Clear (`Phase1PostFixVerifier` via Win32 `SendInput`):** **`RESULT = PASS` (`ExitCode = 0`)** — Title (`Return`) → `New Game` → `Arctic Antics` → **`19/19` crates broken**, **100-Wumpa Extra Life verified (`ExtraLifeFrom100Wumpa = True`, `Lives = 5`)**, **`0` deaths**, **Clear Gem saved (`GemSaved = 1`)**, verified via **`Load Game` (`[CLEAR GEM EARNED]`)**, `0/621` camera occlusion frames (`0/3729` unthrottled).
- **Standalone Windows 64-bit Build (`BuildEnvironmentsV3.BuildStandaloneWindows`):** **Succeeded (`Errors = 0`, `201.45 MB`)** → `Builds/ArcticAntics/ArcticAntics.exe` (excluded from Git via `.gitignore`). See [`docs/FINAL_VERIFICATION.md`](docs/FINAL_VERIFICATION.md).
