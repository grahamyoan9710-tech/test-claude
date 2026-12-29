# Drawn anime VFX sheets for Clash Horizon (yoyo's 16-GIF pack style): hard cel shapes, a white-hot core pass,
# a body pass the game tints (its halo is the bloom), dark ink accents, jagged lightning, sparks, fast in, slow erode out.
# Usage (numpy only, Blender's bundled python has it):
#   /snap/blender/current/5.3/python/bin/python3.13 tools/vfx2d/hb_fx.py <out_dir> [name ...]
# Writes fx_<name>.png sheets (one row, or rows under 8192 px) and prints the sheets.txt lines.
import math, os, struct, sys, zlib
import numpy as np


def png(path, rgba):
    a = (np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w = a.shape[:2]
    raw = b''.join(b'\x00' + a[y].tobytes() for y in range(h))
    def chunk(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(path, 'wb') as fo:
        fo.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0))
                 + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


class Layer:
    """Straight RGBA built by painting coverage masks over each other."""
    def __init__(s, H, W):
        s.H, s.W, s.C, s.A = H, W, np.zeros((H, W, 3)), np.zeros((H, W))

    def put(s, cov, rgb, a=1.0):
        k = np.clip(cov * a, 0, 1)
        s.C = s.C * (1 - k[..., None]) + np.asarray(rgb, float) * k[..., None]
        s.A = s.A * (1 - k) + k

    def rgba(s):
        A = s.A[..., None]
        return np.dstack([np.where(A > 1e-4, s.C / np.maximum(A, 1e-4), 0), s.A])


def eo(t):  # ease out: fast, then slow
    t = min(max(t, 0.0), 1.0)
    return 1 - (1 - t) ** 3


def stroke(H, W, pts, hw, cov=None):
    """Coverage of a polyline whose half-width goes linearly from point to point (tapers are hw 0)."""
    cov = np.zeros((H, W)) if cov is None else cov
    for (ax, ay), (bx, by), wa, wb in zip(pts[:-1], pts[1:], hw[:-1], hw[1:]):
        r = max(wa, wb) + 1.5
        x0, x1 = int(max(0, min(ax, bx) - r)), int(min(W, max(ax, bx) + r + 1))
        y0, y1 = int(max(0, min(ay, by) - r)), int(min(H, max(ay, by) + r + 1))
        if x0 >= x1 or y0 >= y1:
            continue
        y, x = np.ogrid[y0:y1, x0:x1]
        x, y = x + 0.5, y + 0.5
        dx, dy = bx - ax, by - ay
        t = np.clip(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy + 1e-9), 0, 1)
        d = np.hypot(x - ax - t * dx, y - ay - t * dy)
        np.maximum(cov[y0:y1, x0:x1], np.clip(wa + t * (wb - wa) - d + 0.5, 0, 1), out=cov[y0:y1, x0:x1])
    return cov


def blob(H, W, cx, cy, r, seed, k=0.22, sy=1.0):
    """An irregular cel blob (smoke puff, ink chunk): a circle whose radius wobbles with the angle."""
    g = np.random.default_rng(seed)
    y, x = np.ogrid[0:H, 0:W]
    dx, dy = x + 0.5 - cx, (y + 0.5 - cy) / sy
    ang, d = np.arctan2(dy, dx), np.hypot(dx, dy)
    rr = r * (1 + sum(k / i * math.sin(0) + k / i * np.sin(i * ang + g.uniform(0, 6.3)) for i in range(2, 6)))
    return np.clip(rr - d + 0.5, 0, 1)


def vnoise(H, W, cx, cy, seed, octaves=3):
    """Value noise in [0, 1]; cell sizes cx, cy (stretch one to get streaks)."""
    out, amp, tot = np.zeros((H, W)), 1.0, 0.0
    for o in range(octaves):
        g = np.random.default_rng(seed * 31 + o).random((int(H / cy) + 3, int(W / cx) + 3))
        ys, xs = np.arange(H) / cy, np.arange(W) / cx
        y0, x0 = ys.astype(int), xs.astype(int)
        fy, fx = ys - y0, xs - x0
        fy, fx = (fy * fy * (3 - 2 * fy))[:, None], (fx * fx * (3 - 2 * fx))[None, :]
        v = (g[y0][:, x0] * (1 - fx) + g[y0][:, x0 + 1] * fx) * (1 - fy) + (g[y0 + 1][:, x0] * (1 - fx) + g[y0 + 1][:, x0 + 1] * fx) * fy
        out += amp * v
        tot += amp
        amp *= 0.5
        cx, cy = max(1.0, cx / 2), max(1.0, cy / 2)
    return out / tot


