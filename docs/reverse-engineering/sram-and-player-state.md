# SRAM and player state

USA save layout. Confirmed against `rom/Shadowrun (USA).sfc`, bank `$80` / `$81` assembly.

This note is the schema contract. Runtime C# loads named fields from `assets/save/schema.json`, not WRAM dumps. Asset layout: [extracted-assets.md](extracted-assets.md).

## SRAM map

Cartridge SRAM is 8 KiB at `$70:0000`. Two slots, then unused bytes, then four option bytes.

| Offset | Size | Contents |
| --- | --- | --- |
| `$0000` | `$0F04` | Slot 0 |
| `$0F04` | `$00FA` | Unused gap |
| `$0FFE` | `$0F04` | Slot 1 |
| `$1F02` | `$00FA` | Unused gap |
| `$1FFC` | 4 | Options and option checksum |

`$81:B0E0` holds four slot offsets: `$0000`, `$0FFE`, `$1FFC`, `$2FFA`. The original 8 KiB image uses the first two. A slot at `$1FFC` would overwrite the option bytes.

Each slot is a checksum word followed by `$0F02` payload bytes. `$81:B139` copies `$0F04` bytes from WRAM `$7E:2DE0` into the slot, then writes the checksum at the slot base. `$81:B154` copies the same `$0F04` bytes back to `$7E:2DE0`. Load does not recompute the checksum. `$81:B167` compares the stored word with `$81:B0E8`; the title resume menu (`$81:E39B`) disables a slot when that compare fails.

Bed save (`$80:CDA6`) passes menu row minus one into `$81:B139`. Resume (`$80:960B`) calls `$81:B154`, then enters the location in `$7E:2DE2`.

## Slot checksum

`$81:B0E8` walks the `$0F02` payload bytes after the checksum word.

1. `sum1` starts at `$00`. `sum2` starts at `$AD`.
2. For each byte: `sum1 = fix(sum1 + byte)`, then `sum2 = fix(sum2 + sum1)`.
3. `low = fix(sum1 + sum2) XOR $FF`.
4. `high = fix(low + sum1) XOR $FF`.
5. The stored word is `(low | high << 8) XOR $ABE6`.

`fix` is `$81:B130`: if the 8-bit add carried, increment; if the result is `$FF`, increment again (so `$FF` becomes `$00`).

## Option bytes

`$81:D5B1` writes the new-game defaults. `$81:D58D` checksums the three option bytes: start `$EB`, add `$70:1FFE` then `$1FFD` then `$1FFC`, each sum's carry going into the next (`$80` / `$00` / `$20` gives `$D6`), XOR `$5A`, store at `$70:1FFF`. Boot first keeps only bit 7 of `$1FFC` and bit 0 of `$1FFD` (`$81:E7B2`), then restores the defaults when that checksum fails (`$81:E7BF`).

| Address | Default | Meaning (`$81:E407`) |
| --- | --- | --- |
| `$70:1FFC` | `$80` | Bit 7 set: stereophonic. Clear: monophonic. |
| `$70:1FFD` | `$00` | Bit 0 clear: options show `CONTROL TYPE B` and `$80:DE91` leaves the pad map unchanged. Set: options show `CONTROL TYPE A` and `$80:DE91` subtracts **1** twice from a mapped direction below `$10`. |
| `$70:1FFE` | `$03` | Background music: `$03` full, `$01` event, `$00` off. |
| `$70:1FFF` | checksum | Option checksum. |

The Cortex bomb timer is WRAM `$1DA5` hours and `$1DA3` frames (`$0DD4` frames per hour). `$80:E218` stops it by writing hours `$FFFF`. `$80:E21F` starts it at 29 hours and `$0DD4` frames. Native `$C8` is that start. `$80:E22C` is the running test. `$80:E23A` counts it down. Those words sit outside the slot blob and are not written to SRAM. Bed save `$80:CDA6` refuses the save while hours are non-negative.

## WRAM blob `$7E:2DE0`–`$3CE3`

`$0F04` bytes. Slot offset `n` is WRAM `$2DE0 + n`. `$7E:2DE0` itself is never read by game logic; save copies it, then SRAM overwrites the checksum word.

