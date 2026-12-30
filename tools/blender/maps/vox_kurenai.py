# Toits Kurenai as a block set (see voxset.py): a night town of tiled roofs under a red moon, lanterns everywhere.
# Layout (Core/Stage.cs): Solid(-374, 374, 0, 60), Thin(-370, -205, -175), Thin(205, 370, -175).
# The fight floor is the flat ridge walk of a great gate-house roof, its eaves hung with red paper lanterns and a sacred
# rope; the ledges are the decks of two rooftop fire-watch scaffolds (bell towers stand behind them). Below: the lit
# street; around: two-storey houses, lantern strings, banners; further: roofs to the horizon, a pagoda, dark hills.
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import voxset as V
from voxset import box, tube, hang, fbm, tex, pick, cellrand, seg_d
from vox_givre import tower, peaks, flared_roof   # shared pieces: a keep, a ridged range, a flared roof skirt

PALETTE = {
    "tile":    ("tile",    ["#2c3048", "#343a56", "#3e4664"], 0),          # the walk: wet slate, blue in the moonlight
    "roof":    ("roof",    ["#262a40", "#30364e", "#3a425e"], 0),          # roof tiles
    "dark":    ("rock",    ["#16121e", "#201a28"], 0),
    "wood":    ("wood",    ["#7a1a26", "#922232", "#a82c3c"], 0),          # red lacquer
    "beam":    ("plank",   ["#2c1e24", "#38282e", "#44323a"], 0),          # dark timber
    "plaster": ("stone",   ["#3a3a50", "#44445a", "#4e4e66"], 0),
    "shoji":   ("paper",   ["#ffb070"], 0.9),
    "lamp":    ("lamp",    ["#ff9a40"], 0.55),
    "lantern": ("lamp",    ["#ff4c2c", "#ff6a3c"], 0.95),                 # red paper lanterns
    "rib":     ("lamp",    ["#b8241c"], 0.6),
    "paper":   ("paper",   ["#ece6dc"], 0.25),                             # the rope's zigzag papers
    "rope":    ("rope",    ["#b89a70", "#cdb088"], 0),
    "stone":   ("stone",   ["#34364a", "#3e4056", "#4a4c62"], 0),
    "street":  ("tile",    ["#2a2c3e", "#323448", "#3c3e54"], 0),
    "cloth":   ("cloth",   ["#a81c30"], 0),
    "noren":   ("cloth",   ["#2c3c78"], 0),
    "gold":    ("trim",    ["#e8c070"], 0.35),
    "inlay":   ("inlay",   ["#c03040", "#d84050"], 0.5),                  # red stripes along the walk
    "rock":    ("rock",    ["#14121e", "#1a1828", "#222032", "#2a283c", "#343246"], 0),
    "snow":    ("moss",    ["#16242a", "#1c2e32", "#22383a"], 0),         # (peaks) forest patches on the hills
    "pine":    ("rock",    ["#10201e", "#162a26", "#1c342e"], 0),
    "cloud":   ("cloud",   ["#0c0e20", "#12142a", "#181a34", "#20203e", "#2a2848", "#362e54", "#46345c", "#5a3a62",
                            "#743e64", "#944662", "#b8505e"], 0.1),        # storm undersides to red moonlit tops
    "_rune": "#ff6a4a", "_flower": "#ffd0a0", "_bud": "#ff8a5a",
}

FX, FY0, FY1 = 3.74, -0.55, 0.75   # the walk: Solid(-374, 374, 0, 60), its front and back edges
EAVE_Y, EAVE_Z, BEAM_Y = -1.8, -0.62, -1.4
STREET_Z = -3.6   # the gate-house stands on the street


