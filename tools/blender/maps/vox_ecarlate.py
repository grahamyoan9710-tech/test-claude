# Canyon Ecarlate as a block set (see voxset.py): two red sandstone ledges over a chasm, at sunset, under garlands of
# paper lanterns strung from wall to wall. Layout (Core/Stage.cs): Solid(-470, -150, 0, 70), Solid(150, 470, 0, 70),
# Thin(-80, 80, -115). The ledges are floating rock with layered strata and lanterns hung beneath; the middle ledge is a
# plank raft hung on ropes; the canyon's walls run off into the distance towards the set sun and a tall cloud.
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import voxset as V
from voxset import Grid, B, box, tube, blob, fbm, tex, pick, cellrand, hang

PALETTE = {
    "slab":    ("tile",    ["#c0603a", "#cc6e42", "#d87e4c"], 0),          # the ledges' walked-on sandstone
    "sand":    ("rock",    ["#5e1c16", "#72241a", "#882e1e", "#9e3a24", "#b4482a", "#c85a32", "#d86e3c"], 0),
    "dark":    ("rock",    ["#2a0e14", "#3a141a"], 0),
    "grass":   ("moss",    ["#8a7a2c", "#a28e36", "#b8a040"], 0),           # dry tufts
    "root":    ("vine",    ["#3e2018", "#50301e"], 0.3),
    "ember":   ("crystal", ["#ff7a2a", "#ffb64a"], 1.0),                    # glowing amber veins and crystals
    "wood":    ("plank",   ["#4e2c20", "#5e3828", "#704430"], 0),
    "rope":    ("rope",    ["#c4a478", "#d8bc8e"], 0),
    "lantern": ("lamp",    ["#ff3a3a", "#ff7a30", "#ff4a8a", "#ffb040"], 1.9),
    "gold":    ("trim",    ["#e8b850"], 0.4),
    "inlay":   ("inlay",   ["#d8743a", "#ec8c46"], 0.5),
    "cloud":   ("cloud",   ["#4a2c5c", "#5a3468", "#6e3e72", "#86487a", "#a0547e", "#bc6480", "#d47a80", "#e89484",
                            "#f6b08c", "#ffcc98", "#ffe2b0"], 0.2),          # mauve undersides to sunlit peach tops
    "_rune": "#ff9a40", "_flower": "#ff8a3a", "_bud": "#ffa040",
}


def strata(X, Y, Z, seed, k=0.6):
    """Shade 0..1 in sandstone layers: wavy horizontal bands, eroded a little."""
    band = (Z * 2.6 + 0.35 * fbm(X, Y, 0 * Z, 2.0, seed)) % 1.0
    return np.clip(k * band + (1 - k) * tex(X, Y, Z, seed + 1, 0.7, 0.2), 0, 0.999)


def lantern(g, x, y, z, seed, light=True, w=30.0):
    """A paper lantern hanging with its top at z: dark cap, glowing body, a tassel."""
    b = g.b
    col = V.IDX["lantern"][random.Random(seed).randrange(4)]
    box(g, x - b, x + b, y - b, y + b, z - b, z, "dark", seed)
    g.put((x - 1.5 * b, y - 1.5 * b, z - 4 * b), (x + 1.5 * b, y + 1.5 * b, z - b), lambda X, Y, Z: np.full(X.shape, col))
    box(g, x - b, x + b, y - b, y + b, z - 5 * b, z - 4 * b, "dark", seed)
    box(g, x - b / 2, x + b / 2, y - b / 2, y + b / 2, z - 6.5 * b, z - 5 * b, "gold", seed)
    if light:
        V.LIGHTS.append(((x, y - 0.2, z - 0.15), "#ff7a3a", w))


def garland(g, a, b_, sag, seed, every=0.55, lights=2):
    """A rope from a to b with paper lanterns hanging under it."""
    pts = hang(a, b_, sag, 16)
    tube(g, pts, g.b * 0.5, "rope", seed)
    L = sum(np.linalg.norm(q - p) for p, q in zip(pts[:-1], pts[1:]))
    n = max(int(L / every), 1)
    lit = set(np.linspace(1, n - 1, lights).round().astype(int)) if lights else set()
    for i in range(1, n):
        t = i / n
        p = np.asarray(a, float) + (np.asarray(b_, float) - np.asarray(a, float)) * t - np.array([0, 0, sag * 4 * t * (1 - t)])
        lantern(g, p[0], p[1], p[2] - g.b * 1.5, seed + i, light=i in lit)


