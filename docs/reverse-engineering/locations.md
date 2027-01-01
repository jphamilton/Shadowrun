# Locations

USA formats for map entrances, room headers, and exits. Confirmed against `rom/Shadowrun (USA).sfc` and the named bank `$80` / `$81` routines. Runtime C# loads decoded `assets/`, not these ROM tables.

## Location table

`$80:A44C` stores the location index at `$7E:2DE2`, multiplies it by 9, and reads a 9-byte entry from `$8D:92AF`. The table has **498** entries and ends where the occupancy CHR pointer table begins at `$8D:A431`. Entries **472** and **478** hold `$FFFF` and point at no header.

| Offset | Size | Field |
| --- | --- | --- |
| 0 | 2 | Header word |
| 2 | 1 | Facing written to `$11` |
| 3 | 2 | Spawn X |
| 5 | 2 | Spawn Y |
| 7 | 2 | Spawn Z |

`$80:A3DA` takes the header word, sets the bank to `$99` plus bit 15, and `$80:A44C` sets bit 15 of the offset. The header therefore lies at `($99 + bit 15):(word | $8000)`.

New game is location **3**: header `$99:8432`, facing **2**, spawn `(396, 476, 64)`. Oldtown Magic Shop is location **79**: header `$99:96DA`, facing **2**, spawn `(602, 449, 64)`.

## Header

`$80:A44C` reads the drawing index from header byte 0 and the music byte from header byte 1 (`$FF` means none). Byte 2 is a camera-box pointer; `$80:A44C` stores that pointer minus 1 at `$0CF6`. `$81:8A05` reads four clamp words from the pointer unless the first word is `$FFFF`. Camera placement and follow: [camera.md](camera.md).

`$80:A343` reads the actor count at header byte 4, then 6-byte actors: X word, Y word, actor-table offset. Bits 0–10 of each coordinate word are the position; the high five bits of both words form the actor flags. The offset indexes the 7-byte actor table at `$8D:B031`. Placement, kinds, and idle hit boxes: [actors-and-kinds.md](actors-and-kinds.md).

Five lists follow the actors. `$81:8756` reads the first three (collision, triggers, exits); `$80:A44C` locates the points and sight lists. Each list starts with a count:

| List | Entry | Reader |
| --- | --- | --- |
| Collision | 6 words: low X, Y, Z then high X, Y, Z | `$81:8701` |
| Script triggers | same box plus a script word | `$80:8000` first pass |
| Exits | same box plus a destination location id | `$80:8000` second pass; `$80:A44C` loads that location |
| Points | 3 words X, Y, Z | `$80:A44C` walk after the lists |
| Sight | 6 words | `$80:A44C` walk after the points |

`$80:8000` compares Jake’s coarse position (`$0E44` / `$0E9C` / `$0EF4` >> 2) with each box, inclusive on every axis. The main loop `$80:962E` runs that test before walk. Pass **0** walks the script-trigger list and starts each matching script word through `$80:C31A`. Pass **1** walks the exit list. The first matching exit calls `$80:A44C` with the destination location id and ends the frame. Collision boxes also enter the static walk list (`$81:8701`); script and exit boxes enter that list and do not block walking. Sight records feed `$81:A25F`. Walk, door, and LOS rules: `docs/behavior.md`. Format of the walk list: [collision.md](collision.md).

The camera box, when present, follows the five lists. A word `$FFFF` ends the header.

USA headers lie back to back: **100** in bank `$99` from `$99:8000` to `$99:C5D8`, and **92** in bank `$9A` from `$9A:8000` to `$9A:AD64`. **189** of those 192 headers are named by the location table.

## New-game rooms

Location **3** (morgue): drawing **100**, music **7**, 21 actors, 4 collision boxes, no script triggers, one exit. The exit box is `(554, 381, 64)`–`(568, 387, 96)` and leads to location **31**. Spawn `(396, 476, 64)` is outside that box. Camera box `(409, 582, 482, 481)`.

Location **31**: drawing **87**, spawn facing **4** at `(616, 442, 64)`, no camera box, exits to locations **18** and **1**. The return box is `(606, 446, 64)`–`(625, 451, 103)`.

Location **18**: drawing **100**, spawn facing **0** at `(563, 394, 64)`, one exit back to location **31**.

Location **79** (Magic Shop): drawing **50**, music `$FF`, 7 actors, 3 collision boxes, one exit. The exit box is `(591, 440, 64)`–`(595, 456, 96)` and leads to location **78**.

Location **78**: drawing **53**, spawn facing **6** at `(444, 425, 64)`, and one of its exits returns to location **79**.
