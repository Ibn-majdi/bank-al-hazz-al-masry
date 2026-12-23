"""The helper cards (power_<letter>.png), the ticket and the shield, in the glossy
style of the approved icons. Shapes are drawn here and lit as if they were puffed up;
the coin, key, dice and notes come from the approved icons.

    python3 Tools/make_cards.py
"""
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi

ART = 'Assets/Resources/Art/'
K = 3  # drawn this much larger, then reduced


def mask(w, h, draw):
    im = Image.new('L', (w * K, h * K)); draw(ImageDraw.Draw(im)); return np.asarray(im) / 255.0


def pts(*p): return [(x * K, y * K) for x, y in p]


def puff(m, colour, round_=14, shine=.55, dark=.45):
    """Light a flat shape from the top left as if it were inflated."""
    r = round_ * K
    d = np.minimum(ndi.distance_transform_edt(m > .5), r) / r
    height = ndi.gaussian_filter(np.sqrt(1 - (1 - d) ** 2) * r, 1.2 * K)
    gy, gx = np.gradient(height)
    n = np.sqrt(gx ** 2 + gy ** 2 + 1)
    side = (gx * .5 + gy * .72) / n + .62 / n
    c = np.array(colour, float)
    tone = np.clip(side, 0, 1.3)[..., None]
    out = c * (1 - dark) + c * dark * tone * 1.35
    spec = np.clip((side - .86) / .3, 0, 1) ** 2 * shine
    out = out + (255 - out) * spec[..., None]
    return np.dstack([np.clip(out, 0, 255), ndi.gaussian_filter(m, .4 * K) * 255])


def over(base, top):
    a = top[..., 3:] / 255; b = base[..., 3:] / 255; o = a + b * (1 - a)
    rgb = (top[..., :3] * a + base[..., :3] * b * (1 - a)) / np.maximum(o, 1e-4)
    return np.dstack([rgb, o * 255])


def shrink(a):
    h, w = a.shape[0] // K, a.shape[1] // K
    p = np.dstack([a[..., :3] * a[..., 3:] / 255, a[..., 3:]])[:h * K, :w * K].reshape(h, K, w, K, 4).mean((1, 3))
    p[..., :3] /= np.maximum(p[..., 3:], 1) / 255
    return Image.fromarray(np.clip(p, 0, 255).round().astype('uint8'))


GOLD, BLUE, RED, WHITE = (245, 180, 52), (44, 98, 214), (222, 58, 52), (250, 250, 252)


def curve(points, n=24):
    """A closed smooth line through quadratic pieces: corner, control, corner..."""
    out = []
    for i in range(0, len(points) - 2, 2):
        a, b, c = map(np.array, points[i:i + 3])
        for t in np.linspace(0, 1, n): out.append(tuple(((1 - t) ** 2 * a + 2 * t * (1 - t) * b + t * t * c) * K))
    return out


def shield():
    def shape(s):
        q = lambda x, y: (128 + (x - 128) * s, 126 + (y - 126) * s)
        return curve([q(128, 8), q(75, 38), q(24, 38), q(18, 180), q(128, 250), q(238, 180), q(232, 38), q(181, 38), q(128, 8)])
    a = puff(mask(256, 256, lambda d: d.polygon(shape(1), fill=255)), GOLD)
    a = over(a, puff(mask(256, 256, lambda d: d.polygon(shape(.78), fill=255)), BLUE, 22))
    star = [(128 + (46 if i % 2 == 0 else 20) * np.sin(i * np.pi / 5), 126 - (46 if i % 2 == 0 else 20) * np.cos(i * np.pi / 5)) for i in range(10)]
    return shrink(over(a, puff(mask(256, 256, lambda d: d.polygon(pts(*star), fill=255)), GOLD, 9)))


