# Block sets for the maps: small voxels, so one block reads as one pixel of pixel art. No bpy here: Unity meshes the same data.
# build_lunaire() -> {group: {"b": block size (BU), "lo": grid corner (BU), "c": uint8 grid of colour indices (0 = air)}}
# PAL[i] = (sRGB hex, glow strength). Axes: x right, y away from the camera, z up; 1 BU = 100 game units; floor top z = 0.
# Far groups use bigger blocks so a block stays about one pixel on screen at its distance.
import math, random
import numpy as np

N = 6                    # blocks per old (28-wide) block
B = 8.8 / 28 / N         # near block: the stage (-440..440) is 168 blocks wide

RAMPS = {  # dark -> light, sRGB, sampled from the painted Abime Lunaire; glow strength
    "tile":  (["#4f2961", "#5a2f6a", "#653675", "#6f3c7e", "#7a4387", "#86498f"], 0),
    "rim":   (["#723e81", "#86498f", "#925198", "#a65fa8"], 0),
    "carve": (["#b25fa8", "#c46bb6", "#d688c8"], 0.15),
    "seam":  (["#311340", "#3a1a4a"], 0),
    "band":  (["#260d3a", "#2c1040", "#321444", "#3a1b4b"], 0),
    "bline": (["#6a3878", "#794184", "#8a4c92"], 0.2),
    "rock":  (["#1b0a30", "#200a2c", "#250d3d", "#2c1246", "#34163f", "#3e1a4a", "#4a2154"], 0),
    "rtop":  (["#4a2154", "#5a2765", "#6e3378", "#89549c"], 0),
    "root":  (["#3a0f2e", "#4a1640", "#5a2048", "#6c2a50"], 0),
    "wood":  (["#3a0627", "#44072a", "#54102f", "#661a3a", "#7a2446"], 0),
    "dark":  (["#1a0614", "#24091e", "#2e0f28", "#3a1532"], 0),
    "rope":  (["#7a5a70", "#9a7a8a", "#bb9ca8"], 0),
    "paper": (["#cdb6d6", "#eadaf0"], 0.15),
    "stone": (["#2c1e3e", "#382a4c", "#46365c", "#56446c", "#68547e"], 0),
    "roof":  (["#1a0c24", "#22102c", "#2c1636", "#381e42"], 0),
    "shoji": (["#9a5866", "#b8707a"], 0.45),
    "lamp":  (["#ffc27a", "#ffdca8"], 1.6),
    "cloth": (["#4a0c2c", "#5e1238", "#741c46"], 0),
    "cloud": (["#2e0e3a", "#3a145a", "#451764", "#511c6e", "#5d247c", "#6a2a88", "#773494", "#82409e",
               "#9056b0", "#9e68bf", "#ae7cc9", "#c08ed0", "#d6a4da"], 0.2),  # partly self-lit, like painted clouds
}
PAL = [("#000000", 0.0)]
IDX = {}
for _n, (_cols, _g) in RAMPS.items():
    IDX[_n] = np.arange(len(PAL), len(PAL) + len(_cols))
    PAL += [(c, _g) for c in _cols]
assert len(PAL) < 255


# ------------------------------------------------------------------ noise (deterministic, numpy only)
def _hash(i, j, k, seed):
    h = (i * 73856093) ^ (j * 19349663) ^ (k * 83492791) ^ (seed * 2654435761 % 4294967291)
    h = (h ^ (h >> 13)) * 1274126177
    return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0


def vnoise(X, Y, Z, s, seed):
    """Smooth value noise in 0..1 with features about s BU wide."""
    x, y, z = X / s, Y / s, Z / s
    i, j, k = np.floor(x), np.floor(y), np.floor(z)
    f = [(a - b) ** 2 * (3 - 2 * (a - b)) for a, b in ((x, i), (y, j), (z, k))]
    i, j, k = i.astype(np.int64), j.astype(np.int64), k.astype(np.int64)
    out = 0.0
    for di in (0, 1):
        for dj in (0, 1):
            for dk in (0, 1):
                w = (f[0] if di else 1 - f[0]) * (f[1] if dj else 1 - f[1]) * (f[2] if dk else 1 - f[2])
                out = out + w * _hash(i + di, j + dj, k + dk, seed)
    return out


def fbm(X, Y, Z, s, seed, octaves=3):
    tot, amp, norm = 0.0, 1.0, 0.0
    for o in range(octaves):
        tot = tot + amp * vnoise(X, Y, Z, s / 2 ** o, seed + o * 101)
        norm += amp
        amp *= 0.5
    return tot / norm


def cellrand(X, Y, Z, seed):
    """One random value per block (block centres are unique to 1e-4 BU)."""
    return _hash(np.round(X * 1e4).astype(np.int64), np.round(Y * 1e4).astype(np.int64), np.round(Z * 1e4).astype(np.int64), seed)


def tex(X, Y, Z, seed, s=0.35, grain=0.35):
    """Clustered shading value 0..1: soft patches plus per-block grain, contrast pushed like hand-placed pixels."""
    t = (1 - grain) * fbm(X, Y, Z, s, seed) + grain * cellrand(X, Y, Z, seed)
    return np.clip((t - 0.5) * 1.7 + 0.5, 0, 0.999)


