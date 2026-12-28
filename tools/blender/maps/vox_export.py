# Exports a voxel map set (voxset.py) for Unity: cube meshes with baked light and colours, the cloud layers as pictures
# and the camera/look constants. Lighting is baked here (sky, moon suns with one cast shadow, lanterns, corner shade), so
# the game only adds the cube edge highlight, glow, tone and fog (VoxelSet.shader). The cloud layers and previews are
# drawn by vox_view.js (the same shading in WebGL, headless Chromium); the sky picture is painted here.
# Run: python3 -I vox_export.py <work_dir> <unity_dir> <sky_png>
import sys, os, json, math, struct, gzip, subprocess
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import voxset

DIST, TILT, LENS, OVER = 19.5, math.radians(7.0), 35.0, 2.0   # the reference camera, cloud overscan
D, H_EYE = DIST * math.cos(TILT), DIST * math.sin(TILT)
WORLD = ("#4a2a78", 0.9)
SUNS = (((-0.45, 0.35, -0.82), "#ece0ff", 4.0, True), ((-0.3, -0.75, -0.55), "#a8b0ff", 2.5, False),
        ((0.1, 0.3, 0.95), "#d070c8", 1.5, False))   # travel direction, colour, strength, casts a shadow
GI = 1.6   # the sky light also stands in for bounces
LOOK = {"expo": 1.25, "fogk": 140.0, "d0": 30.0, "fog": "#8a6ad0", "edge": 0.32}
SKY = {"top": "#0c1248", "mid": "#33207a", "horizon": "#b070c0", "below": "#241052", "moon": "#f4e4ff", "halo": "#c8a0ff"}
LAYER_W = {"clouds_near": 4096, "clouds_mid": 4096, "clouds_far": 2048, "clouds_horizon": 2048}


def lin(h):
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def shadowed(P, L, grids):
    """True where the ray from P towards the light L hits a cube of one of the grids."""
    hit = np.zeros(len(P), bool)
    for k in range(1, 60):
        Q = P + L * (k * 0.084)   # steps of 0.7 old blocks: about 5 BU of reach
        for g in grids:
            i = np.floor((Q - np.array(g["lo"])) / g["b"]).astype(np.int64)
            ok = np.all((i >= 0) & (i < np.array(g["c"].shape)), 1)
            j = i[ok]
            hit[np.flatnonzero(ok)[g["c"][j[:, 0], j[:, 1], j[:, 2]] > 0]] = True
    return hit


def bake(grp, lights, casters):
    """Vertices (4F, 3), linear light per vertex (4F, 3), colour (F, 3) and glow (F,) for one group."""
    V, N, ao, col, glow = voxset.faces(grp)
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
    return V, Lt, col, glow


def write_mesh(path, parts):
    """mesh.bytes, gzip: "VOX2", uint32 faces, float unit (BU); per vertex int16 x3 (units); per vertex rgba8 light
    (sqrt(light / 8)); per face rgba8 colour (sRGB) with the glow in alpha."""
    P = np.concatenate([p[0] for p in parts]); L = np.concatenate([p[1] for p in parts])
    C = np.concatenate([p[2] for p in parts]); G = np.concatenate([p[3] for p in parts])
    order = np.argsort(P[:, 1].reshape(-1, 4).mean(1), kind="stable")   # near faces first: the depth test skips what they hide
    vo = (order[:, None] * 4 + np.arange(4)).ravel()
    P, L, C, G = P[vo], L[vo], C[order], G[order]
    u = voxset.B
    pi = np.round(P / u)
    assert np.abs(pi * u - P).max() < 1e-6 and np.abs(pi).max() < 32767, "vertices off the cube lattice"
    li = np.concatenate([np.round(np.clip(np.sqrt(L / 8.0), 0, 1) * 255), np.full((len(L), 1), 255)], 1).astype(np.uint8)
    ci = np.round(np.concatenate([C, np.clip(G, 0, 1)[:, None]], 1) * 255).astype(np.uint8)
    with gzip.open(path, "wb", 6) as f:
        f.write(b"VOX2" + struct.pack("<If", len(C), u))
        f.write(pi.astype("<i2").tobytes()); f.write(li.tobytes()); f.write(ci.tobytes())
    return len(C)


