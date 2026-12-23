"""Table tops of the city themes: table_<name>.png, drawn over the approved room picture.

    python3 Tools/make_table.py

The light and shade of the approved table are kept; only its surface changes.
Every picture covers the same box of the 1536 x 1024 room picture (BOX), and
SceneView.cs puts it back there. The patterns are our own, drawn here.
"""
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

ART = 'Assets/Resources/Art/'
BOX = (372, 452, 1348, 900)
SS = 3
# the corners of the table's surface, as if they were sharp: left, top, right, bottom
QUAD = [(344, 608), (886, 460), (1360, 632), (830, 867)]


def homography(src, dst):
    rows, rhs = [], []
    for (x, y), (u, v) in zip(src, dst):
        rows += [[x, y, 1, 0, 0, 0, -u * x, -u * y], [0, 0, 0, x, y, 1, -v * x, -v * y]]
        rhs += [u, v]
    return np.append(np.linalg.solve(np.array(rows, float), np.array(rhs, float)), 1).reshape(3, 3)


# u runs from the left corner to the bottom one, v from the left corner to the top one
TO_UV = homography(QUAD, [(0, 0), (0, 1), (1, 1), (1, 0)])


def uv(x, y):
    w = TO_UV[2, 0] * x + TO_UV[2, 1] * y + TO_UV[2, 2]
    return (TO_UV[0, 0] * x + TO_UV[0, 1] * y + TO_UV[0, 2]) / w, (TO_UV[1, 0] * x + TO_UV[1, 1] * y + TO_UV[1, 2]) / w


def rounded(u, v, r=.085, inset=0.0):
    """Below 0 inside a square with round corners."""
    a, b = np.abs(u - .5) - (.5 - inset - r), np.abs(v - .5) - (.5 - inset - r)
    return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - r


def edge(d, soft=.0016): return np.clip(.5 - d / soft, 0, 1)
def mix(a, b, k): return a * (1 - k[..., None]) + np.array(b, float) * k[..., None]


def star(x, y, r):
    """An eight-pointed star: two squares, one turned by 45 degrees."""
    q = (np.abs(x) + np.abs(y)) / np.sqrt(2)
    return np.minimum(np.maximum(np.abs(x), np.abs(y)), q) - r


def fractal(shape, seed, first=5, octaves=6):
    rng = np.random.default_rng(seed); out = np.zeros(shape)
    for o in range(octaves):
        n = first * 2 ** o
        out += ndi.map_coordinates(rng.standard_normal((n + 3, n + 3)), np.mgrid[0:shape[0], 0:shape[1]] * (n / max(shape)), order=3, mode='nearest') / 1.9 ** o
    return out


room = np.asarray(Image.open(ART + 'board_scene_concept.png').convert('RGB')).astype(float)
x0, y0, x1, y1 = BOX
W, H = (x1 - x0) * SS, (y1 - y0) * SS
X, Y = np.meshgrid(x0 + (np.arange(W) + .5) / SS, y0 + (np.arange(H) + .5) / SS)
U, V = uv(X, Y)
top = edge(rounded(U, V), .0022)
# the side of the board below the surface: the same outline, lower
depth = 31 + 12 * np.clip((Y - 600) / 260, 0, 1)
side = np.zeros_like(top)
for k in np.linspace(0, 1, 14):
    side = np.maximum(side, edge(rounded(*uv(X, Y - depth * k)), .0022))
side = np.clip(side - top, 0, 1)

