# Game design document — v0 draft

## Vision
An original dark fantasy third-person single-player PC action game: an exiled knight wakes beneath a ruined sanctuary and confronts a curse that has silenced its guardians. Mood: melancholy, ancient stone, cold blue-grey fog and warm amber torchlight. A readable silhouette, weighty combat and atmospheric sound matter more than map size. Working title and story are proposals, not final decisions.

## Vertical slice target
One small ruined chapel courtyard and connecting corridor; one playable armored knight; one distinctive two-handed cursed greatsword; one enemy archetype; later one mini-boss. Aim for 5–10 minutes of polished gameplay after integration, not an open world. No multiplayer, crafting, skill tree, procedural world, monetization or large inventory in first slice.

## Art direction
Hero: humanoid rig, worn dark armor, cloth accents, readable silhouette. Sword: sculpted guard, tapered textured blade, worn dark metal with restrained emissive runes; actual mesh, UVs and PBR material, correctly attached to hand. Avoid visible placeholder cubes. Environment: modular stone arches, broken masonry, moss, debris, torches, atmospheric fog, directional lighting, contact shadows. Avoid excessive darkness hiding gameplay. Target HDRP on capable desktop PCs; profile before declaring performance.

## Gameplay
Third-person orbit camera, camera-relative movement, sprint, dodge, lock-on, light attack chain, heavy attack, stamina and health. Later guard/parry if justified by chosen weapon. Readable enemy windup, recovery and hit reaction. Use animation timing to drive hit windows; prevent duplicate hits within a swing. Player death and restart; enemy defeat; minimal HUD. Input: WASD, mouse, Shift sprint, Space dodge, LMB light, RMB heavy, Q lock-on, Esc pause; remapping later. Tune values via playtests rather than hardcode design claims.

## Audio and effects
Footsteps, sword swing, impact, armor movement, enemy cue, ambient wind, restrained music. Spatial world audio, separate music/SFX volume, no ripped sounds. Sword trail, sparks, subtle camera feedback, readable hit effects. Actual licensed clips and rigged animations required for visual/audio completion. Record missing assets, don't simulate completion with empty references.

## Quality goal
A cohesive short scene with believable character, distinctive sword and readable combat; reference mood only, not direct reproduction of existing games. Start by getting one visually representative playable encounter rather than a feature-rich greybox.
