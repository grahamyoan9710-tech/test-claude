#!/usr/bin/env python3
"""Import Hakuen's batch 4 clips (b4/clips/<move>) into the game: assets/sprites/h01_w0_<anim>.png + sheets.txt lines.
Usage (from the repo root): python3 tools/pixellab/pxa/h01/b4/work/import4.py
Air clips stand 30 px lower than the drawings' floor row (360): the game's air pose is drawn 82 px above the feet, the
drawings' 52. usmash rises into that air pose and the dive sinks to the feet (so the landing blow does not pop), both eased.
Writes the ticks of clips/ticks.json at the end of each line and keeps sheets.txt in its order."""
import json, os, subprocess, sys, tempfile
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), *[".."] * 6))
CLIPS = os.path.join(ROOT, "tools/pixellab/pxa/h01/b4/clips")
INDEX = os.path.join(ROOT, "assets/sprites/sheets.txt")
# drawn move -> (game clip, anchor y, px down per drawing)
MOVES = {
    "usmash": ("w0_usmash", 360, [0, 0, 0, 0, 0, 0, -6, -12, -18, -24, -28, -30]),
    "uair": ("w0_uair", 390, None),
    "dair": ("w0_dair", 390, [0, 0, 0, 0, 0, 15, 30, 30, 30, 30, 30, 30, 30, 20, 10, 5, 0]),
    "dsmash": ("w0_bair", 360, None),  # the landing blow is the BAir id in the game
    "fsmash": ("w0_fsmash", 390, None),
}

ticks = json.load(open(os.path.join(CLIPS, "ticks.json")))
ticks["dair"][13:] = [1, 2, 2, 2]  # the slam lasts 44 ticks, not 48: its ease back to the air pose is 4 ticks shorter
ticks["dsmash"][:2] = [0, 5]  # the landing blow comes out of the dive, never from the guard: its drawing 0 is skipped
before = open(INDEX).read().splitlines()
for move, (anim, ay, shift) in MOVES.items():
    src = os.path.join(CLIPS, move)
    names = sorted(f for f in os.listdir(src) if f.startswith("f_"))
    assert len(names) == len(ticks[move]) and (shift is None or len(shift) == len(names)), move
    with tempfile.TemporaryDirectory() as tmp:
        for k, n in enumerate(names):
            im = Image.open(os.path.join(src, n)).convert("RGBA")
            if shift and shift[k]:
                moved = Image.new("RGBA", im.size)
                moved.alpha_composite(im, (0, shift[k]))
                assert im.getbbox() is None or im.getbbox()[3] + shift[k] <= ay, (move, k)  # nothing under the feet
                im = moved
            im.save(os.path.join(tmp, n))
        subprocess.run([sys.executable, os.path.join(ROOT, "scripts/import_clip.py"), "h01", anim, tmp, "--keep-first",
                        "--anchor", "200", str(ay), "--pxh", "156"], check=True)
    key = f"sheet h01 {anim} "
    line = next(l for l in open(INDEX).read().splitlines() if l.startswith(key))
    line += " 0 " + ",".join(map(str, ticks[move]))
    # back in the old order: replace the clip's line, or put it after the last h01 line that sorts before it
    old = [i for i, l in enumerate(before) if l.startswith(key)]
    if old:
        before[old[0]] = line
    else:
        at = max(i for i, l in enumerate(before) if l.startswith("sheet h01 ") and l < line)
        before.insert(at + 1, line)
open(INDEX, "w").write("\n".join(before) + "\n")