def corners(y):
    """The overscanned cloud picture's frame at depth y, seen from the reference eye (the game draws it as this quad)."""
    d = y + D
    hw = d * 18 * OVER / LENS
    hh = hw * 9 / 16
    cz = 1.5 + H_EYE - H_EYE * d / D
    return [[-hw, y, cz - hh], [hw, y, cz - hh], [hw, y, cz + hh], [-hw, y, cz + hh]]


def sky(path, W=1920, H=1080):
    """Smooth painted sky: deep blue to violet to a pink horizon, a long fall to the dark below it, the moon, stars."""
    hy = H * (0.5 - math.tan(TILT) * LENS / 36 * 16 / 9)   # the reference camera's horizon row
    y = np.arange(H, dtype=np.float64)[:, None, None]
    c = {k: np.array([int(v[i:i + 2], 16) / 255 for i in (1, 3, 5)]) for k, v in SKY.items()}
    t1 = np.clip(y / (hy * 0.55), 0, 1); t2 = np.clip((y - hy * 0.55) / (hy * 0.45), 0, 1)
    t3 = np.clip((y - hy) / (H - hy), 0, 1) ** 0.7
    img = np.where(y < hy * 0.55, c["top"] * (1 - t1) + c["mid"] * t1,
                   np.where(y < hy, c["mid"] * (1 - t2 ** 1.6) + c["horizon"] * t2 ** 1.6, c["horizon"] * (1 - t3) + c["below"] * t3))
    img = np.broadcast_to(img, (H, W, 3)).copy()
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float64)
    rng = np.random.default_rng(7)
    for _ in range(420):  # stars: small, a few brighter, none below the horizon
        sx, sy, a = rng.uniform(0, W), rng.uniform(0, hy * 0.92), rng.uniform(0.25, 0.9) ** 2
        r = 0.7 if a < 0.5 else 1.1
        m = np.exp(-((xx[int(sy) - 3:int(sy) + 4, int(sx) - 3:int(sx) + 4] - sx) ** 2 +
                     (yy[int(sy) - 3:int(sy) + 4, int(sx) - 3:int(sx) + 4] - sy) ** 2) / (2 * r * r)) * a
        if m.shape == (7, 7):
            img[int(sy) - 3:int(sy) + 4, int(sx) - 3:int(sx) + 4] += m[..., None] * (1 - img[int(sy) - 3:int(sy) + 4, int(sx) - 3:int(sx) + 4])
    mx, my, mr = 0.68 * W, hy - 0.035 * W, 0.095 * W
    dd = np.hypot(xx - mx, yy - my)
    halo = np.clip(1 - (dd - mr) / (mr * 2.2), 0, 1) ** 2.2 * 0.55
    img = img * (1 - halo[..., None]) + c["halo"] * halo[..., None]
    disc = np.clip(mr - dd + 0.5, 0, 1)[..., None]   # an antialiased rim
    moon = c["moon"] * (1 - 0.1 * np.clip(1.2 - (((xx - mx + 0.35 * mr) / (0.36 * mr)) ** 2 + ((yy - my + 0.1 * mr) / (0.5 * mr)) ** 2), 0, 1)[..., None]
                        - 0.08 * np.clip(1.2 - (((xx - mx - 0.4 * mr) / (0.2 * mr)) ** 2 + ((yy - my - 0.2 * mr) / (0.16 * mr)) ** 2), 0, 1)[..., None])
    img = img * (1 - disc) + moon * disc
    Image.fromarray(np.round(np.clip(img, 0, 1) * 255).astype(np.uint8)).save(path)