def ledge(g, x0, x1, seed):
    """A Solid ledge (x0..x1, top z = 0, 70 deep): a slab of walked-on sandstone, the rock below in layers, tapering into
    a ragged point; amber veins, roots and lanterns hang under it."""
    b = g.u
    y0, y1 = -1.3, 1.4
    cx, cy, rx, ry = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2

    def fn(X, Y, Z):
        X2, Y2 = X[:, :, :1], Y[:, :, :1]
        inside = (X2 > x0) & (X2 < x1) & (Y2 > y0) & (Y2 < y1)
        dn = np.maximum(np.abs(X2 - cx) / rx, np.abs(Y2 - cy) / ry)
        dn = dn ** 2 + 0.35 * (fbm(X2, Y2, 0 * X2, 0.6, seed) - 0.5)
        bottom = -0.72 - 2.6 * np.clip(1 - dn, 0, 1) ** 0.8 * (0.6 + 0.8 * fbm(X2, Y2, 0 * X2, 0.45, seed + 1))
        body = inside & (Z < 0) & (Z >= bottom)
        kz = np.floor(-Z / b).astype(int)
        e = np.minimum.reduce([X - x0, x1 - X, Y - y0, y1 - Y])
        ein = np.floor(e / b).astype(int)
        out = pick(strata(X, Y, Z, seed + 2), "sand")
        crack = (np.abs(fbm(X, Y, Z, 0.5, seed + 3) - 0.5) < 0.018) & (Z < -0.2)   # glowing veins in the rock
        out = np.where(crack, pick(cellrand(X, Y, Z, seed), "ember"), out)
        t = tex(X, Y, Z, seed + 4, 0.7)
        top = pick(np.where(ein < 1, 0.75 + 0.25 * t, t * 0.8), "slab")
        ring = np.abs(np.hypot((X - cx) / (rx * 0.62), (Y - 0.05) / 0.62) - 1) * 0.62 < b * 0.45
        top = np.where(ring, pick(t, "inlay"), top)
        out = np.where(kz == 0, top, out)
        out = np.where((kz == 5) & (ein == 0), pick(t, "dark"), out)                # a dark seam under the slab
        return np.where(body, out, 0)
    g.put((x0, y0, -4.2), (x1, y1, 0), fn)
    rnd = random.Random(seed)
    V.crystals(g, rnd, 2, (x0 + 0.6, x1 - 0.6), (y0 + 0.2, y0 + 0.5), (-1.6, -1.0), seed + 5, up=False)
    for i in range(10):   # roots hanging from the rock
        x = x0 + 0.2 + i * (x1 - x0 - 0.4) / 9 + rnd.uniform(-0.1, 0.1)
        L, ph = rnd.uniform(0.4, 1.2), rnd.uniform(0, 6)
        pts = [np.array((x + 0.06 * math.sin(ph + t * 4), y0 + 0.05, -0.75 - L * t)) for t in np.linspace(0, 1, 7)]
        tube(g, pts, g.b * 0.5, "root", seed + 10 + i)
    for x in (x0 + (x1 - x0) * 0.25, x0 + (x1 - x0) * 0.75):   # lanterns hung under the ledge's front
        tube(g, [np.array((x, y0 + 0.1, -0.72)), np.array((x, y0 + 0.1, -1.1))], g.b * 0.5, "rope", seed)
        lantern(g, x, y0 + 0.1, -1.1, seed + 20 + int(x * 10), w=40.0)
    for i in range(14):   # dry grass on the back of the slab
        x, y = rnd.uniform(x0 + 0.1, x1 - 0.1), rnd.uniform(0.9, y1 - 0.05)
        box(g, x - g.b, x + g.b, y - g.b, y + g.b, 0, g.b * rnd.choice((1, 2)), "grass", seed + 30 + i)


def post(g, x, y, h, seed):
    """A wooden post standing on a ledge's back, a lantern hung from its arm (the garlands' anchors)."""
    b = g.b
    box(g, x - b, x + b, y - b, y + b, 0, h, "wood", seed)
    box(g, x - 4 * b, x + 4 * b, y - b, y + b, h - 2 * b, h - b, "wood", seed + 1)
    lantern(g, x - 3 * b * np.sign(x), y, h - 2 * b, seed + 2, w=35.0)


