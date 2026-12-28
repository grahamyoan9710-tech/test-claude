# Block sets for the maps, Minecraft-Dungeons-like: textured blocks (6x6 texels each, original procedural textures),
# small enough that a texel reads as one pixel of pixel art. No bpy here: Unity meshes the same data.
# build_lunaire() -> {group: {"b": block size (BU), "lo": grid corner (BU), "c": uint8 grid of material indices (0 = air)},
#                     "lights": [((x, y, z), "#rrggbb", watts)]}
# MATS[i] = (type, shade); atlas() -> (colour, glow) images: row i = material i, columns = VAR variants x (top, side, bottom).
# The mesher picks a block's variant with variant(i, j, k). Axes: x right, y away from the camera, z up; 1 BU = 100 game
# units; the main floor's top is z = 0. Far groups use bigger blocks so a texel stays about one screen pixel.
import math, random
import numpy as np

B = 0.12        # near block: one 6x6 texture texel ~ one art pixel at 960 px (the stage is ~87 blocks wide)
TEX, VAR = 6, 4  # texels per block side, texture variants per material

# type: (pattern, base colour per shade dark -> light, glow strength). Colours: Abime Lunaire's purples, pushed brighter and
# more saturated like Minecraft Dungeons, with its accents: lacquer red, warm lanterns, glowing runes and crystals.
TYPES = {
    "tile":    ("tile",   ["#9c84c8", "#ae96d8", "#c0aae6"], 0),
    "inlay":   ("inlay",  ["#c858d0", "#e070e4"], 1.4),
    "brick":   ("brick",  ["#55427a", "#634e8a", "#725c9a"], 0),
    "rune":    ("rune",   ["#4a3868"], 1.6),
    "trim":    ("trim",   ["#3a2a58", "#4a3868"], 0),
    "rock":    ("rock",   ["#2c1c40", "#38244e", "#45305e", "#533a6e", "#62467e"], 0),
    "moss":    ("moss",   ["#2a8272", "#329884", "#3eac94"], 0),
    "vine":    ("vine",   ["#1e5a58", "#28706a"], 0.8),
    "crystal": ("crystal", ["#8a3ad8", "#b058f8"], 1.0),
    "wood":    ("wood",   ["#a01e34", "#bc2a40", "#d43a50"], 0),
    "dark":    ("rock",   ["#1e1226", "#2a1a34"], 0),
    "rope":    ("rope",   ["#c8b28e", "#e0ccaa"], 0),
    "paper":   ("paper",  ["#f2e2f6"], 0.5),
    "stone":   ("stone",  ["#6a5c8a", "#7c6e9c", "#8e80ae"], 0),
    "roof":    ("roof",   ["#2e2248", "#3a2c58"], 0),
    "shoji":   ("paper",  ["#ffb870"], 0.9),
    "lamp":    ("lamp",   ["#ff8a30"], 0.55),
    "plank":   ("plank",  ["#5a3a6a", "#6a4a7a"], 0),
    "cloth":   ("cloth",  ["#a01e3a"], 0),
    "gold":    ("trim",   ["#d8a040"], 0.4),
    "cloud":   ("cloud",  ["#3e1a6a", "#4c2078", "#5c2a88", "#6c3498", "#7e42a8", "#9052b8", "#a466c6", "#b87cd2",
                           "#cc94dc", "#e0aee6", "#f0c8ee"], 0.2),
}
MATS, IDX, GLOW = [("air", 0)], {}, [0.0]
for _n, (_p, _cols, _g) in TYPES.items():
    IDX[_n] = np.arange(len(MATS), len(MATS) + len(_cols))
    MATS += [(_n, s) for s in range(len(_cols))]
    GLOW += [_g] * len(_cols)
assert len(MATS) < 255


# ------------------------------------------------------------------ noise (deterministic, numpy only)
def _hash(i, j, k, seed):
    h = (i * 73856093) ^ (j * 19349663) ^ (k * 83492791) ^ (seed * 2654435761 % 4294967291)
    h = (h ^ (h >> 13)) * 1274126177
    return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0


def variant(i, j, k):
    """Texture variant of block (i, j, k) of a grid (Unity must use the same formula)."""
    return (_hash(np.asarray(i, np.int64), np.asarray(j, np.int64), np.asarray(k, np.int64), 77) * VAR).astype(int) % VAR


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


def tex(X, Y, Z, seed, s=0.5, grain=0.15):
    """Shade value 0..1 across a surface: soft patches and a little per-block grain (the texture does the detail)."""
    t = (1 - grain) * fbm(X, Y, Z, s, seed) + grain * cellrand(X, Y, Z, seed)
    return np.clip((t - 0.5) * 1.6 + 0.5, 0, 0.999)


def pick(t, name):
    r = IDX[name]
    return r[np.clip((np.asarray(t) * len(r)).astype(int), 0, len(r) - 1)]


# ------------------------------------------------------------------ textures (6x6, sRGB 0..1)
def _hx(s):
    return np.array([int(s[i:i + 2], 16) for i in (1, 3, 5)], np.float64) / 255


GLYPHS = [["X..X", ".XX.", ".XX.", "X..X"], [".XX.", "X..X", ".XX.", ".X.."],
          ["XXX.", "..X.", ".XXX", ".X.."], ["X.X.", "XXX.", "..X.", "..XX"]]


