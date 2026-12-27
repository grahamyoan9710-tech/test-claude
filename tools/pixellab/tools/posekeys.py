"""Pose files for `pxcli.py skel`: the source skeleton with the hands moved: python3 posekeys.py SKELETON.json OUT.json R L [R L ...]

Each pose is two points "x,y" on the 256 canvas, the right (near) wrist then the left (far) one. The elbows are found
from her arm lengths. Fewer than 8 poses are sent twice: up to 14 cost the same, so each pose gets two drawings.
"""
import json
import sys

import numpy as np

SIZE, UPPER, FORE = 256, 20, 18


def elbow(shoulder, hand, near):
    """Two-bone reach: the near elbow goes back, the far one down. A hand out of reach is brought closer."""
    v = hand - shoulder
    d = np.hypot(*v)
    if d > UPPER + FORE - 1:
        hand = shoulder + v * (UPPER + FORE - 1) / d
        v, d = hand - shoulder, UPPER + FORE - 1
    along = (d * d + UPPER ** 2 - FORE ** 2) / (2 * d)
    side = np.sqrt(max(UPPER ** 2 - along ** 2, 0))
    n = np.array([-v[1], v[0]]) / d
    both = [shoulder + v / d * along + s * side * n for s in (1, -1)]
    return min(both, key=lambda e: e[0] if near else -e[1]), hand


def posed(src, right, left):
    out = {j["label"]: dict(j) for j in src}
    for s, hand in (("RIGHT", right), ("LEFT", left)):
        sh = np.array([out[f"{s} SHOULDER"]["x"], out[f"{s} SHOULDER"]["y"]]) * SIZE
        e, h = elbow(sh, np.array(hand, float), s == "RIGHT")
        for n, p in (("ELBOW", e), ("ARM", h)):
            out[f"{s} {n}"].update(x=round(float(p[0]) / SIZE, 4), y=round(float(p[1]) / SIZE, 4))
    return [out[j["label"]] for j in src]


if __name__ == "__main__":
    src = json.load(open(sys.argv[1]))
    pts = [tuple(map(float, a.split(","))) for a in sys.argv[3:]]
    frames = [posed(src, r, l) for r, l in zip(pts[::2], pts[1::2])]
    assert len(pts) % 2 == 0 and 0 < len(frames) <= 14
    json.dump({"first": src, "frames": frames * (2 if len(frames) < 8 else 1)}, open(sys.argv[2], "w"))
