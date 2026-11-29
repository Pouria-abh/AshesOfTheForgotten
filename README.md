# Ashes of the Forgotten
Working title | Dark Fantasy / Third-person action | Windows PC | 2 developers

This is a bootstrap specification pack, not a finished Unity project. Put its contents in a NEW empty project root (or merge carefully into a newly created HDRP Unity project), then give your coding agent the absolute path and the prompt in START_AGENT.txt. Do not put it into the existing FPS test project.

## Start here
1. Both developers install the same exact Unity editor version and Windows build support as needed. Check the installed version, do not guess it. HDRP is the preferred pipeline for desktop visual quality; if unavailable or a teammate cannot run it, discuss URP before project creation.
2. Agent reads AGENTS.md, Docs/GDD.md and Docs/IMPLEMENTATION.md and implements M0/M1.
3. Review gameplay, visuals and tests together. Only then approve further development.
4. Create a private GitHub repository, verify asset licenses, add both developers, and push only after review. Never commit Library or raw assets without appropriate rights.

## Collaboration
Use main as stable integration, short-lived feature/* branches, PR review by the other person. Person A: gameplay, architecture and tests. Person B: art, level, animation and audio. Share prefab interfaces; avoid concurrent edits to one scene. Use separate GameplayLab and ArtLab scenes and integrate in VerticalSlice.

## Status
See Docs/STATUS.md. Initial version 0.0.0 represents specifications only.
