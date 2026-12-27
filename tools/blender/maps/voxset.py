# Block sets for the maps (Minecraft-Dungeons-like voxels, original textures). No bpy here: Unity will mesh the same data.
# build_lunaire() -> {group: {"b": block size (BU), "cells": {(i, j, k): type}}}; atlas() -> 16x16 tiles per type.
# Axes: x right, y away from the camera, z up; 1 BU = 100 game units; the main floor's top is z = 0.
import math, random
import numpy as np

B = 8.8 / 28  # main block: the stage (-440..440) is exactly 28 blocks wide

# type: (top, side, bottom) base colours, glow strength (0 = none), pattern
TYPES = {
    "tile":    ("#b9abcc", "#9d8eb4", "#7e6f96", 0.0, "tile"),
    "carved":  ("#76628e", "#6a5684", "#4e3e66", 1.2, "rune"),
    "trim":    ("#3e2e52", "#3a2a4e", "#2a1e3a", 0.0, "band"),
    "stone":   ("#74566c", "#5e4458", "#463244", 0.0, "rock"),
    "deep":    ("#48304a", "#3a263e", "#2a1a2e", 0.0, "rock"),
    "crystal": ("#d79aff", "#b06ae8", "#8a44c8", 1.4, "gem"),
    "root":    ("#4a3440", "#3e2a36", "#2e1e28", 0.0, "streak"),
    "red":     ("#a8303e", "#8e2433", "#6a1826", 0.0, "plank"),
    "black":   ("#2c2230", "#241a28", "#1a121e", 0.0, "plank"),
    "roof":    ("#3a2c48", "#2e2238", "#221a2a", 0.0, "rows"),
    "paper":   ("#ffe6b8", "#ffd9a0", "#e8b870", 2.2, "ribs"),
    "gold":    ("#f0c060", "#d8a040", "#a87428", 0.6, "band"),
    "cloud":   ("#e0a8e8", "#a66ccc", "#7448a8", 0.0, "soft"),
    "rope":    ("#e8dcc0", "#d6c8a6", "#b0a080", 0.0, "streak"),
}
NAMES = list(TYPES)


def _hx(s):
    return np.array([int(s[i:i + 2], 16) for i in (1, 3, 5)], np.float64) / 255