def pick(t, name):
    r = IDX[name]
    return r[np.clip((np.asarray(t) * len(r)).astype(int), 0, len(r) - 1)]


# ------------------------------------------------------------------ grid
class Grid:
    def __init__(s, b, lo, hi):
        s.b, s.hi = b, np.array(hi, float)
        s.lo = np.floor(np.array(lo, float) / b + 1e-9) * b   # block faces on multiples of b: the floor top lands on z = 0
        s.c = np.zeros([int(math.ceil((h - l) / b)) for l, h in zip(lo, hi)], np.uint8)

    def put(s, lo, hi, fn):
        """fn(X, Y, Z) -> colour index per block centre inside the box lo..hi (BU); 0 keeps, 255 carves."""
        i0 = [max(0, int(math.floor((l - o) / s.b))) for l, o in zip(lo, s.lo)]
        i1 = [min(n, int(math.ceil((h - o) / s.b))) for h, o, n in zip(hi, s.lo, s.c.shape)]
        if any(a >= e for a, e in zip(i0, i1)):
            return
        ax = [s.lo[d] + (np.arange(i0[d], i1[d]) + 0.5) * s.b for d in range(3)]
        v = np.asarray(fn(*np.meshgrid(*ax, indexing="ij")))
        view = s.c[i0[0]:i1[0], i0[1]:i1[1], i0[2]:i1[2]]
        view[v == 255] = 0
        m = (v > 0) & (v < 255)
        view[m] = v[m]

    def cut(s):
        """Blocks on the grid's outer layer: a piece was cut by the grid bounds."""
        c = s.c
        return int(sum((f > 0).sum() for f in (c[0], c[-1], c[:, 0], c[:, -1], c[:, :, 0], c[:, :, -1])))

    def group(s):
        return {"b": s.b, "lo": tuple(s.lo), "c": s.c}


def seg_d(X, Y, Z, p, q):
    """Distance to the segment p-q and the position t (0..1) along it."""
    p, q = np.asarray(p, float), np.asarray(q, float)
    d = q - p
    t = np.clip(((X - p[0]) * d[0] + (Y - p[1]) * d[1] + (Z - p[2]) * d[2]) / max(d @ d, 1e-12), 0, 1)
    return np.sqrt((X - p[0] - t * d[0]) ** 2 + (Y - p[1] - t * d[1]) ** 2 + (Z - p[2] - t * d[2]) ** 2), t


def box(g, x0, x1, y0, y1, z0, z1, name, seed=0, s=0.3):
    g.put((x0, y0, z0), (x1, y1, z1), lambda X, Y, Z: pick(tex(X, Y, Z, seed, s), name))


def tube(g, pts, r, name, seed=0):
    """A rope, root or pole through the points, radius r."""
    for p, q in zip(pts[:-1], pts[1:]):
        def fn(X, Y, Z, p=p, q=q):
            d, _ = seg_d(X, Y, Z, p, q)
            return np.where(d <= r, pick(tex(X, Y, Z, seed, 0.2), name), 0)
        g.put(np.minimum(p, q) - r - g.b, np.maximum(p, q) + r + g.b, fn)


def hang(a, b_, sag, n=14):
    """Points of a sagging rope from a to b."""
    a, b_ = np.asarray(a, float), np.asarray(b_, float)
    return [a + (b_ - a) * t - np.array([0, 0, sag * 4 * t * (1 - t)]) for t in np.linspace(0, 1, n)]


def blob(g, c, rad, name, seed, amp=0.3, s=None, shade=None):
    """Noisy ellipsoid (rocks, lumps)."""
    rad = np.asarray(rad, float)
    s = s or float(rad.min()) * 0.8
    def fn(X, Y, Z):
        d = ((X - c[0]) / rad[0]) ** 2 + ((Y - c[1]) / rad[1]) ** 2 + ((Z - c[2]) / rad[2]) ** 2
        n = fbm(X, Y, Z, s, seed)
        t = tex(X, Y, Z, seed + 5, grain=0.2) if shade is None else shade(X, Y, Z)
        return np.where(d < (1 + amp * (n - 0.5) * 2) ** 2, pick(t, name), 0)
    g.put(np.asarray(c) - rad * (1 + amp), np.asarray(c) + rad * (1 + amp), fn)


# ------------------------------------------------------------------ pieces
MEANDER = ["XXXXX.", "X...X.", "X.X.X.", "X.X...", "X.XXXX"]  # carved key pattern on the stage's band


