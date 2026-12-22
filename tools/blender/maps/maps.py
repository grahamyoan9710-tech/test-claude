# Clash Horizon map concepts: a 3D scene per map, rendered small (640x360) for a pixel-art post (post.py).
# Run: python3 maps.py -- <sakura|falls|bloodmoon> <out_dir> [samples]
# 1 Blender unit = 100 game units. Fighters walk on y = 0, z = 0 is the main floor's top.
import bpy, bmesh, math, random, sys, os, json
from mathutils import Vector, noise
from bpy_extras.object_utils import world_to_camera_view

args = sys.argv[sys.argv.index("--") + 1:]
CONCEPT, OUT = args[0], args[1]
SAMPLES = int(args[2]) if len(args) > 2 else 64
W, H = 640, 360
TILT, LENS, DIST, TARGET = math.radians(7.0), 35.0, 16.5, Vector((0, 0, 1.5))

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene
COL = scn.collection
PIDX = [0]
rnd = random.Random(7)


def lin(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def sock(node, ident, out=False):
    return next(s for s in (node.outputs if out else node.inputs) if s.identifier == ident)


def mat(name, col, rough=0.9, var=0.12, vscale=3.0, top=None, topcut=0.6, emit=None, es=0.0, metal=0.0,
        brick=None, streak=False, glowseams=None, strata=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    N, Lk = nt.nodes, nt.links
    b = N["Principled BSDF"]
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Specular IOR Level"].default_value = 0.3
    c = lin(col)
    tc = N.new("ShaderNodeTexCoord")
    col_out = None
    if streak:  # falling water: long vertical noise streaks
        mp = N.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (9.0, 9.0, 0.35)
        Lk.new(tc.outputs["Object"], mp.inputs["Vector"])
        nz = N.new("ShaderNodeTexNoise")
        nz.inputs["Scale"].default_value = 2.5
        nz.inputs["Detail"].default_value = 3.0
        Lk.new(mp.outputs["Vector"], nz.inputs["Vector"])
        ramp = N.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].color = lin("#2a8a8c") + (1,)
        ramp.color_ramp.elements[1].color = lin("#f4fffb") + (1,)
        ramp.color_ramp.elements[0].position = 0.42
        ramp.color_ramp.elements[1].position = 0.62
        Lk.new(nz.outputs["Fac"], ramp.inputs["Fac"])
        col_out = ramp.outputs["Color"]
        Lk.new(col_out, b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = 0.35
    elif var > 0:
        nz = N.new("ShaderNodeTexNoise")
        nz.inputs["Scale"].default_value = vscale
        nz.inputs["Detail"].default_value = 1.5
        Lk.new(tc.outputs["Object"], nz.inputs["Vector"])
        ramp = N.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].color = tuple(x * (1 - var) for x in c) + (1,)
        ramp.color_ramp.elements[1].color = tuple(min(x * (1 + var), 1) for x in c) + (1,)
        ramp.color_ramp.elements[0].position = 0.4
        ramp.color_ramp.elements[1].position = 0.6
        Lk.new(nz.outputs["Fac"], ramp.inputs["Fac"])
        col_out = ramp.outputs["Color"]
    if strata and col_out is not None:  # darker horizontal rock layers
        wv = N.new("ShaderNodeTexWave")
        wv.wave_type = "BANDS"; wv.bands_direction = "Z"
        wv.inputs["Scale"].default_value = 0.35
        wv.inputs["Distortion"].default_value = 7.0
        wv.inputs["Detail"].default_value = 2.0
        Lk.new(tc.outputs["Object"], wv.inputs["Vector"])
        gtw = N.new("ShaderNodeMath"); gtw.operation = "GREATER_THAN"; gtw.inputs[1].default_value = 0.8
        Lk.new(wv.outputs["Fac"], gtw.inputs[0])
        mw = N.new("ShaderNodeMix"); mw.data_type = "RGBA"
        Lk.new(gtw.outputs[0], sock(mw, "Factor_Float"))
        Lk.new(col_out, sock(mw, "A_Color"))
        sock(mw, "B_Color").default_value = lin(strata) + (1,)
        col_out = sock(mw, "Result_Color", out=True)
    if brick:  # (stone a, stone b, mortar, scale): tiles on the top faces only
        br = N.new("ShaderNodeTexBrick")
        br.inputs["Color1"].default_value = lin(brick[0]) + (1,)
        br.inputs["Color2"].default_value = lin(brick[1]) + (1,)
        br.inputs["Mortar"].default_value = lin(brick[2]) + (1,)
        br.inputs["Scale"].default_value = brick[3]
        br.inputs["Mortar Size"].default_value = 0.025
        br.offset = 0.5
        Lk.new(tc.outputs["Object"], br.inputs["Vector"])
        if glowseams:
            Lk.new(br.outputs["Fac"], b.inputs["Emission Strength"])
            b.inputs["Emission Color"].default_value = lin(glowseams) + (1,)
        top_col = br.outputs["Color"]
    elif top:
        top_col = None
    if brick or top:
        geo = N.new("ShaderNodeNewGeometry")
        sep = N.new("ShaderNodeSeparateXYZ")
        Lk.new(geo.outputs["Normal"], sep.inputs["Vector"])
        gt = N.new("ShaderNodeMath")
        gt.operation = "GREATER_THAN"
        gt.inputs[1].default_value = topcut
        Lk.new(sep.outputs["Z"], gt.inputs[0])
        mix = N.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        Lk.new(gt.outputs[0], sock(mix, "Factor_Float"))
        if col_out is not None:
            Lk.new(col_out, sock(mix, "A_Color"))
        else:
            sock(mix, "A_Color").default_value = c + (1,)
        if top_col is not None:
            Lk.new(top_col, sock(mix, "B_Color"))
        else:
            sock(mix, "B_Color").default_value = lin(top) + (1,)
        col_out = sock(mix, "Result_Color", out=True)
    if col_out is not None:
        Lk.new(col_out, b.inputs["Base Color"])
    else:
        b.inputs["Base Color"].default_value = c + (1,)
    if emit:
        b.inputs["Emission Color"].default_value = lin(emit) + (1,)
        b.inputs["Emission Strength"].default_value = es
    return m


def link(name, bm, m, smooth=False, parent=None):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if smooth:
        me.shade_smooth()
    o = bpy.data.objects.new(name, me)
    COL.objects.link(o)
    me.materials.append(m)
    if parent:
        o.parent = parent
    PIDX[0] += 1
    o.pass_index = PIDX[0]
    return o


def empty(x, y, z, rz=0.0, s=1.0):
    e = bpy.data.objects.new("e", None)
    COL.objects.link(e)
    e.location = (x, y, z)
    e.rotation_euler = (0, 0, rz)
    e.scale = (s, s, s)
    return e


def cube(name, x0, x1, y0, y1, z0, z1, m, parent=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((x0 if v.co.x < 0 else x1, y0 if v.co.y < 0 else y1, z0 if v.co.z < 0 else z1))
    return link(name, bm, m, parent=parent)


def cyl(name, x, y, z0, z1, r, m, seg=10, r2=None, parent=None, smooth=False, rot=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=z1 - z0)
    if rot:
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=__import__("mathutils").Matrix.Rotation(rot, 3, "Z"), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector((x, y, (z0 + z1) / 2)), verts=bm.verts)
    return link(name, bm, m, parent=parent, smooth=smooth)


def blob(name, x, y, z, rx, ry, rz, m, seed, jag=0.25, sub=3, smooth=False, flat_top=None, parent=None):
    """Noise-displaced icosphere: rocks, foliage, clouds. flat_top: cut height in local units (-1..1)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    off = Vector((seed * 13.1, seed * 7.7, seed * 3.3))
    for v in bm.verts:
        p = v.co.copy()
        r = 1 + jag * noise.noise(p * 1.8 + off)
        pz = p.z if flat_top is None else min(p.z, flat_top)
        v.co = Vector((x + p.x * rx * r, y + p.y * ry * r, z + pz * rz * (r if flat_top is None or p.z < flat_top else 1)))
    return link(name, bm, m, smooth=smooth, parent=parent)


def island(name, x0, x1, y0, y1, ztop, depth, m, seed, jag=0.3, taper=0.78):
    """Floating rock under a platform: flat top at ztop, faceted, tapering to a point."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1.0)
    cx, cy, w, d = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2
    off = Vector((seed * 13.1, seed * 7.7, seed * 3.3))
    for v in bm.verts:
        p = v.co.copy()
        if p.z > 0:
            v.co = Vector((cx + p.x * w, cy + p.y * d, ztop))
            continue
        k = 1 + p.z * taper
        r = 1 + jag * noise.noise(p * 2.4 + off)
        v.co = Vector((cx + p.x * w * k * r, cy + p.y * d * k * r, ztop + p.z * depth * (1 + 0.25 * noise.noise(p * 3.1 + off * 2))))
    return link(name, bm, m)


def cloud(x, y, z, s, m, seed, n=7):
    r = random.Random(seed)
    for i in range(n):
        dx, dy = (r.random() - 0.5) * 2.6 * s, (r.random() - 0.5) * 1.2 * s
        rr = s * (0.55 + r.random() * 0.6)
        blob("cloud", x + dx, y + dy, z + rr * 0.15, rr, rr * 0.8, rr * 0.55, m, seed * 31 + i, jag=0.12, sub=2, smooth=True)


def torii(x, y, z, s, red, black, rz=0.0, broken=False):
    e = empty(x, y, z, rz, s)
    for sx in (-1.1, 1.1):
        h = 1.6 if (broken and sx > 0) else 3.25
        cyl("torii", sx, 0, 0, h, 0.13, red, parent=e)
        cyl("torii", sx, 0, 0, 0.28, 0.16, black, parent=e)
    if broken:
        cube("torii", -1.85, 0.3, -0.16, 0.16, 3.25, 3.48, black, parent=e)
        cube("torii", -1.45, -0.2, -0.09, 0.09, 2.55, 2.7, red, parent=e)
        return e
    cube("torii", -1.75, 1.75, -0.15, 0.15, 3.25, 3.42, red, parent=e)
    cube("torii", -1.85, 1.85, -0.17, 0.17, 3.42, 3.56, black, parent=e)
    cube("torii", -1.45, 1.45, -0.09, 0.09, 2.55, 2.7, red, parent=e)
    cube("torii", -0.09, 0.09, -0.08, 0.08, 2.7, 3.25, red, parent=e)
    return e


def stone_lantern(x, y, z, s, stone, light):
    e = empty(x, y, z, 0, s)
    cube("lan", -0.26, 0.26, -0.26, 0.26, 0, 0.12, stone, parent=e)
    cyl("lan", 0, 0, 0.12, 0.62, 0.09, stone, seg=8, parent=e)
    cube("lan", -0.22, 0.22, -0.22, 0.22, 0.62, 0.7, stone, parent=e)
    cube("lan", -0.14, 0.14, -0.14, 0.14, 0.7, 0.92, light, parent=e)
    cyl("lan", 0, 0, 0.92, 1.1, 0.36, stone, seg=4, r2=0.06, parent=e, rot=math.pi / 4)
    blob("lan", 0, 0, 1.15, 0.07, 0.07, 0.07, stone, 3, jag=0, sub=1, parent=e)
    return e


def pagoda(x, y, z, s, wall, roof, gold, tiers=5):
    e = empty(x, y, z, 0, s)
    zz = 0.0
    for i in range(tiers):
        w = 1.0 - i * 0.12
        cube("pag", -w, w, -w, w, zz, zz + 0.8, wall, parent=e)
        cyl("pag", 0, 0, zz + 0.8, zz + 1.15, w * 1.75, roof, seg=4, r2=w * 0.6, parent=e, rot=math.pi / 4)
        zz += 1.15
    cyl("pag", 0, 0, zz, zz + 1.4, 0.06, gold, seg=6, parent=e)
    return e


def sakura(x, y, z, s, bark, petals, seed):
    r = random.Random(seed)
    lean = (r.random() - 0.5) * 0.8
    cyl("tree", x, y, z, z + 1.6 * s, 0.14 * s, bark, seg=6, r2=0.09 * s)
    for i in range(7):
        a = r.random() * math.tau
        rr = s * (0.7 + r.random() * 0.6)
        blob("bloom", x + lean * s + math.cos(a) * 1.1 * s, y + math.sin(a) * 0.7 * s, z + (1.9 + r.random() * 0.9) * s,
             rr, rr * 0.85, rr * 0.7, petals, seed * 17 + i, jag=0.3, sub=2, smooth=True)


def pine(x, y, z, s, bark, needles):
    cyl("pine", x, y, z, z + 0.8 * s, 0.1 * s, bark, seg=6)
    for i in range(4):
        cyl("pine", x, y, z + (0.5 + i * 0.55) * s, z + (1.35 + i * 0.55) * s, (0.85 - i * 0.17) * s, needles, seg=7, r2=0.05 * s)


# ------------------------------------------------------------------ lights and world
def world(col, strength):
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = lin(col) + (1,)
    bg.inputs["Strength"].default_value = strength
    scn.world = w


def sun(direction, col, strength, angle=2.0):
    ld = bpy.data.lights.new("sun", "SUN")
    ld.energy = strength
    ld.color = lin(col)
    ld.angle = math.radians(angle)
    o = bpy.data.objects.new("sun", ld)
    COL.objects.link(o)
    o.rotation_euler = Vector(direction).normalized().to_track_quat("-Z", "Y").to_euler()


# ------------------------------------------------------------------ the three concepts
SKY = {}


def sakura_shrine():
    SKY.update(top="#2c3478", mid="#b65d8c", horizon="#ffb070", below="#f3b9a6", fog="#e9a39a", fogk=75, d0=24, sun=[0.3, -14, 20, "#fff0c0"])
    world("#8a7ec8", 0.5)
    sun((0.55, 0.65, -0.35), "#ffc890", 4.4)          # low sunset key from the front left
    sun((-0.5, -0.6, -0.3), "#ff8aa8", 1.6)           # pink rim from behind
    stone = mat("stone", "#c9c0b2", brick=("#d6ccbc", "#b4a898", "#5e524a", 0.95), topcut=0.7)
    red = mat("red", "#c8322b", rough=0.55, var=0.05)
    black = mat("black", "#2a1e22", var=0.0)
    wood = mat("wood", "#7a4630", var=0.15, vscale=6)
    dark = mat("dwood", "#4a2a22", var=0.1)
    gold = mat("gold", "#e0a234", rough=0.4, metal=0.6, var=0.0)
    rock = mat("rock", "#8c6a5c", var=0.18, top="#7fa04e", topcut=0.75, strata="#6a4a44")
    lstone = mat("lstone", "#a89c8c", var=0.12)
    lamp = mat("lamp", "#ffcf7a", emit="#ffb44a", es=6.0, var=0.0)
    bloom = mat("bloom", "#ffb3cf", var=0.12, vscale=5)
    bark = mat("bark", "#4a2e2a", var=0.1)
    cloudm = mat("cloud", "#fff1ea", var=0.0, rough=1.0)
    mount = mat("mount", "#7c6c9c", var=0.1, top="#f4e6ee", topcut=0.6)
    # main stage: stone shrine floor with a red lacquered rim on a floating rock
    cube("slab", -4.4, 4.4, -1.2, 1.6, -0.32, 0, stone)
    cube("rim", -4.5, 4.5, -1.32, -1.18, -0.44, -0.04, red)
    for sx in (-1, 1):
        cube("rim", min(sx * 4.38, sx * 4.5), max(sx * 4.38, sx * 4.5), -1.32, 1.7, -0.44, -0.04, red)
        cube("cap", sx * 4.5 - 0.1, sx * 4.5 + 0.1, -1.38, -1.12, -0.5, 0.02, gold)
    cube("beam", -4.2, 4.2, -1.05, 1.45, -0.62, -0.32, dark)
    for i in range(15):
        x = -4.2 + i * 0.6
        cube("stud", x - 0.05, x + 0.05, -1.36, -1.3, -0.28, -0.18, gold)
    island("island", -4.0, 4.0, -1.0, 1.6, -0.6, 4.2, rock, 1, jag=0.22)
    for i in range(13):
        x = -4.2 + i * 0.7
        cube("rail", x - 0.05, x + 0.05, 1.45, 1.55, 0, 0.58, red)
    cube("rail", -4.25, 4.25, 1.44, 1.56, 0.46, 0.55, red)
    cube("rail", -4.25, 4.25, 1.46, 1.54, 0.2, 0.26, red)
    for sx in (-1, 1):
        stone_lantern(sx * 3.75, 1.0, 0, 0.9, lstone, lamp)
    # three thin wooden platforms (battlefield layout)
    for (x0, x1, zt) in ((-3.0, -1.2, 1.5), (1.2, 3.0, 1.5), (-0.9, 0.9, 2.9)):
        cube("plank", x0, x1, -0.55, 0.75, zt - 0.1, zt, wood)
        cube("plank", x0 - 0.05, x1 + 0.05, -0.62, -0.5, zt - 0.16, zt - 0.02, red)
        cube("plank", x0 + 0.1, x1 - 0.1, -0.3, 0.5, zt - 0.24, zt - 0.1, dark)
        for xx in (x0 + 0.25, x1 - 0.25):
            cyl("lamp", xx, -0.35, zt - 0.6, zt - 0.3, 0.1, lamp, seg=8)
    # big torii behind the stage and a torii path climbing a mountain to a pagoda
    torii(-11.6, 8.6, 0.9, 1.15, red, black, rz=0.25)
    mx, my, mtop, mr, mh = 17.0, 44.0, 7.5, 6.5, 16.0
    blob("spire", mx, my, mtop - mh, mr, mr * 0.8, mh, rock, 5, jag=0.32, sub=4, flat_top=0.94)
    for i in range(16):  # torii path spiralling up the spire
        a = math.radians(200 + i * 21)
        rr = mr * (1.0 - i * 0.035)
        px, py = mx + math.cos(a) * rr, my + math.sin(a) * rr * 0.8
        torii(px, py, mtop - mh * 0.75 + i * 0.75, 0.6, red, black, rz=a)
    pagoda(mx - 1.0, my - 1.0, mtop - 0.3, 1.25, mat("wall", "#e8dccb", var=0.05), mat("roof", "#3a2a36", var=0.05), gold)
    # cliffs and cherry trees framing both sides
    blob("cliffL", -12.5, 8.0, -3.0, 3.6, 3.0, 6.5, rock, 9, jag=0.22, flat_top=0.55)
    blob("cliffL2", -9.0, 5.5, -4.5, 2.2, 2.0, 4.0, rock, 10, jag=0.25, flat_top=0.6)
    for (x, y, z, s, sd) in ((-12.8, 7.6, 0.6, 1.25, 1), (-10.9, 8.9, 0.4, 1.0, 2), (-9.0, 5.4, -2.1, 0.8, 3),
                             (8.6, 5.2, -1.3, 0.95, 4), (10.3, 7.5, -1.0, 1.1, 5)):
        sakura(x, y, z, s, bark, bloom, sd)
    blob("ledgeR", 9.4, 6.2, -3.0, 2.6, 2.0, 1.8, rock, 12, jag=0.25, flat_top=0.6)
    for (x, y, z, w, sd, deco) in ((-26, 70, 1.5, 2.2, 21, "torii"), (10, 85, 2.0, 2.4, 22, "tree"),
                                   (-46, 110, 4.0, 3.0, 23, "tree"), (32, 120, 3.0, 2.6, 24, "torii")):
        island("far_isle", x - w, x + w, y - w * 0.6, y + w * 0.6, z, w * 1.6, rock, sd, jag=0.3)
        cube("far_isle", x - w * 0.9, x + w * 0.9, y - w * 0.5, y + w * 0.5, z, z + 0.12, mat("grass%d" % sd, "#7fa04e", var=0.1))
        if deco == "torii":
            torii(x, y, z + 0.1, 0.7, red, black)
        else:
            sakura(x, y, z + 0.1, 1.2, bark, bloom, sd)
    # cloud sea and far mountains
    r = random.Random(3)
    for i in range(80):
        cloud(r.uniform(-55, 55), r.uniform(4, 120), r.uniform(-9.5, -7.0), r.uniform(1.8, 5.0), cloudm, i, n=6)
    for (x, y, h) in ((-60, 190, 14), (-22, 210, 20), (34, 200, 13), (75, 220, 18)):
        blob("far", x, y, -12, h * 1.6, h * 0.6, h, mount, x, jag=0.2, sub=3)


def jade_falls():
    SKY.update(top="#3a7fd0", mid="#7fc2ea", horizon="#dff5ef", below="#e8f7f2", fog="#c6e6e6", fogk=70, d0=18)
    world("#9fd4ea", 0.5)
    sun((-0.5, 0.6, -0.55), "#fff0d0", 4.6)
    sun((0.6, -0.4, -0.35), "#b8f0ff", 1.0)
    stone = mat("stone", "#9aa49a", brick=("#b4bca8", "#97a290", "#44504a", 0.95), topcut=0.7)
    rock = mat("rock", "#6e7f86", var=0.14, vscale=1.2, top="#6fa35a", topcut=0.65)
    wood = mat("wood", "#8a5a3a", var=0.15, vscale=6)
    dark = mat("dwood", "#4a3226", var=0.1)
    red = mat("red", "#c23a2e", rough=0.55, var=0.05)
    rope = mat("rope", "#c8b48a", var=0.0)
    water = mat("water", "#7fd6d0", rough=0.3, streak=True)
    pool = mat("pool", "#2f8f8c", rough=0.15, var=0.08)
    needles = mat("needles", "#2f5e46", var=0.12, vscale=6)
    bark = mat("bark", "#4a3428", var=0.1)
    cloudm = mat("mist", "#f6fffc", var=0.0, rough=1.0)
    lstone = mat("lstone", "#8e9690", var=0.12)
    lamp = mat("lamp", "#ffe2a0", emit="#ffcf6a", es=4.0, var=0.0)
    farm = mat("far", "#6c9cb4", var=0.08, top="#f0f6fa", topcut=0.6)
    # two stone ledges on cliff tops with a chasm between them
    for (x0, x1, sd) in ((-4.7, -1.5, 1), (1.5, 4.7, 2)):
        cube("ledge", x0, x1, -1.2, 1.6, -0.3, 0, stone)
        cube("trim", x0 - 0.06, x1 + 0.06, -1.3, -1.18, -0.42, -0.06, dark)
        cube("trim", x0 - 0.08, x1 + 0.08, -1.34, -1.26, -0.2, -0.12, red)
        island("cliff", x0 + 0.1, x1 - 0.1, -1.1, 1.6, -0.3, 9.0, rock, sd, jag=0.22, taper=0.25)
    stone_lantern(-4.1, 1.1, 0, 0.85, lstone, lamp)
    e = empty(4.05, 1.15, 0, 0, 0.8)  # small roadside shrine
    cube("hok", -0.3, 0.3, -0.25, 0.25, 0, 0.12, lstone, parent=e)
    cube("hok", -0.22, 0.22, -0.18, 0.18, 0.12, 0.62, wood, parent=e)
    cyl("hok", 0, 0, 0.62, 0.9, 0.48, red, seg=4, r2=0.05, parent=e, rot=math.pi / 4)
    # hanging plank bridge in the middle (thin platform)
    cube("bridge", -0.85, 0.85, -0.5, 0.7, 1.05, 1.15, wood)
    for xx in (-0.85, 0.85):
        cube("bridge", xx - 0.06, xx + 0.06, -0.55, 0.75, 1.0, 1.18, dark)
        for yy in (-0.45, 0.65):
            cyl("rope", xx, yy, 1.15, 7.5, 0.025, rope, seg=5)
    # waterfall behind the chasm, between two rock walls
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=6, y_segments=30, size=1.0)
    for v in bm.verts:
        u, t = v.co.x, (v.co.y + 1) / 2          # t: 0 bottom .. 1 top
        z = -9.0 + t * 13.9
        lip = max(0.0, (t - 0.9) / 0.1)
        v.co = Vector((u * 3.4, 18.0 - lip * 1.2 - 0.2 * math.sin(u * 3 + t * 9), z))
    link("falls", bm, water)
    cube("river", -3.4, 3.4, 16.8, 30, 4.75, 4.85, pool)
    for (x0, x1) in ((-30.0, -3.2), (3.2, 30.0)):
        cx = (x0 + x1) / 2
        blob("wall", cx, 20.5, -2.0, (x1 - x0) / 2 + 0.8, 2.6, 6.8, rock, int(cx), jag=0.16, sub=4, flat_top=0.98)
    r = random.Random(4)
    for i in range(34):
        x = r.choice((-1, 1)) * r.uniform(3.8, 28.0)
        pine(x, r.uniform(19.0, 23.0), 4.6, r.uniform(1.0, 1.9), bark, needles)
    # canyon walls framing the shot and mist in the chasm
    for sx in (-1, 1):
        blob("frame", sx * 13.2, 4.0, -4.0, 2.0, 2.0, 5.0, rock, 20 + sx, jag=0.2, flat_top=0.6)
        pine(sx * 12.9, 4.0, -1.0, 1.1, bark, needles)
        blob("mid", sx * 8.5, 10.0, -6.0, 3.0, 2.5, 5.0, rock, 30 + sx, jag=0.2, flat_top=0.7)
        pine(sx * 8.2, 10.0, -2.6, 1.4, bark, needles)
    for i in range(14):
        cloud(r.uniform(-3.0, 3.0), r.uniform(2.0, 17.0), r.uniform(-5.0, -2.5), r.uniform(1.0, 2.0), cloudm, 100 + i, n=5)
    for i in range(30):
        cloud(r.uniform(-50, 50), r.uniform(20, 110), r.uniform(-5.6, -3.5), r.uniform(2.5, 5.0), cloudm, 200 + i, n=5)
    for (x, y, h) in ((-50, 150, 16), (-14, 170, 22), (30, 160, 15), (70, 180, 20)):
        blob("farmt", x, y, -6, h * 1.4, h * 0.5, h, farm, x, jag=0.22, sub=3)