def _tile(col, pat, face, seed):
    """One 16x16 face: base colour, texel noise, a pattern, a light top-left and dark bottom-right rim (sRGB 0..1)."""
    r = np.random.default_rng(seed)
    t = np.ones((16, 16, 1)) * _hx(col)
    t *= 1 + (r.random((16, 16, 1)) - 0.5) * 0.16
    y, x = np.mgrid[0:16, 0:16]
    glow = np.zeros((16, 16))
    if pat == "tile" and face == 0:
        t[(x == 0) | (y == 0)] *= 0.72; t[(x == 15) | (y == 15)] *= 0.8
        t[(x == 1) & (y > 0)] *= 1.12; t[(y == 1) & (x > 0)] *= 1.12
        t[(x + y) % 11 == 3] *= 0.94
    elif pat == "tile":
        t[y == 0] *= 1.18; t[y == 15] *= 0.7; t[(y == 5) | (y == 10)] *= 0.9
    elif pat == "rune" and face == 1:
        t[(x == 0) | (x == 15) | (y == 0) | (y == 15)] *= 0.7
        m = (abs(x - 7.5) + abs(y - 7.5) == 5.0) | ((x == 7) | (x == 8)) & (abs(y - 7.5) < 3)
        t[m] = _hx("#cfa8f4"); glow[m] = 1
    elif pat == "band":
        t[y < 2] *= 1.25; t[y > 13] *= 0.75
    elif pat == "rock":
        for _ in range(4):  # cracks
            cx, cy = r.integers(0, 16, 2)
            for s in range(r.integers(3, 7)):
                t[(cy + s) % 16, (cx + r.integers(-1, 2)) % 16] *= 0.68
        t[(r.random((16, 16)) > 0.9)] *= 1.15
    elif pat == "gem":
        t[(x + y) % 5 == 0] *= 1.25; t[abs(x - y) % 6 == 0] *= 0.8; glow[:] = 1
    elif pat == "streak":
        t *= (1 + 0.12 * np.sin(x * 2.1 + r.random() * 6))[..., None]
    elif pat == "plank":
        if face == 0:
            t[y % 4 == 0] *= 0.78
        else:
            t[x % 4 == 0] *= 0.8; t[x % 4 == 1] *= 1.12
    elif pat == "rows":
        t[y % 4 == 0] *= 0.7; t[(y % 4 == 1) & ((x + (y // 4) * 2) % 4 == 0)] *= 0.8
    elif pat == "ribs":
        t[y % 5 == 0] *= 0.78; t[(x == 0) | (x == 15)] *= 0.6; glow[:] = 1; glow[y % 5 == 0] = 0.5
    elif pat == "soft":
        t = t * 0.5 + np.ones((16, 16, 1)) * _hx(col) * 0.5
    t[0, :] *= 1.06; t[:, 0] *= 1.04; t[15, :] *= 0.92; t[:, 15] *= 0.94
    return np.clip(t, 0, 1), glow


def atlas():
    """(colour, glow) arrays: one row of 3 tiles (top, side, bottom) per type, top-left origin."""
    n = len(NAMES)
    col = np.zeros((16 * n, 48, 3)); glow = np.zeros((16 * n, 48, 3))
    for ti, name in enumerate(NAMES):
        top, side, bot, g, pat = TYPES[name]
        for fi, c in enumerate((top, side, bot)):
            t, m = _tile(c, pat, fi, ti * 3 + fi)
            col[ti * 16:(ti + 1) * 16, fi * 16:(fi + 1) * 16] = t
            glow[ti * 16:(ti + 1) * 16, fi * 16:(fi + 1) * 16] = t * (m * g / 4.0)[..., None]
    return col, np.clip(glow, 0, 1)


# ------------------------------------------------------------------ builders (cells in block units)
def box(c, i0, i1, j0, j1, k0, k1, t):
    for i in range(i0, i1):
        for j in range(j0, j1):
            for k in range(k0, k1):
                c[(i, j, k)] = t


def island(c, ci, cj, ri, rj, ktop, depth, seed, top="stone", crystals=0.012, roots=0.12):
    """Floating rock: flat top at ktop, rounded outline, tapering underside, crystals and hanging roots."""
    r = random.Random(seed)
    ph = r.random() * 6
    for i in range(int(ci - ri - 1), int(ci + ri + 2)):
        for j in range(int(cj - rj - 1), int(cj + rj + 2)):
            d = ((i - ci) / ri) ** 2 + ((j - cj) / rj) ** 2
            if d > 1:
                continue
            wob = 1 + 0.25 * math.sin(i * 0.9 + ph) * math.cos(j * 1.3 + ph)
            h = max(1, int(depth * (1 - d) ** 1.1 * wob))
            for k in range(ktop - h, ktop + 1):
                c[(i, j, k)] = top if k == ktop else ("deep" if k < ktop - h * 0.55 else "stone")
            if h > 2 and r.random() < roots:
                for k in range(ktop - h - r.randint(1, 5), ktop - h):
                    c[(i, j, k)] = "root"
    for (i, j, k), t in list(c.items()):  # crystals on exposed rock
        if t in ("stone", "deep") and r.random() < crystals and (i, j - 1, k) not in c:
            c[(i, j, k)] = "crystal"


def torii(c, i0, i1, j, k0, h, broken=False):
    """Pillars at i0 and i1 (2 blocks thick), nuki and a two-layer kasagi with lifted ends."""
    for i in (i0, i1):
        hh = h if not (broken and i == i1) else h // 2
        box(c, i, i + 2, j, j + 2, k0, k0 + hh, "red")
        box(c, i - 1, i + 3, j - 1, j + 3, k0, k0 + 1, "black")
    if broken:
        box(c, i0 - 3, i0 + 6, j, j + 2, k0 + h, k0 + h + 1, "red")
        box(c, i0 - 4, i0 + 5, j, j + 2, k0 + h + 1, k0 + h + 2, "black")
        return
    box(c, i0 - 1, i1 + 3, j, j + 2, k0 + h - 4, k0 + h - 3, "red")          # nuki
    box(c, i0 - 3, i1 + 5, j, j + 2, k0 + h, k0 + h + 1, "red")              # kasagi
    box(c, i0 - 4, i1 + 6, j, j + 2, k0 + h + 1, k0 + h + 2, "black")
    for i in (i0 - 5, i1 + 6):
        box(c, i, i + 1, j, j + 2, k0 + h + 2, k0 + h + 3, "black")         # lifted tips
    box(c, (i0 + i1) // 2, (i0 + i1) // 2 + 2, j, j + 2, k0 + h - 3, k0 + h, "gold")  # gakuzuka plaque
    for i in range(i0 + 2, i1, 2):                                            # shimenawa rope + paper strips
        c[(i, j - 1, k0 + h - 5)] = "rope"
        if i % 4 == 0:
            c[(i, j - 1, k0 + h - 6)] = "paper"


def lantern(c, i, j, k0):
    box(c, i, i + 2, j, j + 2, k0, k0 + 1, "stone")
    box(c, i, i + 2, j, j + 2, k0 + 1, k0 + 3, "deep")
    box(c, i, i + 2, j, j + 2, k0 + 3, k0 + 5, "paper")
    box(c, i - 1, i + 3, j - 1, j + 3, k0 + 5, k0 + 6, "roof")


def shrine(c, i0, j0, k0):
    box(c, i0, i0 + 8, j0, j0 + 6, k0, k0 + 1, "stone")
    box(c, i0 + 1, i0 + 7, j0 + 1, j0 + 5, k0 + 1, k0 + 5, "red")
    box(c, i0 + 2, i0 + 6, j0 + 1, j0 + 2, k0 + 2, k0 + 4, "paper")
    for s, k in enumerate(range(k0 + 5, k0 + 8)):
        box(c, i0 - 1 + s, i0 + 9 - s, j0 - 1 + s, j0 + 7 - s, k, k + 1, "roof")
    box(c, i0 + 3, i0 + 5, j0 + 2, j0 + 4, k0 + 8, k0 + 9, "gold")


def build_lunaire():
    set_, stage, far = {}, {}, {}
    # the playable floor: 28 x 9 blocks, polished tiles on top, a glowing rune band and a dark trim on the front
    box(stage, -14, 14, -4, 5, -1, 0, "tile")
    box(stage, -14, 14, -4, 5, -3, -1, "stone")
    box(stage, -14, 14, -4, -3, -2, -1, "carved")
    box(stage, -14, 14, -4, -3, -3, -2, "trim")
    for i in (-14, 13):
        box(stage, i, i + 1, -4, 5, -3, 0, "trim")
    island(set_, -0.5, 0.5, 13.5, 4.8, -4, 14, 1, top="deep")
    # left: a big torii on a floating rock, a broken one further back
    island(set_, -33, 2, 9, 5, -7, 9, 2)
    torii(set_, -38, -28, 2, -6, 17)
    island(set_, -26, 22, 6, 4, -2, 6, 3)
    torii(set_, -29, -23, 22, -1, 11, broken=True)
    # right: a cliff rock with a torii and a small shrine with lanterns
    island(set_, 34, 4, 10, 6, -5, 11, 4)
    torii(set_, 28, 37, 2, -4, 16)
    shrine(set_, 33, 6, -4)
    lantern(set_, 29, 7, -4)
    island(set_, 30, 30, 6, 4, 2, 6, 5)
    torii(set_, 27, 32, 30, 3, 10)
    # floating debris
    r = random.Random(11)
    for n in range(14):
        sx = r.choice((-1, 1))
        ci, cj, ck = sx * r.randint(17, 30), r.randint(-6, 14), r.randint(-14, 6)
        for _ in range(r.randint(3, 9)):
            set_[(ci + r.randint(-1, 1), cj + r.randint(-1, 1), ck + r.randint(-1, 1))] = r.choice(("stone", "deep", "stone", "crystal"))
    # far layer, blocks x3: a purple cloud sea and cloud banks near the horizon
    for i in range(-70, 71):  # flat cloud slabs with gaps
        for j in range(4, 120):
            v = math.sin(i * 0.23) * math.cos(j * 0.19) + 0.7 * math.sin(i * 0.11 + j * 0.31) + 0.4 * math.cos(i * 0.47 - j * 0.29)
            if v > 0.15:
                far[(i, j, -21)] = "cloud"
    r = random.Random(7)
    for (ci, cj, s) in ((-46, 105, 7), (-20, 115, 5), (12, 110, 6), (40, 112, 8), (66, 118, 6), (-70, 118, 7)):
        for _ in range(4):  # puffy banks: a few stacked rounded lumps
            pi, pk, pr = ci + r.randint(-s, s), -21 + r.randint(0, 2), s * r.uniform(0.5, 0.9)
            for i in range(int(pi - pr * 1.6), int(pi + pr * 1.6) + 1):
                for k in range(pk, pk + int(pr) + 1):
                    if ((i - pi) / (pr * 1.6)) ** 2 + ((k - pk) / pr) ** 2 <= 1:
                        far[(i, cj, k)] = "cloud"
    return {"stage": {"b": B, "cells": stage}, "set": {"b": B, "cells": set_}, "far": {"b": B * 3, "cells": far}}


if __name__ == "__main__":
    g = build_lunaire()
    for k, v in g.items():
        print(k, len(v["cells"]), "blocks")
    col, glow = atlas()
    assert col.shape == (16 * len(NAMES), 48, 3) and glow.max() <= 1
