# Implementation milestones and acceptance

## M0 — Foundation
- Inspect environment; create or validate new Unity project and pipeline, exact version, packages, Input System, folder structure, Git ignore rules, visible meta files and Force Text serialization. Preserve default project settings where possible.
- Create Assets/_Game/{Scenes,Scripts,Prefabs,Characters,Combat,Enemies,Animations,Environment,Materials,Audio,VFX,UI,Tests,Editor}; third-party assets in separate vendor folders without relocating their internal dependencies unnecessarily.
- Set up Git locally only if appropriate; no remote push or purchase. Check LFS support, quotas and asset rights before enabling binary tracking. Record environment and blockers.
- Acceptance: project opens, compiles without errors, version recorded, clean bootstrap docs; if Unity cannot run, explicitly mark blocked.

## M1 — First playable visual encounter (first agent assignment)
1. Audit available licensed assets and tools. Select coherent humanoid knight, sword mesh, modular stone environment, basic humanoid animations and sound clips. Record each source/license; import compatible materials and validate rig/avatar. If assets unavailable, mark art incomplete and continue technical work using labeled internal-only placeholders.
2. Create GameplayLab, ArtLab and VerticalSlice scenes or equivalent separated workflow. Use editor scripts to construct scene/prefabs repeatably without destructive overwrites. Set up terrain/floor, ruins, lighting, fog, colliders, spawn and camera. Configure URP/HDRP materials as appropriate, no pink shaders.
3. Implement camera-relative third-person movement and orbit camera with collision handling; use Animator and correct animation transitions, bind sword to hand socket, avoid foot sliding where possible.
4. Implement light attack, dodge, simple health and stamina, one enemy with approach/telegraphed attack/recovery and defeat. Minimal HUD and restart. Keep heavy attacks, lock-on and bosses in M2 unless needed for this encounter. Separate input, movement, combat, health, enemy and presentation components. Do not modify the old FPS scripts.
5. Connect real audio, sword trail and hit VFX if assets available; preserve clean fallback behavior when optional references missing. Tune camera and lighting for readable gameplay.
6. Validate scene loading, console, movement, camera, enemy defeat, no duplicate damage in one swing, stamina, dodge, death/restart; test fresh project import if feasible. Capture actual Game view and report performance with hardware/resolution only if measured. Build Windows locally if supported.

### M1 review gate
- Actual playable scene with visible textured knight, visually distinctive non-cube sword, stone courtyard, at least one enemy; no missing scripts, broken materials or visible debug placeholders in presented scene.
- Basic animations (idle, locomotion, attack, dodge, hit/defeat) and audible swing/impact/ambience; missing assets explicitly block art acceptance.
- Movement/combat/restart tested; list tests actually executed and any unavailable verification. Build status and screenshot paths provided if available. Owners review visual quality before further work.

## M2 — After approval
Heavy attack, attack chains, lock-on, improved enemy AI, additional animation/VFX/audio, pause/settings, performance profiling, accessibility and control tuning.

## M3 — After approval
Mini-boss, short level progression, checkpoint/restart, polished UI and release candidate with tested Windows build. Only after scope review.

## Two-week planning target (not guaranteed)
First sessions: M0 and asset audition; then M1 character/camera/combat and art lab in parallel; finish with integration and review. Adjust based on time and real asset availability. No fabricated deadline or completion claims.
