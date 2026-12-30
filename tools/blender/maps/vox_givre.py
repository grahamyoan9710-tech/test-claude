# Citadelle de Givre as a block set (see voxset.py): a fortress rampart under a dusk sky with an aurora.
# Layout (Core/Stage.cs): Solid(-313, 313, 0, 60), Thin(-300, -120, -150), Thin(120, 300, -150), Thin(-90, 90, -290).
# The fight floor is the rampart's snowy walkway; a crenellated wall with a red coping stands behind it; the ledges are
# snowy log rafts with icicles. Around it: the citadel's walls and pagoda towers on snowy cliffs (right), pines on a rock
# spur (left), a valley of mist, snowy mountains.
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import voxset as V
from voxset import Grid, B, box, tube, blob, fbm, tex, pick, cellrand, seg_d

PALETTE = {
    "tile":    ("tile",    ["#a49cc0", "#b4acce", "#c4bcdc"], 0),          # pavers, cool violet-grey
    "snow":    ("moss",    ["#c8d6f2", "#d8e4f8", "#e6eefc", "#f4f8ff"], 0),
    "brick":   ("brick",   ["#c09aa0", "#d0aaae", "#dcbaba"], 0),          # rose-cream walls in the dusk light
    "rune":    ("rune",    ["#5a5a8c"], 1.6),
    "trim":    ("trim",    ["#6a4a5e", "#7a586c"], 0),
    "rock":    ("rock",    ["#2a2236", "#382c44", "#483854", "#584664", "#6a5676"], 0),
    "ice":     ("vine",    ["#8ccaea", "#b4e2f8"], 0.5),                   # icicles
    "crystal": ("crystal", ["#4cc4f0", "#9ae8ff"], 1.0),
    "wood":    ("wood",    ["#a42438", "#bc3048", "#d24058"], 0),          # lacquered pillars
    "dark":    ("rock",    ["#1a1624", "#262032"], 0),
    "rope":    ("rope",    ["#c8b28e", "#e0ccaa"], 0),
    "stone":   ("stone",   ["#8a8098", "#9a90a8", "#aaa0b8"], 0),
    "roof":    ("roof",    ["#7a2030", "#922a3c"], 0),                     # red-brown roof tiles
    "shoji":   ("paper",   ["#ffc070"], 0.9),
    "lamp":    ("lamp",    ["#ff9a3a"], 0.55),
    "log":     ("plank",   ["#5a3a34", "#6c4840", "#7e5848"], 0),
    "cloth":   ("cloth",   ["#b02838"], 0),
    "gold":    ("trim",    ["#e4b450"], 0.4),
    "plaster": ("stone",   ["#e2d4cc", "#ece0d8"], 0),
    "pine":    ("rock",    ["#14383e", "#1c4648", "#245652", "#2e665c"], 0),
    "inlay":   ("inlay",   ["#48b4e8", "#78d4ff"], 1.2),
    "cloud":   ("cloud",   ["#28366e", "#30407e", "#3c4c8e", "#4a5a9c", "#5c68a8", "#7276b2", "#8c84ba", "#a892c0",
                            "#c4a2c2", "#dcb4c2", "#f0c8c4"], 0.15),        # blue valley shadow to peach tops
    "_rune": "#86ecff", "_flower": "#ffffff", "_bud": "#e8fbff",
}
SNOWY = ("rock", "roof", "brick", "trim", "log", "stone", "pine", "dark", "wood", "plaster")


def snowcap(g, seed, depth=1, names=SNOWY, cover=0.0):
    """Snow on every cube of these kinds with open air above (and the depth - 1 cubes under it); cover > 0 leaves bare
    patches where a noise is under it."""
    c = g.c
    depth = max(1, int(round(depth * g.k / g.b)))   # depth counts layout cubes
    kind = np.isin(c, np.concatenate([V.IDX[n] for n in names]))
    top = kind.copy()
    top[:, :, :-1] &= c[:, :, 1:] == 0
    if g.k > g.b:   # fine blocks: snow only on ledges, not on every pixel-size bump (it read as white noise)
        near = lambda a, ax, s: np.roll(a, s, ax) | np.roll(np.roll(a, s, ax), 1, 2) | np.roll(np.roll(a, s, ax), -1, 2)
        n = sum(near(top, ax, s).astype(np.uint8) for ax in (0, 1) for s in (1, -1))
        top &= n >= 3
    sel = top.copy()
    for d in range(1, depth):
        sel[:, :, :-d] |= top[:, :, d:] & kind[:, :, :-d]
    idx = np.argwhere(sel)
    if not len(idx):
        return
    P = g.lo + (idx + 0.5) * g.b
    keep = fbm(P[:, 0], P[:, 1], P[:, 2], 0.6, seed) >= cover if cover else np.ones(len(idx), bool)
    idx, P = idx[keep], P[keep]
    c[idx[:, 0], idx[:, 1], idx[:, 2]] = pick(0.35 + 0.65 * cellrand(P[:, 0], P[:, 1], P[:, 2], seed), "snow")


