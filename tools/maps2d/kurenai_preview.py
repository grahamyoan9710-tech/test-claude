"""Animated preview of the layered Kurenai next to the old one, with two fighters for scale.

The camera pans like in a fight; the old map keeps its single picture (game parallax 0.03), the new one slides its
layers at their own speeds and adds rain, lantern flicker and glow, drifting clouds, mist, roof splashes and red
lightning. Usage: python3 kurenai_preview.py <layers_dir> <out_dir>   (run from the repo root)
"""
import sys, os, math
import numpy as np, cv2
from PIL import Image, ImageDraw, ImageFont

LAY, OUT = sys.argv[1], sys.argv[2]
os.makedirs(f"{OUT}/frames", exist_ok=True)
W, H = 960, 540          # one pane; the game's 1920x1080 at half size
S = W / 1920.0
FPS, T = 24, 6.0         # everything loops over T
NF = int(FPS * T)
Z = 2.0                  # screen px per world unit at 1920 (measured on docs/captures/kurenai.jpg)
FLOOR_Y = 590.0          # screen row of world y = 0 at 1920
rng = np.random.default_rng(7)

def rgba(path):
    return np.array(Image.open(path).convert("RGBA")).astype(np.float32) / 255.0

sky, far, near = (rgba(f"{LAY}/kurenai_{n}.png") for n in ("sky", "far", "near"))
oldbg = rgba("assets/sprites/arena_kurenai_bg.png")
solid, thin = rgba("assets/sprites/arena_kurenai_solid.png"), rgba("assets/sprites/arena_kurenai_thin.png")
idle1, idle2 = rgba("assets/sprites/h01_idle.png"), rgba("assets/sprites/h02_idle.png")
AW, AH = sky.shape[1], sky.shape[0]

