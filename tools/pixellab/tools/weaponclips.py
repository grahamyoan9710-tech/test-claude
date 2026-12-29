"""Fuyuri's clips with a weapon in her hands: python3 weaponclips.py   (reads pxa/h02/<take>, writes pxa/h02/<clip>)

Each clip names its PixelLab take, the drawings kept, and where the two fists are in the first one. The fists are then
followed from frame to frame (or read from the pose file of the take) and smoothed, so the weapon glides instead of shaking with each redrawn hand.
"""
import json
import os
import sys
from multiprocessing import Pool

import numpy as np
from PIL import Image
from scipy import ndimage as nd

from edgeclean import clean
from heldweapon import INK, bundle, fist, held, over, slip

PXA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "pxa", "h02")
FLOOR = 243
GLAIVE, PAPERS = ((109, 166), (151, 183)), ((98, 181), (159, 147))
PATCH = {("w1_walk_a1", 7): ("w0_walk_a1", (114, 196, 144, 246))}  # a faint far leg, taken from the same pose
CLIPS = {  # clip: take, drawings, fists (near, far), sway of what hangs, in degrees, and how often per loop
    "w0_idle": ("w0_idle_a1", range(12), GLAIVE, 4, 1),
    "w0_walk": ("w0_walk_a1", (8, 9, 2, 3, 12, 5, 6, 7), GLAIVE, 9, 2),
    "w1_idle": ("w1_idle_a3", range(12), PAPERS, 4, 1),
    "w1_walk": ("w1_walk_a1", (8, 9, 10, 11, 12, 13, 6, 7), PAPERS, 9, 2),
}


def body(take, i):
    """The drawing with clean edges, a closed dark outline, no loose piece, and the lowest sole on the floor."""
    a = np.asarray(Image.open(os.path.join(PXA, take, f"f_{i:02d}.png")).convert("RGBA")).copy()
    if (take, i) in PATCH:
        other, (x0, y0, x1, y1) = PATCH[take, i]
        a[y0:y1, x0:x1] = np.asarray(Image.open(os.path.join(PXA, other, f"f_{i:02d}.png")).convert("RGBA"))[y0:y1, x0:x1]
    a = clean(a)[0]
    c, op = a[:, :, :3].astype(int), a[:, :, 3] > 0
    out = nd.label(~op)[0]
    rim = op & nd.binary_dilation(out == out[0, 0]) & (c.sum(2) > 180)
    red = rim & (c[:, :, 0] - c[:, :, 1] > 60) & (c[:, :, 0] - c[:, :, 2] > 45) & (c[:, :, 1] < 90)
    a[rim, :3], a[red, :3] = INK, (93, 7, 19)
    lab, n = nd.label(op, np.ones((3, 3)))
    a[lab != 1 + np.argmax(nd.sum(op, lab, range(1, n + 1)))] = 0
    drop = FLOOR - np.nonzero(a[:, :, 3].any(1))[0].max()
    return np.roll(a, drop, 0), drop


def followed(bodies, start, wrists):
    """The middle of one fist in every frame, near its wrist in the pose file or near where it was, then smoothed."""
    at, out = np.array(start, float), []
    for i, b in enumerate(bodies):
        y, x = np.nonzero(fist(b, at if wrists is None else wrists[i], 9)[:, :, 3])
        assert len(x) > 20, f"no fist near {at}"
        at = np.array([x.mean(), y.mean()])
        out.append(at)
    f = np.fft.rfft(np.array(out), axis=0)
    f[3:] = 0
    return np.fft.irfft(f, len(out), axis=0)


def make(clip):
    take, ids, start, sway, beats = CLIPS[clip]
    bodies, drops = zip(*(body(take, i) for i in ids))
    keys = os.path.join(PXA, "skel", {"w0_walk": "walk_glaive.json", "w1_walk": "walk_talisman.json"}.get(clip, "-"))
    wrists = [None, None]
    if os.path.exists(keys):
        poses = [{j["label"]: (j["x"] * 256, j["y"] * 256) for j in f} for f in json.load(open(keys))["frames"]]
        wrists = [np.array([poses[i][s] for i in ids]) + np.array([[0, d] for d in drops]) for s in ("RIGHT ARM", "LEFT ARM")]
    near, far = (followed(bodies, s, w) for s, w in zip(start, wrists))
    os.makedirs(os.path.join(PXA, clip), exist_ok=True)
    frames = []
    for i, b in enumerate(bodies):
        swing = sway * np.sin(2 * np.pi * (beats * i / len(bodies) - .15))
        if clip.startswith("w0"):
            o = held(b, near[i], far[i], swing=swing)
        else:
            o = over(fist(b, near[i]), over(bundle(near[i] + [0, 1], .19, swing), b))
            o = over(fist(b, far[i], 10), over(slip(80, far[i] + [-4, -4]), o))
        frames.append(Image.fromarray(o.astype(np.uint8)))
        frames[-1].save(os.path.join(PXA, clip, f"f_{i:02d}.png"))
    print(clip, len(frames), "near", np.ptp(near, 0).round(1), "far", np.ptp(far, 0).round(1))


if __name__ == "__main__":
    with Pool(4) as p:
        p.map(make, sys.argv[1:] or CLIPS)
