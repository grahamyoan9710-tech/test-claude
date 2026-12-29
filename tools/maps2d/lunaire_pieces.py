"""The high ledges and the side cliffs of the new Abîme Lunaire layout, cut from the old drawn plateau so they share
its stone, carvings, rock and roots. Writes arena_lunaire_thin.png and arena_lunaire_small.png (the cliffs).
Usage: python3 lunaire_pieces.py <old arena_lunaire_solid.png> <out_dir>
"""
import sys, os
import numpy as np
from PIL import Image

SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
s = np.array(Image.open(SRC).convert("RGBA"))
SW = s.shape[1]
CAP, ROCK = 42, 84  # end cap width; first row of the rock under the slab's carved band

def slab(width, rows):
    """The plateau's stone slab (top face and carved band) shortened to `width`: both ends kept, a middle stretch."""
    mid = width - 2 * CAP
    m0 = (SW - mid) // 2 + 40  # a plain stretch, off the carved ring
    return np.concatenate([s[:rows, :CAP], s[:rows, m0:m0 + mid], s[:rows, SW - CAP:]], axis=1)

def _unused_taper(img, rows):
    """Fade the bottom `rows` of a rock piece to an uneven broken edge (alpha cut, no blur)."""
    h, w = img.shape[:2]
    rng = np.random.default_rng(3)
    edge = h - rows + (rows * (0.55 + 0.45 * np.sin(np.linspace(0, np.pi, w)) ** 0.6)).astype(int)
    edge += rng.integers(-3, 4, w)
    yy = np.arange(h)[:, None]
    img[..., 3] = np.where(yy < edge[None, :], img[..., 3], 0)
    return img

# High ledge: 189 px wide, so the game scales it like the plateau (StageArt: (230 + 20) / 189 = 1.32 world per px).
# Under the slab: the plateau's own left-end rock, which already tapers to a broken edge with roots.
TW = 189
# A ledge is a shallower slab: the top face loses its middle rows (back rim 0-8, front rim 36-48), the carved band
# stays; its walk line falls on row 10 (THIN_TOP in StageArt).
sl = slab(TW, ROCK)
half = s[ROCK:ROCK + 34, :TW // 2 + 1]
rock = np.concatenate([half, half[:, ::-1][:, 1:]], axis=1)[:, :TW]
thin = np.concatenate([sl[:8], sl[36:], rock], axis=0)
Image.fromarray(thin).save(f"{OUT}/arena_lunaire_thin.png")

# Cliff wall: 208 px wide ((255 + 20) / 208 = 1.32): a ruined stone pillar of stacked carved courses, darker as it
# sinks into the abyss, ending on the plateau's rock and roots.
CW, BAND0 = 208, 48
parts = [slab(CW, ROCK)]
for i in range(9):
    band = np.concatenate([s[BAND0:ROCK, :CAP], s[BAND0:ROCK, 60 + 57 * i:60 + 57 * i + CW - 2 * CAP], s[BAND0:ROCK, SW - CAP:]], axis=1).copy()
    band[..., :3] = (band[..., :3] * (0.92 - 0.045 * i)).astype(np.uint8)
    parts.append(band)
rr = s[ROCK:, SW - CW // 2:]
rock = np.concatenate([rr[:, ::-1], rr], axis=1).copy()  # the plateau's right end, mirrored: tapers on both sides
rock[..., :3] = (rock[..., :3] * 0.5).astype(np.uint8)
parts.append(rock)
cliff = np.concatenate(parts, axis=0)
Image.fromarray(cliff).save(f"{OUT}/arena_lunaire_small.png")
print("thin", thin.shape[1::-1], "cliff", cliff.shape[1::-1])
