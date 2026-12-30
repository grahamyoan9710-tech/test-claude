"""Animated preview of a new layered map (Volcano Forge, Sunken Temple, Storm Train) as a fight would show it.

The layers from newmap_cut.py slide at their own speeds under a panning camera, two fighters idle on the PixelLab
platforms, and each map plays its ambience. Usage, from the repo root:
python3 tools/maps2d/newmap_preview.py MAP CUT_DIR OUT_DIR      (ONLY=0,40 renders just those frames)
"""
import math
import os
import sys
import numpy as np
import cv2
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from concept_mock import piece

MAP, CUT, OUT = sys.argv[1:4]
ART = 'tools/pixellab/pxa/arenas/'
PICKS = {'volcano': ('volcano_solid', 'volcano_thin/f_02'), 'temple': ('temple_solid', 'temple_thin2/f_01'),
         'storm': ('storm_solid', 'storm_thin2/f_01')}
os.makedirs(f'{OUT}/frames', exist_ok=True)
W, H = 960, 540
S = W / 1920.0
FPS, T = 24, 8.0
NF = int(FPS * T)
Z, FLOOR_Y = 2.0, 600.0
rng = np.random.default_rng(7)


def rgba(path):
    return np.array(Image.open(path).convert('RGBA')).astype(np.float32) / 255.0


sky, mid, near = (rgba(f'{CUT}/{MAP}_{n}.png') for n in ('sky', 'mid', 'near'))
AW, AH = sky.shape[1], sky.shape[0]
(solid_im, solid_walk), (thin_im, thin_walk) = (piece(f'{ART}{p}.png' if '/' in p else f'{ART}{p}/f_00.png') for p in PICKS[MAP])
solid, thin = (np.asarray(p).astype(np.float32) / 255.0 for p in (solid_im, thin_im))
idle1, idle2 = rgba('assets/sprites/h01_idle.png'), rgba('assets/sprites/h02_idle.png')


def put(dst, src, k, x, y, add=False, flip=False, alpha=1.0):
    """src scaled by k with its top-left at (x, y) in pane px, over dst (or added)."""
    M = np.float32([[(-k if flip else k), 0, x + (src.shape[1] * k if flip else 0)], [0, k, y]])
    w = cv2.warpAffine(src, M, (W, H), flags=cv2.INTER_NEAREST if k >= 1 else cv2.INTER_AREA,
                       borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    a = w[..., 3:4] * alpha
    if add:
        dst += w[..., :3] * a
    else:
        dst[:] = dst * (1 - a) + w[..., :3] * a


BW, BH = 1920 + 80.0, 1080 + 80.0
BK = max(BW / AW, BH / AH)  # StageArt.DrawBackground's cover
K = BK * S                  # backdrop px -> pane px


def layer_xy(rate, c):
    return (-40 - c[0] * rate + (BW - AW * BK) * 0.5) * S, (-40 - c[1] * rate + (BH - AH * BK) * 0.5) * S


def cam(t):
    a = 2 * math.pi * t / T
    return 110 * math.sin(a), 12 * math.sin(2 * a)


def w2s(x, y, c):
    return (960 + Z * (x - c[0])) * S, (FLOOR_Y + Z * (y - c[1])) * S


# the Kurenai layout: Solid(-374, 374) walked at y 0, Thin(+-205..370) at y -175
SK = 748.0 / solid.shape[1]
TK = 175.0 / thin.shape[1]
PLATS = [(solid, -374, -solid_walk * SK, SK)] + [(thin, x0, -175 - thin_walk * TK, TK) for x0 in (-370, 195)]


def draw_world(img, c, t):
    for pic, l, top, k in PLATS:
        put(img, pic, k * Z * S, *w2s(l, top, c))
    f = int(t * 10)
    for sheet, n, fw, ax, ay, wx, flip in ((idle1, 12, 94, 57.5, 157, -170, False), (idle2, 12, 101, 59, 150, 170, True)):
        fr = sheet[:, (f % n) * fw:(f % n + 1) * fw]
        k = 100.0 / 156.0 * Z * S
        x, y = w2s(wx, 0, c)
        put(img, fr, k, x - (fw - ax if flip else ax) * k, y - ay * k, flip=flip)


yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)


