"""Store art: framed Google Play screenshots and the feature graphic.

Screenshots: raw in-game captures (1080 x 1920, taken in the editor) in Store/screenshots/raw are placed
under a headline on a background matched to their theme, giving Store/screenshots/<name>.png at 1080 x 1920.
Feature graphic: drawn from the game's own sprites (Assets/Resources/Art) into Store/feature_graphic.png.

Run from the repo root:  python Tools/make_store.py   (needs Pillow)
"""
import math
import os

from PIL import Image, ImageDraw, ImageFilter, ImageFont

FONTS = os.path.join("Assets", "Fonts", "Poppins")
ART = os.path.join("Assets", "Resources", "Art")


def font(weight, size):
    return ImageFont.truetype(os.path.join(FONTS, "Poppins-%s.ttf" % weight), size)


def hexc(h, a=255):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (a,)


def gradient(size, top, bottom):
    w, h = size
    img = Image.new("RGBA", size)
    d = ImageDraw.Draw(img)
    for y in range(h):
        k = y / (h - 1)
        d.line([(0, y), (w, y)], fill=tuple(int(top[i] * (1 - k) + bottom[i] * k) for i in range(3)) + (255,))
    return img


def rounded_mask(size, radius):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, size[0] - 1, size[1] - 1], radius=radius, fill=255)
    return m


def shadow(size, radius, blur, alpha):
    pad = blur * 3
    s = Image.new("RGBA", (size[0] + pad * 2, size[1] + pad * 2), (0, 0, 0, 0))
    ImageDraw.Draw(s).rounded_rectangle([pad, pad, pad + size[0], pad + size[1]], radius=radius, fill=(0, 0, 0, alpha))
    return s.filter(ImageFilter.GaussianBlur(blur)), pad


# ---------------------------------------------------------------- screenshots

SHOTS = [
    # file, headline lines, background top, bottom, ink, accent word index
    ("1_gameplay", ["TILT TO SLIDE", "EVERY BLOCK HOME"], "F6EEE3", "EBDCCB", "5A4636", "F26B60"),
    ("2_perfect", ["MATCH PAR", "FOR A PERFECT"], "2A2E48", "14151F", "ECEDF7", "FF6B8A"),
    ("3_daily", ["A NEW DAILY PUZZLE", "SAME FOR EVERYONE"], "E3F6EC", "CDEBDD", "2D5244", "2F9E77"),
    ("4_obsidian", ["EVERY BLOCK", "MOVES AT ONCE"], "26252C", "0A0A0D", "F4ECDC", "E2B84B"),
    ("5_themes", ["UNLOCK", "BEAUTIFUL THEMES"], "2A2E48", "14151F", "ECEDF7", "FF6B8A"),
    ("6_home", ["SIMPLE TO LEARN", "HARD TO PUT DOWN"], "F6EEE3", "EBDCCB", "5A4636", "F26B60"),
]


def screenshot(name, lines, top, bottom, ink, accent):
    W, H = 1080, 1920
    img = gradient((W, H), hexc(top), hexc(bottom))
    d = ImageDraw.Draw(img)
    # headline: first line in ink, second in the theme's accent
    f = font("Black", 92)
    y = 120
    for i, line in enumerate(lines):
        while d.textlength(line, font=f) > W - 120:
            f = font("Black", f.size - 4)
        tw = d.textlength(line, font=f)
        d.text(((W - tw) / 2, y), line, font=f, fill=hexc(accent) if i == 1 else hexc(ink))
        y += f.size + 14
    # the capture, rounded like a phone screen, with a soft shadow, bleeding off the bottom edge
    shot = Image.open(os.path.join("Store", "screenshots", "raw", name + ".png")).convert("RGBA")
    sw = 860
    sh = int(shot.height * sw / shot.width)
    shot = shot.resize((sw, sh), Image.LANCZOS)
    radius = 64
    x0, y0 = (W - sw) // 2, 420
    sd, pad = shadow((sw, sh), radius, 28, 110)
    img.alpha_composite(sd, (x0 - pad, y0 - pad + 18))
    frame = Image.new("RGBA", (sw + 24, sh + 24), (0, 0, 0, 0))
    ImageDraw.Draw(frame).rounded_rectangle([0, 0, sw + 23, sh + 23], radius=radius + 12, fill=(20, 20, 26, 255))
    img.alpha_composite(frame, (x0 - 12, y0 - 12))
    img.paste(shot, (x0, y0), rounded_mask((sw, sh), radius))
    out = os.path.join("Store", "screenshots", name + ".png")
    img.convert("RGB").save(out)
    return out


# ---------------------------------------------------------------- feature graphic

