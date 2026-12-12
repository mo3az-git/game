# Original Map Audit — Arctic Antics (`arctic.obj`)

Inspected directly in **Blender 5.4.0 Alpha** (`scratch/inspect_arctic_full.py`) and **Unity 6000.6.9f1** (`BuildEnvironmentsV3.InspectArcticMeshInUnity()`):

## 1. Geometry & Topology
- **Source file:** `Assets/Art/ArcticAntics/arctic.obj` (`39.59 MiB`, Dolphin frame rip from *Crash Bandicoot: The Wrath of Cortex*).
- **Mesh complexity:** Single OBJ object (`frame_20.08.2023_17.46.001`) split across **36 materials** in Unity, totaling **509,026 vertices** and **178,728 polygons** (`~164,744` disconnected mesh triangles/islands).
- **Raw Unity-imported local bounds:**
  - `X`: `[-56.91 .. 84.78]`
  - `Y` (vertical): `[-1.46 .. 19.44]`
  - `Z`: `[-81.72 .. 61.56]`
- **Detected Dolphin-rip topology artifacts:**
  1. **Inverted Triangle Winding:** Nearly half of all faces have downward (`-Y`) winding normals (`+Y = 44,272`, `-Y = 48,466` faces across walkable terrain). In particular, the main snow canyon road material `material_8.001` has `545 +Y` vs `587 -Y` (and even fewer upward-facing Unity tris `423 +Y` vs `5,162 -Y` in corridor segments), causing Unity's single-sided `Standard` shader and default `MeshCollider` to hide/drop the player through the floor unless normalized.
  2. **Frustum Rip Boundaries:** Because `arctic.obj` is a single camera-frustum rip, perimeter areas outside the main corridors cut off cleanly into open void (`Z > 96` in aligned canyon world space).
  3. **Alpha-Cutout & High Specular Materials:** Pine card and watchtower flag textures (`3fd4a39d.png`, `4aa31b5c.png`) require `Standard` Cutout rendering (`_Cutoff = 0.42–0.45`) rather than opaque shading, and `arctic.mtl`'s uniform `Ks = 0.9` creates wet-plastic glare unless `_Glossiness` is reduced (`~0.14`).

## 2. Pathways, Structures & Playable Selection
- **Corridor A (Selected Main Route — Left Snow Canyon -> Cobblestone Gorge):**
  - Flows continuously for ~`96 m` at `1.95x` map scale (`-13.7°` Y-rotation aligns tangent cleanly along `+Z`):
    - Opening snow canyon (`Z = 0..38 m`) framed by snow-covered pines and wooden log chutes (`material_29.001`).
    - Cobblestone S-bend (`Z = 38..56 m`) beside an open canyon cliff drop-off (`Z = 48..54 m`).
    - Stone fortress wall & archway (`Z = 58..64 m`, scaled `1.95x` to allow ~`2.0 m` character & eye-level chase camera clearance).
    - Frozen waterfall ledge & cobblestone overlook (`Z = 64..95 m`) overlooking the turquoise arctic pool and the red-flagged stone tower.
- **Corridor B (Alternate Scenic Structure — Right River & 2-Tower Watchtower Bridge):**
  - Contains 3 ice-floe stepping stones over dark water leading to a 2-tower wooden/stone red-flag bridge (`arctic_blender_bridge_end.png`) and snow igloo (`~40 m` span, `90°` turn), left visible as contiguous environment scenery while Corridor A serves as the continuous `+Z` chase-camera run.

## 3. Collision & Minimum Repair Strategy
- Preserve `arctic.obj` untouched on disk.
- Normalize submesh winding into oriented visual meshes (`Assets/Art/ArcticAntics/OrientedMeshes/*.asset`) keeping all original UVs and all 36 `arctic.mtl` textures.
- Extract `+Y`-oriented floor collision (`Assets/Art/ArcticAntics/ArcticWalkableCollider.asset`) + double-sided wall faces directly from `arctic.obj`, with an invisible rear boundary collider at `Z = -3` and a valley pit trigger (`y = -3.6`) beneath drop-offs—eliminating all visible primitive floor cubes and unrelated tropical bridges.
