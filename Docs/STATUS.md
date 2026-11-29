# Status

- Version: 0.1.0 — M0 complete; M1 implemented and verified by automated checks; **awaiting owner review (M1 gate)**.
- M0: **Complete.** Offline HDRP project, Input System embedded, Git baseline, folder structure. See CHANGELOG 0.1.0.
- M1: **Implemented on `feature/m0-m1-foundation`.** Playable encounter content generated via editor scripts.
- Unity editor/pipeline/tool availability:
  - Unity **6000.6.11f1** (34837772f4f8) at `D:/unity/6000.6.11f1/Editor/Unity.exe` — only editor installed.
  - **HDRP 17.6.0** bundled in the editor and resolved fully offline; UPM registry never reachable.
  - Input System **1.20.1** embedded locally (same-editor cache); activeInputHandler = 2 (both backends).
  - Blender: **not installed** — .blend-only assets cannot be imported (2 OGA packs skipped, recorded).
  - Git 2.51.2 + Git LFS 3.7.1 available; **local repo only, no remote, no pushes**.
- Network (measured): GitHub/jsDelivr/GitLab/Unity registry/Mixamo unreachable; polyhaven.com,
  opengameart.org, huggingface.co reachable → all assets sourced from the reachable CC0/CC-BY set.
- Assets/licenses: recorded in Docs/ASSETS.md and Assets/_Vendors/SOURCES.md. Wind loop is CC-BY
  (attribution required before any public release) — flagged.
- Verification performed (agent-run, real):
  - Batch compile: **no compiler errors** (final run).
  - EditMode tests: **5/5 passed** (`agent_logs/test_results.xml`, run 2026-11-29 14:2x):
    Health_TakeDamage, Health_Death_FiresDiedOnce, Stamina_TrySpend ×2, MeleeWeapon_OneHitPerSwing.
  - Windows x64 build: **Succeeded**, `D:/DarkFantasy_Starter/builds/AshesOfTheForgotten.exe`
    (≈170 MB incl. Data folder; summary reported 6 non-blocking "errors" = licensing/connect noise,
    zero shader or script errors in log).
  - Screenshots (real HDRP renders via camera→RenderTexture): `D:/DarkFantasy_Starter/docs_screenshots/`
    — gameplay_lab_overview / gameplay_lab_ruins / gameplay_lab_enemy (textured courtyard, walls,
    pillars, goblin, torch, fog, HDRI sky visible). Caveat: overview camera sits close to the north
    wall; in-editor review shows the full framing better.
- Known gaps (honest):
  - **No Run/Dodge clips** in the CC0 pack's basic set → sprint uses Walk clip; dodge is a mechanic
    without animation. Blocking asset for art acceptance per M1 gate; needs another CC0 animation pack
    (e.g. Quaternius Universal Animation Library — site unreachable this session) or Blender+Mixamo path.
  - Characters are flat-shaded vendor models with recolored materials (no dedicated armor texture).
  - Greatsword is a rescaled KayKit sword with cursed dark-metal + emissive treatment, not a sculpted mesh.
  - Some wall inner faces remained flat-colored when a piece has multiple submeshes sharing one stone
    material pass; visible as smooth grey-blue bricks in screenshots — cosmetic, listed for M2 polish.
  - Unity batchmode occasionally hangs at exit on this machine (LicensingClient) — agent-side
    workaround: monitored runs + process termination after completion markers.
- NOT yet verified (needs the owners): gameplay feel, visual quality sign-off, audio balance, framing.
- Next: owner review per Docs/REVIEW_CHECKLIST.md; then M2 only after gate approval.
