# Huffman dialogue text

USA format for keyword names and conversation lines. Confirmed against `rom/Shadowrun (USA).sfc`, bank `$80` / `$81` / `$9D` / `$9E` assembly, Osteoclave `shadowrun_textdump.py`.

This note is the extraction contract. Runtime C# loads decoded `assets/`, not packed ROM streams. Asset layout: [extracted-assets.md](extracted-assets.md).

## USA entry points

| Routine | Role |
| --- | --- |
| `$81:AEC0` | Bit reader. Decrements a 16-bit window counter; on refill, loads a word, `XBA`, then `ASL` so the next bit is the high bit of the first byte. |
| `$80:FE33` | Decode one line into WRAM `$21A0`. Pointer bit 15 clear → bank `$9D`; set → bank `$9E`. Address is the pointer `ORA #$8000`. |
| `$80:FAA7` | Same tree walk; used when only the line width is needed. |
| `$9D:8000` | Huffman tree, then packed lines. |

## Tree

Each node is two little-endian words at `$9D:8000 + offset`: bit 0 child, then bit 1 child. A child word without bit 15 is the byte offset of the next node. A child word with bit 15 is a leaf:

- bits 8–14: first character
- bits 0–6: second character
- bit 7: set when a second character is present

`$80:FE33` masks the leaf with `$7F7F`, `XBA`, emits the high character, then the low character when it is nonzero. Character `$0A` ends the line and is not stored. After the terminator the reader aligns to the next byte; the unused bits in that last byte are zero, and the next line starts there.

USA tree: 350 nodes (1400 bytes), 351 leaves (257 pairs, 94 singles). Packed text begins immediately after the tree at PC `0xE8578` (`$9D:8578`).

## Banks and sequential dump

Lines in bank `$9D` occupy PC `0xE8578`–`0xEFFF9` (1158 lines). Bytes `0xEFFF9`–`0xEFFFF` are padding. Lines in bank `$9E` occupy PC `0xF0000`–`0xF2D79` (448 lines). Mapped total: **1606** lines. The first 64 mapped lines are the keyword names (`Akimi` … `Volcano`). Keyword name pointers are the 64 words at `$8D:8000`.

Osteoclave’s dumper reads **1608** sequential lines and, when a line starts below `0xF0000` and the aligned end is at or past `0xF0000`, throws that decode away and restarts at `0xF0000`. On the USA ROM that restart happens once: a sequential read at `0xEFFF9` walks into bank `$9E` and produces garbage until the restart recovers `Lone Star Agent Number 8492BT` at `0xF0000`. Lines 1606–1607 (`0xF2D79`, `0xF2DE2`) sit past mapped text.

A conversation or keyword pointer is a 16-bit word. PC = `0xE8000 + word`. Bit 15 therefore selects bank `$9E`.

Notice and script print use a separate text-number table at `$80:D980`. `$80:FE8B`, `$80:92BD`, and `$80:92DE` index that table, then decode the pointer. The USA table has **612** entries. Text number **0** is `Too far away.` Text number **5** is `Go To Work Area?` Those numbers are not sequential line indices: mapped line **5** is the keyword `Calls`. Font glyphs, widths, wrap, and notice windows: [windows-and-font.md](windows-and-font.md).

## Characters

Stored characters are bytes `0x01`–`0x7F` other than the `$0A` terminator. Printable ASCII is literal. `|` is a bold mark: `$80:FB61` replaces it with `$1A` and does not print it. Bytes outside `$20`–`$7E` are font/control codes (`$08` spacing, `$7F`, and others). Osteoclave prints those as `[XX]`. One mapped line is empty: PC `0xE8765`.

## Dump identity

Python/C# sequential dump of 1608 lines, Osteoclave display form (`[XX]` for non-printables), SHA-256 `0252dc376ed1c2f9e1ae9479653b38324dcb34587a595ea795d82fbb25a6f902`. Raw mapped+overread line bytes with PC offsets, SHA-256 `48abc378190987813e9adf50f6dcef1e36dfd03a232f993627c468acf859a919`.
