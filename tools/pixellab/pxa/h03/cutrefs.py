"""Cuts Shiden (cell 03) and his two weapons out of the owner's sheets: python3 cutrefs.py"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as nd

PXA = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(PXA)))
sys.path.insert(0, os.path.join(ROOT, "scripts"))
import recolor as r  # noqa: E402

img = Image.open(r.SHEETS[0]).convert("RGB")
sheet = np.asarray(img)
x0, y0, x1, y1 = r.cells(img)[2]
c = sheet[y0 - 1:y1 + 1, x0 - 1:x1 + 1]
keep = r.body(c)
gap = nd.label(c.min(2) >= 215)[0]  # the white closed in between his legs; then the shadow between his boots
gap = gap == gap[400, 120]
keep &= ~nd.binary_dilation(gap)
keep[-20:, 96:149] = False
part = nd.label(keep)[0]
keep = part == np.bincount(part[part > 0]).argmax()
Image.fromarray(np.dstack([c, keep * 255]).astype(np.uint8)).save(os.path.join(PXA, "base_src", "refs_v2", "h03.png"))

w = np.asarray(Image.open(os.path.join(ROOT, "docs", "refonte", "ref_armes_v2_normales.png")).convert("RGB"))[60:345, 670:1040]
label, n = nd.label(r.body(w), np.ones((3, 3)))
size = nd.sum(label > 0, label, range(1, n + 1))
two = sorted(np.argsort(size)[-2:] + 1, key=lambda i: nd.center_of_mass(label == i)[1])
for name, i in zip(("gauntlet", "cannon"), two):
    k = label == i
    ys, xs = np.nonzero(k)
    cut = np.dstack([w, k * 255]).astype(np.uint8)[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    Image.fromarray(cut).save(os.path.join(PXA, "h03", "weapons", f"ref_{name}.png"))
    print(name, cut.shape)
