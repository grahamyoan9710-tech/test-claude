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

# zones per layer, in backdrop px; "thin" boxes (chains, hooks) hug a hanging object tightly: it goes to that layer
# whole (the snap loses lines 1-3 px wide), and the layers behind get what it hides painted in
MAPS = {
    'volcano': {
        'bg': 'volcano_bg_k',
        'mid': [  # the two forge islands, the left one's lava fall
            [(25, 95), (60, 40), (95, 25), (140, 30), (165, 60), (230, 70), (242, 105), (265, 140), (302, 165),
             (302, 225), (262, 237), (232, 264), (160, 270), (128, 242), (125, 384), (84, 384), (84, 226), (40, 216),
             (25, 200)],
            [(405, 216), (410, 150), (430, 122), (458, 100), (468, 78), (492, 84), (502, 104), (530, 98), (547, 124),
             (557, 150), (562, 212), (546, 248), (490, 252), (440, 242)],
        ],
        'near': [  # the cliff walls at both sides, the scaffold, the hanging chains and hooks
            [(0, 0), (42, 0), (42, 100), (26, 200), (34, 282), (102, 298), (112, 384), (0, 384)],
            [(554, 30), (600, 20), (688, 0), (688, 384), (552, 384), (552, 250)],
        ],
        'thin': {'near': [(62, 0, 79, 240), (60, 240, 83, 300),          # the left chain and its hook
                          (110, 0, 122, 145), (93, 140, 123, 168),       # the second chain and its weight
                          (482, 0, 488, 52), (492, 0, 498, 52), (480, 48, 499, 90),   # the two crane hooks
                          (515, 0, 521, 62), (525, 0, 531, 62), (513, 58, 532, 99),
                          (553, 0, 565, 165)]},                          # the right chain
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
        'thin': {},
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
        'thin': {},
        'bolts': True,
    },
}


def zone(pts, h, w):
    m = np.zeros((h, w), np.uint8)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 1)
    return m


def layer(rgb, zones, boxes):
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
    for x0, y0, x1, y1 in boxes:
        m[y0:y1, x0:x1] = 1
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
    hung = np.zeros(rgb.shape[:2], np.uint8)
    for x0, y0, x1, y1 in cfg['thin'].get('near', []):
        hung[y0:y1, x0:x1] = 1
    behind = fill(rgb, cv2.dilate(hung, np.ones((3, 3), np.uint8))) if hung.any() else rgb  # wall, furnace, sky
    mid = layer(behind, cfg['mid'], cfg['thin'].get('mid', []))
    near = layer(behind, cfg['near'], [])
    mid &= 1 - near
    near |= hung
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
