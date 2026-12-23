"""City themes: the picture inside the board, theme_<name>.png. Drawn here from scratch,
no pharaonic motifs. The logo lies on the upper half and the two card piles on the lower.

    python3 Tools/make_themes.py
"""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

N, SS = 1024, 2
M = N * SS
rng = np.random.default_rng(3)


def sky(stops):
    y = np.linspace(0, 1, M)
    row = np.stack([np.interp(y, [s[0] for s in stops], [s[1][c] for s in stops]) for c in range(3)], -1)
    return np.repeat(row[:, None], M, 1)


def rays(a, cx, cy, strength, n=22):
    y, x = np.mgrid[0:M, 0:M] / M
    t = np.arctan2(y - cy, x - cx); r = np.hypot(x - cx, y - cy)
    k = np.clip(np.sin(t * n) * 4, 0, 1) * np.exp(-r * 1.9) * strength
    return a + (255 - a) * k[..., None]


class Pic:
    def __init__(self, a): self.im = Image.fromarray(np.clip(a, 0, 255).astype('uint8')).convert('RGB'); self.d = ImageDraw.Draw(self.im)
    def poly(self, p, c): self.d.polygon([(x * M, y * M) for x, y in p], fill=c)
    def box(self, x, y, w, h, c, r=0): self.d.rounded_rectangle([x * M, y * M, (x + w) * M, (y + h) * M], r * M, fill=c)
    def disc(self, x, y, r, c, ry=None): ry = ry or r; self.d.ellipse([(x - r) * M, (y - ry) * M, (x + r) * M, (y + ry) * M], fill=c)
    def line(self, p, c, w): self.d.line([(x * M, y * M) for x, y in p], fill=c, width=int(w * M), joint='curve')
    def save(self, name):
        self.im.resize((N, N), Image.LANCZOS).save(f'Assets/Resources/Art/theme_{name}.png', optimize=True)

    def arch(self, x, y, w, h, c):
        """A window with a round top; y is its foot."""
        self.d.rectangle([(x - w / 2) * M, (y - h + w / 2) * M, (x + w / 2) * M, y * M], fill=c); self.disc(x, y - h + w / 2, w / 2, c)

    def waves(self, y0, y1, colours, crest):
        x = np.linspace(-.02, 1.02, 400); n = len(colours)
        for i, c in enumerate(colours):
            y = y0 + (y1 - y0) * i / n; s = .3 + i / n
            line = y + .010 * s * np.sin(x * 40 / s ** .5 + i * 1.9) + .005 * s * np.sin(x * 91 / s ** .5 + i)
            self.poly(list(zip(x, line)) + [(1.02, 1.02), (-.02, 1.02)], c)
            self.line(list(zip(x, line)), crest, .0022)

    def felucca(self, x, y, s, sail=(255, 255, 255), hull=(120, 66, 40), flip=1):
        f = lambda px, py: (x + px * s * flip, y + py * s)
        self.poly([f(-.5, 0), f(.5, -.04), f(.34, .14), f(-.36, .14)], hull)
        self.line([f(-.5, 0), f(.5, -.04)], tuple(min(255, c + 60) for c in hull), .004)
        self.line([f(-.08, 0), f(-.08, -.62)], hull, .004)
        a, b, c = f(-.46, -.16), f(.34, -1.16), f(.36, -.1)
        belly = [((1 - t) ** 2 * b[0] + 2 * t * (1 - t) * f(.56, -.55)[0] + t * t * c[0], (1 - t) ** 2 * b[1] + 2 * t * (1 - t) * f(.56, -.55)[1] + t * t * c[1]) for t in np.linspace(0, 1, 20)]
        self.poly([a, b] + belly, sail); self.line([a, b], hull, .004)
        self.line([f(-.05, -.14), f(.2, -.96)], tuple(int(v * .88) for v in sail), .002)

    def palm(self, x, y, s, trunk=(126, 84, 52), leaf=(44, 128, 84)):
        top = (x + .05 * s, y - s)
        self.poly([(x - .035 * s, y), (x + .035 * s, y), (top[0] + .018 * s, top[1]), (top[0] - .018 * s, top[1])], trunk)
        for k, a in enumerate(np.linspace(-2.95, -.2, 9)):
            t = np.linspace(0, 1, 14); L = .46 * s
            px = top[0] + np.cos(a) * L * t; py = top[1] + np.sin(a) * L * t * .8 + .34 * s * t ** 2
            w = .05 * s * np.sin(np.pi * np.clip(t * .92 + .08, 0, 1))
            self.poly(list(zip(px, py - w)) + list(zip(px[::-1], (py + w * .5)[::-1])), tuple(int(c * (.84 + .05 * (k % 4))) for c in leaf))