def stage(g):
    """The playable slab: tiled top with carved rings and a lit rim, a band with a raised key pattern, a heavy lip."""
    b = g.b
    x0, x1, y0, y1 = -4.4, 4.4, -1.3, 1.5
    key = np.array([[ch == "X" for ch in row] for row in MEANDER])

    def fn(X, Y, Z):
        kz = np.floor(-Z / b).astype(int)                       # block row from the top (0 = top layer)
        e = np.minimum.reduce([X - x0, x1 - X, Y - y0, y1 - Y])   # distance in from the slab side
        ein = np.floor(e / b).astype(int)
        lip = (kz >= 9) & (kz <= 10)
        body = (kz >= 0) & (kz <= 10) & ((e > 0) | (lip & (e > -b)))
        r = 3 * b                                                # rounded top edge
        body &= ~((e < r) & (-Z < r) & ((r - e) ** 2 + (r + Z) ** 2 > r * r))
        band = (kz >= 2) & (kz <= 8)
        front = (Y - y0 < b) | (y1 - Y < b)
        u = np.floor(np.where(front, X - x0, Y - y0) / b).astype(int)
        row = np.clip(kz - 3, 0, 4)
        line = key[row, u % 6] & (kz >= 3) & (kz <= 7) | (kz == 2) | (kz == 8)
        body &= ~(band & (ein == 0) & ~line)                    # the key pattern stands out of a recessed band
        t = tex(X, Y, Z, 3, 0.45)
        out = pick(t * 0.9, "band")
        out = np.where(band & (ein == 0), pick(t, "bline"), out)
        out = np.where(lip, np.where(kz == 9, pick(0.25 + t * 0.5, "rim"), pick(t, "band")), out)
        # top layer: a lit rim, big tiles with dark seams, carved rings, faint cracks
        top = kz <= 1
        tile_row = np.floor((Y - y0 - 0.2) / 0.7)
        sx = X - x0 + (tile_row % 2) * 0.55
        tx = np.floor(sx / 1.1)
        seam = ((sx - tx * 1.1) < b) | ((Y - y0 - 0.2 - tile_row * 0.7) < b)
        tone = _hash(tx.astype(np.int64), tile_row.astype(np.int64), 0, 9) * 0.35
        tt = np.clip(tex(X, Y, Z, 4, 0.5, 0.25) * 0.65 + tone, 0, 0.999)
        tops = pick(tt, "tile")
        tops = np.where(seam, pick(tt, "seam"), tops)
        ring = lambda cx, cy, rx, ry: np.abs(np.hypot((X - cx) / rx, (Y - cy) / ry) - 1) * min(rx, ry) < b * 0.75
        carve = ring(0, 0.1, 1.75, 0.95) | ring(0, 0.1, 1.45, 0.72)
        carve |= (ring(3.05, 0.1, 0.62, 0.7) & (X > 3.05)) | (ring(-3.05, 0.1, 0.62, 0.7) & (X < -3.05))
        carve |= (np.abs(Y - 0.1) < b * 0.6) & (np.abs(X) > 1.75) & (np.abs(X) < 2.43)
        tops = np.where(carve, pick(tex(X, Y, Z, 6, 0.3), "carve"), tops)
        crack = (np.abs(fbm(X, Y, 0 * Z, 0.55, 12) - 0.5) < 0.012) & (fbm(X, Y, 0 * Z, 1.4, 13) > 0.55)
        tops = np.where(crack & ~carve, pick(tt, "seam"), tops)
        tops = np.where(ein < 4, pick(0.3 + tex(X, Y, Z, 7, 0.4) * 0.7, "rim"), tops)
        out = np.where(top, tops, out)
        return np.where(body, out, 0)
    g.put((x0 - b, y0 - b, -11 * b), (x1 + b, y1 + b, 0), fn)


def under_rock(g, seed=21):
    """Lumpy rock hanging under the slab, roots in loops and strands, a few loose stones."""
    zt = -11 * g.b
    rnd = random.Random(seed)
    for i, (cx, rx, rz) in enumerate(((-3.5, 0.85, 1.0), (-2.4, 1.0, 1.6), (-1.0, 1.1, 2.1), (0.5, 1.2, 2.5),
                                      (1.9, 1.0, 1.9), (3.2, 0.95, 1.4), (4.0, 0.6, 0.8))):
        c = (cx, 0.15 + rnd.uniform(-0.15, 0.15), zt + 0.15)
        def shade(X, Y, Z, c=c):
            return np.clip(tex(X, Y, Z, seed + 40, 0.3, 0.2) * 0.8 + 0.25 * (Z - c[2]) / 1.5 + 0.12, 0, 0.999)
        blob(g, c, (rx, 1.25, rz), "rock", seed + i, amp=0.35, s=0.5, shade=shade)
        for _ in range(2):  # hanging lumps
            blob(g, (cx + rnd.uniform(-rx, rx) * 0.6, 0.1 + rnd.uniform(-0.6, 0.6), zt - rz * rnd.uniform(0.7, 1.0)),
                 (rx * 0.35, 0.4, rz * 0.45), "rock", seed + 50 + i, amp=0.4, s=0.3, shade=shade)
    g.put((-5.2, -1.9, zt), (5.2, 2.2, 1.0), lambda X, Y, Z: np.full(X.shape, 255))  # rock stays under the slab (built next)
    for i in range(13):  # roots: loops between two anchors, or dangling strands
        x = -3.8 + i * 0.62 + rnd.uniform(-0.2, 0.2)
        y = -1.05 + rnd.uniform(0, 0.25)
        za = zt - rnd.uniform(0.05, 0.6)
        if i % 3 != 2:
            x2 = x + rnd.uniform(0.4, 0.9)
            pts = hang((x, y, za), (x2, y, za - rnd.uniform(-0.3, 0.3)), rnd.uniform(0.35, 0.9))
        else:
            L, ph = rnd.uniform(0.6, 1.3), rnd.uniform(0, 6)
            pts = [np.array((x + 0.06 * math.sin(ph + t * 5), y - 0.05 * t, za - L * t)) for t in np.linspace(0, 1, 10)]
        tube(g, pts, g.b * 0.7, "root", seed + i)
    for i in range(7):
        r = rnd.uniform(0.05, 0.12)
        blob(g, (rnd.uniform(-3.8, 3.8), rnd.uniform(-0.8, 0.8), zt - rnd.uniform(1.2, 2.8)), (r, r, r * 0.9), "rock",
             seed + 80 + i, amp=0.3, s=0.1)


