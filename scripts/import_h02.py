#!/usr/bin/env python3
"""Fuyuri's drawings, effects and portraits, from tools/pixellab/pxa/h02 to assets/sprites and its sheets.txt.

Usage: scripts/import_h02.py [EFFECTS_DIR]    (the effects are only copied when their folder is given: pfx_h02_*.png with
their .line files, as tools/blender/h02_*.py write them). Running it twice changes nothing.

A clip is a list of drawings and how long each one shows, in game ticks: the timings yoyo approved. The loader reads them
from the last field of the sheet line, and RosterH02.cs gives the moves the same lengths (FighterArtTests checks it).
"""
import re
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as nd

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools/pixellab/tools"))
from moveclips import frame, toned  # noqa: E402

PXA, OUT = ROOT / "tools/pixellab/pxa/h02", ROOT / "assets/sprites"
HEIGHT, FEET = 150, 128          # her height in pixels, the column between her feet

# name: ticks of each drawing, from the first one on; or (drawings, ticks); or (clip to take them from, drawings, ticks)
ONCE = {
    "jab": [2, 1, 4, 2, 2, 3, 4], "jab2": [2, 2, 4, 2, 2, 3, 4], "jab3": [2, 3, 1, 7, 6, 6, 6],
    "ftilt": [3, 3, 4, 5, 8, 7], "utilt": [4, 2, 3, 7, 7, 5], "dtilt": [2, 3, 3, 3, 4, 4, 3], "dashattack": [2, 3, 4, 8, 7, 6, 6],
    "fsmash": [5, 9, 4, 10, 7, 6, 5], "usmash": [4, 7, 4, 10, 6, 6, 5], "dsmash": [4, 4, 5, 8, 10, 8, 7],
    "nair": [3, 3, 6, 8, 6, 7, 7], "fair": [4, 6, 4, 6, 8, 7, 7], "bair": [3, 4, 3, 4, 6, 6, 6], "uair": [2, 4, 4, 5, 5, 5, 5],
    "dair": [5, 7, 5, 6, 8, 7, 6], "nspecial": [7, 7, 5, 9, 7, 6], "sspecial": [5, 3, 4, 5, 9, 6, 6], "uspecial": [5, 4, 7, 7, 16],
    "dspecial": [10, 20, 5, 9, 7, 7], "grab": [5, 5, 10, 10], "pummel": [3, 6, 5, 5], "fthrow": [5, 5, 4, 6, 6, 4],
    "bthrow": [6, 10, 5, 5, 6, 4], "uthrow": [4, 8, 6, 9, 5], "dthrow": [5, 6, 3, 7, 7, 6], "ledgeattack": [5, 6, 5, 6, 5, 5],
    "getupattack": ("dsmash", range(7), [6, 6, 4, 6, 4, 3, 3]),
    "ultimate": [29, 12, 10, 6, 6, 6, 12, 16, 18, 6, 14, 6, 6, 9, 9], "victory": [14, 14, 8, 10, 40, 8, 40],
    "climb": [2, 4, 4, 4, 4], "getup": [4, 8, 7, 7, 5], "knockdown": [14, 3, 3, 1],   # the game starts it halfway: she is already falling
    "hurt": [3, 6, 5], "airhurt": [14], "fall": [1, 1], "jumpsquat": [1], "crouch": [1], "jump": [7, 7, 6], "land": [5, 6],
    "shield": [1, 5], "roll": [3, 4, 5, 5, 5, 6], "spotdodge": [4, 14, 6], "airdodge": [25, 9],
    "w0_jab": [3, 2, 3, 3, 2, 2, 9], "w0_jab2": [2, 2, 2, 4, 3, 3, 10], "w0_jab3": [2, 2, 2, 2, 5, 6, 5, 5, 5],
    "w0_ftilt": [6, 4, 8, 8, 6], "w0_utilt": [5, 2, 2, 3, 12, 6], "w0_dtilt": [5, 3, 5, 5, 4], "w0_nair": [4, 2, 2, 2, 2, 2, 2, 22],
    "w0_fair": [8, 2, 4, 7, 9, 8], "w0_uspecial": [6, 2, 3, 7, 3, 3, 3, 10],
    "w0_nspecial": ([*range(8), *range(8), 8, 9], [2] * 16 + [7, 6]), "w0_sspecial": [6, 5, 4, 11, 7, 6], "w0_dspecial": [7, 6, 2, 4, 14, 7, 6],
    "w0_ultimate": ([0, 1, 2, 3, 4, 5, 6, 2, 3, 4, 7, 8, 9, 10, 11, 12, 13, 14, 15], [35, 7, 11, 4, 5, 5, 6, 6, 4, 4, 5, 7, 8, 5, 6, 21, 8, 7, 8]),
    "w1_ultimate": ([0, 1, 2, 3, 4, 5, 6, 7, 6, 7], [16, 14, 8, 34, 5, 14, 6, 27, 5, 36]),
    "w1_jab": [2, 2, 4, 3, 3, 3, 3], "w1_jab2": [2, 3, 4, 3, 3, 3, 4], "w1_jab3": [3, 4, 2, 7, 6, 6, 6], "w1_nair": [3, 2, 6, 8, 6, 6, 5],
    "w1_nspecial": [7, 7, 5, 9, 7, 6], "w1_sspecial": [11, 5, 6, 9, 7],
    "w1_uspecial": ([0, 1, 2, 3, 4, 3, 4, 1, 2, 3, 4], [6] + [5] * 10), "w1_dspecial": [12, 14, 8, 8],
}
for w in ("w0_", "w1_"):         # the same moves with the weapon in her hands
    for c in ("ledgeattack", "getup", "hurt", "airhurt", "fall", "jumpsquat", "jump", "land", "shield", "roll", "spotdodge", "airdodge"):
        ONCE[w + c] = ONCE[c]
    ONCE[w + "crouch"] = (w + "jumpsquat", [0], [1])