def lantern(g, x, y, z_top, seed, r=0.13, h=0.36, w=34.0):
    """A red paper lantern hung from (x, y, z_top): a cord, black caps, a glowing ribbed body."""
    k = g.k
    box(g, x - k / 2, x + k / 2, y - k / 2, y + k / 2, z_top - 0.08, z_top, "dark", seed)
    zc = z_top - 0.08 - h / 2
    def fn(X, Y, Z):
        e = np.sqrt(((X - x) / r) ** 2 + ((Y - y) / r) ** 2 + ((Z - zc) / (h / 2)) ** 2)
        cap = np.abs(Z - zc) > h / 2 - 1.2 * k
        rib = np.floor((Z - zc) / k + 100).astype(int) % 3 == 0
        out = np.where(cap, V.IDX["dark"][0], np.where(rib, V.IDX["rib"][0], pick(tex(X, Y, Z, seed, 0.2), "lantern")))
        return np.where((e <= 1.0) | (cap & (np.hypot(X - x, Y - y) < r * 0.62) & (np.abs(Z - zc) <= h / 2)), out, 0)
    g.put((x - r - k, y - r - k, zc - h / 2 - k), (x + r + k, y + r + k, zc + h / 2 + k), fn)
    V.LIGHTS.append(((x, y - 0.25, zc), "#ff5a34", w))


def shide(g, x, y, z, seed, n=3):
    """A zigzag paper streamer hung from the rope at (x, y, z)."""
    k = g.k
    for i in range(n):
        o = k * 0.5 * (1 if i % 2 else -1)
        box(g, x + o - k / 2, x + o + k / 2, y - k / 2, y + k / 2, z - (i + 1) * 0.05, z - i * 0.05, "paper", seed)


def sacred_rope(g, x0, x1, y, z, sag, seed):
    """A thick straw rope sagging between x0 and x1, with paper streamers."""
    pts = hang((x0, y, z), (x1, y, z), sag, 14)
    tube(g, pts, g.k * 1.6, "rope", seed)
    for t in (0.3, 0.5, 0.7):
        shide(g, x0 + (x1 - x0) * t, y - g.k, z - sag * 4 * t * (1 - t) - g.k * 1.5, seed + int(t * 10))


def kawara(g, x0, x1, y_ridge, y_eave, z_ridge, drop, seed, ends=0.0, thick=0.12):
    """A tiled roof slope from the ridge (y_ridge, z_ridge) down to the eave (y_eave, z_ridge - drop), concave: steep at
    the top, flat at the eave; rows of round tiles run down it; past |x| > ends the slope also falls and the corners lift."""
    k = g.k
    sgn = 1 if y_eave > y_ridge else -1
    L = abs(y_eave - y_ridge)
    def fn(X, Y, Z):
        s = np.clip((Y - y_ridge) * sgn / L, 0, 1)
        top = z_ridge - drop * (1.55 * s - 0.55 * s * s)
        over = np.clip((np.abs(X) - ends) / 0.55, 0, None) if ends else 0 * X
        top = top - 0.45 * over + 0.16 * over ** 2 * s
        ridge_row = (np.floor((X + 50) / (2.5 * k)).astype(int) % 2 == 0)
        surf = top + np.where(ridge_row, k * 0.9, 0)
        inside = ((Y - y_ridge) * sgn >= 0) & ((Y - y_eave) * sgn <= 0) & (Z <= surf) & (Z > top - thick)
        if ends:
            inside &= np.abs(X) < ends + 0.55
        lip = (Y - y_eave) * sgn > -1.5 * k   # round end tiles along the eave
        t = tex(X, Y, Z, seed, 0.6)
        out = np.where(ridge_row, pick(0.45 + 0.55 * t, "roof"), pick(0.6 * t, "roof"))
        out = np.where(lip & ridge_row, V.IDX["roof"][2], np.where(lip, V.IDX["dark"][0], out))
        return np.where(inside, out, 0)
    xr = (ends + 0.6) if ends else max(abs(x0), abs(x1))
    g.put((-xr if ends else x0, min(y_ridge, y_eave) - k, z_ridge - drop - thick - 0.5), (xr if ends else x1, max(y_ridge, y_eave) + k, z_ridge + 2 * k), fn)


