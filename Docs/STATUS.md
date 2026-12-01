# 0.1.2 — Code patch prepared, awaiting local validation

- 0.1.1 patch was installed by owner; actual execution of its editor action and generated scene content not independently available. 0.1.2 can create from either existing ArtPass state.
- Environment extension, visual effects, settings and bug fixes implemented in source. Run `Game > Art Pass > Create 0.1.2 Ruined Sanctuary` after compilation. The new scene and its generated assets are not in the ZIP: Unity creates them on the owner's machine. Do not rerun M1 scene generators or overwrite the old ArtPass.
- M1 art acceptance remains open: existing low-poly character, enemy and weapons, incomplete run/dodge animation, stylized architecture, and no new licensed fire loop. No claim of realistic final art.
- No Unity executable available in patch environment. Compilation, EditMode tests, playtest, rendering and Windows build pending. Review via Docs/M1.1.2_REVIEW.md. No GitHub changes made.

# 0.1.1 — Pending local validation

Art pass patch prepared from supplied ZIP. Run Game > Art Pass > Apply 0.1.1 Atmosphere and Materials after import. Generated assets and scene changes require committing after review. GitHub upload of 0.1.0 and Blender availability were reported by owner. No new remote action. M1 visual gate remains open. Historical M1 status below.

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
