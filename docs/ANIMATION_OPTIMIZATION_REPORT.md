# Animation Optimization Report

**Project:** Crash Bandicoot: Arctic Antics (`RunnerProject_UnityUpgrade`)  
**Tooling:** `Assets/Editor/IntegrateV2Animations.cs`

---

## 1. Root Cause of Initial ~330 MiB Footprint

When the V2 Blender animations were initially baked at **60 fps** across every transform track (`m_LocalPosition`, `m_LocalRotation`, `m_LocalScale`) of all bones in `CrashSkylanders.FBX` and `Crab.fbx` (including static facial, finger, and rest-offset tracks), Unity stored dense 60 Hz YAML keyframe arrays in every extracted `.anim` file (~329.31 MiB total, including ~120 MiB for `Crash_Idle_Special.anim` and ~90 MiB for `Crash_Idle.anim`).

---

## 2. Why Remapped `.anim` Clips Are Used Instead of Direct FBX References

Direct sub-asset `AnimationClip` references inside the V2 FBX files do not match the original character prefabs without destructively re-exporting or replacing the original character models:

1. **Hierarchy & Scale Mismatch (`Crash`):** The V2 Blender exports wrap bones under `Armature/Bone_Root/...` with `Armature.localScale = (2.54, 2.54, 2.54)`, whereas the original `Assets/Resources/Art/Crash/CrashSkylanders.FBX` (`Player.prefab`) expects `Bone_Root/...` directly at root `scale = 1.0`.
2. **Hierarchy Prefix (`Crab`):** `Crab_Walk_V2.fbx` and `Crab_Idle_V2.fbx` animate `root/...`, while `CrabEnemy.prefab` mounts `Assets/Resources/Art/Crab/Crab.fbx` under `Visual/SK_CE3631_Crab.ao/root` / `Visual/root`.

`IntegrateV2Animations.ExtractAndRemapClip()` resolves both mismatches deterministically by remapping curve paths and multiplying `m_LocalPosition.*` by `posScale` (`2.54f`), preserving the original skeletons, skin weights, finger movements, and facial animations without altering `CrashSkylanders.FBX` or `Crab.fbx`.

---

## 3. Applied Compression & Keyframe Optimization

`IntegrateV2Animations` applies a two-stage optimization pipeline:

1. **FBX Importer Compression (`ConfigureAnimImporter`):**
   - `animationCompression = ModelImporterAnimationCompression.Optimal`
   - `animationRotationError = 0.05f`, `animationPositionError = 0.0005f`, `animationScaleError = 0.001f`
   - `materialImportMode = ModelImporterMaterialImportMode.None` (reuses original materials cleanly)
2. **Curve Pruning & Ramer–Douglas–Peucker (RDP) Decimation (`OptimizeCurve`):**
   - Drops redundant identity `m_LocalScale` and non-translating child rest `m_LocalPosition` tracks (`range < 1e-5f`).
   - Collapses static non-zero channels (`range < 1e-5f`) to two-key `AnimationCurve.Constant` curves.
   - Applies error-bounded RDP keyframe reduction (`eps = 0.00020f` rotation, `0.00025f` position/scale) preserving endpoints, `EnsureQuaternionContinuity()`, and loop continuity.

---

## 4. Before vs. After Measurements

- **Total `.anim` Size Before Optimization:** `~329.31 MiB` (approx. `330 MiB`, with `Crash_Idle_Special.anim` at `~120 MiB` and `Crash_Idle.anim` at `~90 MiB`)
- **Total `.anim` Size After Optimization:** **`16.27 MiB`** (`~95.1%` reduction)

### Current Verified Clip Inventory (`Assets/Animations/*.anim`)

| Clip Asset | Optimized Size | Sample Rate | Duration | Curves | Keyframes |
|---|---:|---:|---:|---:|---:|
| `Crab_Idle.anim` | `1.116 MiB` | `60 fps` | `1.000 s` | `900` | `3,407` |
| `Crab_Walk.anim` | `1.332 MiB` | `60 fps` | `0.167 s` | `900` | `4,198` |
| `Crash_Death.anim` | `1.754 MiB` | `60 fps` | `0.900 s` | `928` | `5,589` |
| `Crash_Fall.anim` | `1.392 MiB` | `60 fps` | `0.500 s` | `928` | `4,272` |
| `Crash_Idle.anim` | `1.232 MiB` | `60 fps` | `3.000 s` | `928` | `3,593` |
| `Crash_Idle_Special.anim` | `1.877 MiB` | `60 fps` | `4.000 s` | `928` | `6,037` |
| `Crash_Jump.anim` | `1.817 MiB` | `60 fps` | `0.533 s` | `928` | `5,809` |
| `Crash_Land.anim` | `1.312 MiB` | `60 fps` | `0.367 s` | `928` | `3,938` |
| `Crash_Run.anim` | `2.063 MiB` | `60 fps` | `0.400 s` | `928` | `6,781` |
| `Crash_Spin.anim` | `2.376 MiB` | `60 fps` | `0.350 s` | `928` | `7,983` |
| **Total (10 Clips)** | **`16.27 MiB`** | `60 fps` | — | — | **`51,607`** |

---

## 5. Quality & Play Mode Integrity

- Generic `Animator` rig (`NoAvatar`) and exact bone curve paths on `Player.prefab` (`CrashAnimator.controller`) and `CrabEnemy.prefab` (`CrabAnimator.controller`) remain preserved.
- Play Mode bone-motion and gameplay verification is executed in Milestone 8 (`PlayModeGameplayVerifier` & `EndToEndWalkthroughVerifier`).
