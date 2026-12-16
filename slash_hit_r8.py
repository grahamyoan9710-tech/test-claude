# Clash Horizon - slash arc + heavy hit preview (yoyo, 15 Dec: GG / DBFZ / Genshin style, 3D arc mesh with a painted
# texture scrolling along it, white-hot core, crimson rim, ink accents, strong bloom; big hits add ground cracks and
# lightning). Preview only: renders frames over a backdrop with the bloom baked in, the game does not use it yet.
# Units: 1 = a fighter's height; camera centre = middle of the backdrop crop; attacker (Hakuen) faces -x.
# Usage: blender -b -P slash_hit.py -- <backdrop.png> <out_dir> [frames] [samples]
#   writes out_dir/fNN.png (backdrop + VFX + bloom), 960x540, 30 fps.
#        blender -b -P slash_hit.py -- sheet <hit|crack> <out.png> [samples]
#   game flipbook, bloom baked into straight RGBA: hit = the rotating burst (knockback toward +x, origin = the hit),
#   crack = the floor part of a big hit (origin = the floor point). Prints its sheets.txt line.
#        blender -b -P slash_hit.py -- sheet <jab|jab2|jab3> <out.png> [samples]
#   Hakuen's M1 swing trail (pfx_h01_a_<jab>): the same arc, traced from the blade's hilt and tip on her PixelLab
#   frames (wind-up, impact, end), played at her feet on the cut's first hitbox frame. Prints its sheets.txt line.
import math, os, random, sys
import bpy
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:]
MODE = argv[1] if argv[0] == 'sheet' else None
if MODE:
    SHEET = argv[2]
    OUT = os.path.splitext(SHEET)[0] + '_tmp'
    SAMPLES = int(argv[3]) if len(argv) > 3 else 16
    PXU = 100  # pixels per unit (a fighter's height)
    W, H = (320, 320) if MODE == 'hit' else (320, 180)
else:
    BG, OUT = argv[0], argv[1]
    NF = int(argv[2]) if len(argv) > 2 else 30
    SAMPLES = int(argv[3]) if len(argv) > 3 else 12
    W, H = 960, 540
TEX = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'tex')
os.makedirs(OUT, exist_ok=True)

CRIM = (1.0, 0.04, 0.07)
DEEP = (0.18, 0.0, 0.02)
GOLD = (1.0, 0.55, 0.12)
WHITE = (1.0, 1.0, 1.0)
INK = (0.0, 0.0, 0.0)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.samples = SAMPLES
sc.cycles.use_denoising = False
sc.cycles.max_bounces = 0
sc.cycles.transparent_max_bounces = 64
sc.render.film_transparent = True
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.image_settings.file_format = 'OPEN_EXR'
sc.view_settings.view_transform = 'Standard'
sc.world = bpy.data.worlds.new('w')

# perspective camera, long lens: the plane y=0 spans 6.4 units across (1 unit = 150 px)
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
cam.data.lens = 85
cam.data.sensor_width = 36
dist = 6.4 * 85 / 36
cam.location = (0, -dist, 0)
cam.rotation_euler = (math.pi / 2, 0, 0)
sc.collection.objects.link(cam)
sc.camera = cam

_img = {}


def img(name):
    if name not in _img:
        _img[name] = bpy.data.images.load(os.path.join(TEX, f'T_{name}.png'))
    return _img[name]


