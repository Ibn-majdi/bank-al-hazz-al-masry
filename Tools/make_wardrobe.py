"""Clothes, hair, cap and scarf of the five characters as separate grey layers, so the
game can colour them (Wardrobe.cs). Made from the approved sprites, no new drawing.
Output: wear_<avatar>_<part>.png with parts top, bottom, hair; and wear_face_* for
the portraits. A layer has the size of the sprite and lies exactly on it; glasses
are cropped to the box in make_moods.py. Also jail_bars.png and icon_chat.png.

    python3 Tools/make_wardrobe.py [folder for a contact sheet]
"""
import os
import sys
from multiprocessing import Pool
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from make_moods import FACES

ART = os.path.dirname(os.path.dirname(os.path.abspath(__file__))) + "/Assets/Resources/Art/"
NAMES = ["avatar_01_businessman", "avatar_02_businesswoman", "avatar_03_alexandrian", "avatar_04_student", "avatar_05_cairene"]


def hsv(rgb):
    r = rgb / 255.0
    mx, mn = r.max(2), r.min(2)
    d = np.maximum(mx - mn, 1e-6)
    h = np.where(mx == r[..., 0], ((r[..., 1] - r[..., 2]) / d) % 6, np.where(mx == r[..., 1], (r[..., 2] - r[..., 0]) / d + 2, (r[..., 0] - r[..., 1]) / d + 4)) * 60
    return h, np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0), mx


def clean(m, least=60, close=2):
    m = ndi.binary_closing(m, iterations=close) if close else m
    lab, n = ndi.label(m)
    if n == 0: return m
    sizes = ndi.sum(m, lab, range(1, n + 1))
    m = np.isin(lab, 1 + np.where(sizes >= least)[0])
    holes, n = ndi.label(~m)
    sizes = ndi.sum(~m, holes, range(1, n + 1))
    return m | np.isin(holes, 1 + np.where(sizes < 40)[0])


def area(shape, *points):
    im = Image.new("L", (shape[1], shape[0]))
    ImageDraw.Draw(im).polygon(points, fill=255)
    return np.array(im) > 0


def parts(name, rgb, alpha):
    h, s, v = hsv(rgb)
    size = rgb.shape
    yy, xx = np.mgrid[0:size[0], 0:size[1]]
    on = alpha > 100
    dark = v < .36
    if name.startswith("avatar_01"):
        shirt = area(size, (178, 258), (160, 300), (152, 340), (149, 400), (145, 470), (138, 520), (131, 556), (209, 556), (203, 500), (197, 440), (198, 402), (206, 368), (222, 312), (246, 258))
        watch = (xx > 305) & (yy > 548)
        pale = (xx < 160) & (yy < 340)  # the lit shoulder has hardly any colour
        top = on & ((h > 16) & (h < 58) | pale & (s < .12)) & (s < .54) & (v > .2) & ~((xx < 92) & (yy < 418)) & (yy > 218) & (yy < 612) & ~shirt
        bottom = on & (v < .42) & (s < .6) & (yy > 548) & (yy < 940) & ~watch & ((xx < 330) | (yy > 640))
        return dict(top=clean(top, 400, 3) & ~shirt & on, bottom=clean(bottom, 400, 3) & on, hair=clean(on & dark & (yy < 190) & ((xx > 236) | (yy < 88)), 200))
    if name.startswith("avatar_02"):
        tablet = area(size, (408, 314), (494, 334), (494, 490), (415, 518), (344, 494))
        blue = on & (h > 200) & (h < 245) & (s > .42) & (yy > 218) & (yy < 612) & ~tablet
        face = area(size, (196, 102), (250, 88), (299, 90), (303, 118), (301, 160), (290, 200), (272, 222), (276, 252), (228, 252), (224, 215), (196, 180), (184, 150), (188, 118))
        legs = area(size, (284, 468), (336, 468), (342, 520), (350, 572), (356, 590), (390, 594), (390, 940), (100, 940), (100, 584), (150, 592), (200, 602), (245, 606), (263, 590), (276, 540), (283, 500))
        hair = on & (v < .33) & (yy < 470) & ~face & ~((s > .42) & (h < 45) & (v > .12)) & ~blue & (xx < 350)
        return dict(top=clean(blue, 200, 1) & ~tablet, bottom=clean(on & ~tablet & legs & (s < .24) & (v > .5) & (yy > 462) & (yy < np.where(xx < 345, 924, 908)), 400), hair=clean(hair, 300))
    if name.startswith("avatar_03"):
        blue = on & (h > 180) & (h < 232)
        hand = (xx > 288) & (yy < 712)
        return dict(top=clean(blue & (s > np.where((xx > 300) & (yy > 440), .34, .12)) & (yy > 262) & (yy < 640), 300, 2) & on, bottom=clean(on & (h > 22) & (h < 58) & (s < .60) & (yy > 610) & (yy < 779) & ~hand, 400, 4) & on, hair=clean(blue & (s > .3) & (yy < 245), 100, 1))
    if name.startswith("avatar_05"):
        navy = on & (((h > 195) & (h < 255) & (s > .3)) | (v < .12))
        skin = ((xx < 116) & (yy < 335)) | ((xx > 366) & (yy > 500) & (yy < 662)) | ((xx > 240) & (xx < 312) & (yy < 340))
        cream = on & (((h > 13) & (h < 62) & (s < np.where(skin, .30, .60))) | (s < .10)) & (v > .16) & (yy > 230) & (yy < 822)
        return dict(top=clean(cream, 300, 2) & on & ~navy, bottom=clean(navy & (yy > 440) & (yy < 930), 400, 2) & on, hair=clean(navy & (yy < 300), 400, 2) & on)
    orange = on & (h > 5) & (h < 36) & (s > .36) & (yy > 288) & ~((xx > 325) & (yy > 600) & (yy < 705)) & ~((xx < 118) & (yy < 300)) & ~((xx > 195) & (xx < 272) & (yy < 316))
    teal = on & (h > 150) & (h < 195) & (s > .3)
    lower = ((yy >= 548) & (xx < 312)) | (yy >= 620) | ((yy > 508) & (xx > 152) & (xx < 212))
    return dict(top=clean(orange & ~lower, 200, 1), bottom=clean(orange & lower & (yy < 916), 200, 1), hair=clean(teal, 60, 1))


