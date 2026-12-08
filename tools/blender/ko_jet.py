# Clash Horizon - the KO jet, Blender (yoyo, 8 Dec: "no explosion", "like Smash Bros", better than the broken glass).
# Where a fighter leaves the screen, a column of light shoots in from that edge like a brush stroke: a white-hot core,
# a streaky body that splits into bristles at its tip, thin broken arcs at the edge, ink flecks flying in. Then the
# stroke leaves the edge, erodes into streaks and its dim residue drifts inward. No round blast.
# Brief (effekseer-vfx method, frames at 30 fps):
#   f0 contact: a thin flare along the edge, the jet already a third in.  f1-2 the jet reaches full length (ease-out).
#   f3-6 body: hold, the streaks flow inward.  f6-14 the base lets go of the edge and the stroke shoots in, eroding.
#   f6-21 residue: dim alpha streaks drift on.  Flecks f1-18 burst fast, then hang.  f23 empty (held by the game).
#   Values: core 1.0 (white-hot after the game's additive pass), body ~0.5, bristles ~0.8, residue dark (alpha).
#   Avoid: round explosion, perfect rings, glowing balls, cones, constant-speed particles.
# White only: the game tints it in the fighter's colour and adds it again in white. 24 frames of 700x720 at 30 fps,
# the screen edge at the bottom (anchor 350, 700), inward is up (the game turns it by quarter turns).
# Usage: blender -b -P ko_jet.py -- <out_dir> [samples]   (env CH_FRAMES=1,3 renders only those frames;
#        CH_PASS=core renders the white-hot core pass, sheet fx_pfx_ko_jet_core)
# Writes out_dir/fNN.png (straight RGBA, glow baked like post_ko.py) and out_dir/sheet.png (the game strip).
import bpy, sys, os, math, random
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
SAMPLES = int(argv[1]) if len(argv) > 1 else 16
W, H, N = 700, 720, 24
AX, AY = 350, 700
L = 6.4  # the jet's length (640 px)
rnd = random.Random(11)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.device = 'CPU'
sc.cycles.samples = SAMPLES
sc.cycles.use_denoising = False
sc.cycles.max_bounces = 0
sc.cycles.transparent_max_bounces = 64
sc.render.film_transparent = True
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = W, H, 100
sc.view_settings.view_transform = 'Standard'
sc.view_settings.look = 'None'
ims = sc.render.image_settings
ims.file_format = 'OPEN_EXR'
ims.color_mode = 'RGBA'
ims.color_depth = '32'
wd = bpy.data.worlds.new("Noir")
sc.world = wd
bg = wd.node_tree.nodes.get('Background') or wd.node_tree.nodes.new('ShaderNodeBackground')
bg.inputs['Strength'].default_value = 0.0

cam = bpy.data.cameras.new("Camera")
cam.type = 'ORTHO'
cam.sensor_fit = 'VERTICAL'
cam.ortho_scale = H / 100
co = bpy.data.objects.new("Camera", cam)
sc.collection.objects.link(co)
co.location = ((W / 2 - AX) / 100, -20, (AY - H / 2) / 100)
co.rotation_euler = (math.pi / 2, 0, 0)
sc.camera = co