LOOPS = {  # drawings, frames a second (the walk and the run follow the ground covered instead)
    "idle": (12, 10), "walk": (8, 15), "run": (8, 15), "tumble": (8, 15), "ledge": (4, 6), "hold": (2, 6), "grabbed": (1, 6), "dizzy": (6, 6.67),
    "w0_idle": (12, 10), "w0_walk": (8, 15), "w0_run": (8, 15), "w1_idle": (12, 10), "w1_walk": (8, 15), "w1_run": (8, 15)}

# The ledge: where her feet are, from the edge, on the approved preview; the game holds her body at HANG.
W, H = 42 / .64, HEIGHT
HANG = np.array((-(W / 2 + 2 / .64), -.75 * H))
LEDGE = (-22, -126)
CLIMB = ((-22, -122), (-17, -88), (-4, -39), (28, 0), (37, 0))


def climbing(t):
    """Her body t ticks into the climb (FighterUpdate.UpdateLedge), in pixels from the edge."""
    s = t / 18
    s = s * s * (3 - 2 * s)
    return HANG + (np.array((.7 * W, 0)) - HANG) * s + (0, np.sin(np.pi * s) * 20 / .64)


def drawing(clip, i):
    if clip == "crouch":
        a = np.asarray(frame("ward_a1", 7))
    else:
        a = np.asarray(Image.open(PXA / clip / f"f_{i:02d}.png").convert("RGBA"))
    return a if clip.endswith("idle") else toned(a)