def raft(g, x0, x1, z, rope_top, seed):
    """The middle ledge (Thin, top at z): planks on two cross beams, hung on four ropes."""
    b = g.b
    y0, y1 = -0.5, 0.7
    def fn(X, Y, Z):
        plank = np.floor((Y - y0) / 0.18).astype(int)
        gap = ((Y - y0) % 0.18) < b * 0.9
        top = (Z > z - 2 * b) & ~gap
        beam = (Z > z - 4 * b) & (Z <= z - 2 * b) & ((np.abs(X - (x0 + 0.25)) < 1.5 * b) | (np.abs(X - (x1 - 0.25)) < 1.5 * b))
        t = tex(X, Y, Z, seed + plank, 0.3)
        return np.where(top | beam, pick(t, "wood"), 0)
    g.put((x0, y0, z - 4 * b), (x1, y1, z), fn)
    for x in (x0 + 0.1, x1 - 0.1):
        for y in (y0 + 0.08, y1 - 0.08):
            tube(g, [np.array((x, y, z)), np.array((x * 1.6, 0.6, rope_top))], b * 0.5, "rope", seed)


def wall(g, side, y0, y1, zt, zb, seed, xin=6.0, xout=16.0, bulge=1.2):
    """A canyon wall on one side (side = -1 left, 1 right): its face towards the chasm at |x| ~ xin, eroded into
    buttresses and ledges, in layers of sandstone; the top ragged."""
    def fn(X, Y, Z):
        ax = X * side
        face = xin + bulge * (fbm(0 * X, Y, Z, 1.8, seed) - 0.5) * 2 + 0.5 * (fbm(0 * X, Y, 0 * Z, 0.7, seed + 1) - 0.5) \
            + 0.15 * np.floor(np.clip((zt - Z) / 1.4, 0, 6))                   # steps back as it rises... no: forward
        top = zt - 1.2 * fbm(X, Y, 0 * Z, 1.5, seed + 2)
        inside = (ax >= face) & (ax < xout) & (Z <= top) & (Z >= zb)
        t = strata(X, Y, Z, seed + 3, 0.7)
        out = pick(t, "sand")
        out = np.where(Z > top - g.b, pick(tex(X, Y, Z, seed + 4), "grass"), out)
        return np.where(inside, out, 0)
    xs = sorted((side * (xin - bulge - 0.6), side * xout))
    g.put((xs[0], y0, zb), (xs[1], y1, zt + 0.2), fn)


def butte(g, cx, cy, zb, zt, r, seed):
    """A lone rock pillar with a flat cap, in layers."""
    def fn(X, Y, Z):
        X2, Y2 = X[:, :, :1], Y[:, :, :1]
        k = np.clip((Z - zb) / (zt - zb), 0, 1)
        rr = r * (1.1 - 0.35 * k + 0.25 * (k > 0.88)) * (1 + 0.25 * (fbm(X, Y, Z, r * 0.7, seed) - 0.5))
        inside = (np.hypot(X2 - cx, Y2 - cy) <= rr) & (Z <= zt - 0.4 * fbm(X, Y, 0 * Z, r, seed + 1)) & (Z >= zb)
        return np.where(inside, pick(strata(X, Y, Z, seed + 2, 0.7), "sand"), 0)
    g.put((cx - r * 1.6, cy - r * 1.6, zb), (cx + r * 1.6, cy + r * 1.6, zt + 0.2), fn)


