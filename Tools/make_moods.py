"""Facial expressions for the five characters, made from the approved sprites.
Brows, eyelids and mouth are lifted off the face, the skin under them is filled
in, and they are put back in another pose. Output: mood_<avatar>_<mood>.png, a
patch of the head box printed here (Assets/Scripts/UI/LiveFigure.cs has the
same boxes), and face_mood_<..>.png for the round portraits.

    python3 Tools/make_moods.py [folder for a contact sheet]
"""
import os
import sys
from multiprocessing import Pool
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as ndi
from make_blinks import LEAN, level

ART = os.path.dirname(os.path.dirname(os.path.abspath(__file__))) + "/Assets/Resources/Art/"
UP = 4
MOODS = ["joy", "sad", "gloat", "proud", "angry"]
# sprite pixels. mouth: left corner, right corner, how far the lips reach above and below that line
FACES = {
    "avatar_01_businessman": dict(box=(104, 78, 258, 226), eyes=[(137.5, 141, 16.5, 16), (204.5, 131, 20.5, 17)],
                                  brows=[(112, 96, 148, 124), (165, 88, 231, 110)], mouth=((143, 192), (211, 180), 7, 25), lip=(196, 98, 66)),
    "avatar_02_businesswoman": dict(box=(176, 82, 312, 216), eyes=[(213, 138, 20, 14.5), (281, 128, 18.5, 16)],
                                    brows=[(195, 103, 236, 118), (257, 92, 300, 113)], mouth=((221, 187), (286, 177), 5, 24), lip=(196, 92, 74)),
    "avatar_03_alexandrian": dict(box=(104, 88, 278, 250), eyes=[(143, 160, 19.5, 18.5), (214, 147, 23, 19.5)],
                                  brows=[(112, 104, 154, 145), (171, 95, 241, 122)], mouth=((143, 216), (232, 194), 3, 37), lip=(200, 104, 78)),
    "avatar_04_student": dict(box=(146, 138, 300, 280), eyes=[(181, 193, 17, 18), (249.5, 187, 21, 18.5)],
                              brows=[(159, 150, 192, 172), (214, 145, 268, 164)], mouth=((184, 239), (250, 234), 5, 36), lip=(190, 70, 48)),
    "avatar_05_cairene": dict(box=(196, 58, 346, 200), eyes=[(240, 115.5, 20, 9.5), (306, 115, 16.5, 9)],
                              brows=[(209, 78, 269, 98), (288, 79, 328, 96)], mouth=((249, 168.5), (306, 167.5), 8, 19), lip=(226, 96, 94), full=1.35),
}


def fill(rgb, unknown, ignore):
    """Spread the skin around a hole over it, without the colour of hair next to it."""
    ys, xs = np.where(unknown)
    y0, y1, x0, x1 = max(ys.min() - 12, 0), ys.max() + 13, max(xs.min() - 12, 0), xs.max() + 13
    box = np.s_[y0:y1, x0:x1]
    p, hole, bad = rgb[box].copy(), unknown[box], ignore[box] & ~unknown[box]
    good = ~hole & ~bad
    w = good.astype(float)
    start, near = np.zeros_like(p), np.zeros(w.shape)
    for s in (2, 5, 12, 30):  # a first guess, near skin counting most
        ww = ndi.gaussian_filter(w, s)
        v = np.dstack([ndi.gaussian_filter(p[..., c] * w, s) for c in range(3)]) / np.maximum(ww, 1e-6)[..., None]
        use = (near < .02) & (ww > .004)
        start[use] = v[use]
        near[use] = 1
    q = p.copy()
    q[hole | bad] = start[hole | bad]
    for _ in range(1500):
        q[hole] = ((np.roll(q, 1, 0) + np.roll(q, -1, 0) + np.roll(q, 1, 1) + np.roll(q, -1, 1)) / 4)[hole]
    out = rgb.copy()
    out[box][hole] = q[hole]
    return out


def lids_of(rgb, dark, eyes):
    """The face with its eyes covered by skin."""
    h, w = rgb.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    out = rgb
    for cx, cy, rx, ry in eyes:
        d = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
        lash = ndi.binary_dilation(dark & (d < 2.1), iterations=1)
        out = fill(out, (d <= 1.16) | lash & (d < 2.1), dark & (d >= 2.1))
        v = np.clip((yy - (cy - ry)) / (2 * ry), 0, 1)
        soft = np.clip((1.3 - d) / 1.3, 0, 1)
        out = out * (1 + soft * (.05 - .09 * v ** 2))[..., None]
    return out


