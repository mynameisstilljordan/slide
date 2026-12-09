"""Generates the game's sprites, icons and app icon into Assets/Resources/Art.

Everything is drawn white (or greyscale) so the game can tint it per theme, at 4x and
downsampled for clean anti-aliased edges. Run from the repo root:  python Tools/make_art.py
"""
import math
import os
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join("Assets", "Resources", "Art")
S = 4  # supersampling


def canvas(px):
    return Image.new("RGBA", (px * S, px * S), (0, 0, 0, 0))


def save(img, name, px):
    img = img.resize((px, px), Image.LANCZOS)
    os.makedirs(OUT, exist_ok=True)
    img.save(os.path.join(OUT, name + ".png"))


def rrect(d, box, r, fill=None, outline=None, width=0):
    d.rounded_rectangle([v * S for v in box], radius=r * S, fill=fill, outline=outline, width=width * S)


WHITE = (255, 255, 255, 255)

# ---------------------------------------------------------------- board sprites (256 px = 1 unit)

def board_sprites():
    px = 256
    # floor tile: flat rounded square
    img = canvas(px); d = ImageDraw.Draw(img)
    rrect(d, (0, 0, px - 1, px - 1), 44, fill=WHITE)
    save(img, "tile", px)

    # piece: rounded block with a darker lip at the bottom and a soft top highlight
    img = canvas(px); d = ImageDraw.Draw(img)
    rrect(d, (0, 0, px - 1, px - 1), 48, fill=(196, 196, 196, 255))       # lip (tints darker)
    rrect(d, (0, 0, px - 1, px - 1 - 22), 48, fill=WHITE)                 # face
    hl = canvas(px); hd = ImageDraw.Draw(hl)
    rrect(hd, (26, 18, px - 27, 70), 26, fill=(255, 255, 255, 60))
    img = Image.alpha_composite(img, hl)
    save(img, "piece", px)

    # target: outline with a faint fill
    img = canvas(px); d = ImageDraw.Draw(img)
    rrect(d, (0, 0, px - 1, px - 1), 48, fill=(255, 255, 255, 70))
    rrect(d, (0, 0, px - 1, px - 1), 48, outline=WHITE, width=20)
    save(img, "target", px)

    # dot (stop pads, sparks)
    img = canvas(px); d = ImageDraw.Draw(img)
    d.ellipse([0, 0, px * S - 1, px * S - 1], fill=WHITE)
    save(img, "dot", px)

    # ring (bursts)
    img = canvas(px); d = ImageDraw.Draw(img)
    rrect(d, (6, 6, px - 7, px - 7), 50, outline=WHITE, width=14)
    save(img, "ring", px)

    # colour-blind glyphs, one per piece colour
    g = 256
    shapes = {
        "glyph0": lambda d: d.ellipse([70 * S, 70 * S, 186 * S, 186 * S], fill=WHITE),
        "glyph1": lambda d: d.polygon([(128 * S, 62 * S), (196 * S, 182 * S), (60 * S, 182 * S)], fill=WHITE),
        "glyph2": lambda d: d.rounded_rectangle([72 * S, 72 * S, 184 * S, 184 * S], radius=14 * S, fill=WHITE),
        "glyph3": lambda d: d.polygon([(128 * S, 58 * S), (198 * S, 128 * S), (128 * S, 198 * S), (58 * S, 128 * S)], fill=WHITE),
    }
    for name, fn in shapes.items():
        img = canvas(g); fn(ImageDraw.Draw(img)); save(img, name, g)


# ---------------------------------------------------------------- UI shapes

