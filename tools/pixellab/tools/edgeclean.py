"""Cleans the edges of a PixelLab clip: python3 edgeclean.py SRC DST   (python3 edgeclean.py --test)

The grey fringe beside the outline and white cloth without an outline become ink, dotted edge lines (1 px teeth every
2 px) are cut, specks of 1 to 3 px go. The drawing inside the outline is never touched.
"""
import glob
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as nd


def comb(a, ink):
    n = 0
    for k in range(4):  # each side in turn, as the top
        a = np.rot90(a, k).copy()
        o = np.pad(a[:, :, 3] > 0, 2)
        t = o[2:-2, 2:-2] & ~o[2:-2, 1:-3] & ~o[2:-2, 3:-1] & ~o[1:-3, 2:-2] & o[3:-1, 2:-2]
        p = np.pad(t, ((0, 0), (2, 2)))
        t &= p[:, :-4] | p[:, 4:]
        for y, x in zip(*np.nonzero(t)):
            a[y, x] = 0
            for d in (-1, 0, 1):
                if 0 <= x + d < a.shape[1] and a[y + 1, x + d, 3] and not a[y, x + d, 3]:
                    a[y + 1, x + d, :3] = ink
        n += int(t.sum())
        a = np.rot90(a, -k).copy()
    return a, n


def clean(a):
    a = a.copy()
    lab, n = nd.label(a[:, :, 3] > 0, np.ones((3, 3)))
    for i in range(1, n + 1):
        if (lab == i).sum() <= 3:
            a[lab == i] = 0
    op = a[:, :, 3] > 0
    rgb = a[:, :, :3].astype(int)
    lum, sat = rgb.sum(2) / 3, rgb.max(2) - rgb.min(2)
    edge = op & ~nd.binary_erosion(op)
    ink = np.median(rgb[edge & (lum < 35)], axis=0).astype(np.uint8)
    dark = nd.uniform_filter((op & (lum < 45)).astype(float), 3) * 9
    fringe = edge & (((lum > 50) & (sat < 45) & (dark >= 2)) | ((lum > 170) & (sat < 60)))
    a[fringe, :3] = ink
    a, teeth = comb(a, ink)
    return a, int(fringe.sum()), teeth


def test():
    a = np.zeros((20, 20, 4), np.uint8)
    a[5:15, 5:15] = (8, 5, 20, 255)
    a[6:14, 6:14, :3] = (240, 235, 240)
    a[5, 8, :3] = (100, 100, 105)          # grey fringe
    a[4, 6:13:2] = (60, 50, 60, 255)       # teeth
    a[1, 1] = (9, 9, 9, 255)               # speck
    b, fringe, teeth = clean(a)
    assert fringe >= 1 and teeth == 4 and not b[1, 1, 3] and not b[4, :, 3].any()
    assert (b[6:14, 6:14] == a[6:14, 6:14]).all() and tuple(b[5, 8, :3]) == (8, 5, 20)
    print("ok")


if __name__ == "__main__":
    if sys.argv[1] == "--test":
        test()
    else:
        src, dst = sys.argv[1:3]
        os.makedirs(dst, exist_ok=True)
        for p in sorted(glob.glob(os.path.join(src, "f_*.png"))):
            a, fringe, teeth = clean(np.asarray(Image.open(p).convert("RGBA")))
            Image.fromarray(a).save(os.path.join(dst, os.path.basename(p)))
            print(os.path.basename(p), "fringe", fringe, "teeth", teeth)