def glow(img, x, y, r, s, col):
    x0, x1, y0, y1 = int(max(0, x - 3 * r)), int(min(W, x + 3 * r)), int(max(0, y - 3 * r)), int(min(H, y + 3 * r))
    if x0 < x1 and y0 < y1 and s > 0:
        d2 = (xx[y0:y1, x0:x1] - x) ** 2 + (yy[y0:y1, x0:x1] - y) ** 2
        img[y0:y1, x0:x1] += np.exp(-d2 / (2 * r * r))[..., None] * s * np.array(col, np.float32)


def flicker(i, t):
    a = 2 * math.pi * t / 6.0
    return 1 + 0.10 * math.sin(5 * a + i * 2.399) + 0.06 * math.sin(13 * a + i * 1.7)


def wisp(y0, y1, x0, x1, lo, hi, op):
    """A soft cloud cut from the sky: its bright parts, faded at the edges."""
    src = sky[y0:y1, x0:x1].copy()
    a = np.clip((src[..., :3].mean(2) - lo) / (hi - lo), 0, 1)
    a = cv2.GaussianBlur(a, (0, 0), 2.0) * np.sin(np.linspace(0, math.pi, a.shape[1]))[None] * np.sin(np.linspace(0, math.pi, a.shape[0]))[:, None]
    return np.dstack([src[..., :3], a * op]).astype(np.float32)


def particles(n, laps, sway, size):
    return dict(x=rng.uniform(0, W, n), y=rng.uniform(0, H + 40, n), laps=rng.integers(*laps, n),
                ph=rng.uniform(0, 6.3, n), sway=sway, size=rng.choice(size, n))


def draw_particles(img, p, t, c, up, col, s, r, par):
    a = 2 * math.pi * t / T
    y = (p['y'] + (-1 if up else 1) * p['laps'] * (H + 40) * t / T) % (H + 40) - 20
    x = (p['x'] + p['sway'] * np.sin(2 * a + p['ph']) - c[0] * Z * S * par) % W
    for xi, yi, si, ph in zip(x, y, p['size'], p['ph']):
        tw = 0.6 + 0.4 * math.sin(7 * a + ph * 3)
        glow(img, xi, yi, r * si, s * tw, col)
        ix, iy = int(xi), int(yi)
        if 0 <= iy < H - 2 and 0 <= ix < W - 2:
            img[iy:iy + si, ix:ix + si] = img[iy:iy + si, ix:ix + si] * 0.4 + np.array(col, np.float32) * 0.6 * tw


# --- Volcano Forge ------------------------------------------------------------------------------------------------
if MAP == 'volcano':
    LAVA = (1.0, 0.42, 0.12)
    GLOWS = [('mid', 45, 185, 22), ('mid', 172, 185, 15), ('mid', 105, 235, 18), ('mid', 445, 206, 10), ('mid', 515, 205, 15),
             ('near', 614, 196, 15), ('near', 565, 292, 15), ('sky', 380, 322, 48), ('sky', 412, 372, 24)]
    f = rgba(f'{CUT}/volcano_sky.png')
    def falls(layer, box):
        x0, y0, x1, y1 = box
        m = np.zeros((AH, AW), np.float32)
        px = layer[y0:y1, x0:x1]
        m[y0:y1, x0:x1] = ((px[..., 0] > 0.75) & (px[..., 1] > 0.25) & (px[..., 3] > 0.5)).astype(np.float32)
        return m
    FALLS = [('mid', falls(mid, (84, 224, 127, 384))), ('near', falls(near, (548, 248, 582, 384))),
             ('sky', falls(sky, (370, 262, 392, 318)))]
    gy, gx = np.mgrid[0:AH, 0:AW].astype(np.float32)
    EMBERS = particles(90, (1, 4), 9, [1, 1, 2])
    SMOKE = wisp(95, 175, 310, 470, 0.30, 0.42, 0.7)

    def ambience_back(img, t, c, xy):
        a = 2 * math.pi * t / T
        for j in range(2):  # smoke drifting across the far caldera
            u = (t / T + j * 0.5) % 1.0
            sm = SMOKE.copy(); sm[..., 3] *= math.sin(math.pi * u)
            put(img, sm, K, xy['sky'][0] + (470 - 330 * u) * K, xy['sky'][1] + (60 + 70 * j) * K)

    def ambience_layer(img, t, c, xy, name):
        for i, (ly, x, y, r) in enumerate(GLOWS):
            if ly == name:
                surge = 1.0 + (1.2 * math.exp(-((t - 5.0) % T) / 0.6) if (ly, x) == ('sky', 380) else 0)
                glow(img, xy[ly][0] + x * K, xy[ly][1] + y * K, r * K * 1.4, 0.32 * flicker(i, t) * surge, LAVA)
        for ly, m in FALLS:  # bright bands running down the lava falls
            if ly == name:
                band = np.clip(np.sin(2 * math.pi * (gy / 9.0 - 1.7 * t) + np.sin(gx * 0.9)), 0, 1) ** 2
                ov = np.dstack([np.ones_like(m), np.full_like(m, 0.8), np.full_like(m, 0.35), m * band * 0.55])
                put(img, ov, K, *xy[ly], add=True)

    def ambience_front(img, t, c):
        draw_particles(img, EMBERS, t, c, True, (1.0, 0.55, 0.2), 0.45, 2.4, 0.6)

