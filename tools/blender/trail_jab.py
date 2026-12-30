#!/usr/bin/env python3
"""Hakuen's katana trails (fx pfx_h01_a_<clip>: jabs, tilts, aerials, ledge and get-up attacks), swept by the blade's hilt and tip as measured on her clip.
Usage: blender -b -P tools/blender/trail_jab.py -- jab3 OUT.png [samples]
Writes the flipbook (bloom baked, straight RGBA, 60 fps) and prints its sheets.txt line. Needs no outside texture."""
import math, os, sys
import bpy
import numpy as np

# (anchor, keys, impact fx frames, frames): keys = blade (guard, tip) in sprite px, y down, on the wind-up, impact and end
# frames; the first frames stop at the impact blade, while that sprite frame shows.
JABS = {
    'jab': ((200, 301), [((226.3, 168.0), (206.3, 87.9)), ((283.3, 235.1), (359.2, 267.3)), ((267.0, 236.5), (336.0, 282.0))], 4, 17),  # end: hands halfway back, all the way hooks the trail
    'jab2': ((200, 301), [((253.5, 213.5), (335.9, 210.6)), ((268.2, 183.7), (343.5, 150.1)), ((264.2, 153.9), (307.9, 83.9))], 4, 17),  # from the frame before the impact: the wind-up is too low, it straightens the arc
    'jab3': ((128, 243), [((122.7, 82.5), (92.2, 7.0)), ((186.7, 142.4), (268.1, 139.6)), ((170.4, 186.5), (245.5, 218.0))], 3, 17),
}
G, A = (200, 301), (200, 331)  # clip canvas anchors: ground, air (aerials are drawn 30 px lower)
G4, A4 = (200, 360), (200, 390)  # batch 4's taller canvas


def flat(*arc, L=82.5):  # level cut seen from the side: ((hilt), degrees around her: 0 = foe, 90 = toward the camera, 180 = behind)
    return [((x, y), (x + L * math.cos(math.radians(a)), y + L * math.sin(math.radians(a)))) for (x, y), a in arc]


# Batch 2 (blades from pxa/h01/b2/work/keys4.py). Several cuts: (keys, impact fx frame, first fx frame, flattening).
# Impact 0: the drawing of the first hit frame already shows the end blade.
MOVES = {
    'ftilt': (G, [([((228.3, 182.7), (214.0, 101.5)), ((293.4, 231.2), (369.9, 200.3)), ((292.4, 239.8), (363.9, 281.0))], 0, 0, 1)]),
    'utilt': (G, [([((241.4, 245.3), (307.3, 295.0)), ((269.0, 177.4), (343.8, 142.6)), ((209.8, 115.9), (166.1, 45.9))], 0, 0, 1)]),
    'dtilt': (G, [(flat(((234.2, 239.2), 110), ((285.0, 262.0), 55), ((309.5, 271.8), 11)), 0, 0, 0.38)]),
    'nair': (A, [([((229.5, 182.6), (290.8, 127.4)), ((281.3, 162.3), (362.5, 148.0)), ((293.4, 186.8), (369.9, 217.7))], 8, 0, 1)]),
    'fair': (A, [([((198.0, 90.0), (176.6, 10.3)), ((263.9, 214.0), (327.1, 267.0)), ((232.1, 254.4), (222.1, 336.3))], 0, 0, 1)]),
    'ledgeattack': (G, [([((283.3, 196.3), (322.0, 123.5)), ((284.5, 202.0), (356.3, 161.4)), ((285.5, 206.8), (367.9, 211.1))], 0, 0, 1)]),  # middle: halfway, the drawn one pulls the hands back and hollows the arc
    'getupattack': (G, [([((260.0, 199.4), (334.8, 164.6)), ((283.0, 230.0), (364.7, 218.5)), ((300.4, 265.6), (382.5, 274.2))], 0, 0, 1),
                        (flat(((283.5, 266.1), 8), ((200.0, 270.0), 90), ((118.7, 271.7), 150)), 0, 5, 0.36)]),
    # Batch 4 air combos (400x460 clips, pxa/h01/b4/clips; blades measured on the drawings, usmash end raised by its import shift).
    'usmash': (G4, [([((238.0, 266.0), (295.0, 326.0)), ((280.5, 219.5), (333.8, 156.3)), ((220.5, 129.0), (221.8, 46.8))], 5, 0, 1)]),
    'uair': (A4, [(flat(((268.0, 250.0), 135), ((290.0, 252.0), 65), ((302.0, 252.5), 0)), 0, 0, 0.36)]),  # the cut seen after the blink
    'dair': (A4, [([((215.0, 165.0), (223.8, 83.0)), ((301.5, 246.0), (368.8, 197.5)), ((279.5, 301.0), (341.0, 356.3))], 0, 0, 1)]),
}
K = 170 / 156  # fx px per sprite px (sheets.txt: an fx pixel is height/170, her sprites' height/156)
PAD, N = 48, 96

