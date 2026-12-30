# Clash Horizon - Fuyuri's ultimates with her bare hands and with the glaive. The one of the talismans is in h02_spirits.py.
# Usage: python3 h02_ults.py <effect> <out_sheet.png>   (bpy module; SPP=8 for a quick look)
# Bare hands. great: the great spirit. It rises behind her, does what she does (the drawings of her clip, 2.5 times her size, cut
# out of jade fire) and burns away; 20 fps; origin = between her feet. quake: it drives the foe into the floor; origin = on
# the floor under the foe. hand: its open palm goes through the foe, toward +x; origin = the middle of the foe.
# Glaive. cuts: four cuts as wide as the screen, one for each time she goes through the foe; their scars stay. fall: she comes
# down with the blade, the floor splits and the scars burst. Origin = on the floor under the foe. 30 fps.
import math, os, random, sys

import numpy as np
import scipy.ndimage as nd
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, '../pixellab/tools')]
import h02_kit as kit
from h02_kit import WHITE, arc, bolt, burst, clamp01, disc, ei, eo, lens, mk, place, setp, sliver

VAR, SHEET = sys.argv[1:3]
MINT, CREAM, JADE, DEEP, INK = (.42, 1.0, .60), (1.0, .70, .32), (.006, .62, .22), (0.0, .085, .05), (0.0, .012, .010)
RED = VAR in ('cuts', 'fall')
if not RED:
    kit.CRIM, kit.PINK, kit.DEEP, kit.PLUM, kit.VIOLET, kit.STREAK, kit.EMBER = JADE, MINT, DEEP, INK, (0, .06, .11), MINT, (.70, 1.0, .50)
NF, W, H, OX, OZ = {'great': (44, 5.0, 3.5, -.2, -1.55), 'quake': (15, 5.4, 3.4, 0, -1.15), 'hand': (17, 6.4, 4.2, -.4, .25),
                    'cuts': (40, 6.0, 4.4, 0, -.9), 'fall': (25, 6.4, 4.6, 0, -1.33)}[VAR]
