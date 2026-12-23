"""Widens the approved room picture for wide phones: room_left.png and room_right.png.

The picture is 3:2 and phones are up to 20:9. On the left the room goes on
behind a wooden door frame (the picture ends in the middle of the cash
drawer); on the right the window wall and the floor go on. Every pixel comes
from the approved picture. Each side is 256 px wide in a picture of 1536 x 1024.
"""
import numpy as np
from PIL import Image, ImageFilter

ART = 'Assets/Resources/Art/'
W, H = 256, 1024
room = Image.open(ART + 'board_scene_concept.png').convert('RGB')


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ---- left: a door frame of the wardrobe's wood
wood = room.crop((78, 2, 200, 150)).resize((W, H), Image.LANCZOS)
left = np.asarray(wood).astype(float)
grain = np.asarray(room.crop((0, 2, 60, 200)).resize((W, H), Image.LANCZOS)).astype(float)
left = left * .6 + grain * .4
x = np.arange(W)[None, :, None]
light = np.ones((1, W, 1)) * .86
light = light * (1 - .10 * smooth(150, 0, x))
bevel = 188  # the frame's inner moulding starts here
light = np.where(x >= bevel, light * 1.12, light)
light = light * (1 - .45 * np.exp(-((x - bevel) / 3.0) ** 2))
light = light * (1 - .16 * np.exp(-((x - bevel + 10) / 9.0) ** 2))
light = light * (1 + .22 * np.exp(-((x - (W - 4)) / 5.0) ** 2))
down = np.linspace(1.04, .84, H)[:, None, None]
Image.fromarray(np.clip(left * light * down, 0, 255).astype('uint8')).save(ART + 'room_left.png', optimize=True)

# ---- right: pull the last columns out, following the lines of the shelf
src = np.asarray(room).astype(float)
take = 86  # nothing but wall, shelf, floor and rug in the last columns
out = np.zeros((H, W, 3))
for i in range(W):
    t = (i + .5) / W
    # starts at the seam at the picture's own scale and stretches gently
    out[:, i] = src[:, int(1535 - (take - 1) * (1 - t))]
# mirror so the seam matches, then slide each column down along the shelf's slope
out = np.zeros((H, W, 3))
for i in range(W):
    d = (i + .5) / W * take
    a = 1535 - d
    c = src[:, int(a)] * (1 - a % 1) + src[:, min(1535, int(a) + 1)] * (a % 1)
    slope = np.interp(np.arange(H), [0, 150, 300, 480, 560, 700, 1023], [.10, .13, .20, .36, .40, .30, .10])
    shift = slope * (i + .5 + d)  # undo the mirrored slope and go on with the real one
    y = np.clip(np.arange(H) - shift, 0, H - 1)
    y0 = y.astype(int); f = (y - y0)[:, None]
    out[:, i] = c[y0] * (1 - f) + c[np.minimum(H - 1, y0 + 1)] * f
Image.fromarray(np.clip(out, 0, 255).astype('uint8')).save(ART + 'room_right.png', optimize=True)
