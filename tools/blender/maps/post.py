# Pixel-art post for maps.py renders: banded light, stepped depth fog, painted sky, outlines, pixel bloom,
# palette cut, x3 nearest upscale; then the real fighter sprites on top for scale.
# Run: python3 -I post.py <concept> <render_dir> <sprites_dir> <out_dir>
import sys, json, math, random
import numpy as np
import OpenEXR
from PIL import Image, ImageDraw, ImageFilter

NAME, D, SPR, OUT = sys.argv[1:5]
meta = json.load(open(f"{D}/{NAME}.json"))
ch = {}
for p in OpenEXR.File(f"{D}/{NAME}.exr").parts:
    ch.update(p.channels)
comb = ch["ViewLayer.Combined"].pixels.astype(np.float64)
Z = ch["ViewLayer.Depth.Z"].pixels.astype(np.float64)
IDX = ch["ViewLayer.Object Index.X"].pixels
ALB = ch["ViewLayer.Diffuse Color"].pixels[..., :3].astype(np.float64)
NRM = np.stack([ch["ViewLayer.Normal." + a].pixels for a in "XYZ"], -1).astype(np.float64)
H, W = Z.shape
A = comb[..., 3]
RGB = comb[..., :3] / np.maximum(A, 1e-4)[..., None]

LOOK = {  # exposure, light band size (stops), outline depth limit, palette size
    "sakura": dict(expo=1.0, step=0.55, oline=34, colors=112),
    "falls": dict(expo=1.1, step=0.55, oline=30, colors=112),
    "bloodmoon": dict(expo=1.6, step=0.6, oline=40, colors=96),
    "lunaire": dict(expo=1.25, step=0.8, oline=34, colors=64, crease=False),
}["lunaire" if NAME.startswith("layer_") else NAME.split("_")[0]]
LAYER = NAME.startswith("layer_")  # a cloud layer for the game: no sky, alpha kept, native size
LUN = LAYER or NAME.startswith("lunaire")
F = 1920 // W  # upscale to 1920 px wide


