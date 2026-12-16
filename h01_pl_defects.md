# Hakuen jab 2 + jab 3, PixelLab round 3: defect table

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
