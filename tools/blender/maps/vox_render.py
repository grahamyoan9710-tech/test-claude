# Preview renders of a voxel map set (voxset.py) in Blender: the same blocks Unity will mesh, seen by the fight camera.
# Run: python3 vox_render.py -- <out_dir> <samples> <cx,dist> [<cx,dist> ...]   (one EXR + JSON per camera)
import bpy, math, os, sys, json
import numpy as np
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import voxset

args = sys.argv[sys.argv.index("--") + 1:]
OUT, SAMPLES, CAMS = args[0], int(args[1]), [tuple(map(float, a.split(","))) for a in args[2:]] or [(0.0, 18.0)]
W = int(os.environ.get("VOX_W", 960))
H, TILT, LENS = W * 9 // 16, math.radians(7.0), 35.0
SKY = dict(top="#26124c", mid="#452374", horizon="#9a68c0", below="#2a0e3c", fog="#8a5cb8", fogk=140, d0=30,
           sun=[0.68, -0.035, 0.095, "#efdcfc"], name="lunaire")  # moon: x, y above the horizon, radius (fractions of W)

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def image(name, arr):
    h, w, _ = arr.shape
    im = bpy.data.images.new(name, w, h, alpha=True)
    px = np.concatenate([arr[::-1], np.ones((h, w, 1))], -1).astype(np.float32)
    im.pixels.foreach_set(px.ravel())
    im.pack()
    return im


col_img, glow_img = voxset.atlas()
ATL, GLW = image("atlas", col_img), image("glow", glow_img)
AH, AW = col_img.shape[:2]
m = bpy.data.materials.new("blocks")
m.use_nodes = True
nt = m.node_tree
bsdf = nt.nodes["Principled BSDF"]
bsdf.inputs["Roughness"].default_value = 1.0
bsdf.inputs["Specular IOR Level"].default_value = 0.0   # no sheen: grazing floors went grey
for img, sock in ((ATL, "Base Color"), (GLW, "Emission Color")):
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image, t.interpolation = img, "Closest"
    nt.links.new(t.outputs["Color"], bsdf.inputs[sock])
bsdf.inputs["Emission Strength"].default_value = 3.0

BAKED = os.environ.get("VOX_BAKED")  # preview of the game's look: the baked light (vox_export.py), banded, no lamps


def baked_material():
    """Emission = atlas x baked light, banded in 0.8-stop steps, + glow x 3: what VoxelSet.shader does."""
    bm = bpy.data.materials.new("baked")
    bm.use_nodes = True
    n, l = bm.node_tree.nodes, bm.node_tree.links
    n.clear()
    def node(t, **kw):
        x = n.new(t)
        for k, v in kw.items():
            setattr(x, k, v)
        return x
    tex = node("ShaderNodeTexImage", image=ATL, interpolation="Closest")
    glw = node("ShaderNodeTexImage", image=GLW, interpolation="Closest")
    att = node("ShaderNodeAttribute", attribute_name="light")
    dot = node("ShaderNodeVectorMath", operation="DOT_PRODUCT"); dot.inputs[1].default_value = (0.2126, 0.7152, 0.0722)
    l.new(att.outputs["Vector"], dot.inputs[0])
    mx = node("ShaderNodeMath", operation="MAXIMUM"); mx.inputs[1].default_value = 1e-4
    l.new(dot.outputs["Value"], mx.inputs[0])
    chain, prev = [("LOGARITHM", 2.0), ("DIVIDE", 0.8), ("ROUND", None), ("MULTIPLY", 0.8)], mx.outputs[0]
    for op, k in chain:
        m_ = node("ShaderNodeMath", operation=op)
        l.new(prev, m_.inputs[0])
        if k is not None:
            m_.inputs[1].default_value = k
        prev = m_.outputs[0]
    pw = node("ShaderNodeMath", operation="POWER"); pw.inputs[0].default_value = 2.0
    l.new(prev, pw.inputs[1])
    ratio = node("ShaderNodeMath", operation="DIVIDE")
    l.new(pw.outputs[0], ratio.inputs[0]); l.new(mx.outputs[0], ratio.inputs[1])
    sc = node("ShaderNodeVectorMath", operation="SCALE")
    l.new(att.outputs["Vector"], sc.inputs[0]); l.new(ratio.outputs[0], sc.inputs["Scale"])
    mul = node("ShaderNodeVectorMath", operation="MULTIPLY")
    l.new(tex.outputs["Color"], mul.inputs[0]); l.new(sc.outputs[0], mul.inputs[1])
    g3 = node("ShaderNodeVectorMath", operation="SCALE"); g3.inputs["Scale"].default_value = 3.0
    l.new(glw.outputs["Color"], g3.inputs[0])
    add = node("ShaderNodeVectorMath", operation="ADD")
    l.new(mul.outputs[0], add.inputs[0]); l.new(g3.outputs[0], add.inputs[1])
    em = node("ShaderNodeEmission")
    l.new(add.outputs[0], em.inputs["Color"])
    out = node("ShaderNodeOutputMaterial")
    l.new(em.outputs[0], out.inputs[0])
    return bm