def icicle(g, x, y, z, L, r, seed):
    """A tapering icicle hanging from (x, y, z)."""
    def fn(X, Y, Z):
        t = np.clip((z - Z) / L, 0, 1)
        d = np.hypot(X - x, Y - y)
        return np.where((Z <= z) & (Z >= z - L) & (d <= r * (1 - t) + g.k * 0.3), pick(cellrand(X, Y, Z, seed), "ice"), 0)
    g.put((x - r - g.k, y - r - g.k, z - L - g.k), (x + r + g.k, y + r + g.k, z + g.k), fn)


def icicles(g, rnd, x0, x1, y, z, n, lmax, seed):
    for i in range(n):
        icicle(g, rnd.uniform(x0, x1), y + rnd.uniform(-0.05, 0.05), z, rnd.uniform(0.25, 1.0) * lmax,
               g.k * rnd.uniform(1.1, 1.8), seed + i)


def torch(g, x, y, z, seed, w=60.0):
    """A wall torch: an iron cup with a flame block."""
    b = g.u
    box(g, x - b, x + b, y - b, y + b, z, z + b, "dark", seed)
    box(g, x - b / 2, x + b / 2, y - b / 2, y + b / 2, z + b, z + 2.5 * b, "lamp", seed)
    V.LIGHTS.append(((x, y - 0.3, z + 0.25), "#ff9a40", w))


def banner(g, x, y, z_top, h, seed):
    """A red cloth banner with a gold emblem, hung flat on a wall face at y."""
    b = g.k
    def fn(X, Y, Z):
        zz = z_top - Z
        notch = zz > h - 0.12 * (1 - np.abs((X - x) / 0.14))
        emblem = np.hypot(X - x, zz - h * 0.38) < 0.07
        return np.where(~notch & (zz >= 0), np.where(emblem, V.IDX["gold"][0], V.IDX["cloth"][0]), 0)
    g.put((x - 0.15, y - b, z_top - h), (x + 0.15, y, z_top), fn)
    box(g, x - 0.18, x + 0.18, y - b, y, z_top, z_top + b, "gold", seed)


# ------------------------------------------------------------------ the fight floor
SX, SY0, SY1 = 3.13, -1.3, 1.2