def sprite_mat(tex, name):
    """Texture alpha x opacity -> emission colour x strength over transparent; params live on the material."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img(tex); t.extension = 'CLIP'
    op = nt.nodes.new('ShaderNodeValue'); op.name = 'op'
    mul = nt.nodes.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'
    nt.links.new(t.outputs['Alpha'], mul.inputs[0]); nt.links.new(op.outputs[0], mul.inputs[1])
    cl = nt.nodes.new('ShaderNodeMath'); cl.operation = 'MINIMUM'; cl.inputs[1].default_value = 1
    nt.links.new(mul.outputs[0], cl.inputs[0])
    em = nt.nodes.new('ShaderNodeEmission'); em.name = 'em'
    tr = nt.nodes.new('ShaderNodeBsdfTransparent')
    mx = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(cl.outputs[0], mx.inputs[0]); nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(em.outputs[0], mx.inputs[2])
    o = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(mx.outputs[0], o.inputs[0])
    return m


def quad(tex, w=1.0, h=1.0, base=False):
    """A camera-facing plane (XZ); base=True puts its pivot at the bottom edge (bolts, sparks grow from there)."""
    z0, z1 = (0, h) if base else (-h / 2, h / 2)
    me = bpy.data.meshes.new(tex)
    me.from_pydata([(-w / 2, 0, z0), (w / 2, 0, z0), (w / 2, 0, z1), (-w / 2, 0, z1)], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new()
    for i, c in enumerate([(0, 0), (1, 0), (1, 1), (0, 1)]):
        uv.data[i].uv = c
    ob = bpy.data.objects.new(tex, me)
    me.materials.append(sprite_mat(tex, tex))
    sc.collection.objects.link(ob)
    hide(ob)
    return ob


def hide(ob):
    ob.hide_render = True


def show(ob, pos, ang=0.0, s=1.0, op=1.0, col=WHITE, k=4.0, sy=None, tilt=None):
    """ang: radians in the screen plane, local +z toward (sin ang, cos ang)."""
    ob.hide_render = op <= 0.001
    ob.location = pos
    ob.rotation_euler = tilt if tilt else (0, ang, 0)
    ob.scale = (s, 1, s if sy is None else sy)
    nt = ob.active_material.node_tree
    nt.nodes['op'].outputs[0].default_value = op
    em = nt.nodes['em']
    em.inputs[0].default_value = (*col, 1)
    em.inputs[1].default_value = k


# ---------------------------------------------------------------- the arc: a 3D crescent ribbon
A0, A1 = math.radians(70), math.radians(235)  # sweep from up-behind, through the front (-x), to down-front
ARC_C = Vector((0.30, 0.0, -0.40))           # Hakuen's shoulder


def arc_mesh(R, Wd, name):
    n = 64
    vs, fs, uvs = [], [], []
    for i in range(n + 1):
        u = i / n
        a = A0 + (A1 - A0) * u
        w = Wd * math.sin(math.pi * min(1, u * 1.08)) ** 0.75 + 0.008
        y = -0.35 * (u - 0.5)  # a helix: the tail behind the body, the head toward the camera
        for r, v in ((R - w, 0.0), (R, 1.0)):
            vs.append((r * math.cos(a), y, r * math.sin(a)))
            uvs.append((u, v))
        if i:
            b = 2 * (i - 1)
            fs.append((b, b + 2, b + 3, b + 1))
    me = bpy.data.meshes.new(name)
    me.from_pydata(vs, [], fs)
    uv = me.uv_layers.new()
    for p in me.polygons:
        for li in p.loop_indices:
            uv.data[li].uv = uvs[me.loops[li].vertex_index]
    ob = bpy.data.objects.new(name, me)
    ob.location = ARC_C
    ob.rotation_euler = (math.radians(-18), math.radians(0), math.radians(14))
    sc.collection.objects.link(ob)
    ob.data.materials.append(arc_mat(name))
    return ob


def arc_mat(name):
    """u along the arc (0 tail .. 1 head), v across (0 inner .. 1 outer, the leading edge).
    alpha = (u < head) x eroded by scrolling streak noise from the tail x torn inner edge;
    colour = hard cel bands on v (deep crimson, crimson, white-hot edge), cooling to crimson."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; L = nt.links
    N.clear()

    def val(nm, v=0.0):
        x = N.new('ShaderNodeValue'); x.name = nm; x.outputs[0].default_value = v; return x

    def op(o, a, b, clamp=False):
        x = N.new('ShaderNodeMath'); x.operation = o; x.use_clamp = clamp
        for i, s in enumerate((a, b)):
            if isinstance(s, (int, float)): x.inputs[i].default_value = s
            else: L.new(s, x.inputs[i])
        return x.outputs[0]

    tc = N.new('ShaderNodeTexCoord')
    sep = N.new('ShaderNodeSeparateXYZ'); L.new(tc.outputs['UV'], sep.inputs[0])
    u, v = sep.outputs[0], sep.outputs[1]
    head, ero, cool, scroll = (val(k).outputs[0] for k in ('head', 'ero', 'cool', 'scroll'))
    # noise sampled along the arc, scrolling toward the head
    nu = op('SUBTRACT', op('MULTIPLY', u, 2.5), scroll)
    comb = N.new('ShaderNodeCombineXYZ'); L.new(nu, comb.inputs[0]); L.new(op('MULTIPLY', v, 0.6), comb.inputs[1])
    tx = N.new('ShaderNodeTexImage'); tx.image = img('NoiseStreak01'); tx.extension = 'REPEAT'
    L.new(comb.outputs[0], tx.inputs[0])
    n = N.new('ShaderNodeSeparateColor'); L.new(tx.outputs['Color'], n.inputs[0]); n = n.outputs[0]
    m_head = op('LESS_THAN', u, head)
    m_ero = op('GREATER_THAN', op('ADD', u, op('MULTIPLY', n, 0.45)), ero)
    m_in = op('GREATER_THAN', op('ADD', v, op('MULTIPLY', n, 0.55)), op('ADD', 0.42, op('MULTIPLY', ero, 0.25)))
    alpha = op('MULTIPLY', op('MULTIPLY', m_head, m_ero), m_in)
    # cel bands: the leading edge (v -> 1) and the fresh head are white-hot
    hot = op('ADD', op('MULTIPLY', v, 0.6), op('MULTIPLY', n, 0.45))
    hot = op('ADD', hot, op('MULTIPLY', op('GREATER_THAN', u, op('SUBTRACT', head, 0.12)), 0.18))
    ramp = N.new('ShaderNodeValToRGB'); L.new(hot, ramp.inputs[0])
    cr = ramp.color_ramp; cr.interpolation = 'CONSTANT'
    cr.elements[0].position = 0.0; cr.elements[0].color = (*DEEP, 1)
    cr.elements[1].position = 0.40; cr.elements[1].color = (*CRIM, 1)
    e = cr.elements.new(0.60); e.color = (1.0, 0.45, 0.42, 1)
    e = cr.elements.new(0.68); e.color = (1, 1, 1, 1)
    mixc = N.new('ShaderNodeMix'); mixc.data_type = 'RGBA'
    L.new(cool, mixc.inputs['Factor']); L.new(ramp.outputs[0], mixc.inputs[6]); mixc.inputs[7].default_value = (*CRIM, 1)
    em = N.new('ShaderNodeEmission'); L.new(mixc.outputs[2], em.inputs[0])
    L.new(op('ADD', 2.5, op('MULTIPLY', hot, 4.0)), em.inputs[1])
    tr = N.new('ShaderNodeBsdfTransparent')
    mx = N.new('ShaderNodeMixShader'); L.new(alpha, mx.inputs[0]); L.new(tr.outputs[0], mx.inputs[1]); L.new(em.outputs[0], mx.inputs[2])
    o = N.new('ShaderNodeOutputMaterial'); L.new(mx.outputs[0], o.inputs[0])
    return m


