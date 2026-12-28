# Exports a voxel map set (voxset.py) for Unity: block meshes with baked light, the texture atlas, the cloud layers
# and the camera/look constants. Lighting is baked here (sky, moon suns with one cast shadow, lanterns, corner shade)
# so the game only multiplies it with the atlas, bands it and adds fog and outlines (VoxelSet.shader).
# Run: python3 -I vox_export.py <render_dir> <unity_dir>
#   render_dir holds layer_clouds_*.png (VOX_ONLY + VOX_OVERSCAN=2 renders through post.py) and lunaire_00_sky.png.
import sys, os, json, math, struct, shutil
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import voxset

DIST, TILT, LENS, OVER = 19.5, math.radians(7.0), 35.0, 2.0   # the preview camera (vox_render.py), cloud overscan
D, H_EYE = DIST * math.cos(TILT), DIST * math.sin(TILT)
WORLD = ("#4a2a78", 0.9)
SUNS = (((-0.45, 0.35, -0.82), "#ece0ff", 4.0, True), ((-0.3, -0.75, -0.55), "#c8a0ff", 2.5, False),
        ((0.1, 0.3, 0.95), "#c070d0", 1.5, False))   # travel direction, colour, strength, casts a shadow
GI = 1.6   # the sky light also stands in for Cycles' bounces


def lin(h):
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def shadowed(P, L, grids):
    """True where the ray from P towards the light L hits a block of one of the grids (B-sized)."""
    hit = np.zeros(len(P), bool)
    for k in range(1, 60):
        Q = P + L * (k * voxset.B * 0.7)
        for g in grids:
            i = np.floor((Q - np.array(g["lo"])) / g["b"]).astype(np.int64)
            ok = np.all((i >= 0) & (i < np.array(g["c"].shape)), 1)
            j = i[ok]
            hit[np.flatnonzero(ok)[g["c"][j[:, 0], j[:, 1], j[:, 2]] > 0]] = True
    return hit


def bake(grp, lights, casters):
    """Vertices, atlas texel coords and linear light per vertex for one group."""
    V, T, N, ao = voxset.faces(grp)
    N4 = np.repeat(N, 4, 0)
    Lt = lin(WORLD[0]) * WORLD[1] * GI * ao[:, None]
    cen = V.reshape(-1, 4, 3).mean(1) + N * 0.01
    for d, c, s, casts in SUNS:
        to = -np.array(d) / np.linalg.norm(d)
        k = np.clip(N @ to, 0, None)
        if casts and casters:
            k = k * ~shadowed(cen, to, casters)
        Lt += np.repeat(k, 4)[:, None] * lin(c) * s / math.pi
    for p, c, w in lights:
        dv = np.array(p) - V
        r2 = np.maximum((dv ** 2).sum(1), 0.05)
        k = np.clip((N4 * dv).sum(1) / np.sqrt(r2), 0, None) * w / (4 * math.pi ** 2) / r2
        Lt += k[:, None] * lin(c)
    return V, T, Lt


def corners(y):
    """The overscanned cloud render's frame at depth y (the game draws the layer as this quad)."""
    d = y + D
    hw = d * 18 * OVER / LENS
    hh = hw * 9 / 16
    cz = 1.5 + H_EYE - H_EYE * d / D
    return [[-hw, y, cz - hh], [hw, y, cz - hh], [hw, y, cz + hh], [-hw, y, cz + hh]]


def main(rdir, udir):
    os.makedirs(udir, exist_ok=True)
    groups = voxset.build_lunaire()
    lights = groups.pop("lights")
    casters = [groups[k] for k in ("stage", "near")]
    P, T, L = [], [], []
    for name, g in groups.items():
        if name.startswith("clouds"):
            continue
        v, t, l = bake(g, lights, casters if name in ("stage", "near") else [])
        P.append(v); T.append(t); L.append(l)
        print(name, len(v) // 4, "faces")
    P, T, L = np.concatenate(P), np.concatenate(T), np.concatenate(L)
    pi = np.round(P / voxset.B)
    assert np.abs(pi * voxset.B - P).max() < 1e-6 and np.abs(pi).max() < 32767, "vertices off the block lattice"
    ti = np.round(T * 64)
    col = np.clip(np.sqrt(L / 8.0), 0, 1)   # sqrt: light 0..8 with precision in the shadows
    rgba = np.concatenate([np.round(col * 255), np.full((len(col), 1), 255)], 1).astype(np.uint8)
    with open(f"{udir}/mesh.bytes", "wb") as f:
        f.write(b"VOX1" + struct.pack("<If", len(P), voxset.B))
        f.write(pi.astype("<i2").tobytes()); f.write(ti.astype("<u2").tobytes()); f.write(rgba.tobytes())
    ac, ag = voxset.atlas()
    glow = np.clip(ag.max(-1) / np.maximum(ac.max(-1), 1e-6), 0, 1)
    Image.fromarray(np.round(np.concatenate([ac, glow[..., None]], -1) * 255).astype(np.uint8)).save(f"{udir}/atlas.png")
    os.replace(f"{udir}/atlas.png", f"{udir}/atlas.bytes")  # PNG bytes: the game decodes it, no import settings
    layers = []
    for name, g in groups.items():
        if not name.startswith("clouds"):
            continue
        y = float(np.median(np.argwhere(g["c"] > 0)[:, 1]) * g["b"] + g["lo"][1])
        shutil.copy(f"{rdir}/layer_{name}.png", f"{udir}/{name}.bytes")
        layers.append({"file": name, "corners": sum(corners(y), [])})
    meta = {"dist": D, "eye": H_EYE, "lens": LENS, "expo": 1.25, "step": 0.8, "oline": 34.0, "fogk": 140.0, "d0": 30.0,
            "fog": "#8a5cb8", "layers": layers, "verts": int(len(P))}
    json.dump(meta, open(f"{udir}/meta.json", "w"), indent=1)
    print("ok", len(P) // 4, "faces,", os.path.getsize(f"{udir}/mesh.bytes") // 1024, "KB mesh")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