def rampart(g, seed=11):
    """Solid(-313, 313, 0, 60): paved walkway with snow drifts, a brick front with ice runes, banners and torches; a
    brick wall with a red tiled coping behind; under it more wall, then a heap of snowy boulders hung with icicles."""
    b = g.u
    x0, x1, y0, y1 = -SX, SX, SY0, SY1
    rnd = random.Random(seed)
    for i, cx in enumerate(np.linspace(-SX + 0.35, SX - 0.35, 7)):   # boulders first: the floor is carved clear of them
        rz = 0.55 + 0.7 * (1 - (cx / SX) ** 2) + rnd.uniform(0, 0.3)
        blob(g, (cx, rnd.uniform(-0.6, 0.6), -1.1 - rz * 0.4), (rnd.uniform(0.5, 0.75), 1.0, rz), "rock", seed + 20 + i,
             amp=0.3, s=0.45)
        blob(g, (cx + rnd.uniform(-0.3, 0.3), rnd.uniform(-0.8, -0.3), -0.75), (0.42, 0.42, 0.36), "rock", seed + 40 + i,
             amp=0.3, s=0.3)
    g.put((-4.5, -2.5, -6 * b), (4.5, 2.5, 1.0), lambda X, Y, Z: np.full(X.shape, 255))

    def under(X, Y, Z):
        e = np.minimum.reduce([X - (x0 + 0.12), (x1 - 0.12) - X, Y - (y0 + 0.12), (y1 - 0.12) - Y])
        sag = 0.5 * fbm(X, 0 * Y, 0 * Z, 0.9, seed + 9)
        return np.where((e > 0) & (Z > -1.15 - sag), pick(tex(X, Y, Z, seed + 10, 0.8), "brick"), 0)
    g.put((x0, y0, -2.0), (x1, y1, -6 * b), under)

    def fn(X, Y, Z):
        kz = np.floor(-Z / b).astype(int)
        e = np.minimum.reduce([X - x0, x1 - X, Y - y0, y1 - Y])
        ein = np.floor(e / b).astype(int)
        body = (kz >= 0) & (kz <= 5) & (e > 0)
        t = tex(X, Y, Z, seed, 0.8)
        out = pick(t, "brick")
        u = np.floor((np.where((Y - y0 < b) | (y1 - Y < b), X, Y) + 20) / b).astype(int)
        out = np.where((kz == 3) & (ein == 0) & (u % 3 == 1), V.IDX["rune"][0], out)
        out = np.where((kz == 0) | (kz == 5), pick(t, "trim"), out)
        drift = fbm(X, Y, 0 * Z, 0.5, seed + 1) + 0.3 * np.clip(1 - (y1 - Y) / 0.5, 0, 1)   # snow piles up at the back
        tops = np.where(drift > 0.68, pick(cellrand(X, Y, Z, seed), "snow"), pick(np.where(ein < 1, 0.8 + 0.2 * t, t * 0.85), "tile"))
        ring = np.abs(np.hypot(X / 1.5, Y / 0.75) - 1) * 0.75 < b * 0.55   # a frost crest inlaid in the pavers
        ring |= ((np.abs(X) < b * 0.6) & (np.abs(Y) < 0.75)) | ((np.abs(Y) < b * 0.6) & (np.abs(X) < 1.5))
        tops = np.where(ring & (np.hypot(X / 1.5, Y / 0.75) < 1.05), pick(t, "inlay"), tops)
        out = np.where(kz == 0, tops, out)
        return np.where(body, out, 0)
    g.put((x0, y0, -6 * b), (x1, y1, 0), fn)

    def wall(X, Y, Z):   # behind the fighters: bricks with recessed crenels, a red tiled coping
        inside = (np.abs(X) < SX) & (Y >= y1) & (Y < y1 + 0.36) & (Z >= 0) & (Z < 0.54)
        crenel = (np.floor((X + 20) / 0.36).astype(int) % 2 == 0) & (Z > 0.3) & (Y < y1 + b)
        t = tex(X, Y, Z, seed + 3, 0.6)
        out = np.where((Z > 0.24) & (Z < 0.3), pick(t, "trim"), pick(t, "brick"))
        cap = (np.abs(X) < SX + 0.08) & (Y >= y1 - 0.08) & (Y < y1 + 0.44) & (Z >= 0.54) & (Z < 0.66)
        return np.where(cap, pick(t, "roof"), np.where(inside & ~crenel, out, 0))
    g.put((-SX - 0.1, y1 - 0.1, 0), (SX + 0.1, y1 + 0.5, 0.7), wall)
    for x in (-1.9, 1.9):
        banner(g, x, y0, -0.1, 0.45, seed + 7)
    for x in (-0.75, 0.75):
        torch(g, x, y0 - 0.06, -0.38, seed + 8)
    icicles(g, rnd, x0 + 0.1, x1 - 0.1, y0 + 0.05, -6 * b, 14, 0.45, seed + 60)
    snowcap(g, seed + 70, depth=2, names=("rock",))
    snowcap(g, seed + 71, depth=1, names=("roof",))
    for i in range(10):
        x = rnd.uniform(-2.6, 2.6)
        icicle(g, x, rnd.uniform(-1.0, -0.5), -1.6 - rnd.uniform(0, 0.6), rnd.uniform(0.3, 0.7), g.k * 1.6, seed + 80 + i)