def set_arc(ob, head, ero, cool, scroll):
    nt = ob.active_material.node_tree.nodes
    for k, x in (('head', head), ('ero', ero), ('cool', cool), ('scroll', scroll)):
        nt[k].outputs[0].default_value = x
    ob.hide_render = head <= 0.0 or ero > 1.4


def arc_point(ob, u, r):
    a = A0 + (A1 - A0) * u
    return ob.matrix_world @ Vector((r * math.cos(a), -0.35 * (u - 0.5), r * math.sin(a))), a


R = 1.15
main = arc_mesh(R, 0.42, 'arc_main')
echo_o = arc_mesh(R + 0.16, 0.07, 'arc_echo_out')
echo_i = arc_mesh(R - 0.52, 0.05, 'arc_echo_in')


def clamp01(x):
    return max(0.0, min(1.0, x))


def eo(x):  # ease out
    x = clamp01(x); return 1 - (1 - x) ** 3


def ei(x):
    x = clamp01(x); return x * x


HEAD = [0.0, 0.42, 0.78, 1.0]  # the blade sweeps in 3 frames: contact on frame 2
C = 2
HIT = Vector((-0.80, -0.25, -0.50))
FLOOR = -1.05

# ---------------------------------------------------------------- pools
rng = random.Random(7)
glint = quad('Star01', 0.9, 0.9)
ink = [quad('Shard01', 0.16, 0.8, base=True) for _ in range(7)]
flash_c = quad('Impact01', 1.6, 1.6)
flash_r = quad('Impact01', 1.6, 1.6)
glow = quad('Glow01', 2.4, 2.4)
ring = quad('Ring01', 1.0, 1.0)
ring2 = quad('Ring01', 1.0, 1.0)
bolts = [quad('ArcStrand01', 0.35, 1.1, base=True) for _ in range(5)]
bolt_r = [quad('ArcStrand01', 0.55, 1.1, base=True) for _ in range(5)]
crack_c = quad('Crack01', 2.0, 2.0)
crack_r = quad('Crack01', 2.0, 2.0)
groundbolt = quad('ArcStrand01', 0.45, 1.0, base=True)
smoke = [quad('Smoke02', 0.7, 0.7) for _ in range(4)]
NSP = 48
sparks = [quad('Spark01', 0.07, 0.30) for _ in range(NSP)]
debris = [quad('Shard01', 0.09, 0.14) for _ in range(9)]