def erode(n, thr, sharp=14.0):
    """Hard dissolve: the parts whose noise is under thr are gone (thr 0 keeps all, 1 removes all)."""
    return np.clip((n - thr * 1.05) * sharp + 0.5, 0, 1) if thr > 0 else 1.0


def bolt(p0, p1, g, jag=0.22, depth=5):
    """A jagged lightning polyline: midpoints pushed sideways, sharp corners."""
    pts = [np.asarray(p0, float), np.asarray(p1, float)]
    for _ in range(depth):
        nxt = [pts[0]]
        for a, b in zip(pts[:-1], pts[1:]):
            d = b - a
            n = np.array([-d[1], d[0]])
            nxt += [(a + b) / 2 + n * g.uniform(-jag, jag), b]
        pts = nxt
        jag *= 0.62
    return np.array(pts)


def star(H, W, c, lx, ly, w0, rot=0.0, cov=None):
    """A 4-point anime flare: concave tapered arms (long lx along rot, short ly across)."""
    cov = np.zeros((H, W)) if cov is None else cov
    ca, sa = math.cos(rot), math.sin(rot)
    for L, ux, uy in ((lx, ca, sa), (lx, -ca, -sa), (ly, -sa, ca), (ly, sa, -ca)):
        pts = [c, (c[0] + ux * L * 0.25, c[1] + uy * L * 0.25), (c[0] + ux * L, c[1] + uy * L)]
        stroke(H, W, pts, [w0, w0 * 0.32, 0.0], cov)
    return cov


def disc(H, W, c, r, sy=1.0):
    y, x = np.ogrid[0:H, 0:W]
    return np.clip(r - np.hypot(x + 0.5 - c[0], (y + 0.5 - c[1]) / sy) + 0.5, 0, 1)


def ring(H, W, c, R, hw, sy=1.0):
    y, x = np.ogrid[0:H, 0:W]
    return np.clip(hw - abs(np.hypot(x + 0.5 - c[0], (y + 0.5 - c[1]) / sy) - R) + 0.5, 0, 1)


INK = (0.07, 0.06, 0.09)
LIT, SHADE, DEEP = (0.98, 0.97, 0.93), (0.70, 0.72, 0.82), (0.47, 0.49, 0.62)


def puff(L, cx, cy, r, seed, thr, a=1.0, sy=1.0):
    """A cel smoke puff: shade body, lit top-left cap, a deep crescent under it; erodes with thr."""
    if r < 0.8:
        return
    H, W = L.H, L.W
    n = vnoise(H, W, max(4.0, r * 0.8), max(4.0, r * 0.8), seed + 101)
    e = erode(n, thr, 9.0)
    r *= 1 - 0.35 * thr
    full = blob(H, W, cx, cy, r, seed, sy=sy)
    L.put(full * e, SHADE, a)
    L.put(full * (1 - blob(H, W, cx - r * 0.12, cy - r * 0.2, r * 0.92, seed, sy=sy)) * e, DEEP, a)
    L.put(full * blob(H, W, cx - r * 0.22, cy - r * 0.3, r * 0.7, seed + 7, sy=sy) * e, LIT, a)


