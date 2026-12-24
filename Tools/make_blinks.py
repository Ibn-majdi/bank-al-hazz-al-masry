"""Closed-eye overlays, made from the finished sprites in Assets/Resources/Art.
The skin around each eye is spread over it and a lash line is drawn on top.
Boxes printed here are the ones in Assets/Scripts/UI/LiveFigure.cs.

    python3 Tools/make_blinks.py
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as ndi

ART = os.path.dirname(os.path.dirname(os.path.abspath(__file__))) + "/Assets/Resources/Art/"
# eye ellipses in sprite pixels: centre x, centre y, half width, half height, slope of the closed line
EYES = {
    "avatar_01_businessman": [(137.5, 141, 16.5, 16), (204.5, 131, 20.5, 17)],
    "avatar_02_businesswoman": [(213, 138, 20, 14.5), (281, 128, 18.5, 16)],
    "avatar_03_alexandrian": [(143, 160, 19.5, 18.5), (214, 147, 23, 19.5)],
    "avatar_04_student": [(181, 193, 17, 18), (249.5, 187, 21, 18.5)],
    "avatar_05_cairene": [(240, 115.5, 20, 9.5), (306, 115, 16.5, 9)],
    "board_scene_concept": [(416.5, 221, 20, 14.5), (483, 214, 13.5, 14)],
}
# a head drawn leaning: degrees and centre that bring its eyes level. The numbers of
# that face, here and in make_moods.py, are measured on the levelled picture.
LEAN = {"avatar_05_cairene": (15.7, (270, 130))}
UP = 4  # draw the lash line at 4x, then shrink


def level(im, name, back=False):
    if name not in LEAN: return im
    angle, centre = LEAN[name]
    return im.convert("RGBa").rotate(-angle if back else angle, Image.BICUBIC, center=centre).convert("RGBA")


def lids(im, eyes):
    rgb = np.array(im.convert("RGB")).astype(float)
    h, w = rgb.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    out = np.zeros((h, w, 4))
    for cx, cy, rx, ry in eyes:
        d = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
        x0, x1, y0, y1 = int(cx - rx * 1.6), int(cx + rx * 1.6), int(cy - ry * 1.6), int(cy + ry * 1.6)
        box = np.s_[y0:y1, x0:x1]
        hole, patch = d[box] <= 1.12, rgb[box].copy()
        # lashes just outside the eye must not smear over the lid
        dark = ndi.binary_dilation(patch.sum(2) < 260, iterations=2)
        unknown = hole | (dark & (d[box] < 1.9))
        patch[unknown] = np.median(patch[~unknown & (d[box] < 2)], axis=0)
        for _ in range(900):
            blur = ndi.uniform_filter(patch, (3, 3, 1))
            patch[unknown] = blur[unknown]
        # the lid bulges: a little lighter in the middle, darker near the lash line
        v = np.clip((yy[box] - (cy - ry)) / (2 * ry), 0, 1)
        patch *= (1.03 - .13 * v ** 2)[..., None]
        soft = np.clip((1.12 - d[box]) / .16, 0, 1)
        out[box][..., :3] = np.where(soft[..., None] > 0, patch, out[box][..., :3])
        out[box][..., 3] = np.maximum(out[box][..., 3], soft * 255)
    lid = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))
    lash = Image.new("RGBA", (w * UP, h * UP))
    pen = ImageDraw.Draw(lash)
    for cx, cy, rx, ry in eyes:
        for k in range(121):
            t = k / 60 - 1
            x, y = cx + t * rx * .97, cy + ry * .22 + (1 - t * t) * ry * .38
            r = (1.7 - 1.0 * abs(t) ** 3) * rx / 20 * UP
            pen.ellipse((x * UP - r, y * UP - r, x * UP + r, y * UP + r), fill=(38, 20, 16, 255))
    lid.alpha_composite(lash.resize((w, h), Image.LANCZOS))
    return lid


def box_of(eyes, pad=10):
    return (int(min(e[0] - e[2] for e in eyes)) - pad, int(min(e[1] - e[3] for e in eyes)) - pad,
            int(max(e[0] + e[2] for e in eyes)) + pad, int(max(e[1] + e[3] for e in eyes)) + pad)


for name, eyes in EYES.items() if __name__ == "__main__" else ():
    im = Image.open(ART + name + ".png").convert("RGBA")
    lid, box = level(lids(level(im, name), eyes), name, True), box_of(eyes)
    if name in LEAN: box = lid.getchannel("A").getbbox()
    lid.crop(box).save(ART + "blink_" + name + ".png", optimize=True)
    print(name, im.size, "box", box)
    if name.startswith("avatar"):  # the round portraits use the crop of prepare_art.face()
        a = np.array(im.getchannel("A")); b = Image.fromarray(np.where(a > 60, 255, 0).astype(np.uint8)).getbbox()
        h = b[3] - b[1]
        cx = int(np.median(np.where(a[b[1]:b[1] + int(h * .16)] > 60)[1])); s = int(h * .33); top = b[1] - int(h * .015)
        lid.crop((cx - s // 2, top, cx - s // 2 + s, top + s)).resize((256, 256), Image.LANCZOS).save(ART + "face_blink_" + name[7:] + ".png", optimize=True)