# spark sim: (pos, vel, born, life, colour, size)
sp = []
for i in range(14):  # along the blade, flung forward with the swing
    u = rng.uniform(0.25, 0.95)
    born = 1 + int(u * 2.2)
    sp.append(dict(u=u, born=born, life=rng.randint(6, 10), col=GOLD if i % 3 else WHITE, s=rng.uniform(0.7, 1.2), kind='blade'))
for i in range(34):  # from the hit, along the knockback (-x) in a wide cone
    a = math.pi + rng.uniform(-1.2, 1.2)
    spd = rng.uniform(0.12, 0.34)
    sp.append(dict(p=HIT.copy(), v=Vector((math.cos(a) * spd, 0, math.sin(a) * spd + 0.04)), born=C,
                   life=rng.randint(10, 20), col=WHITE if i % 4 == 0 else (GOLD if i % 2 else CRIM), s=rng.uniform(0.8, 1.5), kind='hit'))
deb = [dict(p=Vector((HIT.x + rng.uniform(-0.35, 0.35), -0.2, FLOOR)), v=Vector((rng.uniform(-0.07, 0.05), 0, rng.uniform(0.07, 0.16))),
            r=rng.uniform(0, 6), w=rng.uniform(-0.6, 0.6), s=rng.uniform(0.6, 1.4)) for _ in debris]
bolt_ang = {}


def step_sparks(t):
    for i, d in enumerate(sp):
        ob = sparks[i]
        age = t - d['born']
        if age < 0 or age >= d['life']:
            hide(ob); continue
        if d['kind'] == 'blade':
            if 'p' not in d:
                p, a = arc_point(main, d['u'], R + 0.02)
                tang = Vector((-math.sin(a), 0, math.cos(a)))
                d['p'] = p; d['v'] = tang * rng.uniform(0.10, 0.2) + Vector((math.cos(a), 0, math.sin(a))) * 0.04
        if age > 0:
            d['p'] += d['v']; d['v'] *= 0.80; d['v'].z -= 0.010
        f = age / d['life']
        sp_len = 0.6 + 6.0 * d['v'].length
        show(ob, d['p'], math.atan2(d['v'].x, d['v'].z), d['s'] * (1 - f * 0.6), 1 - ei(f), d['col'], 6.0, sy=d['s'] * sp_len * (1 - f * 0.5))