wood = np.stack([ndi.zoom(room[y0:y1, x0:x1, c], SS, order=1) for c in range(3)], -1)
grey = room[..., :3] @ np.array([.3, .59, .11])
# light on the surface, measured on the bare wood round the board and spread under it
yy, xx = np.mgrid[0:1024, 0:1536] + .5
u, v = uv(xx, yy)
bare = (rounded(u, v, inset=.012) < 0) & (np.maximum(np.abs(u - .5), np.abs(v - .5)) > .425)
# a smooth surface through it (quadratic), so the middle has no steps
def terms(a, b): return np.stack([np.ones_like(a), a, b, a * b, a * a, b * b], -1)
light = np.clip(terms(u, v) @ np.linalg.lstsq(terms(u[bare], v[bare]), grey[bare], rcond=None)[0], 60, 220)
light = ndi.zoom(light[y0:y1, x0:x1] / grey[bare].mean(), SS, order=1)
light = 1 + (light - 1) * .8
fine = ndi.zoom((np.where(ndi.binary_erosion(bare, iterations=3), 1, 0) * ndi.gaussian_filter(grey, 1) / np.maximum(ndi.gaussian_filter(grey, 14), 1) + ~ndi.binary_erosion(bare, iterations=3))[y0:y1, x0:x1], SS, order=1)
side_light = ndi.zoom(ndi.gaussian_filter(grey, 5)[y0:y1, x0:x1], SS, order=1) / 118

# how far from the table's edge, and the place along that edge (0 to 1)
gap = np.minimum(np.minimum(U, 1 - U), np.minimum(V, 1 - V))
along = np.where(np.minimum(U, 1 - U) < np.minimum(V, 1 - V), V, U)
flat = np.ones(X.shape + (3,))
GOLD = (236, 186, 84)


def line(c, at, width, colour):
    return mix(c, colour, edge(np.abs(rounded(U, V, .085 - at * .7, at)) - width / 2))


def band(centre, n):
    """Coordinates inside a row of n equal cells that follows the edge."""
    a = along * n
    return (a - np.floor(a) - .5) / n, gap - centre, np.floor(a)


def general():
    c = flat * (30, 62, 158)
    c = line(c, .018, .006, GOLD); c = line(c, .099, .004, GOLD)
    x, y, k = band(.058, 17)
    s = star(x, y, .0135); c = mix(c, GOLD, edge(s) * edge(-s - .0035)); c = mix(c, (120, 160, 245), edge(star(x, y, .006)))
    d = np.abs(np.abs(x) - .5 / 17) + np.abs(y) - .008
    return mix(c, GOLD, edge(d)), (24, 50, 130), .35


def marble():
    n = fractal(X.shape, 4); m = fractal(X.shape, 9, 4)
    vein = np.exp(-np.abs(n + .35 * m) * 9) * np.clip(.55 + .5 * m, 0, 1)
    thin = np.exp(-np.abs(m - .4 * n + .5) * 16) * .7
    c = flat * (244, 243, 240)
    c = mix(c, (150, 156, 170), np.clip(vein + thin, 0, 1) * .75); c = mix(c, (214, 218, 226), np.clip(n * .25 + .1, 0, .5))
    c = line(c, .022, .005, GOLD); c = line(c, .1, .008, (34, 74, 168))
    return c, (226, 225, 224), .3


def khayameya():
    RED, NAVY, CREAM, SUN, SKY = (200, 46, 52), (28, 50, 120), (250, 240, 216), (244, 178, 52), (70, 160, 200)
    c = flat * CREAM
    c = mix(c, NAVY, edge(gap - .02)); c = mix(c, NAVY, edge(np.abs(gap - .102) - .006))
    x, y, k = band(.058, 13)
    c = mix(c, RED, edge(np.abs(gap - .058) - .034))
    d = np.abs(x) * .95 + np.abs(y)
    c = mix(c, CREAM, edge(d - .036)); odd = k % 2 == 0
    c = mix(c, np.where(odd[..., None], NAVY, SKY), edge(d - .0305))
    c = mix(c, SUN, edge(star(x, y, .0135))); c = mix(c, RED, edge(np.hypot(x, y) - .0075)); c = mix(c, CREAM, edge(np.hypot(x, y) - .003))
    e = np.abs(np.abs(x) - .5 / 13)
    c = mix(c, SUN, edge(np.hypot(e, np.abs(y) - .021) - .0055))
    b = along * 52; c = mix(c, SUN, edge(np.hypot((b - np.floor(b) - .5) / 52, gap - .0115) - .0042))
    return c, (150, 34, 42), .8


