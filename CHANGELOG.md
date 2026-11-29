# Changelog

All notable changes to this project. Semantic versioning; no bump on no-op.

## 0.1.0 — 2026-11-29 (M0 complete, M1 implemented on feature branch)

### M0 — Foundation (complete)
- Created the Unity project **in this directory** (Unity 6000.6.11f1, revision 34837772f4f8) fully offline:
  HDRP 17.6.0 + ShaderGraph + VFX Graph resolved from the editor's bundled packages
  (`packages.unity.com` unreachable on this network — recorded as environment fact).
- Input System 1.20.1 embedded from the previous prototype's local package cache (same editor version);
  `activeInputHandler = 2` (both backends active; game code uses the Input System exclusively).
- Color space set to Linear; Force Text serialization (default) verified; visible .meta files.
- HDRP asset created programmatically and assigned to GraphicsSettings + all 6 quality levels
  (`Assets/Settings/HDRPAsset.asset`). HDRP default resources generated on first launch.
- `_Game` folder structure created per IMPLEMENTATION.md; `_Vendors` for third-party assets.
- Git initialized locally: baseline commit on `main`, development on `feature/m0-m1-foundation`.
  **No remote, no push, no LFS binaries yet** (embedded Input System package committed as plain files —
  27 MB, acceptable locally; revisit LFS before any remote is added).
- Environment audit recorded in Docs/STATUS.md (network restrictions, tools, blockers).

### M1 — First playable visual encounter (implemented; review pending)
- **Assets** (all CC0 unless noted; details in Docs/ASSETS.md):
  - Player: Quaternius `Knight_Male.fbx` — skinned humanoid, 12 embedded animation takes.
  - Enemy: Quaternius `Goblin_Male.fbx` — same pack.
  - Environment: KayKit Dungeon Pack walls/broken walls/pillars/props/torches/stairs (~33 meshes).
  - Textures: Poly Haven mossy_cobblestone / castle_brick_broken_06 / mossy_stone_wall (2k PBR sets).
  - Sky: Poly Haven `misty_dawn` HDRI (imported as equirectangular cubemap).
  - Audio: sword swings/clashes (StarNinjas), stone footsteps (Fantozzi), enemy cues + armor (poetic),
    dungeon ambience + wind loops. Wind loop is **CC-BY — attribution required** (flagged in ASSETS.md).
  - Blocked assets (Blender missing): "Animated Knight" (Sara) and "Long Sword – Knights Trust" (.blend only).
- **Generated content** (deterministic editor scripts, menu `Game/M1/1..6`):
  - HDRP material library incl. mask maps composed from ARM textures (`MaterialLibraryBuilder`).
  - Player/Enemy AnimatorControllers from embedded clips (`AnimatorControllerBuilder`).
  - Player, Enemy, Torch prefabs (`PrefabBuilder`) — embedded Built-in materials converted to HDRP/Lit
    automatically so nothing renders pink.
  - `GameplayLab`, `ArtLab`, `VerticalSlice` scenes + HUD + NavMesh bake (`SceneBuilder`).
- **Runtime code** (`Assets/_Game/Scripts`, namespaces `Game.*`):
  - Input: code-defined Input System actions (WASD/mouse; Shift sprint, Space dodge, LMB attack, Esc pause).
  - Camera-relative movement + sprint + dodge roll (CharacterController), stamina pool.
  - Orbit camera with collision-aware distance, pitch clamp.
  - Light attack with timed hit window; **one-hit-per-swing enforced by per-swing hit set**.
  - Enemy AI: idle → chase → telegraphed windup → strike → recovery; hit-interrupts-windup; defeat.
  - Health/death events, minimal HUD (health/stamina bars, death text), respawn on R, pause on Esc.
  - Torch flicker, footstep cadence audio, ambience loops, sword trail, hit sparks (impact VFX prefab).
- **Tests**: EditMode suite `M1CoreTests` (health/stamina/one-hit-per-swing). Results: see STATUS.md.
- **Windows build**: `BuildRunner.BuildWindowsPlayer` → `D:/DarkFantasy_Starter/builds/AshesOfTheForgotten.exe`.

### Known gaps / honest notes
- Character visuals are flat-shaded vendor models recolored (no dedicated armor texture maps).
- The greatsword is a rescaled KayKit sword with a cursed dark-metal + emissive material —
  a true sculpted greatsword mesh remains an art gap (needs Blender or another mesh source).
- Enemy uses the goblin rig; "cursed guardian" art identity (corrupted knight) is a later art pass.
- Screenshot capture + build results will be appended after the corresponding runs finish.