# --- Sunken Temple -------------------------------------------------------------------------------------------------
elif MAP == 'temple':
    gy, gx = np.mgrid[0:AH, 0:AW].astype(np.float32)
    def ray_field(ph):
        ang = np.arctan2(gx - 330, gy + 70)  # rays fan out from above the surface
        r = sum(np.clip(np.cos((ang - a0) * 40), 0, 1) ** 6 * w for a0, w in ((-0.55, .8), (-0.3, 1), (-0.08, .7), (0.12, 1), (0.34, .8), (0.6, .6)))
        return r * np.clip(1 - gy / 300, 0, 1) ** 1.5
    SNOW = particles(110, (1, 2), 14, [1, 1, 1, 2])
    BUB = particles(28, (2, 4), 5, [1, 2])
    FISH = [(rng.uniform(-30, 30), rng.uniform(-14, 14), rng.uniform(0, 6.3)) for _ in range(16)]

    def ambience_back(img, t, c, xy):
        a = 2 * math.pi * t / T
        for j, ph in enumerate((0.0, 2.1)):  # two sets of rays breathing out of step, swaying a little
            rf = ray_field(ph)
            M = cv2.getRotationMatrix2D((330, -70), 1.5 * math.sin(a + ph), 1.0)
            rf = cv2.warpAffine(rf, M, (AW, AH))
            ov = np.dstack([np.full_like(rf, 0.55), np.ones_like(rf), np.full_like(rf, 0.92), rf * 0.10 * (0.6 + 0.4 * math.sin(a * (1 + j) + ph))])
            put(img, ov, K, *xy['sky'], add=True)
        for j, (dx, dy, ph) in enumerate(FISH):  # a school crossing the far water, waving as one
            u = (t / T) % 1.0
            x = xy['sky'][0] + (720 - 820 * u + dx) * K
            y = xy['sky'][1] + (140 + dy + 6 * math.sin(2 * math.pi * u * 3 + dx * 0.05)) * K
            ix, iy = int(x), int(y)
            if 0 <= iy < H - 1 and 0 <= ix < W - 4:
                img[iy, ix:ix + 3] = img[iy, ix:ix + 3] * 0.35 + np.array([0.08, 0.2, 0.24], np.float32) * 0.65

    def ambience_layer(img, t, c, xy, name):
        pass

    def ambience_front(img, t, c):
        draw_particles(img, SNOW, t, c, False, (0.7, 1.0, 0.95), 0.10, 1.6, 0.5)
        draw_particles(img, BUB, t, c, True, (0.75, 1.0, 1.0), 0.30, 2.0, 0.8)

