"""Shiden's walk skeletons (tools/walkguide.py, on his bones): python3 walkkeys.py   -> skel/walk_*.json

Bare hands: arms swinging, shoulders rolling, a show-off's walk. Gauntlets and cannon: the arms stay in the guard.
"""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "tools"))
import walkguide as w  # noqa: E402

w.THIGH, w.SHANK, w.UPPER, w.FORE = 31, 27.5, 22, 19
w.HEEL, w.BALL = (-4, -13), (10, -13)
ROLL = {"SHOULDER": (2, 2.5), "ELBOW": (0, 2.5), "ARM": (0, 2)}  # pixels forward and down when that arm is in front

if __name__ == "__main__":
    for base, name in (("guard", "walk"), ("w0two", "walk_w0"), ("w1", "walk_w1")):
        src = json.load(open(os.path.join(HERE, "skel", f"h03_{base}256.json")))
        frames = w.walk(src, name != "walk")
        for i, f in enumerate(frames):
            for j in f:
                side, _, part = j["label"].partition(" ")
                if name == "walk" and part in ROLL:
                    front = np.cos(np.pi * i / 4) * (-1 if side == "RIGHT" else 1)
                    j["x"] = round(j["x"] + ROLL[part][0] * front / w.SIZE, 4)
                    j["y"] = round(j["y"] + ROLL[part][1] * front / w.SIZE, 4)
        assert all(0 < j["x"] < 1 and 0 < j["y"] < 1 for f in frames for j in f)
        json.dump({"first": src, "frames": frames + frames[:6]}, open(os.path.join(HERE, "skel", name + ".json"), "w"))
