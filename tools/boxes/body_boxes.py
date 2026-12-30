#!/usr/bin/env python3
"""Measures the body on every drawing (the frames.tsv of BodyDump.cs) and writes Core/BodyBoxTable.cs.
The box holds the head, trunk and legs: thin things (weapon, ponytail, sleeves, an arm or a leg stretched out) are left out.
  python3 tools/boxes/body_boxes.py frames.tsv        (numpy, Pillow)"""
import collections, os, sys
import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
ART = os.path.join(ROOT, 'assets', 'sprites')
SHEETS = {}
for line in open(os.path.join(ART, 'sheets.txt')):
    t = line.split()
    if t and t[0] == 'sheet':
        SHEETS[t[1], t[2]] = int(t[3]), int(float(t[4])), int(float(t[5])), float(t[6]), float(t[7]), float(t[8])
# Clips with a light painted in their drawings: the box never leans forward there.
WORN = {('h03', 'w0'), ('h03', 'w1')}
LIT = {('h01', c) for c in ('jab', 'jab3', 'w1_jab', 'w1_jab2', 'w1_jab3')}


def opened(m, k):
    """Morphological opening by a k x k square: what is thinner than k goes."""
    def fits(a, need):
        s = np.pad(np.pad(a, k).astype(int).cumsum(0).cumsum(1), ((1, 0), (1, 0)))
        return s[k:, k:] - s[:-k, k:] - s[k:, :-k] + s[:-k, :-k] >= need
    e = fits(m, k * k)            # e[y, x]: the square from (y - k, x - k) is full
    d = fits(e, 1)                # covered by one of those squares
    return d[k + 1:k + 1 + m.shape[0], k + 1:k + 1 + m.shape[1]]


seen = {}


def box(who, clip, frame, width, height):
    key = who, clip, frame
    if key in seen:
        return seen[key]
    n, fw, fh, ax, ay, px = SHEETS[who, clip]
    im = Image.open(os.path.join(ART, f'{who}_{clip}.png')).convert('RGBA')
    m = np.asarray(im.crop((frame * fw, 0, (frame + 1) * fw, fh)))[:, :, 3] > 128
    if not m.any() and frame > 0:  # a blank drawing (he has vanished): the body of the one before
        return box(who, clip, frame - 1, width, height)
    u = height / px               # world units per pixel
    body = opened(m, round(15 / u))
    if not body.any():
        body = m
    legs = opened(m, round(5 / u)) if m.any() else body
    ys, xs = np.nonzero(body)
    x = (np.median(xs) - ax) * u
    half = width * 0.55 if (who, clip) in LIT else width
    x = max(-half, min(0 if (who, clip) in LIT else half, x))
    top = (ay - ys.min()) * u + 2
    if (who, clip[:2]) in WORN:   # his white jacket and hair say where he stands, not the big weapon on his arms
        c = np.asarray(im.crop((frame * fw, 0, (frame + 1) * fw, fh))).astype(int)
        wys, wxs = np.nonzero(opened(m & (c[:, :, :3].min(2) > 150), 3))
        x = max(-half, min(half, (np.median(wxs) - ax) * u))
        top = min(top, (ay - wys.min()) * u + 9)   # and his horns
    near = np.abs((np.arange(fw) - ax) * u - x) < width * 0.5
    low = np.nonzero(legs[:, near].any(1))[0]
    bottom = (ay - (low.max() if len(low) else ys.max())) * u
    if abs(bottom) < 8:           # standing on the floor
        bottom = 0
    w = width
    if top - bottom < height * 0.55 and (who, clip) not in LIT:      # lying down: as long as the trunk
        lo, hi = (np.percentile(xs, 4) - ax) * u, (np.percentile(xs, 96) - ax) * u
        w = max(width, hi - lo)
        x = (lo + hi) / 2
    top = min(top, bottom + height)
    seen[key] = x - w / 2, bottom, w, max(top - bottom, 22)
    return seen[key]


rows = collections.OrderedDict()
for line in open(sys.argv[1]):
    who, slot, key, t, clip, frame, loop, w, h, dy = line.rstrip('\n').split('\t')
    if (who, clip) == ('h03', 'w1_knockdown'):  # his cannon stands up on him: the bare hands' box
        continue
    x, up, bw, bh = box(who, clip, int(frame), int(w), int(h))
    rows.setdefault((who, int(slot), int(key)), []).append((x, up - float(dy), bw, bh, loop == '1'))

keys = max(k for _, _, k in rows) + 1
out, total = {}, 0
bare = {}
for (who, slot, key), b in rows.items():
    if b[0][4]:
        b = [tuple(np.mean([q[:4] for q in b], 0))]
    runs = []
    for q in b:
        r = [round(float(v)) for v in q[:4]]
        if runs and max(abs(p - v) for p, v in zip(runs[-1][1:], r)) <= 1:
            runs[-1][0] += 1
        else:
            runs.append([1] + r)
    if slot < 0:
        bare[who, key] = runs
    elif bare.get((who, key)) == runs:
        continue                  # BodyBoxes.Of falls back on the bare hands' line
    total += len(runs)
    out.setdefault(who, []).append('                new short[] { ' + str((slot + 1) * keys + key) + ', ' +
                                   ', '.join(', '.join(map(str, r)) for r in runs) + ' },')
text = '''using System.Collections.Generic;

namespace ClashHorizon.Core
{
    // Written by tools/boxes/body_boxes.py: do not edit. A line: BodyBoxes' key, then ticks, x, up, width, height by drawing.
    static class BodyBoxTable
    {
        public static readonly Dictionary<string, short[][]> rows = new Dictionary<string, short[][]>
        {
'''
for who, ls in out.items():
    text += f'            ["{who}"] = new[]\n            {{\n' + '\n'.join(ls) + '\n            },\n'
text += '        };\n    }\n}\n'
open(os.path.join(ROOT, 'unity', 'Assets', 'Scripts', 'Core', 'BodyBoxTable.cs'), 'w').write(text)
print(total, 'boxes,', keys, 'keys')