# ------------------------------------------------------------------ the fight floor: the gate-house roof
def gatehouse(g, seed=11):
    k = g.k
    rnd = random.Random(seed)
    def walk(X, Y, Z):   # the flat ridge walk: slate with red stripes near both edges
        e = np.minimum(Y - FY0, FY1 - Y)
        t = tex(X, Y, Z, seed, 0.7)
        out = np.where(Z > -k, pick(t, "tile"), pick(t, "dark"))
        stripe = (Z > -k) & (np.abs(e - 0.14) < k * 0.6)
        return np.where((np.abs(X) <= FX) & (e >= 0), np.where(stripe, pick(t, "inlay"), out), 0)
    g.put((-FX, FY0, -0.16), (FX, FY1, 0), walk)
    kawara(g, -FX, FX, FY0, EAVE_Y, -0.02, 0.62, seed + 1, ends=FX)          # front slope
    kawara(g, -FX, FX, FY1, 1.95, -0.02, 0.62, seed + 2, ends=FX)            # back slope
    for sx in (-1, 1):   # ridge-end ornaments, set back from the walk's ends
        x = sx * (FX - 0.12)
        def oni(X, Y, Z, x=x, sx=sx):
            u = (Z - 0.0) / 0.42
            w = 0.14 * (1 - 0.4 * u) + 0.06 * np.sin(u * 3.0)
            fin = (np.abs(X - x - sx * 0.05 * u) < w) & (Z >= 0) & (Z < 0.42) & (np.abs(Y - 0.55) < 0.16)
            curl = (np.hypot(X - x - sx * 0.12, Z - 0.42) < 0.09) & (np.abs(Y - 0.55) < 0.12)
            return np.where(fin | curl, np.where(Z > 0.3, V.IDX["gold"][0], pick(tex(X, Y, Z, seed + 5, 0.3), "dark")), 0)
        g.put((x - 0.35, 0.3, 0), (x + 0.35, 0.8, 0.55), oni)
    # under the eaves: rafter ends, a red tie beam on brackets, posts, lanterns, the sacred rope
    for x in np.arange(-FX - 0.3, FX + 0.31, 0.15):
        box(g, x - k / 2, x + k / 2, EAVE_Y + 0.12, BEAM_Y, EAVE_Z - 0.12, EAVE_Z - 0.04, "beam", seed)
    box(g, -FX - 0.1, FX + 0.1, BEAM_Y - 0.05, BEAM_Y + 0.1, -0.98, -0.82, "wood", seed + 3)
    posts = (-FX + 0.05, -1.25, 1.25, FX - 0.05)
    for x in posts:
        box(g, x - 0.07, x + 0.07, BEAM_Y - 0.03, BEAM_Y + 0.11, -3.3, -0.82, "wood", seed + 4)
        box(g, x - 0.12, x + 0.12, BEAM_Y - 0.06, BEAM_Y + 0.14, -0.82, -0.68, "beam", seed)   # bracket block
    for i, x in enumerate((-3.05, -1.85, -0.62, 0.62, 1.85, 3.05)):
        lantern(g, x, BEAM_Y - 0.02, -0.98, seed + 10 + i)
    for a, b in ((-FX, -1.25), (-1.25, 1.25), (1.25, FX)):
        sacred_rope(g, a + 0.08, b - 0.08, BEAM_Y - 0.08, -1.0, 0.12, seed + 20)
    # the upper storey: dark walls with lit lattice windows; a pent roof; the ground floor down to the street
    def walls(X, Y, Z):
        inside = (np.abs(X) < FX - 0.1) & (Y > BEAM_Y + 0.08) & (Y < 1.3) & (Z > -2.55) & (Z < -0.98)
        face = Y < BEAM_Y + 0.08 + k
        slat = np.floor((X + 50) / (2 * k)).astype(int) % 2 == 0
        win = face & (np.abs(Z + 1.75) < 0.42) & (np.abs((X + 50) % 1.24 - 0.62) < 0.42)
        rail = np.abs(Z + 1.3) < k
        t = tex(X, Y, Z, seed + 6, 0.5)
        out = np.where(win & ~slat & ~rail, V.IDX["shoji"][0], np.where(win, pick(t, "beam"), pick(t, "plaster")))
        return np.where(inside, out, 0)
    g.put((-FX, BEAM_Y, -2.6), (FX, 1.3, -0.95), walls)
    kawara(g, -FX - 0.2, FX + 0.2, BEAM_Y + 0.1, -2.15, -2.5, 0.32, seed + 7, thick=0.1)
    def ground(X, Y, Z):
        inside = (np.abs(X) < FX - 0.1) & (Y > -1.25) & (Y < 1.3) & (Z > -3.4) & (Z < -2.5)
        face = Y < -1.25 + k
        slat = np.floor((X + 50) / (2 * k)).astype(int) % 2 == 0
        door = face & (np.abs(X) < 0.9) & (Z < -2.75)
        t = tex(X, Y, Z, seed + 8, 0.5)
        out = np.where(face & ~door & slat, pick(t, "beam"), np.where(face & ~door, V.IDX["shoji"][0], pick(t, "plaster")))
        out = np.where(door, np.where(Z > -3.05, V.IDX["noren"][0], V.IDX["shoji"][0]), out)
        return np.where(inside, out, 0)
    g.put((-FX, -1.3, -3.45), (FX, 1.3, -2.45), ground)
    box(g, -FX - 0.15, FX + 0.15, -1.45, 1.45, -3.6, -3.4, "stone", seed + 9)


