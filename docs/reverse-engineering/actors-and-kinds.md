# Actors and kinds

USA formats for the actor table, kind table, idle action boxes, and new-game state-record holders. Confirmed against `rom/Shadowrun (USA).sfc` and the named bank `$80` routines. Runtime C# loads decoded `assets/`, not these ROM tables.

## Actor table

`$80:A343` reads a header actor’s table offset, then `$80:A343` / `$80:A1A1` read a 7-byte entry at `$8D:B031 + offset`. The table has **1191** entries and ends at `$8D:D0C2`, where the occupancy tileset block pointers begin. Header records store the offset; decoded assets store `offset / 7`.

| Offset | Size | Field |
| --- | --- | --- |
| 0 | 1 | Flags. `$80:A343` skips the actor when `flags OR progress` is 0. Bits 6–7 become the depth-order word. |
| 1 | 2 | State-record WRAM address, or **0**. |
| 3 | 2 | Kind index into `$8C:EFB0`. |
| 5 | 2 | Script id started after the object is created. |

New-game state records are **703** × **5** bytes at `$7E:2E00`, unpacked from the object pool. Byte 1 is the flag byte. Byte 2 is health. `$80:8691` subtracts dealt damage from that byte and clamps at **0**. Byte 3–4 are the holder. `$80:A343` creates the actor only when the holder is `$FFFF`. Pool format: [sram-and-player-state.md](sram-and-player-state.md). Combat: [combat.md](combat.md).

## Kind table

`$80:A7C2` writes the kind, then copies kind flags from `$8C:EFB4 + 6*kind` to the object flag word. `$80:BC8E` reads the name pointer at `$8C:EFB0 + 6*kind`. The table has **275** entries of 6 bytes and ends at `$8C:F622`, the background palette table.

| Offset | Size | Field |
| --- | --- | --- |
| 0 | 2 | Name text pointer, or `$FFFF` for no name. `$80:FE33` decodes it. A nameless kind is not offered under the pointer. |
| 2 | 2 | Kind value returned to scripts. |
| 4 | 2 | Kind flags copied onto the object. |

Kind **11** is Jake; the decoded name is `Me`. **48** kinds have no name.

## Idle action box

`$8C:ED8A` is **275** action-list pointers, immediately before the kind table. `$80:A912` reads list `kind`, then action `n`, and copies five box bytes from the 8-byte action record: signed X0, X1, Y0, Y1 and unsigned height. Kind **11** list `$8C:88C6` points idle action **0** at `$8C:88D8`, bytes `-2, 4, -2, 4, 24`. Walk collision uses the same bytes; see [collision.md](collision.md). Action frames, pictures, and OBJ palettes: [actor-graphics.md](actor-graphics.md).

`$80:A7C2` zeros the current-action pointer. Until `$80:A912` selects an action, `$80:BC8E` skips the object. After idle action **0** is selected, the pointer uses that record’s box.

Object slots are even bytes `$00`–`$56`. `$81:A772` fills kind words `$7E:3F04`–`$7E:3F5A` with `$FFFF`. `$80:A7C2` claims the highest free slot. `$80:A882` writes `$FFFF` to that slot’s kind word.

## Header placement

`$80:A343` reads header X/Y bits 0–10. The high five bits of both words form the placement flag word in DP `$06`. `$80:A7C2` writes fine X/Y as coarse `<< 2` and fine Z as `flags << 2`. New-game morgue header actors use placement flags **64** on the floor (`z = 64`) and higher flags on raised furniture.

Observable placement and pointer rules: `docs/behavior.md`.
