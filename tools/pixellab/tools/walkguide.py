"""Skeletons of a real human walk for `pxcli.py skel`: python3 walkguide.py SKELETON.json OUT.json [--folded]

Eight poses of one gait cycle (contact, down, passing, up, for each leg), fitted to the bones of SKELETON.json (what
estimate_skeleton gives for the source picture). Joint angles are those of normal adult gait: straight knee when the
heel lands, knee at 60 degrees in the swing, back heel lifting before the other foot lands, arms against the legs.
--folded keeps the hands of the source picture, for a walk with the hands in the sleeves.
"""
import json
import sys

import numpy as np

HIP = [33, 23, 8, -7, -18, -5, 20, 33]       # flexion of the thigh, from heel strike of that leg
KNEE = [2, 18, 12, 6, 32, 54, 62, 28]
ANKLE = [6, -4, 6, 11, -10, -18, -4, 2]        # toes up is positive
LEG_VIEW, SIZE, FLOOR = np.cos(np.radians(32)), 256, 243
BOB = [4, 2.5, 0, 1]                         # how low the hips are, in pixels, over one step
THIGH, SHANK, UPPER, FORE = 30, 24.5, 20, 18
HEEL, BALL = (-4, -11.5), (9, -11.5)         # from the ankle, foot flat


def swung(a, v):                             # v = (forward, up), swung forward by a degrees
    a = np.radians(a)
    return np.array([v[0] * np.cos(a) - v[1] * np.sin(a), v[0] * np.sin(a) + v[1] * np.cos(a)])


def walk(src, folded):
    P = {j["label"]: np.array([j["x"], j["y"]]) * SIZE for j in src}
    mid = (P["RIGHT HIP"] + P["LEFT HIP"]) / 2
    frames = []
    for f in range(8):
        t = f / 8
        q, soles = {}, []                    # (right, up) on screen, from the middle of the hips
        cyc = np.cos(2 * np.pi * t)          # 1 when the near (right) heel lands
        for s, z, k in (("RIGHT", -1, f), ("LEFT", 1, (f + 4) % 8)):
            shin = HIP[k] - KNEE[k]
            hip = np.array([8 * z - 2 * z * cyc, .8 * z * np.sin(2 * np.pi * t)])  # the hips turn and drop a little
            q[f"{s} HIP"] = hip
            narrow = np.array([-1.6 * z, 0])     # people put their feet almost on one line, not under each hip
            q[f"{s} KNEE"] = knee = hip + swung(HIP[k], (0, -THIGH)) * [LEG_VIEW, 1] + narrow
            q[f"{s} LEG"] = ankle = knee + swung(shin, (0, -SHANK)) * [LEG_VIEW, 1] + narrow
            soles += [ankle[1] + swung(shin + ANKLE[k], v)[1] for v in (HEEL, BALL)]
        # The lowest sole stands on the floor, and the hips follow BOB: a wide step would drop them twice too low.
        rise = FLOOR + min(soles)
        up = rise - (FLOOR - THIGH - SHANK + HEEL[1] + .5 + BOB[f % 4])
        for s in ("RIGHT", "LEFT"):
            q[f"{s} KNEE"] = q[f"{s} KNEE"] - [0, up / 2]
            q[f"{s} LEG"] = q[f"{s} LEG"] - [0, up]
        rise -= up
        lean = np.array([1.5, 0])
        for n in ("NECK", "NOSE", "RIGHT EYE", "LEFT EYE", "RIGHT EAR", "LEFT EAR"):
            q[n] = (P[n] - mid) * [1, -1] + lean
        for s, z in (("RIGHT", -1), ("LEFT", 1)):
            side = cyc * z                   # 1 when this arm is in front
            q[f"{s} SHOULDER"] = sh = (P[f"{s} SHOULDER"] - mid) * [1, -1] + lean + [2.5 * side, 0]
            if folded:
                for n in ("ELBOW", "ARM"):
                    q[f"{s} {n}"] = (P[f"{s} {n}"] - mid) * [1, -1] + lean + [1.2 * side, 0]
                continue
            lag = np.cos(2 * np.pi * (t - .04)) * z
            up, bend = 20 * lag, 18 + 9 * lag
            q[f"{s} ELBOW"] = el = sh + swung(up, (0, -UPPER)) + [2.5 * z, 0]
            q[f"{s} ARM"] = el + swung(up + bend, (0, -FORE))
        frames.append([{"label": j["label"], "x": round(float((mid[0] + q[j["label"]][0]) / SIZE), 4),
                        "y": round(float((rise - q[j["label"]][1]) / SIZE), 4), "z_index": j["z_index"]} for j in src])
    return frames


if __name__ == "__main__":
    src = json.load(open(sys.argv[1]))
    frames = walk(src, "--folded" in sys.argv)
    assert all(0 < j["x"] < 1 and 0 < j["y"] < 1 for f in frames for j in f)
    # 14 poses cost the same as 8: a second turn of the first 6, to pick the better drawing of each
    json.dump({"first": src, "frames": frames + frames[:6]}, open(sys.argv[2], "w"))
    for i, f in enumerate(frames):
        p = {j["label"]: (j["x"] * SIZE, j["y"] * SIZE) for j in f}
        print(i, *(f"{n.lower()} {p[n][0]:.0f},{p[n][1]:.0f} |" for n in ("RIGHT HIP", "RIGHT LEG", "LEFT LEG", "RIGHT ARM", "LEFT ARM")))