W, H = (int(x * kit.PXU) // 2 * 2 for x in (W, H))
kit.stage(W, H, OX, OZ)
rng = random.Random(5)
CLIPS = os.path.join(HERE, '../pixellab/pxa/h02')
SOLES = 243


def fbm(h, w, cell, seed):
    r, out = np.random.default_rng(seed), np.zeros((h, w))
    for o in range(3):
        c = cell / 2 ** o
        yy, xx = np.mgrid[:h, :w] / c
        out += .5 ** o * nd.map_coordinates(r.random((int(h / c) + 4, int(w / c) + 4)), [yy + 1, xx + 1], order=3)
    return out / 1.75


def canvas(name, w, h, x, z, y=0.0):
    """A picture painted here, w x h sheet px, its top left corner at (x, z) px from the origin."""
    im = kit.bpy.data.images.new(name, w, h, alpha=True, float_buffer=True)
    im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
    g = kit.G(name)
    tc, tx = g.N.new('ShaderNodeTexCoord'), g.N.new('ShaderNodeTexImage'); tx.image = im
    g.L.new(tc.outputs['UV'], tx.inputs[0])
    x0, x1, z0, z1 = (q / kit.PXU for q in (x, x + w, z - h, z))
    return mk(name, [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], [(0, 1, 2, 3)], [(0, 0), (1, 0), (1, 1), (0, 1)],
              g.out(tx.outputs[0], 1.0, g.op('MULTIPLY', tx.outputs[1], g.val('op', 1.0)))), im


def show(c, a, op=1.0):
    c[1].pixels.foreach_set(a[::-1].astype(np.float32).ravel()); c[1].update(); c[0].hide_render = False
    setp(c[0], op=op)


def outlined(body, col):
    """A hot thin line round the shape, a softer one inside it. Returns where they are."""
    d = nd.distance_transform_edt(body)
    rim, rim2 = (d < 3.0) & body, (d < 6.5) & body
    col[rim2] = np.maximum(col[rim2], np.multiply(JADE, 1.7)); col[rim] = np.multiply((.55, 1.0, .68), 2.3)
    return rim2


def heated(col, where, heat):
    """Fire: flat bands of jade, white where it is hottest."""
    for th, c, k in ((.32, DEEP, 2.0), (.46, JADE, .8), (.66, JADE, 1.7), (.90, MINT, 1.3), (1.12, WHITE, 1.9)): col[where & (heat > th)] = np.multiply(c, k)


if VAR == 'great':
    S, BACK = 2.5, -22                                                 # its size, and how far behind her it stands (sheet px)
    # What her clip shows: (drawing, tick it starts at). The sheet starts at tick 30, 3 ticks a picture.
    SHOWS = [(1, 30), (2, 42), (3, 52), (4, 58), (5, 64), (6, 70), (7, 82), (8, 98), (9, 116), (10, 122), (11, 136), (12, 142), (13, 148)]
    import moveclips
    model, d = moveclips.body('pain_a1', 0)
    FACE = np.roll(model, -d, 0)[133:147, 109:125, :3].astype(int)
    N = int(256 * S)
    N1, N2 = fbm(N * 2, N, 46, 1), fbm(N * 2, N, 20, 2)
    N3 = nd.zoom(fbm(N * 2 // 4, N, 30, 3), (4, 1), order=1)           # long tongues
    YY, XX = np.mgrid[:N, :N].astype(float)

    def load(i):
        """A drawing of hers, ready to be burnt: where it is, how light, where her eyes and her hips are."""
        im = np.asarray(Image.open(os.path.join(CLIPS, 'ultimate', f'f_{i:02d}.png')).convert('RGBA')).astype(float)
        a = im[..., 3] > 128
        holes, n = nd.label(~a)
        a |= np.isin(holes, 1 + np.nonzero(nd.sum(holes > 0, holes, range(1, n + 1)) < 30)[0])
        lum = im[..., :3] @ [.3, .59, .11] / 255
        lum = lum[tuple(nd.distance_transform_edt(im[..., 3] <= 128, return_distances=False, return_indices=True))]
        top = np.nonzero(a.any(1))[0][0]
        at = min(((y, x) for y in range(top, min(top + 60, 238)) for x in range(70, 190)), key=lambda p: abs(im[p[0]:p[0] + 14, p[1]:p[1] + 16, :3] - FACE).sum())
        up = lambda q, s: nd.gaussian_filter(nd.zoom(q.astype(float), S, order=1, mode='nearest', grid_mode=True), s)
        return up(a, 2.2), up(lum, 1.1), at, at[0] + 58

    DRAWN = {i: load(i) for i, _ in SHOWS}

    def skin(i, t, gone=0.0, born=1.0, fed=True):
        """The spirit in this pose: bands of jade like cel paint, a hot outline, white eyes; from the hips down it is only fire."""
        A, L, (fy, fx), hip = DRAWN[i]
        s1, s2 = N1[t * 13 % N:][:N], N2[t * 21 % N:][:N]
        low = np.clip((YY / S - hip) / 48, 0, 1)
        amp = 4 + 38 * low + 60 * gone
        warp = lambda q: nd.map_coordinates(q, [YY + (s2 - .5) * amp * 1.2 + 14 * (low + gone) * s1, XX + (s1 - .5) * amp * 1.6 + (s2 - .5) * amp * .6], order=1)
        l = warp(L)
        body = warp(A) > .5 + 1.3 * low ** 1.2 * (.35 + s1) + 1.3 * gone * (.2 + s1) - .15 * gone
        edge = (N * .955 - YY) / N * 1.15 + .22 * (s1 - .5) - born
        if born < 1: body &= edge < 0                                  # it comes out of the fire, a hot ragged front running up
        s3 = nd.map_coordinates(N3[t * 30 % N:][:N], [YY, XX + (s1 - .5) * 50], order=1)
        wide = (XX - N / 2 - 6) / (190 * (.55 + .45 * min(1, born * 2)))
        high = (SOLES * S - 2 - YY) / (175 * min(1, born * 2.2) * (1 - gone) + 1)
        heat = 1.05 - .75 * wide ** 2 - high + 1.5 * (s3 - .52)
        fire = (heat > .32) & (high > -.2) if fed else np.zeros_like(body)
        body |= fire
        v, col = l + .10 * (s2 - .5), np.zeros((N, N, 3))
        for th, c, k in ((-1, INK, 1.6), (.10, DEEP, 1.1), (.30, JADE, .55), (.50, JADE, 1.0), (.70, MINT, .75), (.86, MINT, 1.5)): col[v > th] = np.multiply(c, k)
        heated(col, fire & (heat > .32 + .8 * (1 - low)), heat)
        rim2 = outlined(body, col)
        if born < 1: col[(edge > -.05) & body & ~fire] = (1.6, 2.4, 1.8)
        for ex, ey, wd in ((4.4, 3.9, 3.1), (12.9, 5.2, 2.5)) * fed:   # narrow bright eyes
            x, y = (XX / S - fx - ex) / wd, (YY / S - fy - ey) / 1.5 - .25 * (XX / S - fx - ex) / wd
            col[(np.abs(x) ** 1.5 + np.abs(y) ** 1.5 < 1) & body] = (3.2, 3.6, 3.2)
            col[(np.abs(x) ** 1.5 + np.abs(y) ** 1.5 >= 1) & (np.abs(x * .72) ** 1.5 + np.abs(y * .55) ** 1.5 < 1) & body] = INK
        al = np.where(body, np.clip(.58 + .55 * l, 0, 1), 0); al[rim2] = 1
        al[high < 0] = 0                                               # the fire goes on under the floor: no bright line along it
        return np.dstack([col, al])

    NOW, LAG = canvas('now', N, N, BACK - N // 2, SOLES * S), canvas('lag', N, N, BACK - N // 2, SOLES * S, .1)
    BIT = [sliver(f'b{i}') for i in range(26)]
    dust = [(rng.uniform(-1.0, 1.1), rng.uniform(.2, 2.3), rng.uniform(0, 14), rng.uniform(.6, 1.3)) for _ in BIT]
    HALO = disc('halo', JADE, 1.0)

    def frame(t):
        tick = 30 + 3 * t
        k = max(j for j, (_, at) in enumerate(SHOWS) if at <= tick)
        i, at = SHOWS[k]
        gone = clamp01((tick - 141) / 18)
        show(NOW, skin(i, t, gone, min(1, .12 + (tick - 30) / 9)))
        if k and tick - at < 3 and i != 9:                             # rags of the pose before it; the game holds this picture on a hit: no second head
            show(LAG, skin(SHOWS[k - 1][0], t, .62, 1, False), .4)
        up, down = eo((tick - 30) / 12), 1 - gone
        place(HALO, pos=(BACK / kit.PXU, 1.5), s=1.7 * up, y=.6); setp(HALO, op=.20 * up * down)
        for n, (ob, (x, z, t0, s)) in enumerate(zip(BIT, dust)):       # sparks that rise off it
            q = (t - t0) % 14
            if t < t0 or tick > 150: continue
            f = q / 14
            place(ob, pos=(x * (1 + .2 * f), z + .8 * f), ang=math.pi / 2 + .5 * math.sin(n + q), s=.075 * s * (1 - f), sy=.03 * s * (1 - f), y=-.3)
            setp(ob, col=(WHITE, MINT, JADE)[n % 3], k=4, op=1)


elif VAR == 'hand':
    YY, XX = np.mgrid[:H, :W].astype(float)
    X, Z = (XX - W / 2) / kit.PXU - OX, (H / 2 - YY) / kit.PXU - OZ
    N1, N2, N3 = fbm(H, W * 3, 44, 1), fbm(H, W * 3, 18, 2), nd.zoom(fbm(H, W * 3 // 4 + 1, 26, 3), (1, 4), order=1)
    # Her right hand as she strikes to the right, the palm half turned to us: joints of the thumb and of each finger, far to near
    FINGERS = [((.10, -.22), (.27, -.06), (.31, .13), .098, .050), ((.115, .13), (.135, .43), (.085, .68), .070, .040),
               ((.030, .16), (.035, .52), (-.030, .80), .074, .042), ((-.062, .14), (-.075, .47), (-.140, .72), .070, .040),
               ((-.150, .08), (-.185, .33), (-.245, .53), .062, .036)]
    CREASE = [((-.16, .02), (.02, .06), (.14, .04)), ((-.17, -.08), (.00, -.07), (.10, -.20)), ((.11, .02), (.00, -.18), (-.02, -.34))]
    PALM = canvas('palm', W, H, -W // 2 - round(OX * kit.PXU), H // 2 - round(OZ * kit.PXU))
    LIGHT, BACK = [(0.0, WHITE), (.42, MINT), (.66, JADE), (.92, DEEP)], [(0.0, MINT), (.40, JADE), (.80, DEEP)]
    STAR = [burst('s0', 11, .34, LIGHT, 6), burst('s1', 13, .24, BACK, 7, 1.5)]
    GLINT, HALO = burst('glint', 4, .03, LIGHT, 1, 2.5), disc('halo', JADE, 1.5)
    ARCS = [(arc(f'a{i}', r, a0, a0 + da, w, 3 + i), t0) for i, (r, a0, da, w, t0) in
            enumerate(((.95, -.95, .80, .13, 2), (1.05, .25, .75, .11, 2), (1.25, -.35, .45, .07, 3), (.80, 1.25, .55, .08, 3), (.85, -1.75, .50, .07, 3)))]
    LANCE = [sliver(f'l{i}', .5) for i in range(30)]
    spear = [(rng.uniform(-.75, .75), rng.uniform(.8, 2.9), rng.choice((1, 2, 2, 3, 4)), rng.uniform(.6, 1.5)) for _ in LANCE]

    def seg(u, v, a, b, ra, rb):
        d = np.subtract(b, a); f = np.clip(((u - a[0]) * d[0] + (v - a[1]) * d[1]) / (d @ d), 0, 1)
        return np.hypot(u - a[0] - f * d[0], v - a[1] - f * d[1]) - (ra + (rb - ra) * f)

    def frame(t):
        at, size = ((-1.45, .62), (-.80, 1.10), (-.02, 1.50), (.22, 1.56), (.38, 1.58), (.50, 1.60), (.60, 1.61), (.68, 1.62), (.75, 1.62))[min(t, 8)]
        gone = clamp01((t - 5) / 9)
        s1, s2, s3 = (n[:, k:k + W] for n, k in ((N1, t * 22 % W), (N2, t * 34 % W), (N3, t * 60 % W)))
        lean = math.radians(9)                                         # the heel of the palm goes first, the fingers lean back
        x, z = X - at + (s1 - .5) * (.04 + .5 * gone) + .30 * gone * s2, Z + (s2 - .5) * (.03 + .35 * gone)
        u, v = (x * math.cos(lean) + z * math.sin(lean)) / size, (z * math.cos(lean) - x * math.sin(lean)) / size + .16
        ragged = -.9 * gone * (.15 + s1) * .50 + .01 * (1 - gone)
        col, body, white = np.zeros((H, W, 3)), np.zeros((H, W), bool), t == 2
        # The sleeve: a bell of light that opens behind the wrist and goes up in fire
        along = -(u + .10) * .93 - (v + .33) * .36
        side = -(u + .10) * .36 + (v + .33) * .93                      # its lower edge hangs further than its upper one
        long = 1.45 * min(1, .5 + .35 * t)
        wing = (.15 + np.where(side < 0, .23, .30) * np.clip(along, 0, 2) ** .8) * (1 + .7 * (s3 - .5) + .3 * (s1 - .5))
        sleeve = (along > -.02) & (along < long * (.50 + .85 * s3) * (1 - .55 * gone)) & (abs(side) < wing) & (s1 * .55 + s3 * .45 + .25 > 1.1 * gone) & (Z > -2.05 + .55 * s3)
        heat = 1.18 - along / long * .60 - abs(side) / wing * .40 + 1.5 * (s3 - .5)
        heated(col, sleeve, np.maximum(heat, .33)); body |= sleeve
        col[sleeve & (abs(along - .07 - .10 * (side / .2) ** 2) < .022)] = np.multiply(DEEP, 1.5)                      # its hem

        def part(f):                                                   # one shape over the others: cel bands, a dark line round it
            on = f < ragged
            depth = np.clip(-f / .085, 0, 1) + .10 * (s2 - .5) + .10 * (v < .1)
            col[(f < ragged + .018) & body] = np.multiply(DEEP, 1.2)
            for th, c, k in ((-1, JADE, .9), (.22, JADE, 1.5), (.46, MINT, 1.0), (.80, MINT, 1.6)): col[on & (depth > th)] = np.multiply(c, k)
            body[on] = True
            return on
        soft = lambda f, q, k: -k * np.log(np.exp(-np.clip(f, -1, 1) / k) + np.exp(-np.clip(q, -1, 1) / k))
        for j, (p0, p1, p2, ra, rb) in enumerate(FINGERS):
            on = part(np.minimum(seg(u, v, p0, p1, ra, (ra + rb) / 2), seg(u, v, p1, p2, (ra + rb) / 2, rb)))
            for q in (p1, np.multiply(p1, .45) + np.multiply(p2, .55)) if j else (): col[on & (abs(v - q[1] - .15 * (u - q[0])) < .008) & (abs(u - q[0]) < .030)] = np.multiply(JADE, .5)
        q = np.maximum(abs(u + .015 - .10 * v) - .085, 0), np.maximum(abs(v + .10) - .15, 0)
        palm = part(soft(np.hypot(*q) - .115, seg(u, v, (-.03, -.28), (-.20, -.42), .12, .115), .03))
        for line in CREASE:
            for i in (0, 1): col[palm & (seg(u, v, *line[i:i + 2], .007, .007) < 0)] = np.multiply(JADE, .45)
        fire = sleeve
        if t in (1, 2): col[body] = col[body] * 1.5 + (1.2 if white else 0)                                            # the blow: nearly white for a picture
        rim2 = outlined(body, col)
        al = np.where(body, .93, 0); al[rim2] = 1
        show(PALM, np.dstack([col, al]))
        q = t - 2
        if 0 <= q < 8: place(HALO, pos=(.2, 0), s=1.5 + .15 * q, y=.6); setp(HALO, op=.8 * (1 - q / 8))
        if 0 <= q < 3: place(GLINT, pos=(.30, 0), ang=.05, s=(2.3, 2.6, 1.4)[q], sy=(1.6, 1.1, .4)[q], y=-.6)
        if 0 <= q <= 6:
            place(STAR[0], pos=(.45, 0), s=(.9, 1.35, 1.5, 1.58, 1.64, 1.68, 1.70)[q], ang=.15, y=.3); setp(STAR[0], inner=(-1, -1, .15, .45, .70, .90, 1.02)[q], cool=(0, 0, 0, .2, .5, .8, 1)[q])
            place(STAR[1], pos=(.45, 0), s=(1.1, 1.7, 1.9, 2.0, 2.06, 2.1, 2.12)[q], ang=-.1, y=.4); setp(STAR[1], inner=(-1, -1, .05, .40, .70, .92, 1.02)[q])
        for ob, t0 in ARCS:                                            # torn strokes of air pushed ahead
            j = t - t0
            if 0 <= j <= 9: place(ob, pos=(.35 + .75 * eo(j / 7), 0), s=.85 + .55 * eo((j + 1) / 6), y=-.2); setp(ob, head=(.62, 1.01)[min(j, 1)], ero=-.6 if j < 2 else -.45 + 2.0 * clamp01((j - 1) / 8), cool=(0, 0, .4, 1)[min(j, 3)], scroll=.2 * j)
        for i, (ob, (z0, far, t0, w)) in enumerate(zip(LANCE, spear)):
            j = t - t0
            if not 0 <= j < 8: continue
            f = j / 8
            place(ob, pos=(-.1 + far * eo((j + 1) / 6), z0 * (1 + .6 * f)), ang=z0 * .5, s=.45 * w * (1 - f) + .02, sy=.050 * w * (1 - f), y=-.45)
            setp(ob, col=(WHITE, MINT, INK, CREAM, JADE)[i % 5], k=(5, 4, 0, 3.5, 3)[i % 5], op=1)


elif VAR == 'quake':
    YY, XX = np.mgrid[:H, :W].astype(float)
    X, Z = (XX - W / 2) / kit.PXU - OX, (H / 2 - YY) / kit.PXU - OZ
    N1, N3 = fbm(H * 3, W, 40, 1), nd.zoom(fbm(H * 3 // 4 + 1, W, 24, 3), (4, 1), order=1)
    FIRE = canvas('fire', W, H, -W // 2 - round(OX * kit.PXU), H // 2 - round(OZ * kit.PXU))
    LIGHT, BACK = [(0.0, WHITE), (.42, MINT), (.66, JADE), (.92, DEEP)], [(0.0, MINT), (.40, JADE), (.80, DEEP)]
    STAR = [burst('s0', 11, .30, LIGHT, 6), burst('s1', 13, .22, BACK, 7, 1.5)]
    GLINT, HALO = burst('glint', 4, .03, LIGHT, 1, 2.5), disc('halo', JADE, 1.5)
    FLOOR = kit.bpy.data.objects.new('floor', None); kit.sc.collection.objects.link(FLOOR); FLOOR.rotation_euler.x = math.radians(-76)
    LINK = [arc(f'k{i}', r, a, a + d, w, 3 + i) for i, (r, a, d, w) in enumerate(((.70, .3, 1.0, .13), (.80, 1.9, .7, .09), (.66, 3.0, 1.2, .14), (.78, 4.7, .9, .10), (.95, 5.7, .5, .06), (.92, 2.7, .45, .06)))]
    for ob in STAR + LINK: ob.parent = FLOOR
    BIT = [sliver(f'b{i}') for i in range(34)]
    fly = [(rng.uniform(.25, math.pi - .25), rng.uniform(.6, 2.3), rng.choice((0, 0, 1, 2)), rng.randint(6, 13), rng.uniform(.7, 1.6)) for _ in BIT]

    def frame(t):
        s1, s3 = N1[t * 16 % H:][:H], N3[t * 34 % H:][:H]
        x = X + (s1 - .5) * .22
        run = .25 + 1.35 * eo(t / 9)                                   # two waves of fire run out along the floor, a column stands between
        wave = sum(np.exp(-((x - k * run) / (.34 + .03 * t)) ** 2) for k in (-1, 1)) * (.95 if t else .4) * (1 - ei(t / 13))
        mid = np.exp(-(x / (.30 + .02 * t)) ** 2) * (.9, 1.75, 1.95, 1.9, 1.75, 1.5, 1.2, .9, .6, .35, .2, .1, 0, 0, 0)[t]
        tall = np.maximum(wave, mid) + 1e-3
        heat = 1.22 - Z / tall * .85 + 1.5 * (s3 - .5)
        fire = (heat > .32) & (Z > -.03) & (tall > .06)
        col = np.zeros((H, W, 3)); heated(col, fire, heat)
        if t == 0: col[fire] += 1.0
        rim2 = outlined(fire, col)
        al = np.where(fire, .88, 0); al[rim2] = 1; al[Z < 0] = 0
        show(FIRE, np.dstack([col, al]))
        if t < 7: place(HALO, pos=(0, .4), s=1.6 + .15 * t, sy=1.0, y=.6); setp(HALO, op=.7 * (1 - t / 7))
        if t < 3: place(GLINT, pos=(0, .12), s=(2.3, 2.6, 1.3)[t], sy=(.9, .7, .3)[t], y=-.6)
        if t <= 6:
            place(STAR[0], s=(1.1, 1.6, 1.75, 1.83, 1.88, 1.92, 1.95)[t], y=-.02); setp(STAR[0], inner=(-1, -1, .15, .45, .72, .92, 1.02)[t], cool=(0, 0, 0, .2, .5, .8, 1)[t])
            place(STAR[1], s=(1.2, 1.9, 2.1, 2.2, 2.26, 2.3, 2.33)[t], ang=.3, y=.02); setp(STAR[1], inner=(-1, -1, .05, .4, .7, .92, 1.02)[t])
        for i, ob in enumerate(LINK):
            if t <= 9: place(ob, ang=.25 * eo(t / 7), s=.8 + 1.5 * eo((t + 1) / 7), y=-.01); setp(ob, head=1.01, ero=-.6 + 2.1 * clamp01((t - 1) / 8), cool=(0, 0, .5, 1)[min(t, 3)], scroll=.2 * t)
        for i, (ob, (a, far, t0, life, z)) in enumerate(zip(BIT, fly)):
            j = t - t0
            if not 0 <= j < life: continue
            f = j / life
            r = far * eo(f * .9 + .2)
            place(ob, pos=(r * math.cos(a), .05 + r * math.sin(a) * .85 - .5 * f * f), ang=a, s=(.20 if j < 2 else .10) * z * (1 - .5 * f), sy=.036 * z * (1 - f), y=-.6)
            setp(ob, col=INK if i % 6 == 5 else (WHITE, MINT, CREAM)[i % 3], k=0 if i % 6 == 5 else 5 - 3 * f, op=1)

elif RED:
    from h02_kit import CRIM, DEEP as WINE, PINK
    GOLD, C = (1.0, .55, .12), .52                                     # C: how high the middle of the foe is
    LIGHT, BACK = [(0.0, WHITE), (.60, PINK), (.74, CRIM), (.93, WINE)], [(0.0, PINK), (.45, CRIM), (.80, WINE)]
    GLINT, HALO = burst('glint', 4, .03, LIGHT, 1, 2.5), disc('halo', CRIM, 1.4)
    # Each time she goes through: (first picture, slope of the cut, its height, which way she runs, how it bends)
    CUTS = [(1, -.10, .50, 1, .10), (10, .50, .62, -1, -.16), (17, -.62, .60, 1, .18), (23, 1.12, .66, -1, -.20)]
    SCAR = [[lens(f'scar{i}{j}', 3.9 - .2 * i, w, b, LIGHT, 3 + i) for j, w in enumerate((.085, .016))] for i, (_, _, _, _, b) in enumerate(CUTS)]

    if VAR == 'cuts':
        MOON = [arc(f'm{i}', 1.75, a, b, w, 11 + i) for i, (a, b, w) in enumerate(((-.70, .72, .46), (-.74, .76, .50), (-.72, .70, .46), (-.80, .78, .54)))]
        ECHO = [arc(f'e{i}', 1.90, -.52, .60, .06, 21 + i) for i in range(4)]
        STAR = [burst(f'st{i}', 9, .30, LIGHT, 6 + i) for i in range(4)]
        DASH = [sliver(f'd{i}', .8) for i in range(4 * 12)]
        lines = [(rng.uniform(-.55, .55), rng.uniform(-1.6, 1.3), rng.uniform(.5, 1.3), rng.choice((0, 0, 1, 1, 2)), rng.uniform(.5, 1.3)) for _ in DASH]
        BIT = [sliver(f'b{i}') for i in range(4 * 14)]
        fly = [(rng.gauss(0, .5), rng.uniform(.5, 1.9), rng.choice((1, 1, 2, 3)), rng.randint(6, 12), rng.uniform(.6, 1.4)) for _ in BIT]

        def frame(t):
            for i, (t0, ang, z, way, bend) in enumerate(CUTS):
                q = t - t0
                if q < 0: continue
                flip = (0, 0) if way > 0 else (math.pi, 0)
                # The crescent of the blade, as tall as three fighters: it crosses the foe, hangs, and is eaten from its tail
                if q <= 9:
                    x = way * (-1.35 + .16 * eo(q / 6) + (.0 if q else -.55))
                    place(MOON[i], pos=(x * math.cos(ang) * 1.0, z + x * math.sin(ang)), ang=ang + flip[0], s=(.92, 1.0, 1.03, 1.05, 1.06, 1.07, 1.08, 1.08, 1.09, 1.09)[q], y=-.05 - .03 * i)
                    setp(MOON[i], head=(.72, 1.01)[min(q, 1)], ero=-.6 if q < 2 else -.45 + 2.0 * clamp01((q - 1) / 8.5), cool=(0, 0, .7, 1)[min(q, 3)], scroll=.22 * q)
                if 1 <= q <= 7:
                    x = way * (-1.35 + .20 * eo(q / 5))
                    place(ECHO[i], pos=(x * math.cos(ang), z + x * math.sin(ang)), ang=ang + flip[0], s=1.02, y=-.06 - .03 * i); setp(ECHO[i], head=1.01, ero=-.6 + 2.0 * clamp01((q - 2) / 5), cool=0, scroll=.2 * q)
                # The cut itself, right through the foe and out of the picture: white, then a thin red scar that stays and beats
                big, thin = SCAR[i]
                if q <= 5: place(big, pos=(0, z), ang=ang, s=(1.15, 1.0, 1.02, 1.03, 1.04, 1.04)[q], sy=(.5, 1.5, 1.2, .8, .45, .18)[q], y=-.3 - .02 * i); setp(big, gash=float(q >= 2), cool=clamp01((q - 3) / 3))
                if q >= 2:
                    beat = .5 + .5 * math.sin(1.3 * t + i)
                    place(thin, pos=(0, z), ang=ang, s=.80, sy=.75 + .35 * beat + (1.6 * clamp01((t - 35) / 4)), y=-.28 - .02 * i); setp(thin, cool=.55 * (1 - beat) * (t < 36))
                if q <= 4: place(HALO, pos=(0, z), s=1.5 + .1 * q, y=.6); setp(HALO, op=.55 * (1 - q / 5))
                if q <= 2: place(GLINT, pos=(0, z), ang=ang, s=(1.5, 2.1, 1.0)[q], sy=(.9, .7, .25)[q], y=-.7)
                if q <= 4: place(STAR[i], pos=(0, z), ang=ang + .2, s=(.6, .85, .92, .97, 1.0)[q], y=-.2); setp(STAR[i], inner=(-1, -1, .4, .78, 1.0)[q], cool=(0, 0, .1, .5, .9)[q])
                for n in range(12):                                    # the wind of her rush: long dark and red needles
                    ob, (dz, x0, far, late, w) = DASH[12 * i + n], lines[12 * i + n]
                    j = q - late
                    if not 0 <= j < 6: continue
                    x = way * (x0 + far * eo((j + 1) / 5))
                    place(ob, pos=(x, z + dz * 1.1), ang=.03 * dz + (0 if way > 0 else math.pi), s=.55 * w * (1 - j / 6) + .02, sy=.040 * w * (1 - j / 6), y=-.4)
                    setp(ob, col=(CRIM, (0, 0, 0), WHITE, CRIM)[n % 4], k=(3.2, 0, 5, 3.2)[n % 4], op=1)
                for n in range(14):                                    # what the blade throws off, along the cut
                    ob, (a, far, late, life, w) = BIT[14 * i + n], fly[14 * i + n]
                    j = q - late
                    if not 0 <= j < life: continue
                    f, a = j / life, a + ang + (0 if way > 0 else math.pi)
                    r = far * eo(f + .15)
                    place(ob, pos=(r * math.cos(a), z + r * math.sin(a) - .35 * f * f), ang=a, s=(.17 if j < 2 else .08) * w * (1 - .5 * f), sy=.032 * w * (1 - f), y=-.6)
                    setp(ob, col=(WHITE, GOLD, CRIM, PINK)[n % 4], k=6 - 4 * f, op=1)

    else:
        def crack(name, L, w, seed):
            """A split that runs along the floor: a jagged line with splinters, thin at its end. UV.x across, UV.y along."""
            r2, vs, uvs, fs = random.Random(seed), [], [], []

            def limb(p, a, L, w, n, u0, u1):
                a0, first, forks = a, len(vs), []
                for i in range(n + 1):
                    f = i / n
                    hw = w * (1 - f) ** .8 * r2.uniform(.65, 1.2) + .003
                    nx, nz = -math.sin(a), math.cos(a)
                    for v in (-1, 0, 1): vs.append((p[0] + nx * hw * v, 0, p[1] + nz * hw * v)); uvs.append((abs(v), u0 + (u1 - u0) * f))
                    if i:
                        k = first + 3 * (i - 1)
                        fs.extend(((k, k + 3, k + 4, k + 1), (k + 1, k + 4, k + 5, k + 2)))
                    if n > 6 and 0 < i < n - 1 and r2.random() < .55: forks.append((p, a0 + r2.choice((-1, 1)) * r2.uniform(.5, 1.1), u0 + (u1 - u0) * f, 1 - f))
                    a = a0 + (-1) ** i * r2.uniform(.2, .75)
                    p = (p[0] + math.cos(a) * L / n, p[1] + math.sin(a) * L / n)
                return forks
            for p, a, u, k in limb((0, 0), 0, L, w, 13, 0, 1): limb(p, a, L * .24 * (.4 + k), w * .5 * (.3 + k), 4, u, min(1, u + .2))
            return mk(name, vs, fs, uvs, kit.cel_mat(name, [(0.0, WHITE), (.38, PINK), (.58, CRIM), (.86, WINE)], seed))

        def slab(name, seed):
            """A piece of the floor: a dark stone with a red-hot edge."""
            r2, n = random.Random(seed), 6
            ring = [(math.tau * i / n + r2.uniform(-.3, .3), r2.uniform(.55, 1.0)) for i in range(n)]
            vs = [(0, 0, 0)] + [(k * r * math.cos(a), 0, k * r * math.sin(a) * .7) for k in (.72, 1.0) for a, r in ring]
            uvs = [(0, 0)] + [(.5, 0)] * n + [(1, 0)] * n
            fs = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)] + [(1 + i, 1 + n + i, 1 + n + (i + 1) % n, 1 + (i + 1) % n) for i in range(n)]
            return mk(name, vs, fs, uvs, kit.cel_mat(name, [(0.0, (.035, .012, .022)), (.45, (.09, .02, .035)), (.74, CRIM), (.88, PINK)], seed))

        T0 = 2                                                         # the picture the blade lands
        FLOOR = kit.bpy.data.objects.new('floor', None); kit.sc.collection.objects.link(FLOOR); FLOOR.rotation_euler.x = math.radians(-74)
        SPLIT = [crack(f'c{i}', L, w, 3 + i) for i, (L, w) in enumerate(((2.9, .20), (2.7, .20), (1.5, .11), (1.4, .10), (1.2, .09)))]
        TURN = (0.05, math.pi - .07, .95, 2.35, -1.2)
        STAR = [burst('s0', 13, .30, LIGHT, 6), burst('s1', 15, .24, BACK, 7, 1.5)]
        FLAT = burst('s2', 13, .26, LIGHT, 9)
        for ob in SPLIT + [FLAT]: ob.parent = FLOOR
        DROP = [lens('drop0', 3.4, .15, .04, LIGHT, 5), lens('drop1', 2.6, .035, .03, BACK, 6), lens('drop2', 2.2, .028, -.03, BACK, 7)]
        WALL = [(arc(f'w{i}', r, a0, a0 + d, w, 31 + i), x, t0) for i, (r, a0, d, w, x, t0) in
                enumerate(((1.15, .10, 1.35, .30, .25, 0), (1.15, 3.04, -1.35, .30, -.25, 0), (1.45, .25, .85, .14, .45, 1), (1.45, 2.89, -.85, .14, -.45, 1), (.95, 1.05, .9, .10, .0, 2)))]
        ROCK = [slab(f'r{i}', i) for i in range(13)]
        toss = [(rng.uniform(-1.7, 1.7), rng.uniform(.5, 1.9), rng.uniform(.07, .19), rng.uniform(-3, 3), rng.randint(0, 3)) for _ in ROCK]
        BOLT = [(bolt(f'b{i}{j}', 1.0, 10 * i + j), i, j) for i in range(5) for j in (0, 1)]
        BIT = [sliver(f's{i}') for i in range(60)]
        fly = [(rng.uniform(.12, math.pi - .12), rng.uniform(.7, 2.7), rng.choice((0, 0, 1, 2, 3)), rng.randint(8, 18), rng.uniform(.7, 1.7)) for _ in BIT]

        def frame(t):
            if t < T0 + 4:                                             # her fall: a line of light from the top of the screen to the floor
                for i, ob in enumerate(DROP):
                    j = t - (i > 0)
                    if not 0 <= j <= 5: continue
                    place(ob, pos=((-.06, -.22, .12)[i], (1.75, 1.6, 1.5)[i]), ang=math.pi / 2 + .05, s=(.8, 1.0, 1.0, 1.0, .9, .7)[j], sy=(.5, 1.0, 1.6, .9, .45, .15)[j], y=-.5); setp(ob, gash=float(i == 0 and j >= 3), cool=clamp01((j - 3) / 3))
            for i, (_, ang, z, _, _) in enumerate(CUTS):               # the four scars swell and burst
                q = t - T0 - i
                if q <= 5: place(SCAR[i][q >= 0], pos=(0, z), ang=ang, s=.80, sy=1.9 if q < 0 else (6, 9, 7, 5, 3, 1.2)[q], y=-.3 - .02 * i); setp(SCAR[i][q >= 0], cool=0 if q < 2 else (q - 1) / 5, gash=0.0)
                if q < 0: SCAR[i][0].hide_render = True; place(SCAR[i][1], pos=(0, z), ang=ang, s=.80, sy=2.2, y=-.3)
            q = t - T0
            if q < 0: return
            if q < 9: place(HALO, pos=(0, .7), s=2.0 + .12 * q, y=.6); setp(HALO, op=.75 * (1 - q / 9))
            if q < 3: place(GLINT, pos=(0, .35), ang=.06, s=(2.6, 2.9, 1.5)[q], sy=(2.0, 1.4, .5)[q], y=-.7)
            if q <= 7:
                place(STAR[0], pos=(0, C), s=(1.0, 1.55, 1.70, 1.78, 1.84, 1.88, 1.91, 1.93)[q], ang=.2, y=-.1); setp(STAR[0], inner=(-1, -1, .0, .28, .52, .74, .92, 1.02)[q], cool=(0, 0, 0, .1, .3, .6, .8, 1)[q])
                place(STAR[1], pos=(0, C), s=(1.2, 1.85, 2.05, 2.15, 2.2, 2.24, 2.27, 2.3)[q], ang=-.1, y=.1); setp(STAR[1], inner=(-1, -1, -.2, .22, .5, .75, .92, 1.02)[q])
                place(FLAT, s=(1.4, 2.1, 2.3, 2.4, 2.46, 2.5, 2.53, 2.55)[q], y=.02); setp(FLAT, inner=(-1, -1, .1, .4, .65, .85, 1.0, 1.1)[q], cool=(0, 0, 0, .3, .6, .9, 1, 1)[q])
            for i, ob in enumerate(SPLIT):                             # the floor opens to both sides, glows, goes dark
                j = q - (i > 1)
                if j < 0: continue
                close = clamp01((q - 13) / 10)
                place(ob, ang=TURN[i], s=1.0, sy=(1.35, 1.2, 1.0)[min(j, 2)] * (1 - close) + .001, y=-.03)
                setp(ob, head=.35 + .70 * eo((j + 1) / 5), cool=clamp01((q - 8) / 8), inner=-1 if q < 14 else -.4 + 1.6 * close)
            for ob, x, t0 in WALL:                                     # two walls of red thrown up
                j = q - t0
                if 0 <= j <= 11: place(ob, pos=(x * (1 + 2.2 * eo(j / 9)), -.10), s=.70 + .60 * eo((j + 1) / 7), sy=.80 + .75 * eo((j + 1) / 7), y=-.05); setp(ob, head=(.60, 1.01)[min(j, 1)], ero=-.6 if j < 2 else -.45 + 2.0 * clamp01((j - 1) / 10), cool=(0, 0, .5, 1)[min(j, 3)], scroll=.18 * j)
            for i, (ob, (x, h, s, spin, t0)) in enumerate(zip(ROCK, toss)):
                f = (q - t0) / 17
                if not 0 <= f < 1: continue
                place(ob, pos=(x * (.55 + .75 * f), 4 * h * f * (1 - f) + .03), ang=spin * f * 1.6 + i, s=s * (1 - max(0, f - .8) * 4), y=-.55); setp(ob, cool=0.0)
            for ob, i, j in BOLT:
                if q > 8 or (q + i) % 2 != j or (q > 4 and (i + q) % 3 == 0): continue
                a = (.35, 1.05, 1.62, 2.15, 2.85)[i]
                place(ob, pos=((.35 + .08 * q) * math.cos(a), .3 + (.35 + .08 * q) * math.sin(a)), ang=a, s=1.35 + .06 * q, sy=1.7 - .15 * q, y=-.4); setp(ob, col=WHITE if q < 2 else GOLD if q < 5 else CRIM, k=5, op=1)
            for i, (ob, (a, far, t0, life, w)) in enumerate(zip(BIT, fly)):
                j = q - t0
                if not 0 <= j < life: continue
                f = j / life
                r = far * eo(f * .9 + .2)
                place(ob, pos=(r * math.cos(a), .1 + r * math.sin(a) - .55 * f * f), ang=a, s=(.24 if j < 2 else .11) * w * (1 - .5 * f), sy=.038 * w * (1 - f), y=-.6)
                setp(ob, col=(0, 0, 0) if i % 6 == 5 else (WHITE, GOLD, CRIM, PINK)[i % 4], k=0 if i % 6 == 5 else 6 - 4 * f, op=1)


def draw(t):
    for o in kit.sc.collection.objects:
        if o.type == 'MESH': o.hide_render = True
    frame(t)


if os.environ.get('ONLY'):                                             # a quick look at some pictures
    pick = [int(x) for x in os.environ['ONLY'].split(',')]
    kit.write_sheet(VAR, SHEET, len(pick), lambda n: draw(pick[n]), W, H, OX, OZ)
else:
    kit.write_sheet(VAR, SHEET, NF, draw, W, H, OX, OZ)
    if VAR == 'great':                                                 # as slow as her drawings
        with open(SHEET + '.line') as f: line = f.read().split()
        with open(SHEET + '.line', 'w') as f: f.write(' '.join(line[:7] + ['20'] + line[8:]) + '\n')
