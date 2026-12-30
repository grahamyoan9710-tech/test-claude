# Batch 4, key poses r2 (waiting for review, no in-betweens yet)

- `keys/`: the 13 finished poses with the katana, 400x460, floor on row 360. `src/`: the same bodies without the katana, 256x256, for the in-betweens. uair k1 is a blank drawing, so it has no file.
- The katana is in her right hand in every pose. r2 redrew usmash 1-2, uair 2, dair 1-2 and dsmash 0-1; the other six are unchanged from r1.
- Picks: usmash b h k, uair a - h, dair a i k, dsmash k k, fsmash b c a. Settings are in `work/mkb4.py`; `work/pub4.py` checks and saves the poses and builds the sheet.
- The `_k` folders are not PixelLab seeds: `work/clean_arms.py` makes them from usmash2_j, dsmash1_i, dsmash0_j and dair2_h by erasing a leftover second right arm behind her back.
- The dive (dair 2) is no longer lifted: the blade points down-forward at 45 degrees and its tip stays above her soles.
- dsmash 0: the hand is about 28 px above the floor, so the blade slopes down 11 degrees and only its tip is near the floor row.