def ui_shapes():
    # 9-slice rounded rect: 128 px, radius 48 (border 56 set on import)
    px = 128
    img = canvas(px); d = ImageDraw.Draw(img)
    rrect(d, (0, 0, px - 1, px - 1), 48, fill=WHITE)
    save(img, "round", px)
    img = canvas(px); d = ImageDraw.Draw(img)
    rrect(d, (2, 2, px - 3, px - 3), 46, outline=WHITE, width=6)
    save(img, "round_outline", px)
    # soft shadow: blurred rounded rect
    big = Image.new("L", (px * S, px * S), 0); bd = ImageDraw.Draw(big)
    bd.rounded_rectangle([20 * S, 20 * S, (px - 21) * S, (px - 21) * S], radius=40 * S, fill=255)
    big = big.filter(ImageFilter.GaussianBlur(12 * S))
    sh = Image.new("RGBA", big.size, (0, 0, 0, 0)); sh.putalpha(big)
    sh = Image.merge("RGBA", (Image.new("L", big.size, 0),) * 3 + (big,))
    save(sh, "shadow", px)
    # circle
    px = 256
    img = canvas(px); d = ImageDraw.Draw(img)
    d.ellipse([0, 0, px * S - 1, px * S - 1], fill=WHITE)
    save(img, "circle", px)


# ---------------------------------------------------------------- icons (white, 128 px, drawn on a 512 grid)

W = 50  # stroke width on the 512 grid


class Pen:
    """Draws on a 512x512 design grid scaled by S."""

    def __init__(self):
        self.img = Image.new("RGBA", (512 * S, 512 * S), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.img)

    def p(self, pts):
        return [(x * S, y * S) for x, y in pts]

    def stroke(self, pts, w=W):
        self.d.line(self.p(pts), fill=WHITE, width=w * S, joint="curve")
        for x, y in (pts[0], pts[-1]):
            self.dot(x, y, w / 2)

    def dot(self, x, y, r):
        self.d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=WHITE)

    def arc(self, cx, cy, r, a0, a1, w=W, caps=True):
        self.d.arc([(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S], a0, a1, fill=WHITE, width=w * S)
        if caps:
            for a in (a0, a1):
                t = math.radians(a)
                self.dot(cx + (r - w / 2) * math.cos(t), cy + (r - w / 2) * math.sin(t), w / 2)

    def poly(self, pts):
        self.d.polygon(self.p(pts), fill=WHITE)

    def rrect(self, box, r, fill=True, w=W):
        if fill:
            self.d.rounded_rectangle([v * S for v in box], radius=r * S, fill=WHITE)
        else:
            self.d.rounded_rectangle([v * S for v in box], radius=r * S, outline=WHITE, width=w * S)

    def erase_circle(self, x, y, r):
        mask = Image.new("L", self.img.size, 0)
        ImageDraw.Draw(mask).ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=255)
        a = self.img.getchannel("A")
        a = Image.composite(Image.new("L", a.size, 0), a, mask)
        self.img.putalpha(a)

    def save(self, name):
        img = self.img.resize((128, 128), Image.LANCZOS)
        img.save(os.path.join(OUT, "icon_" + name + ".png"))


def arrowhead(pen, tip, direction_deg, size=95):
    t = math.radians(direction_deg)
    bx, by = tip[0] - size * math.cos(t), tip[1] - size * math.sin(t)
    px, py = -math.sin(t), math.cos(t)
    pen.poly([tip, (bx + px * size * 0.75, by + py * size * 0.75), (bx - px * size * 0.75, by - py * size * 0.75)])


