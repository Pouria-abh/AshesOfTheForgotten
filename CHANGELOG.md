# 0.1.4 — Atmosphere & character tone pass (pending Unity validation)
- Added a safe one-click editor action `Game > Art Pass > Apply 0.1.4 Atmosphere + Character Polish`. It only edits the currently open scene, does not rebuild maps, and stores its own HDRP volume profile under `Assets/_Game/VisualPass014/`.
- Atmosphere pass: colder directional light, denser low fog, ACES tonemapping, lower saturation, stronger contrast, subtle vignette and restrained bloom to move the scene away from the bright prototype look.
- Character tone pass: new `CharacterVisualTuner` component darkens and desaturates the existing placeholder player, enemy and weapon materials using property blocks, suppresses emissive toy-like highlights and pushes armor / cloth / skin toward a more mature dark-fantasy palette without overwriting vendor assets.
- Torch lights are warmed and given live flicker if missing. Third-person camera defaults are nudged toward a slightly more cinematic framing.
- No new external assets, no scene deletion and no direct prefab rebuild. Unity compile, visual result and play mode must be validated locally. See Docs/M1.1.4_REVIEW.md.

# 0.1.3 — Blade Fit & Combat Foundation (pending Unity validation)
- Correct legacy sword at runtime: use Fist.R, normalize actual mesh length to 0.88 m after skeletal scaling, narrow width/depth, align the grip, suppress emissive and idle trail, recover missing weapon reference. Existing scenes are untouched. Future prefab builder uses same fix.
- Introduce three configurable combat profiles, timed light chains (up to 3), heavy attack, frontal guard (80% mitigation when stamina allows), timed dodge invulnerability, target lock and HUD. All currently share the existing placeholder model and attack animation unless authored variants are assigned.
- Directional and obstruction checks on melee, no duplicate damage, improved death and respawn reset. Correct enemy MoveSpeed animator parameter and player 1D locomotion blend. Existing clips remain; no new boss or custom animation assets.
- Include previous CS9194 C# 9 hotfix for the pause menu. No project settings, scenes, packages, third-party assets or remote changes.
- Four new EditMode test cases; source/asset references and archive checked offline. Unity compiler, Test Runner, actual pose and gameplay must be verified locally. See Docs/M1.1.3_REVIEW.md.

# 0.1.2 — Ruined Sanctuary / gameplay maintenance (pending Unity validation)
- Added explicit one-time scene generator `Game > Art Pass > Create 0.1.2 Ruined Sanctuary`. It copies the current ArtPass scene (fallback VerticalSlice), preserves original scenes and creates separate materials/profile/mesh assets. Adds six procedural pointed masonry arches as a backdrop, boundary rubble, torch particles and impact spark prefab; uses existing licensed assets only. Configures lighting, fog and build scene ordering on successful save. No new character, weapon mesh, fire audio or run/dodge clips; M1 art gate stays open.
- Added pause menu with monitor switching in standalone, resolution, screen mode, master volume, VSync, FPS cap/counter and restart. Saved display by name; identical display names may require re-selection. Unity Editor cannot test monitor moves.
- Fixed melee dedup per Health instead of Collider; enemy strikes once per windup and only damage the player. Cancel pending attack on death/reset, block input while paused, avoid moving after death. Runtime HUD binding and sprite-backed fill bars repaired.
- Replaced ineffective MeleeWeapon test (previous test ended Assert.Pass without asserting damage) with actual damage assertions and cleanup.
- Validation: archive/diff and C# static syntax checks if available; Unity compilation, rendering, actual tests, Windows build and monitor switching must be verified locally. See Docs/M1.1.2_REVIEW.md. No remote changes.

# 0.1.1 — Art pass foundation (pending Unity validation)

- Added explicit Game/Art Pass editor action for isolated HDRP profile, stone material instances and startup scene registration.
- Fixed missing VolumeProfile sub-asset persistence in M1 builder.
- Added scroll zoom, reduced legacy camera sensitivity, initialized behind player, and made obstruction retraction immediate.
- No new third-party assets or gameplay systems. Unity compile, render, build and playtests pending.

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