def general():
    a = np.ones((M, M, 3)) * (220, 230, 255); y, x = np.mgrid[0:M, 0:M] / M
    a += (255 - a) * (np.exp(-((x - .5) ** 2 + (y - .34) ** 2) / .07) * .85)[..., None]
    a = rays(a, .5, .34, .35, 24)
    p = Pic(a)
    step = .125 # a lattice of eight-pointed stars, joined at their points
    for i in range(10):
        for j in range(10):
            cx, cy, r = (i - .5) * step, (j - .5) * step, .043
            for turn in (0, np.pi / 4):
                q = [(cx + r * 1.414 * np.cos(turn + k * np.pi / 2 + np.pi / 4), cy + r * 1.414 * np.sin(turn + k * np.pi / 2 + np.pi / 4)) for k in range(5)]
                p.line(q, (188, 204, 246), .0022)
            for k in range(4):
                c, s = np.cos(k * np.pi / 2), np.sin(k * np.pi / 2); p.line([(cx + c * .0608, cy + s * .0608), (cx + c * step / 2, cy + s * step / 2)], (188, 204, 246), .0022)
    p.save('general')


def alexandria():
    p = Pic(rays(sky([(0, (120, 200, 240)), (.45, (206, 238, 250)), (.6, (255, 240, 208)), (1, (255, 240, 208))]), .5, .3, .6))
    for x, y, s in ((.13, .15, .06), (.86, .1, .07), (.9, .33, .045), (.08, .36, .04)):
        for dx, dy, r in ((-1, .1, .6), (0, -.25, .9), (1, 0, .7), (.4, .25, .7), (-.5, .25, .6)): p.disc(x + dx * s, y + dy * s, r * s, (255, 255, 255), r * s * .7)
    # the corniche: a row of houses that bends along the bay
    pal = [(248, 226, 190), (255, 244, 226), (238, 206, 164), (250, 236, 210)]
    x = -.01
    while x < 1.02:
        w = rng.uniform(.035, .06); h = rng.uniform(.05, .1); p.box(x, .56 - h, w, h + .02, pal[rng.integers(4)])
        for wx in np.arange(x + .008, x + w - .008, .012):
            for wy in np.arange(.566 - h, .55, .016): p.box(wx, wy, .005, .008, (150, 186, 206))
        x += w
    # the fort on its rock: towers at the corners, a square keep in the middle
    p.poly([(.27, .6), (.31, .565), (.69, .565), (.73, .6)], (196, 164, 118))
    stone, dark, lit = (240, 214, 166), (206, 172, 120), (252, 232, 194)
    p.box(.33, .47, .34, .105, stone)
    for k in range(17): p.box(.332 + k * .02, .46, .012, .014, stone)
    for x0 in (.33, .67):
        p.box(x0 - .032, .425, .064, .15, lit if x0 < .5 else dark); p.box(x0 - .037, .42, .074, .014, stone)
        for k in range(4): p.box(x0 - .036 + k * .02, .408, .011, .014, stone)
    p.box(.405, .375, .19, .2, lit); p.box(.52, .375, .075, .2, stone)
    for x0 in (.41, .59): p.box(x0 - .022, .35, .044, .225, stone if x0 < .5 else dark); [p.box(x0 - .023 + k * .0165, .34, .01, .014, stone) for k in range(3)]
    for k in range(7): p.box(.434 + k * .02, .365, .012, .014, stone)
    for x0 in (.46, .5, .54): p.arch(x0, .455, .017, .04, (96, 120, 140))
    p.arch(.5, .575, .05, .085, (96, 84, 80)); p.line([(.5, .34), (.5, .27)], dark, .004); p.poly([(.502, .27), (.545, .285), (.502, .3)], (44, 98, 214))
    p.waves(.585, .99, [(64, 176, 214), (46, 160, 206), (34, 142, 196), (26, 124, 184), (20, 108, 172), (16, 94, 160)], (190, 236, 248))
    p.felucca(.12, .66, .11, (255, 255, 255), (30, 74, 150)); p.felucca(.88, .7, .13, (255, 246, 220), (190, 60, 50), -1); p.felucca(.5, .88, .15, (255, 255, 255), (30, 74, 150))
    for x, y, s in ((.24, .3, .03), (.72, .24, .026), (.78, .29, .02)):
        p.line([(x - s, y - s * .3), (x - s * .4, y - s * .5), (x, y), (x + s * .4, y - s * .5), (x + s, y - s * .3)], (70, 96, 130), .004)
    p.save('alexandria')


