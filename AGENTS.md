# Agent contract — Ashes of the Forgotten (working title)

Read README.md, Docs/GDD.md and Docs/IMPLEMENTATION.md before editing. This is a two-person Unity PC game project. The owner has software development experience but is new to Unity. Work autonomously within the approved local scope; explain editor actions in beginner-friendly Persian when reporting to the owners.

## First action
Inspect the working directory, Unity installations, `ProjectSettings/ProjectVersion.txt`, packages, render pipeline, Git status and available assets/tools. Never assume Unity MCP, Blender, internet access, paid assets or an installed CLI. Preserve existing user files and uncommitted changes. If no Unity project exists, create a new 3D HDRP project in this directory using an installed compatible editor and official template if available; if unavailable, give exact Unity Hub steps. Do not overwrite another project or silently switch render pipeline. Use the same exact editor version for both developers. The previous FPS prototype is not the base.

## Non-negotiable requirements
- Deliver a playable third-person dark fantasy vertical slice, not a cube-only demo. Final visible hero, sword, enemy and environment must be proper textured 3D assets. Invisible collision primitives and temporary development-only geometry are permitted; label and track them. Never claim visual completion when placeholders remain.
- Use only assets with verified rights for this project and distribution to both team members. No ripped assets, copyrighted game sound extraction, paid purchases, subscription activation or external uploads without explicit approval. Track source URL, author, license, attribution, local path, redistribution restrictions and import status in Docs/ASSETS.md. Asset Store licenses may restrict raw asset redistribution: verify team entitlements before committing.
- Prefer freely licensed or self-created assets. If suitable assets cannot be obtained, create a clearly labeled fallback using permitted tools (e.g. Blender if installed) or report missing assets and exact import steps. A generated image is not a mesh, rig, animation or audio clip.
- Use C#, Input System, modular runtime code, serialized configuration, clear namespaces, prefabs and ScriptableObjects when useful. Keep dependencies minimal and pin compatible package versions. Do not blindly edit YAML; use Unity Editor APIs for scenes/prefabs, and validate their references.
- Keep design original; use Soulslike as genre inspiration, not copied IP. No real game assets without permission.
- Never delete user work, force push, commit secrets, purchase anything, or push to remote without approval. Use a feature branch if Git is initialized. No direct changes to main. Track .meta files. Keep Library, Temp, Logs, builds and caches out of Git.
- Prefer separate scenes/prefabs for collaborators. Inspect Git LFS availability and quota before adding large binaries; do not incur costs without approval.
- Run available compilation, EditMode/PlayMode tests and local Windows build where possible. Inspect console and capture actual gameplay screenshots if tooling permits; never claim a test ran unless it did. Do not treat generated screenshots as gameplay evidence.
- Update CHANGELOG.md, VERSION and Docs/STATUS.md for completed changes; document failures, unverified tests, blockers, asset gaps and next steps. Use semantic versioning; do not bump version on a no-op. Report changed files and commands.

## Execution order
Implement milestone M0 then M1 in Docs/IMPLEMENTATION.md. Do not add bosses, open world, multiplayer or inventory before M1 acceptance. If a dependency blocks you, complete independent tasks and report exact remediation. Stop at the M1 review gate; do not extend scope without owner approval.