def ticket():
    def body(d):
        d.rounded_rectangle([8 * K, 50 * K, 248 * K, 206 * K], 18 * K, fill=255)
        for y in (128,):
            for x in (8, 248): d.ellipse([(x - 22) * K, (y - 22) * K, (x + 22) * K, (y + 22) * K], fill=0)
    a = puff(mask(256, 256, body), RED, 14)
    def inner(d):
        d.rounded_rectangle([40 * K, 72 * K, 176 * K, 184 * K], 10 * K, outline=255, width=6 * K)
        for y in range(66, 196, 20): d.rounded_rectangle([196 * K, y * K, 203 * K, (y + 10) * K], 3 * K, fill=255)
    a = over(a, puff(mask(256, 256, inner), (255, 226, 160), 4))
    star = [(108 + (38 if i % 2 == 0 else 17) * np.sin(i * np.pi / 5), 130 - (38 if i % 2 == 0 else 17) * np.cos(i * np.pi / 5)) for i in range(10)]
    a = over(a, puff(mask(256, 256, lambda d: d.polygon(pts(*star), fill=255)), GOLD, 8))
    return shrink(a).rotate(14, Image.BICUBIC)


def note():
    def shape(d):
        for x, y in ((66, 196), (184, 172)):
            d.ellipse([(x - 38) * K, (y - 29) * K, (x + 38) * K, (y + 29) * K], fill=255); d.rectangle([(x + 16) * K, (y - 136) * K, (x + 38) * K, y * K], fill=255)
        d.polygon(pts((82, 36), (222, 8), (222, 62), (82, 90)), fill=255)
    return shrink(puff(mask(256, 256, shape), (44, 98, 214), 13))


def tag():
    a = puff(mask(256, 256, lambda d: d.polygon(pts((20, 128), (84, 44), (236, 44), (236, 212), (84, 212)), fill=255)), (52, 172, 104), 16)
    hole = mask(256, 256, lambda d: d.ellipse([62 * K, 108 * K, 102 * K, 148 * K], fill=255))
    a = over(a, puff(hole, GOLD, 8)); a = over(a, np.dstack([np.full(hole.shape + (3,), 40.), mask(256, 256, lambda d: d.ellipse([72 * K, 118 * K, 92 * K, 138 * K], fill=255)) * 255]))
    def half(d):
        d.line(pts((206, 76), (134, 180)), fill=255, width=16 * K)
        for x, y in ((146, 90), (194, 166)): d.ellipse([(x - 23) * K, (y - 23) * K, (x + 23) * K, (y + 23) * K], outline=255, width=13 * K)
    return shrink(over(a, puff(mask(256, 256, half), WHITE, 7))).rotate(-10, Image.BICUBIC)


def loop():
    """A round arrow: once more."""
    def ring(d):
        d.arc([22 * K, 22 * K, 234 * K, 234 * K], -40, 250, fill=255, width=34 * K)
    m = mask(256, 256, ring)
    m = np.maximum(m, mask(256, 256, lambda d: d.polygon(pts((160, 10), (250, 62), (166, 104)), fill=0)))
    end = np.radians(-40); x, y = 128 + 89 * np.cos(end), 128 + 89 * np.sin(end)
    m = np.maximum(m, mask(256, 256, lambda d: d.polygon(pts((x - 52, y - 26), (x + 40, y - 50), (x + 34, y + 44)), fill=255)))
    return shrink(puff(m, (60, 180, 240), 14))


def steps():
    """Three chevrons that grow: so many squares ahead."""
    a = np.zeros((256 * K, 256 * K, 4))
    for i, (x, s) in enumerate(((34, .62), (92, .8), (160, 1))):
        h = 92 * s; t = 44 * s
        m = mask(256, 256, lambda d: d.polygon(pts((x, 128 - h), (x + t, 128 - h), (x + t + h * .62, 128), (x + t, 128 + h), (x, 128 + h), (x + h * .62, 128)), fill=255))
        a = over(a, puff(m, [(250, 200, 80), (246, 160, 50), (238, 112, 40)][i], 12))
    return shrink(a)