def raft(g, x0, x1, z, seed):
    """A floating ledge (Thin, top at z): logs bound with rope, snow on top, icicles under."""
    r, ys = 0.13, np.linspace(-0.42, 0.62, 4)
    for i, y in enumerate(ys):
        a, bb = x0 - 0.05 + 0.04 * (i % 2), x1 + 0.05 - 0.04 * ((i + 1) % 2)
        def fn(X, Y, Z, y=y, a=a, bb=bb):
            d = np.hypot(Y - y, Z - (z - r))
            end = (X - a < g.k) | (bb - X < g.k)   # the cut ends show a lighter ring
            return np.where((d <= r) & (X >= a) & (X <= bb), np.where(end, V.IDX["log"][2], pick(tex(X, Y, Z, seed, 0.4), "log")), 0)
        g.put((a, y - r, z - 2 * r), (bb, y + r, z), fn)
    for xx in (x0 + 0.22, x1 - 0.22):
        def band(X, Y, Z, xx=xx):
            return np.where((np.abs(X - xx) < g.k) & (Y > ys[0] - r - g.k) & (Y < ys[-1] + r + g.k) & (Z > z - 2 * r - g.k)
                            & (Z < z + g.k) & ((Z > z - g.k) | (Z < z - 2 * r + g.k) | (Y < ys[0] - r + g.k) | (Y > ys[-1] + r - g.k)),
                            pick(tex(X, Y, Z, seed + 1, 0.2), "rope"), 0)
        g.put((xx - 2 * g.k, ys[0] - r - 2 * g.k, z - 2 * r - 2 * g.k), (xx + 2 * g.k, ys[-1] + r + 2 * g.k, z + 0.0), band)
    rnd = random.Random(seed)
    icicles(g, rnd, x0 + 0.05, x1 - 0.05, ys[0] - 0.02, z - r, 7, 0.4, seed + 3)


# ------------------------------------------------------------------ the citadel
def curtain(g, x0, x1, y, z0, z1, seed, depth=0.5, windows=True):
    """A thick crenellated wall from x0 to x1 at depth y, standing from z0 to z1."""
    b = g.u
    def fn(X, Y, Z):
        mer = np.floor((X + 40) / (3 * b)).astype(int) % 2 == 0
        inside = (Y >= y) & (Y < y + depth) & (Z >= z0) & ((Z < z1) | (mer & (Z < z1 + 2 * b)))
        t = tex(X, Y, Z, seed, 0.7)
        out = pick(t, "brick")
        out = np.where((Z > z1 - 1.5 * b) & (Z < z1), pick(t, "trim"), out)
        if windows:
            win = (np.floor((X + 40) / 0.9).astype(int) % 2 == 0) & (np.abs((X + 40) % 0.9 - 0.45) < b * 0.6) & \
                  (np.abs(Z - (z1 - 0.45)) < b) & (Y < y + b)
            out = np.where(win, V.IDX["shoji"][0], out)
        return np.where(inside, out, 0)
    g.put((x0, y, z0), (x1, y + depth, z1 + 2 * b), fn)


def flared_roof(g, cx, cy, zb, hx, inner, H, seed, lift=0.14):
    """A tiled roof skirt two cubes thick: from the eaves (half width hx, at zb) curving up to the wall above (half width
    inner, at zb + H); the corners turn up; a dark eave line."""
    b = g.k
    def fn(X, Y, Z):
        dx, dy = np.abs(X - cx), np.abs(Y - cy)
        d = np.maximum(dx, dy)
        u = np.clip((hx - d) / (hx - inner), 0, 1)
        corner = np.clip((np.minimum(dx, dy) - inner) / (hx - inner), 0, 1) ** 3
        zs = zb + H * u ** 1.6 + lift * corner
        inside = (d <= hx) & (Z <= zs) & (Z > zs - 2 * b)
        out = np.where(u < 0.08, pick(tex(X, Y, Z, seed, 0.3), "dark"), pick(tex(X, Y, Z, seed, 0.3), "roof"))
        return np.where(inside, out, 0)
    g.put((cx - hx - b, cy - hx - b, zb - 2 * b), (cx + hx + b, cy + hx + b, zb + H + lift + b), fn)


