# Windows and font

USA game font, window styles, notice slots, talk/status window cells, and dialog portraits. Confirmed against `rom/Shadowrun (USA).sfc` and bank `$80` / `$81` / `$95` assembly. Skip VRAM maps, CGRAM DMA, OAM, and HDMA.

This note is the extraction contract. Runtime C# loads decoded `assets/`, not packed ROM streams. Observable rules: `docs/behavior.md`. Text decode: [huffman-text.md](huffman-text.md). Talk records: [conversation-trees.md](conversation-trees.md). Status sheet: [status-and-magic.md](status-and-magic.md). Committed layout: [extracted-assets.md](extracted-assets.md).

## Font

| Item | USA address | PC |
| --- | --- | --- |
| Glyphs | `$95:F2D0` | `0xAF2D0` |
| Widths | `$81:ABC8` | `0xABC8` |
| Menu / speech palettes | `$95:F140` | `0xAF140` |

`$95:F2D0` holds **142** one-bit 8×8 glyphs, eight row bytes each, bit 7 on the left. Codes `0x00`–`0x8D`. Glyph `A` is `0E 11 11 1F 11 11 00 00`. Glyph `a` is `00 0E 01 0F 11 0F 00 00`. Glyph `$1A` is blank. Glyph `$7F` is the menu cursor.

`$81:ABC8` holds **128** width bytes for codes `0x00`–`0x7F`. Space is **6**. `A` and `a` are **6**. `|` is **0**. `$7F` is **6**. Bytes after that table are text-composition masks, not widths.

`$80:FAA7` measures a Huffman line by summing those widths. `$80:FB03` draws a decoded line. `$80:FB61` treats `|` (`$7C`) as a bold toggle: it writes `$1A` in place of `|` and does not print the bar. Bold adds **1** pixel to each following character of that word, and to the blank `$1A` itself (width 0, so the mark advances **1**). The space that ends the word clears bold (`$80:FC1E` `TRB $AE`), so each bold word carries its own mark.

Glyphs are stored right-aligned: the last pixel column of every glyph is bit 0. `$80:FC41` loads the advance (`$81:ABC8` width, plus 1 when bold). `$80:FC64`–`$80:FC70` reads a row and, when bold, ORs in that row `ASL`ed once (one pixel left, 8-bit, so bit 7 drops). `$80:FCB4`–`$80:FCC9` moves the row to the high byte and shifts it left `8 - advance` times, so the glyph starts at the pen. `$80:FCD9` then shifts right by the pen's pixel offset in the tile (`$B7`). Result: a glyph's first column is `pen + 8 - advance + (first set bit column)`, not `pen + column`.

`$80:FB03` measures the next word up to a space or the line end. An empty word measures as **5**. `$80:FB97` keeps the word on the line only when its width is **less than** the remaining pixels (`CMP $A8` / `BCC`); an exact fit wraps. A wrap skips one space. `$81:ADD0` computes the remaining pixels as `(columns - 2) * 8` minus the pen's position in the window.

`$81:AAE8` uploads 24 BGR555 words from `$95:F140`. Palette **0** (menu / status) is colours 0–3: `00A0`, `7D4A`, `7FFF`, `1800`. Palette **1** (speech, window attribute `$0400`) is colours 4–7: `00A0`, `1CFA`, `7FFF`, `0005`. Palette **2** (message, window attribute `$0800`) is colours 8–11: `00A0`, `1665`, `7FFF`, `0080`.

## Window style

`$81:AAE8` uploads `$0170` bytes (**23** tiles) from `$95:F160` to the start of the window character area, so they are tiles **0**–**22**. They are ordinary interleaved 2bpp 8×8 tiles: each row is a plane 0 byte followed by a plane 1 byte. Tile **0** is empty. Tile **1** is the top-left corner, tile **2** the horizontal edge, tile **3** the vertical edge, tile **8** the solid fill. The edge is a three-pixel rule: colour 1, colour 2, colour 1, one pixel in from the outside, on colour 3. Tile 1's rows are `33333333 31111111 31222222 31211111 31213333` and then `31213333` to the end.

