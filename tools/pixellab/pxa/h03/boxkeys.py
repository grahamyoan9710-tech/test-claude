"""Shiden's move skeletons, on his bones with tools/movekeys.py: python3 boxkeys.py [MOVE ...]   -> skel/<move>.json

English boxing: every punch starts from the back foot, the hips and shoulders turn before the arm goes, the other fist
stays by the jaw. Near = his right side, the back hand; far = his left, the leading one.
"""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "tools"))
import movekeys as m  # noqa: E402
import posekeys  # noqa: E402

m.THIGH, m.SHANK, posekeys.UPPER, posekeys.FORE = 31, 27.5, 22, 19
P = m.P

MOVES = {
    # 1. Jab: a quick step on the front foot, the leading fist goes straight to the face and snaps back.
    "jab": [
        P((-6, 3), -3, 2, (110, 153), (143, 157), (84, 229), (140, 229)),
        P((6, 4), 4, -2, (118, 152), (174, 149), (84, 229), (154, 226)),
        P((17, 6), 10, -8, (127, 155), (216, 143), (88, 228), (168, 230)),
        P((18, 7), 11, -8, (128, 156), (215, 145), (88, 228), (168, 230)),
        P((12, 5), 6, -3, (122, 154), (188, 151), (86, 229), (162, 230)),
        P((6, 3), 3, 0, (117, 153), (168, 151), (85, 229), (152, 229)),
        P((1, 1), 0, 0, (113, 152), (158, 150), (84, 229), (143, 230)),
    ],
    # 2. Cross: the back heel turns out, hips and shoulders swing round, the back fist goes through the foe.
    "jab2": [
        P((-5, 6), -3, -7, (96, 153), (152, 149), (84, 229), (141, 230)),
        P((7, 6), 6, 4, (136, 156), (160, 151), (87, 227), (156, 228)),
        P((20, 7), 13, 20, (200, 154), (150, 157), (97, 224), (170, 230), -3),
        P((22, 8), 15, 22, (202, 156), (150, 158), (98, 224), (170, 230), -3),
        P((16, 6), 9, 13, (170, 161), (158, 154), (94, 226), (166, 230), -1),
        P((8, 4), 4, 5, (134, 158), (162, 151), (88, 229), (155, 229)),
        P((2, 2), 1, 1, (114, 153), (159, 150), (84, 229), (144, 230)),
    ],
    # 3. Leading uppercut: he dips under the guard, the fist by his knee, then both legs drive it up under the chin.
    "jab3": [
        P((-2, 13), 11, 5, (114, 162), (142, 180), (84, 229), (145, 230), 1),
        P((3, 16), 16, 8, (121, 166), (150, 188), (86, 229), (154, 230), 1),
        P((13, 9), 6, -2, (122, 160), (184, 164), (90, 228), (160, 230)),
        P((20, -5), -4, -8, (122, 150), (184, 103), (102, 225), (160, 230)),
        P((20, -7), -8, -9, (118, 149), (175, 97), (103, 224), (160, 230)),
        P((12, 1), -1, -4, (116, 151), (174, 132), (92, 229), (156, 230)),
        P((4, 2), 1, 0, (114, 152), (161, 150), (85, 229), (147, 230)),
    ],
}

if __name__ == "__main__":
    src = json.load(open(os.path.join(HERE, "skel", "h03_guard256.json")))
    for name in sys.argv[1:] or MOVES:
        frames = [m.pose(src, **p) for p in MOVES[name]]
        assert len(frames) <= 14 and all(0 < j[c] < 1 for f in frames for j in f for c in "xy"), name
        json.dump({"first": src, "frames": (frames * 2)[:14]}, open(os.path.join(HERE, "skel", name + ".json"), "w"))
        for i, (f, p) in enumerate(zip(frames, MOVES[name])):
            got = {j["label"]: (j["x"] * 256, j["y"] * 256) for j in f}
            off = [(n, round(d)) for n, w in (("RIGHT ARM", "near"), ("LEFT ARM", "far"), ("RIGHT LEG", "nfoot"), ("LEFT LEG", "ffoot"))
                   if (d := np.hypot(*np.subtract(got[n], p[w]))) > 1]
            if off:
                print(name, i, "short:", off)