def put(dst, src, k, x, y, add=False, flip=False):
    """Draw src scaled by k with its top-left at (x, y) (pane px), alpha over dst (or added)."""
    M = np.float32([[(-k if flip else k), 0, x + (src.shape[1] * k if flip else 0)], [0, k, y]])
    w = cv2.warpAffine(src, M, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    a = w[..., 3:4]
    if add:
        dst += w[..., :3] * a
    else:
        dst[:] = dst * (1 - a) + w[..., :3] * a

# --- the game's backdrop transform (StageArt.DrawBackground) ---------------------------------------------------
BW, BH = 1920 + 80.0, 1080 + 80.0
BK = max(BW / AW, BH / AH)
def bg_xy(shift_x, shift_y):
    return (shift_x + (BW - AW * BK) * 0.5) * S, (shift_y + (BH - AH * BK) * 0.5) * S

def cam(t):
    a = 2 * math.pi * t / T
    return 110 * math.sin(a), 12 * math.sin(2 * a)

def w2s(x, y, cx, cy):
    return (960 + Z * (x - cx)) * S, (FLOOR_Y + Z * (y - cy)) * S

# --- platforms (StageArt.Place) ---------------------------------------------------------------------------------
SK = 748 / (solid.shape[1] - 2 * 125.0)
PLAT = [(solid, -374 - 125 * SK, -54 * SK, SK)]
TK = (165 + 20) / thin.shape[1]
for x0 in (-370, 205):
    PLAT.append((thin, x0 - 10, -175 - 10 * TK, TK))
SOLID_LAMPS = [(65, 183), (989, 183), (400, 203), (180, 203), (655, 201), (868, 201)]   # picture px

def draw_world(img, cx, cy, t):
    for pic, l, top, k in PLAT:
        x, y = w2s(l, top, cx, cy)
        put(img, pic, k * Z * S, x, y)
    f = int(t * 10)
    for sheet, n, fw, ax, ay, wx, flip in ((idle1, 12, 94, 57.5, 157, -160, False), (idle2, 12, 101, 59, 150, 160, True)):
        fr = sheet[:, (f % n) * fw:(f % n + 1) * fw]
        k = 100.0 / 156.0 * Z * S
        x, y = w2s(wx, 0, cx, cy)
        put(img, fr, k, x - (fw - ax if flip else ax) * k, y - ay * k, flip=flip)

# --- ambient pieces ---------------------------------------------------------------------------------------------
LAMPS = [  # (layer, x, y, size) art px of the old backdrop
    ("near", 1312, 49, 30), ("near", 1160, 124, 24), ("near", 1330, 298, 34), ("near", 173, 341, 32),
    ("near", 1127, 335, 26), ("near", 409, 352, 22), ("near", 535, 353, 18), ("near", 624, 358, 14),
    ("far", 998, 354, 12), ("far", 902, 359, 10), ("far", 711, 365, 8), ("far", 766, 370, 6)]
PHASE = rng.uniform(0, 2 * math.pi, (len(LAMPS) + len(SOLID_LAMPS), 2))

def flicker(i, t):
    a = 2 * math.pi * t / T
    return 1 + 0.10 * math.sin(5 * a + PHASE[i, 0]) + 0.06 * math.sin(13 * a + PHASE[i, 1])

yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
def glow(img, x, y, r, s, col=(1.0, 0.30, 0.20)):
    x0, x1, y0, y1 = int(max(0, x - 3 * r)), int(min(W, x + 3 * r)), int(max(0, y - 3 * r)), int(min(H, y + 3 * r))
    if x0 >= x1 or y0 >= y1:
        return
    d2 = (xx[y0:y1, x0:x1] - x) ** 2 + (yy[y0:y1, x0:x1] - y) ** 2
    g = np.exp(-d2 / (2 * r * r))[..., None] * s
    img[y0:y1, x0:x1] += g * np.array(col, np.float32)

# Rain: drops wrap over a box; speeds chosen so each drop travels a whole number of boxes in T (seamless loop).
def drops(n, box_h, laps, slant, ln, alpha, width, par):
    return dict(x=rng.uniform(0, W + 200, n), y=rng.uniform(0, box_h, n), box=box_h, vy=box_h * laps / T,
                slant=slant, ln=ln, a=alpha, w=width, par=par, laps=rng.integers(laps, laps + 2, n))
RAIN = [drops(420, H + 60, 4, 0.18, 9, 0.22, 1, 0.25), drops(110, H + 80, 6, 0.22, 20, 0.30, 1, 1.15)]

def rain(img, r, t, cx):
    over = np.zeros((H, W), np.float32)
    y = (r["y"] + r["box"] * r["laps"] * t / T) % r["box"] - 40
    x = (r["x"] - y * r["slant"] - cx * Z * S * r["par"]) % (W + 200) - 100
    for xi, yi in zip(x.astype(int), y.astype(int)):
        cv2.line(over, (xi, yi), (int(xi - r["ln"] * r["slant"]), yi + r["ln"]), 1.0, r["w"])
    img += over[..., None] * r["a"] * np.array([0.62, 0.68, 0.86], np.float32)

# Splashes on the roof's walk: (world x, world y, start time)
SPL = [(rng.uniform(-360, 360), rng.uniform(-16, 18), rng.uniform(0, T)) for _ in range(70)]
def splashes(img, t, cx, cy):
    for wx, wy, t0 in SPL:
        age = (t - t0) % T
        f = int(age * 24)
        if f > 3:
            continue
        x, y = w2s(wx, wy, cx, cy)
        x, y = int(x), int(y)
        c = np.array([0.75, 0.80, 0.95], np.float32) * (0.9 - 0.2 * f)
        pts = {0: [(0, 0)], 1: [(-1, -1), (1, -1), (0, 0)], 2: [(-2, -1), (2, -1), (-1, -2), (1, -2)], 3: [(-3, 0), (3, 0)]}[f]
        for dx, dy in pts:
            if 0 <= x + dx < W and 0 <= y + dy < H:
                img[y + dy, x + dx] = img[y + dy, x + dx] * 0.4 + c

# Mist: horizontally tileable value noise, scrolled by whole tiles over T.
def noise(w, h, cells, octaves=4):
    out = np.zeros((h, w), np.float32)
    for o in range(octaves):
        c = cells * 2 ** o
        g = rng.random((max(2, h * c // w + 2), c)).astype(np.float32)
        g = np.concatenate([g, g[:, :1]], axis=1)  # wraps horizontally
        out += cv2.resize(g, (w + w // c, h), interpolation=cv2.INTER_CUBIC)[:, :w] / 2 ** o
    out -= out.min(); out /= out.max()
    return out
MIST = [noise(W, 70, 6), noise(W, 50, 9)]
def mist(img, m, y, a, t, laps, sign):
    off = int(sign * laps * W * t / T) % W
    band = np.roll(m, off, axis=1)
    fade = np.sin(np.linspace(0, math.pi, band.shape[0]))[:, None]
    alpha = np.clip(band * 1.6 - 0.45, 0, 1) * fade * a
    y0 = int(y)
    y1 = min(H, y0 + band.shape[0])
    if y1 <= 0:
        return
    sl = slice(max(0, y0), y1)
    al = alpha[max(0, -y0):y1 - y0, :, None]
    img[sl] = img[sl] * (1 - al) + np.array([0.42, 0.38, 0.52], np.float32) * al

# Cloud wisps: the cloud bank beside the moon, lifted out with a soft alpha, drifting across with a fade.
wisp_src = sky[30:200, 930:1180].copy()
lum = wisp_src[..., :3].mean(axis=2)
wa = np.clip((lum - 0.22) / 0.12, 0, 1)
wa = cv2.GaussianBlur(wa, (0, 0), 3) * np.sin(np.linspace(0, math.pi, wa.shape[1]))[None, :] * np.sin(np.linspace(0, math.pi, wa.shape[0]))[:, None]
wisp = np.dstack([wisp_src[..., :3], wa * 0.85]).astype(np.float32)

def flash(t):  # red lightning: a double flash
    f = 0.0
    for t0, s in ((2.10, 1.0), (2.32, 0.7)):
        if t >= t0:
            f += s * math.exp(-(t - t0) / 0.09)
    return f

FONT = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
def label(img, text):
    im = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, d.textlength(text, font=FONT) + 20, 34], fill=(10, 8, 16))
    d.text((10, 5), text, fill=(240, 236, 230), font=FONT)
    return np.array(im)

for i in ([int(a) for a in os.environ['ONLY'].split(',')] if os.environ.get('ONLY') else range(NF)):
    t = i / FPS
    cx, cy = cam(t)
    # old: one picture, game parallax
    old = np.zeros((H, W, 3), np.float32)
    px = -40 + max(-40, min(40, -cx * 0.03)); py = -40 + max(-40, min(40, -cy * 0.03))
    put(old, oldbg, BK * S, *bg_xy(px, py))
    draw_world(old, cx, cy, t)
    # new: layers at their own speeds
    new = np.zeros((H, W, 3), np.float32)
    f = flash(t)
    s2 = sky.copy()
    s2[..., :3] = s2[..., :3] * (1 + f * np.array([1.6, 0.7, 0.8], np.float32)) + f * np.array([0.34, 0.02, 0.05], np.float32)
    k = BK * S
    for layer, par in ((s2, 0.06), (None, 0), (far, 0.20), ("mist", 0), (near, 0.36)):
        if layer is None:  # wisps drift right to left in front of the moon
            for j, (spd, y0) in enumerate(((1.0, 0), (1.0, 50))):
                u = ((t / T) + j * 0.5) % 1.0
                wx, wy = bg_xy(-cx * 0.06 - 40, -cy * 0.06 - 40)
                fade = math.sin(math.pi * u)
                w2 = wisp.copy(); w2[..., 3] *= fade
                put(new, w2, k, wx + (1160 - 520 * u) * k, wy + (40 + y0) * k)
            continue
        if isinstance(layer, str):
            mist(new, MIST[0], bg_xy(0, -40 - cy * 0.2)[1] + 330 * k, 0.55, t, 1, 1)
            continue
        lx, ly = bg_xy(-40 - cx * par, -40 - cy * par)
        L = layer
        if layer is far and f > 0:
            L = far.copy(); L[..., :3] *= 1 + 0.5 * f
        if layer is near and f > 0:
            L = near.copy(); L[..., :3] *= 1 + 0.25 * f
        put(new, L, k, lx, ly)
        for j, (lname, ax, ay, sz) in enumerate(LAMPS):
            if (lname == "far") == (layer is far) and layer is not s2:
                fl = flicker(j, t)
                glow(new, lx + ax * k, ly + ay * k, sz * k * 1.4, 0.40 * fl)
                glow(new, lx + ax * k, ly + ay * k, sz * k * 0.45, 0.30 * (fl - 0.85))
    rain(new, RAIN[0], t, cx)
    mist(new, MIST[1], w2s(0, 10, cx, cy)[1] + 40, 0.35, t, 2, -1)
    draw_world(new, cx, cy, t)
    for j, (ax, ay) in enumerate(SOLID_LAMPS):
        x, y = w2s(PLAT[0][1] + ax * SK, PLAT[0][2] + ay * SK, cx, cy)
        fl = flicker(len(LAMPS) + j, t)
        glow(new, x, y, 30 * Z * S, 0.38 * fl)
    splashes(new, t, cx, cy)
    rain(new, RAIN[1], t, cx)
    new *= 1 + 0.12 * f
    a = label(old, "Before: one picture")
    b = label(new, "New: layers + rain, lanterns, clouds, lightning")
    Image.fromarray(np.vstack([a, np.full((8, W, 3), 12, np.uint8), b])).save(f"{OUT}/frames/{i:04d}.png")
print("frames", NF)
