"""Write the layered Kurenai and Lunaire into assets/sprites/ for the game (Game/ArenaLayers.cs draws them).

Run the cuts first (kurenai_cut.py, lunaire_cut.py, lunaire_pieces.py), then:
  python3 tools/maps2d/export_game.py <kurenai_cut_dir> <lunaire_cut_dir> <lunaire_pieces_dir> <old_lunaire_bg.png>
from the repo root. Layers keep the backdrop's 1376 x 768 picture px; the ambience pictures are baked here, the game
only moves and fades them.
"""
import sys, math, shutil
import numpy as np, cv2
from PIL import Image

KUR, LUN, PCS, OLD_BG = sys.argv[1:5]
OUT = "assets/sprites"
rng = np.random.default_rng(5)

def load(p):
    return np.array(Image.open(p).convert("RGBA")).astype(np.float32) / 255.0

def save(name, a):
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(f"{OUT}/{name}.png", optimize=True)

def window(h, w):
    return np.sin(np.linspace(0, math.pi, h))[:, None] * np.sin(np.linspace(0, math.pi, w))[None, :]

def wisp(sky, y0, y1, x0, x1, lo, blur, k):
    """A cloud bank lifted out of the sky with a soft alpha, to drift in front of it."""
    src = sky[y0:y1, x0:x1, :3]
    a = np.clip((src.mean(axis=2) - lo) / 0.12, 0, 1)
    a = cv2.GaussianBlur(a, (0, 0), blur) * window(*a.shape) * k
    return np.dstack([src, a])

# --- Kurenai ------------------------------------------------------------------------------------------------------
for n in ("sky", "far", "near"):
    shutil.copy(f"{KUR}/kurenai_{n}.png", f"{OUT}/arena_kurenai_{n}.png")
ksky = load(f"{KUR}/kurenai_sky.png")
save("arena_kurenai_wisp", wisp(ksky, 30, 200, 930, 1180, 0.22, 3, 0.85))

def rain(n, ln, width, alpha, slant):
    """A 512 px tile of rain streaks that wraps both ways (2 texture px per screen unit)."""
    S = 512
    m = np.zeros((S, S), np.float32)
    for _ in range(n):
        x, y = rng.uniform(0, S, 2)
        for ox in (-S, 0, S):
            for oy in (-S, 0, S):
                p0 = (int(x + ox), int(y + oy))
                p1 = (int(x + ox - ln * slant), int(y + oy + ln))
                cv2.line(m, p0, p1, 1.0, width)
    col = np.array([0.62, 0.68, 0.86], np.float32)
    return np.dstack([np.broadcast_to(col, (S, S, 3)), m * alpha])

save("amb_kurenai_rain_far", rain(30, 24, 2, 0.22, 0.18))
save("amb_kurenai_rain_near", rain(8, 54, 3, 0.30, 0.22))

def noise(w, h, cells, octaves=4):
    out = np.zeros((h, w), np.float32)
    for o in range(octaves):
        c = cells * 2 ** o
        g = rng.random((max(2, h * c // w + 2), c)).astype(np.float32)
        g = np.concatenate([g, g[:, :1]], axis=1)  # wraps horizontally
        out += cv2.resize(g, (w + w // c, h), interpolation=cv2.INTER_CUBIC)[:, :w] / 2 ** o
    out -= out.min()
    return out / out.max()

mist = noise(1272, 93, 6)
ma = np.clip(mist * 1.6 - 0.45, 0, 1) * np.sin(np.linspace(0, math.pi, 93))[:, None] * 0.55
save("amb_kurenai_mist", np.dstack([np.broadcast_to(np.array([0.42, 0.38, 0.52], np.float32), (93, 1272, 3)), ma]))

# Roof splash: 4 frames of 7 x 4 px (world units in the game), drawn at 2x.
SPL = [[(3, 2)], [(2, 1), (4, 1), (3, 2)], [(1, 1), (5, 1), (2, 0), (4, 0)], [(0, 2), (6, 2)]]
sheet = np.zeros((8, 56, 4), np.float32)
for f, pts in enumerate(SPL):
    for x, y in pts:
        sheet[y * 2:y * 2 + 2, f * 14 + x * 2:f * 14 + x * 2 + 2] = [0.75, 0.80, 0.95, 0.9 - 0.2 * f]
save("amb_splash", sheet)

# Glows (bilinear, no mips: *_glow.png): a soft round light for lanterns and the moon, a spark for the motes.
yy, xx = np.mgrid[0:128, 0:128].astype(np.float32) - 63.5
g = np.exp(-(xx ** 2 + yy ** 2) / (2 * (128 / 6.0) ** 2))
save("amb_lamp_glow", np.dstack([np.ones((128, 128, 3), np.float32), g]))
yy, xx = np.mgrid[0:16, 0:16].astype(np.float32) - 7.5
m = np.exp(-(xx ** 2 + yy ** 2) / (2 * 3.0 ** 2)) * 0.5
m[7:9, 7:9] = 1.0
save("amb_mote_glow", np.dstack([np.ones((16, 16, 3), np.float32), m]))

# --- Lunaire ------------------------------------------------------------------------------------------------------
shutil.copy(f"{LUN}/lunaire_sky.png", f"{OUT}/arena_lunaire_sky.png")
shutil.copy(f"{LUN}/lunaire_mid.png", f"{OUT}/arena_lunaire_mid.png")
near = load(f"{LUN}/lunaire_near.png")
left, right = near.copy(), near.copy()
left[:, 688:, 3] = 0
right[:, :688, 3] = 0
save("arena_lunaire_nearl", left)   # the two near islands bob apart
save("arena_lunaire_nearr", right)
lsky = load(f"{LUN}/lunaire_sky.png")
save("arena_lunaire_wisp", wisp(lsky, 360, 470, 560, 900, 0.62, 2.5, 0.8))
for n in ("thin", "small"):
    shutil.copy(f"{PCS}/arena_lunaire_{n}.png", f"{OUT}/arena_lunaire_{n}.png")
shutil.copy(OLD_BG, f"{OUT}/arena_lunaire_bg.png")  # menus show the whole old picture again

# Stars: the sky's small bright points above the islands (not the moon), in 3 groups that twinkle on their own beats.
L = lsky[..., :3].mean(axis=2)
peak = (L > 0.80) & (L >= cv2.dilate(L, np.ones((3, 3), np.uint8)))
peak[360:] = False
py, px = np.mgrid[0:768, 0:1376]
peak &= (px - 940) ** 2 + (py - 150) ** 2 > 150 ** 2
stars = np.argwhere(peak)
stars = stars[rng.permutation(len(stars))[:150]]
gy, gx = np.mgrid[0:360, 0:1376].astype(np.float32)
for i in range(3):
    a = np.zeros((360, 1376), np.float32)
    for y, x in stars[i::3]:
        y0, y1, x0, x1 = max(0, y - 6), min(360, y + 7), max(0, x - 6), min(1376, x + 7)
        a[y0:y1, x0:x1] = np.maximum(a[y0:y1, x0:x1], 0.6 * np.exp(-((gx[y0:y1, x0:x1] - x) ** 2 + (gy[y0:y1, x0:x1] - y) ** 2) / (2 * 1.9 ** 2)))
    save(f"arena_lunaire_stars{i + 1}", np.dstack([np.broadcast_to(np.array([1.0, 0.92, 1.0], np.float32), (360, 1376, 3)), a]))
print("stars", len(stars))