# --- Storm Train ---------------------------------------------------------------------------------------------------
else:
    bolts = [rgba(f'{CUT}/storm_bolt{i}.png') for i in (1, 2)]
    FLASH = [(2.0, 0), (5.6, 1)]
    CLOUD = wisp(20, 95, 250, 450, 0.38, 0.55, 0.8)

    def flash(t):
        best = (0.0, 0)
        for t0, b in FLASH:
            dt = (t - t0) % T
            f = (math.exp(-dt / 0.09) if dt < 1.5 else 0) + (0.7 * math.exp(-(dt - 0.2) / 0.09) if 0.2 <= dt < 1.5 else 0)
            best = max(best, (f, b))
        return best

    def drops(n, box, w, slant, ln, a, laps, par):
        return dict(x=rng.uniform(0, W + 400, n), y=rng.uniform(0, box, n), box=box, w=w, slant=slant, ln=ln, a=a, laps=laps, par=par)
    RAIN = [drops(380, H + 60, 1, 0.55, 12, 0.20, 2, 0.25), drops(120, H + 80, 2, 0.65, 26, 0.28, 3, 1.15)]

    def rain(img, r, t, c):
        over = np.zeros((H, W), np.float32)
        y = (r['y'] + r['box'] * r['laps'] * t / T) % r['box'] - 40
        x = (r['x'] - y * r['slant'] - r['laps'] * 300 * t / T - c[0] * Z * S * r['par']) % (W + 400) - 200
        for xi, yi in zip(x.astype(int), y.astype(int)):
            cv2.line(over, (xi, yi), (int(xi - r['ln'] * r['slant']), yi + r['ln']), 1.0, r['w'])
        img += over[..., None] * r['a'] * np.array([0.62, 0.70, 0.92], np.float32)

    def ambience_back(img, t, c, xy):
        f, b = flash(t)
        if f > 0.01:
            img *= 1 + 0.45 * f
            img += np.array([0.20, 0.24, 0.40], np.float32) * f * 0.25
            put(img, bolts[b], K, *xy['sky'], alpha=min(1.0, 2 * f))
        for j in range(3):  # clouds blown past: the train is going right to left
            u = (t / (T / 2) + j / 3) % 1.0
            cl = CLOUD.copy(); cl[..., 3] *= math.sin(math.pi * u)
            put(img, cl, K, xy['sky'][0] + (600 - 700 * u) * K, xy['sky'][1] + (10 + 35 * j) * K)

    def ambience_layer(img, t, c, xy, name):
        f, _ = flash(t)
        if f > 0.01 and name != 'sky':
            img *= 1 + (0.2 if name == 'mid' else 0.1) * f

    def ambience_front(img, t, c):
        # telegraph poles whipping past behind the train, their wires sagging between them
        gap, top, bar = 0.55 * W, int(0.23 * H), int(0.245 * H)
        off = (-1.15 * W * t) % gap  # about two poles a second
        xs = [off + i * gap for i in range(-1, int(W / gap) + 2)]
        for x in xs:
            cv2.rectangle(img, (int(x), top), (int(x) + 5, H), (0.03, 0.03, 0.06), -1)
            cv2.rectangle(img, (int(x) - 13, bar), (int(x) + 18, bar + 3), (0.03, 0.03, 0.06), -1)
        for x0, x1 in zip(xs, xs[1:]):
            pts = np.array([(x0 + (x1 - x0) * u, bar + 1 + 0.06 * H * 4 * u * (1 - u)) for u in np.linspace(0, 1, 16)], np.int32)
            cv2.polylines(img, [pts], False, (0.05, 0.05, 0.09), 1)
        rain(img, RAIN[0], t, c)

    def ambience_world(img, t, c):
        # the gantry lamps blink, sparks fly from the wheels
        for i, x0 in enumerate((-370, 195)):
            x, y = w2s(x0 + 87, -175 + 26, c)
            glow(img, x, y, 10, 0.45 * (0.5 + 0.5 * math.copysign(1, math.sin(2 * math.pi * (t * 0.9 + i * 0.5)))), (1.0, 0.75, 0.35))
        for wx in (-250, 220):
            for k_ in range(3):
                ph = (t * 3.0 + k_ / 3 + wx) % 1.0
                x, y = w2s(wx + 60 * ph, 150 - 25 * ph * ph + 10 * k_, c)
                glow(img, x, y, 2.5, 0.6 * (1 - ph), (1.0, 0.7, 0.3))


def ambience_world_default(img, t, c):
    pass


world_extra = globals().get('ambience_world', ambience_world_default)
frames = [int(a) for a in os.environ['ONLY'].split(',')] if os.environ.get('ONLY') else range(NF)
RATES = {'sky': 0.05, 'mid': 0.15, 'near': 0.32}
for i in frames:
    t = i / FPS
    c = cam(t)
    xy = {n: layer_xy(r, c) for n, r in RATES.items()}
    img = np.zeros((H, W, 3), np.float32)
    put(img, sky, K, *xy['sky'])
    ambience_back(img, t, c, xy)
    ambience_layer(img, t, c, xy, 'sky')
    for n, pic in (('mid', mid), ('near', near)):
        put(img, pic, K, *xy[n])
        ambience_layer(img, t, c, xy, n)
    if MAP == 'storm':
        ambience_front(img, t, c)
        draw_world(img, c, t)
        world_extra(img, t, c)
        rain(img, RAIN[1], t, c)
    else:
        draw_world(img, c, t)
        world_extra(img, t, c)
        ambience_front(img, t, c)
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(f'{OUT}/frames/{i:04d}.png')
print('frames', len(frames))
