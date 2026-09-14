#!/usr/bin/env python3
"""Draws a home for each Chill Coast villager in the Tiny Coast 'rosy 42' palette, matching the
fish shack already in the project. Each house also gets a _lit variant with glowing windows for
night. Output: Assets/Game/Art/Houses/*.png + a contact sheet preview."""
from PIL import Image, ImageDraw
import os, json

OUT = "/Users/iic4.0/Downloads/GProject/ChillCoast/Assets/Game/Art/Houses"
PREVIEW = "/private/tmp/claude-501/-Users-iic4-0-Downloads-GProject-ChillCoast/68d8ce5e-37c2-4a9f-a511-0978b7032d2b/scratchpad/houses_preview.png"
os.makedirs(OUT, exist_ok=True)

P = {
    "K": "#21181b", "k": "#291d2b", "q": "#3d2936",            # outlines / deep shadow
    "w": "#8f4d57", "W": "#bd6a62", "v": "#52333f",            # plaster walls (shack's own)
    "O": "#cf752b", "o": "#ab5130", "r": "#7d3833",            # thatch / wood
    "Y": "#f0b541", "y": "#ffee83", "S": "#ffae70", "s": "#ffc2a1",
    "T": "#2f5753", "B": "#4fa4b8", "b": "#124e89", "c": "#2ce8f5",
    "L": "#63ab3f", "l": "#c8d45d", "G": "#3b7d4f",
    "R": "#e64539", "d": "#ad2f45", "p": "#ff5277",
    "g": "#a3a7c2", "h": "#686f99", "N": "#2b2b45", "n": "#3a3f5e",
    "W2": "#dfe0e8", "F": "#f5ffe8",
    "m": "#4b1d52", "u": "#692464", "e": "#9c2a70",
}
def rgba(h):
    return (int(h[1:3], 16), int(h[3:5], 16), int(h[5:7], 16), 255)
C = {k: rgba(v) for k, v in P.items()}
CLEAR = (0, 0, 0, 0)

meta = {}