def icon(name, size):
    im = Image.open(ART + name + '.png').convert('RGBA'); im.thumbnail((size, size), Image.LANCZOS); return im


def paste(base, im, x, y, shadow=True):
    x, y = int(x - im.width / 2), int(y - im.height / 2)
    if shadow:
        s = Image.new('RGBA', base.size); s.paste((8, 16, 50, 130), (x, y + 12), im.getchannel('A'))
        base.alpha_composite(Image.fromarray(np.stack([ndi.gaussian_filter(np.asarray(s)[..., c].astype(float), 8) if c == 3 else np.full((base.height, base.width), [8, 16, 50][c]) for c in range(3 + 1)], -1).astype('uint8')))
    base.alpha_composite(im, (x, y))


W, H = 440, 480


def card(colour, draw):
    """A gold frame round a coloured field with eight-pointed stars; an empty plate for the name."""
    y, x = np.mgrid[0:H * K, 0:W * K] / K
    outer = mask(W, H, lambda d: d.rounded_rectangle([4 * K, 4 * K, (W - 4) * K, (H - 4) * K], 44 * K, fill=255))
    inner = mask(W, H, lambda d: d.rounded_rectangle([26 * K, 26 * K, (W - 26) * K, (H - 26) * K], 28 * K, fill=255))
    a = puff(outer, GOLD, 12)
    c = np.array(colour, float)
    glow = np.exp(-(((x - W / 2) / 170) ** 2 + ((y - 195) / 170) ** 2))[..., None]
    field = c * .62 + (c * .38 + (255 - c) * .5) * glow
    ray = (np.cos(np.arctan2(y - 195, x - W / 2) * 14) > 0)[..., None] * glow * 16
    u, v = (x + y) % 56 - 28, (x - y) % 56 - 28
    star = np.minimum(np.maximum(abs(u), abs(v)), (abs(u) + abs(v)) / 1.414) - 13
    lines = np.clip(1.6 - abs(star), 0, 1)[..., None] * (1 - glow) * .22
    field = field + ray; field = field + (255 - field) * lines
    a = over(a, np.dstack([np.clip(field, 0, 255), inner * 255]))
    edge = np.clip(inner - ndi.gaussian_filter(inner, 6 * K), 0, 1)
    a[..., :3] *= (1 - edge * .8)[..., None]
    plate = mask(W, H, lambda d: d.rounded_rectangle([14 * K, 382 * K, (W - 14) * K, 466 * K], 34 * K, fill=255))
    a = over(a, puff(plate, GOLD, 8))
    a = over(a, puff(mask(W, H, lambda d: d.rounded_rectangle([22 * K, 390 * K, (W - 22) * K, 458 * K], 28 * K, fill=255)), (18, 46, 115), 8, .15))
    out = shrink(a)
    draw(out)
    return out


def big(im, s): return im.resize((s, int(im.height * s / im.width)), Image.LANCZOS)


made = {'icon_shield': shield(), 'icon_ticket': ticket(), 'icon_music': note()}
for n, im in made.items(): im.save(ART + n + '.png', optimize=True)
t, l, st = tag(), loop(), steps()


def double(b):
    n = icon('icon_banknotes', 214); paste(b, n, 162, 184); paste(b, n, 274, 226)


def again(b): paste(b, big(l, 300), 220, 206); paste(b, icon('icon_dice', 176), 220, 208)


for letter, colour, draw in (
        ('s', (52, 120, 225), lambda b: paste(b, big(made['icon_shield'], 280), 220, 206)),
        ('d', (46, 160, 110), lambda b: paste(b, big(t, 290), 220, 206)),
        ('x', (226, 150, 40), double),
        ('a', (124, 84, 214), again),
        ('g', (214, 78, 66), lambda b: paste(b, big(st, 290), 220, 206)),
        ('k', (34, 150, 160), lambda b: paste(b, icon('icon_key', 262), 220, 206))):
    card(colour, draw).save(ART + f'power_{letter}.png', optimize=True)