# --- node helpers ------------------------------------------------------------------------------------------
class Tree:
    def __init__(self, name):
        self.m = bpy.data.materials.new(name)
        self.nt = self.m.node_tree
        for n in list(self.nt.nodes):
            self.nt.nodes.remove(n)
        self.p = {}

    def node(self, kind, **kw):
        n = self.nt.nodes.new(kind)
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def put(self, sock, v):
        if isinstance(v, (int, float)):
            sock.default_value = v
        else:
            self.nt.links.new(v, sock)

    def math(self, op, a, b=0.0):
        n = self.node('ShaderNodeMath', operation=op)
        self.put(n.inputs[0], a)
        self.put(n.inputs[1], b)
        return n.outputs[0]

    def param(self, key, v):
        n = self.node('ShaderNodeValue')
        n.outputs[0].default_value = v
        self.p[key] = n.outputs[0]
        return n.outputs[0]

    def ramp(self, x, a, b, lo=0.0, hi=1.0):
        """Smoothstep x from [a, b] to [lo, hi] (a, b may be sockets)."""
        n = self.node('ShaderNodeMapRange', interpolation_type='SMOOTHSTEP')
        self.put(n.inputs['Value'], x)
        self.put(n.inputs['From Min'], a)
        self.put(n.inputs['From Max'], b)
        n.inputs['To Min'].default_value, n.inputs['To Max'].default_value = lo, hi
        return n.outputs['Result']

    def uv(self):
        tc = self.node('ShaderNodeTexCoord')
        s = self.node('ShaderNodeSeparateXYZ')
        self.nt.links.new(tc.outputs['UV'], s.inputs[0])
        return s.outputs['X'], s.outputs['Y']

    def noise(self, x, y, z, scale=1.0, detail=2.0, rough=0.5, dist=0.0):
        c = self.node('ShaderNodeCombineXYZ')
        for i, v in enumerate((x, y, z)):
            self.put(c.inputs[i], v)
        n = self.node('ShaderNodeTexNoise')
        self.nt.links.new(c.outputs[0], n.inputs['Vector'])
        n.inputs['Scale'].default_value = scale
        n.inputs['Detail'].default_value = detail
        n.inputs['Roughness'].default_value = rough
        n.inputs['Distortion'].default_value = dist
        return n.outputs['Fac']

    def light(self, strength, grey=1.0):
        """Additive white light (emission over a transparent surface: no alpha of its own)."""
        e = self.node('ShaderNodeEmission')
        e.inputs['Color'].default_value = (grey, grey, grey, 1)
        self.put(e.inputs['Strength'], strength)
        t = self.node('ShaderNodeBsdfTransparent')
        a = self.node('ShaderNodeAddShader')
        o = self.node('ShaderNodeOutputMaterial')
        self.nt.links.new(e.outputs[0], a.inputs[0])
        self.nt.links.new(t.outputs[0], a.inputs[1])
        self.nt.links.new(a.outputs[0], o.inputs['Surface'])

    def ink(self, cover, grey):
        """Alpha-blended dim grey: covers by 'cover' (the game tints it darker than the light)."""
        e = self.node('ShaderNodeEmission')
        e.inputs['Color'].default_value = (grey, grey, grey, 1)
        e.inputs['Strength'].default_value = 1.0
        t = self.node('ShaderNodeBsdfTransparent')
        mx = self.node('ShaderNodeMixShader')
        self.put(mx.inputs['Fac'], cover)
        o = self.node('ShaderNodeOutputMaterial')
        self.nt.links.new(t.outputs[0], mx.inputs[1])
        self.nt.links.new(e.outputs[0], mx.inputs[2])
        self.nt.links.new(mx.outputs[0], o.inputs['Surface'])


def strip(name, length, hw, n=48, mat=None, axis_x=False):
    """A flat ribbon along +z from (0,0,0) (+x if axis_x), half-width hw(t); u across 0-1, v along 0-1."""
    verts, uvs, faces = [], [], []
    for i in range(n + 1):
        t = i / n
        w = hw(t)
        for s in (-1, 1):
            verts.append((s * w, 0, t * length) if not axis_x else (t * length, 0, s * w))
            uvs.append(((s + 1) / 2, t))
    for i in range(n):
        a = 2 * i
        faces.append((a, a + 1, a + 3, a + 2))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    uvl = me.uv_layers.new(name="UV")
    for lp in me.loops:
        uvl.data[lp.index].uv = uvs[lp.vertex_index]
    if mat:
        me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    return ob