class Canvas:
    def __init__(self, w, h):
        self.im = Image.new("RGBA", (w, h), CLEAR)
        self.w, self.h = w, h
        self.door_px = (w // 2, h - 1)   # bottom-centre of the doorway, in pixels
    def px(self, x, y, c):
        if 0 <= x < self.w and 0 <= y < self.h and c is not None:
            self.im.putpixel((x, y), C[c] if isinstance(c, str) else c)
    def rect(self, x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.px(x, y, c)
    def outline(self, x0, y0, x1, y1, c):
        for x in range(x0, x1 + 1):
            self.px(x, y0, c); self.px(x, y1, c)
        for y in range(y0, y1 + 1):
            self.px(x0, y, c); self.px(x1, y, c)
    def get(self, x, y):
        return self.im.getpixel((x, y)) if 0 <= x < self.w and 0 <= y < self.h else CLEAR

# ---------------------------------------------------------------- building blocks

def walls(cv, x0, y0, x1, y1, base="w", light="W", shade="v", planks=False):
    """Outlined wall block, lit from the upper left like every sprite in the pack."""
    cv.outline(x0, y0, x1, y1, "K")
    cv.rect(x0 + 1, y0 + 1, x1 - 1, y1 - 1, base)
    cv.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 1, light)          # top highlight
    cv.rect(x0 + 1, y1 - 1, x1 - 1, y1 - 1, shade)          # ground shade
    cv.rect(x1 - 1, y0 + 2, x1 - 1, y1 - 2, shade)          # right shade
    if planks:
        for x in range(x0 + 3, x1 - 1, 4):
            for y in range(y0 + 2, y1 - 1):
                cv.px(x, y, shade)

def thatch_roof(cv, x0, y0, x1, y1, light="O", dark="o", eaves=2):
    """Trapezoid thatch: wide at the eaves, narrowing to a ridge, with straw stipple."""
    rows = y1 - y0
    for i in range(rows + 1):
        y = y0 + i
        inset = int(round((rows - i) * 0.55))
        a, b = x0 + inset, x1 - inset
        cv.rect(a, y, b, y, light if i % 3 else dark)
        cv.px(a, y, "K"); cv.px(b, y, "K")
        for x in range(a + 2, b - 1, 3):                     # straw texture
            cv.px(x + (i % 2), y, dark)
    cv.rect(x0, y1, x1, y1, "K")                             # eave line
    for x in range(x0 - eaves, x1 + eaves + 1):              # overhang
        cv.px(x, y1, "K"); cv.px(x, y1 - 1, dark)

def tile_roof(cv, x0, y0, x1, y1, light="B", dark="b"):
    """Stepped tile roof — a crisper silhouette than thatch, for the tidier houses."""
    rows = y1 - y0
    for i in range(rows + 1):
        y = y0 + i
        inset = int(round((rows - i) * 0.6))
        a, b = x0 + inset, x1 - inset
        cv.rect(a, y, b, y, light if i % 2 == 0 else dark)
        cv.px(a, y, "K"); cv.px(b, y, "K")
    cv.rect(x0 - 1, y1, x1 + 1, y1, "K")

def door(cv, x, y1, w=6, h=9, frame="r", panel="k", knob="Y"):
    cv.door_px = (x, y1)
    x0, x1 = x - w // 2, x - w // 2 + w - 1
    y0 = y1 - h
    cv.outline(x0, y0, x1, y1, "K")
    cv.rect(x0 + 1, y0 + 1, x1 - 1, y1, panel)
    cv.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 1, frame)
    cv.px(x1 - 1, y1 - h // 2, knob)
    return (x0, y0, x1, y1)

def window(cv, x, y, w=5, h=5, glass="T", lit=False):
    cv.outline(x, y, x + w - 1, y + h - 1, "K")
    cv.rect(x + 1, y + 1, x + w - 2, y + h - 2, "y" if lit else glass)
    if lit:
        cv.rect(x + 1, y + 1, x + w - 2, y + 1, "s")
    else:
        cv.rect(x + 1, y + 1, x + w - 2, y + 1, "B")
    mid = x + w // 2
    for yy in range(y + 1, y + h - 1):
        cv.px(mid, yy, "r")
    return (x, y, x + w - 1, y + h - 1)

def barrel(cv, x, y):
    cv.outline(x, y - 5, x + 4, y, "K")
    cv.rect(x + 1, y - 4, x + 3, y - 1, "o")
    cv.rect(x + 1, y - 3, x + 3, y - 3, "Y")
    cv.rect(x + 1, y - 1, x + 3, y - 1, "r")

def crate(cv, x, y, c="O"):
    cv.outline(x, y - 4, x + 4, y, "K")
    cv.rect(x + 1, y - 3, x + 3, y - 1, c)
    cv.rect(x + 1, y - 2, x + 3, y - 2, "r")

def flowerbox(cv, x, y, w=8, flower="p"):
    cv.outline(x, y - 3, x + w, y, "K")
    cv.rect(x + 1, y - 2, x + w - 1, y - 1, "r")
    for i in range(1, w, 3):
        cv.px(x + i, y - 4, "L")
        cv.px(x + i, y - 5, flower)

def net(cv, x0, y0, x1, y1, c="l"):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            if (x + y) % 2 == 0:
                cv.px(x, y, c)
    cv.rect(x0, y0, x1, y0, "r")

def lantern(cv, x, y, lit=False):
    cv.px(x, y - 4, "K")
    cv.outline(x - 1, y - 3, x + 1, y, "K")
    cv.px(x, y - 2, "y" if lit else "T")
    cv.px(x, y - 1, "y" if lit else "T")

def chimney(cv, x, y0, y1, smoke=False):
    cv.outline(x, y0, x + 3, y1, "K")
    cv.rect(x + 1, y0 + 1, x + 2, y1, "w")
    cv.rect(x + 1, y0 + 1, x + 2, y0 + 1, "g")
    if smoke:
        for i, (dx, dy) in enumerate([(1, -3), (2, -5), (1, -7)]):
            cv.px(x + dx, y0 + dy, "g")

def sign(cv, x, y, c="O"):
    cv.px(x + 1, y, "r"); cv.px(x + 1, y - 1, "r")
    cv.outline(x - 2, y - 6, x + 4, y - 2, "K")
    cv.rect(x - 1, y - 5, x + 3, y - 3, c)
    cv.rect(x - 1, y - 4, x + 2, y - 4, "r")

def rocks(cv, x, y, n=3, c="h"):
    for i in range(n):
        cx = x + i * 5
        cv.outline(cx, y - 3, cx + 4, y, "K")
        cv.rect(cx + 1, y - 2, cx + 3, y, c)
        cv.px(cx + 1, y - 2, "g")

# ---------------------------------------------------------------- the houses

def cosy_house(lit, roof=("O", "o"), wall=("w", "W", "v"), flowers=True, smoke=True):
    """Bà Sáu / Chị Lan style: thatch, flower boxes, a chimney with smoke."""
    cv = Canvas(48, 48)
    walls(cv, 9, 26, 38, 43, wall[0], wall[1], wall[2])
    chimney(cv, 30, 18, 26, smoke=smoke)
    thatch_roof(cv, 7, 14, 40, 26, roof[0], roof[1])
    window(cv, 12, 30, lit=lit)
    window(cv, 31, 30, lit=lit)
    door(cv, 24, 43)
    if flowers:
        flowerbox(cv, 10, 43, 7, "p")
        flowerbox(cv, 32, 43, 7, "y")
    lantern(cv, 20, 32, lit)
    return cv

def stilt_hut(lit):
    """Anh Tèo: a plank hut on stilts with nets drying on the wall."""
    cv = Canvas(48, 48)
    for x in (13, 21, 29, 36):                               # stilts
        cv.rect(x, 38, x + 1, 45, "r")
        cv.px(x, 38, "K"); cv.px(x + 1, 45, "K")
    walls(cv, 9, 24, 39, 38, "o", "O", "r", planks=True)
    thatch_roof(cv, 7, 13, 41, 24, "O", "o")
    window(cv, 12, 27, lit=lit)
    door(cv, 26, 38, 6, 10)
    net(cv, 31, 26, 37, 34)
    barrel(cv, 41, 45)
    lantern(cv, 19, 28, lit)
    cv.rect(20, 38, 32, 38, "r")                             # little deck
    cv.rect(20, 39, 32, 39, "K")
    return cv

def kid_house(lit):
    """Bé Tí: a small bright house with a kite on the roof and a toy crate."""
    cv = Canvas(48, 48)
    walls(cv, 14, 29, 35, 43, "W", "s", "w")
    tile_roof(cv, 11, 19, 38, 29, "B", "b")
    window(cv, 17, 32, lit=lit)
    door(cv, 28, 43, 6, 9, frame="Y")
    # kite on a string
    cv.rect(38, 12, 38, 20, "l")
    for dy, wdt in ((0, 1), (1, 2), (2, 3), (3, 2), (4, 1)):
        cv.rect(36 + 2 - wdt, 9 + dy, 36 + 2 + wdt, 9 + dy, "R")
    cv.outline(35, 8, 41, 14, "K")
    crate(cv, 9, 43, "l")
    return cv

def farm_house(lit):
    """Chú Hai Lúa: straw roof, a fence and a vegetable patch."""
    cv = Canvas(48, 48)
    walls(cv, 11, 27, 36, 41, "w", "W", "v")
    thatch_roof(cv, 8, 15, 39, 27, "Y", "O")
    window(cv, 14, 30, lit=lit)
    window(cv, 29, 30, lit=lit)
    door(cv, 23, 41)
    for x in range(4, 46, 5):                                 # fence
        cv.rect(x, 43, x, 47, "r"); cv.px(x, 43, "K")
    cv.rect(4, 44, 45, 44, "o")
    for x in range(6, 44, 6):                                 # cabbages
        cv.px(x, 46, "G"); cv.px(x + 1, 46, "L"); cv.px(x, 45, "L")
    return cv

def diver_hut(lit):
    """Ông Năm Mực: driftwood hut with a harpoon, a barrel and hanging squid."""
    cv = Canvas(48, 48)
    walls(cv, 10, 26, 37, 42, "T", "B", "b", planks=True)
    thatch_roof(cv, 8, 15, 39, 26, "o", "r")
    window(cv, 13, 29, lit=lit)
    door(cv, 27, 42, 6, 10)
    cv.rect(41, 22, 41, 44, "g")                              # harpoon shaft
    cv.px(41, 21, "K"); cv.px(40, 22, "W2"); cv.px(42, 22, "W2")
    barrel(cv, 4, 44)
    for i, x in enumerate((16, 20)):                          # squid drying
        cv.rect(x, 27, x, 30, "u")
        cv.px(x - 1, 31, "e"); cv.px(x + 1, 31, "e")
    lantern(cv, 34, 30, lit)
    return cv

def study_hut(lit):
    """Cô Mai: tidy blue-roofed hut with a desk, papers and a potted coral."""
    cv = Canvas(48, 48)
    walls(cv, 11, 27, 37, 42, "g", "W2", "h")
    tile_roof(cv, 8, 17, 40, 27, "B", "b")
    window(cv, 14, 30, w=6, h=6, lit=lit)
    window(cv, 29, 30, w=6, h=6, lit=lit)
    door(cv, 23, 42, 6, 9, frame="b")
    # desk with papers outside
    cv.outline(38, 38, 46, 41, "K")
    cv.rect(39, 39, 45, 40, "o")
    cv.rect(40, 37, 43, 37, "F"); cv.px(41, 36, "F")
    # potted coral
    cv.outline(4, 40, 9, 44, "K")
    cv.rect(5, 41, 8, 43, "r")
    cv.px(6, 39, "p"); cv.px(7, 38, "p"); cv.px(5, 38, "R")
    return cv

def rock_hut(lit):
    """Lão Đá: a hermit's shelter cut into the black rock, its doorway propped with driftwood."""
    cv = Canvas(48, 48)
    # rock mass, stepped and lit from the upper left
    for x0, x1, y in [(4, 44, 41), (6, 42, 35), (9, 39, 29), (13, 35, 23), (18, 30, 19)]:
        cv.rect(x0, y, x1, 43, "n")
        cv.outline(x0, y, x1, 43, "K")
    for x0, x1, y in [(6, 42, 35), (9, 39, 29), (13, 35, 23), (18, 30, 19)]:
        cv.rect(x0 + 1, y + 1, x1 - 1, y + 1, "h")          # sunlit ledge
    cv.rect(5, 42, 43, 43, "N")
    for x, y in [(12, 38), (20, 32), (28, 26), (34, 37), (16, 25)]:
        cv.px(x, y, "g"); cv.px(x + 1, y + 1, "h")

    # doorway: a lit opening with a driftwood frame, so it reads as a home
    cv.rect(19, 31, 29, 43, "K")
    cv.rect(20, 32, 28, 43, "q")
    cv.rect(21, 33, 27, 43, "y" if lit else "k")
    if lit:
        cv.rect(21, 33, 27, 34, "s")
    cv.rect(18, 30, 30, 30, "r")                             # lintel
    cv.rect(18, 31, 18, 43, "r"); cv.rect(30, 31, 30, 43, "r")
    cv.outline(18, 30, 30, 43, "K")
    cv.door_px = (24, 43)

    window(cv, 9, 33, lit=lit)
    lantern(cv, 34, 36, True)                                # always burning
    crate(cv, 34, 43, "o")
    rocks(cv, 1, 46, 2)
    rocks(cv, 38, 46, 2)
    return cv

def lighthouse(lit):
    """Ông Cả Đèn: a striped tower with a lamp room — the tallest thing on the islands."""
    cv = Canvas(48, 64)
    # tower
    cv.outline(17, 20, 30, 56, "K")
    for y in range(21, 56):
        band = ((y - 21) // 5) % 2 == 0
        cv.rect(18, y, 29, y, "F" if band else "R")
        cv.px(29, y, "g" if band else "d")
    # base house
    walls(cv, 8, 46, 39, 58, "w", "W", "v")
    thatch_roof(cv, 6, 39, 41, 46, "o", "r")
    window(cv, 11, 49, lit=lit)
    door(cv, 24, 58, 6, 9)
    # gallery + lamp room
    cv.rect(14, 18, 33, 19, "K")
    cv.rect(15, 19, 32, 19, "g")
    cv.outline(18, 9, 29, 18, "K")
    cv.rect(19, 10, 28, 17, "y" if lit else "T")
    if lit:
        cv.rect(19, 10, 28, 11, "F")
        for x in range(2, 18):                                # beams
            cv.px(x, 13 + (x % 2), "y")
        for x in range(30, 46):
            cv.px(x, 13 + (x % 2), "y")
    cv.rect(17, 7, 30, 8, "K")
    cv.rect(18, 8, 29, 8, "d")
    cv.px(23, 5, "K"); cv.px(24, 5, "K"); cv.rect(23, 6, 24, 6, "Y")
    barrel(cv, 42, 60)
    return cv

def sail_tent(lit):
    """Cậu Sóng: a sail rigged into an A-frame beside his upturned rowboat — he never settles."""
    cv = Canvas(48, 48)

    # A-frame tent: two poles crossed at the ridge, canvas stretched between them
    ridge_x, ridge_y, base_y = 20, 13, 43
    for i in range(base_y - ridge_y + 1):
        y = ridge_y + i
        half = int(i * 0.62)
        a, b = ridge_x - half, ridge_x + half
        cv.rect(a, y, b, y, "F" if (i // 3) % 2 == 0 else "W2")
        cv.px(a, y, "K"); cv.px(b, y, "K")
        if i % 6 == 3:                                        # seam
            cv.rect(a + 1, y, b - 1, y, "g")
    cv.rect(ridge_x - 14, base_y + 1, ridge_x + 14, base_y + 1, "K")
    # crossed poles above the ridge
    cv.px(ridge_x - 2, ridge_y - 2, "r"); cv.px(ridge_x - 1, ridge_y - 1, "r")
    cv.px(ridge_x + 2, ridge_y - 2, "r"); cv.px(ridge_x + 1, ridge_y - 1, "r")
    # dark opening, warm inside at night
    for i in range(11):
        y = base_y - i
        half = int((base_y - y) * 0.0) + max(0, 5 - i // 2)
        cv.rect(ridge_x - half, y, ridge_x + half, y, "y" if lit else "k")
    cv.outline(ridge_x - 6, base_y - 11, ridge_x + 6, base_y, "K")
    cv.door_px = (ridge_x, base_y)

    # upturned rowboat to the right, keel up
    cv.outline(30, 34, 45, 41, "K")
    cv.rect(31, 35, 44, 40, "o")
    cv.rect(31, 35, 44, 36, "O")
    for x in range(33, 44, 4):
        cv.px(x, 38, "r"); cv.px(x + 1, 39, "r")
    cv.rect(30, 33, 45, 33, "r")                              # keel
    cv.px(29, 37, "K"); cv.px(46, 37, "K")

    # campfire in front, alive at night
    cv.px(37, 45, "r"); cv.px(39, 45, "r"); cv.px(38, 46, "r")
    if lit:
        cv.px(38, 43, "Y"); cv.px(38, 44, "R"); cv.px(37, 44, "S"); cv.px(39, 44, "S")
    lantern(cv, 8, 40, lit)
    cv.px(8, 41, "K")
    return cv

def buyer_house(lit):
    """Ông Bảy Râu: he minds the shop all day, so his own place is a cottage with fish drying."""
    cv = Canvas(48, 48)
    walls(cv, 10, 27, 37, 42, "w", "W", "v")
    chimney(cv, 29, 19, 27, smoke=True)
    thatch_roof(cv, 8, 16, 39, 27, "O", "o")
    window(cv, 13, 30, lit=lit)
    door(cv, 27, 42, 6, 9)
    # drying rack: two posts and a line of split fish
    cv.rect(3, 34, 3, 44, "r"); cv.px(3, 33, "K")
    cv.rect(8, 34, 8, 44, "r"); cv.px(8, 33, "K")
    cv.rect(3, 34, 8, 34, "r")
    for x in (4, 6):
        cv.rect(x, 35, x, 38, "S")
        cv.px(x, 39, "s")
    barrel(cv, 41, 45)
    lantern(cv, 22, 31, lit)
    return cv

def board_house(lit):
    """Cô Tư: a neat house with a spare notice board leaning by the door."""
    cv = Canvas(48, 48)
    walls(cv, 11, 27, 36, 42, "W", "s", "w")
    tile_roof(cv, 8, 17, 39, 27, "L", "G")
    window(cv, 14, 30, w=6, h=6, lit=lit)
    window(cv, 28, 30, w=6, h=6, lit=lit)
    door(cv, 23, 42, 6, 9, frame="G")
    # spare notice board propped against the wall
    cv.outline(38, 30, 46, 38, "K")
    cv.rect(39, 31, 45, 37, "o")
    for y in range(32, 37, 2):
        cv.rect(40, y, 44, y, "F")
    cv.rect(41, 39, 41, 44, "r"); cv.px(41, 45, "K")
    flowerbox(cv, 12, 42, 7, "y")
    lantern(cv, 34, 31, lit)
    return cv

HOUSES = {
    "house_bayrau":   buyer_house,
    "house_cotu":     board_house,
    "house_basau":    lambda lit: cosy_house(lit, roof=("O", "o"), wall=("w", "W", "v")),
    "house_chilan":   lambda lit: cosy_house(lit, roof=("L", "G"), wall=("W", "s", "w"), flowers=True, smoke=False),
    "house_anhteo":   stilt_hut,
    "house_beti":     kid_house,
    "house_haillua":  farm_house,
    "house_nammuc":   diver_hut,
    "house_comai":    study_hut,
    "house_laoda":    rock_hut,
    "house_cadien":   lighthouse,
    "house_causong":  sail_tent,
}

for name, fn in HOUSES.items():
    for suffix, lit in (("", False), ("_lit", True)):
        cv = fn(lit)
        cv.im.save(f"{OUT}/{name}{suffix}.png")
        dx, dy = cv.door_px
        meta[name + suffix] = {
            "size": cv.im.size,
            # Door anchor as an offset in tiles from the sprite centre, ready for the installer.
            "door": [round((dx + 0.5 - cv.w / 2) / 16, 4), round((cv.h - dy - 0.5 - cv.h / 2) / 16, 4)],
        }

json.dump(meta, open(f"{OUT}/houses.json", "w"), indent=1)

# contact sheet, day row over night row
scale = 3
cols = len(HOUSES)
cw, ch = 48 * scale + 8, 64 * scale + 24
sheet = Image.new("RGB", (cw * cols, ch * 2), (44, 62, 80))
d = ImageDraw.Draw(sheet)
for i, name in enumerate(HOUSES):
    for row, suffix in enumerate(("", "_lit")):
        im = Image.open(f"{OUT}/{name}{suffix}.png")
        im = im.resize((im.width * scale, im.height * scale), Image.NEAREST)
        x = i * cw + 4
        y = row * ch + (ch - 16 - im.height)
        sheet.paste(im, (x, y), im)
        d.text((x + 2, row * ch + 4), name.replace("house_", "") + suffix, fill=(235, 235, 235))
sheet.save(PREVIEW)
print(f"{len(meta)} sprites -> {OUT}")
