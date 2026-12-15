# NPC character sheets

Villager sprites for Chill Coast, generated from the **Tiny Coast Pack / Tiny Adventure Pack "Character v2"**
idle and walk sheets (Char1–Char6). Every sheet keeps the pack's format — 4 rows (Down, Left, Up, Right)
of 4 frames at 16x16 — so `SpriteImportSetup` slices them exactly like the originals and
`DirectionalSpriteAnimator` plays them with the same clip builder.

All colours come from the pack palette `Assets/Art/TinyCoastPack/Palette/rosyandblue.png`.
The recolours and the small pixel edits (nón lá, bandana, goggles, glasses, beard, apron, vest, backpack,
headband, hair flower, child body, elderly stoop) are applied by a deterministic generator:
`gen_npcs.py` (kept in the working scratchpad; re-run it to regenerate every sheet after tweaking).

| Sheet        | Base  | Edits                              |
|--------------|-------|------------------------------------|
| BaSau        | Char2 | grey hair, purple áo bà ba, stoop  |
| BeTi         | Char3 | child body, yellow shirt           |
| AnhTeo       | Char1 | nón lá, orange fishing vest        |
| ChiLan       | Char4 | pink shirt, flower in hair         |
| ChuHaiLua    | Char5 | golden nón lá, white apron         |
| OngNamMuc    | Char5 | red bandana, cyan goggles, wetsuit |
| CoMai        | Char2 | glasses, white coat                |
| LaoDa        | Char1 | white beard, grey hair, stoop      |
| OngCaDen     | Char5 | white beard, raincoat, backpack    |
| CauSong      | Char3 | red headband, sailor blue          |

`Bubble_dots.png` is a 12x8 "…" speech bubble shown above an NPC standing near the player.

Credit: base art © Tiny Coast Pack (Tiny Adventure Pack characters). Edits made for Chill Coast.