argv = sys.argv[sys.argv.index('--') + 1:]
name, out = argv[0], os.path.abspath(argv[1])
if name in JABS: (ax, ay), keys, IMP, NF = JABS[name]; cuts = [(keys, IMP, 0, 1)]
else: (ax, ay), cuts = MOVES[name]; NF = 17 + max(c[2] for c in cuts)


def sweep(keys):
    ang = [math.atan2(t[1] - h[1], t[0] - h[0]) for h, t in keys]
    for i in (1, 2): ang[i] = ang[i - 1] + math.remainder(ang[i] - ang[i - 1], 2 * math.pi)  # the short way: jab 2 rises
    row = [(h[0], h[1], a, math.dist(h, t)) for (h, t), a in zip(keys, ang)]
    U = (ang[1] - ang[0]) / (ang[2] - ang[0])  # the impact's place along the arc
    return ang, row, U


def pose(u, ang, row, U):  # the parabola through the three keys: no kink at the impact
    if U > 0.85:  # too close to the end: the parabola overshoots the reach, so the hands ease out to the impact, then back
        k, e = (0, math.sin(math.pi / 2 * u / U)) if u < U else (1, 1 - math.cos(math.pi / 2 * (u - U) / (1 - U)))
        q = [a + (b - a) * e for a, b in zip(row[k], row[k + 1])]
        q[2] = ang[0] + (ang[2] - ang[0]) * u
        return q
    w = ((u - U) * (u - 1) / U, u * (u - 1) / (U * (U - 1)), u * (u - U) / (1 - U))
    return [sum(w[k] * row[k][j] for k in range(3)) for j in range(4)]


def ribbon(sw, q, r_out, wd):
    pts = []
    for i in range(N + 1):
        u = i / N
        x, y, a, L = pose(u, *sw)
        w = wd * math.sin(math.pi / 2 * min(1, u * 1.15)) ** 1.2 + 0.01  # thin tail, full at the blade
        pts += [((x + math.cos(a) * L * r - ax) * K / 100, (y + math.sin(a) * L * r * q - ay) * K / 100, u, v)
                for r, v in ((r_out - w, 0), (r_out, 1))]
    return pts


rib, when = {}, {}
for i, (keys, imp, t0, q) in enumerate(cuts):
    sw = sweep(keys)
    for k, late, tail, r_out, wd in (('main', 0, 0, 1.03, 0.6), ('echo', 2, 3, 1.15, 0.06)):
        rib[k, i] = ribbon(sw, q, r_out, wd); when[k, i] = (sw[2], imp, t0, late, tail)
xs = [p[0] * 100 for r in rib.values() for p in r]; ys = [p[1] * 100 for r in rib.values() for p in r]
x0, y0 = min(xs) - PAD, min(ys) - PAD
W, H = (math.ceil(max(xs) + PAD - x0) + 1) // 2 * 2, (math.ceil(max(ys) + PAD - y0) + 1) // 2 * 2

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = int(argv[2]) if len(argv) > 2 else 16
sc.cycles.use_denoising = False; sc.cycles.max_bounces = 0; sc.cycles.transparent_max_bounces = 16
sc.render.film_transparent = True
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.image_settings.file_format = 'OPEN_EXR'
sc.world = bpy.data.worlds.new('w')
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
cam.data.type = 'ORTHO'; cam.data.sensor_fit = 'HORIZONTAL'; cam.data.ortho_scale = W / 100
cam.location = ((x0 + W / 2) / 100, -10, -(y0 + H / 2) / 100); cam.rotation_euler = (math.pi / 2, 0, 0)
sc.collection.objects.link(cam); sc.camera = cam


