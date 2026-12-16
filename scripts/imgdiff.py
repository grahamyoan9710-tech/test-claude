#!/usr/bin/env python3
"""Pixel parity of two frames (the raylib reference, the Unity shot): the share of pixels whose channels differ by
more than --tol inside --box, failing above --max percent. --out writes reference | shot | differing pixels in red.

usage: imgdiff.py REF.png SHOT.png [--tol 2] [--max 1.0] [--box X,Y,W,H] [--out SIDE.png]
"""
import argparse
import sys

from PIL import Image, ImageChops


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("ref")
    ap.add_argument("shot")
    ap.add_argument("--tol", type=int, default=2)
    ap.add_argument("--max", type=float, default=1.0)
    ap.add_argument("--box", default=None)
    ap.add_argument("--out", default=None)
    a = ap.parse_args()
    ref, shot = Image.open(a.ref).convert("RGB"), Image.open(a.shot).convert("RGB")
    if ref.size != shot.size:
        sys.exit(f"sizes differ: {ref.size} vs {shot.size}")
    x, y, w, h = map(int, a.box.split(",")) if a.box else (0, 0, *ref.size)
    # a pixel differs when its largest channel difference passes the tolerance
    diff = ImageChops.difference(ref, shot).crop((x, y, x + w, y + h))
    worst = Image.eval(ImageChops.lighter(ImageChops.lighter(*diff.split()[:2]), diff.split()[2]), lambda v: 255 if v > a.tol else 0)
    bad = worst.histogram()[255]
    pct = 100.0 * bad / (w * h)
    print(f"{a.shot}: {bad} of {w * h} pixels differ ({pct:.3f}%, max {a.max}%)")
    if a.out:
        mask = Image.new("L", ref.size, 0)
        mask.paste(worst, (x, y))
        marked = Image.composite(Image.new("RGB", ref.size, (255, 0, 0)), Image.eval(shot, lambda v: v // 3), mask)
        side = Image.new("RGB", (ref.width * 3, ref.height))
        for i, im in enumerate((ref, shot, marked)):
            side.paste(im, (i * ref.width, 0))
        side.save(a.out)
    sys.exit(0 if pct <= a.max else 1)


if __name__ == "__main__":
    main()