def frame(t):
    # --- anticipation: a glint where the blade starts
    if t <= 1:
        p, _ = arc_point(main, 0.02, R - 0.1)
        show(glint, p, 0.3, 0.7 - 0.3 * t, 1, WHITE, 8)
    else:
        hide(glint)
    # --- main arc: fast in, hold, eroded from the tail with a ragged edge, cooling to crimson
    head = HEAD[min(t, 3)]
    ero = -0.5 if t <= 3 else -0.5 + 1.75 * ei((t - 3) / 10)
    set_arc(main, head, ero, clamp01((t - 3) / 7), 0.18 * t)
    set_arc(echo_o, HEAD[max(0, min(t - 1, 3))] * 0.95, -0.5 if t <= 3 else -0.5 + 1.9 * ei((t - 3) / 7), clamp01((t - 2) / 5), 0.3 * t)
    set_arc(echo_i, HEAD[max(0, min(t - 1, 3))] * 0.85, -0.5 if t <= 4 else -0.5 + 1.9 * ei((t - 4) / 6), clamp01((t - 3) / 5), 0.25 * t)
    main.scale = (1, 1, 1)
    # --- ink: black slivers kicked off the leading edge
    for i, ob in enumerate(ink):
        u = 0.25 + 0.11 * i
        age = t - (1 + int(u * 2.2))
        if age < 0 or age > 6:
            hide(ob); continue
        p, a = arc_point(main, u, R + 0.04 + 0.05 * age)
        out = math.atan2(math.cos(a), math.sin(a))  # local +z along the outward normal
        show(ob, p, out + 0.5, 1.0 - age / 7, 1.0, INK, 0.0, sy=(1.2 - age / 6) * (0.6 + 0.15 * (i % 3)))
    # --- hit: re-struck flash star, crimson rim behind, a soft bloom burst
    age = t - C
    if 0 <= age <= 5:
        rot = rng.uniform(0, math.tau) if age % 2 == 0 or 'fr' not in bolt_ang else bolt_ang['fr']
        bolt_ang['fr'] = rot
        s = [1.35, 1.15, 0.9, 0.7, 0.45, 0.25][age]
        show(flash_r, HIT + Vector((0, 0.02, 0)), rot, s * 1.3, 1 - age / 5, CRIM, 6)
        show(flash_c, HIT, rot, s, 1 - age / 6, WHITE, 9)
    else:
        hide(flash_r); hide(flash_c)
    if 0 <= age <= 5:
        show(glow, HIT + Vector((0, 0.05, 0)), 0, 1.4 - 0.15 * age, (1 - age / 6) * 0.9, CRIM, 5)
    else:
        hide(glow)
    # --- shock rings, tilted in 3D (an ellipse), ease-out growth
    for k, ob in enumerate((ring, ring2)):
        a2 = age - 2 * k
        if 0 <= a2 <= 9:
            s = 0.3 + (2.4 - 0.7 * k) * eo(a2 / 9)
            show(ob, HIT, 0, s, (1 - a2 / 10) * (1 if k == 0 else 0.7), WHITE if a2 < 2 else CRIM, 5,
                 tilt=(math.radians(10), math.radians(-25), math.radians(62 + 20 * k)))
        else:
            hide(ob)
    # --- lightning: radial bolts re-struck every 2 frames, white core + crimson body
    for i in range(5):
        on = 0 <= age <= 9 and (age + i) % 3 != 2 and i < 5 - age // 3
        if not on:
            hide(bolts[i]); hide(bolt_r[i]); continue
        key = (i, age // 2)
        if key not in bolt_ang:
            bolt_ang[key] = math.radians(-90) + rng.uniform(-1.4, 1.4) + (i - 2) * 0.5  # mostly along the knockback
        a = bolt_ang[key]
        L = rng.uniform(0.8, 1.3)
        show(bolt_r[i], HIT, a, 1.0, 1 - age / 11, CRIM, 6, sy=L)
        show(bolts[i], HIT, a, 0.6, 1 - age / 11, WHITE, 9, sy=L)
    # --- ground: a bolt strikes down, the floor cracks white-hot then cools and fades
    ga = t - (C + 1)
    if 0 <= ga <= 3:
        show(groundbolt, Vector((HIT.x, -0.22, FLOOR)), 0, 1.0, 1 - ga / 4, WHITE, 9, sy=(HIT.z - FLOOR + 0.1))
    else:
        hide(groundbolt)
    if 0 <= ga <= 22:
        s = 0.8 + 0.6 * eo(ga / 3)
        f = clamp01((ga - 3) / 19)
        col = WHITE if ga < 2 else (GOLD if ga < 5 else CRIM)
        tilt = (math.radians(68), 0, 0)  # lies on the floor, seen at a grazing angle
        show(crack_r, Vector((HIT.x, -0.18, FLOOR + 0.01)), 0, s * 1.08, (1 - f) * 0.9, CRIM, 4, tilt=tilt)
        show(crack_c, Vector((HIT.x, -0.20, FLOOR + 0.01)), 0, s, (1 - ei(f)) * (1 if ga < 8 else 0.8), col, 7 * (1 - f) + 1, tilt=tilt)
    else:
        hide(crack_r); hide(crack_c)
    # --- debris: dark chunks thrown up from the crack
    for i, d in enumerate(deb):
        if ga < 0 or ga > 16 or d['p'].z < FLOOR - 0.05:
            hide(debris[i]); continue
        if ga > 0:
            d['p'] += d['v']; d['v'].z -= 0.014; d['r'] += d['w']
        show(debris[i], d['p'], d['r'], d['s'], 1.0, INK, 0.0)
    # --- dissipation: crimson-dark smoke wisps rise from the crack
    for i, ob in enumerate(smoke):
        sa = t - (C + 4 + 2 * i)
        if 0 <= sa <= 16:
            p = Vector((HIT.x + (i - 1.5) * 0.25, -0.1, FLOOR + 0.15 + 0.03 * sa))
            show(ob, p, 0.3 * (i - 1.5), 0.9 + 0.05 * sa, 0.8 * math.sin(math.pi * sa / 16), (0.2, 0.03, 0.04), 1.0)
        else:
            hide(ob)
    step_sparks(t)


# ---------------------------------------------------------------- post: bloom + composite over the backdrop
def load_px(path):
    im = bpy.data.images.load(path)
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32)
    im.pixels.foreach_get(a)
    a = a.reshape(im.size[1], im.size[0], 4)[::-1].copy()
    bpy.data.images.remove(im)
    return a