# ---------------------------------------------------------------- hits: knockback goes along +x, the game rotates it
def hit(N=12, S=256):
    c = (S / 2, S / 2)
    g = np.random.default_rng(11)
    sparks = [(g.normal(0, 0.75) if i < 8 else g.uniform(-math.pi, math.pi), g.uniform(70, 118), g.uniform(24, 46), g.uniform(2.8, 4.2)) for i in range(12)]
    inks = [(g.normal(0, 1.1), g.uniform(40, 84), g.uniform(5, 9), int(g.integers(1 << 20))) for _ in range(6)]
    arcn = vnoise(S, S, 10, 10, 5)
    for f in range(N):
        B, K = Layer(S, S), Layer(S, S)
        # ink chunks flung out, shrinking and eroding (under the light)
        for a, D, r0, sd in inks:
            if f < 2:
                continue
            p = (f - 2) / (N - 3)
            rr = r0 * (1 - 0.55 * p)
            x, y = c[0] + math.cos(a) * (14 + D * eo(p * 1.6)), c[1] + math.sin(a) * (14 + D * eo(p * 1.6))
            B.put(blob(S, S, x, y, rr, sd, k=0.5) * erode(vnoise(S, S, 4, 4, sd), max(0, p - 0.35) * 1.5), INK)
        # shock ring
        if 1 <= f <= 4:
            p = (f - 1) / 3
            B.put(ring(S, S, c, 26 + 60 * eo(p), 4.5 * (1 - p) + 0.6, sy=0.8), (0.92,) * 3, 1 - 0.4 * p)
        # crescent swoosh across the impact, bulging forward, thick at its head
        if 1 <= f <= 8:
            p = max(0, (f - 2) / 6)
            R, ox = 92, c[0] - 92 + 10 * eo(p)
            th = np.linspace(-1.05, 0.95, 48)
            s = np.linspace(0, 1, 48)
            prof = np.sin(np.pi * s) ** 0.85 * (0.45 + 0.55 * s)
            pts = list(zip(ox + R * np.cos(th), c[1] + R * np.sin(th)))
            hw = 21 * prof * (1 - 0.45 * p) * (0.85 if f == 1 else 1.0)
            body = stroke(S, S, pts, hw) * erode(arcn, p ** 1.2)
            B.put(body, (1, 1, 1))
            K.put(stroke(S, S, pts, hw * 0.24) * erode(arcn, min(1, p ** 1.2 + 0.25)), (1, 1, 1))
            if 2 <= f <= 7:  # a thin echo arc trailing behind it
                q = (f - 2) / 5
                th2 = np.linspace(-0.9, 0.8, 40)
                pts2 = list(zip(ox - 14 + 106 * np.cos(th2), c[1] + 106 * np.sin(th2)))
                B.put(stroke(S, S, pts2, 6 * np.sin(np.pi * np.linspace(0, 1, 40)) * (1 - q)) * erode(arcn, q), (1, 1, 1), 0.9)
        # lightning crackles, re-struck every 2 frames
        if 1 <= f <= 6:
            gb = np.random.default_rng(100 + f // 2)
            for i in range(4 if f <= 4 else 2):
                a = gb.normal(0, 1.0) if i % 2 == 0 else gb.uniform(-math.pi, math.pi)
                L = gb.uniform(55, 105)
                pts = bolt((c[0] + 8 * math.cos(a), c[1] + 8 * math.sin(a)), (c[0] + L * math.cos(a), c[1] + L * math.sin(a)), gb)
                B.put(stroke(S, S, pts, [2.4] * len(pts)), (1, 1, 1))
                K.put(stroke(S, S, pts, [0.85] * len(pts)), (1, 1, 1))
        # shard sparks: thin tapered streaks easing out
        for a, D, l, w in sparks:
            if f > 9:
                continue
            p = f / 9
            head = 12 + D * eo(p * 1.25)
            ln = l * (1 - 0.75 * p)
            ca, sa = math.cos(a), math.sin(a)
            pts = [(c[0] + ca * (head - ln), c[1] + sa * (head - ln)), (c[0] + ca * (head - ln * 0.3), c[1] + sa * (head - ln * 0.3)), (c[0] + ca * head, c[1] + sa * head)]
            ww = w * (1 - 0.7 * p)
            B.put(stroke(S, S, pts, [0, ww, 0.3]), (1, 1, 1))
            K.put(stroke(S, S, pts, [0, ww * 0.45, 0.1]), (1, 1, 1))
        # contact flash + star flare
        if f <= 1:  # 2 sheet frames: the white-out must not hide the fighters
            k = [1.0, 0.55][f]
            B.put(star(S, S, c, 84 * k, 50 * k, 11 * k), (1, 1, 1))
            K.put(star(S, S, c, 72 * k, 40 * k, 5 * k), (1, 1, 1))
            if f == 0:
                B.put(disc(S, S, c, 16), (1, 1, 1))
                K.put(disc(S, S, c, 11), (1, 1, 1))
        yield B.rgba(), K.rgba()


# ---------------------------------------------------------------- movement dust (drawn untinted, no bloom)
def dust(kind, N=12):
    W, H, ax, ay = {'jump': (224, 112, 112, 92), 'land': (288, 96, 144, 76), 'dash': (224, 96, 176, 76)}[kind]
    g = np.random.default_rng({'jump': 3, 'land': 4, 'dash': 5}[kind])
    if kind == 'dash':
        P = [(-1, g.uniform(30, 140), g.uniform(-18, -2), g.uniform(10, 18), int(g.integers(1 << 20)), g.uniform(0, 2)) for _ in range(8)]
    else:
        n = 8 if kind == 'jump' else 10
        P = [((-1) ** i, g.uniform(12, 78 if kind == 'jump' else 120), g.uniform(-22, -2), g.uniform(10, 17 if kind == 'jump' else 19), int(g.integers(1 << 20)), g.uniform(0, 2)) for i in range(n)]
    lines = [(g.uniform(-30, 30), g.uniform(18, 40)) for _ in range(4)]
    for f in range(N):
        D = Layer(H, W)
        # speed streaks first (thin white), gone by frame 4
        if f <= 4:
            p = f / 4
            for i, (o, l) in enumerate(lines):
                if kind == 'jump':
                    x, y = ax + o, ay - 6 - 40 * eo(p) - 10 * i
                    pts = [(x, y + l * (1 - p)), (x, y)]
                else:
                    sgn = -1 if kind == 'dash' else (-1) ** i
                    x, y = ax + sgn * (20 + 70 * eo(p)), ay - 4 - 7 * i
                    pts = [(x - sgn * l * (1 - p), y), (x, y)]
                D.put(stroke(H, W, pts, [1.6 * (1 - p) + 0.3, 0.2]), LIT, 0.9)
        for sgn, dist, rise, r1, sd, delay in P:
            t = (f - delay * 0.5) / (N - 1)
            if t <= 0:
                continue
            m = eo(t * 1.3)
            x = ax + sgn * dist * m
            y = ay + rise * m - 3
            r = r1 * (0.45 + 0.55 * eo(t * 2)) * (1.0 if kind != 'jump' else 0.9)
            puff(D, x, y, r, sd, max(0, (t - 0.35) / 0.65) ** 0.9, sy=0.85 if kind == 'land' else 1.0)
        yield D.rgba(), None


# ---------------------------------------------------------------- launch trail pieces
def smoke(N=12, S=96):
    c = S / 2
    g = np.random.default_rng(21)
    P = [(g.uniform(-9, 9), g.uniform(-9, 9), g.uniform(12, 20), int(g.integers(1 << 20))) for _ in range(3)]
    for f in range(N):
        t = f / (N - 1)
        D = Layer(S, S)
        for ox, oy, r1, sd in P:
            puff(D, c + ox * (1 + t), c + oy * (1 + t), r1 * (0.5 + 0.7 * eo(t * 1.5)), sd, max(0, (t - 0.25) / 0.75) ** 0.9)
        yield D.rgba(), None


def tbolt(N=8, S=128):
    for f in range(N):
        B, K = Layer(S, S), Layer(S, S)
        if f < 6:
            gb = np.random.default_rng(300 + f // 2)
            k = 1 - max(0, f - 3) / 3
            for i in range(2):
                a = gb.uniform(-math.pi, math.pi)
                L = gb.uniform(34, 56)
                pts = bolt((S / 2 - L * math.cos(a), S / 2 - L * math.sin(a)), (S / 2 + L * math.cos(a), S / 2 + L * math.sin(a)), gb, jag=0.3)
                B.put(stroke(S, S, pts, [4.0 * k + 0.6] * len(pts)), (1, 1, 1))
                K.put(stroke(S, S, pts, [1.6 * k + 0.3] * len(pts)), (1, 1, 1))
        yield B.rgba(), K.rgba()


# ---------------------------------------------------------------- KO: a Smash-style beam from the blast line (anchor) inward (-y)
def ko(N=24, W=512, H=720):
    ax, ay, Lmax, W0 = W / 2, 700.0, 660.0, 78.0
    g = np.random.default_rng(41)
    sparks = [(-math.pi / 2 + g.normal(0, 0.75), g.uniform(110, 260), g.uniform(26, 60), g.uniform(2.0, 3.6), g.uniform(0, 3)) for _ in range(22)]
    y, x = np.mgrid[0:H, 0:W] + 0.5
    s = (ay - y) / Lmax  # 0 at the base, 1 at the full tip
    for f in range(N):
        B, K = Layer(H, W), Layer(H, W)
        tip = eo(f / 3) if f < 3 else 1.0
        fade = max(0, (f - 13) / (N - 14))
        streak = vnoise(H, W, 5, 120, 500 + f // 2)
        hw = W0 * np.clip(1 - s / max(tip, 1e-3), 0, 1) ** 0.55 * (1 - fade) ** 1.4 * (1 + 0.25 * np.exp(-s * 9))
        u = np.abs(x - ax) / np.maximum(hw, 1e-3)
        v = 1 - u + 0.45 * (streak - 0.5)
        live = (s >= 0) & (hw > 0.5)
        ero = erode(vnoise(H, W, 18, 40, 77), fade * 1.1) if fade > 0 else 1.0
        base_cut = np.clip((s - fade * 0.9) * 60 + 0.5, 0, 1) if fade > 0 else 1.0  # it leaves the blast line first
        q = min(1.0, max(0.0, (f - 2) / 10))  # core thinning: full at f2, a line by f12
        body = np.where(live, np.clip(v * hw * 0.9 + 0.5, 0, 1), 0) * ero * base_cut * erode(streak, 0.55 * q)
        B.put(body, (0.62,) * 3)
        B.put(np.where(live, np.clip((v - 0.28 - 0.5 * q) * hw * 0.9 + 0.5, 0, 1), 0) * ero * base_cut, (1, 1, 1))
        K.put(np.where(live, np.clip((v - 0.62 - 0.33 * q) * hw * 1.1 + 0.5, 0, 1), 0) * ero * base_cut, (1, 1, 1))
        # lightning strands winding along the beam
        if 1 <= f <= 17:
            gb = np.random.default_rng(600 + f // 2)
            for i in range(3):
                top = ay - Lmax * tip * gb.uniform(0.6, 0.95)
                pts = bolt((ax + gb.uniform(-20, 20), ay - 10), (ax + gb.uniform(-40, 40), top), gb, jag=0.12, depth=6)
                pts[:, 0] = ax + (pts[:, 0] - ax) * 1.6 * (1 - fade)
                B.put(stroke(H, W, pts, [2.8] * len(pts)), (1, 1, 1))
                K.put(stroke(H, W, pts, [1.0] * len(pts)), (1, 1, 1))
        # spark fan off the blast line
        for a, D, l, w, dl in sparks:
            p = (f - dl) / 14
            if p <= 0 or p >= 1:
                continue
            head = 20 + D * eo(p)
            ln = l * (1 - 0.7 * p)
            ca, sa = math.cos(a), math.sin(a)
            pts = [(ax + ca * (head - ln), ay + sa * (head - ln)), (ax + ca * (head - ln * 0.3), ay + sa * (head - ln * 0.3)), (ax + ca * head, ay + sa * head)]
            B.put(stroke(H, W, pts, [0, w * (1 - 0.6 * p), 0.3]), (1, 1, 1))
            K.put(stroke(H, W, pts, [0, w * 0.4 * (1 - 0.6 * p), 0.1]), (1, 1, 1))
        # flare where it leaves the screen
        if f <= 5:
            k = [1.0, 0.85, 0.65, 0.45, 0.28, 0.12][f]
            B.put(star(H, W, (ax, ay - 8), 210 * k, 120 * k, 16 * k), (1, 1, 1))
            K.put(star(H, W, (ax, ay - 8), 170 * k, 90 * k, 7 * k), (1, 1, 1))
            B.put(disc(H, W, (ax, ay), 70 * k, sy=0.7), (1, 1, 1))
            K.put(disc(H, W, (ax, ay), 48 * k, sy=0.7), (1, 1, 1))
        if f == N - 1:  # held while the KO lasts: empty
            B, K = Layer(H, W), Layer(H, W)
        yield B.rgba(), K.rgba()


SHEETS = {  # name: (frames generator, fw, fh, ax, ay, fps, own)
    'pfx_hb_hit': (hit, 256, 256, 128, 128, 30),
    'pfx_hb_jump': (lambda: dust('jump'), 224, 112, 112, 92, 30),
    'pfx_hb_land': (lambda: dust('land'), 288, 96, 144, 76, 30),
    'pfx_hb_dash': (lambda: dust('dash'), 224, 96, 176, 76, 30),
    'pfx_hb_smoke': (smoke, 96, 96, 48, 48, 30),
    'pfx_hb_bolt': (tbolt, 128, 128, 64, 64, 30),
    'pfx_hb_ko': (ko, 512, 720, 256, 700, 30),
}


def sheet(frames, fw, fh):
    N = len(frames)
    cols = min(N, 8191 // fw)
    rows = -(-N // cols)
    out = np.zeros((rows * fh, cols * fw, 4))
    for i, a in enumerate(frames):
        out[(i // cols) * fh:(i // cols + 1) * fh, (i % cols) * fw:(i % cols + 1) * fw] = a
    return out


if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for name in sys.argv[2:] or SHEETS:
        gen, fw, fh, ax, ay, fps = SHEETS[name]
        fr = list(gen())
        png(os.path.join(out, 'fx_%s.png' % name), sheet([b for b, _ in fr], fw, fh))
        print('fx %s %d %d %d %.1f %.1f %d 0 0 0' % (name, len(fr), fw, fh, ax, ay, fps), flush=True)
        if fr[0][1] is not None:  # the white-hot pass: no halo of its own (own=1), drawn over the tinted body
            png(os.path.join(out, 'fx_%s_core.png' % name), sheet([k for _, k in fr], fw, fh))
            print('fx %s_core %d %d %d %.1f %.1f %d 0 0 0 1' % (name, len(fr), fw, fh, ax, ay, fps), flush=True)