`$81:AC8B` draws corner tile 1, horizontal tile 2, vertical tile 3, and mirrors the right and bottom edges (`$4000` / `$8000` / both). Window attribute `$08` is ORed into each map word. `$0400` selects the red speech palette. `$0800` selects the green message palette. `0` selects the blue menu palette.

`$81:AA58` loads style **0** from the pointer pairs at `$80:FFB0`: tile stream `$81:FFEB` and colours `$84:FF5E`. The stream unpacks to **80** bytes and goes to tile **`$17`** onward (`$50B8`), after the 23 tiles above, so it is **not** the frame `$81:AC8B` draws. Its six colour bytes (`D6 00 10 42 00 00`) go to CGRAM colour `$0D`, outside the menu and speech rows.

The style's cell map is the third part of that entry: `$84:FF64`, right after the colours, unpacked by `$81:A96E` to `$7E:23A0` with `$2017` added to each word. It is **1856** bytes, **32** × **29** cells. Tile `$17` is empty, `$18` the corner, `$19` the horizontal edge, `$1A` the vertical edge, `$1B` solid. All are colour 3 with a one-pixel line of colour 2 on the inner side. The edges are rows **0** and **27** and columns **0** and **31**. Row **28** is solid. Colours are palette **3**: `00D6` red, `4210` grey, `0000` black.

## Health bar

`$81:AEDB` writes the bar over that map in the same palette, rows `$7E:2406`, `$7E:2446`, `$7E:2486` (cell rows 1–3). It uses tiles **4**–**21** of `$95:F160`:

| Tile | Use |
| --- | --- |
| **4** / **7** | end cap: edge / middle. Flipped on the right, column **30** |
| **5** | edge of a whole cell |
| **6** | edge of the half cell |
| **8**–**16** | middle of a whole cell, empty to full |
| **17**–**21** | middle of the half cell, empty to full |

The bottom row is the top row flipped. `$81:AFE2` holds **31** words. Entries **0**–**19** are tiles `8 8 9 9 10 10 10 11 11 12 12 13 13 13 14 14 14 15 15 16`; entries **20**–**30** are `17 17 18 18 19 19 19 20 20 21 21`.

The window is opaque. `$81:AAE8` adds the subscreen (`$2130` = `$02`), but the subscreen mask `$01DC` is only ever cleared (`$81:B020`).

## Window open

`$80:F92D` opens a window from left, top, columns, rows, and attribute. Left is clamped to `1` … `$1F - columns`. Top is clamped to `1` … `$1B - rows`. The frame is two cells. Text starts one cell in from the frame. `$80:FA08` closes a window. `$80:FA5C` sets the text start pixel and can shorten the text width. `$80:FA76` places the next print at a cell column and row inside the window.

## Notices

`$80:FE8B` takes left, top, columns, rows, palette, text number, and frames. It opens a window, prints the `$80:D980` line, and stores the frame count in one of **four** slots at `$7E:0232` / `$023A`. A free slot (`$FFFF`) is used first. Otherwise the slot with the fewest frames left is closed and reused. `$80:FEDE` decrements each live slot and closes it at **0**. Native `$A6` (`$80:FF43`) closes every live slot immediately.

Built-in windows confirmed in bank `$80`:

| Notice | Cells | Palette | Text | Frames |
| --- | --- | --- | --- | --- |
| Too far away | `(2,2)` `12×3` | 0 | 0 | 60 |
| Not enough spell points | `(11,20)` `19×3` | 0 | 1 | 60 |
| Karma gain | `(10,2)` `9×3` or `10×3` | 0 | 4 | 120 |
| Cortex bomb | `(8,2)` `17×4` | 0 | 4 | 180 |
| No spell selected | `(2,23)` `15×3` | 0 | pointer `$74B7` | blocking |
| Not armed | `(2,23)` `18×3` | 0 | pointer `$757C` | blocking |
| Do not attack (`$80:87A0`, harmless-attack count 4) | `(6,6)` `20×4` | 0 | pointer `$74F8` (`Jake, do not attack those who mean you no harm.`) | blocking |