def island(g, cx, cy, zt, rx, ry, depth, seed, bumps=0.08):
    """Floating rock: a lit, slightly rough top, a jagged tapering underside with spikes."""
    b = g.b
    def fn(X, Y, Z):
        X2, Y2 = X[:, :, :1], Y[:, :, :1]
        edge = 1 + 0.5 * (fbm(X2, Y2, 0 * X2, max(rx, ry) * 0.45, seed) - 0.5)
        dn = np.hypot((X2 - cx) / rx, (Y2 - cy) / ry) / edge
        top = zt + bumps * (fbm(X2, Y2, 0 * X2, 0.35, seed + 1) - 0.5) * 2 - 0.25 * dn ** 6
        spikes = np.where(fbm(X2, Y2, 0 * X2, 0.25, seed + 2) > 0.62, 1.6, 1.0)
        h = depth * np.clip(1 - dn, 0, 1) ** 0.8 * (0.55 + 0.9 * fbm(X2, Y2, 0 * X2, 0.45, seed + 3)) * spikes
        inside = (dn < 1) & (Z <= top) & (Z >= top - np.maximum(h, 2 * b))
        strata = 0.12 * np.sin(Z * 9 + 3 * fbm(X, Y, Z, 0.6, seed + 4))
        t = np.clip(tex(X, Y, Z, seed + 5, 0.3, 0.2) * 0.75 + strata + 0.2 * (Z - zt) / depth + 0.18, 0, 0.999)
        out = np.where(Z > top - 2.5 * b, pick(tex(X, Y, Z, seed + 6, 0.3), "rtop"), pick(t, "rock"))
        return np.where(inside, out, 0)
    g.put((cx - rx * 1.3, cy - ry * 1.3, zt - depth * 1.7), (cx + rx * 1.3, cy + ry * 1.3, zt + bumps + b), fn)


def torii(g, cx, cy, z0, span, h, r, broken=0, tilt=0.0, seed=0):
    """Pillars span apart, h tall; broken=-1/+1 snaps that pillar at half height and tilts the beams by tilt degrees."""
    b = g.b
    lean = 0.035
    for s in (-1, 1):
        px = cx + s * span / 2
        hh = h * 0.55 if broken == s else h
        p, q = (px, cy, z0), (px - s * hh * lean, cy, z0 + hh)
        def fn(X, Y, Z, p=p, q=q, hh=hh, s=s):
            d, t = seg_d(X, Y, Z, p, q)
            jag = Z < z0 + hh - (0.25 * fbm(X, Y, Z, 0.08, seed + s) if broken == s else 0)
            grain = np.clip(tex(X, Y, Z, seed + 2, 0.15) * 0.6 + 0.3 * np.sin((X - p[0]) * 40), 0, 0.999)
            return np.where((d <= r) & jag, pick(grain, "wood"), 0)
        g.put((px - r - h * lean - b, cy - r - b, z0), (px + r + h * lean + b, cy + r + b, z0 + hh + b), fn)
        g.put((px - r * 1.35, cy - r * 1.35, z0), (px + r * 1.35, cy + r * 1.35, z0 + 0.16),
              lambda X, Y, Z, px=px: np.where(np.hypot(X - px, Y - cy) <= r * 1.35, pick(tex(X, Y, Z, 3), "dark"), 0))
    piv = (cx - broken * span / 2, z0 + h) if broken else (cx, z0 + h)
    a = math.radians(tilt)
    L, lift, top = span + 1.5, 0.22, z0 + h

    def beams(X, Y, Z):
        Xl = piv[0] + (X - piv[0]) * math.cos(a) + (Z - piv[1]) * math.sin(a)
        Zl = piv[1] - (X - piv[0]) * math.sin(a) + (Z - piv[1]) * math.cos(a)
        u = np.abs(Xl - cx)
        wy = np.abs(Y - cy)
        out = np.zeros(X.shape, np.int64)
        t = tex(X, Y, Z, seed + 7, 0.2)
        nuki = (u < span / 2 + 0.42) & (wy < r * 0.7) & (np.abs(Zl - (z0 + h * 0.78)) < r * 0.55)
        shim = (u < span / 2 + 0.5) & (wy < r * 0.9) & (Zl >= top) & (Zl < top + 0.12)
        zl = top + 0.12 + lift * (u / (L / 2)) ** 2.6
        kasa = (u < L / 2) & (wy < r * 1.15) & (Zl >= zl) & (Zl < zl + 0.17 - 0.05 * (u > L / 2 - 0.15))
        gaku = (u < 0.11) & (wy < r * 0.75) & (Zl > z0 + h * 0.78) & (Zl < top)
        out = np.where(nuki | shim, pick(t, "wood"), out)
        out = np.where(gaku, pick(t * 0.5, "dark"), out)
        out = np.where(kasa, pick(t, "dark"), out)
        if broken:  # the snapped end of the beams is ragged
            out = np.where((Xl - cx) * broken > span / 2 + 0.3 - 0.4 * fbm(X, Y, Z, 0.1, seed + 9), 0, out)
        return out
    ext = L / 2 + 0.6
    g.put((cx - ext - 1.2 * abs(a), cy - r * 1.3, z0 + h * 0.6 - ext * abs(math.sin(a))),
          (cx + ext, cy + r * 1.3, top + 0.6 + ext * abs(math.sin(a))), beams)
    # shimenawa rope with paper strips; on a broken torii it hangs from the standing pillar
    zr = z0 + h * 0.62
    if broken:
        x_a = cx - broken * span / 2
        rope = hang((x_a, cy - r - b, zr), (x_a + broken * span * 0.6, cy - r - b, zr - 0.9), 0.15)
    else:
        rope = hang((cx - span / 2, cy - r - b, zr), (cx + span / 2, cy - r - b, zr), 0.22)
    tube(g, rope, max(B * 1.1, b * 0.6), "rope", seed)
    for p in (rope[2:-2:3] if b <= B * 1.01 else []):  # paper strips only where a block is small enough
        for i in range(5):  # a zigzag paper strip
            z = p - np.array([(i % 2) * b, 0, 0.06 + i * 2 * b])
            box(g, z[0] - b / 2, z[0] + b / 2, z[1] - b / 2, z[1] + b / 2, z[2] - 2 * b, z[2], "paper", seed)


