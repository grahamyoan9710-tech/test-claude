# Round 7 (hit before the swing)
- Cause: engine, not art. On the tick a hit lands, the renderer saw "hit-stop" and kept the pose from the tick before (the wind-up), so the impact frame was never drawn. Sheet data was right (impact = frame 3).
- Fix: h01_hitstop_pose.patch (RenderFighter.cs, 3 lines): the hit tick gets its own pose, then that pose is held. Render only; hit timing unchanged. Local build only, not committed to the game.
- It applies to every clip: jab 1 had the same bug (the hold showed f_02).
- j3 f2: the thin orange lines between the arms are removed.

# Round 6 (two smudges)
- j2 f2: the left end of the scabbard is repainted from f1's scabbard (moved 5px down to match), with the gold pattern back; the blade is laid back on top.
- j3 f1: the dark-red blob under the raised hands is gone; that area is clean hair now (taken from j3 f2, aligned).
- 4x scan of all 24 frames: no other old-blade leftovers found.

# Round 5 (base katana everywhere)
- The drawn blade from round 4 is gone. Every moving frame now uses the base f0 katana itself: same curve, shading, white edge and red streaks.
- Method: cut from base f0, fresh 1px outline, real RotSprite (Scale2x x3, nearest rotate at 8x, mode downscale), only base blade colours.
- Edge leads the cut: j2 f1-f7 mirrored (edge up on the rising cut), j2 f8-f10 and all of j3 not mirrored (edge down, as f0/f11).
- j3 f3-f8 use the base katana too (not the old PixelLab blade), so the blade is one object across the whole clip.
- Old-tip crumbs removed; nothing below the floor (y=243).

# Hakuen jab 2 + jab 3, PixelLab round 4: defect table

Round 4 (poses kept, clean-up only)
- One clean blade on every moving frame (j2 f1-f10, j3 f1-f10): drawn pixel by pixel from the base katana's shape and curve. One continuous 1px dark outline, one white cutting-edge line, the same four red marks at the same places, dark habaki. No rotation noise.
- j2 f1: blade angled up (-148 deg), tip now about 6 px above the floor. Coat edge redrawn where the old blade was.
- j2 f8: one hilt, clean gloved fist (grip taken from f7, rotated to f8).
- j3 f1: orange blotch at the back elbow removed.
- j3 f10: black spike under the blade removed, old blade root cleaned.
- Small holes at the hilt filled; no pixel below the floor line (y 243) on any frame.

Round 3 table below (poses unchanged).

# Round 3

Checked by eye at 4x, every frame. Katana measured by script against the base sprite (length 85.7 px, width 8 px).
Pass: length within 2 px, width within 1 px. 12 frames each, impact on f3, 15 fps. Not in the game.

What changed since round 2
- Jab 2 is a new full-body rising cut: coil with the blade low behind the back hip (f1-f2), step-in hit (f3), high follow-through (f4), settle that keeps drifting down (f5-f8), one arc back to guard (f9-f10). The whole body slides 5-7 px toward the foe from f3, then back.
- Jab 3 coil (f1-f2) is a new PixelLab roll: three-quarter hasso pose, bent knees, blade up and back. No more frontal torso.
- Jab 3 hold (f4-f8) is now exact copies of f3: a clean hold, no jitter.
- Every PixelLab blade that was off-size is replaced by the base katana pixels, rotated to the frame's angle (j2 f1-f3, f8-f10; j3 f1, f2, f10).

| frame | 3/4 right | face visible | katana len / w | debris | pass |
|---|---|---|---|---|---|
| j2 f0 | yes | yes | 85.7 / 8 | none | PASS (base guard) |
| j2 f1 | yes | yes | 83.6 / 7 * | none | PASS * |
| j2 f2 | yes | yes | 85.6 / 8 | none | PASS |
| j2 f3 | yes | yes | 85.7 / 8 | old-blade speck removed | PASS |
| j2 f4 | yes | yes | 87.2 / 8 | none | PASS |
| j2 f5 | yes | yes | 88.1 / 7 * | 4 px island removed | PASS * |
| j2 f6 | yes | yes | 86.9 / 8 | none | PASS |
| j2 f7 | yes | yes | 85.6 / 8 | none | PASS |
| j2 f8 | yes | yes | 87.2 / 9 | none | PASS |
| j2 f9 | yes | yes | 85.5 / 9 | none | PASS |
| j2 f10 | yes | yes | 83.4 / 8 * | none | PASS * |
| j2 f11 | yes | yes | 85.7 / 8 | none | PASS (base guard) |
| j3 f0 | yes | yes | 85.7 / 8 | none | PASS (base guard) |
| j3 f1 | yes | yes | 85.1 / 8 | none | PASS |
| j3 f2 | yes | yes | 83.7 / 8 | none | PASS |
| j3 f3-f8 | yes | yes | 85.9 / 8 | none | PASS (f4-f8 = f3) |
| j3 f9 | yes | yes | 85.5 / 8 | none | PASS |
| j3 f10 | yes | yes | 85.8 / 8 | none | PASS |
| j3 f11 | yes | yes | 85.7 / 8 | none | PASS (base guard) |

* 2.1-2.5 px off: the hand covers the tsuba, so the script loses a pixel or two at the grip. By eye the blade is the base blade.

