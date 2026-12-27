"""Skeletons of Fuyuri's moves for `pxcli.py skel`: python3 movekeys.py SKELETON.json OUT_DIR [MOVE ...]

A pose is written as a coach would say it: where the hips are, how the back leans, how the shoulders turn, and where the
hands and the ankles are on the 256 canvas. Elbows and knees follow from her bone lengths, so the limbs keep their
length in every pose. Near = her right side, far = her left, the leading one. She looks to the right.
"""
import json
import sys

import numpy as np

from posekeys import SIZE, elbow
from walkguide import SHANK, THIGH, swung

HEAD = ("NOSE", "RIGHT EYE", "LEFT EYE", "RIGHT EAR", "LEFT EAR")


def P(hip, lean, turn, near, far, nfoot, ffoot, head=0):
    """hip: (right, down) from the guard. lean: degrees forward. turn: pixels the near shoulder comes forward."""
    return locals()


# Bare hands, aikido: she never punches, she cuts and leads with the edge of an open hand, from the hips.
MOVES = {
    # 1. Slide in on the front foot, the leading hand cuts straight at the face (shomen-ate).
    "jab": [
        P((-8, 5), -7, 2, (108, 180), (132, 164), (92, 234), (142, 232), 1),
        P((5, 5), 5, 0, (108, 178), (164, 156), (92, 234), (162, 228)),
        P((18, 8), 14, -6, (112, 182), (212, 143), (92, 232), (178, 232)),
        P((19, 9), 16, -7, (108, 184), (213, 148), (93, 231), (178, 232)),
        P((13, 6), 9, -3, (114, 178), (188, 160), (93, 233), (172, 232)),
        P((6, 3), 3, 0, (120, 172), (170, 164), (94, 234), (160, 231)),
        P((1, 2), 0, 0, (124, 168), (159, 161), (95, 234), (149, 232)),
    ],
    # 2. The hips turn and the near arm comes over in a wide flat cut, its long sleeve sweeping behind (yokomen).
    "jab2": [
        P((-6, 6), -5, -7, (86, 142), (162, 162), (93, 234), (147, 232)),
        P((5, 5), 4, 3, (118, 134), (158, 172), (99, 233), (157, 230)),
        P((17, 7), 13, 12, (186, 147), (140, 180), (97, 231), (174, 232)),
        P((19, 9), 16, 13, (187, 166), (134, 182), (98, 230), (175, 232)),
        P((16, 8), 12, 10, (170, 180), (140, 178), (98, 231), (173, 232)),
        P((8, 4), 5, 5, (146, 177), (150, 168), (97, 232), (161, 231)),
        P((2, 2), 1, 2, (130, 170), (156, 162), (96, 234), (150, 232)),
    ],
    # 3. Sink under the foe's arm, step through with the back leg, and throw: one hand to the sky, one to the earth.
    "jab3": [
        P((-4, 15), 14, -3, (120, 200), (156, 194), (93, 234), (150, 232), 2),
        P((10, 16), 18, 6, (146, 200), (172, 188), (118, 229), (156, 232), 2),
        P((24, 10), 10, 11, (188, 168), (162, 192), (172, 231), (146, 231)),
        P((32, 6), 9, 13, (206, 118), (138, 206), (192, 234), (134, 229), -2),
        P((33, 7), 12, 14, (211, 126), (134, 204), (193, 234), (133, 228), -1),
        P((24, 7), 6, 9, (184, 160), (150, 184), (170, 231), (138, 231)),
        P((10, 5), 2, 3, (142, 172), (160, 168), (122, 230), (146, 232)),
    ],
}


def knee(hip, ankle):
    """The knee bends forward. A foot out of reach is brought closer to the hip."""
    v, reach = ankle - hip, THIGH + SHANK - .3
    d = np.hypot(*v)
    if d > reach:
        ankle, v, d = hip + v * reach / d, v * reach / d, reach
    along = (d * d + THIGH ** 2 - SHANK ** 2) / (2 * d)
    side = np.sqrt(max(THIGH ** 2 - along ** 2, 0))
    return hip + v / d * along + np.array([v[1], -v[0]]) / d * side, ankle


def pose(src, hip, lean, turn, near, far, nfoot, ffoot, head):
    S = {j["label"]: np.array([j["x"], j["y"]]) * SIZE for j in src}
    mid = (S["RIGHT HIP"] + S["LEFT HIP"]) / 2
    at = mid + np.array(hip, float)
    out = {}

    def up(p):                                      # a point of the upper body, leaning from the hips
        f = swung(-lean, ((p - mid)[0], -(p - mid)[1]))
        return at + [f[0], -f[1]]
    for n in HEAD:                                  # the head stays level: her eyes stay on the foe
        out[n] = up(S["NECK"]) + (S[n] - S["NECK"]) + [0, head]
    out["NECK"] = up(S["NECK"])
    for s, z, hand, foot in (("RIGHT", 1, near, nfoot), ("LEFT", -1, far, ffoot)):
        sh = up(S[f"{s} SHOULDER"] + [z * turn * (.75 if s == "LEFT" else 1), 0])
        e, h = elbow(sh, np.array(hand, float), s == "RIGHT")
        hp = at + S[f"{s} HIP"] - mid + [z * turn * .3, 0]
        k, a = knee(hp, np.array(foot, float))
        for n, p in (("SHOULDER", sh), ("ELBOW", e), ("ARM", h), ("HIP", hp), ("KNEE", k), ("LEG", a)):
            out[f"{s} {n}"] = p
    return [{**j, "x": round(float(out[j["label"]][0]) / SIZE, 4), "y": round(float(out[j["label"]][1]) / SIZE, 4)} for j in src]


if __name__ == "__main__":
    src = json.load(open(sys.argv[1]))
    for name in sys.argv[3:] or MOVES:
        frames = [pose(src, **p) for p in MOVES[name]]
        assert len(frames) <= 7 and all(0 < j[c] < 1 for f in frames for j in f for c in "xy"), name
        # 14 poses cost the same as 7: every pose is drawn twice, and the better drawing is kept
        json.dump({"first": src, "frames": frames * 2}, open(f"{sys.argv[2]}/{name}.json", "w"))
        for i, (f, p) in enumerate(zip(frames, MOVES[name])):
            got = {j["label"]: (j["x"] * SIZE, j["y"] * SIZE) for j in f}
            off = [f"{n} short by {d:.0f}" for n, w in (("RIGHT ARM", "near"), ("LEFT ARM", "far"), ("RIGHT LEG", "nfoot"),
                   ("LEFT LEG", "ffoot")) if (d := np.hypot(*np.subtract(got[n], p[w]))) > 1]
            print(name, i, *off)
