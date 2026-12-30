"""Write the 3 new layered maps (Volcano Forge, Sunken Temple, Storm Train) into assets/sprites/ for the game.

Run newmap_cut.py for each map into one CUT_DIR first, then, from the repo root:
  python3 tools/maps2d/export_newmaps.py CUT_DIR
Everything is the PixelLab art at 2x nearest (1376 x 768 for the layers, like Kurenai and Lunaire); the ambience
pictures are baked here and Game/ArenaLayers.cs only moves and fades them.
"""
import math
import os
import sys
import numpy as np
import cv2
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from concept_mock import piece

CUT = sys.argv[1]
ART = 'tools/pixellab/pxa/arenas/'
OUT = 'assets/sprites'
PICKS = {'volcano': ('volcano_bg_k', 'volcano_solid/f_00', 'volcano_thin/f_02'),
         'temple': ('temple_bg_l', 'temple_solid/f_00', 'temple_thin2/f_01'),
         'storm': ('storm_bg_l', 'storm_solid/f_00', 'storm_thin2/f_01')}
rng = np.random.default_rng(9)


def load(p):
    return np.array(Image.open(p).convert('RGBA')).astype(np.float32) / 255.0


def save(name, a):
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(f'{OUT}/{name}.png', optimize=True)


def x2(a):
    return np.repeat(np.repeat(a, 2, axis=0), 2, axis=1)


def window(h, w):
    return np.sin(np.linspace(0, math.pi, h))[:, None] * np.sin(np.linspace(0, math.pi, w))[None, :]


def wisp(sky, y0, y1, x0, x1, lo, blur, k):  # as export_game.py: a cloud lifted out of the sky with a soft alpha
    src = sky[y0:y1, x0:x1, :3]
    a = np.clip((src.mean(axis=2) - lo) / 0.12, 0, 1)
    return np.dstack([src, cv2.GaussianBlur(a, (0, 0), blur) * window(*a.shape) * k])


def rain(n, ln, width, alpha, slant, col):  # as export_game.py: a 512 px tile of streaks that wraps both ways
    S = 512
    m = np.zeros((S, S), np.float32)
    for _ in range(n):
        x, y = rng.uniform(0, S, 2)
        for ox in (-S, 0, S):
            for oy in (-S, 0, S):
                cv2.line(m, (int(x + ox), int(y + oy)), (int(x + ox - ln * slant), int(y + oy + ln)), 1.0, width)
    return np.dstack([np.broadcast_to(np.array(col, np.float32), (S, S, 3)), m * alpha])


for key, (bg, solid, thin) in PICKS.items():
    for part in ('sky', 'mid', 'near'):
        save(f'arena_{key}_{part}', x2(load(f'{CUT}/{key}_{part}.png')))
    save(f'arena_{key}_bg', x2(load(f'{ART}{bg}/f_00.png')))  # the menus show the whole picture
    for part, pick in (('solid', solid), ('thin', thin)):
        im, _ = piece(f'{ART}{pick}.png')
        save(f'arena_{key}_{part}', x2(np.asarray(im).astype(np.float32) / 255.0))

# --- Volcano Forge: smoke, and the lava falls' running bands (8 frames each, drawn added over their layer) -----------
vsky = x2(load(f'{CUT}/volcano_sky.png'))
save('arena_volcano_wisp', wisp(vsky, 190, 350, 620, 940, 0.30, 3, 0.7))
FALLS = [('mid', (84, 224, 127, 384)), ('near', (548, 248, 582, 384)), ('sky', (370, 262, 392, 318))]  # backdrop px
for i, (part, (x0, y0, x1, y1)) in enumerate(FALLS):
    px = x2(load(f'{CUT}/volcano_{part}.png'))[2 * y0:2 * y1, 2 * x0:2 * x1]
    m = ((px[..., 0] > 0.75) & (px[..., 1] > 0.25) & (px[..., 3] > 0.5)).astype(np.float32)
    gy, gx = np.mgrid[0:m.shape[0], 0:m.shape[1]].astype(np.float32) / 2
    frames = []
    for f in range(8):
        band = np.clip(np.sin(2 * math.pi * (gy / 9.0 - f / 8.0) + np.sin(gx * 0.9)), 0, 1) ** 2
        frames.append(np.dstack([np.ones_like(m), np.full_like(m, 0.8), np.full_like(m, 0.35), m * band * 0.55]))
    save(f'arena_volcano_fall{i + 1}', np.hstack(frames))

# --- Sunken Temple: two sets of light rays, a fish school, a bubble ------------------------------------------------
gy, gx = np.mgrid[0:384, 0:688].astype(np.float32)
ang = np.arctan2(gx - 330, gy + 70)  # the rays fan out from above the surface
for i, rays in enumerate((((-0.55, .8), (-0.08, .7), (0.34, .8)), ((-0.3, 1), (0.12, 1), (0.6, .6)))):
    r = sum(np.clip(np.cos((ang - a0) * 40), 0, 1) ** 6 * w for a0, w in rays) * np.clip(1 - gy / 300, 0, 1) ** 1.5
    save(f'arena_temple_rays{i + 1}', np.dstack([np.full_like(r, 0.55), np.ones_like(r), np.full_like(r, 0.92), r * 0.5]))
fish = np.zeros((64, 140, 4), np.float32)
for _ in range(16):  # dark dashes in a loose school, 2 x 1 backdrop px each
    x, y = int(rng.uniform(4, 130)), int(rng.uniform(4, 58))
    fish[y:y + 2, x:x + 6] = [0.08, 0.20, 0.24, 0.65]
save('arena_temple_fish', fish)
b = np.zeros((8, 8, 4), np.float32)
yy, xx = np.mgrid[0:8, 0:8] - 3.5
ring = (np.abs(np.hypot(xx, yy) - 2.6) < 0.8)
b[ring] = [0.75, 1.0, 1.0, 0.7]
b[2, 2] = [1, 1, 1, 0.9]  # the glint
save('amb_bubble', b)

# --- Storm Train: the lightning, a cloud, slanted rain, telegraph poles rushing past -------------------------------
for i in (1, 2):
    save(f'arena_storm_bolt{i}', x2(load(f'{CUT}/storm_bolt{i}.png')))
ssky = x2(load(f'{CUT}/storm_sky.png'))
save('arena_storm_wisp', wisp(ssky, 40, 190, 500, 900, 0.38, 3, 0.8))
save('amb_storm_rain_far', rain(36, 24, 2, 0.20, 0.55, (0.62, 0.70, 0.92)))
save('amb_storm_rain_near', rain(10, 52, 3, 0.28, 0.65, (0.62, 0.70, 0.92)))
GAP, PH = 704, 560  # one pole and its wire span, in screen px (0.55 x 1280); the tile wraps sideways
poles = np.zeros((PH, GAP, 4), np.float32)
dark = np.array([0.03, 0.03, 0.06, 1.0], np.float32)
poles[:, 0:6] = dark
poles[11:15, 0:31] = dark
poles[11:15, GAP - 13:GAP] = dark
for x in range(GAP):  # the wire sags between two crossbars
    u = x / GAP
    y = int(13 + 0.06 * 720 * 4 * u * (1 - u))
    poles[y:y + 1, x] = [0.05, 0.05, 0.09, 1.0]
save('amb_storm_poles', poles)
print('done')