def icons():
    os.makedirs(OUT, exist_ok=True)

    p = Pen(); p.stroke([(320, 110), (176, 256), (320, 402)]); p.save("back")

    p = Pen(); p.poly([(170, 96), (170, 416), (420, 256)]); p.save("play")

    # restart: open circle with arrow
    p = Pen(); p.arc(256, 266, 160, -50, 230, caps=False)
    p.dot(256 + 135 * math.cos(math.radians(230)), 266 + 135 * math.sin(math.radians(230)), W / 2)
    ex, ey = 256 + 135 * math.cos(math.radians(-50)), 266 + 135 * math.sin(math.radians(-50))
    tx, ty = math.sin(math.radians(-50)), -math.cos(math.radians(-50))  # tangent, heading into the gap
    arrowhead(p, (ex + 80 * tx, ey + 80 * ty), math.degrees(math.atan2(ty, tx)), 125)
    p.save("restart")

    # undo: hook arrow
    p = Pen()
    p.arc(286, 290, 136, -90, 90, caps=False)
    p.stroke([(286, 179), (190, 179)])
    p.stroke([(286, 401), (170, 401)])
    arrowhead(p, (100, 179), 180, 110)
    p.save("undo")

    # hint: light bulb
    p = Pen()
    p.arc(256, 200, 130, 140, 400, caps=False)
    p.stroke([(197, 300), (210, 352)], w=44)
    p.stroke([(315, 300), (302, 352)], w=44)
    p.stroke([(200, 362), (312, 362)], w=44)
    p.stroke([(220, 430), (292, 430)], w=44)
    p.save("hint")

    # gear
    p = Pen()
    for k in range(8):
        a = math.radians(k * 45)
        cx, cy = 256 + 150 * math.cos(a), 256 + 150 * math.sin(a)
        ux, uy = math.cos(a), math.sin(a); vx, vy = -uy, ux
        hw, hl = 46, 60
        p.poly([(cx + vx * hw - ux * hl, cy + vy * hw - uy * hl), (cx - vx * hw - ux * hl, cy - vy * hw - uy * hl),
                (cx - vx * hw * 0.8 + ux * hl, cy - vy * hw * 0.8 + uy * hl), (cx + vx * hw * 0.8 + ux * hl, cy + vy * hw * 0.8 + uy * hl)])
    p.dot(256, 256, 160)
    p.erase_circle(256, 256, 66)
    p.save("settings")

    # share: three nodes
    p = Pen()
    p.stroke([(352, 136), (160, 256), (352, 376)], w=40)
    for x, y in ((352, 126), (156, 256), (352, 386)): p.dot(x, y, 70)
    p.save("share")

    # themes: 2x2 swatches
    p = Pen()
    for x, y in ((96, 96), (272, 96), (96, 272), (272, 272)): p.rrect((x, y, x + 144, y + 144), 36)
    p.save("themes")

    # calendar
    p = Pen()
    p.rrect((86, 116, 426, 436), 56, fill=False, w=44)
    p.rrect((86, 116, 426, 200), 30)
    p.stroke([(176, 76), (176, 150)], w=44); p.stroke([(336, 76), (336, 150)], w=44)
    for x in (180, 256, 332):
        for y in (272, 360): p.dot(x, y, 24)
    p.save("calendar")

    # star
    def star_pts(cx, cy, r1, r2):
        pts = []
        for k in range(10):
            a = math.radians(-90 + k * 36)
            r = r1 if k % 2 == 0 else r2
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
        return pts
    p = Pen(); p.poly(star_pts(256, 270, 230, 100)); p.save("star")

    # lock
    p = Pen(); p.rrect((110, 226, 402, 450), 46); p.arc(256, 210, 100, 180, 360, w=48, caps=False)
    p.stroke([(156 + 24, 210), (156 + 24, 240)], w=48); p.stroke([(356 - 24, 210), (356 - 24, 240)], w=48)
    p.erase_circle(256, 320, 34); p.save("lock")

    # check
    p = Pen(); p.stroke([(110, 270), (212, 370), (404, 160)], w=60); p.save("check")

    # close
    p = Pen(); p.stroke([(140, 140), (372, 372)], w=56); p.stroke([(372, 140), (140, 372)], w=56); p.save("close")

    # sound
    def speaker(p):
        p.poly([(80, 200), (170, 200), (280, 100), (280, 412), (170, 312), (80, 312)])
    p = Pen(); speaker(p); p.arc(290, 256, 90, -50, 50, w=40); p.arc(290, 256, 170, -50, 50, w=40); p.save("sound")
    p = Pen(); speaker(p); p.stroke([(340, 196), (450, 316)], w=44); p.stroke([(450, 196), (340, 316)], w=44); p.save("sound_off")

    # vibration: phone with wiggles
    p = Pen(); p.rrect((176, 86, 336, 426), 40, fill=False, w=40)
    p.stroke([(110, 180), (80, 220), (110, 260), (80, 300), (110, 340)], w=30)
    p.stroke([(402, 180), (432, 220), (402, 260), (432, 300), (402, 340)], w=30)
    p.save("vibration")

    # shapes (colour-blind assist): circle + triangle
    p = Pen(); p.dot(176, 300, 110); p.poly([(340, 90), (460, 300), (220, 300)]); p.save("shapes")

    # info / privacy: shield
    p = Pen(); p.poly([(256, 70), (420, 130), (410, 290), (256, 446), (102, 290), (92, 130)]); p.save("privacy")

    # no ads: a video screen with a slash through it
    p = Pen(); p.rrect((70, 120, 442, 392), 56, fill=False, w=40); p.poly([(220, 190), (330, 256), (220, 322)])
    mask = Image.new("L", p.img.size, 0)
    ImageDraw.Draw(mask).line([(60 * S, 60 * S), (452 * S, 452 * S)], fill=255, width=104 * S)
    p.img.putalpha(Image.composite(Image.new("L", mask.size, 0), p.img.getchannel("A"), mask))
    p.stroke([(84, 84), (428, 428)], w=40); p.save("noads")


