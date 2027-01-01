# Camera

USA camera placement and follow. Confirmed against `rom/Shadowrun (USA).sfc` and the named bank `$80` / `$81` routines. Skip the display kernel: BG scroll writes (`$81:89DA`), tile-edge uploads (`$81:8A91` / `$81:8954`), and the room-load camera jump (`$81:8BD9`) are not runtime state.

## Units

Camera X/Y are **4** units per pixel. `$81:89DA` writes `camera >> 2` as the playfield scroll. Object fine XYZ is location spawn `<< 2`. `$80:AAB3` stores diagonal `(fineX + fineY) >> 1`.

## Place at spawn

`$80:A3F1` uses the location-table spawn, not the shifted object words:

```
cameraY = ((0x0488 - x - y) >> 1) << 2
cameraX = (0x0100 + y - x) << 2
```

`$81:8A05` then clamps that projected point to the header camera box. After the clamp, `$80:A3F1` adds `0x0100 - (z << 2)` to camera Y and clamps X to `0`…`$0800`, Y to `0`…`$047C`.

New-game morgue spawn `(396, 476, 64)` with camera box `(409, 582, 482, 481)` lands at camera `(1312, 588)`, pixel `(328, 147)`.

## Box clamp

`$81:8A05` converts the projected camera to the two map axes, clamps each axis to its min/max words, and projects back. A first word `$FFFF` skips the clamp. New-game morgue max1 **481** is below min1 **482**; the unsigned compares still run.

## Follow

`$81:8C2E` aims at Jake:

```
projectedY = 0x0910 - diagonal
projectedX = 0x0400 + fineY - fineX
```

After the camera-box clamp, aim Y is `projectedY + 0x0100 - fineZ`. Each axis speed is `(distance & ~7) / 4` (signed), so it is **0** only for distances **0**…**7**; **-1**…**-8** give **-4**. That speed is capped at **±32**, then masked to steps of **4**. `$81:8A91` adds that speed and applies the same X/Y limits as spawn.

## Room pixels

Floor, furniture, objects, and the pointer share one pixel space: `$81:89DA` writes `camera >> 2` to the scroll of both playfield layers, and `$80:B1DB` and `$80:BC8E` subtract the same camera from object positions. The room image needs no sideways shift.

A layer shows scroll line `n` on scanline `n`, and the first visible scanline is **1**, so the top line of the screen is room line `(cameraY >> 2) + 1`. `$80:B726` writes object sprites one line up (`DEC A`) to match. The pointer (`$80:C09F`) is not moved up, so its picture sits one room line below the pixel it tests. At the largest camera Y, `$047C`, the window ends on line **512**, the last of the map.

New-game morgue camera pixel `(328, 147)` shows the room from `(328, 148)`. Mesen `Shadowrun (USA)_000.png` shows it from `(317, 141)`, because Jake has walked to about `(406, 464)`; the follow rule rests there within its dead zone, and the room, doors, and filing cabinets all match that one offset. An earlier version of this note took the difference from the spawn camera for a fixed shift of **(-11, -6)**.

A door load places the camera from the destination spawn with `$80:A3F1`. The `$81:8BD9` camera jump is display-kernel work and is not runtime state.
