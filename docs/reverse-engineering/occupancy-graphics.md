# Occupancy graphics

USA formats for the isometric floor. Confirmed against `rom/Shadowrun (USA).sfc` and the named bank `$80` / `$81` routines. Runtime C# loads decoded `assets/`, not these ROM tables.

Skip the display kernel: tilemap dest words, VRAM weave (`$81:9AE6` / `$81:9F0D`), CGRAM DMA, and BG scroll are not runtime state.

## Drawing table

`$81:A117` loads drawing `n` from the 165-entry table at `$8B:FA53`. Each entry is a 24-bit pointer. Drawing **50** (Oldtown Magic Shop) is `$8B:F163` (PC `0x5F163`). Drawing **100** (morgue) is `$8B:DEE2`. Drawing **87** (location **31**, the room beyond the morgue door) is `$8B:F8D7` (PC `0x5F8D7`), unpacked size **86**. The table ends where the new-game object pool begins at PC `0x5FC42`. Runtime `assets/` stores every parsed drawing.

Location headers name the drawing in their first byte. Location **79** (`$99:96DA`) is drawing 50. Location **3** (`$99:8432`) is drawing 100.

`$81:A117` unpacks the drawing with `$80:9EEC` into WRAM `$7F:DA14`, stores the backdrop word, then reads the tileset byte.

## Drawing record

Length-prefixed Golomb-LZ (see [golomb-lz.md](golomb-lz.md)). After unpack:

| Offset | Field |
| --- | --- |
| 0 | Backdrop colour, BGR555 word. NMI `$80:991D` writes it as CGRAM colour 0 from `$0D2E`. |
| 2 | Tileset index `0`–`5` |
| 3 | Occupancy shape count |
| 4… | Shape records |
| … | First furniture list: count byte, then 5-byte objects |
| … | Second furniture list: same layout |

Magic Shop drawing 50: backdrop `0000`, tileset **2**, one shape, then 11 + 15 objects. First wall type `$020C` at `(172, 104, 8)`. Furniture graphics wait for Phase 5.

Morgue drawing 100: PC `0x5DEE2`, unpacked size 263, backdrop `0000`, tileset **2**, five shapes, then 14 + 33 objects. Shapes:

- bordered rectangle at grid offset `$0922` (row 18, column byte 34), value 19, size 3×3
- bordered rectangle at grid offset `$071A` (row 14, column byte 26), value 55, size 3×3
- line at `$0920`, value 2, length 2, left step
- line at `$08A2`, value 3, length 0, right step
- line at `$0A9A`, value 4, length 0, right step

Painted drawn cells span columns 9–21 and drawn rows 5–17. Interior value 19 uses tileset block 19, attribute row 13, words `1681` / `1682`. Interior value 55 uses block 55, attribute row 24, words `16E9`–`16F0`.

### Occupancy shapes

`$81:8DE2` clears a `$1000`-byte grid, then paints each shape. The position word’s low bits (`& $3FFE`) are a byte offset into that grid.

Grid geometry:

- Row stride `$80` bytes (64 words)
- 32 paintable cells per row in the left half (offsets `$00`–`$3E`)
- Bit 6 (`$40`) marks the unused right half; `$81:8EDF` skips those cells (`AND #$FFBF`)
- First **8** rows are hidden. `$81:8EDF` starts at drawn offset `$0BBE` of `$7F:CE14`, which is the grid plus `$400`
- 24 drawn rows

A line is 4 bytes: position word, value, length. Bit 14 selects the right diagonal (`+$82`) instead of the left (`+$7E`). A rectangle is 5 bytes: position word, value, width, height. Bit 15 marks a rectangle. Bit 14 draws the rim first (`$81:8D3D`).

Rectangle fill (`$81:8DC0`) paints `width` cells on a left diagonal, then `width-1` cells one row down, and repeats for `height` rows. `$81:8D09` and the height counter decrement through zero, so a stored width or height of `n` paints `n+1` steps. A stored 3×3 rectangle therefore covers a 4-step diamond.

The rim uses values `v+1` … `v+4` on the four edges and corner values `v+7`, `v+5`, `v+6`, `v+8`. Magic Shop: one bordered rectangle at grid offset `$0594`, value `$0A`, size 3×2. Interior cells are `$0A`; rim cells are `$0B`–`$12`.

## Tilesets

`$81:A117` selects tileset `n` from `$8D:F1B2 + 2n` (blocks) and `$8D:F1BE + 2n` (attributes). The six USA tilesets sit back to back from `$8D:D0C2`. Block counts are **104, 80, 80, 80, 128, 24**. Magic Shop tileset 2 has 80 blocks.