def streaks():  # tileable noise stretched along the arc
    f = np.fft.fft2(np.random.default_rng(7).standard_normal((256, 256)))
    q = np.fft.fftfreq(256) * 256
    f *= np.exp(-(q[None, :] / 5) ** 2 - (q[:, None] / 28) ** 2)
    n = np.fft.ifft2(f).real
    n = np.argsort(np.argsort(n.ravel())).reshape(n.shape) / n.size  # flat histogram 0..1
    im = bpy.data.images.new('streaks', 256, 256, float_buffer=True); im.colorspace_settings.name = 'Non-Color'
    im.pixels.foreach_set(np.repeat(n[..., None], 4, -1).astype(np.float32).ravel()); im.update(); im.pack()
    return im


NOISE = streaks()
CRIM = (1.0, 0.04, 0.07, 1)


def material(nm):
    """u = tail to blade, v = inner to outer edge. Cel bands (deep crimson, crimson, pink, white-hot edge), eaten from the tail."""
    m = bpy.data.materials.new(nm); m.use_nodes = True
    nt = m.node_tree; Q, L = nt.nodes, nt.links; Q.clear()

    def op(o, a, b):
        x = Q.new('ShaderNodeMath'); x.operation = o
        for i, s in enumerate((a, b)):
            if isinstance(s, (int, float)): x.inputs[i].default_value = s
            else: L.new(s, x.inputs[i])
        return x.outputs[0]

    val = {}
    for k in ('head', 'ero', 'cool', 'scroll'):
        q = Q.new('ShaderNodeValue'); q.name = k; val[k] = q.outputs[0]
    tc = Q.new('ShaderNodeTexCoord'); sep = Q.new('ShaderNodeSeparateXYZ'); L.new(tc.outputs['UV'], sep.inputs[0])
    u, v = sep.outputs[0], sep.outputs[1]
    c = Q.new('ShaderNodeCombineXYZ')
    L.new(op('SUBTRACT', op('MULTIPLY', u, 1.0), val['scroll']), c.inputs[0]); L.new(op('MULTIPLY', v, 0.6), c.inputs[1])
    tx = Q.new('ShaderNodeTexImage'); tx.image = NOISE; tx.extension = 'REPEAT'; L.new(c.outputs[0], tx.inputs[0])
    n = tx.outputs['Color']
    a = op('MULTIPLY', op('LESS_THAN', u, val['head']), op('GREATER_THAN', op('ADD', u, op('MULTIPLY', n, 0.45)), val['ero']))
    a = op('MULTIPLY', a, op('GREATER_THAN', op('ADD', v, op('MULTIPLY', n, 0.55)), op('ADD', 0.42, op('MULTIPLY', val['ero'], 0.25))))
    hot = op('ADD', op('MULTIPLY', v, 0.72), op('MULTIPLY', n, 0.25))
    ramp = Q.new('ShaderNodeValToRGB'); L.new(hot, ramp.inputs[0]); cr = ramp.color_ramp; cr.interpolation = 'CONSTANT'
    cr.elements[0].color = (0.18, 0, 0.02, 1); cr.elements[1].position = 0.40; cr.elements[1].color = CRIM
    cr.elements.new(0.74).color = (1, 0.45, 0.42, 1); cr.elements.new(0.83).color = (1, 1, 1, 1)
    mix = Q.new('ShaderNodeMix'); mix.data_type = 'RGBA'
    L.new(val['cool'], mix.inputs['Factor']); L.new(ramp.outputs[0], mix.inputs[6]); mix.inputs[7].default_value = CRIM
    em = Q.new('ShaderNodeEmission'); L.new(mix.outputs[2], em.inputs[0]); L.new(op('ADD', 2.0, op('MULTIPLY', hot, 3.0)), em.inputs[1])
    mx = Q.new('ShaderNodeMixShader'); L.new(a, mx.inputs[0])
    L.new(Q.new('ShaderNodeBsdfTransparent').outputs[0], mx.inputs[1]); L.new(em.outputs[0], mx.inputs[2])
    L.new(mx.outputs[0], Q.new('ShaderNodeOutputMaterial').inputs[0])
    return m