def sprite(name, size, color, alpha=1.0):
    """Game sprite tinted like a SpriteRenderer (multiply)."""
    s = Image.open(os.path.join(ART, name + ".png")).convert("RGBA").resize((size, size), Image.LANCZOS)
    bands = s.split()
    rgb = [band.point(lambda v, m=color[i]: v * m // 255) for i, band in enumerate(bands[:3])]
    a = bands[3].point(lambda v: int(v * alpha))
    return Image.merge("RGBA", (*rgb, a))


def feature_graphic():
    W, H = 2048, 1000  # drawn at 2x, saved at 1024 x 500
    bg_top, bg_bot = hexc("2A2E50"), hexc("12131C")
    img = gradient((W, H), bg_top, bg_bot)

    # soft colour glows behind the board
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([1180, 40, 1980, 900], fill=hexc("FF6B8A", 70))
    gd.ellipse([1000, 380, 1600, 1100], fill=hexc("4FD1C5", 55))
    img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(140)))

    # ---- board (Night palette), built on its own layer then rotated
    pink, teal, yellow, purple = hexc("FF6B8A"), hexc("4FD1C5"), hexc("FFC857"), hexc("8B7CFF")
    floor = hexc("2F3350")
    cols, rows, cell, gap = 4, 4, 138, 16  # square board, like the game's
    pitch = cell + gap
    bw, bh = cols * pitch - gap, rows * pitch - gap
    margin = 34
    layer = Image.new("RGBA", (bw + margin * 2 + 200, bh + margin * 2 + 200), (0, 0, 0, 0))
    ox, oy = 100 + margin, 100 + margin
    ld = ImageDraw.Draw(layer)
    ld.rounded_rectangle([ox - margin, oy - margin, ox + bw + margin, oy + bh + margin], radius=70, fill=(8, 9, 16, 150))

    def pos(cx, cy):
        return ox + cx * pitch, oy + cy * pitch

    # One tilt to the RIGHT, as in the game every block moves the same way:
    # teal slides to the wall, pink slides into its outline and locks (the gap at (3,3) stops it),
    # yellow is already against the gap at (2,0), purple sits at the wall.
    holes = {(2, 0), (3, 3)}
    for cy in range(rows):
        for cx in range(cols):
            if (cx, cy) not in holes:
                layer.alpha_composite(sprite("tile", cell, floor), pos(cx, cy))

    layer.alpha_composite(sprite("target", cell, purple), pos(0, 2))
    layer.alpha_composite(sprite("target", cell, yellow), pos(3, 2))

    fx = Image.new("RGBA", layer.size, (0, 0, 0, 0))
    fd = ImageDraw.Draw(fx)
    tx, ty = pos(3, 1)
    fd.rounded_rectangle([pos(0, 1)[0] + 30, ty + 40, tx + 40, ty + cell - 40], radius=40, fill=teal[:3] + (95,))
    px_, py_ = pos(2, 3)
    fd.rounded_rectangle([pos(0, 3)[0] + 30, py_ + 40, px_ + 40, py_ + cell - 40], radius=40, fill=pink[:3] + (95,))
    layer.alpha_composite(fx)

    layer.alpha_composite(sprite("target", cell, pink), (px_, py_))
    layer.alpha_composite(sprite("piece", cell, pink), (px_, py_))
    ring_size = int(cell * 1.7)
    layer.alpha_composite(sprite("ring", ring_size, pink, 0.55), (px_ - (ring_size - cell) // 2, py_ - (ring_size - cell) // 2))
    layer.alpha_composite(sprite("piece", cell, teal), (tx, ty))
    layer.alpha_composite(sprite("piece", cell, yellow), pos(1, 0))
    layer.alpha_composite(sprite("piece", cell, purple), pos(3, 0))

    layer = layer.rotate(-7, resample=Image.BICUBIC, expand=True)
    sd = layer.split()[3].filter(ImageFilter.GaussianBlur(30)).point(lambda v: int(v * 0.55))
    shadow_img = Image.new("RGBA", layer.size, (0, 0, 0, 0))
    shadow_img.putalpha(sd)
    bx = 1545 - layer.width // 2
    by = H // 2 - layer.height // 2 + 10
    img.alpha_composite(shadow_img, (bx + 10, by + 30))
    img.alpha_composite(layer, (bx, by))

    # ---- logo and lines: laid out from the glyphs' real ink boxes, evenly spaced, centred on the board
    d = ImageDraw.Draw(img)
    blocks = [
        ("slidelock", font("Black", 200), hexc("F4F2FF"), 0),
        ("TILT  ·  SLIDE  ·  LOCK", font("Bold", 58), pink, 46),
        ("ONE TILT MOVES EVERY BLOCK", font("SemiBold", 42), hexc("ECEDF7", 175), 30),
    ]
    boxes = [f.getbbox(t) for t, f, _, _ in blocks]
    total = sum(bb[3] - bb[1] for bb in boxes) + sum(g for _, _, _, g in blocks)
    y = H / 2 - total / 2
    left = 124
    for (text, f, col, g), bb in zip(blocks, boxes):
        y += g
        d.text((left - bb[0], y - bb[1]), text, font=f, fill=col)
        y += bb[3] - bb[1]

    out = os.path.join("Store", "feature_graphic.png")
    img.resize((W // 2, H // 2), Image.LANCZOS).convert("RGB").save(out)
    return out


if __name__ == "__main__":
    for s in SHOTS:
        print(screenshot(*s))
    print(feature_graphic())