def roof(g, cx, cy, zb, hx, hy, H, seed, turn=0.12):
    """Hip roof with a concave slope and lifted corners."""
    b = g.b
    def fn(X, Y, Z):
        k = np.sqrt(np.clip((Z - zb) / H, 0, 1))
        ry, rx = hy * (1 - k), hx - hy * k
        dx, dy = np.abs(X - cx), np.abs(Y - cy)
        inside = (dx < rx) & (dy < ry) & (Z >= zb) & (Z < zb + H)
        tip = (dx > hx - 0.14) & (dy > hy - 0.14) & (dx < hx + turn) & (dy < hy + turn) & (Z >= zb) & (Z < zb + turn + b)
        course = np.floor((Z - zb) / (2 * b)) % 2 == 0
        t = tex(X, Y, Z, seed, 0.3) * 0.6
        out = np.where(course, pick(t, "roof"), pick(0.4 + t, "roof"))
        out = np.where((dy < 1.5 * b) & (Z > zb + H * 0.8), pick(t, "dark"), out)
        return np.where(inside | tip, out, 0)
    g.put((cx - hx - turn - b, cy - hy - turn - b, zb), (cx + hx + turn + b, cy + hy + turn + b, zb + H + b), fn)


def shrine(g, cx, cy, z0, w, d, seed):
    b = g.b
    box(g, cx - w / 2 - 0.12, cx + w / 2 + 0.12, cy - d / 2 - 0.12, cy + d / 2 + 0.12, z0, z0 + 0.14, "stone", seed)
    box(g, cx - 0.3, cx + 0.3, cy - d / 2 - 0.32, cy - d / 2 - 0.12, z0, z0 + 0.07, "stone", seed)
    zw, hw = z0 + 0.14, 0.78
    box(g, cx - w / 2 + 0.06, cx + w / 2 - 0.06, cy - d / 2 + 0.06, cy + d / 2 - 0.06, zw, zw + hw, "wood", seed, 0.2)
    def front(X, Y, Z):  # shoji panels with a dark lattice
        lat = (np.floor((X - cx) / (3 * b)) % 3 == 0) | (np.floor((Z - zw) / (3 * b)) % 3 == 0)
        return np.where(lat, pick(tex(X, Y, Z, seed), "dark"), pick(tex(X, Y, Z, seed, 0.2), "shoji"))
    g.put((cx - w / 2 + 0.2, cy - d / 2 + 0.06 - b, zw + 0.12), (cx + w / 2 - 0.2, cy - d / 2 + 0.06, zw + hw - 0.1), front)
    for sx in (-1, 0, 1):  # posts
        px = cx + sx * (w / 2 - 0.05)
        box(g, px - 0.05, px + 0.05, cy - d / 2 - 0.02, cy - d / 2 + 0.08, zw, zw + hw, "wood", seed + 1)
    roof(g, cx, cy, zw + hw, w / 2 + 0.32, d / 2 + 0.32, 0.36, seed + 2)
    box(g, cx - w * 0.3, cx + w * 0.3, cy - d * 0.25, cy + d * 0.25, zw + hw + 0.2, zw + hw + 0.5, "wood", seed + 3)
    roof(g, cx, cy, zw + hw + 0.48, w * 0.3 + 0.25, d * 0.25 + 0.25, 0.42, seed + 4, 0.1)


