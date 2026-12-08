# Clash Horizon: how it was made

Short history for anyone picking up the project. Full logs: `REPRISE_PROJET.md` (French, newest first),
`docs/unity/PORT_PLAN.md`, and yoyo's Obsidian notes (`Projets/Clash Horizon`).

## Timeline
- **7 Oct 2026**: the game starts in C++ (Smash-style platform fighter), first menus.
- **10-13 Oct**: Linux and Windows packages; fighters animated with PixelLab clips.
- **20 Oct**: main menu rebuilt from yoyo's own mock (`menu_accueil.png`): the 3 backgrounds, the logo and the 8 icons
  were cut from it; the code draws the slanted buttons and the text.
- **6 Nov**: yoyo's sheets of 10 new fighters approved (`docs/refonte/FICHES.md`) with their PixelLab prompts; Hakuen (01) beta.
- **11 Nov**: art directions "Encre d'horizon" (13.7) then "Épure" (14.2), both from Claude Design mock-ups yoyo approved.
  ChatGPT illustrations dropped ("too AI").
- **12 Nov**: art direction **Prestige** across every screen (14.9), from the approved Claude Design mock-up
  https://claude.ai/artifact/4m5h9zcVRzzmjeLvByeV5h.
- **12-17 Nov**: every effect remade in Blender (15.0 to 16.0); yoyo dropped ParticleFX for Blender.
- **18 Nov**: 16.2 Hakuen test build; KO redone Smash/Brawlhalla style.
- **24 Nov**: Unity port starts (PR 19). 16.3 is the last release of the old game.
- **8 Dec**: Unity has the full menus, Prestige cursors, new VFX and launch bounces.

## Art direction (Prestige)
- Colours: Nuit `#03050F`, Argent `#EEF2FA`, Brume `#A3AECB`, Éclat `#6FE3FF`, plus one colour per player.
- Type: crisp distance-field capitals (condensed and wide faces), Exo 2 Black Italic for the %.
- Shapes: slanted cuts, blade lean, colour floods, brush/choc/cut transitions; logo with CLASH cut on the blade and a star in the O.
- Screens are drawn by code at runtime. Only backgrounds, logo, icons, arena backgrounds and pad pictures are images
  (`unity/Assets/Resources/Sprites`, same files as the old game).

## Sprites
- Fighters come from PixelLab: one base per character and weapon (e.g. `h01_w0`, `h01_w1`), then animated clips;
  hitboxes are set on the sheets. Prompts describe only the body and its motion: no effects, no grey.
- Hakuen's red fold is baked into her PixelLab bases, so removing it means regenerating every clip (needs a PixelLab key on the PC).
- Unity ships only 2 fighters for now: Hakuen (h01) and p02.

## VFX
- yoyo's method: reference GIFs (`Projets/Clash Horizon/Art/VFX`, feel only) -> Claude Design mock-up -> Blender recipe
  (`tools/blender/*.py`, rendered to `fx_*.png` strips) -> frame-by-frame review -> preview sent to yoyo before it goes in.
- Rules: no glowing balls, perfect rings or cones; red lightning for Hakuen; simple white blade trails stuck to the weapon;
  bloom never cut at the edges.

## Menus and UI
- Every menu or UI design is shown as a Claude Design board and needs yoyo's OK before it goes in
  (8 Dec: mouse arrow 2 and gamepad pointer G3, picked from boards).

## Key decisions
- The game is sold: names, looks and effects stay original; references give the feel only.
- Since 25 Nov only the Unity port is worked on. Since 2 Dec work runs in "ponytail full" mode: the smallest complete
  change, small steps, one test run per step, push after each step.
- No new release without yoyo's explicit yes.
- Next: redo the rejected VFX (preview first), air combos, Hakuen redone in PixelLab without the fold.