def tower(g, cx, cy, z0, w, tiers, seed, lit=True):
    """A pagoda tower: a stone plinth; plaster storeys framed by red pillars, with lit windows; flared tiled roofs."""
    b = g.u
    box(g, cx - w / 2 - 0.12, cx + w / 2 + 0.12, cy - w / 2 - 0.12, cy + w / 2 + 0.12, z0, z0 + 0.3, "stone", seed)
    z, ww = z0 + 0.3, w
    for i in range(tiers):
        h = 0.6 if i == 0 else 0.42
        box(g, cx - ww / 2, cx + ww / 2, cy - ww / 2, cy + ww / 2, z, z + h, "plaster", seed + i)
        box(g, cx - ww / 2 - g.k, cx + ww / 2 + g.k, cy - ww / 2 - g.k, cy + ww / 2 + g.k, z + h - g.k, z + h, "wood", seed)
        for sx in (-1, 1):
            px = cx + sx * (ww / 2 - g.k)
            box(g, px - g.k, px + g.k, cy - ww / 2 - g.k, cy - ww / 2 + g.k, z, z + h, "wood", seed)
        if lit:
            for wx in (-0.25, 0.25):
                box(g, cx + ww * wx - g.k, cx + ww * wx + g.k, cy - ww / 2 - g.k, cy - ww / 2, z + h * 0.3, z + h * 0.7, "shoji", seed)
        nxt = ww * 0.76
        flared_roof(g, cx, cy, z + h, ww / 2 + 0.32, nxt / 2, 0.28, seed + 10 + i)
        z += h + 0.28
        ww = nxt
    flared_roof(g, cx, cy, z - 0.28 + 0.02, ww / 2 + 0.3, 0.0, 0.45, seed + 30)
    box(g, cx - g.k, cx + g.k, cy - g.k, cy + g.k, z + 0.1, z + 0.5, "gold", seed)
    if lit:
        V.LIGHTS.append(((cx, cy - w / 2 - 0.4, z0 + 0.7), "#ff9a40", 60.0))


def crag(g, cx, cy, zt, rx, ry, depth, seed, flat=0.0):
    """A snowy rock mass with a ragged top at zt (flat: part of the top cut flat to build on) and a tapering foot."""
    b = g.u
    def fn(X, Y, Z):
        X2, Y2 = X[:, :, :1], Y[:, :, :1]
        dn = np.hypot((X2 - cx) / rx, (Y2 - cy) / ry) / (1 + 0.35 * (fbm(X2, Y2, 0 * X2, max(rx, ry) * 0.5, seed) - 0.5))
        top = zt - 0.35 * dn ** 4 + 0.45 * (fbm(X2, Y2, 0 * X2, 0.5, seed + 1) - 0.4) * (dn > flat)
        top = np.where(dn < flat, zt, top)
        foot = top - 0.25 - depth * (0.55 + 0.7 * fbm(X2, Y2, 0 * X2, 0.5, seed + 2)) * np.clip(1 - dn, 0, 1) ** 0.75
        inside = (dn < 1) & (Z <= top) & (Z >= foot)
        t = np.clip(tex(X, Y, Z, seed + 3, 0.6) * 0.7 + 0.3 * (Z - zt + depth) / depth, 0, 0.999)
        return np.where(inside, pick(t, "rock"), 0)
    g.put((cx - rx * 1.25, cy - ry * 1.25, zt - depth * 1.3), (cx + rx * 1.25, cy + ry * 1.25, zt + 0.4), fn)


def pine(g, x, y, z0, h, seed):
    """A snowy pine: a short trunk and stacked tiers narrowing to the tip."""
    b = g.k
    rnd = random.Random(seed)
    box(g, x - b, x + b, y - b, y + b, z0 - 0.1, z0 + h * 0.2, "log", seed)
    R = h * 0.32
    def fn(X, Y, Z):
        zz = (Z - z0 - h * 0.12) / (h * 0.88)
        tier = (zz * 4.0) % 1.0
        r = R * (1 - zz) * (0.55 + 0.45 * (1 - tier))
        d = np.hypot(X - x, Y - y) * (1 + 0.25 * (fbm(X, Y, Z, 0.12, seed) - 0.5))
        return np.where((zz >= 0) & (zz <= 1) & (d <= r), pick(tex(X, Y, Z, seed + 1, 0.3), "pine"), 0)
    g.put((x - R - b, y - R - b, z0), (x + R + b, y + R + b, z0 + h + b), fn)


