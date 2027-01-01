# Cutscenes

USA scene request and the six in-game cutscene lists. Confirmed against `rom/Shadowrun (USA).sfc` and banks `$80` / `$81`. Runtime C# loads decoded `assets/cutscenes/`.

Observable rules: `docs/behavior.md`. Display-kernel DMA and PPU registers are not runtime state.

## Request

Native `$54` (`$80:CC03`) writes:

| Field | Address | Argument |
| --- | --- | --- |
| Scene | `$1D05` | 0 |
| Argument | `$1D07` | 1 |
| Return location | `$7E:2DE2` | 2 |

`$80:CC1B` takes the request. `$FFFF` means none. `$FFFE` is the Matrix. `$7FFF` reloads the room only. Any other scene plays the cutscene, then `$80:A44C` enters the return location.

Location **395** actor **467** runs script **37**. That script sets dialog **48** and waits timer or Talk. Asking **Volcano** runs script **481**, which ORs actor **467** record bit **0**. Script **37** then raises progress **5** and requests scene **2**, argument **0**, location **243**. Script **311** requests scene **3**, argument **5**, location **395**.

## Scene lists

`$81:CDB5` stores the scene and argument, then reads the USA pointer table at `$81:F44E`. Scene **`$14`** is the ending (script **869**; see [animation-inventory.md](animation-inventory.md)) and is not one of these lists. The in-game table has **6** words and ends where the first list begins:

| Scene | List |
| --- | --- |
| 0 | `$81:F45A` |
| 1 | `$81:F4A2` |
| 2 | `$81:F4FF` |
| 3 | `$81:F547` |
| 4 | `$81:F547` |
| 5 | `$81:F4EA` |

Each list is a byte command stream:

| Command | Bytes after the opcode | Role |
| --- | --- | --- |
| `$00` | 0 | End |
| `$01`, `$06`–`$08` | 0 | No-op |
| `$02` | 4 | Callback pointer |
| `$03` | 8 | Unpacks a Golomb-LZ stream: VRAM word, source offset, source bank, DMA length |
| `$04` | 6 | Palette copy: colour/count word, bank, offset |
| `$05` | 3 | Register word and value byte |

Packed streams use the same Golomb-LZ header as other USA blocks. B or Start ends the scene, except scene **5**, which clears `$01E6` first at `$81:D1AD` (`$81:CEAF` and `$81:CED6` check held pad `$01E6` against `$9000`). After the scene the cartridge plays the return location.

Scenes **3** and **4** share list `$81:F547`.

## Mirrored scenes

Bit `$8000` of the scene word `$1D05` mirrors the scene. `$81:CDF0` tests it after the list has run and calls `$81:CF36`. The list, hold, and end lookups double the scene word, which drops the bit, so `$8000` uses scene **0**'s tables. `$81:CF36` works on the last unpacked stream, still at `$7E:4684`. In all six lists that is the near map (VRAM word `$0000`). It swaps column `c` with column `31 - c` in **30** rows, toggles the horizontal flip bit `$4000` of every word, and copies `$0780` bytes back to VRAM word `$0000`. The far map is not changed. The motion routines of scenes **1** and **2** also negate their per-line scroll when the bit is set (`$81:D006`, `$81:D01B`, `$81:D126`, `$81:D139`).

## Playback

`$81:CDB5` clears VRAM (`$81:EDE3`), sets the cutscene BG layout (`$81:EBAA`), then runs the list with `$81:EBD7`. Command `$03` unpacks to WRAM and copies `DMA length` bytes to the VRAM word. Command `$04` copies `count` colours from ROM into CGRAM. The colour/count word stores the count in the low byte and the CGRAM start in the high byte (`$81:ECB3`). Runtime stores the unpacked stream bytes and the extracted palette words.

The observable picture is the two 4bpp background layers on a **256×224** view:

| Layer | Map VRAM word | Tile VRAM word |
| --- | --- | --- |
| Far | `$0400` | `$2000` |
| Near | `$0000` | `$4000` |

Sprites use the tiles at `$6000` and colours from **128**. `$81:D4A5` adds two offset and attribute pairs at `$81:D4E6` (`$0000`/`$3000`, `$27F0`/`$3280`) to the scene's position word at `$81:D3D0` and writes two **64×64** sprites. A mirrored scene puts X at `$C0 - X`, negates the offsets' low byte as a word, and sets the flip bit `$4000`. The picture window is the HDMA table named by `$81:D3E8`: `$D3F4` for scene **0**, `$D40A` for **1**, **2**, and **5**, `$D420` for **3** and **4**. Each entry is a line count, left column, and right column. Scenes **0**–**4** in motion: **Cutscenes** in `docs/behavior.md`. Scene **5**: **Credits** there. A Mesen recording of both directions matched the traced speed, distance, bump, sprite, and brightness words, and its screenshots matched the port pixel for pixel.

Each map word is a tile index, a 3-bit palette, and flip bits. Tiles use SNES 4bpp packing. Palettes are 16-colour rows.

Hold counts live at `$81:D3B8`. End counts live at `$81:D3C4`. `$81:CEAF` and `$81:CED6` each run while the counter stays non-negative after decrement, so a stored count of `N` plays `N+1` frames. Scene **3** stores hold **`$00DC`** and end **`$0004`**.