def mesh(name, grp, index):
    """One textured quad per exposed block face: atlas row = material, column = variant x face (what Unity will do)."""
    if BAKED and not name.startswith("clouds"):
        V, T, L = vox_export.bake(grp, LAMPS, [GROUPS["stage"], GROUPS["near"]] if name in ("stage", "near") else [])
        L = (np.round(np.clip(np.sqrt(L / 8.0), 0, 1) * 255) / 255) ** 2 * 8   # the game's 8-bit vertex light
    else:
        V, T, _, _ = voxset.faces(grp)
        L = None
    UV = np.stack([T[:, 0] / AW, 1 - T[:, 1] / AH], 1)
    V, UV = V.astype(np.float32), UV.astype(np.float32)
    F = len(V) // 4
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(V))
    me.vertices.foreach_set("co", V.ravel())
    me.loops.add(4 * F)
    me.loops.foreach_set("vertex_index", np.arange(4 * F, dtype=np.int32))
    me.polygons.add(F)
    me.polygons.foreach_set("loop_start", np.arange(0, 4 * F, 4, dtype=np.int32))
    me.update(calc_edges=True)
    me.uv_layers.new().data.foreach_set("uv", UV.ravel())
    if L is not None:
        ca = me.color_attributes.new("light", "FLOAT_COLOR", "CORNER")
        ca.data.foreach_set("color", np.concatenate([L, np.ones((len(L), 1))], 1).astype(np.float32).ravel())
        me.materials.append(BAKED_MAT)
    else:
        me.materials.append(m)
    o = bpy.data.objects.new(name, me)
    scn.collection.objects.link(o)
    o.pass_index = index
    return F


groups = voxset.build_lunaire()
GROUPS, LAMPS = groups, groups.pop("lights")
if BAKED:
    import vox_export
    BAKED_MAT = baked_material()
for (p, c, watts) in LAMPS:  # lanterns: warm pools of light, Minecraft Dungeons style
    ld = bpy.data.lights.new("lamp", "POINT")
    ld.energy, ld.color, ld.shadow_soft_size = watts, lin(c), 0.08
    o = bpy.data.objects.new("lamp", ld)
    scn.collection.objects.link(o)
    o.location = p
for idx, (gname, grp) in enumerate(groups.items(), 1):
    print(gname, mesh(gname, grp, idx), "faces", flush=True)