def hx(s):
    s = s.lstrip("#")
    return np.array([int(s[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def lum(c):
    return c[..., 0] * 0.2126 + c[..., 1] * 0.7152 + c[..., 2] * 0.0722


# 1. light in bands: keep the light's hue, step its brightness
L = RGB / np.maximum(ALB, 0.03)
lL = np.maximum(lum(L), 1e-4)
q = 2.0 ** (np.round(np.log2(lL) / LOOK["step"]) * LOOK["step"])
col = ALB * L * (q / lL)[..., None]
flat = lum(ALB) < 0.03                       # emission and metal: no albedo to band against
col[flat] = RGB[flat]
hot = np.clip(lum(col) - 1.0, 0, None)         # what will bloom
col *= LOOK["expo"]


def tone(c):
    k = 0.75
    return np.where(c < k, c, k + (1 - k) * (1 - np.exp(-(c - k) / (1 - k))))


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


col = srgb(tone(col))

# 2. stepped depth fog (reads as parallax layers)
f = 1 - np.exp(-np.maximum(Z - meta["d0"], 0) / meta["fogk"])
f = np.floor(f * 7) / 7 * 0.9
col = col * (1 - f[..., None]) + hx(meta["fog"]) * f[..., None]

# 3. outlines on near silhouettes: the front pixel of a depth or object break gets a dark line
edge = np.zeros((H, W), bool)
near = (A > 0.5) & (Z < LOOK["oline"])
for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
    zn = np.roll(Z, (dy, dx), (0, 1))
    an = np.roll(A, (dy, dx), (0, 1))
    idn = np.roll(IDX, (dy, dx), (0, 1))
    edge |= near & ((an < 0.5) | ((idn != IDX) & (zn > Z * 1.04 + 0.25)) | (zn > Z * 1.08 + 0.6))
crease = np.zeros((H, W), bool)
for dy, dx in ((1, 0), (0, 1)):
    nn = np.roll(NRM, (dy, dx), (0, 1))
    crease |= near & (np.sum(NRM * nn, -1) < 0.45) & (np.roll(A, (dy, dx), (0, 1)) > 0.5)
crease &= ~edge
if not LOOK.get("crease", True):  # small voxels: a line at every block step reads as contour stripes
    crease[:] = False
col[crease] = col[crease] * 0.72
col[edge] = col[edge] * np.array([0.42, 0.36, 0.48]) + np.array([0.02, 0.0, 0.04])

# 4. painted sky with ordered dither, behind everything
hy = meta["horizon_y"]
ys = np.arange(H, dtype=np.float64)
top, mid, hor, below = (hx(meta[k]) for k in ("top", "mid", "horizon", "below"))
sky = np.empty((H, 3))
for i, y in enumerate(ys):
    if y < hy * 0.55:
        t = y / (hy * 0.55); sky[i] = top * (1 - t) + mid * t
    elif y < hy:
        t = (y - hy * 0.55) / (hy * 0.45); sky[i] = mid * (1 - t) + hor * t
    else:
        # a long fall into the dark: gaps between cloud layers read as depth, not as flat holes, even zoomed out
        t = min(1.0, (y - hy) / (H - hy)) ** 0.7; sky[i] = hor * (1 - t) + below * t
sky = np.repeat(sky[:, None, :], W, axis=1)
bayer = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0 - 0.5
sky = np.clip(np.round(sky * 18 + np.tile(bayer, (H // 4 + 1, W // 4 + 1))[:H, :W, None]) / 18, 0, 1)
rng = random.Random(NAME)
if NAME.split("_")[0] in ("bloodmoon", "lunaire"):  # stars
    for n in range(120 if NAME.startswith("bloodmoon") else 380):
        x, y = rng.randrange(W - 1), rng.randrange(int(hy * 0.9))
        a_ = rng.uniform(0.35, 0.9)
        sky[y, x] = sky[y, x] * (1 - a_) + a_ * np.array([1.0, 0.9, 0.97])
        if n % 25 == 0:  # a few bright twinkles
            sky[y, x + 1] = sky[max(y - 1, 0), x] = sky[y, x]
if NAME.startswith("lunaire"):  # a sparse milky way (dense dots read as dust)
    for n in range(300):
        t = rng.random()
        x = int(W * (0.08 + 0.62 * t) + rng.gauss(0, W * 0.035))
        y = int(hy * (0.05 + 0.9 * t) * 0.9 + rng.gauss(0, hy * 0.06))
        if 0 <= x < W and 0 <= y < hy:
            sky[y, x] = sky[y, x] * 0.7 + 0.3 * np.array([0.85, 0.75, 0.95])
if "sun" in meta:  # big low sun with a soft halo, behind everything
    sx, sy, sr, sc = meta["sun"]
    if sr < 1:  # given as fractions of the width
        sy, sr = sy * W, sr * W
    yy, xx = np.mgrid[0:H, 0:W]
    dd = np.hypot(xx - sx * W, yy - (hy + sy))
    reach, k = (1.5, 0.5) if NAME.startswith("lunaire") else (3.5, 0.55)
    halo = np.clip(1 - (dd - sr) / (sr * reach), 0, 1) ** 2 * k
    halo = np.floor(halo * 6) / 6
    sky = sky * (1 - halo[..., None]) + hx(sc) * halo[..., None]
    sky[dd <= sr] = hx(sc)
    if NAME.startswith("lunaire"):  # soft grey-pink seas on the moon, dithered edges
        th = np.tile(bayer + 0.5, (H // 4 + 1, W // 4 + 1))[:H, :W]
        mar = np.zeros((H, W))
        for (ox, oy, rx, ry) in ((-0.38, -0.12, 0.36, 0.5), (-0.1, 0.42, 0.26, 0.16), (0.4, 0.2, 0.2, 0.16),
                                 (0.18, -0.48, 0.14, 0.1)):
            e = ((xx - (sx * W + ox * sr)) / (rx * sr)) ** 2 + ((yy - (hy + sy + oy * sr)) / (ry * sr)) ** 2
            mar = np.maximum(mar, np.clip(1.25 - e, 0, 1))
        sea = (dd <= sr) & ((mar > 0.45) | (mar > 0.2 + th * 0.25))  # solid seas, dithered only at the rim
        sky[sea] = sky[sea] * 0.88 + hx("#cd96d3") * 0.1
if not LAYER:
    Image.fromarray((sky * 255 + 0.5).astype(np.uint8)).resize((W * F, H * F), Image.NEAREST).save(f"{OUT}/{NAME}_sky.png")
    a = np.clip((A - 0.15) / 0.7, 0, 1)[..., None]
    col = col * a + sky * (1 - a)

if NAME.startswith("lunaire"):  # floating glowing motes, Minecraft Dungeons style
    for n in range(30):
        x, y = rng.randrange(2, W - 2), rng.randrange(int(H * 0.12), H - 2)
        c = np.array(rng.choice([(1.0, 0.66, 0.94), (0.8, 0.64, 1.0), (1.0, 0.8, 0.55)]))
        col[y, x] = c
        hot[y, x] = 1.2
        if n % 2 == 0:
            col[y, x + 1] = col[y + 1, x] = c * 0.8
            hot[y, x + 1] = hot[y + 1, x] = 0.8

# 5. pixel bloom from lamps, glowing seams, the moon
glow = np.clip(hot, 0, 3)[..., None] * np.clip(col, 0, 1)
gim = Image.fromarray((np.clip(glow, 0, 1) * 255).astype(np.uint8))
g1 = np.asarray(gim.filter(ImageFilter.GaussianBlur(2)), np.float64) / 255
g2 = np.asarray(gim.filter(ImageFilter.GaussianBlur(7)), np.float64) / 255
gl = np.clip(g1 * 1.1 + g2 * 0.9, 0, 1)
if LUN:  # pixel-art glow: a few flat rings, not a soft haze
    gl = np.floor(np.clip(g1 * 1.2 + g2 * 0.4, 0, 1) * 4) / 4
col = 1 - (1 - col) * (1 - gl)   # screen blend

# 6. small life: petals, spray, embers, lightning
img = Image.fromarray((np.clip(col, 0, 1) * 255 + 0.5).astype(np.uint8))
dr = ImageDraw.Draw(img)
if NAME == "sakura":
    for _ in range(70):
        x, y = rng.randrange(W), rng.randrange(int(H * 0.85))
        dr.rectangle((x, y, x + 1, y), fill=(255, 196, 222)); dr.point((x + 1, y + 1), fill=(232, 128, 172))
if NAME == "falls":
    for _ in range(90):
        x, y = rng.gauss(W / 2, 40), rng.uniform(H * 0.55, H)
        dr.point((x, y), fill=(235, 255, 250))
if NAME == "bloodmoon":
    for _ in range(60):
        x, y = rng.randrange(W), rng.randrange(int(H * 0.3), H)
        dr.point((x, y), fill=rng.choice([(255, 120, 60), (255, 190, 90), (255, 70, 50)]))
    x, y = W * 0.78, 6.0  # one red bolt in the storm
    pts = [(x, y)]
    while y < hy * 0.95:
        x += rng.uniform(-7, 7); y += rng.uniform(4, 9); pts.append((x, y))
    gl = Image.new("RGB", img.size)
    ImageDraw.Draw(gl).line(pts, fill=(255, 40, 60), width=3)
    gl = gl.filter(ImageFilter.GaussianBlur(3))
    img = Image.fromarray(np.clip(np.asarray(img, np.int32) + np.asarray(gl, np.int32), 0, 255).astype(np.uint8))
    dr = ImageDraw.Draw(img)
    dr.line(pts, fill=(255, 120, 130), width=1)

# 7. palette cut, then x3 nearest (640x360 -> 1920x1080)
if LUN:  # small palette, plus 16 colours for the rare non-purple accents (lamps, moss, torii)
    base = img.quantize(colors=LOOK["colors"], method=Image.Quantize.MEDIANCUT).getpalette()[:LOOK["colors"] * 3]
    hsv = np.asarray(img.convert("HSV")).astype(int)
    acc = np.asarray(img)[((hsv[..., 1] > 70) & ((hsv[..., 0] < 170) | (hsv[..., 0] > 235))) | (hot > 0.05)]
    accp = Image.fromarray(acc.reshape(1, -1, 3)).quantize(colors=16, method=Image.Quantize.MEDIANCUT).getpalette()[:48]
    pal = Image.new("P", (1, 1))
    pal.putpalette((base + accp) + (base[:3] * 256)[:768 - len(base) - len(accp)])
    img = img.quantize(palette=pal, dither=Image.Dither.NONE).convert("RGB")
else:
    img = img.quantize(colors=LOOK["colors"], method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
if LAYER:
    rgba = np.concatenate([np.asarray(img), ((A > 0.5) * 255).astype(np.uint8)[..., None]], -1)
    Image.fromarray(rgba).save(f"{OUT}/{NAME}.png")
    print("ok", NAME, img.size)
    sys.exit()
big = img.resize((W * F, H * F), Image.NEAREST)
big.save(f"{OUT}/{NAME}_map.png")

# 8. the real fighters (idle frame 0) for scale: Hakuen left facing right, 02 right facing left
SHEETS = {"h01": (94, 158, 57.5, 157.0), "p02": (124, 148, 75.0, 147.0)}
for (key, flip), fi in zip((("h01", False), ("p02", True)), meta["fighters"]):
    cw, chh, ax, ay = SHEETS[key]
    cell = Image.open(f"{SPR}/{key}_idle.png").convert("RGBA").crop((0, 0, cw, chh))
    if flip:
        cell = cell.transpose(Image.FLIP_LEFT_RIGHT); ax = cw - ax
    k = (fi["foot"][1] - fi["head"][1]) * F / 156.0
    cell = cell.resize((round(cw * k), round(chh * k)), Image.NEAREST)
    fx, fy = fi["foot"][0] * F, fi["foot"][1] * F
    sh = Image.new("RGBA", big.size)
    ImageDraw.Draw(sh).ellipse((fx - 34 * k, fy - 7 * k, fx + 34 * k, fy + 7 * k), fill=(10, 5, 20, 90))
    big.paste(sh, (0, 0), sh)
    big.paste(cell, (round(fx - ax * k), round(fy - ay * k)), cell)
big.save(f"{OUT}/{NAME}_mock.png")
print("ok", NAME, big.size)
