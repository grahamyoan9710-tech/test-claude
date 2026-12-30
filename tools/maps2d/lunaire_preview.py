"""Animated preview of the layered Abîme Lunaire (new layout: ledges and side cliffs) next to the old drawn one.

New: sky, far islands and near islands slide at their own speeds and the islands bob; stars twinkle, motes rise,
clouds drift, the moon breathes. The camera pans and pulls back once so the cliffs show.
Usage: python3 lunaire_preview.py <layers_dir> <pieces_dir> <old_dir> <out_dir>   (run from the repo root)
"""
import sys, os, math
import numpy as np, cv2
from PIL import Image, ImageDraw, ImageFont

LAY, PCS, OLD, OUT = sys.argv[1:5]
os.makedirs(f"{OUT}/frames", exist_ok=True)
W, H = 960, 540
S = W / 1920.0
FPS, T = 24, 8.0
NF = int(FPS * T)
FLOOR_Y = 600.0
rng = np.random.default_rng(11)

def rgba(path):
    return np.array(Image.open(path).convert("RGBA")).astype(np.float32) / 255.0

sky, mid, near = (rgba(f"{LAY}/lunaire_{n}.png") for n in ("sky", "mid", "near"))
nearL, nearR = near.copy(), near.copy()
nearL[:, 688:, 3] = 0
nearR[:, :688, 3] = 0
oldbg, solid = rgba(f"{OLD}/old_bg.png"), rgba(f"{OLD}/old_solid.png")
thin, cliff = rgba(f"{PCS}/arena_lunaire_thin.png"), rgba(f"{PCS}/arena_lunaire_small.png")
idle1, idle2 = rgba("assets/sprites/h01_idle.png"), rgba("assets/sprites/h02_idle.png")
AW, AH = sky.shape[1], sky.shape[0]

def put(dst, src, k, x, y, flip=False):
    M = np.float32([[(-k if flip else k), 0, x + (src.shape[1] * k if flip else 0)], [0, k, y]])
    w = cv2.warpAffine(src, M, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    a = w[..., 3:4]
    dst[:] = dst * (1 - a) + w[..., :3] * a

BW, BH = 1920 + 80.0, 1080 + 80.0
BK = max(BW / AW, BH / AH)
def bg_xy(sx, sy):
    return (sx + (BW - AW * BK) * 0.5) * S, (sy + (BH - AH * BK) * 0.5) * S

def cam(t):
    a = 2 * math.pi * t / T
    pull = math.exp(-((t / T - 0.5) / 0.13) ** 2)  # one pull-back in the middle of the loop
    return 110 * math.sin(a) * (1 - pull), 12 * math.sin(2 * a) - 120 * pull, 2.0 - 1.08 * pull

def w2s(x, y, c):
    cx, cy, z = c
    return (960 + z * (x - cx)) * S, (FLOOR_Y + z * (y - cy)) * S

def plats(new):
    if not new:  # the old single plateau, Solid(-440, 440)
        k = 880 / (solid.shape[1] - 18.0)
        return [(solid, -440 - 9 * k, -26 * k, k)]
    k = 1040 / (solid.shape[1] - 18.0)
    out = [(solid, -520 - 9 * k, -26 * k, k)]
    tk = 250 / thin.shape[1]
    out += [(thin, x0 - 10, -170 - 10 * tk, tk) for x0 in (-400, 170)]
    ck = 275 / cliff.shape[1]
    out += [(cliff, x0 - 10, -260 - 26 * ck, ck) for x0 in (-1060, 805)]
    return out

def draw_world(img, c, t, new):
    z = c[2]
    for pic, l, top, k in plats(new):
        x, y = w2s(l, top, c)
        put(img, pic, k * z * S, x, y)
    f = int(t * 10)
    for sheet, n, fw, ax, ay, wx, flip in ((idle1, 12, 94, 57.5, 157, -170, False), (idle2, 12, 101, 59, 150, 170, True)):
        fr = sheet[:, (f % n) * fw:(f % n + 1) * fw]
        k = 100.0 / 156.0 * z * S
        x, y = w2s(wx, 0, c)
        put(img, fr, k, x - (fw - ax if flip else ax) * k, y - ay * k, flip=flip)

yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
def glow(img, x, y, r, s, col):
    x0, x1, y0, y1 = int(max(0, x - 3 * r)), int(min(W, x + 3 * r)), int(max(0, y - 3 * r)), int(min(H, y + 3 * r))
    if x0 < x1 and y0 < y1:
        d2 = (xx[y0:y1, x0:x1] - x) ** 2 + (yy[y0:y1, x0:x1] - y) ** 2
        img[y0:y1, x0:x1] += np.exp(-d2 / (2 * r * r))[..., None] * s * np.array(col, np.float32)

# Stars: the sky's small bright points above the islands (not the moon), each twinkling on its own beat.
L = sky[..., :3].mean(axis=2)
peak = (L > 0.80) & (L >= cv2.dilate(L, np.ones((3, 3), np.uint8)))
peak[360:] = False
my, mx = np.mgrid[0:AH, 0:AW]
peak &= (mx - 940) ** 2 + (my - 150) ** 2 > 150 ** 2
STARS = np.argwhere(peak)
STARS = STARS[rng.permutation(len(STARS))[:140]]
SPH = rng.uniform(0, 2 * math.pi, len(STARS))
SBEAT = rng.integers(2, 6, len(STARS))

# Motes: tiny lilac sparks rising through the scene, a whole number of laps in T.
MOTES = dict(x=rng.uniform(0, W, 70), y=rng.uniform(0, H + 40, 70), laps=rng.integers(1, 3, 70), sway=rng.uniform(0, 6.3, 70),
             size=rng.choice([1, 1, 2], 70))

wsrc = sky[360:470, 560:900].copy()
wl = wsrc[..., :3].mean(axis=2)
wa = np.clip((wl - 0.62) / 0.12, 0, 1)
wa = cv2.GaussianBlur(wa, (0, 0), 2.5) * np.sin(np.linspace(0, math.pi, wa.shape[1]))[None] * np.sin(np.linspace(0, math.pi, wa.shape[0]))[:, None]
WISP = np.dstack([wsrc[..., :3], wa * 0.8]).astype(np.float32)

FONT = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
def label(img, text):
    im = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, d.textlength(text, font=FONT) + 20, 34], fill=(12, 8, 22))
    d.text((10, 5), text, fill=(240, 236, 246), font=FONT)
    return np.array(im)