def sheet(name, clip, order, ticks, fps, loop):
    pics = [drawing(clip, i) for i in order]
    soles = pics[0].shape[0] - 13
    moved = [(0, 0)] * len(pics)
    if name == "ledge":
        moved = [np.subtract(LEDGE, HANG)] * len(pics)
    if name == "climb":
        starts = np.cumsum([0, *ticks[:-1]])
        moved = [np.subtract(at, climbing(t + d / 2)) for at, t, d in zip(CLIMB, starts, ticks)]
    moved = [(round(x), -round(y)) for x, y in moved]
    boxes = [Image.fromarray(p).getchannel("A").getbbox() for p in pics]
    x0, y0 = (min(b[k] + m[k] for b, m in zip(boxes, moved)) - 2 for k in (0, 1))
    x1, y1 = (max(b[k + 2] + m[k] for b, m in zip(boxes, moved)) + 2 for k in (0, 1))
    w, h = x1 - x0, y1 - y0
    strip = Image.new("RGBA", (w * len(pics), h))
    for i, (p, b, m) in enumerate(zip(pics, boxes, moved)):
        strip.paste(Image.fromarray(p).crop(b), (i * w + b[0] + m[0] - x0, b[1] + m[1] - y0))
    strip.save(OUT / f"h02_{name}.png")
    line = f"sheet h02 {name} {len(pics)} {w} {h} {FEET - x0} {soles - y0} {HEIGHT} {int(loop)} -1 {fps}"
    return line if loop else line + " 0 " + ",".join(map(str, ticks))


def portraits():
    shutil.copy(ROOT / "art/portraits/portrait_02.png", OUT / "h02_art.png")
    for icon, art in (("a", "glaive"), ("b", "talismans")):
        im = Image.open(PXA / "weapons" / f"{art}.png").convert("RGBA")
        im.crop(im.getbbox()).save(OUT / f"h02_icon_{icon}.png")
    bust = Image.new("RGB", (240, 286), "white")                       # her face where Hakuen's is on his
    bust.paste(Image.open(ROOT / "docs/refonte/ref_persos_v2.png").convert("RGB").crop((396, 0, 636, 276)), (0, 10))
    a = np.asarray(bust).astype(int)
    lab, _ = nd.label((a.min(2) > 225) & (a.max(2) - a.min(2) < 18))
    outside = np.isin(lab, np.setdiff1d(np.unique(np.r_[lab[:60].ravel(), lab[:, 0], lab[:, -1]]), 0))   # and inside her hair loop
    keep = nd.label(~outside)[0]
    keep = keep == np.bincount(keep.ravel())[1:].argmax() + 1          # her, not her neighbours
    Image.fromarray(np.dstack([a, keep * 255]).astype(np.uint8)).save(OUT / "h02_portrait.png")


def effects(src):
    out, loops = [], {"charm": 25, "palm": 31, "mark": 0, "lift": 0, "lift_front": 0, "trap": 0}   # and what a hitbox's radius is on the shots, in pixels
    for f in sorted(src.glob("*.png.line")):
        t = f.read_text().split()[:12]
        name = t[1].removeprefix("pfx_h02_")
        if name in loops:
            t[8], t[9] = "1", str(loops[name])
        Image.open(f.with_suffix("")).save(OUT / f"fx_{t[1]}.png", optimize=True)
        out.append(" ".join(t))
    assert out, f"no effects in {src}"  # main() drops the old lines
    return out


def main():
    lines = [sheet(n, n, range(d), None, fps, True) for n, (d, fps) in LOOPS.items()]
    for n, v in ONCE.items():
        clip, order, ticks = (n, range(len(v)), v) if isinstance(v, list) else (n, *v) if len(v) == 2 else v
        assert len(order) == len(ticks), n
        lines.append(sheet(n, clip, order, ticks, 15, False))
    portraits()
    index = OUT / "sheets.txt"
    text = index.read_text()
    text = re.sub(r"^sheet h02 .*\n", "", text, flags=re.M)
    if len(sys.argv) > 1:
        lines += effects(Path(sys.argv[1]))
        text = re.sub(r"^fx pfx_h02_.*\n", "", text, flags=re.M)
    index.write_text(text.rstrip("\n") + "\n" + "\n".join(sorted(lines)) + "\n")
    print(len(lines), "lines")


if __name__ == "__main__":
    main()