The new-game morgue opening notice is text **59**, `Brain burnt. They say some gang geeked him.`, in a speech window at `(2,2)` size `21×4`. Script **632** later opens `(2,2)` `27×3` text **89** and `(10,6)` `20×3` text **90**.

## Talk

`$80:92EF` opens the text window at `(1,1)` size `30×13` palette **0**, then `$80:FA5C` with start pixel `$54` and width delta `$FFF8`. The menu window is `(1,14)` size `30×13` palette **0**. Both open before the greeting. The start pixel `$54` (`$7E:2100`) is relative to the window interior (`$81:AD76`), so each line runs from screen pixel **100** for **140** pixels. The width word (`$7E:2120`) is stored but never read. Jake’s portrait dialog is `$4B`, or `$4C` when `$7E:3C17` is set (`$80:93A9`). The partner portrait comes from the talk record. Bit 7 of the record flag mirrors the partner (`$80:905E`).

Each portrait is one 64×64 sprite. `$80:905E` puts the partner at sprite `(26,26)`, in the text window left of the text. `$80:9022` puts Jake at `(166,131)`, in the menu window on the right. A sprite appears one line below its Y value, so the picture tops are window lines **27** and **132**.

## Lists

`$80:A654` draws a choice list at interior column `$02`, row `$04`, with `$06` visible rows. The cursor glyph `$7F` sits one column left (`$80:A586`). The list moves by whole pages of `$06` rows. When rows remain below, glyph `$1F` is printed at interior column `columns − 3`, row `rows − 3`; when rows are above, glyph `$1E` is printed at column `columns − 3`, row **0** (`$80:A5A4`).

The talk menu (`$80:918D`) is at column **2**, row **4**, **3** rows. Ask about (`$80:91EE`) opens its own window over the menu at `(6,15)` size `14×11`, column **1**, row **0**, **9** rows. Confirming erases the cursor of the list that was used (`$80:A78C`).

## Action list

`$80:996E` / `$80:9AB8` open a window at `(12,3)` size `11 × (rows+2)` palette **0**. Rows include Exit.

## Status

`$80:EA53` asks for the sheet at `(2,2)` size `30×26` palette **0**; `$80:F92D` clamps it to `(1,1)`. Rows and columns below are inside its frame. `$80:E47D` draws the runner portrait at sprite `(26,26)` (`$80:E463`) from dialog `$80:96D1`, or `$4C` when Jake’s alternate portrait is set. Jake’s table entry is dialog **75** (`$4B`). `$80:EAAB` prints attribute labels at column **1** and values at column **`$0A`**. Health and magic counts sit at column **`$0C`**, rows **`$0B`** and **`$0C`**. Karma is row **`$10`**, money **`$12`**, spell **`$14`**, weapon **`$15`**, armour **`$16`**. Attribute rows from `$80:ECD8` are `$0E`, `$0D`, `$0C`, `$0B` for Charisma, Strength, Magic, Body as the loop walks X from 6 down to 0.

The status menu is `(21,3)` size `8×9`. `$80:ECE8` lists Exit, Items, Magic, Weapon, Armor, Skills, Cyber.

## Portraits

A portrait record is **33** bytes: a 24-bit Golomb-LZ stream pointer and **15** BGR555 colours. `$80:9EF0` unpacks the stream to **2048** bytes: **64** 4bpp tiles, an 8×8 tile grid, **64×64** pixels. The tiles use SNES 4bpp order (plane 0/1 byte pairs, then plane 2/3), because `$80:8FF5` sends the buffer to VRAM unchanged. They do not use the occupancy linear-planar layout. `$80:8F20` spreads those tiles for VRAM; the unpacked buffer is already linear tile order.

Dialog **78** portrait record is `$89:C62A`, stream `$89:9EC1`; its row 32, columns 24–39 decode to `6,7,7,7,6,8,9,8,5,5,5,6,7,7,5,4`. Dialog `$4B` is `$89:C68D`, stream `$88:A587`. Dialog `$4C` is `$89:C66C`, stream `$88:9F61`.