Known weak spots
- j2 follow-through: the back heel does not lift; PixelLab keeps both feet flat.

Round 8 (16 Dec)
- Jab 3 f1-f10 redone in PixelLab with a real two-hand grip (both hands on the tsuba end, kesagiri path). Strip: h01_w0_jab3_v8.png.
- Trails restored on jab 1, 2 and 3: Blender arc meshes traced from the new blade tip/hilt keys (slash_hit_r8.py, mode jab/jab2/jab3), white-hot core, crimson rim, baked bloom, fast fade. Flipbooks fx_pfx_h01_a_jab*.png, lines in h01_r8_trail_fx_lines.txt.
- In game (local build only): needs one line in Roster.cs clips list: (Jab,"jab"), (Jab2,"jab2"), (Jab3,"jab3"). Not in the game yet.
- Tried: holding the trail during hitlag. It hid the crimson arc, so it was dropped.
- Not checked: weapon B jabs would pick up the old pfx_h01_b_jab* trails through the same list.

## Round 9
- GIF times now match the game (60 fps capture): real 1.42 s, half 2.83 s, quarter 5.67 s (close-up). No frame under 20 ms.
- Trails (weapon A only): grow on the swing, peak on the hit, hold in hitstop, fade over 5 frames, gone before the next wind-up.
- Jab 3 trail: flipbook 1.25x and moved back, so the arc reads from above-behind the head down to the front after the spark.
- Jab 3 f1/f2: base katana redrawn (width checked, 8-10 px). f2 is the coil peak: blade 131° vs 106°, body lower. Face stays clear.
- Weapon B: no jab trail (only its own approved spark).
- Files: fx_pfx_h01_a_jab*.png + fx_lines_r9.txt, h01_r9_w0_jab3.png, h01_r9_*.gif. Not in the game yet: waits for yoyo's OK.

## Round 10 (key-pose gate: jab 3 f1-f3 only)
- f1/f2: new PixelLab skeleton pose, hands stacked on the handle above the head, blade up and back, face visible.
  Far forearm is hidden behind the head in this angle (every pose that showed it covered the face).
- f3: both arms reach forward, both hands on the handle in front of the chest, blade level.
- Katana redrawn as clean geometry: 1px dark outline, white body, bright edge line, kissaki tip, width 8 like the base (script-checked), length 86 (base 86).
- QC: 0 stray islands, holes below f0's, feet on the same baseline (y 243), f3 stance 90-168 flows into f4 86-169.
- Files: h01_r10_jab3_f1_4x.png, h01_r10_jab3_f3_4x.png, h01_r10_jab3_keys_4x.png (f0-f4 on white), plus _dark/_magenta.

## Round 10b (key-pose gate, after review of 10)
- Katana: the base sprite's own blade again (curve, shading, streaks). Lossless mirror first, then RotSprite only for the leftover angle (8, 1 and 16 degrees). Width 8 and length 85-86, same as the base.
- f1/f2: new PixelLab coil: wide stance, knees bent, hips lower, both gloves on the handle above the head (the far glove is pasted from another seed of the same batch), face clear. f2 is the peak: blade level behind the head.
- f3: new hit (seed n10_15): two clean gloves on the handle, torso more three-quarter, no brown smear.
- QC: 0 islands, holes below f0, feet on y 243, stance f1-f3 87-167 into f4 86-169.

## Round 10c (hands, after review of 10b)
- Grip unit built from the base sprite: the base's own fist used twice along the handle (near glove, then the far glove one shade darker), a 1-2 px strip of handle wrap between them, and a dark outline so the two hands read apart. Oriented with the same mirror + small RotSprite as the blade.
- f1/f2: far forearm added (darker coat shade) from the far glove back behind the head, so the far hand has an arm. Face stays clear.
- f3: two gloves on the handle in front of the near sleeve, the far one darker.
- QC: 0 islands, holes below f0, feet on y 243, stance 87-167 into f4. Hand close-ups at 2x and 1x: h01_r10c_jab3_f1_hands_2x.png, h01_r10c_jab3_f3_hands_2x.png.

## Round 10d (hands, after review of 10c)
- f4 only shows ONE fist (the far hand is hidden behind it), so there is no two-fist unit to cut from it. I kept the base-fist grip instead.
- f3: both fists now sit on the handle line (the handle runs through them), with a gold pommel cap past the far fist.
- f1/f2: the far forearm is one shade darker, with an outline and a gold cuff by the hand, so it separates from the hair.
- Known limit: the fists are still the same base fist used twice, so they read rounder than real fingers.

## Round 10e (one fist, like f4)
- f1/f2/f3: one near fist on the handle behind the tsuba; the second ball is gone. The far hand is hidden behind it, like the approved f4.
- The handle runs through the fist, with the wrap and gold pommel showing past it.
- f1/f2: the blade and grip moved down onto the raised arm's own fist, so the sleeve ends in the grip.
- f2 differs from f1: blade swung 10° further back, upper body 2 px lower (hips down). The old source blade that showed after the swing was erased.
- Hand crops (f1, f2, f3) are rebuilt from the new frames.

## Round 10f
Edge fix: f1-f3 rebuilt with rotation-only blade variants. Edge (convex side) faces forward in f1/f2, down in f3. Sword arm still on the back shoulder (next step).
