# Restoring Local Third-Party Assets

This repository is currently **public**, so supplied third-party game-rip models and textures copyrighted by Vivendi Universal / Traveler's Tales (*Crash Bandicoot: The Wrath of Cortex*) and Activision / Vicarious Visions / Naughty Dog (*Crash Bandicoot N. Sane Trilogy*) are excluded via `.gitignore`.

All project source code (`Assets/Scripts/`, `Assets/Editor/`), scenes (`Assets/Scenes/`), Animator Controllers, compressed `.anim` clips (`Assets/Animations/`), prefabs (`Assets/Prefabs/`), materials, `Packages/`, and `ProjectSettings/` are tracked in full.

## Excluded Paths

1. `Assets/Art/ArcticAntics/` (`arctic.obj` and 36 extracted textures/materials/collider meshes)
2. `Assets/Art/Crates/` (`standard.obj`, `qmark.obj`, `bounce_crate.obj`, `1up.obj`, `akuaku.obj`, `checkpoint.obj`, `tnt.obj`, `nitro.obj`, `protected_crate.obj`, `nitro_detonator.obj`, crate textures)
3. `Assets/Art/AkuAku/` (`AkuAku.dae` and textures)
4. `Assets/Art/Gems/` (`Clear Gem.obj`, `Blue Gem.obj`, `Green Gem.obj`, `Red Gem.obj`, `gems.png`)
5. `Assets/Art/Logo/` (`Logo.obj` and textures)
6. `Assets/Resources/Art/` (`CrashSkylanders.FBX`, `AnimationsV2/*.fbx`, `Crab.fbx`, `WumpaFruitGameplay.FBX`, textures, and `Crash_Spin_Swirl_V2.fbx`)

## How to Restore Locally

1. Copy the supplied original asset folders back into the paths listed above from your local course package / archives (`Aku Aku.zip`, `Arctic Antics.zip`, `Crates.zip`, `Gems.zip`, `Logo.zip`, `resources/`).
2. Open this project in Unity (`6000.6.9f1`) so Unity re-imports textures and meshes.
3. Run the Editor setup menu item (`Crash Runner/Arctic Antics/2. Build Single-Level Project & Capture Screenshots`) in `Assets/Editor/BuildEnvironmentsV3.cs` to regenerate `ArcticWalkableCollider.asset` and oriented submeshes cleanly.

*Alternatively, if the repository owner changes `https://github.com/mo3az-git/game` visibility to **Private** and removes the restricted-asset rules from `.gitignore`, those assets can be committed directly via Git LFS (`.gitattributes` is already configured).*