def haze_below(png):
    """Under the horizon's cloud banks the eye looks down past every cloud into the painted sky, which leaves flat holes
    with straight edges between the nearer clouds. Fill it in this farthest layer instead: an opaque haze continuing the
    banks' lowest colour downwards, darkening slowly, behind the clouds (so it follows the 3D horizon as the camera moves)."""
    im = np.asarray(Image.open(png)).astype(np.float64) / 255
    a = im[:, :, 3]
    H, W = a.shape
    rows = np.flatnonzero((a > 0.99).mean(1) > 0.02)            # rows the banks really cover
    r0 = int(np.percentile(rows, 90))                             # the banks' bottom
    band = im[r0 - 12:r0][a[r0 - 12:r0] > 0.99][:, :3]
    top = np.median(band, 0)
    deep = top * 0.55 + np.array([0.07, 0.04, 0.2]) * 0.45
    t = np.clip((np.arange(H) - r0 + 6) / (H - r0), 0, 1)[:, None] ** 0.8
    fill = (top * (1 - t) + deep * t)[:, None, :]                # (H, 1, 3)
    rng = np.random.default_rng(3)                                # faint long streaks, as a far cloud sea
    streak = np.asarray(Image.fromarray(rng.normal(0, 1, (max(H // 10, 2), max(W // 80, 2))).astype(np.float32)).resize((W, H), Image.BICUBIC))
    fill = fill * (1 + 0.05 * np.clip(streak, -2, 2))[..., None]
    k = np.clip((np.arange(H) - (r0 - 30)) / 48, 0, 1)[:, None]   # it fades in softly from behind the banks: no hard line
    out = im.copy()
    out[:, :, :3] = im[:, :, :3] + (1 - a[..., None]) * fill * k[..., None]
    out[:, :, 3] = a + (1 - a) * k
    Image.fromarray(np.round(np.clip(out, 0, 1) * 255).astype(np.uint8)).save(png)


def trim(png, L, pad=4):
    """Crops a cloud layer to its clouds (most of each picture is empty air the game would still blend over the frame)
    and moves the quad's corners (BL, BR, TR, TL) to match."""
    im = Image.open(png)
    a = np.asarray(im)[:, :, 3]
    rows, cols = np.flatnonzero(a.any(1)), np.flatnonzero(a.any(0))
    H, W = a.shape
    r0, r1 = max(rows[0] - pad, 0), min(rows[-1] + 1 + pad, H)
    c0, c1 = max(cols[0] - pad, 0), min(cols[-1] + 1 + pad, W)
    im.crop((c0, r0, c1, r1)).save(png)
    k = L["corners"]
    xl, xr, y, zb, zt = k[0], k[3], k[1], k[2], k[8]
    x = lambda u: xl + (xr - xl) * u
    z = lambda v: zb + (zt - zb) * v
    u0, u1, vb, vt = c0 / W, c1 / W, 1 - r1 / H, 1 - r0 / H
    L["corners"] = [x(u0), y, z(vb), x(u1), y, z(vb), x(u1), y, z(vt), x(u0), y, z(vt)]


def main(wdir, udir, sky_png):
    os.makedirs(wdir, exist_ok=True); os.makedirs(udir, exist_ok=True)
    groups = voxset.build_lunaire()
    lights = groups.pop("lights")
    casters = [groups[k] for k in ("stage", "near")]
    parts, layers = [], []
    for name, g in groups.items():
        cloud = name.startswith("clouds")
        part = bake(g, lights, [] if cloud else casters if name in ("stage", "near") else [])
        print(name, len(part[2]), "faces")
        if not cloud:
            parts.append(part)
            continue
        write_mesh(f"{wdir}/{name}.vox", [part])
        y = float(np.median(np.argwhere(g["c"] > 0)[:, 1]) * g["b"] + g["lo"][1])
        layers.append({"file": name, "corners": sum(corners(y), []), "w": LAYER_W[name]})
    n = write_mesh(f"{udir}/mesh.bytes", parts)
    meta = dict(LOOK, dist=D, eye=H_EYE, lens=LENS, layers=layers, faces=n)
    json.dump(meta, open(f"{udir}/meta.json", "w"), indent=1)
    here = os.path.dirname(os.path.abspath(__file__))
    for L in layers:   # each cloud layer drawn alone from the reference eye, onto its quad
        subprocess.run(["node", f"{here}/vox_view.js", "layer", f"{wdir}/{L['file']}.vox", f"{udir}/meta.json",
                        L["file"], f"{udir}/{L['file']}.png"], check=True)
        if L is layers[-1]:
            haze_below(f"{udir}/{L['file']}.png")
        trim(f"{udir}/{L['file']}.png", L)
        os.replace(f"{udir}/{L['file']}.png", f"{udir}/{L['file']}.bytes")   # PNG bytes: the game decodes them
    json.dump(meta, open(f"{udir}/meta.json", "w"), indent=1)   # with the trimmed corners
    sky(sky_png)
    print("ok", n, "faces,", os.path.getsize(f"{udir}/mesh.bytes") // 1024, "KB mesh")


if __name__ == "__main__":
    main(*sys.argv[1:4])