def scaffold(g, x0, x1, z, seed, bell=True):
    """A fire-watch tower standing on the back slope: two cross-braced legs with a ladder; at the front its deck (the
    Thin ledge, top at z), a thick iron-banded board with a lantern under its lip; above, behind the fighters, a little
    roof over a bronze bell."""
    k = g.k
    y0, y1, yl = -0.45, 0.6, 1.35
    box(g, x0, x1, y0, y1, z - 0.18, z, "beam", seed)                     # the deck board, its face well seen
    box(g, x0 - 0.04, x1 + 0.04, y0 - 0.04, y0 + 0.08, z - 0.24, z - 0.1, "beam", seed + 1)   # the front beam
    for xx in np.linspace(x0 + 0.15, x1 - 0.15, 3):                     # iron bands round the board's face
        box(g, xx - k, xx + k, y0 - 0.05, y1, z - 0.24, z + k * 0.5, "dark", seed)
    box(g, x0, x1, y1, yl, z - 0.16, z - 0.06, "beam", seed + 2)         # joists back to the legs
    lantern(g, (x0 + x1) / 2, y0 + 0.02, z - 0.24, seed + 3, r=0.09, h=0.24, w=16.0)
    top = z + 1.0
    for x in (x0 + 0.12, x1 - 0.12):
        box(g, x - 1.5 * k, x + 1.5 * k, yl - 1.5 * k, yl + 1.5 * k, -0.5, top, "beam", seed + 4)
    for za, zb in ((-0.45, z - 0.2), (z - 0.2, -0.45)):   # an X brace between the legs, below the deck
        tube(g, [np.array((x0 + 0.12, yl + 2 * k, za)), np.array((x1 - 0.12, yl + 2 * k, zb))], k * 0.9, "beam", seed + 5)
    for zz in np.arange(-0.3, z - 0.2, 0.22):                             # ladder rungs up the left leg
        box(g, x0 + 0.12, x0 + 0.42, yl + 2 * k, yl + 3 * k, zz, zz + k, "beam", seed + 6)
    box(g, x0 + 0.05, x1 - 0.05, yl - 2 * k, yl + 2 * k, z + 0.28, z + 0.34, "beam", seed + 7)   # the deck's back rail
    box(g, x0 - 0.05, x1 + 0.05, yl - 0.1, yl + 0.1, top, top + 0.06, "beam", seed + 8)
    V.roof(g, (x0 + x1) / 2, yl, top + 0.06, (x1 - x0) / 2 + 0.2, 0.36, 0.3, seed + 9, 0.08)
    if bell:
        cx = (x0 + x1) / 2
        def fn(X, Y, Z):
            u = (top - 0.04 - Z) / 0.32
            r = 0.06 + 0.07 * u ** 1.5
            return np.where((u >= 0) & (u <= 1) & (np.hypot(X - cx, Y - yl) <= r), pick(tex(X, Y, Z, seed + 10, 0.2), "gold"), 0)
        g.put((cx - 0.2, yl - 0.2, top - 0.4), (cx + 0.2, yl + 0.2, top), fn)