def peaks(g, x0, x1, yc, ry, zb, H, seed, snowline=0.4):
    """A mountain range from x0 to x1 around depth yc: ridged, warped peaks up to zb + H; snow lies on the slopes (the
    top cubes of each column, deeper high up) and steep faces show bare rock."""
    s = H * 1.3
    def fn(X, Y, Z):
        X2, Y2 = X[:, :, :1], Y[:, :, :1]
        wx = X2 + s * 0.6 * (fbm(X2, Y2, 0 * X2, s, seed + 7) - 0.5)
        r1 = 1 - np.abs(2 * fbm(wx, Y2 * 0.7, 0 * X2, s, seed) - 1)
        r2 = 1 - np.abs(2 * fbm(wx, Y2, 0 * X2, s * 0.35, seed + 1) - 1)
        env = np.clip(1 - ((Y2 - yc) / ry) ** 2, 0, 1) ** 0.6 * np.clip(np.minimum(X2 - x0, x1 - X2) / (2 * s), 0, 1) ** 0.5
        h = zb + H * env * (r1 ** 2.2 * 0.88 + r2 ** 2 * 0.12)
        inside = (Z <= h) & (Z >= zb - 0.5) & (env > 0)
        depth = h - Z
        high = (Z - zb) / H > snowline + 0.1 * (fbm(X, Y, Z, s * 0.3, seed + 3) - 0.5)
        snow = (depth < g.k * np.where(high, 3, 1)) & (high | (fbm(X, Y, Z, s * 0.5, seed + 4) > 0.5))
        t = np.clip(tex(X, Y, Z, seed + 2, s * 0.2, 0.05) * 0.6 + 0.4 * (Z - zb) / H, 0, 0.999)
        return np.where(inside, np.where(snow, pick(cellrand(X, Y, Z, seed), "snow"), pick(t, "rock")), 0)
    g.put((x0, yc - ry, zb - 0.5), (x1, yc + ry, zb + H * 1.1), fn)


