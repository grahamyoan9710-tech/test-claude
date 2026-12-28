#!/usr/bin/env python3
"""Hakuen's katana M1 trail (fx pfx_h01_a_<jab>), swept by the blade's hilt and tip as measured on her clip.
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
K = 170 / 156  # fx px per sprite px (sheets.txt: an fx pixel is height/170, her sprites' height/156)
PAD, N = 48, 96

argv = sys.argv[sys.argv.index('--') + 1:]
name, out = argv[0], os.path.abspath(argv[1])
(ax, ay), keys, IMP, NF = JABS[name]
ang = [math.atan2(t[1] - h[1], t[0] - h[0]) for h, t in keys]
for i in (1, 2): ang[i] = ang[i - 1] + math.remainder(ang[i] - ang[i - 1], 2 * math.pi)  # the short way: jab 2 rises
row = [(h[0], h[1], a, math.dist(h, t)) for (h, t), a in zip(keys, ang)]
U = (ang[1] - ang[0]) / (ang[2] - ang[0])  # the impact's place along the arc


def pose(u):  # the parabola through the three keys: no kink at the impact
    if U > 0.85:  # too close to the end: the parabola overshoots the reach, so the hands ease out to the impact, then back
        k, e = (0, math.sin(math.pi / 2 * u / U)) if u < U else (1, 1 - math.cos(math.pi / 2 * (u - U) / (1 - U)))
        q = [a + (b - a) * e for a, b in zip(row[k], row[k + 1])]
        q[2] = ang[0] + (ang[2] - ang[0]) * u
        return q
    w = ((u - U) * (u - 1) / U, u * (u - 1) / (U * (U - 1)), u * (u - U) / (1 - U))
    return [sum(w[k] * row[k][j] for k in range(3)) for j in range(4)]


def ribbon(r_out, wd):
    pts = []
    for i in range(N + 1):
        u = i / N
        x, y, a, L = pose(u)
        w = wd * math.sin(math.pi / 2 * min(1, u * 1.15)) ** 1.2 + 0.01  # thin tail, full at the blade
        pts += [((x + math.cos(a) * L * r - ax) * K / 100, (y + math.sin(a) * L * r - ay) * K / 100, u, v)
                for r, v in ((r_out - w, 0), (r_out, 1))]
    return pts


rib = {'main': ribbon(1.03, 0.6), 'echo': ribbon(1.15, 0.06)}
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
    me = bpy.data.meshes.new(k)
    me.from_pydata([(x, 0, -y) for x, y, _, _ in pts], [], [(b, b + 2, b + 3, b + 1) for b in range(0, 2 * N, 2)])
    uv = me.uv_layers.new()
    for l in me.loops: uv.data[l.index].uv = pts[l.vertex_index][2:]
    mats[k] = material(k); me.materials.append(mats[k])
    sc.collection.objects.link(bpy.data.objects.new(k, me))


def box(a, r, x):
    c = np.cumsum(np.pad(a, [(r + 1, r) if i == x else (0, 0) for i in range(3)]), axis=x)
    s = lambda i, j: tuple(slice(i, j) if q == x else slice(None) for q in range(3))
    return (c[s(2 * r + 1, None)] - c[s(0, -2 * r - 1)]) / (2 * r + 1)


def blur(a, r):
    for _ in range(3): a = box(box(a, r, 0), r, 1)
    return a


def tile(t):
    ease = lambda x: max(0.0, min(1.0, x)) ** 2
    head = U if t < IMP else min(1.001, U + (1.001 - U) * (t - IMP + 1) / 2)  # up to the impact blade, then on to the end
    s = 8  # held, then eaten from the tail
    for k, late, span in (('main', 0, NF - s), ('echo', 2, NF - s - 3)):
        nt = mats[k].node_tree.nodes
        for p, x in (('head', head), ('ero', -0.5 + 1.95 * ease((t + late - s) / span)), ('cool', max(0, min(1, (t - s) / 6))), ('scroll', 0.05 * t)):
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
