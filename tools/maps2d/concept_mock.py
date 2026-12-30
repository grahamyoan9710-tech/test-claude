"""A new map's concept frame: its PixelLab backdrop and platforms laid out like a fight (two fighters for scale).

python3 tools/maps2d/concept_mock.py BG.png SOLID.png THIN.png OUT.png
BG: a 688x384 backdrop (shown x2 like in the game). SOLID, THIN: one platform each on transparency, seen slightly
from above (tools/pixellab/pxa/arenas/gen_platforms.sh). Sizes are fractions of the 1280x720 frame, read off
docs/captures/kurenai.jpg: fighters 17 % of the height, main floor at 56 %, thin platforms at 30 %.
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage

W, H = 1280, 720
ROOT = __file__.rsplit('/tools/', 1)[0]


def piece(path):
    """A platform picture's biggest opaque part, cropped, with the row its fighters stand on."""
    pic = Image.open(path).convert('RGBA')
    a = np.asarray(pic)[:, :, 3] > 40
    lab, n = ndimage.label(ndimage.binary_closing(a, iterations=2))
    assert n > 0, path + ' is empty'
    ys, xs = np.nonzero(lab == 1 + int(np.argmax(ndimage.sum(a, lab, range(1, n + 1)))))
    crop = pic.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    back = int(np.argmax((np.asarray(crop)[:, :, 3] > 40).mean(1) > 0.6))  # the floor's back edge
    return crop, back + round(0.14 * crop.height)  # shortcut: feet a little in front of the back edge, by eye


def put(frame, pic, cx, top_y, width, top_row):
    k = width / pic.width
    pic = pic.resize((round(pic.width * k), round(pic.height * k)), Image.NEAREST)
    frame.alpha_composite(pic, (round(cx - pic.width / 2), round(top_y - top_row * k)))


def fighter(frame, sheet, fw, fh, ax, ay, cx, floor, flip):
    pic = Image.open(f'{ROOT}/assets/sprites/{sheet}.png').convert('RGBA').crop((0, 0, fw, fh))
    k = 0.17 * H / fh
    pic = pic.resize((round(fw * k), round(fh * k)), Image.NEAREST)
    if flip:
        pic, ax = pic.transpose(Image.FLIP_LEFT_RIGHT), fw - ax
    frame.alpha_composite(pic, (round(cx - ax * k), round(floor - ay * k)))


def main(bg_path, solid_path, thin_path, out_path):
    bg = Image.open(bg_path).convert('RGBA')
    k = max((W + 80) / bg.width, (H + 80) / bg.height)  # StageArt.DrawBackground's cover
    bg = bg.resize((round(bg.width * k), round(bg.height * k)), Image.NEAREST)
    frame = Image.new('RGBA', (W, H))
    frame.alpha_composite(bg, ((W - bg.width) // 2, (H - bg.height) // 2))
    (solid, st), (thin, tt) = piece(solid_path), piece(thin_path)
    floor, ledge = 0.56 * H, 0.30 * H
    put(frame, solid, W / 2, floor, 0.80 * W, st)
    for cx in (0.21 * W, 0.79 * W):
        put(frame, thin, cx, ledge, 0.19 * W, tt)
    fighter(frame, 'h01_idle', 94, 158, 57.5, 157, 0.38 * W, floor, False)
    fighter(frame, 'h02_idle', 101, 153, 59, 150, 0.62 * W, floor, True)
    frame.convert('RGB').save(out_path)


if __name__ == '__main__':
    main(*sys.argv[1:5])