# ------------------------------------------------------------------ the map
def build():
    V.use(PALETTE)
    V.LIGHTS.clear()
    st = V.G(1, (-4.6, -2.4, -3.6), (4.6, 2.2, 1.1))
    near = V.G(1, (-16.0, -2.0, -9.0), (16.0, 10.0, 9.0))
    mid = V.G(2, (-30.0, 7.0, -10.0), (30.0, 42.0, 12.0))
    far = V.G(4, (-64.0, 30.0, -14.0), (64.0, 104.0, 20.0), fine=False)   # empty: the far pieces go into the cloud pictures
    hor = V.G(8, (-136.0, 88.0, -16.0), (136.0, 190.0, 40.0), fine=False)
    cnear = V.G(1, (-16.0, -2.0, -9.5), (16.0, 10.0, -1.5))
    cmid = V.G(2, (-30.0, 7.0, -10.0), (30.0, 42.0, 10.0))
    cfar = V.G(4, (-64.0, 30.0, -12.0), (64.0, 104.0, 12.0))
    chor = V.G(8, (-136.0, 88.0, -16.0), (136.0, 190.0, 26.0))
    rnd = random.Random(7)

    rampart(st)
    raft(near, -3.0, -1.2, 1.5, 21)
    raft(near, 1.2, 3.0, 1.5, 22)
    raft(near, -0.9, 0.9, 2.9, 23)

    # right: the citadel on its cliff, behind the fight: a curtain wall, a gate tower and a taller keep
    crag(near, 10.2, 7.2, 0.6, 4.0, 2.4, 5.0, 31, flat=0.75)
    curtain(near, 6.6, 13.8, 5.0, 0.6, 1.5, 32)
    tower(near, 8.2, 6.8, 0.6, 1.1, 3, 33)
    tower(near, 11.8, 7.8, 0.6, 1.4, 4, 34)
    for x in (7.4, 9.9, 12.8):
        torch(near, x, 4.94, 1.0, 36, 50.0)
    V.crystals(near, random.Random(37), 3, (7.0, 9.5), (5.0, 5.4), (-1.8, -0.8), 38, up=False)
    # left: a rock spur with pines and a watch post
    crag(near, -10.2, 6.4, 0.2, 3.6, 2.2, 4.5, 41, flat=0.3)
    for i in range(9):
        x, y = -10.2 + rnd.uniform(-2.8, 2.6), 6.4 + rnd.uniform(-1.0, 1.4)
        pine(near, x, y, 0.15 - 0.2 * abs(x + 10.2) / 2.8, rnd.uniform(1.0, 1.9), 42 + i)
    tower(near, -8.8, 7.0, 0.2, 0.9, 1, 51)
    snowcap(near, 60, depth=2, names=tuple(n for n in SNOWY if n not in ("roof", "wood")))
    snowcap(near, 62, depth=1, names=("roof",))
    V.crystals(near, rnd, 3, (-12.0, -8.0), (4.4, 4.8), (-1.5, -0.5), 61, up=False)

    # mist under the floor and at the cliffs' feet
    for (x, y, z, L, H, s) in ((-8.0, 5.0, -3.4, 6.0, 1.0, 1), (-3.5, 7.0, -4.0, 5.0, 0.9, 2), (8.5, 5.5, -3.6, 6.5, 1.1, 3),
                               (3.8, 7.5, -4.2, 4.5, 0.8, 4), (-12.0, 3.5, -4.4, 3.5, 1.0, 5), (12.5, 4.0, -4.2, 3.5, 1.0, 6)):
        V.cloud(cnear, x, y, z, L, H, 600 + s, n=9, deep=0.9)
    for i in range(8):
        V.cloud(cnear, rnd.choice((-1, 1)) * rnd.uniform(3.5, 10), rnd.uniform(6.0, 8.0), rnd.uniform(-7.0, -5.8),
                rnd.uniform(3, 6), rnd.uniform(0.8, 1.2), 650 + i, n=9, deep=0.8)

    # middle distance (drawn into the cloud picture too): the keep on its crag (right), a pine ridge (left)
    crag(cmid, 15.0, 19.0, 2.6, 5.0, 3.5, 8.0, 71, flat=0.5)
    tower(cmid, 14.5, 18.5, 2.6, 2.4, 4, 72)
    curtain(cmid, 10.5, 20.0, 16.6, 2.6, 3.8, 73, depth=0.7)
    crag(cmid, -15.0, 18.0, 1.0, 5.5, 3.0, 7.0, 74, flat=0.2)
    for i in range(16):
        x = -15.0 + rnd.uniform(-4.5, 4.5)
        pine(cmid, x, 18.0 + rnd.uniform(-2.0, 2.0), 0.7 - 0.3 * abs(x + 15) / 4.5, rnd.uniform(1.6, 2.8), 75 + i)
    snowcap(cmid, 77, depth=2, names=tuple(n for n in SNOWY if n not in ("roof", "wood")))
    snowcap(cmid, 78, depth=1, names=("roof",))
    for i in range(24):
        x, y = rnd.uniform(-18, 18), rnd.uniform(12, 32)
        if abs(x) < 4.0 and y < 24:
            x += math.copysign(5.0, x)
        V.cloud(cmid, x, y, rnd.uniform(-5.0, -3.5), rnd.uniform(4, 9), rnd.uniform(0.9, 1.5), 800 + i, n=10)

    # far (drawn into the cloud pictures: no cost in the game): a range of snowy peaks over the valley mist
    peaks(cfar, -60.0, 60.0, 82.0, 14.0, -6.0, 7.5, 90)
    for i in range(40):
        V.cloud(cfar, rnd.uniform(-50, 50), rnd.uniform(40, 70), rnd.uniform(-6.5, -3.5), rnd.uniform(8, 20),
                rnd.uniform(1.6, 2.8), 900 + i, n=12, lit=0.1)
    # horizon: the high range, lit pink by the set sun
    peaks(chor, -132.0, 132.0, 160.0, 24.0, -12.0, 17.0, 120, snowline=0.3)
    for i in range(26):
        V.cloud(chor, rnd.uniform(-90, 90), rnd.uniform(110, 126), rnd.uniform(-8, -4), rnd.uniform(18, 34), rnd.uniform(3.5, 5.0),
                1000 + i, n=12, lit=0.15)

    return V.finish({"stage": st, "near": near, "mid": mid, "far": far, "horizon": hor,
                     "clouds_near": cnear, "clouds_mid": cmid, "clouds_far": cfar, "clouds_horizon": chor})


if __name__ == "__main__":
    g = build()
    for k, v in g.items():
        print(k, len(v) if k == "lights" else (int((v["c"] > 0).sum()), "blocks", v["c"].shape))
    vv, n, ao, col, glow = V.faces(g["stage"])
    assert len(vv) == 4 * len(n) and col.min() >= 0 and col.max() <= 1
