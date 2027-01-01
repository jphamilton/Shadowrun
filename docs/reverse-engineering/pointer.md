# Pointer

USA action-glove state and hit test. Confirmed against `rom/Shadowrun (USA).sfc` and bank `$80` assembly. Skip OAM and the glove sprite upload.

## WRAM

| Address | Role |
| --- | --- |
| `$01E6` | Held pad word |
| `$01EA` | Newly pressed pad word |
| `$01EC` / `$01EE` | Pointer speed X/Y |
| `$01F0` / `$01F2` | Pointer X/Y, 8.8; screen pixel is the high byte |
| `$01F4` | Pointer kind. **0** closed, `$FFFF` action glove, `$FFFE` crosshair, `$FFFD` spell |
| `$01F6` | Hit kind, or `$FFFF` for none |
| `$01FA` | Hit object slot |
| `$01FC` / `$01FE` | Pointer minus object screen offset while a hit is held |
| `$0200` / `$0202` | Projection bases. Action glove writes `$0600` / `$0C00` |
| `$0CE0` / `$0CE2` | Camera X/Y |
| `$14CC` / `$14CE` | Draw-list count and slots, front at the high index |

## Open, place, close

`$80:BC37` calls `$80:BC06`, writes the action-glove bases `$0600` / `$0C00`, and sets kind `$FFFF`. `$80:BC50` opens the crosshair with bases `$05E4` / `$0BE8` and kind `$FFFE`. `$80:BC69` opens the spell glove with the action-glove bases and kind `$FFFD`. `$80:BC82` zeros the kind and, if a hit is held, calls `$80:BE2B`. Hit test `$80:BC8E` reads those projection bases from `$0200` / `$0202`.

`$80:BC06` places the pointer over the player object at `$0CDE`:

```
y = (0x0C00 - diagonal - height - cameraY - 0x48) >> 2
x = (0x0600 + fineY - fineX - cameraX - 0x10) >> 2
```

`$80:BC19` does `LSR` / `LSR` / `XBA`: the low byte of each result becomes the 8.8 pixel byte.

## Move

`$80:BE3D` returns immediately when the kind is **0**. `$80:BE3D` reads the pad direction nibble from `$01E6`. A held left or up subtracts `$30` from that axis speed, from **0** when the speed was the opposite sign, and clamps at `$FD00`. A held right or down adds `$30` (`ADC #$2F` with carry set), from **0** when the speed was negative, and clamps at `$0300`. A free axis zeros its speed. Position adds speed, then clamps X to `$0300`…`$EF00` and Y to `$0300`…`$CE00`.

When a direction is held and a hit is already stored, `$80:BE2B` releases the name tag. When no direction is held, `$80:BC8E` searches.

## Pictures

Three 16×16 4bpp pictures of **128** bytes each: crosshair `$8D:FB8A`, action glove `$8D:FC0A`, spell glove `$8D:FC8A`. Each is four 32-byte tiles in the order top-left, top-right, bottom-left, bottom-right, with planes 0/1 in the first 16 bytes and 2/3 in the rest. `$80:C03B` draws the picture with its top-left corner at the pointer pixel, sprite palette slot **0**. `$80:B8B9` loads that slot with the player's current action palette row. Extracted to `assets/graphics/pointer-pictures.bin`, one byte per pixel.

## Hit test

`$80:BC8E` walks the draw list from `$14CC` down. For each slot:

1. Skip when the current-action pointer `$10AC` is **0**.
2. Skip kind **11** unless the spell glove (`$01F4` = `$FFFD`), spell aim (`$1D7B`), or script choice (`$1D89`) is active. The weapon crosshair still skips Jake.
3. Skip when the kind name pointer is `$FFFF`.
4. `rise = baseY - diagonal - height - cameraY`. A negative rise misses. `objectY = rise >> 2`.
5. `top = 2*objectY - boxX0 - boxY0`. Miss when `top` is negative or `top >> 1` is below the pointer Y.
6. `bottom = 2*(objectY - boxHeight) - boxX1 - boxY1`. Miss when `bottom` is non-negative and `bottom >> 1` is at least the pointer Y.
7. `across = baseX + fineY - fineX - cameraX`. If `across` is negative, arithmetic-shift it twice and then logical-shift twice; otherwise logical-shift twice. That is `objectX`.
8. `left = objectX - boxX0 + boxY1`. Miss when `left` is negative or below the pointer X.
9. `right = objectX + boxY0 - boxX1`. Hit when `right` is negative or below the pointer X.

The action-record bytes are X0, X1, Y0, Y1, height, the same order as walk collision.

The first hit stores the kind, slot, and `object - pointer` offsets. The same object on a later frame calls `$80:BE08`, which keeps the pointer at `object - offset` while each axis stays within `$FF`. A different hit releases the previous tag, then opens the new name. The name is the kind text, except object-flag class **3**, which uses the runner name table at `$80:9683`.

The name window is three rows at row `$17`, palette **2**, width `(textWidth + 0x18) >> 3`, right edge column `$1E`. Window upload is display-kernel work; the observable result is the hit name.

## Player control

`$80:DFDE` reads Select (`$2000`), Start (`$1000`), and Y (`$4000`) first. Select calls `$80:ED06` (party status). Start calls `$80:EA53` (status). Y calls `$80:EA58` (status items entry). Status and the magic list: [status-and-magic.md](status-and-magic.md). With the pointer closed, a newly pressed bit in `$80F0` opens a pointer: A (`$0080`) the crosshair, X (`$0040`) the spell glove, otherwise B/L/R (`$8000` / `$0020` / `$0010`) the action glove. A with no weapon object prints text number **3** (pointer `$757C`) and does not open the crosshair. X with selected spell script `$7E:3C13` equal to **0** prints pointer `$74B7` (`No spell selected!`) and does not open the spell glove. With the action glove open, A or X closes it; B/L/R act on a hit or close the glove when nothing is under it. With the crosshair or spell glove open, B/L/R close it. Menu choice `$80:A6A7` cancels on Select and confirms on `$D0C0` (B, Y, Start, A, or X).

`$80:BF0B` is the action-glove click. `$80:BF53` measures fine Manhattan XY and height. `$80:996E` builds the action list from the wait mask. `$80:BFF1` reads the object dialog word at `$7E:442C`. Observable action and Talk rules: `docs/behavior.md`.

Observable pointer rules: `docs/behavior.md`.
