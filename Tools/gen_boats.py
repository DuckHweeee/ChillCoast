#!/usr/bin/env python3
"""Composites the TinyCoastPack hulls, sails and deck fittings into one sheet per boat tier.

The pack ships the hull, the sails and the little brass fittings as separate art and says
nothing about which belong together. This picks a look for each of the four tiers in the
upgrade catalog and bakes it, so BoatController only ever swaps a sprite:

    Assets/Game/Art/Boat/boat_tier<N>.png   3 columns (side, bow-up, bow-down) x 2 bob frames

Every cell is 64x128. The 64x64 hull sits in the middle band so the sprite's centre still
lands on the hull's centre — the pivot stays Center and the boat keeps its old footprint —
and the 64px of headroom above is where the mast goes.

Run from the repo root:  python3 Tools/gen_boats.py
"""
import json
import os
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PACK = os.path.join(ROOT, "Assets/Art/TinyCoastPack/Boat")
OUT = os.path.join(ROOT, "Assets/Game/Art/Boat")

CELL_W, CELL_H = 64, 128
HULL_Y = 32                 # where the 64x64 hull cell starts inside the tall cell
DECK_SIDE = HULL_Y + 30     # the deck's midline, side view — where a mast is stepped
FIT_SIDE = HULL_Y + 37      # where a deck fitting's feet sit, side view
DECK_BOW = HULL_Y + 44      # the deck's midline, bow view
FIT_BOW = HULL_Y + 48

# Hull colourways in boat_base_64x64: each is a (side column, bow column) pair.
HULLS = {
    "wood":  (0, 1),        # warm brown deck, white trim
    "slate": (2, 3),        # dark slate, green trim
    "navy":  (6, 7),        # navy, cyan trim
    "royal": (4, 5),        # purple, red trim
}
# Sail colour columns in boat_sails_32x64.
SAILS = {"red": 0, "teal": 1, "white": 2, "green": 3}
# Each sail row, described by where its mast and its foot sit inside the 32x64 cell.
RIGGING = {
    "main_left":  dict(row=0, mast=27.5, foot=63),   # mast to starboard, sail flying left
    "main_right": dict(row=1, mast=3.5,  foot=63),   # mast to port, sail flying right
    "edge_on":    dict(row=2, mast=15.5, foot=63),   # the same sail seen down the deck
    "furled":     dict(row=3, mast=15.5, foot=53),   # mast with the sail stowed
}
# Fitting rows in boat_upgrades_16x16; the column picks the material.
FITTINGS = {"anchor": 0, "crate": 1, "hatch": 2, "winch": 3, "rail": 4}
FIT_CENTRE = 7.5            # the fittings are all drawn around x=7.5 of their 16px cell

# One entry per level of UpgradeCatalog.boats.
#   deck  — (fitting, material column, x on the hull) for the side view
#   masts — (rigging, x on the hull) for the side view; the bow view always steps one amidships
TIERS = [
    dict(name="Be tre", hull="wood", sail=None,
         deck=[("hatch", 0, 32)], masts=[]),
    dict(name="Xuong go", hull="slate", sail=None,
         deck=[("rail", 0, 14), ("crate", 2, 32), ("hatch", 0, 48)], masts=[]),
    dict(name="Thuyen buom", hull="navy", sail="white",
         deck=[("winch", 2, 9)], masts=[("main_right", 22)]),
    dict(name="Tau vien duong", hull="royal", sail="red",
         deck=[("anchor", 1, 8)], masts=[("furled", 12), ("main_right", 30)]),
]


def load(name):
    return Image.open(os.path.join(PACK, name)).convert("RGBA")


def cell(im, w, h, row, col):
    return im.crop((col * w, row * h, (col + 1) * w, (row + 1) * h))


def paste_fitting(art, fits, kind, material, x, foot):
    art.alpha_composite(cell(fits, 16, 16, FITTINGS[kind], material),
                        (int(round(x - FIT_CENTRE)), foot - 16))


def paste_mast(art, sails, colour, rig, x, foot):
    spec = RIGGING[rig]
    art.alpha_composite(cell(sails, 32, 64, spec["row"], SAILS[colour]),
                        (int(round(x - spec["mast"])), foot - spec["foot"]))


def compose_side(hulls, sails, fits, tier, col, frame):
    art = Image.new("RGBA", (CELL_W, CELL_H), (0, 0, 0, 0))
    art.alpha_composite(cell(hulls, 64, 64, frame, col), (0, HULL_Y))
    for kind, material, x in tier["deck"]:
        paste_fitting(art, fits, kind, material, x, FIT_SIDE)
    for rig, x in tier["masts"]:
        paste_mast(art, sails, tier["sail"], rig, x, DECK_SIDE)
    return art


def compose_bow(hulls, sails, fits, tier, col, frame, flip):
    art = Image.new("RGBA", (CELL_W, CELL_H), (0, 0, 0, 0))
    hull = cell(hulls, 64, 64, frame, col)
    if flip:
        hull = hull.transpose(Image.FLIP_TOP_BOTTOM)
    art.alpha_composite(hull, (0, HULL_Y))

    # The bow view is one hull wide, so at most two fittings queue down the centre line.
    for i, (kind, material, _) in enumerate(tier["deck"][:2]):
        paste_fitting(art, fits, kind, material, 32, FIT_BOW - i * 13)
    if tier["sail"]:
        paste_mast(art, sails, tier["sail"], "edge_on", 32, DECK_BOW)
    return art


def build():
    hulls, sails, fits = (load("boat_base_64x64.png"),
                          load("boat_sails_32x64.png"),
                          load("boat_upgrades_16x16.png"))
    os.makedirs(OUT, exist_ok=True)
    manifest = []

    for level, tier in enumerate(TIERS):
        side_col, bow_col = HULLS[tier["hull"]]
        sheet = Image.new("RGBA", (CELL_W * 3, CELL_H * 2), (0, 0, 0, 0))
        for frame in (0, 1):
            views = (compose_side(hulls, sails, fits, tier, side_col, frame),
                     compose_bow(hulls, sails, fits, tier, bow_col, frame, flip=False),
                     compose_bow(hulls, sails, fits, tier, bow_col, frame, flip=True))
            for col, art in enumerate(views):
                sheet.alpha_composite(art, (col * CELL_W, frame * CELL_H))

        sheet.save(os.path.join(OUT, f"boat_tier{level}.png"))
        manifest.append(dict(level=level, name=tier["name"], sprite=f"boat_tier{level}.png",
                             hull=tier["hull"], sail=tier["sail"],
                             masts=len(tier["masts"]), fittings=len(tier["deck"])))
        print(f"  boat_tier{level}.png  {tier['name']:<16} hull={tier['hull']:<6} "
              f"sail={tier['sail']}  masts={len(tier['masts'])}")

    with open(os.path.join(OUT, "boats.json"), "w") as f:
        json.dump(dict(cell=[CELL_W, CELL_H], hullTop=HULL_Y,
                       columns=["side", "bowUp", "bowDown"], tiers=manifest), f, indent=2)


if __name__ == "__main__":
    print("Generating boat tiers into Assets/Game/Art/Boat/")
    build()
    print("Done.")