def blood_moon():
    SKY.update(top="#0d0a1f", mid="#3a0f2c", horizon="#8a1a2c", below="#2a0e1e", fog="#4a1428", fogk=80, d0=22)
    world("#3a3466", 0.8)
    sun((0.35, -0.9, -0.25), "#ff5a48", 4.0, angle=3)     # blood moon rim from behind
    sun((0.35, 0.8, -0.5), "#8a8ae8", 2.4)                # cold fill from the front
    floor = mat("floor", "#4a4460", rough=0.8, brick=("#4c4664", "#3a3652", "#1a1020", 0.95), topcut=0.7)
    crack = mat("crack", "#ff3a2a", emit="#ff2a1a", es=5.0, var=0.0)
    carved = mat("carved", "#433c52", var=0.12)
    gold = mat("gold", "#d8a040", rough=0.35, metal=0.7, var=0.0)
    rock = mat("rock", "#3a3040", var=0.2)
    blackst = mat("blackst", "#262230", var=0.15)
    red = mat("red", "#7a1622", rough=0.6, var=0.06)
    blade = mat("blade", "#c8ccd8", rough=0.25, metal=0.9, var=0.0)
    wrap = mat("wrap", "#5a0f18", var=0.1)
    storm = mat("storm", "#2a2238", var=0.0, rough=1.0)
    moon = mat("moon", "#000000", emit="#ff4a36", es=4.0, var=0.0)
    lake = mat("lake", "#120c1a", rough=0.04, var=0.0)
    # main stage: one wide obsidian floor with glowing red seams, gold trim, broken rock below
    cube("floor", -4.4, 4.4, -1.2, 1.6, -0.4, 0, floor)
    cube("face", -4.45, 4.45, -1.28, -1.18, -0.75, -0.02, carved)
    cube("trim", -4.5, 4.5, -1.34, -1.24, -0.16, -0.08, gold)
    cube("trim", -4.5, 4.5, -1.34, -1.24, -0.7, -0.62, gold)
    island("island", -4.1, 4.1, -1.1, 1.6, -0.75, 4.6, rock, 3, jag=0.38)
    for (x, y, l, a) in ((-2.6, 0.9, 1.1, 0.3), (1.4, -0.4, 0.9, -0.5), (3.3, 0.6, 0.7, 1.1), (-0.6, 1.2, 0.6, 2.2)):
        c = cube("crack", -l / 2, l / 2, -0.025, 0.025, 0.0, 0.006, crack)
        c.location = (x, y, 0); c.rotation_euler = (0, 0, a)
    r = random.Random(9)
    for i in range(9):
        sx = r.choice((-1, 1))
        blob("debris", sx * r.uniform(5.0, 8.5), r.uniform(-1, 3), r.uniform(-3.5, 0.5), r.uniform(0.25, 0.6),
             r.uniform(0.25, 0.5), r.uniform(0.25, 0.55), rock, 40 + i, jag=0.35, sub=1)
    # ruined temple: broken pillars, a broken torii, a giant katana stuck in a hill in front of the moon
    for i in range(8):
        sx = -1 if i % 2 else 1
        x, y = sx * r.uniform(7.0, 16.0), r.uniform(10.0, 30.0)
        h = r.uniform(3.0, 6.5)
        cyl("pillar", x, y, -3.0, -3.0 + h, 0.55, blackst, seg=12, r2=0.5)
        cyl("cap", x, y, -3.0 + h, -2.6 + h, 0.75, blackst, seg=4, r2=0.6) if i % 3 == 0 else None
    blob("hillL", -14, 22, -8, 9, 6, 6, rock, 50, jag=0.2, flat_top=0.6)
    blob("hillR", 15, 26, -8, 10, 6, 5.5, rock, 51, jag=0.2, flat_top=0.6)
    torii(-6.5, 30.0, -4.2, 2.6, red, blackst, broken=True)
    blob("katanahill", 11.0, 34.0, -9.0, 7.0, 5.0, 5.5, rock, 60, jag=0.25, flat_top=0.55)
    k = empty(10.5, 34.0, -4.5, 0, 1.0)
    k.rotation_euler = (0, math.radians(-16), 0)
    cube("blade", -0.9, 0.9, -0.12, 0.12, 0, 11.0, blade, parent=k)
    cube("blade", -0.9, -0.7, -0.14, 0.14, 0, 11.0, blackst, parent=k)
    cyl("tsuba", 0, 0, 11.0, 11.35, 1.5, gold, seg=8, parent=k)
    cyl("tsuka", 0, 0, 11.35, 15.5, 0.5, wrap, seg=8, parent=k)
    cyl("kashira", 0, 0, 15.5, 15.9, 0.58, gold, seg=8, parent=k)
    blob("moon", -22.0, 170.0, 30.0, 13.0, 13.0, 13.0, moon, 1, jag=0.0, sub=4, smooth=True)
    for i in range(18):
        cx = r.choice((-1, 1)) * r.uniform(10, 110)
        if -45 < cx < 5:
            cx += 50
        cloud(cx, r.uniform(80, 140), r.uniform(-2, 18), r.uniform(5, 9), storm, 300 + i, n=6)


