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
    # 2. The hips turn and the near arm comes over in a wide cut across the chest, its long sleeve sweeping behind
    # (yokomen). The hand stays under the chin: a sleeve must never hide her face.
    "jab2": [
        P((-5, 5), -4, -6, (100, 146), (160, 162), (93, 234), (147, 232)),
        P((3, 5), 3, 0, (114, 128), (160, 170), (96, 234), (156, 230)),
        P((17, 7), 12, 10, (188, 164), (138, 182), (97, 231), (174, 232)),
        P((19, 9), 15, 11, (186, 172), (133, 183), (98, 230), (175, 232)),
        P((16, 8), 11, 8, (166, 183), (140, 178), (98, 231), (173, 232)),
        P((8, 4), 5, 4, (144, 178), (154, 166), (97, 232), (161, 231)),
        P((2, 2), 1, 1, (130, 170), (156, 162), (96, 234), (150, 232)),
    ],
    # 3. Sink and gather the foe's weight in both hands, then drive off the back leg and throw it away with both palms.
    "jab3": [
        P((-6, 13), 10, 0, (120, 188), (146, 188), (92, 234), (146, 232), 1),
        P((-7, 18), 16, -3, (110, 192), (136, 190), (92, 234), (148, 232), 1),
        P((9, 13), 15, 3, (150, 182), (170, 172), (95, 232), (166, 228), 1),
        P((24, 9), 15, 6, (188, 165), (206, 146), (102, 229), (188, 232)),
        P((26, 9), 17, 7, (191, 161), (210, 141), (103, 228), (188, 232)),
        P((17, 7), 9, 3, (162, 173), (188, 162), (99, 232), (179, 232)),
        P((6, 4), 3, 1, (132, 170), (166, 163), (96, 234), (159, 231)),
    ],
    # The wind-up of 3 alone: both palms round an unseen ball in front of her belly, clear of the dark front knee.
    "jab3wind": [
        P((-4, 9), 7, 0, (124, 182), (158, 163), (92, 234), (147, 232), 1),
        P((-5, 9), 6, -2, (122, 184), (154, 160), (92, 234), (147, 232), 1),
        P((-7, 16), 13, -2, (124, 192), (156, 170), (92, 234), (148, 232), 1),
        P((-7, 16), 13, -2, (130, 190), (160, 168), (92, 234), (148, 232), 1),
        P((-6, 17), 15, 0, (128, 193), (164, 172), (92, 234), (150, 232), 1),
        P((-8, 15), 10, -3, (118, 190), (150, 166), (91, 234), (147, 232), 1),
        P((-7, 18), 12, -2, (126, 194), (158, 171), (91, 234), (149, 232), 1),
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
