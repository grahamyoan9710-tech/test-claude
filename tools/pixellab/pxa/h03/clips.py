"""Shiden's finished clips from the chosen PixelLab drawings: python3 clips.py [CLIP ...]   -> h03/<clip>/f_NN.png

Edges cleaned, outline closed, loose bits dropped, the lowest sole on the floor. With the gauntlets PixelLab opens his top
at the neck: the bare chest gets his violet top back.
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as nd

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "tools"))
from edgeclean import clean  # noqa: E402

INK, FLOOR = (4, 1, 12), 243
STEP = (8, 9, 10, 11, 12, 13, 6, 7)
CLIPS = {"idle": ("idle_a2", range(12)), "w0_idle": ("w0_idle_a3", range(12)), "w1_idle": ("w1_idle_a2", range(12)),
         "walk": ("walk_a5", STEP), "w0_walk": ("w0_walk_a5", (0, 1, 2, 3, 4, 13, 6, 7)), "w1_walk": ("w1_walk_a5", STEP),
         "jab": ("jab_a5", range(7)), "jab2": ("jab2_a1", range(7)), "jab3": ("jab3_a5", (0, 1, 2, 3, 11, 12, 13))}
# the moves, one drawing per pose: seed/drawing of the move's own takes, or move:seed/drawing
SAME = "5/7 5/8 5/9 5/10 5/11 5/12 5/13"
MOVES = {
    "ftilt": SAME,
    "utilt": "5/7 5/8 5/2 5/10 5/11 5/12 5/13",
    "dtilt": "5/7 5/8 5/9 5/10 5/11 5/12 5/7",
    "dashattack": SAME,
    "fsmash": SAME,
    "usmash": "5/7 5/8 5/2 5/3 5/11 5/12 5/13",
    "dsmash": SAME,
    **{n: SAME for n in ("nair", "fair", "bair", "uair", "dair", "glide")},
    "ward": "5/7 5/8 5/9 5/3 5/11 5/12 5/13",
    "w0_jab": SAME,
    "w0_jab2": SAME,
    "w0_jab3": "5/7 5/8 5/2 5/3 5/4 1/12 5/13",
}
AIR = {"nair", "fair", "bair", "uair", "dair", ("ward", 6), ("w0_jab3", 4), ("dashattack", 2), ("dashattack", 3), ("usmash", 2), ("usmash", 3)}  # clips whose drawings keep their height: "clip" or ("clip", k)
TOP = np.array([(47, 18, 84), (78, 29, 134), (112, 44, 178)])
# a grey, ragged tail end: the tail of another drawing of the take, moved (right, down)
TAIL = {("w0_walk_a5", 7): (1, (0, 0), (56, 164, 97, 206))}
# a gold mark that PixelLab invents on his plain violet top: where it is
MARK = {("w0_jab2_a5", 9): (147, 168), ("w0_jab2_a5", 10): (147, 168), ("w0_jab2_a5", 11): (138, 162), ("w0_jab2_a5", 12): (129, 155)}


def dressed(a, must=True):
    r, g, b = (a[:, :, k].astype(int) for k in range(3))
    lab, n = nd.label((a[:, :, 3] > 0) & (r > 120) & (r - g > 25) & (g >= b - 25) & (r - b > 45), np.ones((3, 3)))
    done = 0
    for i in range(1, n + 1):
        ys, xs = np.nonzero(lab == i)
        if 116 <= xs.mean() <= 126 and 137 <= ys.mean() <= 150 and ys.min() >= 133 and len(xs) >= 6:
            a[ys, xs, :3] = TOP[np.digitize(g[ys, xs], (90, 140))]
            done += len(xs)
    assert not must or 10 <= done <= 60, done
    return a


def picked(clip):
    """The drawings of a clip: (take, number)."""
    if clip in CLIPS:
        return [(CLIPS[clip][0], i) for i in CLIPS[clip][1]]
    out = []
    for p in MOVES[clip].split():
        move, _, p = p.rpartition(":")
        seed, i = p.split("/")
        out.append((f"{move or clip}_a{seed}", int(i)))
    return out


def finished(path, air=False, must=True):
    a = np.asarray(Image.open(path).convert("RGBA")).copy()
    take, i = os.path.basename(os.path.dirname(path)), int(path[-6:-4])
    if (take, i) in TAIL:
        j, move, (x0, y0, x1, y1) = TAIL[take, i]
        other = np.asarray(Image.open(path[:-6] + f"{j:02d}.png").convert("RGBA"))
        a[y0:y1, x0:x1] = np.roll(other, move[::-1], (0, 1))[y0:y1, x0:x1]
    if take.startswith("w0"):
        a = dressed(a, must)
    if (take, i) in MARK:
        x, y = MARK[take, i]
        part = a[y - 9:y + 9, x - 11:x + 11]
        r, g, b = (part[:, :, k].astype(int) for k in range(3))
        gold = (part[:, :, 3] > 0) & (r > g) & (g >= b - 12) & (r > 70)
        assert 4 <= gold.sum() <= 90, (path, gold.sum())
        part[gold, :3] = TOP[1]
    a = clean(a)[0]
    op = a[:, :, 3] > 0
    lab, n = nd.label(op, np.ones((3, 3)))
    a[lab != 1 + np.argmax(nd.sum(op, lab, range(1, n + 1)))] = 0
    op = a[:, :, 3] > 0
    out = nd.label(~op)[0]
    rim = op & nd.binary_dilation(out == out[0, 0]) & (a[:, :, :3].astype(int).sum(2) > 180)
    a[rim, :3] = INK
    drop = 0 if air else FLOOR - np.nonzero(op.any(1))[0].max()
    assert abs(drop) <= 3 and not (op[:, 0].any() or op[:, -1].any()), (path, drop)
    return np.roll(a, drop, 0), int(rim.sum()), int(drop)


if __name__ == "__main__":
    for clip in sys.argv[1:] or [*CLIPS, *MOVES]:
        os.makedirs(os.path.join(HERE, clip), exist_ok=True)
        notes = []
        for k, (take, i) in enumerate(picked(clip)):
            a, rim, drop = finished(os.path.join(HERE, take, f"f_{i:02d}.png"), clip in AIR or (clip, k) in AIR, clip in CLIPS)
            Image.fromarray(a).save(os.path.join(HERE, clip, f"f_{k:02d}.png"))
            notes.append((rim, drop))
        print(clip, "outline pixels closed, drop:", notes)