mats = {}
for k, pts in rib.items():
    me = bpy.data.meshes.new(str(k))
    me.from_pydata([(x, 0, -y) for x, y, _, _ in pts], [], [(b, b + 2, b + 3, b + 1) for b in range(0, 2 * N, 2)])
    uv = me.uv_layers.new()
    for l in me.loops: uv.data[l.index].uv = pts[l.vertex_index][2:]
    mats[k] = material(str(k)); me.materials.append(mats[k])
    sc.collection.objects.link(bpy.data.objects.new(str(k), me))


def box(a, r, x):
    c = np.cumsum(np.pad(a, [(r + 1, r) if i == x else (0, 0) for i in range(3)]), axis=x)
    s = lambda i, j: tuple(slice(i, j) if q == x else slice(None) for q in range(3))
    return (c[s(2 * r + 1, None)] - c[s(0, -2 * r - 1)]) / (2 * r + 1)


def blur(a, r):
    for _ in range(3): a = box(box(a, r, 0), r, 1)
    return a


def tile(t):
    ease = lambda x: max(0.0, min(1.0, x)) ** 2
    s, n = 8, NF - max(c[2] for c in cuts)  # held, then eaten from the tail
    for k, (U, imp, t0, late, tail) in when.items():
        nt = mats[k].node_tree.nodes; f = t - t0
        head = -1 if f < 0 else U if f < imp else min(1.001, U + (1.001 - U) * (f - imp + 1) / 2)  # up to the impact blade, then on to the end
        for p, x in (('head', head), ('ero', -0.5 + 1.95 * ease((f + late - s) / (n - s - tail))), ('cool', max(0, min(1, (f - s) / 6))), ('scroll', 0.05 * f)):
            nt[p].outputs[0].default_value = x
    exr = out + '.exr'; sc.render.filepath = exr
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(exr); px = np.empty(W * H * 4, np.float32); im.pixels.foreach_get(px)
    bpy.data.images.remove(im); os.remove(exr)
    px = px.reshape(H, W, 4)[::-1]; rgb, a = px[..., :3], px[..., 3]
    hot = np.maximum(rgb - 1, 0)
    tot = rgb + 0.35 * blur(hot, 3) + 0.25 * blur(hot, 10)
    col = np.where(tot < 0.85, tot, 0.85 + 0.15 * (1 - np.exp(-(tot - 0.85) / 0.15)))
    al = np.clip(np.maximum(a, col.max(-1)), 0, 1)[..., None]
    al = np.where(al < 0.01, 0, al)
    return np.concatenate([np.clip(np.where(al > 0, col / np.maximum(al, 1e-4), 0), 0, 1) ** (1 / 2.2), al], -1)


cols = min(NF, 2048 // W); rows = -(-NF // cols)  # Unity imports at most 2048 px
big = np.zeros((rows * H, cols * W, 4), np.float32)
for t in range(NF):
    big[t // cols * H:(t // cols + 1) * H, t % cols * W:(t % cols + 1) * W] = tile(t)
im = bpy.data.images.new('s', cols * W, rows * H, alpha=True)
im.pixels.foreach_set(big[::-1].astype(np.float32).ravel()); im.filepath_raw = out; im.file_format = 'PNG'; im.save()
print('SHEETLINE fx pfx_h01_a_' + name, NF, W, H, round(-x0, 1), round(-y0, 1), 60, 0, 0, 0, 1, flush=True)
