# Actor graphics

USA formats for kind action lists, object pictures, OBJ character halves, and OBJ palettes. Confirmed against `rom/Shadowrun (USA).sfc` and the named bank `$80` / `$81` routines. Runtime C# loads decoded `assets/`, not these ROM tables.

Skip the display kernel: OAM packing, VRAM slot chains, CGRAM palette slots, and NMI DMA queues are not runtime state.

## Action lists

`$8C:ED8A` is **275** action-list pointers, immediately before the kind table at `$8C:EFB0`. `$80:A912` reads list `kind`, then action `n`, and loads that record. Kind **274** points at the table itself and has no records. The other lists and their **673** records fill `$8C:8000` up to the table.

A list length is `(firstRecord - list) / 2`. Each list word is a record address in bank `$8C`.

| Offset | Size | Field |
| --- | --- | --- |
| 0 | 1 | Speed. `$80:ABCD` adds it to the action timer. |
| 1 | 1 | Frame count XOR `$80`. Bits 0–6 are the frame count. ROM bit 7 set loops. After the XOR, bit 7 set is a one-shot: `$80:ABBC` plays the cycle once, then raises animation-end. |
| 2 | 1 | OBJ palette row. |
| 3 | 4 | Signed box X0, X1, Y0, Y1. |
| 7 | 1 | Unsigned height. |
| 8 | 8 | Direction offsets from `record + 8`. Offset **0** means that facing has no frames. |
| … | 2×frames | Picture words for that facing, in frame order. |

Kind **11** list `$8C:88C6` has **9** actions. Idle action **0** is `$8C:88D8`: speed **0**, count byte `$01` (1 frame, one-shot), palette **2**, box `-2, 4, -2, 4`, height **24**, direction offsets `08`…`16`. Walk action **2** is `$8C:88F8`: speed `$11`, count byte `$84` (4 frames, loops), same palette and box. Idle boxes: [actors-and-kinds.md](actors-and-kinds.md).

## Pictures

A frame word names a picture. `$80:AC5D` uses bank `$9C` when bit 15 is set, otherwise `$9B`. The address is `word | $8000`. `$80:AC7E` reads the record; `$80:ACFA` stores the layout pointer after the tile pairs.

| Offset | Field |
| --- | --- |
| 0 | Tile-pair count `n` |
| 1 | `n` pairs of tile words |
| then | Layout: width, height, rows in the high nibble and columns in the low nibble, then one cell byte per cell |

Cells are stored **columns first**. `$80:B726` walks a column of rows, then the next column. Bit 5 marks an empty cell and consumes no tile pair. Bits 6 and 7 are the horizontal and vertical flips. The non-empty cells match `n` on all **2329** pictures named by the action frames.

When bits 0–2 of the first cell are nonzero, `$80:ACFA` also reads the signed byte before the picture. That byte is a draw-order depth offset (`$0FFC`), added when `$80:AF89` sorts objects. The port does not apply it.

Jake idle facing **0** is picture `$1E3B` at `$9B:9E3B`: **2** tiles, layout **16×46**, **2** rows by **1** column, cells `00 00`. Facing **2** is `$1E57`: the same tiles with cells `$40` (horizontal flip).

## OBJ characters

Each tile word names a **64**-byte half: bank `$8E + (word & $3F)`, address `word & $FFC0`. `$80:AD03` queues both halves of a pair. A pair is one **16×16** part: first half top row of two SNES 4bpp 8×8 tiles, second half bottom row. The character banks are `$8E`–`$95`. `$8E:8000` is empty.

OBJ characters use SNES 4bpp order (plane 0/1 bytes, then plane 2/3), not the occupancy linear-planar layout.

## OBJ palettes

`$8D:F1CC` is **78** rows of **16** BGR555 colours and ends at `$8D:FB8C`. `$81:A8E1` DMAs **30** bytes from `row * 32` to CGRAM colour **1** of the sprite palette (`$81 + 16 * slot`). Colour index **0** is transparent and is not stored, so colour index *i* is entry *i* − 1 of the row and the last entry is unused. The last row’s unused entry overlaps the crosshair picture at `$8D:FB8A`. The action record’s palette byte selects the row. Jake idle and walk use row **2**. Background palettes stay at `$8C:F622`; see [furniture-graphics.md](furniture-graphics.md).

## Projection

`$80:B1DB` reads the layout width and height, doubles each, and places the picture from the object’s fine XYZ. In room pixels:

```
footX = (coarseY - coarseX) + 384
footY = 768 - (coarseX + coarseY) / 2 - coarseZ
left  = footX - (width  * 2 >> 2)
top   = footY - (height * 2 >> 2)
```

The tile grid sits at that top-left. Layout width and height are the anchor box and can be taller than `rows * 16`.

Observable drawing rules: `docs/behavior.md`.