def lantern(g, cx, cy, z0, seed):
    box(g, cx - 0.14, cx + 0.14, cy - 0.14, cy + 0.14, z0, z0 + 0.08, "stone", seed)
    g.put((cx - 0.06, cy - 0.06, z0 + 0.08), (cx + 0.06, cy + 0.06, z0 + 0.38),
          lambda X, Y, Z: np.where(np.hypot(X - cx, Y - cy) < 0.06, pick(tex(X, Y, Z, seed), "stone"), 0))
    box(g, cx - 0.13, cx + 0.13, cy - 0.13, cy + 0.13, z0 + 0.38, z0 + 0.43, "stone", seed + 1)
    box(g, cx - 0.1, cx + 0.1, cy - 0.1, cy + 0.1, z0 + 0.43, z0 + 0.6, "stone", seed + 2)
    box(g, cx - 0.05, cx + 0.05, cy - 0.11, cy + 0.11, z0 + 0.47, z0 + 0.56, "lamp", seed)
    roof(g, cx, cy, z0 + 0.6, 0.17, 0.17, 0.14, seed + 3, 0.04)
    blob(g, (cx, cy, z0 + 0.77), (0.04, 0.04, 0.05), "stone", seed, amp=0.1)


def pillar(g, p, q, r, seed, rope_at=None):
    """Big leaning wooden pillar with cracks; optional rope ring at fraction rope_at along it."""
    b = g.b
    def fn(X, Y, Z):
        d, t = seg_d(X, Y, Z, p, q)
        crack = np.abs(fbm(X, Y, Z * 0.3, 0.3, seed) - 0.5) < 0.02
        out = np.where(crack, pick(tex(X, Y, Z, seed), "dark"), pick(tex(X, Y, Z, seed + 1, 0.25), "wood"))
        out = np.where(d <= r, out, 0)
        if rope_at is not None:
            ring = (d > r - b) & (d <= r + 2 * b) & (np.abs(t - rope_at) * np.linalg.norm(np.subtract(q, p)) < 2.5 * b)
            out = np.where(ring, pick(tex(X, Y, Z, seed + 2, 0.1), "rope"), out)
        return out
    g.put(np.minimum(p, q) - r - 3 * b, np.maximum(p, q) + r + 3 * b, fn)


def stele(g, cx, cy, z0, w, h, seed, broken=True):
    def fn(X, Y, Z):
        jag = Z < z0 + h - (0.2 * fbm(X, Y, Z, 0.07, seed) if broken else 0)
        return np.where(jag, pick(tex(X, Y, Z, seed, 0.15), "stone"), 0)
    g.put((cx - w / 2, cy - w / 2, z0), (cx + w / 2, cy + w / 2, z0 + h), fn)


def banner(g, cx, cy, z0, h, seed):
    b = g.b
    tube(g, [np.array((cx, cy, z0)), np.array((cx, cy, z0 + h))], b * 0.8, "dark", seed)
    tube(g, [np.array((cx - 0.02, cy, z0 + h - 0.06)), np.array((cx + 0.34, cy, z0 + h - 0.06))], b * 0.7, "dark", seed)
    def fn(X, Y, Z):
        zz = z0 + h - 0.08 - Z
        wave = np.abs(Y - cy - 0.03 * np.sin(zz * 9)) < b
        notch = zz > 0.62 - 0.12 * (1 - np.abs((X - cx - 0.17) / 0.15))
        emblem = np.hypot(X - cx - 0.17, zz - 0.22) < 0.07
        col = np.where(emblem, pick(tex(X, Y, Z, seed) * 0.5 + 0.5, "rope"), pick(tex(X, Y, Z, seed, 0.15), "cloth"))
        return np.where(wave & (zz > 0) & ~notch, col, 0)
    g.put((cx + 0.02, cy - 0.1, z0 + h - 0.8), (cx + 0.32, cy + 0.1, z0 + h - 0.08), fn)


