# Conversation trees

USA format for NPC talk records. Confirmed against `rom/Shadowrun (USA).sfc`, bank `$80` / `$8D` assembly, Osteoclave `shadowrun_textdump.py`.

This note is the extraction contract. Runtime C# loads decoded `assets/`, not packed ROM streams. Line text uses [huffman-text.md](huffman-text.md). Asset layout: [extracted-assets.md](extracted-assets.md).

## USA entry points

| Routine | Role |
| --- | --- |
| `$80:92EF` | Open a conversation. Dialog index → word at `$80:947A` → record in bank `$8D`. |
| `$80:9123` | Find the entry for a key and show its line. Missing key retries with `$FD`. |
| `$80:908C` | Insert learned keyword ids into the sorted byte list at WRAM `$7E:3CA3` (`$FF` terminator). Count is flag bits 0–3 (`AND #$0F`). |
| `$80:C31A` / `$80:C19A` | Spawn and run a script task. Conversation flag bit 7 supplies the script index. |

`$80:92EF` takes the partner object and the dialog index. It opens the text window at cells `(1,1)` size `30×13` and the menu window at `(1,14)` size `30×13`. `$80:FA5C` starts talk text at pixel `$54` of the window interior. Jake’s portrait dialog is `$4B`, or `$4C` when `$7E:3C17` is set. Greeting key `$FFFF` is passed to `$80:9123`, then `$80:940C` waits `$3C`+1 frames. `$80:918D` menu rows are text pointers `$70C8` Exit, `$70CC` Talk, `$70D0` Ask about... Row 0 or cancel ends the conversation. Row 1 plays Talk. Any other row calls `$80:91C0`. Native **`$94`** is this open-conversation routine. The talk loop exits when `$1D7F` is nonzero. Native **`$7F`** (`$80:CD9F`) writes `$FFFF` to `$1D7F`. `$80:9123` runs the entry script through `$80:C31A` before the talk loop continues, so `$80:92EF` returns to its caller after that script finishes. Window, font, and portrait records: [windows-and-font.md](windows-and-font.md).

## Pointer table

`$80:947A` (PC `0x147A`) holds **139** little-endian bank-`$8D` addresses. The words are a permutation of the sequential record starts, not a second copy of the records. Dialog 0 is `$8D:886F`. The records themselves lie back to back from `$8D:80C0` (PC `0x680C0`) to `$8D:92AF` (PC `0x692AF`).

## Record

```
+0  uint24le  portrait record pointer
+3  uint8     bit 7: mirror the second portrait
              bits 0–6: music index (0 = keep current music)
+4  entries…  until byte $F8
```

`$80:92EF` stores the flag byte, masks music with `$7F`, and indexes `$80:946B`. USA records use music 0, 1, or 2. `$80:905E` uses bit 7 to mirror the portrait.

## Entry

```
+0  uint8     key
+1  uint8     length     ; bytes from this length byte through the text word
+2  uint8     flags
+3  uint8[]   learned keyword ids (flags bits 0–3)
    uint16le  script index, present when flags bit 7 is set
    uint16le  text pointer (see huffman-text.md)
```

Keys: `$FF` greeting / Introduction, `$FE` Talk To, `$FD` Default, otherwise a keyword index `0`–`63`. `$80:9123` compares the key, and on a miss adds `length` to the length-byte cursor. On a hit it learns keywords, skips the optional script word while decoding the line, then if bit 7 was set runs that script through `$80:C31A`.

USA records: **731** entries, **76** script words, **89** learned-keyword slots. Flag bits 4–6 are clear on every USA entry. Every length byte equals the entry size. Every text pointer is a mapped line start. Two records (`$8D:92A5`, `$8D:92AA`) contain only the `$F8` terminator.

Osteoclave called the optional word `mysteryWord`. USA `$80:9123` passes it to the script launcher as a script index.

## Dump identity

Sequential records, resolved line text, and the 139-word pointer table, SHA-256 `7f7357cded6a3e423d9491f2cac12729e3710752878e2e8a045d91c1b26b9a00`. Canonical bytes are defined with the Phase 1 tests.