# ------------------------------------------------------------------ the town
def house(g, cx, cy, z0, w, d, h, seed, lantern_at=True):
    """A town house, low under a big roof: a dark timber ground floor with lattice fronts (some lit from inside), a pent
    roof, an upper storey of plaster with a small slatted window, a hipped tiled roof with deep eaves."""
    k = g.k
    rnd = random.Random(seed)
    lit_low, lit_up = rnd.random() < 0.45, rnd.random() < 0.3
    def fn(X, Y, Z):
        dx, dy = np.abs(X - cx) - w / 2, np.abs(Y - cy) - d / 2
        inside = (dx < 0) & (dy < 0) & (Z >= z0) & (Z < z0 + h)
        face = np.maximum(dx, dy) > -k
        along = np.where(dx > dy, Y, X)
        slat = np.floor((along + 50) / (2 * k)).astype(int) % 2 == 0
        low = Z < z0 + h * 0.48
        t = tex(X, Y, Z, seed, 0.5)
        lattice = face & low & (Z > z0 + 0.1) & (Z < z0 + h * 0.4) & (np.abs((along + 50) % 1.2 - 0.6) < 0.42)
        up_win = face & ~low & (np.abs(Z - z0 - h * 0.74) < h * 0.07) & (np.abs((along + 50) % 1.6 - 0.8) < 0.22)
        out = np.where(low, pick(t, "beam"), pick(t, "plaster"))
        out = np.where(lattice, np.where(slat | (not lit_low), pick(t * 0.5, "beam"), V.IDX["shoji"][0]), out)
        out = np.where(up_win, np.where(slat | (not lit_up), pick(t * 0.4, "beam"), V.IDX["shoji"][0]), out)
        return np.where(inside, out, 0)
    g.put((cx - w / 2, cy - d / 2, z0), (cx + w / 2, cy + d / 2, z0 + h), fn)
    zp = z0 + h * 0.5   # pent roof skirt
    def pent(X, Y, Z):
        dx, dy = np.abs(X - cx) - w / 2, np.abs(Y - cy) - d / 2
        o = np.maximum(dx, dy)
        top = zp + 0.1 - 0.3 * np.clip(o / 0.32, 0, 1)
        return np.where((o > -k) & (o < 0.32) & (Z <= top) & (Z > top - 2 * k), pick(tex(X, Y, Z, seed + 1, 0.4), "roof"), 0)
    g.put((cx - w / 2 - 0.35, cy - d / 2 - 0.35, zp - 0.4), (cx + w / 2 + 0.35, cy + d / 2 + 0.35, zp + 0.15), pent)
    V.roof(g, cx, cy, z0 + h, w / 2 + 0.38, d / 2 + 0.38, min(w, d) * 0.42 + 0.25, seed + 2, 0.12)
    if lantern_at:
        lantern(g, cx - w * 0.25, cy - d / 2 - 0.14, zp - 0.05, seed + 3, r=0.08, h=0.2, w=14.0)


def pagoda(g, cx, cy, z0, w, tiers, s, seed):
    """A slender five-storey pagoda, storeys s times the town's: red posts, lit windows, flared roofs, a gold spire."""
    k = g.k
    box(g, cx - w / 2 - 0.2 * s, cx + w / 2 + 0.2 * s, cy - w / 2 - 0.2 * s, cy + w / 2 + 0.2 * s, z0, z0 + 0.25 * s, "stone", seed)
    z, ww = z0 + 0.25 * s, w
    for i in range(tiers):
        h = (0.75 if i == 0 else 0.5) * s
        box(g, cx - ww / 2, cx + ww / 2, cy - ww / 2, cy + ww / 2, z, z + h, "wood", seed + i)
        box(g, cx - ww * 0.12, cx + ww * 0.12, cy - ww / 2 - k, cy - ww / 2, z + h * 0.3, z + h * 0.62, "shoji", seed)
        nxt = ww * 0.86
        flared_roof(g, cx, cy, z + h, ww / 2 + 0.38 * s, nxt / 2, 0.26 * s, seed + 10 + i)
        z += h + 0.26 * s
        ww = nxt
    tube(g, [np.array((cx, cy, z - 0.1)), np.array((cx, cy, z + 1.3 * s))], k * 1.5 * s, "gold", seed + 20)
    V.LIGHTS.append(((cx, cy - w / 2 - 0.5, z0 + 1.0), "#ff7040", 60.0))


