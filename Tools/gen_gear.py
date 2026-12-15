#!/usr/bin/env python3
"""Collects one 16x16 icon per upgrade tier into a single sheet.

TinyCoastPack draws three rods, twelve baits and a tray of brass boat fittings, but nothing
maps them onto our four-tier catalog. This picks the icon for each tier and lays them out as

    Assets/Game/Art/Gear/gear_icons.png    row 0 rods, row 1 baits, row 2 boats; column = level

Every cell is lifted straight from the pack except the level-0 rod: the catalog starts the
player on a bamboo pole and the pack has no green rod, so the plainest one is palette-swapped
into bamboo using colours from the pack's own rosyandblue ramp.

Run from the repo root:  python3 Tools/gen_gear.py
"""
import os
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PACK = os.path.join(ROOT, "Assets/Art/TinyCoastPack")
OUT = os.path.join(ROOT, "Assets/Game/Art/Gear")

# (sheet, cell size, row, col) per level. The comment is the catalog's display name.
RODS = [
    ("bamboo",                      None),          # Cần tre — palette-swapped below
    ("Other/fishing_rod_16x16.png", (0, 0)),        # Cần sợi thủy tinh: copper reel
    ("Other/fishing_rod_16x16.png", (0, 2)),        # Cần carbon: steel and teal
    ("Other/fishing_rod_16x16.png", (0, 1)),        # Cần huyền thoại: gold reel
]
BAITS = [
    ("Other/baits_16x16.png", (1, 1)),              # Không mồi: a bare hook and float
    ("Other/baits_16x16.png", (0, 0)),              # Giun đất: earthworm
    ("Other/baits_16x16.png", (2, 1)),              # Tôm mồi: a shrimp-red lure
    ("Other/baits_16x16.png", (2, 2)),              # Mồi phát sáng: the glowing green lure
]
BOATS = [
    ("Boat/boat_upgrades_16x16.png", (2, 0)),       # Bè tre: a plank hatch, no ground tackle
    ("Boat/boat_upgrades_16x16.png", (0, 2)),       # Xuồng gỗ: copper anchor
    ("Boat/boat_upgrades_16x16.png", (0, 0)),       # Thuyền buồm: steel anchor
    ("Boat/boat_upgrades_16x16.png", (0, 1)),       # Tàu viễn dương: gold anchor
]

# rosyandblue's rose ramp -> its bamboo ramp.
BAMBOO = {
    (0xbd, 0x6a, 0x62): (0xc8, 0xd4, 0x5d),
    (0x8f, 0x4d, 0x57): (0x63, 0xab, 0x3f),
    (0x52, 0x33, 0x3f): (0x3b, 0x7d, 0x4f),
}

CELL = 16


def cell(path, row, col):
    im = Image.open(os.path.join(PACK, path)).convert("RGBA")
    return im.crop((col * CELL, row * CELL, (col + 1) * CELL, (row + 1) * CELL))


def bamboo_rod():
    rod = cell("Other/fishing_rod_16x16.png", 0, 0)
    out = rod.copy()
    px = out.load()
    for y in range(CELL):
        for x in range(CELL):
            r, g, b, a = px[x, y]
            if a and (r, g, b) in BAMBOO:
                px[x, y] = BAMBOO[(r, g, b)] + (a,)
    return out


def build():
    os.makedirs(OUT, exist_ok=True)
    sheet = Image.new("RGBA", (CELL * 4, CELL * 3), (0, 0, 0, 0))
    for row, family in enumerate((RODS, BAITS, BOATS)):
        for level, (path, rc) in enumerate(family):
            art = bamboo_rod() if rc is None else cell(path, *rc)
            sheet.alpha_composite(art, (level * CELL, row * CELL))
    sheet.save(os.path.join(OUT, "gear_icons.png"))
    print("  gear_icons.png  4 levels x (rod, bait, boat)")


if __name__ == "__main__":
    print("Generating upgrade icons into Assets/Game/Art/Gear/")
    build()
    print("Done.")