def curve(name, pts, radius, mat):
    cu = bpy.data.curves.new(name, 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = radius
    cu.bevel_resolution = 1
    sp = cu.splines.new('POLY')
    sp.points.add(len(pts) - 1)
    for i, p in enumerate(pts):
        sp.points[i].co = (p.x, p.y, p.z, 1)
        sp.points[i].radius = 1.0 - 0.85 * i / (len(pts) - 1)
    cu.materials.append(mat)
    ob = bpy.data.objects.new(name, cu)
    sc.collection.objects.link(ob)
    return ob


def show(ob, pts, lo, hi):
    """Shows only the part of a line between lo and hi (0-1): the rest folds onto the nearest shown point."""
    k = len(pts) - 1
    a, b = int(round(lo * k)), max(int(round(hi * k)), int(round(lo * k)) + 1)
    sp = ob.data.splines[0]
    for i in range(len(pts)):
        p = pts[min(max(i, a), b)]
        sp.points[i].co = (p.x, p.y, p.z, 1)


def ease_out(x, p=3):
    x = max(0.0, min(1.0, x))
    return 1 - (1 - x) ** p


def smooth(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def key(d, f):
    """Linear interpolation in a {frame: value} table, held at both ends."""
    ks = sorted(d)
    if f <= ks[0]:
        return d[ks[0]]
    for a, b in zip(ks, ks[1:]):
        if f <= b:
            return d[a] + (d[b] - d[a]) * (f - a) / (b - a)
    return d[ks[-1]]


# --- the stroke: core, body and residue share one material builder --------------------------------------------
def stream(name, across_pow, sa, sv, seed, residue=False):
    """Streaks along the stroke, flowing inward (flow), eroding (erode), shown between lo and hi along it."""
    T = Tree(name)
    u, v = T.uv()
    flow, erode = T.param('flow', 0.0), T.param('erode', 0.0)
    lo, hi, k = T.param('lo', 0.0), T.param('hi', 1.0), T.param('k', 1.0)
    # across: bright on the axis, falling to the edges (the drop's own taper does the rest)
    ac = T.math('POWER', T.math('SUBTRACT', 1.0, T.math('ABSOLUTE', T.math('SUBTRACT', T.math('MULTIPLY', u, 2.0), 1.0))), across_pow)
    # streaks: noise stretched along v, scrolled by flow
    nz = T.noise(T.math('MULTIPLY', u, sa), T.math('MULTIPLY', T.math('SUBTRACT', v, flow), sv), seed, scale=1.0, detail=3.0, rough=0.55, dist=0.4)
    st = T.ramp(nz, T.math('ADD', erode, 0.30), T.math('ADD', erode, 0.62))
    # the window along the stroke, with soft ends, and a tip that thins into streaks
    win = T.math('MULTIPLY', T.ramp(v, lo, T.math('ADD', lo, 0.08)), T.ramp(v, hi, T.math('SUBTRACT', hi, 0.06)))
    tip = T.ramp(v, 1.0, 0.55, 0.35, 1.0)
    val = T.math('MULTIPLY', T.math('MULTIPLY', ac, st), T.math('MULTIPLY', win, tip))
    if residue:
        T.ink(T.math('MINIMUM', T.math('MULTIPLY', val, k), 1.0), 0.3)
    else:
        T.light(T.math('MULTIPLY', val, k))
    return T


def drop(t, w0, p=0.8):
    """Half-width of the stroke: wide at the edge, tapering to a point inward, slightly swollen near the base."""
    return w0 * (1 - t) ** p * (1 + 0.25 * math.exp(-((t - 0.12) / 0.12) ** 2))


m_core = stream("Coeur", 1.6, 3.0, 1.4, 0.3)
m_body = stream("Corps", 0.9, 6.0, 1.1, 4.1)
m_res = stream("Reste", 0.8, 5.0, 0.9, 7.7, residue=True)
core = strip("Coeur", L, lambda t: drop(t, 0.2, 0.9), mat=m_core.m)
body = strip("Corps", L * 0.97, lambda t: drop(t, 1.05, 0.75), mat=m_body.m)
res = strip("Reste", L * 0.9, lambda t: drop(t, 0.95, 0.7), mat=m_res.m)
core.location.y, body.location.y, res.location.y = -0.3, -0.2, -0.1  # core in front

# --- bristles: thin strands fanning from the base, the brush's split tip ----------------------------------------
m_br = Tree("Soies")
m_br.light(m_br.param('k', 1.0), 1.0)
bristles = []
for i in range(13):
    x0 = rnd.uniform(-0.75, 0.75)
    ang = math.radians(x0 / 0.75 * 9 + rnd.uniform(-5, 5))  # outer strands lean out
    ln = L * rnd.uniform(0.5, 1.02)
    bend = rnd.uniform(-0.25, 0.25)
    pts = []
    for j in range(25):
        s = j / 24
        d = Vector((math.sin(ang), 0, math.cos(ang)))
        side = Vector((math.cos(ang), 0, -math.sin(ang)))
        pts.append(Vector((x0 * (1 - 0.6 * s), -0.4, 0)) + d * ln * s + side * bend * math.sin(math.pi * s))
    ob = curve("Soie%d" % i, pts, rnd.uniform(0.011, 0.026), m_br.m)
    bristles.append((ob, pts, rnd.uniform(0, 1.2), rnd.uniform(0.6, 1.0)))

# --- the contact flare along the edge, and thin broken arcs around the exit point ----------------------------
m_fl = Tree("Eclat")
u_, v_ = m_fl.uv()
fac = m_fl.math('MULTIPLY', m_fl.math('POWER', m_fl.math('SUBTRACT', 1.0, m_fl.math('ABSOLUTE', m_fl.math('SUBTRACT', m_fl.math('MULTIPLY', u_, 2.0), 1.0))), 3.0),
                m_fl.math('POWER', m_fl.math('SUBTRACT', 1.0, m_fl.math('ABSOLUTE', m_fl.math('SUBTRACT', m_fl.math('MULTIPLY', v_, 2.0), 1.0))), 2.2))
m_fl.light(m_fl.math('MULTIPLY', fac, m_fl.param('k', 0.0)))
flare = strip("Eclat", 7.6, lambda t: 0.11, n=8, mat=m_fl.m, axis_x=True)
flare.location = (-3.8, -0.5, 0.0)

m_arc = Tree("Arcs")
m_arc.light(m_arc.param('k', 0.0))
arcs = []
for a0, a1, rk in ((22, 64, 1.0), (98, 151, 0.86), (70, 92, 1.18), (160, 172, 0.7)):
    pts = [Vector((math.cos(math.radians(a0 + (a1 - a0) * j / 31)), -0.45, math.sin(math.radians(a0 + (a1 - a0) * j / 31)))) for j in range(32)]
    ob = curve("Arc%d" % a0, pts, 0.03, m_arc.m)
    arcs.append((ob, pts, rk))

# --- flecks: small light drops thrown inward, fast then hanging ---------------------------------------------
def fleck_mat(name):
    m = Tree(name)
    uf, vf = m.uv()
    fk = m.math('MULTIPLY', m.math('POWER', m.math('SUBTRACT', 1.0, m.math('ABSOLUTE', m.math('SUBTRACT', m.math('MULTIPLY', uf, 2.0), 1.0))), 1.5),
                m.math('POWER', vf, 1.5))
    m.light(m.math('MULTIPLY', fk, m.param('k', 3.0)))
    return m


m_fk, m_emb = fleck_mat("Gouttes"), fleck_mat("Braises")
flecks = []
for i in range(34):
    ob = strip("Goutte%d" % i, 1.0, lambda t: 0.5 * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.7, n=8, mat=m_fk.m)
    x0 = rnd.uniform(-0.8, 0.8)
    ang = math.radians(x0 / 0.8 * 16 + rnd.uniform(-8, 8))
    flecks.append(dict(ob=ob, p0=Vector((x0, -0.6, rnd.uniform(0.1, 1.2))), d=Vector((math.sin(ang), 0, math.cos(ang))),
                       dist=rnd.uniform(1.8, 5.4), t0=rnd.choice((1, 1, 2, 2, 3, 4, 5, 6)), life=rnd.uniform(8, 15),
                       w=rnd.uniform(0.025, 0.06), ln=rnd.uniform(0.25, 0.7)))
for d in flecks[::4]:  # 9 ember slivers outlive the jet and dim into its residue: the KO's tail (review: empty f33-f57)
    d['life'], d['ember'] = 22 - d['t0'], True
    d['w'], d['ln'] = d['w'] * 3.5, d['ln'] * 2.0  # big enough to read at the screen's edge
    d['ob'].data.materials[0] = m_emb.m


def state(f):
    # contact: the flare and the arcs
    m_fl.p['k'].default_value = key({0: 9.0, 1: 4.0, 2: 1.4, 3: 0.4, 4: 0.0}, f)
    flare.scale = (0.7 + 0.25 * f, 1, 1.0 - 0.15 * min(f, 4))
    flare.hide_render = f > 3
    m_arc.p['k'].default_value = key({1: 6.0, 3: 3.5, 6: 1.2, 8: 0.0}, f)
    for ob, pts, rk in arcs:
        r = rk * (0.7 + 2.0 * ease_out((f - 1) / 7))
        sp = ob.data.splines[0]
        cut = smooth((f - 3) / 5) * 0.5  # each arc eats itself from both ends
        for j, p in enumerate(pts):
            s = min(max(j / 31, cut), 1 - cut)
            q = pts[int(round(s * 31))]
            sp.points[j].co = (q.x * r, q.y, q.z * r, 1)
        ob.data.bevel_depth = 0.03 * (1 - 0.7 * smooth((f - 1) / 6))
        ob.hide_render = f < 1 or f > 7
    # the stroke shoots in, holds and flows, then lets go of the edge and erodes
    grow = key({0: 0.45, 1: 0.85, 2: 1.0}, f)  # the whole pointed stroke shoots in, not a window on it
    lo = 0.8 * smooth((f - 6) / 9) ** 1.4
    rise = 1.4 * smooth((f - 5) / 12)
    for T, ob, kk, er in ((m_core, core, key({0: 2.2, 2: 1.8, 5: 1.4, 9: 0.6, 13: 0.0}, f), key({0: -0.1, 6: -0.05, 13: 0.3}, f)),
                          (m_body, body, key({0: 0.42, 2: 0.38, 6: 0.3, 11: 0.13, 15: 0.0}, f), key({0: -0.05, 5: 0.0, 15: 0.38}, f))):
        T.p['hi'].default_value, T.p['lo'].default_value = 1.0, lo
        ob.scale.z = grow
        T.p['flow'].default_value = 0.045 * f
        T.p['erode'].default_value = er
        T.p['k'].default_value = kk
        ob.location.z = rise
        ob.hide_render = kk <= 0.0
    m_res.p['hi'].default_value = 1.0
    m_res.p['lo'].default_value = 0.25 + 0.45 * smooth((f - 8) / 14)
    m_res.p['flow'].default_value = 0.03 * f
    m_res.p['erode'].default_value = key({6: -0.15, 22: 0.22}, f)
    m_res.p['k'].default_value = key({5: 0.0, 8: 0.85, 14: 0.8, 20: 0.55, 22: 0.0}, f)
    res.location.z = 0.6 + 1.1 * ease_out((f - 6) / 17, 2)  # drifts out slowly and stays in frame
    res.hide_render = f < 6 or f > 22
    # bristles: reveal fast, then the base retracts toward the tip and they thin
    m_br.p['k'].default_value = key({1: 3.0, 4: 2.6, 9: 1.2, 15: 0.0}, f)
    for ob, pts, delay, sp_ in bristles:
        g = ease_out((f - delay) / 2.5)
        b0 = 0.85 * smooth((f - 6 - delay) / (8 * sp_))
        ob.hide_render = g <= 0.02 or b0 >= 0.84 or f > 15
        if not ob.hide_render:
            show(ob, pts, b0, g)
            ob.location.z = 1.2 * smooth((f - 5) / 10)
    # flecks: eased travel, stretched by their speed, fading out
    for d in flecks:
        a = (f - d['t0']) / d['life']
        ob = d['ob']
        ob.hide_render = a < 0 or a >= 1
        if ob.hide_render:
            continue
        pos = d['p0'] + d['d'] * d['dist'] * ease_out(a)
        speed = 3 * (1 - a) ** 2
        ob.location = pos - d['d'] * 0.0
        ob.rotation_euler = (0, -math.atan2(d['d'].x, d['d'].z), 0)
        ob.scale = (d['w'] * 2 * (1 - (0.4 if d.get('ember') else 0.5) * a), 1, d['ln'] * (0.3 + speed))
    m_fk.p['k'].default_value = 3.0
    m_emb.p['k'].default_value = key({0: 3.0, 12: 2.6, 18: 2.0, 22: 0.6}, f)


def glow_png(exr, png):
    """post_ko.py's glow, in Blender's own Python: straight RGBA PNG with the bloom baked in."""
    im = bpy.data.images.load(exr)
    px = np.array(im.pixels[:], dtype=np.float64).reshape(H, W, 4)[::-1]
    bpy.data.images.remove(im)
    P, a = px[..., :3], px[..., 3]
    lum = P.max(axis=2, keepdims=True)
    glow = sum(k * gblur(lum, s) for s, k in ((2.0, 0.45), (7, 0.3), (22, 0.2)))
    S = srgb(P + glow * 0.6)
    a = gblur(np.clip(a, 0, 1)[..., None], 0.6)[..., 0]
    al = np.maximum(a, np.minimum(1.0, S.max(axis=2) * 2.2))  # dim light keeps alpha and stays grey: the game's tint shows on the body, only the core reads white
    C = np.where(al[..., None] > 1e-4, S / np.maximum(al[..., None], 1e-4), 0)
    return np.dstack([np.clip(C, 0, 1), np.clip(al, 0, 1)])


def gblur(x, s):
    p = int(3 * s) + 1
    xp = np.pad(x, ((p, p), (p, p), (0, 0)))
    hh, ww = xp.shape[:2]
    fy = np.fft.fftfreq(hh)[:, None]
    fx = np.fft.rfftfreq(ww)[None, :]
    g = np.exp(-2 * (np.pi * s) ** 2 * (fx ** 2 + fy ** 2))
    return np.fft.irfft2(np.fft.rfft2(xp, axes=(0, 1)) * g[..., None], s=(hh, ww), axes=(0, 1))[p:-p, p:-p]


def srgb(x):
    x = np.clip(x, 0, 1)
    return np.where(x <= 0.0031308, 12.92 * x, 1.055 * np.power(x, 1 / 2.4) - 0.055)


def save_png(arr, path):
    h, w = arr.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.alpha_mode = 'STRAIGHT'
    im.pixels.foreach_set(arr[::-1].astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


os.makedirs(OUT, exist_ok=True)
CORE = os.environ.get("CH_PASS") == "core"
FRAMES = [int(x) for x in os.environ.get("CH_FRAMES", "").split(",") if x.strip()] or range(N)
done = {}
for f in FRAMES:
    exr = os.path.join(OUT, "f%02d.exr" % f)
    if f == N - 1:  # held by the game while the KO lasts
        done[f] = np.zeros((H, W, 4))
    else:
        state(f)
        if CORE:  # the white-hot pass: the core line, the contact light and the embers' hot hearts; the game adds it over the tinted body
            for ob in [body, res] + [b[0] for b in bristles] + [d['ob'] for d in flecks if not d.get('ember')]:
                ob.hide_render = True
        sc.frame_set(f + 1)
        sc.render.filepath = exr
        bpy.ops.render.render(write_still=True)
        done[f] = glow_png(exr, None)
        os.remove(exr)
    save_png(done[f], os.path.join(OUT, "f%02d.png" % f))
    print("IMAGE", f, flush=True)
if len(done) == N:  # the game strip: as many frames per row as fit under 8192 px
    cols = min(N, 8191 // W)
    rows = -(-N // cols)
    sheet = np.zeros((rows * H, cols * W, 4))
    for f, a in done.items():
        sheet[(f // cols) * H:(f // cols + 1) * H, (f % cols) * W:(f % cols + 1) * W] = a
    save_png(sheet, os.path.join(OUT, "sheet.png"))
    print("SHEET", cols, rows)
print("FIN", OUT)