def nobori(g, x, y, z0, h, seed):
    """A tall red banner on a pole with a pale crest."""
    k = g.k
    tube(g, [np.array((x, y, z0)), np.array((x, y, z0 + h))], k * 0.8, "dark", seed)
    def fn(X, Y, Z):
        zz = z0 + h - 0.08 - Z
        crest = np.hypot(X - x - 0.17, zz - 0.42) < 0.08
        return np.where((zz >= 0) & (zz < h * 0.62), np.where(crest, V.IDX["paper"][0], V.IDX["cloth"][0]), 0)
    g.put((x + k, y - k / 2, z0 + h * 0.3), (x + 0.34, y + k / 2, z0 + h - 0.08), fn)
    box(g, x, x + 0.36, y - k / 2, y + k / 2, z0 + h - 0.1, z0 + h - 0.06, "dark", seed)


def lantern_string(g, a, b, sag, n, seed):
    """A rope across the street with small lanterns along it."""
    tube(g, hang(a, b, sag, 12), g.k * 0.7, "dark", seed)
    a, b = np.asarray(a, float), np.asarray(b, float)
    for i in range(1, n + 1):
        t = i / (n + 1)
        p = a + (b - a) * t - np.array((0, 0, sag * 4 * t * (1 - t)))
        lantern(g, p[0], p[1], p[2], seed + i, r=0.07, h=0.17, w=8.0)


def street(g, x0, x1, y0, y1, seed):
    """Wet paving stones with dark joints."""
    def fn(X, Y, Z):
        t = tex(X, Y, Z, seed, 0.4)
        wet = fbm(X, Y, 0 * Z, 0.8, seed + 1) > 0.62
        return np.where(Z > STREET_Z - g.k, np.where(wet, V.IDX["street"][2], pick(t * 0.75, "street")), pick(t, "stone"))
    g.put((x0, y0, STREET_Z - 0.3), (x1, y1, STREET_Z), fn)