# ------------------------------------------------------------------ the map
def build():
    V.use(PALETTE)
    V.LIGHTS.clear()
    st = Grid(B, (-6.0, -2.4, -4.6), (6.0, 2.4, 1.8))
    near = Grid(B, (-4.0, -2.0, -3.0), (4.0, 4.0, 7.0))
    walls = Grid(2 * B, (-24.0, 1.0, -12.0), (24.0, 16.0, 14.0))   # big and behind: coarser cubes, fewer faces
    cnear = Grid(B, (-16.0, -2.0, -9.5), (16.0, 10.0, -1.5))
    cmid = Grid(2 * B, (-34.0, 14.0, -14.0), (34.0, 48.0, 16.0))
    cfar = Grid(4 * B, (-70.0, 44.0, -16.0), (70.0, 110.0, 22.0))
    chor = Grid(8 * B, (-136.0, 96.0, -18.0), (136.0, 200.0, 60.0))
    rnd = random.Random(9)

    ledge(st, -4.7, -1.5, 11)
    ledge(st, 1.5, 4.7, 12)
    post(st, -4.45, 1.2, 1.5, 13)
    post(st, 4.45, 1.2, 1.5, 14)
    raft(near, -0.8, 0.8, 1.15, 5.2, 21)
    garland(near, (-3.6, 0.6, 5.6), (3.6, 0.6, 5.6), 0.5, 22, lights=3)   # the middle ledge hangs from this one

    # the canyon walls, running off into the distance; garlands strung between them
    for side in (-1, 1):
        wall(walls, side, 1.6, 15.8, 9.0, -11.5, 31 + side, xin=7.2, xout=20.0, bulge=1.4)
    for i, (y, z, sag) in enumerate(((3.5, 6.2, 0.9), (5.5, 7.0, 1.2), (8.0, 5.0, 1.0), (11.0, 6.6, 1.4), (14.0, 5.6, 1.1))):
        a, b_ = (-7.4 + 0.3 * (i % 2), y, z), (7.4 - 0.3 * (i % 3), y + 0.6, z - 0.4)
        garland(walls, a, b_, sag, 40 + 10 * i, every=0.6, lights=2)
    V.crystals(walls, rnd, 6, (-8.5, -6.5), (2.0, 9.0), (-6.0, 2.0), 90, up=True)
    V.crystals(walls, rnd, 6, (6.5, 8.5), (2.0, 9.0), (-6.0, 2.0), 91, up=True)

    # dust and haze in the chasm
    for i in range(10):
        V.cloud(cnear, rnd.choice((-1, 1)) * rnd.uniform(2.0, 9.0), rnd.uniform(3.0, 8.0), rnd.uniform(-7.5, -5.0),
                rnd.uniform(3, 6), rnd.uniform(0.8, 1.2), 600 + i, n=9, deep=0.8)

    # middle and far (in the pictures): the corridor goes on, pillars stand in it, the far end opens on the sunset
    for side in (-1, 1):
        wall(cmid, side, 14.5, 46.0, 10.0, -13.0, 101 + side, xin=8.5, xout=30.0, bulge=2.2)
    for i in range(5):
        butte(cmid, rnd.uniform(-5.5, 5.5), 18 + i * 6 + rnd.uniform(-1, 1), -12.0, rnd.uniform(-1.0, 4.0), rnd.uniform(0.8, 1.6), 110 + i)
    for i, (y, z) in enumerate(((17.0, 8.0), (22.0, 7.0), (28.0, 8.5), (35.0, 7.5))):
        garland(cmid, (-8.8, y, z), (8.8, y + 1.0, z - 0.5), 1.6, 130 + 10 * i, every=0.7, lights=0)
    for side in (-1, 1):
        wall(cfar, side, 45.0, 108.0, 12.0, -15.0, 201 + side, xin=11.0, xout=60.0, bulge=4.0)
    for i in range(8):
        butte(cfar, rnd.uniform(-9, 9), rnd.uniform(52, 100), -15.0, rnd.uniform(0.0, 8.0), rnd.uniform(1.5, 3.0), 210 + i)
    for i in range(14):
        V.cloud(cfar, rnd.uniform(-30, 30), rnd.uniform(50, 100), rnd.uniform(-10, -6), rnd.uniform(8, 16), rnd.uniform(1.5, 2.5),
                900 + i, n=12, lit=0.05)
    # the horizon: low mesas and a tall cloud, lit by the set sun
    for i in range(10):
        butte(chor, -120 + i * 26 + rnd.uniform(-8, 8), rnd.uniform(110, 150), -16.0, rnd.uniform(-6.0, 2.0), rnd.uniform(5, 10), 300 + i)
    V.cloud(chor, 6.0, 175.0, 18.0, 26.0, 16.0, 1001, n=14, lit=0.25, deep=0.6)
    for i in range(16):
        V.cloud(chor, rnd.uniform(-110, 110), rnd.uniform(150, 185), rnd.uniform(-2, 8), rnd.uniform(18, 34), rnd.uniform(3.0, 5.0),
                1010 + i, n=12, lit=0.2)

    return V.finish({"stage": st, "near": near, "walls": walls,
                     "clouds_near": cnear, "clouds_mid": cmid, "clouds_far": cfar, "clouds_horizon": chor})


if __name__ == "__main__":
    g = build()
    for k, v in g.items():
        print(k, len(v) if k == "lights" else (int((v["c"] > 0).sum()), "blocks", v["c"].shape))