def alexandria():
    """White marble with rows of waves that roll along the edge."""
    c, _, _ = marble()
    c = mix(c, (244, 243, 240), edge(np.abs(gap - .06) - .045))
    n = 22
    for row, (at, colour) in enumerate(((.03, (120, 206, 236)), (.05, (52, 160, 212)), (.07, (24, 112, 184)))):
        a = along * n + .5 * (row % 2); x = (a - np.floor(a) - .5) / n
        r = np.hypot(x, gap - at - .012) # scales, one row over the other
        inside = edge(r - .027) * edge(gap - at - .024) * edge(at - .012 - gap)
        c = mix(c, colour, inside); c = mix(c, (255, 255, 255), inside * edge(np.abs(r - .024) - .0014)); c = mix(c, (255, 255, 255), inside * edge(np.abs(r - .014) - .001))
    c = line(c, .014, .005, GOLD); c = line(c, .101, .006, (24, 112, 184))
    return c, (52, 140, 190), .35


def cairo():
    """Appliqué of the tentmakers' street."""
    return khayameya()


def aswan():
    """Triangles and dots of the painted Nubian houses."""
    c = flat * (236, 122, 58); n = 26
    c = mix(c, (250, 240, 220), edge(np.abs(gap - .06) - .038))
    a = along * n; x = np.abs(a - np.floor(a) - .5) * 2
    up = np.clip((gap - .024) / .034, 0, 1); k = np.floor(a) % 2 == 0
    c = mix(c, np.where(k[..., None], (30, 150, 176), (250, 196, 60)), edge((up - x) * .034) * edge(np.abs(gap - .041) - .017))
    down = np.clip((.096 - gap) / .034, 0, 1); a2 = a + .5; x2 = np.abs(a2 - np.floor(a2) - .5) * 2; k2 = np.floor(a2) % 2 == 0
    c = mix(c, np.where(k2[..., None], (222, 70, 56), (40, 120, 110)), edge((down - x2) * .034) * edge(np.abs(gap - .079) - .017))
    c = mix(c, (110, 48, 30), edge(np.abs(gap - .06) - .002))
    b = along * 52; c = mix(c, (255, 246, 224), edge(np.hypot((b - np.floor(b) - .5) / 52, gap - .0115) - .0044))
    c = line(c, .1, .005, (110, 48, 30))
    return c, (176, 78, 38), .45


def save(name, surface, rim, cloth):
    c = surface * light[..., None]
    # a soft reflection of the window on polished tops
    shine = np.exp(-((U - .75) ** 2 + (V - .9) ** 2) / .09) * (1 - cloth) * .22
    c = c + (255 - c) * shine[..., None]
    lip = np.clip(1 - np.abs(rounded(U, V)) / .006, 0, 1) * .35
    c = c + (255 - c) * lip[..., None]
    r = flat * rim * np.clip(side_light, .5, .98)[..., None]
    a = np.clip(top + side, 0, 1)
    out = (c * top[..., None] + r * side[..., None]) / np.maximum(top + side, 1e-3)[..., None]
    write(name, out, a)


def write(name, colour, a):
    rgba = np.dstack([np.clip(colour, 0, 255) * a[..., None], a * 255])
    small = rgba.reshape(H // SS, SS, W // SS, SS, 4).mean((1, 3))
    small[..., :3] /= np.maximum(small[..., 3:], 1) / 255
    Image.fromarray(np.clip(small, 0, 255).round().astype('uint8')).save(ART + f'table_{name}.png', optimize=True)


for make in (general, alexandria, cairo, aswan):
    save(make.__name__, *make())

if __name__ == '__main__':
    for name, p in (('ring left', (475, 600)), ('ring top', (873, 481)), ('ring right', (1242, 617)), ('ring bottom', (827, 797))):
        print(name, [round(float(t), 3) for t in uv(*p)])
    back = np.linalg.inv(TO_UV)
    for m in (.12, .125, .13):
        print(m, [tuple(round(float(t), 1) for t in (back @ (a, b, 1))[:2] / (back @ (a, b, 1))[2]) for a, b in ((m, m), (m, 1 - m), (1 - m, 1 - m), (1 - m, m))])