Each block is 16 bytes: eight tile words as two columns of four rows. Attributes are a separate one-byte-per-block table at the `$8D:F1BE` pointer. `$81:8EDF` writes those eight words for each painted grid cell. Word `0000` leaves that 8×8 slot empty. Block 0 is empty.

On the occupancy layer each cell is **16×32 pixels** (2×4 of 8×8 tiles). The visible floor cell is **32×16 pixels** after the camera transpose below.

Tileset 2 block `$0A` is the Magic Shop floor: words `167D` / `D67D` repeating, attribute `$42`. Blocks `$0B`–`$12` are the rim; several slots are empty. Tileset 2 block 19 is the morgue main checker; block 55 is the morgue back-room checker.

## Occupancy CHR

`$81:A1E1` fetches a tile word:

- bits 0–1: which of the four tiles in the stream
- bits 2–13: stream key (`& $3FFC`)
- bits 10–13: bank `$82 + ((id & $3C00) >> 10)`
- bit 14: horizontal flip
- bit 15: vertical flip

The pointer table is `$8D:A431`, **1536** streams, banks `$82`–`$87`. Stream `i` is table word `i`. The stored pointer is two bytes before the packed body: `$80:9E01` skips a leading word and always unpacks **128** bytes. Stream 0 of bank `$82` is stored as pointer `$7FFE`; the body starts at `$82:8000`.

This is **not** the length-prefixed drawing format. The unused first word is not the output size (stream 0 body starts `3E 00 …`). It is also **not** the `$70000` object sheet.

After unpack, each tile is 32 bytes, **linear planar**: plane `p` row `y` is byte `p*8 + y`, bit 7 is the left pixel. `$81:9AE6` later weaves that into SNES VRAM order; C# decodes the linear planes directly.

## Palettes

`$80:991D` DMAs 30 bytes from `$8C:F624 + 32*n` to CGRAM, skipping colour 0 of each 16-colour row. Colour 0 of the screen is the drawing backdrop. The table, including the colour-0 words at `$8C:F622`, ends at `$8C:FF62` (74 rows).

`$81:8CE0` maps a tileset attribute byte to a scene palette slot in first-seen order. Magic Shop floor attribute `$42` is a static palette, not one of the cycle entries at `$8B:FDE5` (`$20`, `$21`, `$25`, `$2A`, `$31`, `$3C`). C# colours the floor from ROM row `$42` plus the backdrop; it does not keep CGRAM slots.

Mesen save state **11**, taken in the Magic Shop, holds CGRAM with backdrop `0000` followed by the 15 uploaded words of row `$42`: `0003 0443 0425 10A6 0848 004A 04CA 1508 092E 2D6B 39CE 09F4 31F3 0A3A 31ED`. That is the Magic Shop floor palette.

The second table at `$8D:F1CC` is OBJ and waits for Jake and NPCs. Furniture colours come from the background table.

## Floor pixels

`$81:8EDF` writes each painted cell as a 2×4 block of 8×8 tiles on the occupancy layer, column-major in the tileset record. That layer cell is 16×32.

The game screen does not display that layer rectangle directly. `$81:B020` sets BG1SC to `$70` (32×32 map at VRAM `$7000`). `$81:8A91` fills a screen column from a layer row (source step `+2`) and a screen row from a layer column (source step `+$80`). `$81:8954` uploads the column edge with VMAIN increment 32 and the row edge with increment 1. Screen tile `(sx, sy)` therefore comes from layer tile `(tx = sy, ty = sx)`. Each tile’s 8×8 pixels stay unrotated; swapping the finished image’s pixels would turn the tile art.

Convert each painted drawn-grid cell `(column, row)` to visible room pixels once:

```
px = row * 32
py = column * 16
```

`row` is the drawn row (`0`–`23`), not the hidden-inclusive grid row. Place the eight block tiles as 4×2: screen tile `(tileColumn, tileRow)` takes layer slot tile `(tileRow, tileColumn)`. Colour index 0 is transparent and shows the backdrop. Do not keep tilemap dest words.

The new-game morgue window is the 256×224 crop whose top-left is room pixel `(317, 141)`. That crop matches Mesen `Shadowrun (USA)_000.png` and `_001.png`: the main checker period is 16×8, value 19 uses palette row 13, and value 55 uses palette row 24. `$80:A3F1` camera pixels `(328, 147)` map to that crop by the composed-room offset in [camera.md](camera.md).

Furniture uses the same occupancy CHR and the same camera transpose. Its drawing-space pixel formula is in [furniture-graphics.md](furniture-graphics.md).