def hut(g, cx, cy, z0, w, d, seed, tilt=8.0):
    """Small ruined house: stone base, red walls with a paper window and a door, a slipped gable roof."""
    b = g.b
    box(g, cx - w / 2 - 0.08, cx + w / 2 + 0.08, cy - d / 2 - 0.08, cy + d / 2 + 0.08, z0, z0 + 0.1, "stone", seed)
    box(g, cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2, z0 + 0.1, z0 + 0.52, "wood", seed, 0.15)
    box(g, cx - w * 0.36, cx - w * 0.06, cy - d / 2 - b, cy - d / 2, z0 + 0.22, z0 + 0.42, "shoji", seed)
    box(g, cx + w * 0.08, cx + w * 0.3, cy - d / 2 - b, cy - d / 2, z0 + 0.1, z0 + 0.44, "dark", seed)
    a, zr = math.radians(tilt), z0 + 0.52
    def fn(X, Y, Z):
        Xl = cx + (X - cx) * math.cos(a) + (Z - zr) * math.sin(a)
        Zl = zr - (X - cx) * math.sin(a) + (Z - zr) * math.cos(a)
        hgt = Zl - zr
        inside = (np.abs(Y - cy) < d / 2 + 0.14) & (hgt >= 0) & (hgt < (w / 2 + 0.18 - np.abs(Xl - cx)) * 0.7)
        rows = np.floor(hgt / (2 * b)) % 2 == 0
        return np.where(inside, pick(0.35 + 0.65 * tex(X, Y, Z, seed, 0.2) * np.where(rows, 0.6, 1.0), "roof"), 0)
    g.put((cx - w, cy - d, zr - 0.2), (cx + w, cy + d, zr + w * 0.6), fn)


def cloud(g, cx, cy, cz, L, Hh, seed, n=8, lit=0.0, deep=1.0):
    """Puffy cloud: a row of noisy round puffs on a flat base; bright tops, deep purple undersides."""
    rnd = random.Random(seed)
    puffs = []
    for i in range(n):
        px = cx + rnd.uniform(-0.5, 0.5) * L
        rad = Hh * rnd.uniform(0.5, 1.0) * (1 - 0.45 * abs(px - cx) / (L / 2 + 1e-6))
        puffs.append((px, cy + rnd.uniform(-0.6, 0.6) * Hh * deep, cz + rad * rnd.uniform(0.0, 0.4), rad))
    s = Hh * 0.45
    def fn(X, Y, Z):
        f = np.full(X.shape, -1.0)
        for px, py, pz, rad in puffs:
            f = np.maximum(f, 1 - np.sqrt((X - px) ** 2 + ((Y - py) / deep) ** 2 + (Z - pz) ** 2) / rad)
        n_ = fbm(X, Y, Z, s, seed)
        f += 0.35 * (n_ - 0.5)
        base = cz - 0.15 * Hh * (1 + n_)
        t = (Z - base) / (1.5 * Hh) + 0.35 * (fbm(X, Y, Z, s * 0.5, seed + 1) - 0.5) + lit
        return np.where((f > 0) & (Z > base), pick(np.clip(t, 0, 0.999), "cloud"), 0)
    g.put((cx - L / 2 - Hh * 1.3, cy - Hh * deep * 1.8, cz - 0.4 * Hh), (cx + L / 2 + Hh * 1.3, cy + Hh * deep * 1.8, cz + 1.7 * Hh), fn)


def debris(g, rnd, n, xr, yr, zr, rmax, seed):
    for i in range(n):
        r = rnd.uniform(0.25, 1.0) * rmax
        blob(g, (rnd.uniform(*xr), rnd.uniform(*yr), rnd.uniform(*zr)), (r, r * rnd.uniform(0.7, 1.2), r * rnd.uniform(0.6, 1.1)),
             "rock", seed + i, amp=0.35, s=max(r * 0.6, g.b))


