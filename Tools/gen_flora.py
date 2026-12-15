#!/usr/bin/env python3
"""Draws the ground cover TinyCoastPack does not have.

The pack's Misc/Grass.png turned out to be a flat 16x16 swatch of #c8d45d — a colour chip,
not a plant — so scattering it across an island puts down solid khaki squares. This grows
proper tufts instead, plus beach flowers and the odd shell, all mixed from the pack's own
rosyandblue ramp so they sit next to its palms and bushes without arguing.

    Assets/Game/Art/Flora/flora.png    row 0 grass, row 1 flowers, row 2 beach litter

Deterministic: the same SEED always draws the same plants.

Run from the repo root:  python3 Tools/gen_flora.py
"""
import math
import os
import random
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets/Game/Art/Flora")

CELL = 16
COLS = 4
SEED = 20260915

# rosyandblue, the ramp the rest of the pack is painted from.
DARK = (0x14, 0x18, 0x2e)
GRASS = [(0x3b, 0x7d, 0x4f), (0x63, 0xab, 0x3f), (0xc8, 0xd4, 0x5d)]      # shade, body, tip
DRY = [(0x2f, 0x57, 0x53), (0x7d, 0x38, 0x33), (0xcf, 0x75, 0x2b)]        # a sun-bleached tuft
BLOOMS = [(0xff, 0x52, 0x77), (0xff, 0xee, 0x83), (0xf5, 0xff, 0xe8), (0xff, 0xc2, 0xa1)]
SHELL = [(0xdf, 0xe0, 0xe8), (0xff, 0xae, 0x70), (0xa3, 0xa7, 0xc2)]
WOOD = [(0x8f, 0x4d, 0x57), (0xbd, 0x6a, 0x62)]


def blade(px, x0, base, height, lean, ramp, tip=None):
    """One curved blade of grass, drawn from the ground up and kept unbroken as it leans."""
    x = float(x0)
    last = int(round(x))
    for i in range(height):
        y = base - i
        xi = int(round(x))
        if not (0 <= y < CELL and 0 <= xi < CELL):
            break
        # Darkest at the root, body in the middle, highlight on the last pixel.
        colour = ramp[0] if i < 2 else ramp[1]
        if i == height - 1:
            colour = tip or ramp[2]
        # A lean of more than a pixel per step would leave the blade in pieces.
        step = 1 if xi >= last else -1
        for fill in range(last, xi + step, step):
            if 0 <= fill < CELL:
                px[fill, y] = (ramp[1] if fill != xi else colour) + (255,)
        px[xi, y] = colour + (255,)
        last = xi
        x += lean / height


def tuft(rng, ramp, blades, height, bloom=None):
    art = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    px = art.load()
    base = 12
    for _ in range(blades):
        x0 = rng.randint(4, 11)
        h = rng.randint(height - 2, height + 1)
        lean = rng.choice([-3.0, -1.5, 0.0, 1.5, 3.0])
        tip = None
        if bloom and rng.random() < 0.5:
            tip = bloom
        blade(px, x0, base, h, lean, ramp, tip)
    # A shadow line so the tuft reads as standing on the ground rather than floating.
    for x in range(5, 11):
        if px[x, base][3] == 0 and rng.random() < 0.6:
            px[x, base] = ramp[0] + (255,)
    return art


def scallop(rng):
    """A little fan shell, ribs and all."""
    art = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    px = art.load()
    body, rib = SHELL[0], SHELL[1]
    cx, cy, r = 8, 10, 4
    for y in range(cy - r, cy + 1):
        for x in range(cx - r, cx + r + 1):
            dx, dy = x - cx, (y - cy) / 1.0
            if dx * dx + dy * dy <= r * r:
                px[x, y] = (rib if (x - cx) % 2 == 0 else body) + (255,)
    for x in range(cx - r, cx + r + 1):
        if px[x, cy][3]:
            px[x, cy + 1] = DARK + (255,)
    return art


def stamp(rows, palette):
    """Turns a small block of string art into a 16x16 sprite, bottom-aligned in the cell."""
    art = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    px = art.load()
    top = CELL - 2 - len(rows)
    for r, line in enumerate(rows):
        for c, key in enumerate(line):
            if key != "." and key in palette:
                px[c, top + r] = palette[key] + (255,)
    return art


def snail(rng):
    """A conch on its side. Hand-placed: a circle formula this small only ever draws a spiky ball."""
    return stamp([
        "....ooooo....",
        "...opppppo...",
        "..opplllppo..",
        ".oplloooollpo",
        ".opllodddollp",
        ".opllodollllp",
        "..opllooollp.",
        "...opppplpo..",
        "....ooooooo..",
    ], {"o": DARK, "p": SHELL[1], "l": SHELL[0], "d": SHELL[2]})


def driftwood(rng):
    art = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    px = art.load()
    y = 9
    for x in range(2, 14):
        px[x, y] = WOOD[1] + (255,)
        px[x, y + 1] = WOOD[0] + (255,)
    for x in (4, 8, 11):
        px[x, y] = WOOD[0] + (255,)
    px[3, y - 1] = WOOD[1] + (255,)
    px[12, y - 1] = WOOD[1] + (255,)
    return art


def pebbles(rng):
    """Three water-worn stones, lit from above."""
    return stamp([
        "..lll....ll..",
        ".lllddd.lldd.",
        ".llddd.llddd.",
        ".oddd...oddd.",
        "...lll.......",
        "...lddd......",
        "...oddo......",
    ], {"o": DARK, "l": SHELL[0], "d": SHELL[2]})


def build():
    rng = random.Random(SEED)
    os.makedirs(OUT, exist_ok=True)
    rows = [
        [tuft(rng, GRASS, 7, 6), tuft(rng, GRASS, 5, 5), tuft(rng, GRASS, 9, 7), tuft(rng, DRY, 6, 5)],
        [tuft(rng, GRASS, 6, 6, BLOOMS[0]), tuft(rng, GRASS, 6, 6, BLOOMS[1]),
         tuft(rng, GRASS, 5, 5, BLOOMS[2]), tuft(rng, GRASS, 6, 7, BLOOMS[3])],
        [scallop(rng), snail(rng), driftwood(rng), pebbles(rng)],
    ]
    sheet = Image.new("RGBA", (CELL * COLS, CELL * len(rows)), (0, 0, 0, 0))
    for r, row in enumerate(rows):
        for c, art in enumerate(row):
            sheet.alpha_composite(art, (c * CELL, r * CELL))
    sheet.save(os.path.join(OUT, "flora.png"))
    print("  flora.png  4 grass tufts, 4 flowering tufts, 4 pieces of beach litter")


if __name__ == "__main__":
    print("Generating ground cover into Assets/Game/Art/Flora/")
    build()
    print("Done.")