def cairo():
    p = Pic(rays(sky([(0, (98, 96, 190)), (.3, (190, 150, 214)), (.5, (255, 200, 170)), (.62, (255, 224, 160)), (1, (255, 224, 160))]), .5, .46, .55))
    p.disc(.5, .46, .13, (255, 236, 176))
    far, mid, near = (196, 140, 176), (124, 92, 160), (44, 50, 116)
    x = -.02
    while x < 1.02: w = rng.uniform(.03, .07); h = rng.uniform(.05, .13); p.box(x, .6 - h, w, .2, far); x += w
    def minaret(x, y, s, c, light):
        p.box(x - .024 * s, y - .16 * s, .048 * s, .3 * s, c); p.box(x - .033 * s, y - .17 * s, .066 * s, .014 * s, light)
        p.box(x - .017 * s, y - .27 * s, .034 * s, .11 * s, c); p.box(x - .025 * s, y - .278 * s, .05 * s, .012 * s, light)
        p.box(x - .010 * s, y - .33 * s, .02 * s, .06 * s, c); p.disc(x, y - .345 * s, .019 * s, c, .026 * s); p.line([(x, y - .37 * s), (x, y - .4 * s)], light, .003)
        for k in range(3): p.arch(x, y - (.03 + k * .045) * s, .012 * s, .026 * s, light)
    def dome(x, y, r, c, light):
        p.box(x - r, y, 2 * r, .2, c); t = np.linspace(np.pi, 0, 40)
        p.poly([(x + r * .96 * np.cos(a) * (1 + .05 * np.sin(a * 2) ** 2), y - r * 1.16 * np.sin(a) ** .9) for a in t], c)
        for k in (-.6, -.3, 0, .3, .6): p.line([(x + k * r * np.cos(a), y - r * 1.12 * np.sin(a)) for a in np.linspace(np.pi / 2, .15, 16)], light, .002)
        p.line([(x, y - r * 1.12), (x, y - r * 1.5)], light, .003); p.box(x - r, y, 2 * r, .008, light)
        for k in range(5): p.arch(x - r + (k + .5) * r * .4, y + .05, r * .17, .034, (255, 214, 130))
    # the tower with its woven shell
    p.poly([(.135, .62), (.15, .3), (.17, .3), (.185, .62)], mid); p.box(.138, .275, .044, .03, mid, .008); p.box(.145, .255, .03, .022, mid, .006); p.line([(.16, .26), (.16, .19)], mid, .004)
    for k in range(16):
        y = .315 + k * .019; w = .0115 + (y - .3) * .046; s = .0098
        p.poly([(.16 - w, y), (.16, y - s), (.16 + w, y), (.16, y + s)], None or (150, 118, 184)); p.poly([(.16 - w * .55, y), (.16, y - s * .55), (.16 + w * .55, y), (.16, y + s * .55)], mid)
    dome(.8, .5, .07, mid, (180, 150, 206)); minaret(.69, .6, .86, mid, (180, 150, 206)); minaret(.91, .6, .86, mid, (180, 150, 206))
    dome(.38, .53, .075, near, (240, 186, 84)); dome(.6, .55, .05, near, (240, 186, 84))
    minaret(.28, .62, 1.05, near, (240, 186, 84)); minaret(.5, .62, 1.0, near, (240, 186, 84))
    x = -.02
    while x < 1.02:
        w = rng.uniform(.05, .09); h = rng.uniform(.02, .055); p.box(x, .62 - h, w, .1, near)
        for wx in np.arange(x + .012, x + w - .012, .018):
            if rng.random() < .7: p.box(wx, .632 - h, .007, .011, (255, 214, 130))
        x += w
    # the bridge over the Nile
    p.waves(.655, .99, [(92, 98, 176), (76, 84, 164), (62, 72, 150), (50, 60, 136), (40, 50, 122), (32, 42, 108)], (222, 176, 190))
    p.box(-.02, .665, 1.04, .02, (240, 186, 84)); p.box(-.02, .661, 1.04, .005, (255, 226, 150))
    for k in range(6): p.box(.04 + k * .184, .68, .02, .035, (200, 146, 66)); p.line([(.05 + k * .184, .665), (.05 + k * .184, .625)], (255, 226, 150), .003); p.disc(.05 + k * .184, .622, .008, (255, 244, 200))
    p.felucca(.14, .84, .14, (255, 240, 220), (110, 52, 60)); p.felucca(.87, .86, .13, (255, 240, 220), (110, 52, 60), -1); p.felucca(.5, .8, .1, (255, 240, 220), (110, 52, 60))
    p.save('cairo')