# ------------------------------------------------------------------ the map
def build_lunaire():
    st = Grid(B, (-5.2, -1.9, -5.0), (5.2, 2.2, 0.05))
    near = Grid(B, (-14.0, -2.5, -8.0), (14.0, 9.5, 10.0))
    mid = Grid(2 * B, (-28.0, 4.0, -10.0), (28.0, 42.0, 8.0))
    far = Grid(4 * B, (-62.0, 30.0, -12.0), (62.0, 104.0, 10.0))
    hor = Grid(8 * B, (-110.0, 88.0, -16.0), (110.0, 186.0, 26.0))
    rnd = random.Random(5)

    under_rock(st)
    stage(st)

    # left: a huge leaning pillar tied with rope, an island with a broken torii, broken steles and a banner
    island(near, -9.3, 1.6, -0.5, 1.6, 1.2, 2.0, 31)
    pillar(near, (-9.3, 1.6, -0.6), (-7.5, 1.6, 9.4), 0.38, 32, rope_at=0.62)
    island(near, -6.9, 3.4, 0.55, 2.0, 1.3, 2.3, 33)
    torii(near, -6.8, 3.6, 0.55, 2.0, 2.7, 0.12, broken=1, tilt=-14, seed=34)
    sag = hang((-8.0, 1.2, 5.6), (-7.75, 3.4, 2.75), 0.45)
    tube(near, sag, near.b * 1.2, "rope", 35)
    for p in sag[2:-2:3]:
        box(near, p[0] - near.b / 2, p[0] + near.b / 2, p[1] - near.b, p[1], p[2] - 0.2, p[2] - 0.05, "paper", 36)
    stele(near, -5.6, 3.0, 0.5, 0.26, 0.75, 37)
    stele(near, -8.1, 2.5, 0.45, 0.32, 1.05, 38)
    stele(near, -5.2, 3.8, 0.5, 0.2, 0.45, 39)
    banner(near, -8.7, 3.0, 0.5, 1.5, 40)

    # right: a cliff island with a big torii, a shrine, a stone lantern and a small sign
    island(near, 8.6, 3.3, 0.4, 2.9, 1.9, 2.9, 41)
    torii(near, 7.6, 2.5, 0.4, 2.6, 3.6, 0.15, seed=42)
    shrine(near, 9.5, 4.0, 0.4, 1.7, 1.3, 43)
    lantern(near, 8.75, 1.75, 0.38, 44)
    tube(near, [np.array((6.25, 1.9, 0.4)), np.array((6.25, 1.9, 1.1))], near.b * 0.8, "dark", 45)
    box(near, 6.1, 6.55, 1.86, 1.94, 0.85, 1.08, "wood", 46)
    debris(near, rnd, 22, (-11.0, -4.8), (-0.5, 5.0), (-2.5, 4.0), 0.16, 300)
    debris(near, rnd, 22, (4.8, 11.5), (-0.5, 5.0), (-2.8, 3.5), 0.16, 400)
    debris(near, rnd, 6, (-4.2, 4.2), (2.0, 6.0), (-3.6, -2.6), 0.1, 500)

    # clouds at the islands' feet, leaving the void under the stage open
    for (x, y, z, L, H, s) in ((-8.5, 5.5, -2.6, 5.5, 0.9, 1), (-4.6, 7.5, -3.4, 4.5, 0.8, 2), (8.8, 6.0, -2.4, 6.0, 1.0, 3),
                               (4.4, 7.8, -3.6, 4.0, 0.8, 4), (-10.0, 3.5, -1.8, 3.0, 0.8, 5), (10.0, 4.0, -1.6, 3.0, 0.9, 6)):
        cloud(near, x, y, z, L, H, 600 + s, n=9, deep=0.9)
    for i in range(8):  # a lower layer filling the bottom corners
        x = rnd.choice((-1, 1)) * rnd.uniform(3.5, 9.5)
        cloud(near, x, rnd.uniform(6.0, 7.5), rnd.uniform(-6.2, -5.0), rnd.uniform(3, 6), rnd.uniform(0.8, 1.2), 650 + i, n=9, deep=0.8)

    # middle distance: a small ruined house, a torii island, a cloud sea with an open gap in the centre
    island(mid, -3.6, 10.5, 1.1, 1.25, 0.9, 1.3, 51)
    hut(mid, -3.6, 10.6, 1.1, 1.0, 0.75, 52)
    island(mid, 4.9, 15.0, 1.9, 1.5, 1.0, 1.4, 53)
    torii(mid, 4.9, 15.0, 1.9, 1.2, 1.5, 0.12, seed=54)
    debris(mid, rnd, 18, (-14, 14), (9, 24), (-1.5, 4.0), 0.22, 700)
    for i in range(30):
        x, y = rnd.uniform(-16, 16), rnd.uniform(11, 33)
        if abs(x) < 3.0 + (34 - y) * 0.12 and y < 24:
            x += math.copysign(4.5, x)
        cloud(mid, x, y, rnd.uniform(-5.0, -3.4), rnd.uniform(4, 9), rnd.uniform(0.9, 1.6), 800 + i, n=10)
    for i in range(14):
        x = rnd.choice((-1, 1)) * rnd.uniform(4, 20)
        cloud(mid, x, rnd.uniform(10, 22), rnd.uniform(-7.0, -5.5), rnd.uniform(5, 10), rnd.uniform(1.0, 1.6), 850 + i, n=10)

    # far: tiny islands, a dense cloud sea; on the horizon, tall banks that catch the moon light
    island(far, 2.2, 36.0, 2.6, 1.4, 1.0, 1.2, 61)
    torii(far, 2.2, 36.0, 2.6, 1.3, 1.6, 0.15, seed=62)
    island(far, -6.0, 44.0, 3.2, 1.2, 0.8, 1.0, 63)
    for i in range(46):
        cloud(far, rnd.uniform(-46, 46), rnd.uniform(40, 96), rnd.uniform(-6.5, -3.0), rnd.uniform(8, 20),
              rnd.uniform(1.6, 3.0), 900 + i, n=12, lit=0.05)
    for i in range(34):
        x = rnd.uniform(-80, 80)
        moon = math.exp(-((x - 28) / 22) ** 2)
        cloud(hor, x, rnd.uniform(112, 168), rnd.uniform(-8, -2), rnd.uniform(18, 36), rnd.uniform(3.5, 6.0) + 5 * moon,
              1000 + i, n=12, lit=0.1 + 0.25 * moon)

    groups = {"stage": st, "near": near, "mid": mid, "far": far, "horizon": hor}
    for k, gr in groups.items():
        assert not gr.cut(), f"{k}: {gr.cut()} blocks touch the grid bounds"
    return {k: gr.group() for k, gr in groups.items()}


if __name__ == "__main__":
    g = build_lunaire()
    for k, v in g.items():
        print(k, int((v["c"] > 0).sum()), "blocks", v["c"].shape)
    assert int((g["stage"]["c"] > 0).sum()) > 100000
