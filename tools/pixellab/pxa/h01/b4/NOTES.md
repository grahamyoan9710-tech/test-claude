# Batch 4 (r4): the 5 full clips

r4 only redraws drawing 2 of w0_dair: the wind-up blade now points up (84 degrees), hands above the forehead. The other four clips are r3.

`clips/<move>/f_XX.png`: 400x460, floor on row 360, right hand on the katana in every drawing, no effects. `clips/ticks.json` holds the length of each drawing in game ticks (60 per second). Ticks count from 0 at the start of the clip. Drawing indexes are the XX of the file name.

## w0_usmash, 34 ticks, 12 drawings

Lune montante. She leaves the floor on tick 10, inside the cut drawing: the game moves her, the drawing does not.

Hit drawing: **5** (hit ticks 8-12).

| drawing | ticks | length | what |
|---|---|---|---|
| 0 | 0-1 | 2 | base guard |
| 1 | 2-2 | 1 | in-between usin_2 f2 |
| 2 | 3-5 | 3 | key pose k0 |
| 3 | 6-6 | 1 | in-between uscut_1 f2 |
| 4 | 7-7 | 1 | in-between uscut_2 f3 |
| 5 | 8-12 | 5 | key pose k1 |
| 6 | 13-14 | 2 | in-between usrise_2 f1 |
| 7 | 15-20 | 6 | key pose k2 |
| 8 | 21-23 | 3 | in-between usrec_2 f1 |
| 9 | 24-26 | 3 | in-between usrec_2 f2 |
| 10 | 27-29 | 3 | in-between usrec_2 f5 |
| 11 | 30-33 | 4 | air pose |

## w0_uair, 30 ticks, 10 drawings

Pas-éclair. Drawing 2 is an empty frame (the blink). She is hidden on ticks 3-5, not 3-7, because the cut has to show from tick 6.

Hit drawing: **3** (hit ticks 6-10).

| drawing | ticks | length | what |
|---|---|---|---|
| 0 | 0-0 | 1 | air pose |
| 1 | 1-2 | 2 | key pose k0 |
| 2 | 3-5 | 3 | hidden (empty) |
| 3 | 6-10 | 5 | key pose k2 |
| 4 | 11-13 | 3 | in-between uarec_2 f2 |
| 5 | 14-16 | 3 | in-between uarec_2 f4 |
| 6 | 17-19 | 3 | in-between uarec_2 f5 |
| 7 | 20-22 | 3 | in-between uarec_2 f6 |
| 8 | 23-25 | 3 | in-between uarec_2 f7 |
| 9 | 26-29 | 4 | air pose |

## w0_dair, 48 ticks, 17 drawings

Chute écarlate, no floor in reach. Dive: drawings 6-12 on ticks 16-36 (loop them for a longer fall); 13-15 ease back to the air pose.

Hit drawing: **4** (hit ticks 8-12).

| drawing | ticks | length | what |
|---|---|---|---|
| 0 | 0-0 | 1 | air pose |
| 1 | 1-2 | 2 | in-between dain_2 f2 |
| 2 | 3-6 | 4 | key pose k0 |
| 3 | 7-7 | 1 | in-between uarec_2 f1 |
| 4 | 8-12 | 5 | key pose k1 |
| 5 | 13-15 | 3 | in-between dafall_1 f2 |
| 6 | 16-18 | 3 | key pose k2 |
| 7 | 19-21 | 3 | in-between darec_1 f3 |
| 8 | 22-24 | 3 | in-between darec_1 f5 |
| 9 | 25-27 | 3 | in-between darec_1 f3 |
| 10 | 28-30 | 3 | key pose k2 |
| 11 | 31-33 | 3 | in-between darec_1 f3 |
| 12 | 34-36 | 3 | in-between darec_1 f5 |
| 13 | 37-38 | 2 | in-between darec_2 f5 |
| 14 | 39-41 | 3 | in-between darec_2 f6 |
| 15 | 42-44 | 3 | in-between darec_2 f7 |
| 16 | 45-47 | 3 | air pose |

## w0_dsmash, 24 ticks, 7 drawings

The landing blow of Chute écarlate.

Hit drawing: **1** (hit ticks 1-4).

| drawing | ticks | length | what |
|---|---|---|---|
| 0 | 0-0 | 1 | base guard |
| 1 | 1-4 | 4 | key pose k0 |
| 2 | 5-7 | 3 | in-between dsup_2 f2 |
| 3 | 8-11 | 4 | key pose k1 |
| 4 | 12-14 | 3 | in-between dsrec_2 f2 |
| 5 | 15-17 | 3 | in-between dsrec_2 f4 |
| 6 | 18-23 | 6 | base guard |

## w0_fsmash, 34 ticks, 11 drawings

Serre: catch, pull, throw down. The left hand grabs; the katana stays in the right hand.

Hit drawing: **2** (hit ticks 5-9), **4** (hit ticks 12-15), **6** (hit ticks 20-23).

| drawing | ticks | length | what |
|---|---|---|---|
| 0 | 0-1 | 2 | air pose |
| 1 | 2-4 | 3 | in-between fsin_2 f1 |
| 2 | 5-9 | 5 | key pose k0 |
| 3 | 10-11 | 2 | in-between fspull_1 f2 |
| 4 | 12-16 | 5 | key pose k1 |
| 5 | 17-19 | 3 | in-between fsthrow_2 f2 |
| 6 | 20-24 | 5 | key pose k2 |
| 7 | 25-26 | 2 | in-between fsrec_2 f3 |
| 8 | 27-28 | 2 | in-between fsrec_2 f4 |
| 9 | 29-30 | 2 | in-between fsrec_2 f5 |
| 10 | 31-33 | 3 | air pose |

## How they were made

- `ib_<name>_<seed>/` are the PixelLab in-betweens; the table names the ones used. fsrec_1 is not usable: she turns upside down.
- `work/mkb4f.py` puts the katana on them and builds the clips; `work/pub4f.py` makes the sheets, the GIFs and ticks.json.
- dain_2 and fsin_2 came back with neutral grey trousers: three greys are mapped back to her palette in `draw()`.

## Key poses (r2, approved)

- `keys/`: the 13 finished poses with the katana, 400x460, floor on row 360. `src/`: the same bodies without the katana, 256x256, for the in-betweens. uair k1 is a blank drawing, so it has no file.
- The katana is in her right hand in every pose. r2 redrew usmash 1-2, uair 2, dair 1-2 and dsmash 0-1; the other six are unchanged from r1.
- Picks: usmash b h k, uair a - h, dair k i k (the first one redrawn in r4), dsmash k k, fsmash b c a. Settings are in `work/mkb4.py`; `work/pub4.py` checks and saves the poses and builds the sheet.
- The `_k` folders are not PixelLab seeds: `work/clean_arms.py` makes them from usmash2_j, dsmash1_i, dsmash0_j and dair2_h by erasing a leftover second right arm behind her back, and `work/clean_r4.py` makes dair0_k from dair0_m (scaled to .84, lost outline pixels put back).
- The dive (dair 2) is no longer lifted: the blade points down-forward at 45 degrees and its tip stays above her soles.
- dsmash 0: the hand is about 28 px above the floor, so the blade slopes down 11 degrees and only its tip is near the floor row.
