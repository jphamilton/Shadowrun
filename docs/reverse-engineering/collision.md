# Collision and sight

USA formats for walk volumes and line of sight. Confirmed against `rom/Shadowrun (USA).sfc` and the named bank `$80` / `$81` routines. Runtime C# loads decoded `assets/`, not these ROM tables.

Skip the display kernel. The occupancy floor grid (`$81:8DE2`) is paint, not this list.

## Static walk list

`$81:8756` clears the cell heads, then appends:

| Source | Reader | Walk owner |
| --- | --- | --- |
| First drawing furniture list | `$81:84DE` | blocking |
| Second drawing furniture list | `$81:84DE` | blocking |
| Location collision AABBs | `$81:8701` | blocking |
| Script-trigger boxes | `$81:8701` | ignored for walk |
| Exit boxes | `$81:8701` | ignored for walk |

Each volume is six words: low X, Y, Z then high X, Y, Z. `$81:840E` links the volume into every collision cell covering its X/Y range.

Collision cells are **64** location units on each axis. From a coarse coordinate:

```
column = ((coord & $03C0) << 3) swapped
row    = (coord & $03C0) >> 1
cell   = row | column
```

The grid holds **256** cells. `$80:80B2` searches the two cells of the walker’s leading X edge; `$80:81B4` searches the leading Y edge. `$80:82BC` searches the four corner cells. Sight cells are coarser still: `$81:A25F` shifts coarse XY two more bits, so a sight cell is **16** location units.

## Furniture boxes

`$81:84DE` reads drawing objects. Type bits 13–14 (`$6000`) skip boxes. Z bit 7 skips boxes. Otherwise X and Y are `<< 2` and Z is `<< 3`. The type definition box count is byte 7. Each box is signed start and unsigned size on X, Y, Z (`$81:84CF` sign-extends the start). An object X-flip writes the Y box onto X and the X box onto Y. The origins do not swap: `$81:8587` still adds the object's X (`$1A`) to low X and its Y (`$1D`) to low Y.

## Solid objects

`$81:8799` clears a second set of cell heads at `$7E:E088` and adds one volume for each drawn-list object with flag `$0100` and a nonzero box height `$7E:437C`. Its owner word at `$7F:E214` is the object slot. `$81:846E` links it into the cells of its four corners. `$81:86E5` searches the fixed list (`$7E:DE88`, `$81:85FE`) and then this one (`$81:8686`). `$80:8486`, used by native `$B1`, searches this one only.

Type **100** has two boxes: `(12, -4, 52)` size `(19, 3, 3)` and `(0, -2, 0)` size `(15, 5, 51)`. Morgue drawing **100** places the first of those objects at `(104, 128, 8)`.

## Walker box

`$80:A912` loads five bytes from the current action record: signed X0, X1, Y0, Y1 and unsigned height. Kind **11** is Jake (`$80:A2C9`). Kind 11 action list `$8C:88C6` points idle action 0 at `$8C:88D8` and walk action 2 at `$8C:88F8`. Both records store offsets `-2, 4, -2, 4` and height **24**.

`$80:AAB3` moves X then Y in fine units (`$0E44` / `$0E9C` / `$0EF4`). Carry set from the edge probe means free. Otherwise an offered height below **5** climbs `height * 4` fine Z; height **5** or more reverts the axis. Walk probes still convert fine XYZ to coarse (`>> 2`) before the walker box.

## Sight list

`$80:A44C` leaves the fifth header list at `$FC`. `$81:A25F` reads a count byte and 12-byte records: `x0, y0, unused, x1, y1, height`. New-game morgue location **3** has one record `(463, 380, 64, 466, 515, 123)`. Magic Shop location **79** has none.

Observable walk and LOS rules: `docs/behavior.md`.