def _tile(pat, col, face, v, seed):
    """One face texture: face 0 top, 1 side, 2 bottom; v = variant. Returns colour (6, 6, 3) and glow mask (6, 6)."""
    r = np.random.default_rng(seed)
    c = _hx(col)
    t = np.ones((TEX, TEX, 1)) * c   # flat faces: per-texel noise reads as grain once point-sampled
    y, x = np.mgrid[0:TEX, 0:TEX]
    g = np.zeros((TEX, TEX))
    lit, dim = 1.08, 0.88   # soft bevels: strong 1-px block edges read as grain
    if pat in ("tile", "inlay"):
        t[(y == 0) | (x == 0)] *= lit
        t[(y == 5) | (x == 5)] *= dim
        if pat == "inlay":
            g[:] = 0.6; g[(y == 0) | (x == 0) | (y == 5) | (x == 5)] = 0.2
        elif v == 1:
            t[2 + r.integers(0, 2), 1:4] *= 0.9  # a faint scratch
    elif pat in ("brick", "rune", "stone"):
        if face == 1:
            mort = (y == 2) | (y == 5) | ((y < 2) & (x == (5 if v % 2 else 2))) | ((y > 2) & (y < 5) & (x == (2 if v % 2 else 5)))
            if pat == "stone":
                mort = (y % 3 == 2) | (x % 3 == (y // 3) % 3)
            t[mort] *= 0.72
            t[(y == 0) | (y == 3)] *= 1.1
            if pat == "rune":
                gl = np.array([[ch == "X" for ch in row] for row in GLYPHS[v]])
                m = np.zeros((TEX, TEX), bool); m[1:5, 1:5] = gl
                t[m] = _hx("#ff9ef0"); g[m] = 1
        else:
            t[(y == 0) | (x == 0)] *= lit; t[(y == 5) | (x == 5)] *= dim
    elif pat == "trim":
        if face == 1:
            t[y == 0] *= 1.35; t[y == 5] *= 0.6; t[y == 3] *= 0.85
        else:
            t[(y == 0) | (x == 0)] *= lit; t[(y == 5) | (x == 5)] *= dim
    elif pat == "rock":
        t = np.ones((TEX, TEX, 1)) * c
        t[(y == 0) | (x == 0)] *= 1.12
        t[(y == 5) | (x == 5)] *= 0.8
        if v == 2:
            t[1 + (x % 2), x] *= 0.75
    elif pat == "moss":
        rock = np.ones((TEX, TEX, 1)) * _hx("#45305e")
        if face == 1:  # moss hangs over the top of the side, in drips
            drip = np.array([r.integers(1, 4) for _ in range(TEX)])
            t = np.where((y < drip[x])[..., None], t, rock)
        elif face == 2:
            t = rock
        if face == 0 and v == 1:  # one little flower on a quarter of the blocks
            t[2, 3] = _hx("#f0a0e0")
    elif pat == "vine":
        t[:, (x[0] + v) % 3 == 0] *= 0.8
        if v == 0:  # a glowing bud
            bx, by = r.integers(1, 5, 2)
            t[by, bx] = _hx("#ff8ee6"); g[by, bx] = 1
    elif pat == "crystal":
        t[(x + y) % 4 == 0] *= 1.35; t[(x - y) % 5 == 0] *= 0.78
        g[:] = 0.7; g[(x + y) % 4 == 0] = 1
    elif pat == "wood":
        if face == 1:
            t[:, 0] *= 1.08; t[:, 5] *= 0.88
        else:
            t[(y == 0) | (x == 0)] *= 1.1; t[2:4, 2:4] *= 0.85
    elif pat == "plank":
        t[y % 3 == 2] *= 0.62; t[(y % 3 == 0) & (x == (1 + v) % 6)] *= 0.8
    elif pat == "roof":
        t[y % 3 == 0] *= 0.62; t[(y % 3 == 1) & ((x + y // 3 * 2) % 3 == 0)] *= 1.2
    elif pat == "paper":
        t[(x == 0) | (y == 0) | (x == 5) | (y == 5)] = c * 0.3
        g[:] = 1; g[(x == 0) | (y == 0) | (x == 5) | (y == 5)] = 0
    elif pat == "lamp":
        g[:] = 1; t[(x == 0) | (x == 5)] *= 0.8
    elif pat == "rope":
        t[(x + y) % 3 == 0] *= 0.75
    elif pat == "cloth":
        t[(x + y) % 2 == 0] *= 0.9; t[y == 5] *= 0.7
    elif pat == "cloud":
        t = t * 0.6 + np.ones((TEX, TEX, 1)) * c * 0.4
    return np.clip(t, 0, 1), g


def atlas():
    """(colour, glow) sRGB arrays, top-left origin: row m = material m (6 px tall), column (v * 3 + face) * 6."""
    n = len(MATS)
    col = np.zeros((TEX * n, TEX * VAR * 3, 3)); glow = np.zeros_like(col)
    for m, (name, shade) in enumerate(MATS):
        if m == 0:
            continue
        pat, cols, gs = TYPES[name]
        for v in range(VAR):
            for face in range(3):
                t, g = _tile(pat, cols[shade], face, v, m * 131 + v * 7 + face)
                ys, xs = m * TEX, (v * 3 + face) * TEX
                col[ys:ys + TEX, xs:xs + TEX] = t
                glow[ys:ys + TEX, xs:xs + TEX] = t * (g * gs / 2.4)[..., None]
    return col, np.clip(glow, 0, 1)


# ------------------------------------------------------------------ grid
class Grid:
    def __init__(s, b, lo, hi):
        s.b, s.hi = b, np.array(hi, float)
        s.lo = np.floor(np.array(lo, float) / b + 1e-9) * b   # block faces on multiples of b: the floor top lands on z = 0
        s.c = np.zeros([int(math.ceil((h - l) / b)) for l, h in zip(s.lo, hi)], np.uint8)

    def put(s, lo, hi, fn):
        """fn(X, Y, Z) -> material per block centre inside the box lo..hi (BU); 0 keeps, 255 carves."""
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


# face: normal, right, up (right x up = normal, so the quad is counter-clockwise from outside), atlas face (top/side/bottom)
FACES = [((1, 0, 0), (0, 1, 0), (0, 0, 1), 1), ((-1, 0, 0), (0, -1, 0), (0, 0, 1), 1), ((0, 1, 0), (-1, 0, 0), (0, 0, 1), 1),
         ((0, -1, 0), (1, 0, 0), (0, 0, 1), 1), ((0, 0, 1), (1, 0, 0), (0, 1, 0), 0), ((0, 0, -1), (-1, 0, 0), (0, 1, 0), 2)]
AO = np.array([0.45, 0.62, 0.8, 1.0])  # Minecraft-style corner shade: 0..3 open neighbours


def faces(grp):
    """One quad per exposed block face. Returns vertices (4F, 3) in BU, atlas texel coords (4F, 2), normals (F, 3),
    corner light (4F,): voxel ambient occlusion."""
    c, b, lo = grp["c"], grp["b"], np.array(grp["lo"])
    gi = np.round(lo / b).astype(np.int64)  # global block index offset: variants line up across groups of one size
    solid = c > 0
    pad = np.pad(solid, 1)
    verts, uvs, nrm, ao = [], [], [], []
    for n, r, u, face in FACES:
        ax = [i for i in range(3) if n[i]][0]
        here, there = [slice(None)] * 3, [slice(None)] * 3
        here[ax], there[ax] = (slice(0, -1), slice(1, None)) if n[ax] > 0 else (slice(1, None), slice(0, -1))
        open_ = solid.copy()
        open_[tuple(here)] &= ~solid[tuple(there)]
        idx = np.argwhere(open_)
        cen = lo + (idx + 0.5 + 0.5 * np.array(n)) * b
        R, U = np.array(r) * b / 2, np.array(u) * b / 2
        verts.append(np.stack([cen - R - U, cen + R - U, cen + R + U, cen - R + U], 1).reshape(-1, 3))
        mat = c[open_].astype(np.float64)
        var = variant(idx[:, 0] + gi[0], idx[:, 1] + gi[1], idx[:, 2] + gi[2])
        e = 0.02  # stay inside the tile
        u0, u1 = (var * 3 + face) * TEX + e, (var * 3 + face + 1) * TEX - e
        v0, v1 = mat * TEX + e, (mat + 1) * TEX - e   # texel rows from the top of the atlas
        uvs.append(np.stack([np.stack([u0, v1], 1), np.stack([u1, v1], 1), np.stack([u1, v0], 1), np.stack([u0, v0], 1)], 1).reshape(-1, 2))
        nrm.append(np.repeat([n], len(idx), 0))
        q = idx + 1 + np.array(n)  # the block in front of the face, in the padded grid
        def at(o):
            p = q + o
            return pad[p[:, 0], p[:, 1], p[:, 2]].astype(int)
        r_, u_ = np.array(r), np.array(u)
        cs = []
        for sr, su in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            s1, s2, cn = at(sr * r_), at(su * u_), at(sr * r_ + su * u_)
            cs.append(np.where((s1 & s2) > 0, 0, 3 - s1 - s2 - cn))
        ao.append(AO[np.stack(cs, 1).reshape(-1)])
    return (np.concatenate(verts), np.concatenate(uvs), np.concatenate(nrm).astype(np.float64), np.concatenate(ao))


def seg_d(X, Y, Z, p, q):
    """Distance to the segment p-q and the position t (0..1) along it."""
    p, q = np.asarray(p, float), np.asarray(q, float)
    d = q - p
    t = np.clip(((X - p[0]) * d[0] + (Y - p[1]) * d[1] + (Z - p[2]) * d[2]) / max(d @ d, 1e-12), 0, 1)
    return np.sqrt((X - p[0] - t * d[0]) ** 2 + (Y - p[1] - t * d[1]) ** 2 + (Z - p[2] - t * d[2]) ** 2), t


def box(g, x0, x1, y0, y1, z0, z1, name, seed=0, s=0.5):
    g.put((x0, y0, z0), (x1, y1, z1), lambda X, Y, Z: pick(tex(X, Y, Z, seed, s), name))


def tube(g, pts, r, name, seed=0):
    """A rope, root, vine or pole through the points, radius r."""
    for p, q in zip(pts[:-1], pts[1:]):
        def fn(X, Y, Z, p=p, q=q):
            d, _ = seg_d(X, Y, Z, p, q)
            return np.where(d <= r, pick(tex(X, Y, Z, seed, 0.3), name), 0)
        g.put(np.minimum(p, q) - r - g.b, np.maximum(p, q) + r + g.b, fn)


def hang(a, b_, sag, n=12):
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
        t = tex(X, Y, Z, seed + 5) if shade is None else shade(X, Y, Z)
        return np.where(d < (1 + amp * (n - 0.5) * 2) ** 2, pick(t, name), 0)
    g.put(np.asarray(c) - rad * (1 + amp), np.asarray(c) + rad * (1 + amp), fn)


def crystals(g, rnd, n, xr, yr, zr, seed, up=True):
    """Glowing crystal clusters: a few leaning spikes."""
    for i in range(n):
        base = np.array((rnd.uniform(*xr), rnd.uniform(*yr), rnd.uniform(*zr)))
        for _ in range(rnd.randint(2, 4)):
            L = rnd.uniform(0.2, 0.45) * (1 if up else -1)
            tip = base + np.array((rnd.uniform(-0.2, 0.2), rnd.uniform(-0.1, 0.1), L))
            def fn(X, Y, Z, base=base, tip=tip):
                d, t = seg_d(X, Y, Z, base, tip)
                return np.where(d <= g.b * (1.2 - 1.0 * t), pick(cellrand(X, Y, Z, seed), "crystal"), 0)
            g.put(np.minimum(base, tip) - 0.25, np.maximum(base, tip) + 0.25, fn)


# ------------------------------------------------------------------ pieces
STAGE_X, STAGE_Y0, STAGE_Y1 = 5.2, -1.3, 1.5   # main stage: Solid(-520, 520, 0, 70)
LIGHTS = []


def stage(g):
    """The playable slab: tiled top with a glowing inlaid ring, a brick band with glowing runes, a heavy trim."""
    b = g.b
    x0, x1, y0, y1 = -STAGE_X, STAGE_X, STAGE_Y0, STAGE_Y1

    def fn(X, Y, Z):
        kz = np.floor(-Z / b).astype(int)                       # block row from the top (0 = top layer)
        e = np.minimum.reduce([X - x0, x1 - X, Y - y0, y1 - Y])   # distance in from the slab side
        ein = np.floor(e / b).astype(int)
        lip = kz == 5
        body = (kz >= 0) & (kz <= 6) & ((e > 0) | (lip & (e > -b)))
        body &= ~((ein == 0) & (kz == 0) & ((X - x0 < b) | (x1 - X < b)) & ((Y - y0 < b) | (y1 - Y < b)))  # soft corners
        t = tex(X, Y, Z, 3, 0.8)
        out = pick(t, "brick")
        u = np.floor((np.where((Y - y0 < b) | (y1 - Y < b), X, Y) + 20) / b).astype(int)
        out = np.where((kz >= 2) & (kz <= 3) & (ein == 0) & (u % 4 == 1), IDX["rune"][0], out)
        out = np.where(lip | (kz == 6), pick(t, "trim"), out)
        ring = np.abs(np.hypot(X / 2.1, (Y - 0.1) / 1.05) - 1) * 1.05 < b * 1.05   # 2 blocks wide: the floor is seen edge-on
        ring |= np.abs(np.hypot(X / 1.6, (Y - 0.1) / 0.7) - 1) * 0.7 < b * 0.55
        tops = np.where(ein < 2, pick(0.75 + 0.25 * t, "tile"), pick(t * 0.8, "tile"))
        tops = np.where(ring, pick(t, "inlay"), tops)
        out = np.where(kz == 0, tops, out)
        return np.where(body, out, 0)
    g.put((x0 - b, y0 - b, -7 * b), (x1 + b, y1 + b, 0), fn)
    for sx in (-1, 1):  # stone lanterns at the back corners: warm light pools on the floor
        lantern(g, sx * (STAGE_X - 0.35), STAGE_Y1 - 0.3, 0.0, 70 + sx)


def under_rock(g, seed=21):
    """Lumpy rock under the slab, crystal clusters, hanging vines with glowing buds, a few loose stones."""
    zt = -7 * g.b
    rnd = random.Random(seed)
    xs = np.linspace(-STAGE_X + 0.7, STAGE_X - 0.7, 8)
    for i, cx in enumerate(xs):
        rx, rz = rnd.uniform(0.8, 1.1), 1.0 + 1.6 * (1 - (cx / STAGE_X) ** 2) + rnd.uniform(0, 0.5)
        c = (cx, 0.15 + rnd.uniform(-0.15, 0.15), zt + 0.15)
        def shade(X, Y, Z, c=c):
            return np.clip(tex(X, Y, Z, seed + 40, 0.5) * 0.7 + 0.3 * (Z - c[2]) / 2.0 + 0.3, 0, 0.999)
        blob(g, c, (rx, 1.25, rz), "rock", seed + i, amp=0.35, s=0.6, shade=shade)
        blob(g, (cx + rnd.uniform(-0.4, 0.4), 0.1 + rnd.uniform(-0.5, 0.5), zt - rz * rnd.uniform(0.8, 1.0)),
             (rx * 0.35, 0.45, rz * 0.45), "rock", seed + 50 + i, amp=0.4, s=0.35, shade=shade)
    g.put((-6.5, -2.5, zt), (6.5, 2.5, 1.5), lambda X, Y, Z: np.full(X.shape, 255))  # rock stays under the slab (built next)
    crystals(g, rnd, 4, (-4.2, 4.2), (-1.0, -0.6), (-2.6, -1.2), seed + 90, up=False)
    for i in range(16):  # vines: hanging strands from the slab's front
        x = -STAGE_X + 0.3 + i * (2 * STAGE_X - 0.6) / 15 + rnd.uniform(-0.15, 0.15)
        y = STAGE_Y0 + rnd.uniform(0.0, 0.2)
        L, ph = rnd.uniform(0.5, 1.8), rnd.uniform(0, 6)
        pts = [np.array((x + 0.08 * math.sin(ph + t * 4), y - 0.03 * t, zt - L * t)) for t in np.linspace(0, 1, 8)]
        tube(g, pts, g.b * 0.55, "vine", seed + i)
    for i in range(6):
        r = rnd.uniform(0.08, 0.18)
        blob(g, (rnd.uniform(-4.5, 4.5), rnd.uniform(-0.8, 0.8), zt - rnd.uniform(1.5, 3.0)), (r, r, r * 0.9), "rock",
             seed + 80 + i, amp=0.3, s=0.15)


def platform(g, x0, x1, z, seed):
    """Floating pass-through ledge (Thin, top at z): tiled top, brick underside, a hanging crystal."""
    y0, y1 = -0.55, 0.85
    def fn(X, Y, Z):
        e = np.minimum.reduce([X - x0, x1 - X, Y - y0, y1 - Y])
        kz = np.floor((z - Z) / g.b).astype(int)
        under = (kz == 2) & (e > 2 * g.b)
        body = ((kz <= 1) & (e > 0)) | under
        t = tex(X, Y, Z, seed, 0.6)
        out = np.where(kz == 0, pick(np.where(e < 2 * g.b, 0.8 + 0.2 * t, 0.3 + 0.4 * t), "tile"), pick(t, "brick"))
        out = np.where(under, pick(t, "trim"), out)
        return np.where(body & (kz >= 0), out, 0)
    g.put((x0, y0, z - 3 * g.b), (x1, y1, z), fn)
    rnd = random.Random(seed)
    crystals(g, rnd, 1, ((x0 + x1) / 2 - 0.2, (x0 + x1) / 2 + 0.2), (0.0, 0.2), (z - 3 * g.b, z - 3 * g.b), seed + 1, up=False)
    for xx in (x0 + 0.25, x1 - 0.25):  # chains up into the dark: the ledges hang from nothing you can see
        tube(g, [np.array((xx, 0.6, z)), np.array((xx, 0.6, z + 6.0))], g.b * 0.45, "dark", seed)


def cliff(g, side, seed):
    """Side cliff with a built wall facing the stage: Solid(700..1060 x side, top 2.6 BU, down to -3 BU).
    Launched fighters bounce off its wall; strong launches fly over it."""
    b = g.b
    xw, zt, zb = 7.0 * side, 2.6, -1.8
    lo_x, hi_x = min(xw, 10.8 * side), max(xw, 10.8 * side)
    y0, y1 = -0.95, 3.6
    def fn(X, Y, Z):
        dw = (X - xw) * side                                     # depth behind the wall face
        jag = 0.3 * fbm(X, 0 * Y, Z, 1.1, seed)
        front = y0 + jag * np.clip(dw / 0.6, 0, 1)                # the rock front bulges and dents; the wall edge stays straight
        inside = (dw >= 0) & (Y > front) & (Y < y1 - 0.4 * fbm(X, Y, 0 * Z, 0.8, seed + 2)) & (dw < 3.8)
        top = zt - np.where(dw < 0.3, 0.0, 0.12 * fbm(X, Y, 0 * Z, 0.5, seed + 3))
        under = zb - 1.8 * np.clip(1 - np.abs(Y - 1.1) / 2.4, 0, 1) * (0.4 + fbm(X, Y, 0 * Z, 0.35, seed + 4)) * np.clip(dw / 1.5, 0.2, 1)
        body = inside & (Z <= top) & (Z >= under)
        t = np.clip(tex(X, Y, Z, seed + 5, 1.2, 0.05) * 0.8 + 0.2 * (Z - zb) / 4.4, 0, 0.999)
        out = pick(t, "rock")
        ledge = Z > top - 1.5 * b
        out = np.where(ledge, pick(tex(X, Y, Z, seed + 7), "moss"), out)
        wall = (dw < 2 * b) & (Z > zb + 0.2)
        pil = np.floor((Y + 20) / b).astype(int) % 8 == 0
        out = np.where(wall, pick(t, "brick"), out)
        out = np.where(wall & ((np.abs(Z - 1.0) < b * 0.6) | (Z > zt - b)), pick(t, "trim"), out)
        body &= ~((dw < b) & ~pil & (Z > zb + 0.2) & (Z < zt - b))  # pilasters stand one block out of the wall
        return np.where(body, out, 0)
    g.put((lo_x - 0.3, y0 - 0.2, zb - 2.0), (hi_x + 0.3, y1 + 0.5, zt + b), fn)
    rnd = random.Random(seed)
    crystals(g, rnd, 4, (lo_x + 0.4, hi_x - 0.4), (-1.0, 2.5), (zb - 0.8, zb - 0.2), seed + 9, up=False)
    crystals(g, rnd, 3, (lo_x + 0.6, hi_x - 0.4), (-0.5, -0.3), (-1.4, 1.5), seed + 10, up=True)
    for i in range(12):
        x = xw + side * rnd.uniform(0.1, 3.2)
        z0 = zt - 0.05
        pts = [np.array((x, y0 + 0.35, z0 - L)) for L in np.linspace(0, rnd.uniform(0.5, 1.6), 6)]
        tube(g, pts, g.b * 0.55, "vine", seed + 20 + i)
    for z in (0.35, 1.7):  # wall lanterns: warm pools of light on the bricks
        sconce(g, xw - side * 0.05, -0.2, z, side)


def sconce(g, x, y, z, side):
    b = g.b
    box(g, x - b if side > 0 else x, x if side > 0 else x + b, y - b, y + b, z - b, z + b, "dark", 5)
    lx = x - side * 1.5 * b
    box(g, lx - b, lx + b, y - b, y + b, z, z + 3 * b, "lamp", 6)
    box(g, lx - 1.5 * b, lx + 1.5 * b, y - 1.5 * b, y + 1.5 * b, z + 3 * b, z + 4 * b, "dark", 7)
    LIGHTS.append(((lx, y - 0.3, z + 0.18), "#ff9a40", 80.0))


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
            jag = Z < z0 + hh - (0.25 * fbm(X, Y, Z, 0.1, seed + s) if broken == s else 0)
            return np.where((d <= r) & jag, pick(tex(X, Y, Z, seed + 2, 0.4), "wood"), 0)
        g.put((px - r - h * lean - b, cy - r - b, z0), (px + r + h * lean + b, cy + r + b, z0 + hh + b), fn)
        g.put((px - r * 1.4, cy - r * 1.4, z0), (px + r * 1.4, cy + r * 1.4, z0 + 0.2),
              lambda X, Y, Z, px=px: np.where(np.hypot(X - px, Y - cy) <= r * 1.4, pick(tex(X, Y, Z, 3), "dark"), 0))
    piv = (cx - broken * span / 2, z0 + h) if broken else (cx, z0 + h)
    a = math.radians(tilt)
    L, lift, top = span + 1.5, 0.22, z0 + h

    def beams(X, Y, Z):
        Xl = piv[0] + (X - piv[0]) * math.cos(a) + (Z - piv[1]) * math.sin(a)
        Zl = piv[1] - (X - piv[0]) * math.sin(a) + (Z - piv[1]) * math.cos(a)
        u, wy = np.abs(Xl - cx), np.abs(Y - cy)
        out = np.zeros(X.shape, np.int64)
        t = tex(X, Y, Z, seed + 7, 0.4)
        nuki = (u < span / 2 + 0.42) & (wy < r * 0.8) & (np.abs(Zl - (z0 + h * 0.78)) < max(r * 0.55, b * 0.6))
        shim = (u < span / 2 + 0.5) & (wy < r * 0.9) & (Zl >= top) & (Zl < top + max(0.12, b))
        zl = top + max(0.12, b) + lift * (u / (L / 2)) ** 2.6
        kasa = (u < L / 2) & (wy < r * 1.15) & (Zl >= zl) & (Zl < zl + max(0.17, 1.5 * b))
        gaku = (u < max(0.11, b * 0.6)) & (wy < r * 0.8) & (Zl > z0 + h * 0.78) & (Zl < top)
        out = np.where(nuki | shim, pick(t, "wood"), out)
        out = np.where(gaku, IDX["gold"][0], out)
        out = np.where(kasa, pick(t, "dark"), out)
        if broken:  # the snapped end of the beams is ragged
            out = np.where((Xl - cx) * broken > span / 2 + 0.3 - 0.4 * fbm(X, Y, Z, 0.12, seed + 9), 0, out)
        return out
    ext = L / 2 + 0.6
    g.put((cx - ext - 1.2 * abs(a), cy - r * 1.4, z0 + h * 0.6 - ext * abs(math.sin(a))),
          (cx + ext, cy + r * 1.4, top + 0.8 + ext * abs(math.sin(a))), beams)
    zr = z0 + h * 0.62  # shimenawa rope with paper strips; on a broken torii it hangs from the standing pillar
    if broken:
        x_a = cx - broken * span / 2
        rope = hang((x_a, cy - r - b, zr), (x_a + broken * span * 0.6, cy - r - b, zr - 0.9), 0.15)
    else:
        rope = hang((cx - span / 2, cy - r - b, zr), (cx + span / 2, cy - r - b, zr), 0.22)
    tube(g, rope, max(B * 0.6, b * 0.5), "rope", seed)
    for p in (rope[2:-2:3] if b <= B * 1.01 else []):  # paper strips only where a block is small enough
        box(g, p[0] - b / 2, p[0] + b / 2, p[1] - b / 2, p[1] + b / 2, p[2] - 0.25, p[2] - 0.05, "paper", seed)


def roof(g, cx, cy, zb, hx, hy, H, seed, turn=0.14):
    """Hip roof with a concave slope and lifted corners."""
    b = g.b
    def fn(X, Y, Z):
        k = np.sqrt(np.clip((Z - zb) / H, 0, 1))
        ry, rx = hy * (1 - k), hx - hy * k
        dx, dy = np.abs(X - cx), np.abs(Y - cy)
        inside = (dx < rx) & (dy < ry) & (Z >= zb) & (Z < zb + H)
        tip = (dx > hx - 0.16) & (dy > hy - 0.16) & (dx < hx + turn) & (dy < hy + turn) & (Z >= zb) & (Z < zb + turn + b)
        out = pick(tex(X, Y, Z, seed, 0.4), "roof")
        out = np.where((dy < 1.5 * b) & (Z > zb + H * 0.75), pick(tex(X, Y, Z, seed), "dark"), out)
        return np.where(inside | tip, out, 0)
    g.put((cx - hx - turn - b, cy - hy - turn - b, zb), (cx + hx + turn + b, cy + hy + turn + b, zb + H + b), fn)


def shrine(g, cx, cy, z0, w, d, seed):
    b = g.b
    box(g, cx - w / 2 - 0.15, cx + w / 2 + 0.15, cy - d / 2 - 0.15, cy + d / 2 + 0.15, z0, z0 + 0.2, "stone", seed)
    zw, hw = z0 + 0.2, 0.8
    box(g, cx - w / 2 + 0.06, cx + w / 2 - 0.06, cy - d / 2 + 0.06, cy + d / 2 - 0.06, zw, zw + hw, "wood", seed)
    box(g, cx - w / 2 + 0.25, cx + w / 2 - 0.25, cy - d / 2 + 0.06 - b, cy - d / 2 + 0.06, zw + 0.15, zw + hw - 0.12, "shoji", seed)
    LIGHTS.append(((cx, cy - d / 2 - 0.4, zw + 0.45), "#ff9a40", 50.0))
    for sx in (-1, 0, 1):  # posts
        px = cx + sx * (w / 2 - 0.05)
        box(g, px - b / 2, px + b / 2, cy - d / 2 - b, cy - d / 2 + b, zw, zw + hw, "dark", seed + 1)
    roof(g, cx, cy, zw + hw, w / 2 + 0.35, d / 2 + 0.35, 0.4, seed + 2)
    box(g, cx - w * 0.3, cx + w * 0.3, cy - d * 0.25, cy + d * 0.25, zw + hw + 0.2, zw + hw + 0.55, "wood", seed + 3)
    roof(g, cx, cy, zw + hw + 0.52, w * 0.3 + 0.28, d * 0.25 + 0.28, 0.45, seed + 4, 0.12)


def lantern(g, cx, cy, z0, seed):
    b = g.b
    box(g, cx - 1.5 * b, cx + 1.5 * b, cy - 1.5 * b, cy + 1.5 * b, z0, z0 + b, "stone", seed)
    box(g, cx - b / 2, cx + b / 2, cy - b / 2, cy + b / 2, z0 + b, z0 + 4 * b, "stone", seed)
    box(g, cx - 1.5 * b, cx + 1.5 * b, cy - 1.5 * b, cy + 1.5 * b, z0 + 4 * b, z0 + 5 * b, "stone", seed + 1)
    box(g, cx - b, cx + b, cy - b, cy + b, z0 + 5 * b, z0 + 7 * b, "lamp", seed)
    roof(g, cx, cy, z0 + 7 * b, 2 * b, 2 * b, 2 * b, seed + 3, 0.04)
    LIGHTS.append(((cx, cy - 0.3, z0 + 6 * b), "#ff9a40", 45.0))


def pillar(g, p, q, r, seed, rope_at=None):
    """Big leaning lacquered pillar; optional rope ring at fraction rope_at along it."""
    b = g.b
    def fn(X, Y, Z):
        d, t = seg_d(X, Y, Z, p, q)
        out = np.where(d <= r, pick(tex(X, Y, Z, seed + 1, 0.5), "wood"), 0)
        if rope_at is not None:
            ring = (d > r - b) & (d <= r + 1.5 * b) & (np.abs(t - rope_at) * np.linalg.norm(np.subtract(q, p)) < 1.6 * b)
            out = np.where(ring, pick(tex(X, Y, Z, seed + 2, 0.2), "rope"), out)
        return out
    g.put(np.minimum(p, q) - r - 3 * b, np.maximum(p, q) + r + 3 * b, fn)


def stele(g, cx, cy, z0, w, h, seed):
    def fn(X, Y, Z):
        return np.where(Z < z0 + h - 0.2 * fbm(X, Y, Z, 0.1, seed), pick(tex(X, Y, Z, seed, 0.3), "stone"), 0)
    g.put((cx - w / 2, cy - w / 2, z0), (cx + w / 2, cy + w / 2, z0 + h), fn)


def banner(g, cx, cy, z0, h, seed):
    b = g.b
    tube(g, [np.array((cx, cy, z0)), np.array((cx, cy, z0 + h))], b * 0.5, "dark", seed)
    box(g, cx, cx + 0.4, cy - b / 2, cy + b / 2, z0 + h - b, z0 + h, "dark", seed)
    def fn(X, Y, Z):
        zz = z0 + h - b - Z
        notch = zz > 0.75 - 0.15 * (1 - np.abs((X - cx - 0.2) / 0.16))
        emblem = np.hypot(X - cx - 0.2, zz - 0.28) < 0.09
        return np.where(~notch, np.where(emblem, IDX["gold"][0], IDX["cloth"][0]), 0)
    g.put((cx + 0.03, cy - b / 2, z0 + h - 0.95), (cx + 0.37, cy + b / 2, z0 + h - b), fn)


def hut(g, cx, cy, z0, w, d, seed, tilt=8.0):
    """Small ruined house: stone base, red walls with a lit paper window, a slipped gable roof."""
    b = g.b
    box(g, cx - w / 2 - 0.1, cx + w / 2 + 0.1, cy - d / 2 - 0.1, cy + d / 2 + 0.1, z0, z0 + b, "stone", seed)
    box(g, cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2, z0 + b, z0 + 0.55, "wood", seed)
    box(g, cx - w * 0.3, cx, cy - d / 2 - b, cy - d / 2, z0 + 0.22, z0 + 0.44, "shoji", seed)
    a, zr = math.radians(tilt), z0 + 0.55
    def fn(X, Y, Z):
        Xl = cx + (X - cx) * math.cos(a) + (Z - zr) * math.sin(a)
        Zl = zr - (X - cx) * math.sin(a) + (Z - zr) * math.cos(a)
        hgt = Zl - zr
        inside = (np.abs(Y - cy) < d / 2 + 0.15) & (hgt >= 0) & (hgt < (w / 2 + 0.2 - np.abs(Xl - cx)) * 0.7)
        return np.where(inside, pick(tex(X, Y, Z, seed, 0.3), "roof"), 0)
    g.put((cx - w, cy - d, zr - 0.2), (cx + w, cy + d, zr + w * 0.6), fn)


def island(g, cx, cy, zt, rx, ry, depth, seed):
    """Floating rock: mossy top with overhanging drips, jagged tapering underside."""
    b = g.b
    def fn(X, Y, Z):
        X2, Y2 = X[:, :, :1], Y[:, :, :1]
        edge = 1 + 0.5 * (fbm(X2, Y2, 0 * X2, max(rx, ry) * 0.45, seed) - 0.5)
        dn = np.hypot((X2 - cx) / rx, (Y2 - cy) / ry) / edge
        top = zt - 0.2 * dn ** 6
        spikes = np.where(fbm(X2, Y2, 0 * X2, 0.3, seed + 2) > 0.62, 1.6, 1.0)
        h = depth * np.clip(1 - dn, 0, 1) ** 0.8 * (0.55 + 0.9 * fbm(X2, Y2, 0 * X2, 0.5, seed + 3)) * spikes
        inside = (dn < 1) & (Z <= top) & (Z >= top - np.maximum(h, 2 * b))
        t = np.clip(tex(X, Y, Z, seed + 5, 0.5) * 0.7 + 0.3 * (Z - zt + depth) / depth, 0, 0.999)
        out = np.where(Z > top - 1.5 * b, pick(tex(X, Y, Z, seed + 6), "moss"), pick(t, "rock"))
        return np.where(inside, out, 0)
    g.put((cx - rx * 1.3, cy - ry * 1.3, zt - depth * 1.7), (cx + rx * 1.3, cy + ry * 1.3, zt + b), fn)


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
        r = rnd.uniform(0.4, 1.0) * rmax
        blob(g, (rnd.uniform(*xr), rnd.uniform(*yr), rnd.uniform(*zr)), (r, r * rnd.uniform(0.7, 1.2), r * rnd.uniform(0.6, 1.1)),
             "rock", seed + i, amp=0.35, s=max(r * 0.6, g.b))


# ------------------------------------------------------------------ the map
def build_lunaire():
    """Abime Lunaire, new layout: main stage Solid(-520, 520, 0, 70), ledges Thin(-400, -170, -170) and Thin(170, 400, -170),
    side cliffs Solid(-1060, -700, -260, 560) and Solid(700, 1060, -260, 560) whose walls face the stage."""
    LIGHTS.clear()
    st = Grid(B, (-6.6, -2.2, -6.0), (6.6, 2.6, 1.2))
    near = Grid(B, (-15.0, -2.6, -9.0), (15.0, 10.0, 13.0))
    mid = Grid(2 * B, (-28.0, 4.0, -10.0), (28.0, 42.0, 9.0))
    far = Grid(4 * B, (-62.0, 30.0, -12.0), (62.0, 104.0, 10.0))
    hor = Grid(8 * B, (-110.0, 88.0, -16.0), (110.0, 186.0, 26.0))
    cnear = Grid(B / 2, (-15.0, -2.6, -9.5), (15.0, 10.0, -1.5))
    cmid = Grid(B, (-28.0, 4.0, -10.0), (28.0, 42.0, -1.0))
    cfar = Grid(2 * B, (-62.0, 30.0, -12.0), (62.0, 104.0, 4.0))
    chor = Grid(4 * B, (-110.0, 88.0, -16.0), (110.0, 186.0, 26.0))
    rnd = random.Random(5)

    under_rock(st)
    stage(st)
    platform(near, -4.0, -1.7, 1.7, 61)
    platform(near, 1.7, 4.0, 1.7, 62)

    # left cliff: a small torii, steles, a banner and a lone pillar
    cliff(near, -1, 31)
    torii(near, -8.4, 1.6, 2.6, 1.8, 2.2, 0.12, seed=34)
    pillar(near, (-10.6, 3.2, 2.4), (-10.4, 3.2, 6.0), 0.36, 32)
    stele(near, -7.5, 2.9, 2.55, 0.3, 0.75, 37)
    stele(near, -9.2, 0.0, 2.5, 0.35, 1.0, 38)
    banner(near, -7.9, 0.1, 2.55, 1.6, 40)
    # right cliff: the big torii, the shrine and a lantern
    cliff(near, 1, 41)
    torii(near, 8.6, 1.6, 2.6, 2.0, 2.8, 0.14, seed=42)
    shrine(near, 9.3, 3.0, 2.6, 1.5, 1.1, 43)
    lantern(near, 7.6, 0.4, 2.6, 44)
    debris(near, rnd, 16, (-6.8, -5.4), (-0.8, 6.0), (-3.0, 4.5), 0.2, 300)
    debris(near, rnd, 16, (5.4, 6.8), (-0.8, 6.0), (-3.0, 4.5), 0.2, 400)
    debris(near, rnd, 6, (-4.5, 4.5), (2.5, 7.0), (-4.0, -2.8), 0.14, 500)
    crystals(near, rnd, 3, (-9.5, -7.6), (0.0, 2.5), (2.6, 2.6), 520)
    crystals(near, rnd, 2, (7.4, 9.8), (2.0, 3.0), (2.6, 2.6), 530)

    # clouds at the cliffs' feet, leaving the void under the stage open
    for (x, y, z, L, H, s) in ((-8.5, 5.5, -3.6, 5.5, 1.0, 1), (-4.6, 7.5, -4.2, 4.5, 0.8, 2), (8.8, 6.0, -3.4, 6.0, 1.1, 3),
                               (4.4, 7.8, -4.4, 4.0, 0.8, 4), (-11.5, 4.0, -4.6, 3.0, 0.9, 5), (11.5, 4.2, -4.4, 3.0, 1.0, 6)):
        cloud(cnear, x, y, z, L, H, 600 + s, n=9, deep=0.9)
    for i in range(8):
        x = rnd.choice((-1, 1)) * rnd.uniform(3.5, 9.5)
        cloud(cnear, x, rnd.uniform(6.0, 8.0), rnd.uniform(-7.0, -5.8), rnd.uniform(3, 6), rnd.uniform(0.8, 1.2), 650 + i, n=9, deep=0.8)

    # middle distance: a small ruined house, a torii island, a cloud sea with an open gap in the centre
    island(mid, -3.6, 11.5, 1.6, 1.3, 0.9, 1.4, 51)
    hut(mid, -3.6, 11.6, 1.6, 1.0, 0.75, 52)
    island(mid, 4.6, 15.5, 2.6, 1.5, 1.0, 1.5, 53)
    torii(mid, 4.6, 15.5, 2.6, 1.3, 1.6, 0.15, seed=54)
    debris(mid, rnd, 18, (-14, 14), (9, 24), (-1.5, 5.0), 0.25, 700)
    for i in range(30):
        x, y = rnd.uniform(-16, 16), rnd.uniform(11, 33)
        if abs(x) < 3.0 + (34 - y) * 0.12 and y < 24:
            x += math.copysign(4.5, x)
        cloud(cmid, x, y, rnd.uniform(-5.2, -3.6), rnd.uniform(4, 9), rnd.uniform(0.9, 1.6), 800 + i, n=10)
    for i in range(14):
        x = rnd.choice((-1, 1)) * rnd.uniform(4, 20)
        cloud(cmid, x, rnd.uniform(10, 22), rnd.uniform(-7.2, -5.8), rnd.uniform(5, 10), rnd.uniform(1.0, 1.6), 850 + i, n=10)

    # far: tiny islands, a dense cloud sea; on the horizon, tall banks that catch the moon light
    island(far, 2.2, 36.0, 3.0, 1.4, 1.0, 1.2, 61)
    torii(far, 2.2, 36.0, 3.0, 1.3, 1.6, 0.2, seed=62)
    island(far, -6.0, 44.0, 3.6, 1.2, 0.8, 1.0, 63)
    for i in range(46):
        cloud(cfar, rnd.uniform(-46, 46), rnd.uniform(40, 96), rnd.uniform(-6.5, -3.0), rnd.uniform(8, 20),
              rnd.uniform(1.6, 3.0), 900 + i, n=12, lit=0.05)
    for i in range(34):
        x = rnd.uniform(-80, 80)
        moon = math.exp(-((x - 28) / 22) ** 2)
        cloud(chor, x, rnd.uniform(112, 168), rnd.uniform(-8, -2), rnd.uniform(18, 36), rnd.uniform(3.5, 6.0) + 5 * moon,
              1000 + i, n=12, lit=0.1 + 0.25 * moon)

    groups = {"stage": st, "near": near, "mid": mid, "far": far, "horizon": hor,
              "clouds_near": cnear, "clouds_mid": cmid, "clouds_far": cfar, "clouds_horizon": chor}
    groups = {k: gr for k, gr in groups.items() if gr.c.any()}
    for k, gr in groups.items():
        assert not gr.cut(), f"{k}: {gr.cut()} blocks touch the grid bounds"
    out = {k: gr.group() for k, gr in groups.items()}
    out["lights"] = list(LIGHTS)
    return out


if __name__ == "__main__":
    g = build_lunaire()
    for k, v in g.items():
        print(k, len(v) if k == "lights" else (int((v["c"] > 0).sum()), "blocks", v["c"].shape))
    col, glow = atlas()
    assert col.shape == (TEX * len(MATS), TEX * VAR * 3, 3) and glow.max() <= 1
    assert set(np.unique(variant(np.arange(100), 3, 5))) == set(range(VAR))