def box(a, r, ax):
    c = np.cumsum(np.pad(a, [(r + 1, r) if i == ax else (0, 0) for i in range(a.ndim)], mode='edge'), axis=ax)
    sl = lambda s, e: tuple(slice(s, e) if i == ax else slice(None) for i in range(a.ndim))
    return (c[sl(2 * r + 1, None)] - c[sl(0, -2 * r - 1)]) / (2 * r + 1)


def blur(a, r):
    for _ in range(3):
        a = box(box(a, r, 0), r, 1)
    return a


bg = None if MODE else load_px(BG)[..., :3]  # bpy gives byte images as sRGB values
bg_lin = None if MODE else bg ** 2.2


def post(exr, png):
    px = load_px(exr)
    rgb, a = px[..., :3], px[..., 3:4]  # premultiplied (Cycles, transparent film)
    lin = bg_lin * (1 - np.clip(a, 0, 1)) + rgb
    bright = np.maximum(rgb - 1.0, 0)
    bloom = 0.35 * blur(bright, 3) + 0.25 * blur(bright, 10) + 0.18 * blur(bright, 26)  # wide: never cut at the edges
    lin = lin + bloom
    sh = np.where(lin < 0.85, lin, 0.85 + 0.15 * (1 - np.exp(-(lin - 0.85) / 0.15)))  # soft shoulder, no hard clip
    out = np.clip(sh, 0, 1) ** (1 / 2.2)
    im = bpy.data.images.new('o', W, H, alpha=True)
    o4 = np.concatenate([out, np.ones_like(out[..., :1])], -1)[::-1].astype(np.float32).ravel()
    im.pixels.foreach_set(o4)
    im.filepath_raw = png
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def post_sheet(exr, mirror):
    px = load_px(exr)
    rgb, a = px[..., :3], px[..., 3]
    bright = np.maximum(rgb - 1.0, 0)
    tot = rgb + 0.35 * blur(bright, 3) + 0.25 * blur(bright, 10) + 0.18 * blur(bright, 26)
    col = np.where(tot < 0.85, tot, 0.85 + 0.15 * (1 - np.exp(-(tot - 0.85) / 0.15)))  # premultiplied, soft shoulder
    al = np.clip(np.maximum(a, col.max(-1)), 0, 1)
    st = np.where(al[..., None] > 1e-4, col / np.maximum(al[..., None], 1e-4), 0)
    o = np.concatenate([np.clip(st, 0, 1) ** (1 / 2.2), al[..., None]], -1)
    return o[:, ::-1] if mirror else o