class Face:
    def __init__(self, name):
        self.name, self.f = name, FACES[name]
        self.im = Image.open(ART + name + ".png").convert("RGBA")
        self.level = level(self.im, name)
        self.rgb = np.array(self.level.convert("RGB")).astype(float)
        self.h, self.w = self.rgb.shape[:2]
        self.yy, self.xx = np.mgrid[0:self.h, 0:self.w]
        self.dark = self.rgb.sum(2) < 300
        # brows, lifted off with a soft edge
        self.brows, holes = [], np.zeros((self.h, self.w), bool)
        for x0, y0, x1, y1 in self.f["brows"]:
            inside = (self.xx >= x0) & (self.xx < x1) & (self.yy >= y0) & (self.yy < y1)
            m = (self.rgb.sum(2) < (330 if name in LEAN else 235)) & inside
            if name in LEAN: m &= self.rgb[..., 0] > self.rgb[..., 2] + 12  # brown, not the scarf beside it
            labels, n = ndi.label(m)
            m = labels == 1 + np.argmax(ndi.sum(m, labels, range(1, n + 1)))
            m = ndi.binary_opening(ndi.binary_fill_holes(m), iterations=1)
            a = np.clip(ndi.gaussian_filter(ndi.binary_dilation(m).astype(float), .9), 0, 1)
            near = ndi.distance_transform_edt(~ndi.binary_erosion(m), return_distances=False, return_indices=True)
            self.brows.append((self.rgb[tuple(near)], a, (x0, y0, x1, y1)))
            holes |= ndi.binary_dilation(m, iterations=4) & ndi.binary_dilation(inside, iterations=3)
        self.holes = holes
        self.bare = fill(self.rgb, holes, self.dark)
        self.shut = lids_of(self.bare, self.dark, self.f["eyes"])
        self.lipless = self.no_mouth()

    def mouth_mask(self, grow):
        (ax, ay), (bx, by), up, down = self.f["mouth"]
        pts = []
        for k in range(41):
            t = k / 40
            pts.append((ax + (bx - ax) * t, ay + (by - ay) * t - np.sin(np.pi * t) ** .8 * up))
        for k in range(41):
            t = 1 - k / 40
            pts.append((ax + (bx - ax) * t, ay + (by - ay) * t + np.sin(np.pi * t) ** .75 * down))
        im = Image.new("L", (self.w, self.h))
        ImageDraw.Draw(im).polygon(pts, fill=255)
        return ndi.binary_dilation(np.array(im) > 0, iterations=grow)

    def no_mouth(self):
        m = self.mouth_mask(3)
        out = fill(self.rgb, m, np.zeros_like(m))
        if self.name.startswith("avatar_03"):  # stubble under the lip is not smooth skin
            noise = ndi.gaussian_filter(np.random.default_rng(3).normal(0, 1, m.shape), .8) * 16
            low = np.clip((self.yy - (226 - (self.xx - 190) * .25)) / 14, 0, 1)
            out = out + (noise * low * ndi.gaussian_filter(m.astype(float), 1.5))[..., None]
        return out

    # ---- drawing -------------------------------------------------------------------

    def mood(self, mood):
        out, touched = self.bare.copy(), ndi.gaussian_filter(ndi.binary_dilation(self.holes, iterations=2).astype(float), 1)
        if mood in ("sad", "proud", "angry"):
            m = self.mouth_mask(3)
            out[m] = self.lipless[m]
            touched = np.maximum(touched, ndi.gaussian_filter(ndi.binary_dilation(m, iterations=3).astype(float), 1.2))
        # lids: how far down, and the slope towards the nose (+ is lower at the nose)
        far, slope = {"joy": (1, 0), "sad": (.24, -.30), "gloat": (.36, .16), "proud": (.60, 0), "angry": (.24, .42)}[mood]
        pen = []
        for k, (cx, cy, rx, ry) in enumerate(self.f["eyes"]):
            nose = 1 if k == 0 else -1
            d = ((self.xx - cx) / rx) ** 2 + ((self.yy - cy) / ry) ** 2
            u = (self.xx - cx) / rx
            line = cy - ry + 2 * ry * far + slope * nose * u * ry + (1 - u * u) * ry * .10 - ry * .05
            if mood == "joy":
                line = self.yy * 0 + 1e6
            cover = np.clip((1.16 - d) / .12, 0, 1) * np.clip(line - self.yy + .5, 0, 1)
            if mood == "joy":  # the eye's own dark upper edge goes too
                cover = np.clip((2.3 - d) / .9, 0, 1)
            out = out * (1 - cover[..., None]) + self.shut * cover[..., None]
            touched = np.maximum(touched, np.clip(cover * 1.0, 0, 1))
            for i in range(161):
                t = i / 80 - 1
                x = cx + t * rx * .99
                if mood == "joy":
                    y, r = cy + ry * .30 - (1 - t * t) * ry * .62, (2.5 - 1.5 * abs(t) ** 2.5) * rx / 20
                else:
                    y = cy - ry + 2 * ry * far + slope * nose * t * ry + (1 - t * t) * ry * .10 - ry * .05
                    if t * t + ((y - cy) / ry) ** 2 > 1.04: continue
                    r = (2.1 - .8 * abs(t) ** 3) * rx / 20
                pen.append((x, y, r))
        big = Image.new("RGBA", (self.w * UP, self.h * UP))
        p = ImageDraw.Draw(big)
        for x, y, r in pen:
            p.ellipse(((x - r) * UP, (y - r) * UP, (x + r) * UP, (y + r) * UP), fill=(36, 19, 15, 255))
        # brows: turned about their middle and moved
        turn, move = {"joy": ((0, 0), (-6, -6)), "sad": ((17, 17), (-3, -4)), "gloat": ((-13, 6), (3, -8)),
                      "proud": ((3, 3), (-7, -9)), "angry": ((-20, -20), (5, 6))}[mood]
        layer = Image.new("RGBA", (self.w * UP, self.h * UP))
        for k, (m, a, (x0, y0, x1, y1)) in enumerate(self.brows):
            cut = Image.fromarray(np.dstack([m, a * 255]).clip(0, 255).astype(np.uint8), "RGBA")
            c = ((x0 + x1) / 2, (y0 + y1) / 2)
            # + lifts the end at the nose
            cut = cut.resize((self.w * UP, self.h * UP), Image.BICUBIC).rotate(turn[k] * (1 if k == 0 else -1), Image.BICUBIC, center=(c[0] * UP, c[1] * UP), translate=(0, move[k] * UP))
            layer.alpha_composite(cut)
        big.alpha_composite(layer)
        if mood in ("sad", "proud", "angry"): self.lips(big, mood)
        face = Image.fromarray(np.dstack([out, touched * 255]).clip(0, 255).astype(np.uint8), "RGBA")
        if mood == "sad": self.tear(big)
        face.alpha_composite(big.resize((self.w, self.h), Image.LANCZOS))
        # never outside the head
        keep = np.array(self.level.getchannel("A")).astype(float) / 255
        if self.name in LEAN:  # the scarf lies over the ends of the brows
            scarf = (self.rgb[..., 2] > self.rgb[..., 0] + 2) & (self.rgb.sum(2) < 420) | (self.rgb.sum(2) < 120)
            labels, n = ndi.label(scarf)
            scarf = labels == 1 + np.argmax(ndi.sum(scarf, labels, range(1, n + 1)))
            keep = keep * np.clip(1 - ndi.gaussian_filter(ndi.binary_dilation(scarf, iterations=2).astype(float), .7), 0, 1)
        arr = np.array(face)
        arr[..., 3] = (arr[..., 3] * keep).astype(np.uint8)
        return level(Image.fromarray(arr, "RGBA"), self.name, True)

    def lips(self, big, mood):
        """Closed lips along a curve, with a soft light on the lower one."""
        (ax, ay), (bx, by), up, down = self.f["mouth"]
        mid = np.array([(ax + bx) / 2, (ay + by) / 2 + (up * -.2 + down * .42)])
        along = np.array([bx - ax, by - ay], float)
        wide = np.hypot(*along)
        along /= wide
        thick = min(wide / 66, 1.0) * self.f.get("full", 1)
        side = np.array([-along[1], along[0]])
        half = wide * {"sad": .33, "proud": .34, "angry": .32}[mood]
        lip = np.array(self.f["lip"], float)

        def at(t, off=0):  # t -1..1 along the mouth, off = pixels below the line
            if mood == "sad": b = -.34 * (1 - t * t) * half + .17 * half
            elif mood == "angry": b = -.20 * (1 - t * t) * half + .10 * half
            else: b = (.16 * (1 - t * t) - .30 * max(t, 0) ** 2.2) * half  # one corner up
            return mid + along * t * half + side * (b + off)

        s = Image.new("RGBA", big.size)
        p = ImageDraw.Draw(s)
        ts = np.linspace(-1, 1, 61)
        shape = lambda k: (1 - abs(ts) ** 2.4) * k * thick
        U, D = shape(4.2), shape(7.6)
        poly = lambda a: [tuple(v * UP) for v in a]
        # shadow under the lower lip
        sh = Image.new("RGBA", big.size)
        ImageDraw.Draw(sh).polygon(poly([at(t * .8, 6) for t in ts] + [at(t * .8, 6 + d * 1.0) for t, d in zip(ts[::-1], D[::-1])]), fill=tuple((lip * .55).astype(int)) + (120,))
        big.alpha_composite(sh.filter(ImageFilter.GaussianBlur(2.6 * UP)))
        p.polygon(poly([at(t, -u) for t, u in zip(ts, U)] + [at(t, 0) for t in ts[::-1]]), fill=tuple((lip * .84).astype(int)) + (255,))
        p.polygon(poly([at(t, 0) for t in ts] + [at(t, d) for t, d in zip(ts[::-1], D[::-1])]), fill=tuple(lip.astype(int)) + (255,))
        big.alpha_composite(s.filter(ImageFilter.GaussianBlur(.9 * UP)))
        hi = Image.new("RGBA", big.size)
        ImageDraw.Draw(hi).polygon(poly([at(t * .55, 2.6) for t in ts] + [at(t * .55, 2.6 + d * .4) for t, d in zip(ts[::-1], D[::-1])]), fill=(255, 205, 180, 120))
        big.alpha_composite(hi.filter(ImageFilter.GaussianBlur(1.1 * UP)))
        q = ImageDraw.Draw(big)
        for t in np.linspace(-1.08, 1.08, 200):
            x, y = at(t)
            r = max(.45, 1.55 * (1 - abs(t / 1.1) ** 3)) * thick
            q.ellipse(((x - r) * UP, (y - r) * UP, (x + r) * UP, (y + r) * UP), fill=(74, 26, 20, 255))

    def tear(self, big):
        cx, cy, rx, ry = self.f["eyes"][1]
        x, y, r = cx + rx * .45, cy + ry * 1.75, 5.2
        t = Image.new("RGBA", big.size)
        p = ImageDraw.Draw(t)
        drop = [(x + r * np.sin(a) * np.sin(a / 2) ** 1.4, y - r * 1.5 * np.cos(a)) for a in np.linspace(0, 2 * np.pi, 60)]
        p.polygon([(a * UP, b * UP) for a, b in drop], fill=(120, 200, 245, 235))
        p.ellipse(((x - 2.6) * UP, (y + .5) * UP, (x - .4) * UP, (y + 4) * UP), fill=(255, 255, 255, 230))
        big.alpha_composite(t.filter(ImageFilter.GaussianBlur(.35 * UP)))

    def portrait(self, layer):
        """The crop of prepare_art.face(), as in make_blinks.py."""
        a = np.array(self.im.getchannel("A"))
        b = Image.fromarray(np.where(a > 60, 255, 0).astype(np.uint8)).getbbox()
        h = b[3] - b[1]
        cx, s, top = int(np.median(np.where(a[b[1]:b[1] + int(h * .16)] > 60)[1])), int(h * .33), b[1] - int(h * .015)
        return layer.crop((cx - s // 2, top, cx - s // 2 + s, top + s)).resize((256, 256), Image.LANCZOS)


def make(name):
    face = Face(name)
    return name, face, {m: face.mood(m) for m in MOODS}


if __name__ == "__main__":
    sheet = Image.new("RGB", (6 * 330, len(FACES) * 350), "#cfd8e8")
    with Pool(4) as pool: made = pool.map(make, FACES)
    for row, (name, face, patches) in enumerate(made):
        x0, y0, x1, y1 = box = face.f["box"]
        view = (x0 - 30, y0 - 60, x1 + 50, y1 + 40)
        for col, mood in enumerate([None] + MOODS):
            whole = face.im.copy()
            if mood:
                patch = patches[mood]
                patch.crop(box).save(ART + "mood_" + name + "_" + mood + ".png", optimize=True)
                face.portrait(patch).save(ART + "face_mood_" + name[7:] + "_" + mood + ".png", optimize=True)
                cut = Image.new("RGBA", patch.size)
                cut.paste(patch.crop(box), box[:2])
                whole.alpha_composite(cut)
            c = whole.crop(view)
            c = c.resize((330, int(330 * c.height / c.width)), Image.LANCZOS)
            sheet.paste(c, (col * 330, row * 350), c)
        print(name, "box", box)
    if len(sys.argv) > 1: sheet.save(sys.argv[1] + "/moods.png")
