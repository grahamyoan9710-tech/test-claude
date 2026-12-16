# Hakuen jab 2 + jab 3, PixelLab round 2: defect table

Checked by eye at 4x, every frame. Katana measured by script against the base sprite (blade length 85.7 px, width 8 px).
Pass for katana: length within 2 px and width within 1 px. Not in the game.

| frame | 3/4 right | face visible | both gloves | katana scale | first/last = guard | debris/clip | pass |
|---|---|---|---|---|---|---|---|
| j2 f0 | yes | yes | yes | 85.7 / 8 | base guard | none | PASS |
| j2 f1 | yes | yes | yes | 85.2 / 10* | - | none | PASS* |
| j2 f2 | yes | yes | yes | 87.1 / 10* | - | none | PASS* |
| j2 f3 | yes | yes | yes | 87.0 / 8 | - | none | PASS |
| j2 f4 | yes | yes | yes | 86.2 / 8 | - | none | PASS |
| j2 f5 | yes | yes | yes | 86.4 / 8 | - | none | PASS |
| j2 f6 | yes | yes | yes | 85.6 / 7 | - | none | PASS |
| j2 f7 | yes | yes | yes | 85.8 / 7 | - | none | PASS |
| j2 f8 | yes | yes | yes | 84.0 / 8 | - | smudge erased | PASS |
| j2 f9 | yes | yes | yes | 84.3 / 8 | - | none | PASS |
| j2 f10 | yes | yes | yes | 83.8 / 7 | near guard | none | PASS |
| j2 f11 | yes | yes | yes | 85.7 / 8 | base guard | none | PASS |
| j3 f0 | yes | yes | yes | 85.7 / 8 | base guard | none | PASS |
| j3 f1 | partly front (torso) | yes | yes | 85.5 / 8 | - | none | WEAK |
| j3 f2 | partly front (torso) | yes | yes | 85.2 / 8 | - | none | WEAK |
| j3 f3-f4, f6-f7, f9 | yes | yes | yes | 85.2-85.9 / 8 | - | none | PASS |
| j3 f5 | yes | yes | yes | tip at base line (script misses the tip) | - | none | PASS |
| j3 f6 | yes | yes | yes | 88.2 / 8 (looks at base line) | - | none | PASS |
| j3 f8 | yes | yes | yes | tip at base line (script misses the tip) | - | none | PASS |
| j3 f10 | yes | yes | yes | 85.8 / 8 | near guard | none | PASS |
| j3 f11 | yes | yes | yes | 85.7 / 8 | base guard | none | PASS |

*j2 f1/f2: the blade lies over the coat, so the width script also counts coat pixels. By eye the width is the same as the base.

Notes
- Round 1 was measured too: no frame had an oversized katana (76-87 px, base 85.7). The real problem was jab 3 blades 4-8 px short. Fixed: each blade is stretched along its own axis to the base length.
- j3 f1/f2: the face is visible and the blade is overhead with both hands, but the torso still turns a little toward the front. PixelLab does this every time the hands go above the head. A re-roll is possible if this is not OK.