def build():
    V.use(PALETTE)
    V.LIGHTS.clear()
    st = V.G(1, (-4.8, -2.4, -3.8), (4.8, 2.4, 0.7))
    near = V.G(1, (-15.0, -2.4, -5.2), (15.0, 12.5, 5.0))
    cnear = V.G(1, (-15.0, -2.4, -6.0), (15.0, 12.0, -1.0))
    cmid = V.G(2, (-30.0, 10.0, -8.0), (30.0, 44.0, 12.0))
    cfar = V.G(4, (-64.0, 40.0, -10.0), (64.0, 104.0, 14.0))
    chor = V.G(8, (-136.0, 96.0, -14.0), (136.0, 190.0, 26.0))
    rnd = random.Random(7)

    gatehouse(st)
    scaffold(near, -3.70, -2.05, 1.75, 21, bell=True)
    scaffold(near, 2.05, 3.70, 1.75, 22, bell=False)

    # below and behind: the street running away from us, houses on both sides, lantern strings, banners
    street(near, -14.5, 14.5, -2.0, 12.0, 30)
    for side in (-1, 1):
        y = 2.4
        while y < 9.2:
            d = rnd.uniform(1.6, 2.2)
            w = rnd.uniform(2.0, 2.8)
            h = rnd.uniform(1.9, 2.5)
            house(near, side * (2.6 + w / 2), y + d / 2, STREET_Z, w, d, h, 40 + int(y * 10) + side)
            y += d + 0.15
        # beside the fight: low roofs, well under the floor (nothing there may look like a ledge); taller ones behind
        for i, (x, y, w, d, h) in enumerate(((6.6, 0.8, 2.6, 2.4, 2.0), (9.6, 1.6, 2.4, 3.0, 2.2), (12.6, 0.4, 2.2, 2.4, 1.9),
                                             (7.4, 6.0, 2.4, 2.2, 3.2), (10.8, 7.2, 3.0, 2.6, 3.8), (13.0, 9.6, 2.4, 2.4, 3.4))):
            house(near, side * x, y, STREET_Z, w, d, h, 80 + i + 10 * side)
        nobori(near, side * 2.45, 3.2, STREET_Z, 3.2, 90 + side)
        nobori(near, side * 2.45, 7.6, STREET_Z, 2.8, 92 + side)
    for i, y in enumerate((1.0, 4.2, 7.4, 10.6)):   # stone lanterns along the street
        for side in (-1, 1):
            V.lantern(near, side * 2.3, y, STREET_Z, 140 + 2 * i + side)
    for i, y in enumerate((3.6, 6.4, 9.2)):
        lantern_string(near, (-2.6, y, -1.6 + 0.2 * i), (2.6, y, -1.6 + 0.2 * i), 0.35, 4, 100 + 10 * i)
    # mist low over the street
    for i in range(10):
        V.cloud(cnear, rnd.uniform(-13, 13), rnd.uniform(2.0, 11.0), STREET_Z - 0.4, rnd.uniform(3, 6), rnd.uniform(0.4, 0.7),
                600 + i, n=8, deep=0.6)

    # middle distance (a picture): rows of roofs, a five-storey pagoda (right), a temple hall (left)
    for i in range(70):
        x, y = rnd.uniform(-28, 28), rnd.uniform(13, 40)
        if abs(x) < 3.0:
            continue
        w, d = rnd.uniform(2.0, 3.6), rnd.uniform(1.8, 3.0)
        house(cmid, x, y, STREET_Z - 0.4, w, d, rnd.uniform(1.9, 2.8), 200 + i, lantern_at=rnd.random() < 0.5)
    pagoda(cmid, 9.0, 24.0, STREET_Z - 0.4, 2.4, 5, 2.0, 300)
    house(cmid, -11.0, 26.0, STREET_Z - 0.4, 7.0, 4.0, 4.4, 310)
    for i in range(18):
        V.cloud(cmid, rnd.uniform(-28, 28), rnd.uniform(14, 40), rnd.uniform(STREET_Z - 1.4, STREET_Z), rnd.uniform(5, 10),
                rnd.uniform(0.7, 1.2), 800 + i, n=10)

    # far: dark wooded hills with a castle keep; horizon: a mountain range under storm clouds
    for i in range(150):   # the town runs on to the hills: roofs and a few lit windows
        x, y = rnd.uniform(-60, 60), rnd.uniform(46, 76)
        house(cfar, x, y, -6.0, rnd.uniform(2.4, 4.0), rnd.uniform(2.2, 3.4), rnd.uniform(2.0, 3.0), 400 + i, lantern_at=False)
    peaks(cfar, -60.0, 60.0, 90.0, 10.0, -8.0, 3.0, 90, snowline=0.0)
    tower(cfar, -18.0, 84.0, -5.0, 5.0, 4, 95)
    for i in range(30):
        V.cloud(cfar, rnd.uniform(-55, 55), rnd.uniform(48, 70), rnd.uniform(-8.5, -6.0), rnd.uniform(10, 22),
                rnd.uniform(1.4, 2.4), 900 + i, n=12)
    peaks(chor, -132.0, 132.0, 164.0, 22.0, -12.0, 13.0, 120, snowline=0.0)
    for i in range(30):
        V.cloud(chor, rnd.uniform(-110, 110), rnd.uniform(112, 128), rnd.uniform(-2, 14), rnd.uniform(18, 36),
                rnd.uniform(3.0, 5.0), 1000 + i, n=12, lit=0.05)

    return V.finish({"stage": st, "near": near, "clouds_near": cnear, "clouds_mid": cmid, "clouds_far": cfar,
                     "clouds_horizon": chor})


if __name__ == "__main__":
    V.set_fine(int(os.environ.get("VOX_FINE", "1")))
    g = build()
    for k, v in g.items():
        print(k, len(v) if k == "lights" else (int((v["c"] > 0).sum()), "blocks", v["c"].shape))
