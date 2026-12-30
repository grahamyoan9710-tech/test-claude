"""Shiden's bases (256 canvas, soles on y = 243, like make_bases.place) from the chosen pictures: python3 bases.py

PixelLab lost the black and gold shoulder patch of his jacket on every cannon picture: it is painted back here, and so is his top.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
PXA = os.path.dirname(HERE)
sys.path[:0] = [HERE, PXA]
from clips import dressed  # noqa: E402
from make_bases import feet_x, place  # noqa: E402

PICKS = {"guard": "h03_guard/f_01", "w0one": "h03_w0one/f_02", "w0two": "h03_w0two/f_02", "w1": "h03_w1/f_00"}
CAP = [(62, 52), (66, 49), (72, 50), (76, 54), (76, 58), (72, 62), (67, 64), (61, 63)]  # the shoulder, in w1's picture
RAMP = np.array([(36, 26, 46), (52, 39, 62), (74, 57, 84)])
GOLD = [(64, 55), (65, 54), (66, 54), (67, 55), (67, 56), (69, 53), (70, 53), (71, 54), (71, 55), (70, 57), (69, 58), (65, 59),
        (66, 59), (67, 60), (72, 57), (73, 58)]


def patched(im):
    cap = Image.new("1", im.size)
    ImageDraw.Draw(cap).polygon(CAP, fill=1)
    a = np.asarray(im).copy()
    light = a[:, :, :3].astype(int).sum(2) // 3
    k = np.asarray(cap) & (light > 45) & (a[:, :, 3] > 0)
    a[k, :3] = RAMP[np.digitize(light[k], (140, 215))]
    for n, (x, y) in enumerate(GOLD):
        a[y, x, :3] = (244, 180, 84) if n % 3 else (190, 104, 60)
    return Image.fromarray(a)


feet = None
for name, pick in PICKS.items():
    im = Image.open(os.path.join(PXA, "base_src", pick + ".png")).convert("RGBA")
    tmp = os.path.join(PXA, "base", f"h03_{name}256.png")
    (patched(im) if name == "w1" else im).save(tmp)
    size = place(tmp, tmp, feet)
    if name == "w0two":
        Image.fromarray(dressed(np.asarray(Image.open(tmp)).copy())).save(tmp)
    a = np.asarray(Image.open(tmp))[:, :, 3] > 0
    feet = feet or feet_x(a)  # the armed bases stand where the guard stands
    print(name, size, "feet x", feet_x(a), "soles", np.nonzero(a.any(1))[0].max())
