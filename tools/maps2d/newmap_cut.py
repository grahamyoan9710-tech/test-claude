"""Cut a new map's PixelLab backdrop (688x384) into parallax layers: sky (filled where the others hide it), mid, near.

python3 tools/maps2d/newmap_cut.py MAP OUT_DIR      MAP: volcano | temple | storm
Each layer is a set of hand-drawn zones (backdrop px) that a watershed snaps to the drawn outlines within BAND px of
their edge. A layer drawn later wins where zones
overlap. OUT_DIR gets <map>_sky/mid/near.png (native size) and <map>_check.png (mid red, near blue).
"""
import os
import sys
import numpy as np
import cv2
from PIL import Image

ROOT = __file__.rsplit('/tools/', 1)[0]
ART = ROOT + '/tools/pixellab/pxa/arenas/'
BAND = 6  # px each side of a zone's edge where the cut snaps to the art

# zones per layer, in backdrop px. A chain or a hook stays on the layer of the wall behind it: cut out alone it takes a
# block of that wall along. "under": mid goes on that many px under near, painted, so a slide opens no strip of sky.
MAPS = {
    'volcano': {
        'bg': 'volcano_bg_k',
        'mid': [  # the left wall, its furnace, chains and forge island, the lava fall; the right forge island
            [(0, 0), (126, 0), (130, 28), (160, 28), (163, 70), (176, 45), (198, 45), (203, 110), (226, 118), (230, 87),
             (242, 87), (248, 140), (265, 145), (270, 168), (284, 168), (288, 200), (295, 212), (280, 232), (258, 245),
             (232, 270), (160, 270), (128, 242), (125, 384), (0, 384)],
            [(405, 216), (412, 190), (418, 140), (436, 130), (456, 138), (458, 80), (473, 80), (478, 140), (495, 135),
             (503, 106), (530, 106), (533, 132), (575, 132), (575, 248), (490, 262), (470, 268), (440, 246)],
        ],
        'near': [  # the dark cliffs at both sides, the scaffold with its chain and weight
            [(0, 0), (64, 0), (55, 20), (50, 46), (43, 38), (30, 58), (20, 80), (14, 105), (6, 125), (0, 131)],
            [(0, 163), (8, 178), (12, 207), (20, 250), (28, 285), (36, 307), (47, 293), (54, 299), (62, 325), (80, 365),
             (86, 382), (100, 365), (116, 384), (0, 384)],
            [(553, 0), (688, 0), (688, 384), (552, 384), (552, 160), (540, 160), (540, 143), (553, 143)],
        ],
        'under': 14,
    },
    'temple': {
        'bg': 'temple_bg_l',
        'mid': [  # the arcade on its rock (the little shrine right of it stays far)
            [(125, 45), (140, 25), (200, 28), (215, 42), (290, 48), (352, 68), (352, 86), (327, 96), (327, 186),
             (302, 202), (272, 192), (252, 216), (200, 236), (165, 232), (160, 202), (150, 177), (125, 172)],
        ],
        'near': [  # the broken pillar and rock at the left, the statue head, pillar and corals at the right
            [(0, 0), (62, 0), (62, 40), (22, 110), (42, 150), (112, 158), (152, 175), (167, 200), (132, 232),
             (82, 252), (42, 262), (0, 272)],
            [(478, 25), (530, 18), (600, 12), (640, 18), (688, 0), (688, 322), (600, 322), (560, 292), (520, 282),
             (478, 242), (468, 200), (478, 150), (472, 90)],
        ],
    },
    'storm': {
        'bg': 'storm_bg_l',
        'mid': [  # the mountain sides and their forests, left and right of the bridge
            [(0, 75), (60, 80), (130, 105), (200, 175), (262, 250), (300, 300), (0, 300)],
            [(688, 50), (688, 300), (470, 300), (520, 230), (585, 160), (630, 90)],
        ],
        'near': [  # the forest at the bottom, the tall pines at both edges
            [(0, 120), (40, 110), (90, 150), (100, 270), (180, 262), (300, 285), (420, 292), (540, 265), (600, 250),
             (612, 140), (650, 120), (688, 110), (688, 384), (0, 384)],
        ],
        'bolts': True,
    },
}


