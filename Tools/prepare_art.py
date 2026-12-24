"""Builds the runtime sprites in Assets/Resources/Art from the approved art in
Assets/Art. The approved files are opaque RGB, so subjects are cut out first
(rembg / isnet-general-use), then trimmed and sized to the VISUAL_BIBLE budget.

    pip install pillow numpy scipy "rembg[cpu]"
    python3 Tools/prepare_art.py [folder-with-existing-cutouts]
"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as ndi

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC, OUT = f"{ROOT}/Assets/Art", f"{ROOT}/Assets/Resources/Art"
CUTS = sys.argv[1] if len(sys.argv) > 1 else None
_session = None


def cutout(name):
    global _session
    if CUTS:
        return Image.open(f"{CUTS}/{name}.png").convert("RGBA")
    from rembg import remove, new_session
    _session = _session or new_session("isnet-general-use")
    return remove(Image.open(f"{SRC}/{name}.png").convert("RGB"), session=_session)


def solid(im, name):
    """The model leaves see-through patches inside solid objects; close them
    and take the colour back from the original picture."""
    a = np.array(im)[..., 3]
    inner = ndi.binary_erosion(ndi.binary_fill_holes(a > 110), iterations=2)
    rgb = np.array(Image.open(f"{SRC}/{name}.png").convert("RGB"))
    out = np.array(im)
    out[inner, :3], out[inner, 3] = rgb[inner], 255
    return Image.fromarray(out)


def trim(im, size, pad=4):
    a = np.array(im)
    a[a[..., 3] < 12] = 0
    im = Image.fromarray(a)
    im = im.crop(im.getchannel("A").getbbox())
    im.thumbnail((size - 2 * pad, size - 2 * pad), Image.LANCZOS)
    out = Image.new("RGBA", (im.width + 2 * pad, im.height + 2 * pad))
    out.paste(im, (pad, pad))
    return out


def save(im, name):
    im.save(f"{OUT}/{name}.png", optimize=True)


SOLID = """cash_drawer chance_card city_card_frame community_card game_logo hotel_token
house_token icon_avatar icon_banknotes icon_coin icon_dice icon_gift icon_hotel icon_house
icon_play icon_star money_set scoreboard banker_concept avatar_01_businessman
avatar_03_alexandrian avatar_04_student avatar_05_cairene""".split()
OPEN = """avatar_02_businesswoman icon_crown icon_energy icon_key icon_map_pin icon_settings icon_shopping
icon_sound icon_trophy pawn_bicycle pawn_car pawn_limousine pawn_private_jet pawn_scooter
pawn_sports_car pawn_tuktuk""".split()


def subjects():
    for n in SOLID + OPEN:
        im = cutout(n)
        if n in SOLID:
            im = solid(im, n)
        size = 256 if n.startswith(("icon_", "pawn_")) else 1024 if n.startswith(("avatar", "banker", "city", "chance", "community", "scoreboard")) else 512
        if n == "house_token": size = 192
        save(trim(im, size), n)
        if n.startswith("avatar") or n.startswith("banker"):
            face(im, n)


def face(im, name):
    """Round head-and-shoulders portrait for the HUD."""
    box = im.getchannel("A").point(lambda v: 255 if v > 60 else 0).getbbox()
    h = box[3] - box[1]
    a = np.array(im.getchannel("A"))[box[1]:box[1] + int(h * .16)]
    xs = np.where(a > 60)[1]
    cx = int(np.median(xs)); s = int(h * .33); top = box[1] - int(h * .015)
    crop = im.crop((cx - s // 2, top, cx - s // 2 + s, top + s)).resize((256, 256), Image.LANCZOS)
    bg = Image.new("RGBA", (256, 256), (220, 230, 255, 255)); bg.alpha_composite(crop)
    m = Image.new("L", (1024, 1024)); ImageDraw.Draw(m).ellipse((8, 8, 1015, 1015), fill=255)
    bg.putalpha(m.resize((256, 256), Image.LANCZOS))
    save(bg, "face_" + name)


def pictures():
    for n, size in (("board_scene_concept", (1536, 1024)), ("main_menu_bg", (1080, 2160))):
        Image.open(f"{SRC}/{n}.png").convert("RGB").resize(size, Image.LANCZOS).save(f"{OUT}/{n}.png")
    im = Image.open(f"{SRC}/city_art_alexandria.png").convert("RGB")
    im.resize((960, 640), Image.LANCZOS).save(f"{OUT}/city_art_alexandria.png")


def open_frame():
    """City card frame with a real hole, so the city picture sits behind it."""
    im = Image.open(f"{OUT}/city_card_frame.png"); w, h = im.size
    m = Image.new("L", (w * 2, h * 2), 255)
    ImageDraw.Draw(m).rounded_rectangle((w * .304, h * .322, w * 1.698, h * 1.054), 8, fill=0)
    a = np.minimum(np.array(im.getchannel("A")), np.array(m.resize((w, h), Image.LANCZOS)))
    im.putalpha(Image.fromarray(a)); save(im, "city_card_frame_open")
    os.remove(f"{OUT}/city_card_frame.png")  # only the open version is used


def app_icon():
    bg = Image.new("RGBA", (512, 512), (26, 63, 160, 255))
    logo = Image.open(f"{OUT}/game_logo.png"); logo.thumbnail((430, 430), Image.LANCZOS)
    bg.alpha_composite(logo, ((512 - logo.width) // 2, (512 - logo.height) // 2))
    # Adaptive icon: phones crop the outer third of the front layer.
    front = Image.new("RGBA", (512, 512)); logo.thumbnail((300, 300), Image.LANCZOS)
    front.alpha_composite(logo, ((512 - logo.width) // 2, (512 - logo.height) // 2))
    out = f"{OUT}/../../Icons"; os.makedirs(out, exist_ok=True)
    bg.save(f"{out}/icon_flat.png"); front.save(f"{out}/icon_foreground.png")
    Image.new("RGBA", (512, 512), (26, 63, 160, 255)).save(f"{out}/icon_background.png")


def shapes():
    k = 4
    def rounded(size, r):
        m = Image.new("L", (size * k, size * k)); ImageDraw.Draw(m).rounded_rectangle((0, 0, size * k - 1, size * k - 1), r * k, fill=255)
        return m.resize((size, size), Image.LANCZOS)
    def white(mask):
        im = Image.new("RGBA", mask.size, (255, 255, 255, 255)); im.putalpha(mask); return im
    save(white(rounded(128, 56)), "ui_pill")
    save(white(rounded(80, 32)), "ui_card")
    save(white(rounded(32, 8)), "ui_tile")
    save(white(rounded(256, 128)), "ui_circle")
    sh = Image.new("L", (160, 160)); sh.paste(rounded(96, 32), (32, 32))
    save(white(sh.filter(ImageFilter.GaussianBlur(12))), "ui_shadow")
    y, x = np.mgrid[0:256, 0:256]; d = np.hypot(x - 127.5, y - 127.5) / 127.5
    save(white(Image.fromarray((np.clip(1 - d, 0, 1) ** 1.6 * 255).astype("uint8"))), "ui_glow")
    # Darkness with a soft round hole: laid over the room, it leaves one seat lit.
    y, x = np.mgrid[0:512, 0:512]; d = np.hypot(x - 255.5, y - 255.5) / 255.5
    t = np.clip((d - .06) / .10, 0, 1); hole = t * t * (3 - 2 * t)
    save(white(Image.fromarray((hole * 255).astype("uint8"))), "ui_spotlight")
    g = np.repeat(np.linspace(0, 255, 64)[::-1, None], 8, 1).astype("uint8")
    save(white(Image.fromarray(g)), "ui_fade")


# ---- dice: a rounded cube, ray-marched, so every face value is a true 3D view
FACES = {1: (0, 1, 0), 6: (0, -1, 0), 2: (0, 0, 1), 5: (0, 0, -1), 3: (1, 0, 0), 4: (-1, 0, 0)}
PIPS = {1: [(0, 0)], 2: [(-1, -1), (1, 1)], 3: [(-1, -1), (0, 0), (1, 1)], 4: [(-1, -1), (1, 1), (-1, 1), (1, -1)],
        5: [(-1, -1), (1, 1), (-1, 1), (1, -1), (0, 0)], 6: [(-1, -1), (-1, 0), (-1, 1), (1, -1), (1, 0), (1, 1)]}


def rot(ax, deg):
    a = np.radians(deg); c, s = np.cos(a), np.sin(a)
    return np.array({"x": [[1, 0, 0], [0, c, -s], [0, s, c]], "y": [[c, 0, s], [0, 1, 0], [-s, 0, c]], "z": [[c, -s, 0], [s, c, 0], [0, 0, 1]]}[ax], float)


def die(R, n=384, out=192):
    half, rad = .78, .24
    def sdf(p):
        q = np.abs(p) - (half - rad)
        return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(-1), 0) - rad
    s = 1.42
    X, Y = np.meshgrid(np.linspace(-s, s, n), np.linspace(s, -s, n))
    o = np.stack([X, Y, np.full_like(X, 3)], -1) @ R; d = np.array([0, 0, -1.]) @ R
    t = np.zeros((n, n))
    for _ in range(48):
        t = np.minimum(t + sdf(o + t[..., None] * d), 6)
    p = o + t[..., None] * d; hit = sdf(p) < .01
    e = 1e-3; N = np.stack([sdf(p + e * v) - sdf(p - e * v) for v in np.eye(3)], -1); N /= np.linalg.norm(N, axis=-1, keepdims=True) + 1e-9
    col = np.full((n, n, 3), (250, 251, 255.)); 
    for v, f in FACES.items():
        f = np.array(f, float); u = np.roll(f, 1); w = np.cross(f, u)
        front = p @ f > half - .1
        for a, b in PIPS[v]:
            dist = np.hypot(p @ u - a * .36, p @ w - b * .36); r = .2 if v == 1 else .125
            k = np.clip((r - dist) / .02, 0, 1) * front
            col = col * (1 - k[..., None]) + np.array((26, 63, 160.)) * k[..., None]
    NW = N @ R.T; L = np.array([-.45, .8, .55]); L /= np.linalg.norm(L)
    diff = np.clip(NW @ L, 0, 1); spec = np.clip(NW @ ((L + [0, 0, 1]) / np.linalg.norm(L + [0, 0, 1])), 0, 1) ** 60
    img = col * (.62 + .42 * diff)[..., None] * np.array([.97, .985, 1.03]) + 90 * spec[..., None]
    rgba = np.dstack([np.clip(img, 0, 255), hit * 255.]).astype("uint8")
    return Image.fromarray(rgba).resize((out, out), Image.LANCZOS)


def dice():
    cam = rot("x", 48) @ rot("y", 32)
    up = {1: np.eye(3), 6: rot("x", 180), 2: rot("x", -90), 5: rot("x", 90), 3: rot("z", 90), 4: rot("z", -90)}
    for v, R in up.items():
        assert np.allclose(R @ np.array(FACES[v], float), (0, 1, 0), atol=1e-6), v
        save(die(cam @ R), f"dice_{v}")
    for i in range(12):
        save(die(rot("x", 48 + i * 60) @ rot("z", i * 90 + 20) @ rot("y", i * 30)), f"dice_roll_{i}")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    subjects(); open_frame(); pictures(); app_icon(); shapes(); dice()