| WRAM | Size | Role |
| --- | --- | --- |
| `$2DE0` | 2 | Checksum image in the WRAM copy. |
| `$2DE2` | 2 | Location / room table index. `$80:A44C` stores it and looks up `$8D:92AF + 9 * index`. New game returns `3` and then enters that location. |
| `$2DE4` | 2 | Progress word. New game writes `1`. `$80:CC74` (native `$DA`) raises it to a one-hot bit and never lowers it. |
| `$2DE6` | 2 | Hired-group tail index. New game writes `$FFFE`. Placing Jake (`$80:A173`, native `$78`) adds 2, so play with Jake alone has tail **0**. Hiring adds 2. |
| `$2DE8` | 8 | Four group kind words, from the hire script. Jake is kind `$0B`. Arrival (`$80:A2A8`) builds each member from this word. |
| `$2DF0` | 8 | Four group object-number words. |
| `$2DF8` | 8 | Four fights-left words. Fight code decrements each nonzero word once per location. |
| `$2E00` | `$0DBB` | Object pool. New game unpacks Golomb-LZ `$8B:FC42` (PC `0x5FC42`) here. |
| `$3BBB` | `$40` | 32 script words. New game zeros them. |
| `$3BFB` | 18 | Jake’s runner record. |
| `$3C0D` | 4 | Nuyen, low word then high word. `$80:CCAB` adds and saturates at `$FFFFFFFF`; `$80:CCCF` subtracts and clamps at 0; `$80:CCF0` spends or fails. |
| `$3C11` | 2 | Karma. Add at `$80:CD82` wraps at 16 bits; subtract at `$80:CD8E` (native `$A0`) clamps at 0. Fight code uses karma `>> 3`. |
| `$3C13` | 2 | Selected spell script. Status Magic `$80:E724` writes Jake’s script. |
| `$3C15` | 2 | Selected spell name pointer. New game writes `$716C` (`none`). Status Magic writes the short name (`$80:E7F2`): Powerball `$7415`, Heal `$741E`, Invisibility `$742F`, Armor `$7426`, Summon spirit `$743B`, Freeze `$7444`. |
| `$3C17` | 1 | Nonzero selects Jake dialog portrait `$4C` instead of `$4B`. |
| `$3C18` | 1 | Dermal armor. New game `$80:986C` writes **0**. `$80:E8CA` lists Dermal armor when nonzero. `$80:A31E` adds **2** to Jake’s armour rating. Scripts read and write the byte. |
| `$3C19` | 1 | Wired reflexes. New game `$80:986C` writes **0**. `$80:E8CA` lists Wired reflexes when nonzero. Scripts read and write the byte. |
| `$3C1A` | 2 | Selected spell level pointer, `$3C07` to `$3C0C`. Native `$93` reads that byte at cast time. |
| `$3C1C` | 18 | Phone-number text ids, word list, `0` terminator. `$80:E17D` (native `$6D`) appends. `$80:E199` looks each id up in `$80:D980`. |
| `$3C2E` | `$68` | 13 runner equipment rows, 8 bytes each. |
| `$3C96` | 13 | Magic points, one byte per runner. |
| `$3CA3` | `$41` | Known keywords: sorted bytes, `$FF` terminator. |

`$7E:3CE4` and above are outside the save. Conversation portrait scratch lives there.

The cartridge reads the keyword list from `$3CA3` until `$FF`. The list occupies the rest of the slot (`$3CA3`–`$3CE3`).

## Jake record `$7E:3BFB`

Three karma-spend screens read these bytes, each skipping a zero value: attributes `$80:F0BD` (table `$80:EF7C`, caps `$80:EF8C`), skills `$80:F01E` (tables `$80:EF94` / `$80:EFA4`), spells `$80:F17F` (table `$80:EFAC`, caps `$80:EFC4`). Raising Body adds **10** to `$3C00`. `$3BFE` is never written by new game and no routine reads it. The Skills page (`$80:E83A`) and combat (`$80:8860`) also read bytes 7 and 8, but nothing raises them, so Jake never has those two skills.