# Hakuen's M1 trails, measured on her clips (256 px canvas, y down): (anchor, keys, swing sign per segment).
# keys: (hilt, tip) on the wind-up frame, the impact frame, the end frame; the blade turns the given way between them.
JABS = {
    'jab': ((127.0, 242.0), [((74, 101), (15, 18)), ((158, 194), (240, 231)), ((163, 187), (240, 230))], (1, 1)),
    'jab2': ((127.5, 244.0), [((96, 201), (14, 233)), ((160, 163), (231, 137)), ((162, 147), (198, 68))], (-1, -1)),
    'jab3': ((127.5, 244.0), [((94, 116), (68, 51)), ((161, 161), (247, 163)), ((152, 180), (223, 218))], (1, 1)),
}
if MODE in JABS:
    anchor, keys, sgn = JABS[MODE]
    K = 170.0 / 156.0  # fx px per sprite px (an fx sheet's px is height/170, her sprites' height/156)
    ang = [math.degrees(math.atan2(t[1] - h[1], t[0] - h[0])) for h, t in keys]
    d = [((ang[i + 1] - ang[i]) * s) % 360 * s for i, s in enumerate(sgn)]  # each segment turned the given way
    tot = sum(abs(x) for x in d)
    U_IMP = abs(d[0]) / tot

    def pose(u):  # hilt (sprite px), blade direction, length at u (0 wind-up .. U_IMP impact .. 1 end)
        i, f = (0, u / U_IMP) if u <= U_IMP else (1, (u - U_IMP) / (1 - U_IMP))
        (h0, t0), (h1, t1) = keys[i], keys[i + 1]
        h = Vector((h0[0] + (h1[0] - h0[0]) * f, h0[1] + (h1[1] - h0[1]) * f, 0))
        L = (Vector(t0) - Vector(h0)).length * (1 - f) + (Vector(t1) - Vector(h1)).length * f
        a = math.radians(ang[i] + d[i] * f)
        dr = Vector((math.cos(a), math.sin(a), 0))
        if dr.y > 0.05: L = min(L, (anchor[1] - 6 - h.y) / dr.y)  # a low cut skims the floor, never under it
        return h, dr, L

    def ribbon(name, r_out, wd):
        n = 64
        pts = []
        for i in range(n + 1):
            u = i / n
            h, dr, L = pose(u)
            w = wd * math.sin(math.pi / 2 * min(1, u * 1.15)) ** 1.2 + 0.01  # thin tail, full at the blade
            pts.append([(h + dr * L * r, u, v) for r, v in ((r_out - w, 0.0), (r_out, 1.0))])
        return pts

    rib = {'main': ribbon('main', 1.03, 0.6), 'echo': ribbon('echo', 1.15, 0.06)}
    allp = [(p - Vector((*anchor, 0))) * K for r in rib.values() for row in r for p, _, _ in row]
    PAD = 48
    x0, x1 = min(p.x for p in allp) - PAD, max(p.x for p in allp) + PAD
    y0, y1 = min(p.y for p in allp) - PAD, max(p.y for p in allp) + PAD
    W, H = int(math.ceil(x1 - x0)) // 2 * 2, int(math.ceil(y1 - y0)) // 2 * 2
    sc.render.resolution_x, sc.render.resolution_y = W, H
    cam.data.type = 'ORTHO'
    cam.data.sensor_fit = 'HORIZONTAL'
    cam.data.ortho_scale = W / PXU
    cam.location = ((x0 + W / 2) / PXU, -dist, -(y0 + H / 2) / PXU)
    for ob in sc.collection.objects:
        if ob.type == 'MESH': ob.hide_render = True
    obs = {}
    for k, rows in rib.items():
        vs, fs, uvs = [], [], []
        for i, row in enumerate(rows):
            for p, u, v in row:
                q = (p - Vector((*anchor, 0))) * K / PXU
                vs.append((q.x, 0.0, -q.y)); uvs.append((u, v))
            if i:
                b = 2 * (i - 1); fs.append((b, b + 2, b + 3, b + 1))
        me = bpy.data.meshes.new('j_' + k); me.from_pydata(vs, [], fs)
        uv = me.uv_layers.new()
        for pg in me.polygons:
            for li in pg.loop_indices: uv.data[li].uv = uvs[me.loops[li].vertex_index]
        ob = bpy.data.objects.new('j_' + k, me); sc.collection.objects.link(ob); ob.data.materials.append(arc_mat('j_' + k))
        obs[k] = ob
    nf = 11
    tiles = []
    for t in range(nf):  # frames 0-2: her impact frame is held (the hitbox), 3: the end frame, then it eats away
        head = U_IMP + 0.001 if t < 3 else 1.001
        set_arc(obs['main'], head, -0.5 if t < 3 else -0.5 + 1.8 * ei((t - 3) / 7), clamp01((t - 2) / 6), 0.18 * t)
        set_arc(obs['echo'], (U_IMP if t < 4 else 1.0) * 0.97, -0.5 if t < 2 else -0.5 + 1.9 * ei((t - 2) / 6), clamp01((t - 1) / 5), 0.3 * t)
        exr = os.path.join(OUT, f'r{t:02d}.exr')
        sc.render.filepath = exr
        bpy.ops.render.render(write_still=True)
        tiles.append(post_sheet(exr, False))
        os.remove(exr)
    cols = min(nf, 2048 // W); rows = (nf + cols - 1) // cols
    big = np.zeros((rows * H, cols * W, 4), np.float32)
    for i, tl in enumerate(tiles):
        big[i // cols * H:(i // cols + 1) * H, i % cols * W:(i % cols + 1) * W] = tl
    im = bpy.data.images.new('s', cols * W, rows * H, alpha=True)
    im.pixels.foreach_set(big[::-1].astype(np.float32).ravel())
    im.filepath_raw = SHEET; im.file_format = 'PNG'; im.save()
    os.rmdir(OUT)
    print('SHEETLINE fx pfx_h01_a_' + MODE, nf, W, H, round(-x0, 1), round(-y0, 1), 30, 0, 0, 0, 1, flush=True)
    sys.exit(0)


if MODE:
    from mathutils import Euler
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = W / PXU
    cz = HIT.z if MODE == 'hit' else FLOOR + 0.4
    cam.location = (HIT.x, -dist, cz)
    keep = {'hit': [flash_c, flash_r, glow, ring, ring2] + bolts + bolt_r,
            'crack': [crack_c, crack_r, groundbolt] + debris + smoke}[MODE]
    t0, nf = (C, 18) if MODE == 'hit' else (C + 1, 22)
    tiles = []
    for t in range(t0 + nf):
        frame(t)
        for ob in sc.collection.objects:
            if ob.type == 'MESH' and ob not in keep and not (MODE == 'hit' and ob in sparks):
                ob.hide_render = True
        if MODE == 'hit':
            for i, d in enumerate(sp):
                if d['kind'] == 'blade': sparks[i].hide_render = True
        if t < t0:
            continue
        exr = os.path.join(OUT, f'r{t:02d}.exr')
        sc.render.filepath = exr
        bpy.ops.render.render(write_still=True)
        tiles.append(post_sheet(exr, MODE == 'hit'))
        os.remove(exr)
        print('frame', t, flush=True)
    cols = min(nf, 2048 // W)  # Unity imports at most 2048 px
    rows = (nf + cols - 1) // cols
    big = np.zeros((rows * H, cols * W, 4), np.float32)
    for i, tl in enumerate(tiles):
        big[i // cols * H:(i // cols + 1) * H, i % cols * W:(i % cols + 1) * W] = tl
    im = bpy.data.images.new('s', cols * W, rows * H, alpha=True)
    im.pixels.foreach_set(big[::-1].astype(np.float32).ravel())
    im.filepath_raw = SHEET
    im.file_format = 'PNG'
    im.save()
    os.rmdir(OUT)
    ay = H / 2 if MODE == 'hit' else (cz + H / PXU / 2 - FLOOR) * PXU
    print('SHEETLINE fx pfx_h01_' + MODE, nf, W, H, W / 2, round(ay, 1), 30, 0, 0, 0, 1, flush=True)
    sys.exit(0)

for t in range(NF):
    frame(t)
    exr = os.path.join(OUT, f'r{t:02d}.exr')
    sc.render.filepath = exr
    bpy.ops.render.render(write_still=True)
    post(exr, os.path.join(OUT, f'f{t:02d}.png'))
    os.remove(exr)
    print('frame', t, flush=True)
