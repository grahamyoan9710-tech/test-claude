"""Cut the old drawn Kurenai backdrop into parallax layers: sky, far street, near houses.

Each layer is the old art itself; what a nearer layer hides is filled (OpenCV inpainting) in a band wide enough
for the parallax. Usage: python3 kurenai_cut.py <arena_kurenai_bg.png> <out_dir>
"""
import sys, os
import numpy as np, cv2
from PIL import Image

SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
rgb = np.array(Image.open(SRC).convert("RGB"))
H, W = rgb.shape[:2]

def poly(m, pts, v):
    cv2.fillPoly(m, [np.array(pts, np.int32)], v)

# Best guess of the skyline of everything that is not sky (near houses, far street, banners), +-10 px.
SKYLINE = [(0, 128), (100, 110), (200, 100), (285, 93), (300, 82), (318, 88), (325, 105), (360, 150), (395, 195),
           (420, 232), (432, 222), (500, 238), (585, 258), (592, 252), (600, 262), (640, 300), (655, 312), (705, 305),
           (745, 345), (800, 385), (880, 385), (880, 330), (940, 270), (965, 255), (985, 265), (1000, 280),
           (1040, 160), (1075, 265), (1140, 232), (1215, 160), (1215, 75), (1105, 62), (1205, 0), (W, 0)]
BAND = 14

# GrabCut labels: 0 sure sky, 1 sure front, 2 probably sky, 3 probably front
gc = np.zeros((H, W), np.uint8)
front = np.zeros((H, W), np.uint8)
poly(front, SKYLINE + [(W, H), (0, H)], 1)
near = cv2.dilate(front, np.ones((2 * BAND + 1, 2 * BAND + 1), np.uint8)) - cv2.erode(front, np.ones((2 * BAND + 1, 2 * BAND + 1), np.uint8))
gc[front == 1] = cv2.GC_FGD
gc[near == 1] = cv2.GC_PR_BGD
gc[(near == 1) & (front == 1)] = cv2.GC_PR_FGD
# thin things standing in the sky: banner poles, banner 2, the right hanging lantern and its chain
for (x0, y0, x1, y1) in [(44, 60, 56, 140), (400, 95, 460, 260), (1135, 95, 1168, 152), (1026, 148, 1064, 198), (1148, 60, 1156, 100)]:
    gc[y0:y1, x0:x1] = cv2.GC_PR_FGD
for (x0, y0, x1, y1) in [(412, 115, 448, 240), (1146, 104, 1168, 146), (1150, 62, 1154, 104), (1036, 158, 1044, 196)]:
    gc[y0:y1, x0:x1] = cv2.GC_FGD
# the sky pocket between the right building's upper eave, its wall and its lower roof
pocket = np.zeros((H, W), np.uint8)
poly(pocket, [(1112, 88), (1190, 38), (1200, 140), (1128, 205)], 1)
pocket[95:152, 1135:1168] = 0
pocket[55:100, 1146:1158] = 0
gc[pocket == 1] = cv2.GC_BGD

bgd, fgd = np.zeros((1, 65), np.float64), np.zeros((1, 65), np.float64)
cv2.grabCut(rgb[:, :, ::-1].copy(), gc, None, bgd, fgd, 6, cv2.GC_INIT_WITH_MASK)
mfront = np.isin(gc, (cv2.GC_FGD, cv2.GC_PR_FGD)).astype(np.uint8)
# keep only pieces touching the main mass or the marked thin things (drops cloud specks taken as front)
n, lab = cv2.connectedComponents(mfront, connectivity=4)
seed = (cv2.erode(front, np.ones((9, 9), np.uint8)) == 1) | (gc == cv2.GC_FGD)
keep = set(np.unique(lab[seed & (mfront == 1)])) - {0}
mfront = np.isin(lab, list(keep)).astype(np.uint8)
mfront = cv2.morphologyEx(mfront, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
# 2 px of sky ride along with each silhouette: rim highlights close to the clouds' colour stay whole, no ghost specks
mfront = cv2.dilate(mfront, np.ones((5, 5), np.uint8))
np.save(f"{OUT}/front.npy", mfront)

# preview: front tinted green over the art
ov = rgb.copy()
ov[mfront == 0] = (ov[mfront == 0] * 0.35 + np.array([0, 120, 255]) * 0.65).astype(np.uint8)
Image.fromarray(ov).save(f"{OUT}/front_check.png")

# --- layers -------------------------------------------------------------------------------------------------------
# far street: the part of the front between the second house's right eave and banner 3's left edge
farpoly = np.zeros((H, W), np.uint8)
poly(farpoly, [(596, 250), (985, 150), (1005, 404), (673, 404), (673, 345)], 1)
far = mfront & farpoly
nearm = mfront & (1 - farpoly)
BANDW = 50  # art px a nearer layer may slide over a farther one (game parallax stays under this)
k = np.ones((2 * BANDW + 1, 2 * BANDW + 1), np.uint8)

def fill(img, hole):
    """Inpaint `hole` (uint8 0/1) from the pixels around it."""
    return cv2.inpaint(img, hole, 7, cv2.INPAINT_TELEA)

# sky: inpainted where any front lies within the band below the skyline, plus the baked halo of the hanging lantern
halo = np.zeros((H, W), np.uint8)
cv2.circle(halo, (1157, 124), 34, 1, -1)
hole = ((mfront == 1) | (halo == 1)).astype(np.uint8)
band = cv2.dilate(1 - mfront, k) & mfront  # front pixels close to the sky
sky = fill(rgb, hole)  # smooth fill from the sky around (thin poles, the halo, the pocket)
# below the main skyline, clouds mirrored about it read as painted clouds where the smooth fill would smear
top = np.where(mfront.any(axis=0), mfront.argmax(axis=0), H)
mir = sky.copy()
for x in range(W):
    ys = top[x]
    for y in range(ys, min(H, ys + BANDW + 1)):
        sy = 2 * ys - y - 1
        if band[y, x] and sy >= 0 and hole[sy, x] == 0:
            mir[y, x] = rgb[sy, x]
mb = (band == 1)
mir = cv2.GaussianBlur(mir, (5, 1), 0)  # soften seams where the skyline jumps between columns
sky[mb] = mir[mb]
deep = (hole == 1) & (band == 0) & (halo == 0)
sky[deep] = sky[mb].min(axis=0)  # never seen: darkest fill
# far street: its own pixels plus a filled band where near pieces hide it
far_hole = (cv2.dilate(far, k) & nearm & farpoly.astype(np.uint8)) | (cv2.dilate(far, k) & nearm)
far_hole &= (cv2.dilate(farpoly, k) == 1).astype(np.uint8)
farimg = fill(rgb, far_hole)
fa = ((far | far_hole) * 255).astype(np.uint8)
na = (nearm * 255).astype(np.uint8)

def save(name, img, a):
    Image.fromarray(np.dstack([img, a])).save(f"{OUT}/{name}.png")

save("kurenai_sky", sky, np.full((H, W), 255, np.uint8))
save("kurenai_far", farimg, fa)
save("kurenai_near", rgb, na)