frames = [int(a) for a in os.environ["ONLY"].split(",")] if os.environ.get("ONLY") else range(NF)
for i in frames:
    t = i / FPS
    c = cam(t)
    cx, cy, _ = c
    a = 2 * math.pi * t / T
    old = np.zeros((H, W, 3), np.float32)
    put(old, oldbg, BK * S, *bg_xy(-40 + max(-40, min(40, -cx * 0.03)), -40 + max(-40, min(40, -cy * 0.03))))
    draw_world(old, c, t, False)

    new = np.zeros((H, W, 3), np.float32)
    k = BK * S
    sx, sy = bg_xy(-40 - cx * 0.05, -40 - cy * 0.05)
    put(new, sky, k, sx, sy)
    for (sy_, sx_), ph, b in zip(STARS, SPH, SBEAT):  # twinkle: dim and brighten around the painted star
        tw = math.sin(b * a + ph)
        if tw > 0.55:
            glow(new, sx + sx_ * k, sy + sy_ * k, 1.4, 0.55 * (tw - 0.55) / 0.45, (1.0, 0.92, 1.0))
    glow(new, sx + 940 * k, sy + 150 * k, 150 * k, 0.10 + 0.04 * math.sin(a), (0.75, 0.6, 1.0))  # the moon breathes
    for j in range(2):  # pink cloud wisps drifting left to right below the moon
        u = (t / T + j * 0.5) % 1.0
        w2 = WISP.copy(); w2[..., 3] *= math.sin(math.pi * u)
        put(new, w2, k, sx + (420 + 500 * u) * k, sy + (330 + 40 * j) * k)
    mx_, my_ = bg_xy(-40 - cx * 0.15, -40 - cy * 0.15)
    put(new, mid, k, mx_, my_ + 2.0 * math.sin(a + 1.0) * k)
    nx, ny = bg_xy(-40 - cx * 0.32, -40 - cy * 0.32)
    put(new, nearL, k, nx, ny + 3.0 * math.sin(a) * k)
    put(new, nearR, k, nx, ny + 3.0 * math.sin(a + 2.2) * k)
    draw_world(new, c, t, True)
    my = (MOTES["y"] - MOTES["laps"] * (H + 40) * t / T) % (H + 40) - 20
    mxp = (MOTES["x"] + 6 * np.sin(a * 2 + MOTES["sway"]) - cx * c[2] * S * 0.6) % W
    for x, y, s_ in zip(mxp.astype(int), my.astype(int), MOTES["size"]):
        glow(new, x, y, 2.2 * s_, 0.35, (0.85, 0.6, 1.0))
        if 0 <= y < H - 1 and 0 <= x < W - 1:
            new[y:y + s_, x:x + s_] = new[y:y + s_, x:x + s_] * 0.3 + np.array([0.95, 0.85, 1.0], np.float32) * 0.7
    A = label(old, "Before: the old drawn map")
    B = label(new, "New: layers, floating islands, ledges + side walls")
    Image.fromarray(np.vstack([A, np.full((8, W, 3), 12, np.uint8), B])).save(f"{OUT}/frames/{i:04d}.png")
print("frames", len(frames))