def layer(rgb, alpha, mask):
    """Grey with the light and folds of the cloth: white times a colour gives cloth of that colour."""
    lum = rgb @ [.30, .59, .11]
    mid = np.median(lum[mask])
    k = lum / mid
    dark = mid < 60
    g = .80 * np.where(k > 1, 1 + (k - 1) * (.35 if dark else .8), k ** (.6 if dark else 1.0))
    edge = np.clip(ndi.gaussian_filter(mask.astype(float), .8), 0, 1)
    a = np.where(mask, np.maximum(edge, .6), edge * .8) * alpha
    g = np.clip(g, 0, 1) * 255
    return Image.fromarray(np.dstack([g, g, g, np.clip(a, 0, 255)]).astype(np.uint8), "RGBA")


def portrait(im, lay):
    a = np.array(im.getchannel("A"))
    b = Image.fromarray(np.where(a > 60, 255, 0).astype(np.uint8)).getbbox()
    h = b[3] - b[1]
    cx, s, top = int(np.median(np.where(a[b[1]:b[1] + int(h * .16)] > 60)[1])), int(h * .33), b[1] - int(h * .015)
    out = lay.crop((cx - s // 2, top, cx - s // 2 + s, top + s)).resize((256, 256), Image.LANCZOS)
    y, x = np.mgrid[0:256, 0:256]  # the portrait is round
    arr = np.array(out).astype(float)
    arr[..., 3] *= np.clip(127.5 - np.hypot(x - 127.5, y - 127.5), 0, 1)
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


# eyes as in make_blinks.py
EYES = {
    "avatar_01_businessman": [(137.5, 141, 16.5, 16), (204.5, 131, 20.5, 17)],
    "avatar_02_businesswoman": [(213, 138, 20, 14.5), (281, 128, 18.5, 16)],
    "avatar_03_alexandrian": [(143, 160, 19.5, 18.5), (214, 147, 23, 19.5)],
    "avatar_04_student": [(181, 193, 17, 18), (249.5, 187, 21, 18.5)],
    "avatar_05_cairene": [(245, 108, 20, 12), (309, 126, 17, 12)],
}
# where the arm of the glasses reaches the ear or the hair
EAR = {"avatar_01_businessman": (252, 134), "avatar_02_businesswoman": (307, 126), "avatar_03_alexandrian": (272, 152), "avatar_04_student": (296, 190), "avatar_05_cairene": (335, 133)}
UP = 6


def glasses(name, size, style):
    """1 dark sunglasses, 2 round gold reading glasses, 3 wide white frames with blue lenses."""
    big = Image.new("RGBA", (size[0] * UP, size[1] * UP))
    lens = big.copy()
    p, q = ImageDraw.Draw(big), ImageDraw.Draw(lens)
    (ax, ay, arx, _), (bx, by, brx, _) = EYES[name]
    tilt = np.arctan2(by - ay, bx - ax)
    frame = {1: (24, 25, 32, 255), 2: (214, 160, 52, 255), 3: (246, 246, 250, 255)}[style]
    glass = {1: (20, 24, 40, 232), 2: (214, 235, 255, 46), 3: (36, 92, 190, 205)}[style]
    line = {1: 4.2, 2: 2.8, 3: 5.0}[style]
    power = {1: 2.9, 2: 2.0, 3: 3.4}[style]
    rims = []
    for x, y, rx in ((ax, ay, arx), (bx, by, brx)):
        w, h = rx * {1: 1.62, 2: 1.42, 3: 1.6}[style], rx * {1: 1.24, 2: 1.42, 3: 1.18}[style]
        t = np.linspace(0, 2 * np.pi, 160)
        px = np.sign(np.cos(t)) * abs(np.cos(t)) ** (2 / power) * w
        py = np.sign(np.sin(t)) * abs(np.sin(t)) ** (2 / power) * h
        if style != 2: py = np.where(py > 0, py * (1.02 + .10), py * .92); px = np.where(py > 0, px * (1 - .10 * py / h), px)
        X, Y = x + px * np.cos(tilt) - py * np.sin(tilt), y + 1 + px * np.sin(tilt) + py * np.cos(tilt)
        rims.append((X, Y, w))
        q.polygon([(u * UP, v * UP) for u, v in zip(X, Y)], fill=glass)
        shine = [(x + (c * w * .55 - w * .28) * np.cos(tilt), y + (e * h * .75)) for c, e in ((.0, -.8), (.55, -.8), (.15, .5), (-.4, .5))]
        q.polygon([(u * UP, v * UP) for u, v in shine], fill=(255, 255, 255, 58 if style != 2 else 70))
        p.line([(u * UP, v * UP) for u, v in zip(X, Y)] + [(X[0] * UP, Y[0] * UP), (X[1] * UP, Y[1] * UP)], fill=frame, width=int(line * UP), joint="curve")
    lw = int(line * 1.05 * UP)
    left, right = (ax + rims[0][2] * .97, ay - 3), (bx - rims[1][2] * .97, by - 1)
    mid = ((left[0] + right[0]) / 2, (left[1] + right[1]) / 2 - 4)
    p.line([(u * UP, v * UP) for u, v in (left, mid, right)], fill=frame, width=lw, joint="curve")
    p.line([(u * UP, v * UP) for u, v in ((bx + rims[1][2] * .98, by - 3), EAR[name])], fill=frame, width=lw)
    lens.alpha_composite(big)
    # a light from above on the frame
    arr = np.array(lens.resize(size, Image.LANCZOS)).astype(float)
    return Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")


def bars():
    """The grille that comes down in front of a player in jail."""
    w, h = 420, 460
    x = np.arange(w)
    img = np.zeros((h, w, 4))
    def steel(k):  # k -1..1 across a rod
        light = np.clip(1 - abs(k + .35) * 1.15, 0, 1) ** 1.6
        return np.dstack([58 + 150 * light, 66 + 155 * light, 84 + 160 * light])
    for c in np.linspace(34, w - 34, 6):
        k = (x - c) / 11.5
        on = np.clip((1 - abs(k)) * 11.5, 0, 1)
        img[..., :3] = np.where(on[None, :, None] > 0, steel(k), img[..., :3])
        img[..., 3] = np.maximum(img[..., 3], on * 255)
    y = np.arange(h)
    for c in (26, h - 40):
        k = (y - c) / 17
        on = np.clip((1 - abs(k)) * 17, 0, 1)
        img[..., :3] = np.where(on[:, None, None] > 0, steel(k).transpose(1, 0, 2), img[..., :3])
        img[..., 3] = np.maximum(img[..., 3], on[:, None] * 255)
    im = Image.fromarray(img.clip(0, 255).astype(np.uint8), "RGBA")
    round_ = Image.new("L", (w * 2, h * 2))
    ImageDraw.Draw(round_).rounded_rectangle((6, 6, w * 2 - 6, h * 2 - 6), 34, fill=255)
    a = np.minimum(np.array(im.getchannel("A")), np.array(round_.resize((w, h), Image.LANCZOS)))
    im.putalpha(Image.fromarray(a))
    im.save(ART + "jail_bars.png", optimize=True)


def chat_icon():
    n = 1024
    im = Image.new("RGBA", (n, n))
    def bubble(box, tail, fill, inner=None):
        p = ImageDraw.Draw(im)
        p.rounded_rectangle(box, 170, fill=fill)
        p.polygon(tail, fill=fill)
    bubble((330, 330, 960, 790), [(760, 760), (900, 760), (900, 930)], (201, 137, 24, 255))
    bubble((330, 310, 960, 765), [(760, 740), (900, 740), (890, 890)], (247, 190, 62, 255))
    bubble((60, 110, 760, 620), [(150, 590), (320, 590), (140, 780)], (18, 42, 110, 255))
    bubble((60, 90, 760, 590), [(150, 560), (320, 560), (148, 735)], (38, 84, 190, 255))
    p = ImageDraw.Draw(im)
    p.rounded_rectangle((120, 122, 700, 250), 64, fill=(92, 138, 232, 150))
    for x in (230, 410, 590): p.ellipse((x - 52, 340 - 52, x + 52, 340 + 52), fill=(255, 255, 255, 255))
    im.resize((256, 256), Image.LANCZOS).save(ART + "icon_chat.png", optimize=True)


def glasses_icons():
    for style in (1, 2, 3):
        lay = glasses(NAMES[0], (391, 1024), style)
        lay = lay.crop((104, 100, 240, 180)).resize((256, 150), Image.LANCZOS)
        out = Image.new("RGBA", (256, 256))
        out.paste(lay, (0, 53))
        out.save(ART + "icon_glasses" + str(style) + ".png", optimize=True)


def make(name):
    im = Image.open(ART + name + ".png").convert("RGBA")
    rgb, alpha = np.array(im.convert("RGB")).astype(float), np.array(im.getchannel("A")).astype(float)
    out = {}
    for part, mask in parts(name, rgb, alpha).items():
        out[part] = lay = layer(rgb, alpha, mask)
        lay.save(ART + "wear_" + name + "_" + part + ".png", optimize=True)
        portrait(im, lay).save(ART + "wear_face_" + name[7:] + "_" + part + ".png", optimize=True)
    for style in (1, 2, 3):
        lay = glasses(name, im.size, style)
        lay.crop(FACES[name]["box"]).save(ART + "wear_" + name + "_glasses" + str(style) + ".png", optimize=True)
        portrait(im, lay).save(ART + "wear_face_" + name[7:] + "_glasses" + str(style) + ".png", optimize=True)
        out["glasses" + str(style)] = lay
    return name, im, out


def tint(lay, colour):
    a = np.array(lay).astype(float)
    a[..., :3] *= np.array([int(colour[i:i + 2], 16) for i in (0, 2, 4)]) / 255
    return Image.fromarray(a.astype(np.uint8), "RGBA")


if __name__ == "__main__":
    bars()
    chat_icon()
    glasses_icons()
    with Pool(4) as pool: made = pool.map(make, NAMES)
    if len(sys.argv) > 1:
        looks = [None, dict(top="E2453C", bottom="2F4A8A", hair="8A4B2A"), dict(top="2FA36B", bottom="F2EDE2", hair="E9B949"), dict(top="F4F1EA", bottom="3A3F4B", hair="C23B3B"), dict(top="33363F", bottom="B98A5A", hair="7B4FC9")]
        sheet = Image.new("RGB", (5 * 5 * 210, 540), "#cfd8e8")
        for i, (name, im, lays) in enumerate(made):
            for j, look in enumerate(looks):
                w = im.copy()
                for part, lay in lays.items():
                    if look and part in look: w.alpha_composite(tint(lay, look[part]))
                    if part == 'glasses' + str(j): w.alpha_composite(lay)
                w.thumbnail((205, 535), Image.LANCZOS)
                sheet.paste(w, ((i * 5 + j) * 210, 0), w)
        sheet.crop((0, 0, 2100, 540)).save(sys.argv[1] + "/wear_a.png")
        sheet.crop((2100, 0, 5250, 540)).save(sys.argv[1] + "/wear_b.png")