{"sakura": sakura_shrine, "falls": jade_falls, "bloodmoon": blood_moon}[CONCEPT]()

# ------------------------------------------------------------------ camera, render, metadata
cd = bpy.data.cameras.new("cam")
cd.lens = LENS
cd.sensor_width = 36
cd.sensor_fit = "HORIZONTAL"
cd.clip_end = 1000
cam = bpy.data.objects.new("cam", cd)
COL.objects.link(cam)
d = Vector((0, math.cos(TILT), -math.sin(TILT)))
cam.location = TARGET - d * DIST
cam.rotation_euler = (math.pi / 2 - TILT, 0, 0)
scn.camera = cam

scn.render.engine = "CYCLES"
scn.cycles.device = "CPU"
scn.cycles.samples = SAMPLES
scn.cycles.use_denoising = True
scn.cycles.max_bounces = 4
scn.cycles.pixel_filter_type = "BOX"
scn.cycles.filter_width = 1.0
scn.render.resolution_x, scn.render.resolution_y, scn.render.resolution_percentage = W, H, 100
scn.render.film_transparent = True
scn.render.dither_intensity = 0
scn.view_settings.view_transform = "Standard"
vl = scn.view_layers[0]
vl.use_pass_z = True
vl.use_pass_object_index = True
vl.use_pass_diffuse_color = True
vl.use_pass_normal = True
im = scn.render.image_settings
try:
    im.media_type = "MULTI_LAYER_IMAGE"
except Exception:
    pass
im.file_format = "OPEN_EXR_MULTILAYER" if "OPEN_EXR_MULTILAYER" in [i.identifier for i in im.bl_rna.properties["file_format"].enum_items] else "OPEN_EXR"
im.color_depth = "32"
os.makedirs(OUT, exist_ok=True)
scn.render.filepath = os.path.join(OUT, CONCEPT + ".exr")
bpy.context.view_layer.update()


def px(p):
    v = world_to_camera_view(scn, cam, Vector(p))
    return [v.x * W, (1 - v.y) * H]


far = cam.location + Vector((0, 1000, 0))
meta = dict(SKY, horizon_y=px(far)[1], fighters=[{"foot": px((x, 0, 0)), "head": px((x, 0, 1.56))} for x in (-2.0, 2.0)])
json.dump(meta, open(os.path.join(OUT, CONCEPT + ".json"), "w"), indent=1)
bpy.ops.render.render(write_still=True)
print("rendered", CONCEPT, PIDX[0], "objects")
