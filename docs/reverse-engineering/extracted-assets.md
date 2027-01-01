# Extracted assets

Decoded records written by `Shadowrun.Assets`. Runtime loaders read these files and never open the ROM. The game plays from this folder: once it exists, `Shadowrun.Host`, `Shadowrun.Core`, and `Shadowrun.Tests` do not need the ROM. Extract it from `rom/Shadowrun (USA).sfc` with:

```
dotnet run --project src/Shadowrun.Assets
```

USA offsets below were re-verified against that ROM during extraction. Missable pointer-table leaves: [missable-assets.md](missable-assets.md).

## Layout

| File | Contents |
| --- | --- |
| `assets/manifest.json` | Format `shadowrun-assets-v1`, source ROM name/size, relative paths, block hashes |
| `assets/text/lines.json` | 1606 mapped Huffman lines (`Akimi` … last mapped line). See [huffman-text.md](huffman-text.md). |
| `assets/text/keywords.json` | The first 64 mapped lines, keyword ids `0`–`63` |
| `assets/text/text-numbers.json` | 612 USA notice/script text numbers from `$80:D980`. See [huffman-text.md](huffman-text.md). |
| `assets/conversations/dialogs.json` | 139 dialogs in pointer-table order, with decoded line text. See [conversation-trees.md](conversation-trees.md). |
| `assets/blocks/magic-shop-drawing.bin` | Decompressed Oldtown Magic Shop drawing |
| `assets/blocks/morgue-drawing.bin` | Decompressed new-game morgue drawing |
| `assets/blocks/new-game-object-pool.bin` | Decompressed new-game object pool |
| `assets/save/schema.json` | Named SRAM slot, option, Jake-record, and equipment-row constants. See [sram-and-player-state.md](sram-and-player-state.md). |
| `assets/graphics/occupancy-tiles.bin` | 6144 decoded occupancy 8×8 tiles, 64 palette indices each. See [occupancy-graphics.md](occupancy-graphics.md). |
| `assets/graphics/tilesets.json` | Six occupancy tilesets: attribute byte and eight tile words per block |
| `assets/graphics/palettes.json` | 74 background palette rows as BGR555 hex words |
| `assets/drawings/drawings.json` | All 165 parsed drawings: backdrop, tileset, occupancy shapes, furniture lists. See [occupancy-graphics.md](occupancy-graphics.md). |
| `assets/locations/locations.json` | 498 location entries and 192 room headers. See [locations.md](locations.md). |
| `assets/graphics/object-types.json` | 548 furniture type definitions. See [furniture-graphics.md](furniture-graphics.md). |
| `assets/graphics/object-graphics.json` | 658 furniture part graphics |
| `assets/world/actors.json` | 1191 actor-table entries: flags, state record, kind, script. See [actors-and-kinds.md](actors-and-kinds.md). |
| `assets/world/kinds.json` | 275 kinds: decoded name, value, flags, idle action box |
| `assets/world/wave-table.bin` | 512-byte USA wave table from `$80:D399`. See [scripts.md](scripts.md). |
| `assets/scripts/scripts.json` | 936 USA scripts: scratch, stack, argument and return sizes, bytecode after the two-byte header. See [scripts.md](scripts.md). |
| `assets/matrix/matrix.json` | 17 Matrix system maps, 22 texts, 6 login lists, the character map, and the far map. See [matrix.md](matrix.md). |
| `assets/audio/sound.json` | Game and title sound sets, songs, sounds, note tables, and the 54-word effect table. See [audio.md](audio.md). |
| `assets/audio/samples.bin` | Packed BRR sample records referenced by `sound.json`. |
| `assets/graphics/font.json` | 142 one-bit 8×8 glyphs and 128 width bytes. See [windows-and-font.md](windows-and-font.md). |
| `assets/graphics/window-styles.json` | The 23 window tiles from `$95:F160`, menu/speech palettes, and the six style colour bytes. |
| `assets/graphics/portraits.json` | Dialog portrait records: colours and 64×64 palette indices. |
| `assets/graphics/portraits.bin` | Packed 64×64 portrait index planes, one per unique portrait record. |
| `assets/world/actions.json` | 275 kind action lists: speed, frames, palette, box, and picture words. See [actor-graphics.md](actor-graphics.md). |
| `assets/graphics/actor-pictures.json` | 2329 object pictures named by those frames: layout, cells, and part indices. |
| `assets/graphics/actor-parts.bin` | Decoded 16×16 OBJ parts as palette indices. |
| `assets/graphics/obj-palettes.json` | 78 OBJ palette rows as BGR555 hex words. |
| `assets/cutscenes/cutscenes.json` | Six USA in-game cutscene lists, hold counts, VRAM words, and palette words. See [cutscenes.md](cutscenes.md). |
| `assets/cutscenes/streams/` | Unpacked Golomb-LZ cutscene streams named by those lists. |
| `assets/frontend/frontend.json` | Boot, title, prologue, intro, start menu, credits, menu labels, and character maps. See [frontend.md](frontend.md). |
| `assets/frontend/streams/` | Unpacked Golomb-LZ streams named by the frontend lists. |
| `assets/graphics/palette-cycles.json` | Six USA background palette-cycle records. See [frontend.md](frontend.md). |
| `assets/matrix/scene.json` | Matrix scene list and unpacked CHR streams. See [matrix.md](matrix.md). |
| `assets/matrix/streams/` | Unpacked Golomb-LZ streams named by the Matrix scene list. |

Runtime records store decoded fields (text, keyword ids, portrait, music, learned keywords, optional script id). ROM program-counter values stay in the extraction manifest for regeneration.

## Re-verified Golomb-LZ dumps

| Block | USA PC | Decompressed size | SHA-256 |
| --- | --- | --- | --- |
| Magic Shop drawing | `0x5F163` | `0x8D` (141) | `05321e8c1d7322b65da8106c23e2114eedbbab4504b67347e61bdca5cd698d7d` |
| Morgue drawing | `0x5DEE2` | 263 | `68be13d611358c5b55dc952cc310363a7ba074b9443cf01a6e914489d12591c1` |
| New-game object pool | `0x5FC42` | `$0DBB` (3515) | `20f864c14be5b55c71bdf5d876db6480bc4fa568f50471b6542023e1164feee8` |

The object-pool packed end is exclusive `0x5FDD1`. Drawing and pool bytes are stored unpacked. Occupancy tiles are stored as decoded indices; SHA-256 `9bb58295105e48041aedb5916cc5244127476daf97a368b6c2c51a451da0b14a`. Location headers, furniture types, part graphics, actors, and kinds are stored as decoded records. Kind names are the Huffman lines named by `$8C:EFB0`. Matrix maps unpack from PC `0x4E1CF` to `$8000` bytes, SHA-256 `9cf6b77cd305ec853a5a5b79cf881160f24797cf73b2c6706d094469a41fa031`.

## Save schema

`save/schema.json` uses slot-relative offsets into the `$0F04` blob, not WRAM addresses. Keywords occupy the last `$41` bytes and end at the slot size. Checksum seeds and the `$ABE6` XOR match [sram-and-player-state.md](sram-and-player-state.md).