def aswan():
    p = Pic(rays(sky([(0, (74, 186, 214)), (.35, (180, 226, 222)), (.55, (255, 226, 170)), (1, (255, 226, 170))]), .5, .3, .6))
    x = np.linspace(-.02, 1.02, 200)
    for y, a, f, ph, c in ((.47, .05, 5, 0, (250, 196, 128)), (.51, .045, 7, 2, (242, 168, 92)), (.56, .03, 6, 4, (232, 142, 66))): p.poly(list(zip(x, y + a * np.sin(x * f + ph))) + [(1.02, 1), (-.02, 1)], c)
    # painted Nubian houses: vaults, bright walls, patterns of triangles
    walls = [(40, 150, 190), (250, 206, 74), (236, 98, 70), (250, 246, 234), (60, 176, 150)]
    trims = [(250, 206, 74), (236, 98, 70), (250, 246, 234), (40, 150, 190), (250, 246, 234)]
    for k, (x0, w, h) in enumerate(((.03, .12, .1), (.16, .1, .13), (.29, .13, .1), (.62, .12, .11), (.75, .11, .14), (.87, .12, .1))):
        c, t = walls[k % 5], trims[k % 5]; y = .635
        if k % 2: p.disc(x0 + w / 2, y - h, w * .42, tuple(int(v * .92) for v in c), w * .4)
        p.box(x0, y - h, w, h, c)
        n = 6
        for i in range(n): p.poly([(x0 + i * w / n, y - h + .022), (x0 + (i + .5) * w / n, y - h + .004), (x0 + (i + 1) * w / n, y - h + .022)], t)
        p.box(x0, y - h + .023, w, .004, t); p.arch(x0 + w / 2, y, w * .24, h * .52, t); p.arch(x0 + w / 2, y, w * .16, h * .44, (88, 54, 44))
        for sx in (.2, .8): p.disc(x0 + w * sx, y - h * .46, w * .075, t); p.disc(x0 + w * sx, y - h * .46, w * .04, (88, 54, 44))
    for x0, s in ((.455, .23), (.56, .19), (.005, .2), (.995, .22)): p.palm(x0, .645, s)
    p.box(-.02, .632, 1.04, .02, (214, 150, 86))
    p.waves(.65, .99, [(58, 184, 190), (40, 166, 180), (28, 148, 168), (20, 130, 156), (14, 114, 144), (10, 100, 132)], (206, 244, 236))
    for x0, y0, r in ((.33, .72, .045), (.38, .735, .03), (.71, .78, .04)): p.disc(x0, y0, r, (150, 100, 78), r * .5); p.disc(x0 - r * .2, y0 - r * .1, r * .6, (186, 130, 98), r * .26)
    p.felucca(.13, .8, .16, (255, 255, 255), (236, 98, 70)); p.felucca(.87, .84, .15, (255, 250, 236), (40, 90, 150), -1); p.felucca(.5, .86, .13, (255, 255, 255), (236, 98, 70))
    p.save('aswan')


for f in (general, alexandria, cairo, aswan): f()
