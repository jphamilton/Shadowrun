# Furniture graphics

USA formats for drawing furniture and walls. Confirmed against `rom/Shadowrun (USA).sfc` and `$81:A117` / `$81:903E`. Skip the display kernel: tile stacks (`$81:8E57`), tilemap dest words, VRAM weave, and BG scroll are not runtime state.

## Object types

The drawing object type indexes the word table at `$8A:C36A`. `$81:903E` and `$81:84DE` both use that table. There are **548** types. Definitions lie back to back from `$8A:883E` and end at the table. The table ends at `$8A:C7B2`.

| Offset | Field |
| --- | --- |
| 0 | Part count |
| 1 | Hotspot word, unflipped |
| 3 | Hotspot word, flipped |
| 5 | Depth bias word |
| 7 | Collision-box count |
| 8… | Parts, 5 bytes each: graphic word (bit 15 flips), column, row, depth |
| … | Boxes, 6 bytes each: signed start and size on X, Y, Z |

Part column and row are 8×8 tile steps. `$81:84DE` places each box at drawing `(x << 2, y << 2, z << 3)`. A set type bit 13 or 14, or Z bit 7, skips the object’s boxes. An X-flip swaps the X and Y starts and sizes. Walk collision: `docs/behavior.md`.

Morgue drawing **100** uses types 93, 100, 156, 208, 232, 334, 344, 350, 351, 352, 370, 371, 375, 393, 522, 525, and 535. Type **100** has three parts: graphic 414 at columns 8 and 2, and flipped graphic 530 at `(0, 1)`.

## Part graphics

A part’s graphic index reads a 24-bit pointer from `$96:C45E`. The table has **658** entries and ends at `$96:CC14`. Graphics sit in bank-end runs of `$88`, `$8A`, `$8B`, `$8C`, `$8D`, `$95`, and in `$96:8000`–`$96:FDB7`.

| Offset | Field |
| --- | --- |
| 0 | Low nibble rows−1, high nibble columns−1 |
| 1 | Bit 7: one depth byte per row; clear: one depth byte per cell. Bits 0–6: palette attribute |
| 2… | Optional depth byte, then a tile word. Word `0000` is empty |

The tile word is the same occupancy CHR word as the floor: bits 0–13 select one of the 6144 decoded tiles, bit 14 horizontal flip, bit 15 vertical flip. Furniture is **not** a separate `$70000` sheet.

The palette attribute is a row of the 74-row background table at `$8C:F622`. `$81:8CE0` only assigns CGRAM slots; the colours are that ROM row. Morgue furniture uses rows **10, 12, 13, 23, 24, 44**.

The second table at `$8D:F1CC` is the OBJ palette table used by Jake and NPCs. See [actor-graphics.md](actor-graphics.md).

## Room pixels

`$81:903E` places drawing `(x, y, z)` on the same occupancy layer as the floor. Convert that layer tile to room pixels with the floor transpose: screen X follows layer row, screen Y follows layer column. Before the object hotspot:

```
px = 4 * (y - x) + 384
py = 768 - 2 * (x + y) - 8 * z
```

The earlier `+ 640` constant was not the USA morgue window. After the hotspot, each part column step moves **8** pixels in Y and each part row step moves **8** pixels in X. Graphic cells use the same steps.

`$81:9128` stores the combined flip in `$35`: part bit 15 XOR object X-flip. `$81:9146` reverses the **part** row step from the object flip in `$29` only. `$81:93BE` reverses each **graphic** row step when `$35` is set (`SBC #$0100`); otherwise it adds `$0100`. The same `$35` XORs the tile horizontal-flip bit. Column steps always add `2` to the packed cell.

Keep a cell when the tile word is nonzero and the packed position is inside `$2000`…`$7FFF` with bit 7 clear (`$81:91A5`). Drop empty words and clipped cells.

Cell depth `$50` is object depth `$2F` plus part depth plus the graphic cell depth. `$2F` is `((x*4) + (y*4)) >> 1` plus the type depth bias at definition offset 5. The sum is **16** bits and its carry is dropped before the shift, so a piece with a negative X or Y keeps a small depth (`$81:90A5`). `$81:92A5` walks a cell’s stored depths and inserts the new tile where its depth is no longer below the stored depth. `$81:8E57` then weaves up to three stacked tiles; skip that weave. The visible composite paints higher depth first, then lower depth on top. Equal depth keeps the earlier tile in front. Colour 0 shows the tile behind.

Graphic **414** row 0 has cell depth **4**. Graphic **530** cells have depth **0**, and type **100** part depth **4**, so the cap shares depth **4** with that wall row. The wall is drawn first and stays in front. Cap tile **1047** shows through **3764**’s transparent pixels. Graphic **530** is palette row 13, 2×2, depth-per-row, tiles **1044**–**1047**. Type **100** draws it flipped at part row **1**. Row 0 tiles **1044** / **1045** sit on the wall top. Combined flip then steps row 1 left, so **1046** / **1047** stay on that same wall segment. The Mesen morgue frame leaves the next cabinet-top strip black. Those row-1 tiles are present; they are one graphic row to the left of an unflipped row step.

Draw the occupancy floor first, then the first furniture list, then the second. Colour index 0 is transparent. The new-game morgue window stays the 256×224 crop at room pixel `(317, 141)`. Magic Shop drawing 50 uses the same painter.

Only the second list is written with background priority (`$81:A1A6` sets `$65` to `$2000`) and keeps its depth table, so only it can hide objects. A cell of that list holds at most **3** tiles. See Objects and scenery in [behavior.md](../behavior.md).