| Offset | WRAM | New game | Label | Cap |
| --- | --- | --- | --- | --- |
| 0 | `$3BFB` | 3 | Body | 20 |
| 1 | `$3BFC` | 0 | Magic | 20 |
| 2 | `$3BFD` | 3 | Strength | 6 |
| 3 | `$3BFE` | unchanged | — | — |
| 4 | `$3BFF` | 3 | Charisma | 6 |
| 5 | `$3C00` | `$1E` | state-count max (`10 * Body`) | — |
| 6 | `$3C01` | 1 | Firearm | 16 |
| 7 | `$3C02` | 0 | Unarmed combat | not on the karma screen |
| 8 | `$3C03` | 0 | Armed combat | not on the karma screen |
| 9 | `$3C04` | 1 | Computer | 6 |
| 10 | `$3C05` | 0 | Leadership | 6 |
| 11 | `$3C06` | 0 | Negotiation | 6 |
| 12 | `$3C07` | 0 | Powerball level | 6 |
| 13 | `$3C08` | 0 | Heal level | 6 |
| 14 | `$3C09` | 0 | Invisibility level | 6 |
| 15 | `$3C0A` | 0 | Armor level | 6 |
| 16 | `$3C0B` | 0 | Summon spirit level | 6 |
| 17 | `$3C0C` | 0 | Freeze level | 6 |

Notes (`$80:E8CA`) always list Head computer and Datajack, then Dermal armor if `$3C18`, Skillsoft if `$3C05`, Wired reflexes if `$3C19`. Hiring (`$80:A173`) adds `$3C05` times an eighth of the fights to the fights word. Scripts read and write `$3C05`. Skill Software helper **716** writes **1**.

## Equipment row

`$80:986C` copies `$68` bytes from `$80:972C` to `$7E:3C2E` and `$0D` magic bytes from `$80:971F` to `$7E:3C96`. Each row:

```
+0  uint16le  armour object (FFFF = none)
+2  uint8     armour rating
+3  uint16le  weapon object (FFFF = none)
+5  uint8     weapon kind
+6  uint8     weapon damage
+7  int8      weapon range
```

`$80:8B16` writes armour. `$80:8B9F` writes the weapon fields. `$1F7C` is the runner word index; two `ASL`s make the byte offset, stride 8. Native `$34` stores `$1526,Y` at `$7E:3C2E,X` and the low byte of argument **1** at `$7E:3C30,X`, then writes argument **1** to `$7E:43D4` of pointer hit `$01FA`, or of player slot `$0CDE` when `$01F6` is negative. Native `$23` stores `$1526,Y` at `$7E:3C31,X` and the low bytes of arguments **1**, **2**, and **3** at `$7E:3C33,X`, `$7E:3C34,X`, and `$7E:3C35,X`. `$80:A287` copies the armour rating onto the placed object. `$80:8860` reads kind, damage, and range for a shot. Combat formulas: [combat.md](combat.md).

New-game magic bytes: `00 50 00 00 00 00 C8 AA 00 28 00 00 32`.

New-game equipment rows at `$80:972C` (PC `0x172C`), 13 × 8 bytes:

```
00 ff ff 00 ff ff 05 01 00
01 88 08 01 42 01 00 06 02
02 8f 08 01 4b 19 06 03 01
03 6c 08 01 96 01 01 06 03
04 b1 18 03 ec 0b 00 06 02
05 73 08 01 9d 01 01 05 02
06 ff ff 00 ff ff 05 00 00
07 ff ff 00 ff ff 05 00 00
08 aa 18 04 34 01 06 09 04
09 57 08 02 fa 12 00 04 01
10 81 08 01 68 02 00 05 02
11 65 08 01 6f 02 01 06 03
12 ff ff 00 ff ff 05 02 01
```

## New-game object pool

`$80:986C` unpacks `$8B:FC42` to `$7E:2E00`. USA PC `0x5FC42`, packed size `$18F`, decompressed size `$0DBB` (3515), end exclusive `0x5FDD1`, SHA-256 `20f864c14be5b55c71bdf5d876db6480bc4fa568f50471b6542023e1164feee8`. Object-record fields inside that pool are a later format.

## Keywords

`$80:908C` inserts a learned id into `$7E:3CA3` in ascending order and skips duplicates. `$80:909D` walks until `$FF`. New game writes `$FFFF` at `$3CA3`, so the first byte is the empty-list terminator. Conversation menus (`$80:91C0`) list every id until `$FF`.
