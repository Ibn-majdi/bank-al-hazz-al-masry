"""Driving pictures of the vehicles, made from the finished pawns in
Assets/Resources/Art: the golden stand is cut away and the hubs turn.
The hubs look the same after a quarter turn, so four pictures make a loop.

    python3 Tools/make_rides.py
"""
import os
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi

ART = os.path.dirname(os.path.dirname(os.path.abspath(__file__))) + "/Assets/Resources/Art/"
FRAMES = 4
# In quarter pixels below the middle of the picture: the stand's outline, what
# is in front of it, and each hub as centre x, centre y, half width, half height.
RIDES = {
    "bicycle": dict(stand=[(385, 264), (445, 252), (447, 340), (475, 345), (560, 330), (612, 395), (612, 500), (186, 500), (186, 390), (215, 340), (325, 328), (350, 308), (398, 304)],
                    hubs=[(121, 155, 40, 47), (673, 239, 44, 48)]),
    "scooter": dict(stand=[(400, 282), (513, 296), (515, 335), (560, 340), (712, 365), (712, 500), (200, 500), (200, 370), (250, 338), (360, 335), (400, 325)],
                    hubs=[(123, 183, 50, 58), (772, 284, 50, 53)]),
    "tuktuk": dict(stand=[(444, 268), (564, 286), (564, 320), (600, 325), (760, 365), (760, 500), (246, 500), (246, 365), (290, 315), (408, 322), (444, 310)],
                   hubs=[]),
    "car": dict(stand=[(436, 160), (464, 163), (474, 196), (735, 196), (735, 370), (255, 370), (255, 235), (290, 196), (404, 196), (436, 190)],
                front=(552, 157, 101, 106), hubs=[(130, 82, 43, 63), (527, 152, 49, 66)]),
    "limousine": dict(stand=[(424, 64), (436, 66), (560, 90), (582, 98), (590, 170), (720, 190), (720, 292), (250, 292), (250, 130), (424, 118)],
                      front=(660, 86, 56, 72), hubs=[(652, 88, 40, 56), (121, -36, 41, 46)]),
    "private_jet": dict(stand=[(480, 126), (596, 134), (640, 150), (776, 200), (776, 372), (290, 372), (290, 170), (480, 168)], hubs=[]),
}


def turned(a, cx, cy, rx, ry, angle):
    """Turn the ellipse as if it were a disc seen at an angle."""
    y, x = np.mgrid[0:a.shape[0], 0:a.shape[1]].astype(float)
    u, v = (x - cx) / rx, (y - cy) / ry
    c, s = np.cos(angle), np.sin(angle)
    at = [cy + (s * u + c * v) * ry, cx + (c * u - s * v) * rx]
    pre = a.copy(); pre[..., :3] *= a[..., 3:] / 255
    spun = np.stack([ndi.map_coordinates(pre[..., k], at, order=1, mode="nearest") for k in range(4)], -1)
    inside = np.clip((1 - np.hypot(u, v)) * min(rx, ry) / 1.5, 0, 1)[..., None]
    out = pre * (1 - inside) + spun * inside
    out[..., :3] = np.where(out[..., 3:] > 0, out[..., :3] / np.maximum(out[..., 3:], 1) * 255, 0)
    return out


for name, ride in RIDES.items():
    im = Image.open(ART + f"pawn_{name}.png").convert("RGBA")
    a = np.array(im).astype(float)
    h, w = a.shape[:2]
    mid = h // 2
    big = Image.new("L", (w * 4, h * 4)); ImageDraw.Draw(big).polygon([(x, y + mid * 4) for x, y in ride["stand"]], fill=255)
    region = np.array(big.resize((w, h), Image.BOX)) / 255.0
    tyre = (a[..., 2] > a[..., 0] + 6) & (a[..., 3] > 60)  # dark blue; the stand is gold
    tyre = ndi.binary_opening(tyre, iterations=1)
    if "front" in ride:
        cx, cy, rx, ry = ride["front"]
        y, x = np.mgrid[0:h, 0:w]
        tyre |= np.hypot((x + .5 - cx / 4) / (rx / 4), (y + .5 - mid - cy / 4) / (ry / 4)) < 1
    keep = 1 - region * (1 - ndi.gaussian_filter(tyre.astype(float), .5))
    a[..., 3] *= np.where(keep < .3, 0, keep)
    islands, count = ndi.label(a[..., 3] > 12)  # crumbs of the stand's edge
    sizes = ndi.sum(np.ones_like(islands), islands, range(count + 1))
    a[..., 3] *= (sizes > sizes[1:].max() * .1)[islands] * (islands > 0)
    for f in range(FRAMES):
        out = a
        for cx, cy, rx, ry in ride["hubs"]:
            out = turned(out, cx / 4, mid + cy / 4, rx / 4, ry / 4, f * np.pi / 2 / FRAMES)
        Image.fromarray(np.clip(out, 0, 255).round().astype("uint8")).save(ART + f"ride_{name}_{f}.png", optimize=True)
        if not ride["hubs"]:
            break