# ---------------------------------------------------------------- app icon

def app_icon():
    px = 1024
    bg_top, bg_bot = (255, 214, 170), (255, 150, 130)
    grad = Image.new("RGBA", (px, px))
    gd = ImageDraw.Draw(grad)
    for y in range(px):
        k = y / (px - 1)
        c = tuple(int(bg_top[i] * (1 - k) + bg_bot[i] * k) for i in range(3)) + (255,)
        gd.line([(0, y), (px, y)], fill=c)

    def draw_board(img, scale, ox, oy):
        d = ImageDraw.Draw(img)
        cell = 200 * scale; gap = 22 * scale; r = 44 * scale
        floor = (255, 247, 238, 255)
        x0 = ox - (3 * cell + 2 * gap) / 2; y0 = oy - (3 * cell + 2 * gap) / 2
        def box(cx, cy, inset=0):
            x = x0 + cx * (cell + gap) + inset; y = y0 + cy * (cell + gap) + inset
            return [x, y, x + cell - 2 * inset, y + cell - 2 * inset]
        for cy in range(3):
            for cx in range(3):
                d.rounded_rectangle(box(cx, cy), radius=r, fill=floor)
        coral, teal, indigo = (242, 107, 96, 255), (42, 178, 160, 255), (84, 110, 224, 255)
        # target outline (coral) at right; coral block sliding in with a streak
        d.rounded_rectangle(box(2, 0, 10 * scale), radius=r, outline=coral, width=int(22 * scale))
        bx = box(1, 0)
        streak = [x0 + 0.15 * cell, bx[1] + cell * 0.3, bx[0] + cell * 0.2, bx[3] - cell * 0.3]
        d.rounded_rectangle(streak, radius=cell * 0.2, fill=(242, 107, 96, 110))
        def block(b, col):
            dark = tuple(int(v * 0.78) for v in col[:3]) + (255,)
            d.rounded_rectangle(b, radius=r, fill=dark)
            d.rounded_rectangle([b[0], b[1], b[2], b[3] - 22 * scale], radius=r, fill=col)
        block(bx, coral)
        block(box(0, 2), teal)
        block(box(2, 2), indigo)
        d.rounded_rectangle(box(1, 1, 10 * scale), radius=r, outline=teal, width=int(22 * scale))

    icon = grad.copy()
    big = Image.new("RGBA", (px * 2, px * 2), (0, 0, 0, 0))
    draw_board(big, 2 * 1.08, px, px)
    icon = Image.alpha_composite(icon, big.resize((px, px), Image.LANCZOS))
    os.makedirs(os.path.join("Assets", "Art"), exist_ok=True)
    icon.save(os.path.join("Assets", "Art", "app_icon.png"))
    icon.resize((512, 512), Image.LANCZOS).save(os.path.join("Store", "icon_512.png"))

    # adaptive icon layers (432 px, content inside the 66% safe zone)
    grad.resize((432, 432), Image.LANCZOS).save(os.path.join("Assets", "Art", "app_icon_bg.png"))
    fg = Image.new("RGBA", (432 * 4, 432 * 4), (0, 0, 0, 0))
    draw_board(fg, 0.5 * 432 * 4 / 644, 432 * 2, 432 * 2)  # board = 50% of the layer: inside the 66% safe circle
    fg.resize((432, 432), Image.LANCZOS).save(os.path.join("Assets", "Art", "app_icon_fg.png"))


if __name__ == "__main__":
    os.makedirs("Store", exist_ok=True)
    board_sprites()
    ui_shapes()
    icons()
    app_icon()
    print("done")