w = bpy.data.worlds.new("w")
w.use_nodes = True
w.node_tree.nodes["Background"].inputs["Color"].default_value = lin("#4a2a78") + (1,)
w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
scn.world = w
for d, c, e in (((-0.45, 0.35, -0.82), "#ece0ff", 4.0), ((-0.3, -0.75, -0.55), "#c8a0ff", 2.5),
                ((0.1, 0.3, 0.95), "#c070d0", 1.5)):  # key from the front right, moon rim from behind, bounce from below  # moon key, cool fill, bounce from the clouds below
    ld = bpy.data.lights.new("sun", "SUN")
    ld.energy, ld.color, ld.angle = e, lin(c), math.radians(3)
    o = bpy.data.objects.new("sun", ld)
    scn.collection.objects.link(o)
    o.rotation_euler = Vector(d).normalized().to_track_quat("-Z", "Y").to_euler()

cd = bpy.data.cameras.new("cam")
cd.lens, cd.sensor_width, cd.sensor_fit, cd.clip_end = LENS, 36, "HORIZONTAL", 2000
cam = bpy.data.objects.new("cam", cd)
scn.collection.objects.link(cam)
scn.camera = cam
cam.rotation_euler = (math.pi / 2, 0, 0)  # level camera, lens shifted down: the fight plane (y = 0) maps without
# keystone, exactly like the game's 2D camera, and floors still show their tops (Unity uses the same model)
OVER = float(os.environ.get("VOX_OVERSCAN", 1))  # cloud layers: a wider frame at the same pixel size
ONLY = os.environ.get("VOX_ONLY")                # render this group alone (a cloud layer for the game)
cd.sensor_width = 36 * OVER
scn.render.resolution_x, scn.render.resolution_y = int(W * OVER), int(H * OVER)

scn.render.engine = "CYCLES"
scn.cycles.device = "CPU"
scn.cycles.samples = SAMPLES
scn.cycles.use_denoising = True
scn.cycles.max_bounces = 4
scn.cycles.pixel_filter_type = "BOX"
scn.cycles.filter_width = 0.01  # point sampling: one texel per pixel, no smooth AA (pixel-art look)
scn.render.resolution_percentage = 100
if ONLY:
    for o in scn.collection.objects:
        if o.type == "MESH" and o.name != ONLY:
            o.hide_render = True
scn.render.film_transparent = True
scn.view_settings.view_transform = "Standard"
vl = scn.view_layers[0]
for p in ("use_pass_z", "use_pass_object_index", "use_pass_diffuse_color", "use_pass_normal"):
    setattr(vl, p, True)
im = scn.render.image_settings
try:
    im.media_type = "MULTI_LAYER_IMAGE"
except Exception:
    pass
im.file_format = "OPEN_EXR_MULTILAYER" if "OPEN_EXR_MULTILAYER" in [i.identifier for i in im.bl_rna.properties["file_format"].enum_items] else "OPEN_EXR"
im.color_depth = "32"
os.makedirs(OUT, exist_ok=True)


def px(p):
    v = world_to_camera_view(scn, cam, Vector(p))
    return [v.x * scn.render.resolution_x, (1 - v.y) * scn.render.resolution_y]


for n, (cx, dist) in enumerate(CAMS):
    D, h = dist * math.cos(TILT), dist * math.sin(TILT)  # distance to the fight plane, eye height above the focus
    cam.location = Vector((cx, -D, 1.5 + h))
    cd.shift_y = -(h / D) * LENS / cd.sensor_width
    bpy.context.view_layer.update()
    tag = ("layer_" + ONLY) if ONLY else "lunaire_%02d" % n
    meta = dict(SKY, horizon_y=px(cam.location + Vector((0, 1000, 0)))[1],
                fighters=[{"foot": px((x, 0, z)), "head": px((x, 0, z + 1.56))} for x, z in ((-2.85, 1.7), (2.2, 0.0))])
    json.dump(meta, open(os.path.join(OUT, tag + ".json"), "w"))
    scn.render.filepath = os.path.join(OUT, tag + ".exr")
    bpy.ops.render.render(write_still=True)
    print("rendered", tag)