def zone(pts, h, w):
    m = np.zeros((h, w), np.uint8)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 1)
    return m


def layer(rgb, zones):
    h, w = rgb.shape[:2]
    want = np.zeros((h, w), np.uint8)
    for z in zones:
        want |= zone(z, h, w)
    k = np.ones((2 * BAND + 1, 2 * BAND + 1), np.uint8)
    marks = np.full((h, w), 2, np.int32)  # sure backdrop
    marks[cv2.dilate(want, k) == 1] = 0   # undecided: the flood stops on the drawn outlines
    marks[cv2.erode(want, k) == 1] = 1    # sure layer
    cv2.watershed(rgb[:, :, ::-1].copy(), marks)
    m = (marks == 1).astype(np.uint8)
    m |= ((marks == -1) & (want == 1)).astype(np.uint8)  # the ridge line itself: the outline belongs to the shape
    return m


def fill(rgb, hole):
    """The sky behind the layers: each hidden run of a row mirrors the sky beside it, then a vertical blur hides seams."""
    out = cv2.inpaint(rgb, hole, 5, cv2.INPAINT_TELEA)
    h, w = hole.shape
    for y in range(h):
        row, x = hole[y], 0
        while x < w:
            if not row[x]:
                x += 1
                continue
            a = x
            while x < w and row[x]:
                x += 1
            b = x - 1
            for xi in range(a, b + 1):
                left = a > 0 and (b == w - 1 or xi - a < b - xi)
                src = 2 * a - xi - 1 if left else 2 * b - xi + 1
                if 0 <= src < w and not row[src]:
                    out[y, xi] = rgb[y, src]
    return np.where(hole[..., None] == 1, cv2.GaussianBlur(out, (1, 5), 0), out)


def main(name, out):
    cfg = MAPS[name]
    os.makedirs(out, exist_ok=True)
    rgb = np.array(Image.open(ART + cfg['bg'] + '/f_00.png').convert('RGB'))
    mid = layer(rgb, cfg['mid'])
    near = layer(rgb, cfg['near'])
    behind = np.where(near[..., None] == 1, fill(rgb, near), rgb)
    under = 2 * cfg.get('under', 0) + 1
    mid &= 1 - cv2.erode(near, np.ones((under, under), np.uint8))
    hole = cv2.dilate(mid | near, np.ones((3, 3), np.uint8))  # rims ride with their layer, not the sky
    sky = fill(rgb, hole)
    if cfg.get('bolts'):  # the painted lightning becomes two flashes (left, right); the sky keeps only its clouds
        f = rgb.astype(np.int32)
        bolt = ((f.mean(2) > 165) & (f[..., 2] > 200) & (f[..., 2] - f[..., 0] > 20)).astype(np.uint8)
        bolt[200:] = 0
        bolt = cv2.dilate(bolt, np.ones((3, 3), np.uint8))
        sky = cv2.inpaint(sky, bolt, 3, cv2.INPAINT_TELEA)
        for i, (x0, x1) in enumerate(((0, 330), (330, rgb.shape[1]))):
            b = np.zeros_like(bolt); b[:, x0:x1] = bolt[:, x0:x1]
            Image.fromarray(np.dstack([rgb, b * 255]).astype(np.uint8)).save(f'{out}/{name}_bolt{i + 1}.png')

    def save(part, a):
        img = sky if part == 'sky' else behind if part == 'mid' else rgb
        Image.fromarray(np.dstack([img, a * 255]).astype(np.uint8)).save(f'{out}/{name}_{part}.png')
    save('sky', np.ones_like(mid))
    save('mid', mid)
    save('near', near)
    chk = rgb.astype(np.float32)
    chk[mid == 1] = chk[mid == 1] * 0.5 + np.array([255, 0, 0]) * 0.5
    chk[near == 1] = chk[near == 1] * 0.5 + np.array([0, 80, 255]) * 0.5
    Image.fromarray(chk.astype(np.uint8)).resize((rgb.shape[1] * 2, rgb.shape[0] * 2), Image.NEAREST).save(f'{out}/{name}_check.png')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
