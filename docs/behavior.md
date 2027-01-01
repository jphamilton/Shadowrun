# Shadowrun behavior

Observable rules for the C# port. They were checked against the USA assembly. Assembly is the authority when this note is silent or disputed; skip the display kernel and write the answer here before changing code. Rules that could not be traced are listed under **Not verified** in their section. Format layouts belong in `docs/reverse-engineering/`.

## Rooms and drawings

A **location** is an entrance: spawn XYZ, facing, and a pointer to a room header. Several locations can share one drawing (same room, different doors). New game is location **3** (morgue, drawing **100**, facing **2**, spawn `(396, 476, 64)`). Oldtown Magic Shop is location **79** (drawing **50**, facing **2**, spawn `(602, 449, 64)`). Format: `docs/reverse-engineering/locations.md`.

The room header names the drawing index, music, placed actors, then five lists: collision AABBs, script triggers, exits (AABB + destination location id), points, and sight segments. Jake’s spawn is in the walkable interior, outside every exit. The morgue door leads to location **31**. The Magic Shop door leads to location **78**. Location **31** is drawing **87**, facing **4**, spawn `(616, 442, 64)`. Its exits lead to locations **18** and **1**. Location **18** re-enters the morgue drawing at spawn `(563, 394, 64)`, facing **0**.

## Actors

`$80:A343` places the header actors after the party. Each header actor names coarse X and Y, a 10-bit placement flag word, and an index into the actor table. `$80:A7C2` stores fine XYZ as `(x << 2, y << 2, flags << 2)`. Format: `docs/reverse-engineering/actors-and-kinds.md`.

An actor is skipped when its table flags ORed with the progress word are **0**, or when it names a state record whose holder is not `$FFFF`. New game progress is **1**, so a zero table-flag actor still appears. The new-game morgue places **20** of its **21** header actors; actor **322** (Matchbox) is already held. Placed names include Wooden Door, Fridge Door, Slab, Filing Cabinet, Mortician, Scalpel, Tickets, Torn Paper, Slap Patch, Credstick, and Heavy Dude.

Each kind has an action list. After placement the idle action **0** record supplies the pointer hit box: signed X0, Y0, X1, Y1 and unsigned height. Kind **11** idle box is `(-2, -2)`–`(4, 4)` height **24**. Actor walk graphics are not ported yet.

Location load `$81:A772` marks **44** object slots free. Those slots are the even bytes `$00`–`$56`. `$80:A7C2` walks from `$56` down to `$00` and takes the first slot whose kind word is negative. The new slot is returned as that even byte. Actor scripts store the slot with opcode `$2C` into local 0 and later push it with `$C2`. `$80:A882` (`$B8`) resets the object, writes `$FFFF` to the kind word, and frees the slot for a later create. When every slot is live, `$80:A7C2` returns without writing a new slot, so the native result is the kind argument. The port keeps **44** slot indices **0–43**. New-game Jake stays slot **0**. A create reuses a freed index and stays inside that table, so a stored byte still names the same object. Location **75** helper **628** creates kind **235** running script **488**. That script stores its slot as a byte, waits **8** frames, then calls `$B8`. After follower script **112** calls `$18`, later swarm cycles reuse those freed slots. Jake stays in the room.

A **drawing** is decompressed room art: backdrop color, tileset, occupancy commands (floor cells), then two layers of furniture objects `(type, x, y, z)` with an X-flip flag. Magic Shop: tileset 2, one bordered 3×2 occupancy rect (tile `$0A`, rim tiles `$0B`–`$12`), 11 + 15 objects. First wall is type `$020C` at `(172, 104, 8)`. Morgue drawing **100**: backdrop `0000`, tileset **2**, five shapes, 14 + 33 objects. The two bordered interiors are value **19** (main checker, palette row 13) and value **55** (back-room checker, palette row 24). Format: `docs/reverse-engineering/occupancy-graphics.md`.

## Occupancy floor

Occupancy commands fill a diamond of floor cells. On the occupancy layer each cell is **16×32 pixels** (2×4 of 8×8 tiles) from the occupancy CHR (not the object sheet). A rectangle fill paints the interior value; a bordered rectangle first paints rim tiles `value+1` … `value+4` and four corner tiles around that interior. The cartridge counters run through zero, so a stored width or height of `n` paints `n+1` steps.

The ROM stores a tileset block index per cell. Convert that cell to pixels **once** when building the grid; drawing then uses cell `(column, row)` / pixels, not tilemap dest words. Skip the unused right half of each grid row. Block 0 is empty. Colour index 0 is transparent and shows the drawing backdrop.

The playfield does not show that layer rectangle as-is. `$81:8A91` copies a layer row onto a screen column and a layer column onto a screen row, and `$81:8954` uploads those edges with the matching VRAM steps. Each 8×8 tile keeps its own pixels. The visible floor cell is therefore **32×16 pixels**:

```
px = drawnRow * 32
py = column * 16
```

Place the eight block tiles as a 4×2 screen block: screen tile `(tileColumn, tileRow)` is layer tile `(tileRow, tileColumn)`. A rectangular 16×32 placement makes a tall diamond and does not match the cartridge morgue.

Occupancy floor cells are paint. They do not block walking and they do not block sight. Walk collision uses the static volume list built at location load. Line of sight uses the header sight list.

Mesen screenshots `_000` and `_001` show the morgue through the 256×224 window whose top-left is room pixel `(317, 141)`. Jake has walked there from the spawn; see Camera. The painted morgue floor is wider than the window, so centring it misses that frame.

## Furniture

Each furniture object names a type, drawing XYZ, and an X-flip flag. The type definition lists a hotspot, then parts. Each part names a graphic, a flip flag, and column/row tile steps. A graphic is a grid of occupancy CHR tile words with a background palette row. Format: `docs/reverse-engineering/furniture-graphics.md`.

Draw the occupancy floor first, then the first furniture list, then the second. Colour index 0 is transparent. Skip a tile word of `0000`. Skip a cell whose packed occupancy position is outside the furniture clip.

Each furniture tile has a cell depth: drawing `(x + y) / 2` in fine units, plus the type depth bias, plus the part depth, plus the graphic cell depth. On one furniture list, a lower depth stays in front. Equal depth keeps the earlier tile in front. Colour 0 shows the tile behind. The second list draws above the first list.

A part’s X-flip XORs the object X-flip. That combined flip mirrors each tile and reverses the graphic row step: each next graphic row moves 8 pixels left in X when the combined flip is set, and 8 pixels right when it is clear. The object X-flip alone reverses the part row step. Column steps always move 8 pixels in Y.

Type **100** draws flipped graphic **530** as the cabinet cap. Row 0 of that cap sits on the wall top. Row 1 steps left onto the same wall segment. Graphic 414 row 0 shares that cap’s cell depth, so the earlier wall tile stays in front and the cap shows through the wall’s transparent pixels. The new-game window leaves the strip above the next cabinet black. The morgue still shows the cabinets, body drawers, and walls of drawing 100 in the same `(317, 141)` window as the floor. Magic Shop drawing 50 uses the same furniture painter.

### Colour cycles

Six background palette rows cycle: `$20`, `$21`, `$25`, `$2A`, `$31`, and `$3C`. A room registers a cycle the first time it uses one of those rows, floor first, then furniture in list order (`$81:8CE0`, `$81:801A`). At most **2** run at once.

`$81:8076` runs once per location frame. It adds a cycle’s speed to its timer. Below `$80` nothing changes. At `$80` or more the timer keeps its low **7** bits and the cycle moves one step, forward or backward by its record, wrapping at its step count. When one cycle steps, the other is not advanced that frame. Row `$31` has speed **14** and **3** steps backward, so it changes on frames **10**, **19**, and **28**.

The step number is the first colour taken from the record’s colour list. Step **0** matches the room’s starting colours. `$81:80C4` always copies as many colours as the first registered cycle. Rooms with a row `$2A` floor and row `$25` furniture therefore change only **4** of the **5** row `$25` colours.

Menus, conversations, the status screen, and Use-on targeting run their own frame loops, so the cycles pause under them. Format: `docs/reverse-engineering/frontend.md`.

### Screen flash

Scripts choose a flash by writing word `$1FF8`. `$81:8877` runs once per location frame, before the colour cycles and scripts, so a script’s write shows on the next frame. It handles only the first case that applies:

| `$1FF8` | Effect on that frame |
| --- | --- |
| Negative (bit **15**) | Removes the colour. Clears bits **0**, **1**, and **15**; bit **2** stays, so a red pulse resumes on the next frame. |
| Bit **0** | Darkens: subtracts **5** from red, green, and blue. Clears bit **0**. |
| Bit **1** | White flash: adds the same level to red, green, and blue. Clears bit **1** when the phase reaches `$180`. |
| Bit **2** | Red pulse: adds a level to red only. Never ends by itself. |
| **0** | Nothing changes. The last colour stays, so a darkened room stays dark until another effect replaces it. |

Colour channels run **0**–**31** and stop at those limits. The level comes from the wave table at `$80:D399`, read at phase `$1FFA`; the location loop runs with data bank `$80`. The phase moves first, by `$40` for white and `$10` for red, and keeps its low **9** bits. White is `wave / 8 - 1`, red is `wave / 16 - 1`, never below **0**.

`$81:8861` clears the word and sets phase `$180` on every location load. From there a white flash lasts **8** frames with levels **1**, **7**, **12**, **15**, **12**, **7**, **1**, **0**. A red pulse repeats every **32** frames and peaks at **7** on frame **16**. The phase is kept in `$1FFA` between effects. A white flash started after a red pulse whose phase is not a multiple of `$40` never reaches `$180`, so it repeats until a script clears it.

Only the floor, the furniture, and the backdrop change (`$2131` = `$E3` or `$23`). Objects, windows, and the pointer keep their colours. The darken value also asks for half brightness, but the hardware ignores that here: `$81:AAE8` selects the sub-screen as the colour source and the sub-screen is empty (`$01DC` is **0** from `$81:B020`), so the fixed colour is used without halving.

Opening a conversation (`$80:92EF`) or the status screen (`$80:EA7E`) removes the colour through `$81:886A` and keeps the word and phase. Those screens run their own frame loops, so the flash waits. Afterwards a white flash or red pulse continues; a darkened room comes back at normal brightness.

Natives `$81` (`$80:D599`, another red pulse) and `$2D` (`$80:F8F1`, moves the window layer to the sub-screen) also touch these registers. None of the **936** scripts calls either.

## Objects and scenery

Only the **second** furniture list can hide an object. `$81:A117` draws the floor and the first list without background priority, clears the depth table (`$81:902D`), then draws the second list with priority bit `$2000`. Its depths stay at `$7F:0C00`, three words per 8×8 cell, deepest first, with `$FFFF` for an empty entry. A cell keeps its **3** front tiles; a fourth pushes the deepest one out (`$81:92A5`).

`$80:B1DB` draws each object. The top left of its picture, in room pixels, is `($0600 + Y - X - 2 * width) >> 2` and `($0C00 - (X + Y) / 2 - Z - 2 * height) >> 2`, in fine units. The object depth is `(X + Y) / 2` (`$0F4C`) shifted right by **2**, the same scale as furniture depth. Height does not change it.

The object's depth mode `$141C` picks the rule (`$80:B281`):

| Mode | Drawn |
| --- | --- |
| **0** | Cell by cell (`$80:B2EB`). A tile with a depth **below** the object's hides it. A tile of equal or higher depth is behind it |
| Positive | Behind every opaque pixel of the second list |
| Negative | In front of all scenery |

Hiding is per pixel: the object shows through colour 0 of a covering tile. Actor flag bits `$C0` set the mode when an actor is placed (`$80:A1D2`, `$80:A2C9`, `$80:A3A2`, `$80:E4BD`): `$80` gives **1**, `$40` gives `$8000`, and both give `$8001`. An object made without an actor starts at **0** (`$80:A7C2`). Native `$B2` (`$80:D13D`) keeps the bits of `$7FFE` and ORs its argument. Native `$A3` (`$80:D14B`) returns the mode AND `$8001`.

Each draw also clears and rewrites two bits of the object's flags (`$1474`):

- `$0800`: a cell of a mode **0** picture has scenery behind the object, or the picture is off the screen. It is off when its left edge is at screen X **248** or more, its top edge is at **216** or more, or its right or bottom edge plus **8** is negative.
- `$0200`: the mode is negative, or some cell has all its tiles behind the object and no cell has all of them in front.

Native `$49` (`$80:D0A3`) fixes the depth mode of a dead body or of the Freeze ice from those bits. With `$0800` set it does nothing. Otherwise it keeps the bits of `$7FFE` and ORs `$8001` when `$0200` is set, or **1** when it is clear.

### Object order

`$80:AF89` keeps one list of objects, back to front (`$14CE`), and sorts it a little each frame. A new object joins at the front. One pass goes from the front pair to the back pair. Unless there are only **2** objects, a second pass goes from the second pair at the back to the front pair. A pair swaps when the back object's `$0F4C` is lower than the front object's, so equal depths keep their order.

**100** pictures name a side in the low **3** bits of their first cell (`$0FA4`) and a signed offset in the byte before the picture, times **4** (`$0FFC`). The offset is added to that object's depth in a pair when the other object is on that side (`$80:B032`, `$80:B07A`). If both have a side, only the front object's counts.

| Side | The other object has | Equal counts when the object with the side is |
| --- | --- | --- |
| **1** | lower Y | at the back |
| **2** | lower X | at the back |
| **3** | higher X | at the front |
| **4** | higher Y | at the front |

The object nearest the front owns each pixel it paints, even where scenery then hides it, so nothing further back shows there.

### Not verified

- **Sprite limits.** The cartridge covers objects with extra sprites, so a crowded screen can run out of its **128** and leave parts undrawn. The port has no limit. Those extra sprites also cover the empty pixels of a picture, which can only matter for an always-in-front object standing behind it.
- **Stacked tile colours.** `$81:9340` stores one palette for a whole cell, the front tile's. The port colours each stacked tile with its own palette. The first list also counts the floor as one of its **3** tiles; the port does not limit that list.

## Isometric projection

Furniture and occupancy live in **drawing space** (byte XYZ on the drawing). Jake and volumes live in **location space** (uint16 XYZ on the location record). Both are isometric `(x, y, z)` on the same axes; they are different unit systems in the ROM. Map each to **room pixels** — one pixel space for the cropped room image. Do not keep BG-scroll registers or packed tilemap words as runtime state.

Drawing → pixels before the object hotspot (in-range bytes, no 16-bit wrap):

```
px = 4 * (y - x) + 384
py = 768 - 2 * (x + y) - 8 * z
```

Location → pixels (Jake’s feet in that same room-pixel space). Drawing XY is location XY `>> 2` and drawing Z is location Z `>> 3`, so the furniture formula becomes:

```
px = (y - x) + 384
py = 768 - (x + y) / 2 - z
```

Magic Shop first wall `(172, 104, 8)` → `(112, 152)` before the object-def hotspot. Type bits 13–14 and z bit 7 sign-extend drawing XYZ.

Object definitions store a hotspot and per-part offsets as 8×8 tile steps. After the camera transpose, a column step moves 8 pixels in Y and a row step moves 8 pixels in X. Apply those after the foot projection. A flipped object subtracts the part row step. A combined part-and-object flip subtracts each graphic row step. Occupancy cells use the floor pixel mapping in the occupancy section, not these furniture formulas.

## Walk collision

`$81:8756` builds the static collision volumes when a location loads. The occupancy floor grid is not that list.

The fixed volumes come from two sources:

1. Location collision AABBs. Each box is inclusive low/high XYZ in location units.
2. Furniture boxes from both drawing lists. Skip an object when drawing X, Y, or Z is negative (type bits 13–14 or Z bit 7). Place each type box at `(drawingX << 2, drawingY << 2, drawingZ << 3)`. Starts are signed; sizes are unsigned and add to the start. An X-flipped object swaps the box's X and Y starts and sizes, but the object keeps its own X and Y (`$81:8587`).

Solid objects are a second list. `$81:8799` rebuilds it once a frame, before anything moves, from every object with flag `$0100` and a current action box taller than **0**. The box is the current action's, at the object's place. Every probe searches both lists and keeps the highest offered height (`$81:86E5`). An object never blocks itself, and Jake never blocks a hired runner (`$81:8686`). A closed door is such an object: script **173** sets flag `$0100` and starts the closed action, and opening it starts an action whose box stands beside the doorway.

Script-trigger boxes and exit boxes enter the same list, but they do not block walking. `$80:8000` tests Jake’s coarse point against those boxes separately. Door loads use the exit list; see the door section below.

Each walker has a box from the current action record (`$80:A912`): signed X/Y offsets and an unsigned height. Jake is kind `$0B`. Idle action **0** (`$8C:88D8`) and walk action **2** (`$8C:88F8`) both use offsets X/Y `(-2, +4)` and height **24**. At coarse position `(x, y, z)` the walker occupies `[x-2, x+4] × [y-2, y+4] × [z, z+24]`.

`$80:00B2` and the other edge probes convert fine XYZ to coarse (`>> 2`), add those offsets, and search the collision cells of the leading edge. A cell is 64 location units on X and Y. A volume overlaps the walker when the three axes all overlap, inclusive. The offered height is `volumeTop - walkerBottom`. `$81:85FE` keeps the highest offered height among blocking volumes. Script and exit volumes are ignored unless the walker’s class bits are **3**. For those hired runners, a volume that holds the walker’s own point offers height `$40`, so it blocks. On arrival `$80:A32C` sets class **3** on every party member except Jake. On hire `$80:A1EE` does the reverse: it sets class **3** only when the group tail is **0**, which is Jake waking in the new-game morgue (flags `$1474` **`$A363`**). A runner hired later has no class until the next room, so exits do not hold them and Jake blocks them. The point test leaves out a box’s high X and Y edges (`$81:8656`-`$81:866A`) and the exit test includes them, so Jake can still leave the morgue: he enters the exit box over a high edge, and is stopped at a low one.

`$80:AAB3` applies velocity X, then Y. After an axis move, a free edge keeps the new coordinate. An offered height below **5** is a step: Z rises by `height * 4`. An offered height of **5** or more reverts that axis.

Height comes last. With flag `$0020`, velocity Z drops by **1** each frame, and then it is added to fine Z. A result below `$0100` is dropped and velocity Z becomes **0**. With flag `$0040` the same happens when any of the four corner cells (`$80:82BC`) offers a height above **0**. An object that starts **7** fine units up is at **6**, **4**, **1**, **1**, and **0** on the next frames. A step up also clears velocity Z.

Jake has no movement of his own. `$80:DE91` only writes his X and Y velocity from the pad, and `$80:AF51` moves him with every other object. His kind flags are `$A368`, so he collides, falls, and is solid.

New-game morgue spawn `(396, 476, 64)` sits outside every morgue wall and furniture box. Magic Shop spawn `(602, 449, 64)` is likewise free. Format: `docs/reverse-engineering/collision.md`.

## Line of sight

`$81:A25F` walks the header sight list. An empty list is clear. Collision AABBs and occupancy floor cells are not sight walls.

Each sight record is `(x0, y0, unused, x1, y1, height)` in location units. The unused word is skipped. Positions are coarse (`fine >> 2`). The eye is `z + boxHeight/2 + boxHeight/4`. Jake’s idle height **24** puts the eye **18** above his feet.

A wall is tested only when it overlaps the line’s XY bounding box. In plan view the line must pass between the wall corners, using cell distances (`coord >> 2`) and 8×8 products of those distances with the line’s cell spans. The meeting edge is Y when the near X edge lies behind the viewer, X when the near Y edge does, otherwise Y when the sight-list cursor after that record is at least the product of the near-Y cell distance and the X span. The line height at that edge is the eye plus or minus `(wallHeight - eye) * span / edgeDistance`, using the low bytes of those values. A wall lower than the eye takes one more off, because `$81:A64A` clears carry before its `SBC`. An edge distance of **0** divides to `$FFFF`. At or above the target’s top the shot is blocked. Below the target’s bottom the wall is skipped. A hit inside the target box is clear, and a gap smaller than half the target height marks a low wall.

The new-game morgue has one sight wall `(463, 380)`–`(466, 515)` height **123**. From spawn `(396, 476)`, a target at `(450, 476)` is clear and a target at `(500, 476)` is blocked. Magic Shop drawing **50** has an empty sight list.

## Walk and facing

Jake’s runtime position is fine: location spawn `<< 2`. Walk collision still uses the coarse point `fine >> 2`. Eight isometric directions, 3–4 fine units per frame. Screen-up is into the scene `(+x, +y)`. Screen-down is `(-x, -y)`. Cardinal D-pad maps to iso diagonals; diagonal D-pad maps to iso cardinals (the floor is rotated 45° from the keys). Opposite keys cancel. New-game `$70:1FFD` is `$00`. `$80:DE91` reads the pad, subtracts that option byte twice when the mapped direction is below `$10`, then `$80:DEF1` / `$80:DF03` supply the step and `$80:DF15` maps the pad nibble. The table below is that default mapping. Options labels follow `$81:E407`: bit 0 clear shows `CONTROL TYPE B`, bit 0 set shows `CONTROL TYPE A`.

| D-pad | Facing | Fine step |
| --- | --- | --- |
| Up | 1 | `(+3, +3)` |
| Down | 5 | `(-3, -3)` |
| Right | 7 | `(-3, +3)` |
| Left | 3 | `(+3, -3)` |
| Up+Right | 0 | `(0, +4)` |
| Up+Left | 2 | `(+4, 0)` |
| Down+Right | 6 | `(-4, 0)` |
| Down+Left | 4 | `(0, -4)` |

Facing `2 / 3 / 4` is drawn X-flipped. The step becomes Jake’s velocity; see Walk collision.

## Actor graphics

`$80:A7C2` zeros the current action and facing. A script then starts an action with `$80:A912`; until it does, nothing is drawn. The host draws the current frame of the object’s current action and facing. Frame stepping is under Actor motion and waits.

`$80:B8AF` skips an object when flag `$0080` is set or its picture word `$7E:3F5C` is **0**. Placement and native `$AE` clear that word, and only a frame advance writes it, so a halted object also waits for its first frame. The action glove, crosshair, and spell glove skip an object with no started action (`$80:BC8E` tests `$10AC`), but flag `$0080` does not stop them. In the new-game morgue two `JAKE` objects, Tickets, Torn Paper, a Credstick, and a Heavy Dude stay hidden after the opening.

A facing with direction offset **0** has no picture and is not drawn. New-game morgue Wooden Door kind **24** only has idle frames for facing **5**; its script sets that facing. Colour index **0** is transparent. The picture’s layout width and height place the sprite on the object’s feet:

```
left = footX - (width  * 2 >> 2)
top  = footY - (height * 2 >> 2)
```

Jake idle facing **0** is a **16×46** picture, palette row **2**. New-game facing **2** uses the same tiles, X-flipped. The morgue Mortician and the other placed kinds are drawn the same way. Format: `docs/reverse-engineering/actor-graphics.md`.

## Location frame

`$80:962E` runs one frame of a room in this order:

1. Flash, colour cycles, and the pad (`$81:8877`, `$81:8076`, `$80:9D9D`).
2. An open pointer moves and looks for a target (`$80:BE3D`), then the glove buttons act on it (`$80:BF0B`).
3. The scripts run, newest first (`$80:C1B3`). Jake’s control is one of them: script **473** calls `$80:DFDE`, which reads the pad and sets his speed. A room starts its hired runners first, last one leading, then Jake, then its own actors (`$80:A287`, `$80:A343`), so the actors’ scripts run before Jake’s and the runners’ after.
4. The script boxes and exits are tested (`$80:8000`).
5. A requested scene, Matrix run, or room change starts (`$80:CC1B`).
6. The shake of a hit sets Jake’s speed (`$80:DE5E`).
7. Everyone moves, Jake included, from the front of the draw list to the back. Then every action advances (`$80:AF51`).
8. The party trail (`$80:BAA5`), then the camera (`$81:8C2E`, `$81:8A91`).
9. Objects are sorted and drawn (`$80:B8AF`), notices count down (`$80:FEDE`), and the Cortex bomb ticks (`$80:E23A`).

An exit or a scene goes back to step 1, so nobody moves in that frame. Scripts therefore see everyone where the last frame left them.

### What a window holds up

The menu loop (`$80:A676`), the button wait (`$80:F91D`), the greeting count (`$80:940C`), and the target waits (`$80:9BC6`, `$80:9B65`) each have their own loop of one frame wait (`$81:B05D`) and one pad read (`$80:9D9D`). The target waits also move the glove (`$80:BE3D`). Nothing else of the room’s frame runs in them: no scripts, movement, actions, camera, notice counts, speech, flash, colour cycles, or bomb. Every object keeps its position and its picture. Only the vertical blank goes on (`$80:C121`): uploads, the pad, and the brightness fade (`$81:B08D`). Music and effects play on, because the sound processor runs them.

The window belongs to the step that opened it, and that step waits for it. The action list and its talk hold up step 2. Status, the party sheet, and the unarmed and no-spell windows hold up Jake’s turn in step 3. A window from a script holds up that script’s turn. When it closes, the same frame goes on from there, so the scripts that were still to come get their turn, and those that had theirs do not get another. The closing button is used up (`$80:A7AF`), but held directions still count.

### New scripts

A script started in step 3 or 4 first runs on the next frame. That covers the listed script of a box, the script of a new object, and a spell (`$80:8EDA`).

## Doors

`$80:962E` runs `$80:8000` after the scripts and before anyone moves. `$80:8000` reads Jake’s fine XYZ, shifts each axis `>> 2`, and tests that coarse point against the script list, then the exit list. A box contains the point when every axis is inside the inclusive low/high words. When the player slot `$0CDE` is negative, the test is skipped. Each matching script-trigger box starts its listed script through `$80:C31A`. Every match starts, in list order, and a script match does not end the frame. Standing in the box starts that script again on the next frame. The first matching exit wins. A match calls `$80:A44C` with the destination location id and skips the rest of that frame. When a scene was requested in the same frame, the exit’s room loads first, and the scene returns to it (`$7E:2DE2`).

Header **1** lists script **622** in box `(658, 408, 76)`–`(675, 434, 129)`. Location **1** spawn `(650, 421, 87)` is outside that box. Script **622** calls helper **270** with **`$E8`**. New-game party tail **0** skips the notice path, and helper **270** calls native `$56` with **`$E8`**, which requests location **232**.

`$80:A44C` stores the new location, loads that header’s drawing, places Jake at the location-table spawn and facing, places the camera at that spawn, and rebuilds the walk volumes. Destination spawn sits outside every exit of the new room, so the next frame does not bounce back through the door. The fade is described under Room changes. The `$81:8BD9` camera jump is display work.

New-game morgue spawn `(396, 476, 64)` is outside the door. Walking into `(554, 381, 64)`–`(568, 387, 96)` loads location **31**. From location **31**, the return box `(606, 446, 64)`–`(625, 451, 103)` loads location **18**. Location-table entries **472** and **478** have no header. Locations **52**, **53**, and **54** name **478**; a destination with no header is not loaded.

### Elevators

Two buildings have a pair of elevators, one that only goes up and one that only goes down. Each car has a floor, **1**–**7**, and a direction in the saved script words (`$7E:3BBB`), which both buildings share. New-game script **435** sets them.

| Car | Floor word | Direction word | Call bit | Open bit |
| --- | --- | --- | --- | --- |
| Up | **16** (`$20`), new game **3** | **18** (`$24`), new game **1** | `$01` | `$40` |
| Down | **17** (`$22`), new game **7** | **19** (`$26`), new game **0** | `$02` | `$80` |

The bits are record flags of actor **832** (`$16C0`) in the first building and **854** (`$175A`) in the second, read with `$80:CAFB` and written with `$80:CB83` and `$80:CB9B`.

- **The car moves by itself.** The floor display runs helper script **10**. It clears the open bit, moves the car one floor as the room starts, and looks at the open bit after **5** frames. While that bit is clear it moves the car one floor more and waits **60** frames, or **85** when bit **0** of a random number (`$80:C530`) is set. At floor **1** the direction turns to up (`$80:CBE9`), at **7** to down (`$80:CBF6`).
- **The door opens for its own floor.** Door helper **699** compares the floor word with the low **3** record bits of the door, and the direction word with its own direction. It also needs the call bit or the door's record bit `$20`. Opening sets `$20`, so a door that opened once needs no call again, and sets the open bit, which holds the car there.
- **Calls.** Entering a hall of the first building calls the down car (script **466**, helper **111**). The up car is called from the building's computers, after the Matrix (scripts **579**, **587**, **591**, and **600**, helper **252**).
- **The ride.** The trigger behind the door clears the bits of actor **832** and requests the scene with the floor word minus **1** as its argument. Script **930** goes up from floors **2**, **3**, **4**, **5** to **356**, **363**, **370**, **376**, scene **3**. Script **547** goes down from **3**, **4**, **5**, **6**, **7** to **462**, **357**, **364**, **371**, **377**, scene **4**. Riding up from floor **2** also raises progress to **6** (`$80:CC74`). The floor word is not changed by the ride. The next hall's display moves it on.
- **Dead doors.** The up door of the top floor (locations **375**–**377**, actor **738**) and the down door of the ground floor (location **462**, actor **724**) run script **184**: a closed, solid door with no helper. The trigger behind the top one is still script **930**, but nobody can reach it. Word **16** passes **5** there like any other floor.

Checked in Mesen. Jake arrives at **376** with word **16** at **5**, and it goes on **6, 7, 6, 5, 4, 3, 2, 1, 2**. Held against the closed door, he stops at Y **522**, and the trigger starts at **526**.

### Room changes

Brightness runs from **0** to **15** and covers the whole picture: scenery, objects, windows, and border (`$01D8`, sent to the screen at `$80:C155`). `$81:B068` stores a signed step at `$01E2` and its absolute value plus **8** in the timer `$01E4`. Each vertical blank of a room drops the timer (`$81:B08D`). At **0** the brightness moves by one and the timer restarts at the absolute step. One step past the end stops the fade.

1. `$80:A44C` starts step **−2** (`$80:A467`). Nothing moves from here on, because the loader has control. The first darker frame is the **10**th.
2. When the new room's tiles are unpacked, `$81:B079` cuts to black, however far the fade has come (`$80:A4A9`). A quick room cuts from brightness **14**; a slow one has been dark for a while.
3. The rest loads in the dark. Near its end step **2** starts (`$80:A560`) and the room runs at once. So it plays **9** frames in the dark, shows brightness **1** on the **10**th, and is fully lit on the **38**th. Scripts, movement, and buttons all work during that time.

A room reached from a scene or a Matrix run starts from black (`$80:CC28`, `$81:B04D`), so steps 1 and 2 show nothing. So does the first room after the start menu. A room asked for by native `$56` (`$1D05` = `$7FFF`) fades like a door.

**Music.** The old song fades toward volume **0** from step 1 (`$81:EF55`) when room music is off, when a fight is on, or when the header names another song than the current one (`$80:A474`-`$80:A493`). `$81:EF08` then stops it in the dark, loads the next song, and raises the volume again. That call also comes for mode **0**, so the effects are heard again when room music is off. A room that keeps its song changes nothing.

**Load times.** The cartridge takes a fixed time for each room header. The port uses times recorded in Mesen for all **189** headers that a location uses (`RoomLoadTimes`): **6** to **104** frames until the cut, then **10** to **79** black ones. A new song adds its own time:

| Mode | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Frames | 0 | 6 | 12 | 9 | 8 | 11 | 10 | 8 | 2 | 3 | 2 | 2 | 18 | 1 |

Location **31** takes **10** and **20** frames with song **7**. Location **73** takes **104** and, with its song kept, **42** (recordings vary by one frame). Loading the game's sounds after the start menu adds **108** black frames before the room (`$81:EF24`). To record one, write the location to `$2DE2` and `$7FFF` to `$1D05`: `mesen_record.py --state 2 --frames 200 --poke 2DE2=0049@5 --poke 1D05=7FFF@5 --watch b=01D8 --watch step=01E2`.

## Camera

The playfield is **256×224**. `$80:A3F1` places the camera from spawn XY, `$81:8A05` clamps it to the header camera box, then Z lifts the view. `$81:8C2E` follows Jake after everyone has moved. The distance to its aim is rounded down to a multiple of **8**, and the speed is a quarter of that, capped at **32** and rounded down to a multiple of **4**. So the camera rests while the aim is **0**–**15** units ahead, but any distance the other way moves it by at least **4**. The header camera box changes the aim only when a limit cuts it off; then the aim is also rounded to the box’s own grid (`$81:8A6D`). With no player placed, the camera keeps its speed, which a room load leaves at **0** (`$81:8BD9`). `$81:8A91` applies that speed and clamps camera X to `0`…`$0800` and camera Y to `0`…`$047C`. Camera units are **4** per pixel.

The screen shows the room from pixel `(cameraX >> 2, (cameraY >> 2) + 1)` (`$81:89DA`; the first visible line is scanline **1**). New-game morgue spawn therefore crops at room pixel `(328, 148)`. Objects and the pointer’s hit test use the same camera with no other shift, so a target lies on the object as drawn. Follow Jake’s feet; clamp the crop to the rendered image. No BG scroll registers, no per-register sprite position.

The host shows the current location’s floor and furniture in that 256×224 window and moves the window with Jake. A door load recomposes that drawing and places the camera at the destination spawn. Jake and the placed objects draw the current frame of their action; see Actor graphics.

## Pointer

The action pointer is the yellow glove. `$80:BC37` opens it over Jake, `$80:BE3D` moves it, and `$80:BC8E` hit-tests drawn objects. `$80:BC82` closes it. Format: `docs/reverse-engineering/pointer.md`.

The pointer position is a screen pixel in the 256×224 playfield, kept in 1/256 pixels. `$80:BE3D` keeps X in **3**…**239** and Y in **3**…**206**. While a direction is held, that axis gains `$30` of speed each frame (`ADC #$2F` runs with carry set), up to `$0300`, or 3 pixels a frame. Turning round starts again from rest, and a released axis stops at once. Right wins over left, and down over up. `$80:BC06` places the pointer over Jake from camera and Jake’s fine XYZ.

While any pointer is open the pad moves only the pointer: `$80:DFDE` branches to `$80:E0F5`, so Jake stands still and turns to face the pointer (`$80:DF35`). The pointer starts to move, and to look for a target, on the frame after it opens. A held direction lets go of the target. With no direction held, the pointer stays on a target that moves (`$80:BE08`): it keeps the offset it had when it first touched the object, and lets go when that would put either axis at **255** or beyond.

The three pictures are 16×16 with their top-left corner at the pointer pixel: crosshair `$8D:FB8A`, action glove `$8D:FC0A`, spell glove `$8D:FC8A`. They use the sprite colours Jake is drawn with (`$80:B8B9`), row **2** in play.

When no direction is held, `$80:BC8E` walks the draw list (`$14CE`, see Object order) from the front, so a closed fridge door is found before the Slap Patch inside it. An object is offered when it has a current action, its kind has a name, and the pointer is not the action glove on kind **11**. The hit uses the object’s projected screen point, the idle or current action box, and the pointer pixel. Projection bases are `$0600` / `$0C00` for the action glove and spell glove, and `$05E4` / `$0BE8` for the crosshair. The first hit wins. The lower-right tag shows that kind’s name. Kind **11** is Jake; the action glove and the weapon crosshair do not offer him. The spell glove, spell aim, or a script choice can offer Jake.

A newly pressed B, L, or R with the pointer closed opens the action glove (`$80:DFDE`). A newly pressed A opens the weapon crosshair when Jake’s weapon object is not `$FFFF`; otherwise the cartridge prints `You are not armed yet!` (text number **3**) and leaves the pointer closed. A newly pressed X opens the spell glove when a spell is selected (`$7E:3C13`); otherwise the cartridge prints `No spell selected!` and leaves the pointer closed. New-game Jake has no weapon object and no selected spell. With the action glove open, A or X closes it. With the crosshair or spell glove open, B, L, or R closes it. A direction while the pointer is closed walks Jake.

`$80:DFDE` reads Select, Start, and Y before the glove buttons. Newly pressed Select opens party status (`$80:ED06`). Newly pressed Start opens the status screen (`$80:EA53`). Newly pressed Y opens that same status screen on the items entry (`$80:EA58`). Status and the magic list are described below.

### Menus

Every in-game menu runs one loop (`$80:A654`): the action list, the talk menu and its Ask list, Yes or No, sleep and save slots, phone numbers, the status menu with its item and magic lists, and the karma screens. The start menu has its own.

- **Cursor.** Down stops at the last row and Up at the first (`$80:A6BD`-`$80:A6D9`); nothing wraps. Down wins when both are pressed. The cursor starts on the first row, except that a karma list keeps its row after a raise (`$80:A645`).
- **Repeat.** `$1DBD` counts the frames Up or Down is held, from **0** when the menu opens. On the **20th** the cursor moves, and then again every frame until the button is let go (`$80:A683`-`$80:A6A4`).
- **Pages.** The caller gives the rows per page: action list **8**, talk menu **3**, Ask **9**, Yes or No **2**, sleep and save slots **3**, phone **5**, status menu **7**, items, weapons, and armour **6**, magic **7**, karma categories **4**, karma lists **7**. Newly pressed L goes to the first row of the page before, and R to the first row of the next page; without such a page they do nothing (`$80:A6E0`-`$80:A706`).
- **Action list.** L and R do not turn pages there (`$80:A632` sets `$1DC3`). L chooses Examine at once, and R chooses Pickup, Open, or Close, whichever comes first in the list (buttons in `$1F9E`, `$80:A748`).
- **Ending.** Newly pressed Select cancels and comes first. Newly pressed B, Y, Start, A, or X confirms (mask `$D0C0`), before any move on that frame.
- **Sound.** Confirming any row, Exit included, plays effect offset `$4C` at level `$40`, centred, on voices **3** (`$80:A792`). Cancelling and moving the cursor are silent: the move loads offset `$4A` but never plays it (`$80:A725`).

## Host keyboard

The host maps the SNES pad onto the keyboard. **P** is the host's own pause, which the cartridge does not have: it stops the game and the sound on any screen, shows a `Paused` tag, and P goes on from the same frame. Buttons pressed during the pause do nothing. Arrow keys do what the D-pad does: walk Jake, move an open pointer, or move a menu selection. The mouse does nothing and its arrow is hidden. Escape cancels a menu and otherwise quits.

| SNES | Keyboard |
| --- | --- |
| L | Q |
| R | W |
| Y | Z |
| X | X |
| A | S |
| B | A |
| Select | E |
| Start | D |
| D-pad | Arrow keys |

With the action glove open, A lists the actions of the hit object, Q examines it, and W picks up, opens, or closes it. S or X closes the glove. With the crosshair open, S fires, and A, Q, or W closes the crosshair. With the spell glove open, X casts, and A, Q, or W closes the glove. Q, W, E, and D held together reset the game (see Frontend). When choosing a target for an item, a spell, or an order, A, S, X, or Z accepts. Summon spirit also accepts held S.

## Actions

`$80:BF0B` acts on the pointer hit. The object’s waiting script, or a child script it is waiting on, must accept glove actions (`$80:BFCB` mask `$67F2`). An object with no script does nothing, near or far. Jake must be near: fine `|dx| + |dy|` below **161** and `|dz|` below **129** (`$80:BF53`). A far object prints `Too far away.` and closes the glove. Notice and script text use text numbers from `$80:D980`, not sequential line indices. Text number **0** is `Too far away.` Window cells and wrap: the Windows and text section.

The three glove buttons differ (`$80:BFD1`), and B wins over L, and L over R:

- **B** opens the action list. It also works on a far object whose wait mask holds any of `$6002` (Talk, Target, Move to), and then lists only the actions in `$6682`.
- **L** delivers Examine (`$80`) at once, if the script accepts it.
- **R** delivers Pickup, Open, or Close at once: the mask and `$0610`. When that is exactly `$0600`, which means Cast spell, it delivers nothing.

The pointer closes after any of these, including Exit (`$80:C034`). If the script accepts no glove action, nothing happens and the pointer stays open.

The action list is built by `$80:996E`. The list always starts with **Exit**. Remaining rows follow the wait mask, in order: Examine (`$80`), Pickup (`$10`), Talk (`$02`), Buy (`$20`), Give (`$40`), Use (`$100`), Cast spell when both `$200` and `$400` are set, otherwise Open (`$200`) and Close (`$400`), then Target (`$2000`) and Move to (`$4000`). Choosing a row other than Talk delivers that action bit to the waiting script. Talk reads the object dialog word (`$80:BFF1`). A nonzero dialog opens that conversation immediately. Dialog **0** delivers Talk to the script, which may then open a conversation itself.

New-game morgue Fridge Door actor **688** runs script **320** and waits Open (`$0200`), so the action list is **Exit**, **Open**. Morgue items such as Scalpel actor **188** call script **682**, which waits Examine (`$80`) and Pickup (`$10`). Examine prints that item’s text-number notice, including `It's a very sharp instrument.`

New-game morgue actor **290** runs script **822**. Actor **292** runs script **632**. Both start with record flags **0**. Script **632** plays the opening, then sets actor **290** record bit **7**. Script **822** waits for that bit. A wait whose mask is **0** ends on the next frame (`$80:C399`). After that opening both scripts set their own record bit **0** and wait timer. On that first visit the pointer does not offer Talk, and walking up to them does not start the flee.

Talk and the zombie flee belong to a later visit, after those record bits are already set and the location scripts start again. Distance is native `$0A`: `max(|dx|,|dy|) >> 2` on fine coordinates. If Jake’s alternate portrait is clear, actor **292** waits until that distance is at most **80**, prints `Oh no! The zombie!!`, sets actor **290** record bit **2**, and both morticians leave. Actor **290** prints `Eeeeek!` after that bit. If the alternate portrait is set, actor **290** waits Talk and opens dialog **78**. Actor **292** waits Talk only after Jake is within distance **80**, then opens dialog **79**, **80**, or **77**. Dialog word **0** delivers Talk to the script, which then opens the conversation. Actor **138** Shades runs script **403**; Use toggles `$7E:3C17`. Format: `docs/reverse-engineering/scripts.md`.

Morgue actor **429** runs script **435**. That script waits until its record bit **`$80`** is set, then prints notices `Oh, Ooooh my head.`, `My brain feels burnt...`, and `Where am I? Who am I?`. It then calls native `$78` with kind **11**, coarse `(358, 501, 64)`, facing **6**, actor-table offset **`$08B2`**, and health **50**, waits **1** frame, and removes itself. That call places Jake as the first party member. After those notices the party is Jake alone. Until then there is no player object: new game writes party tail `$7E:2DE6` as `$FFFE` (`$80:9590`), and location load writes `$FFFF` to `$0CDE` and places nobody while that tail is negative (`$80:A287`). The body on the floor is actor **429**, kind **37**. The header tests are skipped (`$80:8000`), and the pad does nothing, because walking and the Start, Select, and menu buttons are read by native `$CF` (`$80:DFDE`), which Jake’s own script **473** calls.

## Conversations

`$80:92EF` opens a conversation. The greeting line (`$FF`) plays first, once the portraits are open (see Portraits under Windows and text), and stays **61** frames. The menu (`$80:918D`) lists **Exit**, **Talk**, and **Ask about..**. Exit or Select cancel ends the conversation. Talk plays key `$FE`. Ask about lists every known keyword (`$80:91C0`); an empty list returns to the menu. A chosen keyword plays that key when the tree has it. A missing key, the greeting included, plays **Default** (`$FD`) in full: its line, its keywords, and its script (`$80:9183`-`$80:918A`). The text window is cleared before each lookup (`$80:9129`), so a missing Default leaves it empty, and the talk goes on. Only dialogs **75** and **76** have no entries at all; every other dialog has all three of `$FF`, `$FE`, and `$FD`.

An entry script runs once, alone, right after its line is shown (`$80:9173`-`$80:917F`, `$80:C19A`), until it ends or first waits for frames. Menus and button waits inside it finish within that run. A script that does wait for frames stands still until the talk is over, and then goes on as a script of the room.

Native `$7F` (`$80:CD9F`) only writes `$FFFF` to `$1D7F`; it closes nothing itself. Talk clears that word as it opens (`$80:92F3`) and reads it after the script of a Talk or Ask entry (`$80:943E`, `$80:944B`), and after each choice in the talk menu (`$80:941B`). A greeting script that sets it therefore still gets its **61** frames and the menu, and then any choice ends the talk. Select in the talk menu or the Ask list sets the same word. Status clears it (`$80:EAEB`) and reads it after a held item’s script (`$80:E512`) and after each page (`$80:ECAD`). Whatever a script does between `$7F` and its end or first wait therefore happens before the window closes and before the script that opened the talk goes on. Hire helper **354** ends talk, then ORs actor **744** record bit **`$80`**.

`$80:9123` finds the entry, learns that entry’s keyword ids into Jake’s sorted list (`$80:9159`), shows the line (`$80:916E`), then runs the entry script when flag bit 7 is set (`$80:917C`). The script therefore already finds the keywords known. The optional word Osteoclave called `mysteryWord` is that script index. Keyword names are the first 64 dialogue lines. Format: `docs/reverse-engineering/huffman-text.md`, `docs/reverse-engineering/conversation-trees.md`, `docs/reverse-engineering/scripts.md`.

Native `$99` (`$80:92BD`) prints a text number in the conversation window. It takes one argument word and returns **0** bytes. `$80:92BD` resets that window’s cursor to the start, looks up the `$80:D980` pointer, and draws the decoded line.

Native `$D6` (`$80:92DE`) prints a text number from the current conversation cursor. It takes one argument word and returns **0** bytes. `$80:92DE` looks up the same `$80:D980` pointer and draws with `$80:FE33` without resetting the cursor, so the new text continues the line already on screen. Each text is wrapped by itself from that cursor (`$80:FB03`), so a line can break where one text ends and the next begins, even with no space there. Location **70** The King actor **82** opens dialog **92**. Talk is empty and runs script **195**. That script prints text number **`$E4`** with `$99`, then `$D6` with **`$D7`** `2,000` when Jake’s Negotiation is **1**, otherwise **`$D9`** `4,000`, then `$D6` with **`$E5`** ` nuyen will buy us insurance. You got the cash?`. New-game Negotiation is **0**, so Talk shows the **4,000** line.

Dialog **78** greeting is `Well that's one more file out of the way.` Talk is `Hey Larry, where's the little urn to ship number 8 in?` Default is `I can't talk to you and move my pen at the same time. Ask the other guy.`

## Windows and text

The game font is **142** one-bit 8×8 glyphs. Each glyph has a pixel width. Space is **6**. `|` (`$7C`) is a bold mark: it is not drawn, and each following character is one pixel wider until the end of that word; the mark itself takes one pixel. A word stays on the line only when it is narrower than the remaining pixels, so an exact fit wraps (`$80:FB97`). An empty word measures as **5**. A text longer than its window goes on from the window's first row (`$81:AE29`-`$81:AE37`); no text in the game is that long. Format: `docs/reverse-engineering/windows-and-font.md`.

A text printed straight after another, with no new place given, starts one cell (**8** pixels) further on when the first one ended inside a cell, and right behind it when it ended on a cell edge. `$81:AE84` adds **`$10`** to `$AB` when it sends off the last part-filled cell, and `$80:FD2F` then moves the pen by that `$AB`. The pen is kept in the window's words `$7E:20C0` (cell) and `$7E:20E0` (pixel). This shows in the karma notice, the counts after item and karma names, the `/` of health and magic points, and talk texts added by `$D6`. Recorded on the party sheet: `/` and one digit move the pen **28** pixels, `/` and three digits **32**.

The cells start one line above the picture: scanline **1** is the first one shown and the window layer never scrolls in a room (`$80:95AC` clears `$2112`). Cell row **1** is therefore picture lines **7**–**14**.

A window is placed in 8×8 cells. Left is clamped to **1** … **31 − columns** and top to **1** … **27 − rows** (`$80:F93D`-`$80:F96B`). Both are signed, so a negative one becomes **1**. The frame is two cells, so text width is `(columns − 2) × 8` pixels. Palette **0** is the blue menu frame. Palette **`$0400`** is the red speech frame. Palette **`$0800`** is the green message frame, used for Jake’s own words, item messages, and the name tag. The frame is a three-pixel rule (colour, white, colour) with drawn corners, from the tiles at `$95:F160`. Windows are opaque.

A notice (`$80:FE8B`) keeps left, top, columns, rows, palette, text, and remaining frames. The count drops at the end of each frame that reaches `$80:FEDE`, and the notice closes at **0**. A count that starts at **0** wraps and lasts **65536** frames. The loops that wait for a button, for a Use-on target, or in a menu, conversation, or status screen never reach that count, so every notice stands still under an open window. A script that wants its text read before a button wait gives it a count of **1**, as `Use on:` does: it stays up until the wait is over. At most **four** notices share the screen. A new notice takes the highest free slot. With none free, the notice with the fewest frames left closes, and the lowest slot loses a tie. The new window opens above the others either way. Windows that open with their own button wait (unarmed, no spell, harmless attack, save refused) are not notices and use none of the four slots. Talk (`$80:9310`), status (`$80:EA6E`), the party sheet (`$80:ED09`), and the karma screens (`$80:EE21`) close every notice as they open (`$80:FF43`).

A speech notice, palette `$0400`, also starts the voice: `$021E` is set to **30** (`$80:FE92`). At the end of each frame that counts notices it drops by **1**, and when a random word is below `$3333` one of effect-table offsets `$18`, `$1A`, and `$1C` plays, chosen at random, centered at level `$20` on voices **3** (`$80:FF06`-`$80:FF3D`).

The morgue opening prints `Brain burnt. They say some gang geeked him.` in a speech window at `(2,2)` size `21×4`. Too far away is `(2,2)` `12×3`. Not enough spell points is `(11,20)` `19×3`.

Talk (`$80:92EF`) opens the text window at `(1,1)` size `30×13` and the menu window at `(1,14)` size `30×13`. Talk text starts **84** pixels into the window interior, screen pixel **100**, and each line is **140** pixels wide (`$81:AD76`, `$81:ADD0`). The partner’s portrait is in the text window at `(26,27)` (`$80:905E`). Jake’s is in the menu window at `(166,132)` (`$80:9022`). The menu window is open during the greeting, before its rows appear. Jake’s portrait is dialog **`$4B`**, or **`$4C`** when the alternate portrait flag is set. The partner portrait comes from the talk record. Bit 7 of that record mirrors the partner. Talk menu rows start at interior column **2**, row **4**. Ask about lists keywords in a second window at `(6,15)` size `14×11`, **9** rows per page, with an arrow when more rows are above or below (`$80:91EE`, `$80:A5A4`).

### Portraits

The windows of a talk or of the status sheet appear at once. Their portraits open from the middle columns to both sides.

- **Talk opens** (`$80:8F3A`). Both portraits show **4** columns, then **6** more each frame, and all **64** on the **11**th frame (`$80:8EFE`, X from **2** by **3** to **32**). Then the greeting is printed.
- **Talk closes** (`$80:8F97`). X goes from **31** by **3** down to **4** over **10** frames, and the portraits are gone on the **11**th. The menu window goes on the **13**th frame and the game goes on with the **15**th.
- **Status opens** (`$80:E3FD`). The same **11** frames for the one portrait. The status menu, or the list that Y opens, comes only after them (`$80:EC51`), so buttons do nothing before.
- **Status closes** (`$80:ECBF`) through the routine of the talk, which changes the talk's window table at `$0144`, not the sheet's at `$1F5B`. So the portrait stays whole for **10** frames and then goes. The rest takes as long as a talk.

Before they open, the portraits are unpacked. In Mesen that took **10**–**13** frames for the **124** talks measured, and the port uses **13**. For a sheet it includes writing the text: **62** or **63** frames for Jake and **52** or **53** for each of the **12** hired runners. The port uses **62** and **53**.

The game stands still meanwhile, as in every window. Native `$8D` (`$80:9B2E`) would close and reopen the sheet's portrait, but no script calls it.

### Window order and other windows

The action list (`$80:996E`) opens at `(12,3)` size `11 × (rows+2)`.

A new window takes the slot above the last open one (`$80:F92D`, slot word `$0220`), so windows stack in the order they open. Opening status first closes every notice (`$80:EA6E`). The action list and notices of a held item therefore lie over the sheet. The same goes for a Yes or No question, a phone list, and a notice that a talk script opens: they lie over the talk windows, whose own menu shows no cursor until it is asked again (`$80:A78C`). The ask list has already closed by then (`$80:923D`).

The name tag (`$80:BDC5`-`$80:BDF9`) shows the name of the object under the pointer in a green window: `(text width + 24) >> 3` columns, **3** rows, left **30** minus the columns, top **23**. An object whose class bits (`$1474`) are both set uses the runner's own name from `$80:9705` instead of the kind name (`$80:BDA4`), so the Dwarf's tag reads `Norbert`. A runner gets those bits from the next room load, so the tag still shows the kind name in the room of the hire.

Start status (`$80:EA53`) asks for a sheet at `(2,2)` size `30×26`, which the limits above move to `(1,1)` (`$80:F949`), so it fills the inside of the room border. The portrait sits where a talk partner’s does (`$80:E463`). Attribute labels sit at column **1** and values at column **`$0A`**. Health and magic counts sit at column **`$0C`**. Karma, money, spell, weapon, and armour follow on rows **`$10`**, **`$12`**, **`$14`**, **`$15`**, and **`$16`**, with their values at column **`$0A`** too. Money has commas and ends with the nuyen sign, glyph **`$0D`** (`$80:FD99`). The armour row prints the rating, **0** without armour, and then the name (`$80:EA0B`-`$80:EA34`). The status menu is `(21,3)` size `8×9`.

### Not verified

- **Text speed.** The cartridge prints a line of talk over **2** to **14** frames, and the rows of the status sheet one after the other. The port shows them at once. The **61** frames of a greeting start after its text in both.

## Room border and health bar

A room is drawn inside a border (`$81:A96E`, style **0**). The outer **8** pixels are black, with a one-pixel grey line on the inner edge: picture lines **6** and **215**, columns **7** and **248**. The border covers objects and the pointer. Windows cover the health bar and never reach the border.

Jake’s health bar (`$81:AEDB`) is **3** cells high, on cell rows **1**–**3**. Its right end is fixed at column **30** and it grows to the left with his maximum health `$7E:3C00`: one cell for each **20**, and half a cell when **10** are left over. New-game Jake has **30**, a cell and a half. The outline is grey, health is red, and lost health is black.

Health is lost from the right. With `h` health and no half cell, `(h + 19) / 20` cells are not empty, and the remainder picks the picture of the cell where the red ends from the table at `$81:AFE2`. With a half cell the sum is `h + 9`. At **10** health or less only the half cell holds any red, and it uses the table from entry `h + 20`. At **0** every cell is empty.

The bar is not drawn before Jake is placed (`$7E:2DE6` negative), or while `$1D7D` is **0**. Native `$45` (`$80:CD6D`) puts the glove away and clears `$1D7D`. A room load sets it again (`$80:A287`), so the bar comes back with the next room. Player script **473** reads the word once as it starts, with native `$C1` (`$80:CD78`). A room’s own actors run before it, so when one of them calls `$45` in its first turn, script **473** ends before it starts an action: Jake is not drawn (`$80:B8AF`) and takes no input in that room. Sleep room **347** and locations **171**, **321**, and **346** do this and show their own figure of Jake, or none. Its control loop does not test the word, so a later `$45` hides only the bar and the glove. Damage, healing, and rest redraw it at once (`$80:883B`, `$80:CEF9`, `$80:D055`).

An in-game scene has no border, health bar, or window: `$81:CDCC` clears the video memory and only the scene list fills it again.

## Frontend

Power-on shows the legal screen, the publishers, the prologue, the title, then the start menu. Format: `docs/reverse-engineering/frontend.md`. Every fade lasts **16** frames, one brightness step per frame (`$81:EE9E` in, `$81:EEB2` out).

**Boot** (`$81:E77D`). The legal screen (`$8A:8000`) fades in, holds **150** frames, and fades out. A failed option checksum then restores stereo `$80`, control `$00`, and music `$03`. The publishers (`$89:ECA7`) hold **180** frames, drawn **4** pixels to the right.

**Prologue** (`$81:DD9C`). It lasts **980** frames. The text rises one pixel every **3** frames, and a centred line enters every **8** pixels. Scrolling stops at **232** pixels, after line **28**, and the text holds. Line **1** is `THE YEAR IS 2050`. At frame **121** the theme (title song **0**) starts from volume **0** and fades up.

**Title city** (`$81:D5CC`, `$81:D651`). The picture waits for song marker **0** (see Audio). Only rows **56**–**167** show. The view holds **52** frames, then pans to `$0401`, gaining `$7D0` / 65536 pixel per frame each frame up to just under one pixel (`$81:D8FB`). The skyline moves at a quarter of the pan and the sky at an eighth. Fires burn on the streets and fireballs burst with sounds **4**–**7** (`$81:D992`, `$81:E8C1`).

**Title tower** (`$81:DC69`). The view climbs. Speed gains **1** per frame up to `$B0`, and the scroll gains a quarter of the speed. From scroll `$0226` the visible band opens one row at each edge per frame until it fills the screen (`$81:D7DC`). At `$0DAC` three logo shadows pass, each starting on song marker **0** and lasting **90** frames (`$81:D839`). At `$7800` the picture fades out and waits for marker **0**.

Any button held during the prologue or the title, the D-pad included, goes straight to the start menu (held word `$01E6`). The volume fades to **0** first, then the picture.

**Start menu** (`$81:E10B`). The menu song (title song **1**) starts. The picture fades in at marker **2**. At marker **3** a glint crosses the logo, then its colours fade from white over **12** frames (`$81:E4CD`, `$81:E59C`). Four glints then play along the logo, **8** frames per step for **24** frames. Each restarts at random, with a sound (`$81:E53F`, `$81:E749`).

The menu lists `START NEW GAME`, `START SAVED GAME`, and `OPTIONS`. B or Start chooses. Up moves back; Down or Select moves forward. The menu skips a disabled row. A chosen game row flashes for **32** frames (`$81:E315`), then the volume and picture fade out.

The title and menu sounds use command **07**: the low byte is the sound, and the high byte holds the left and right volume nibbles. Moving the cursor plays sound **9** and choosing plays sound **8**, both at `$22` (`$81:E28B`, `$81:E2B6`, `$81:E2EA`). The glints play sounds **0**-**3** at `$77`, `$68`, `$A4`, and `$4A` (`$81:E775`); glints **2** and **3** sound when they first appear (`$81:E560`). Sounds use voices **0** and **1** (mask **3**, `$81:DD7A`). A glint that restarts uses mask `$0E`, then sets mask **1** for every sound after it (`$81:E71F`-`$81:E740`), until the title sound is set up again. So after the first restart the cursor sounds have only voice **0**.

After an unskipped title the menu times out in **300** frames; otherwise in **2400**. The count runs through the submenus. Moving the cursor resets it to **2400** (`$81:E260`). Each timeout plays the attract scene (`$80:A0EB`) or the title again (`$80:A147`), in turn, and every menu after them waits **2400** frames. From power-on the attract scene comes first (`$80:A155`). After a game over the title comes first (`$80:A136`, `$80:A164`). A button still held when the menu opens does not count as pressed: the last pad word stays at `$01E8` (`$80:9D9D`).

**Attract scene** (`$80:9676`). This is location **171** (`$AB`) in a throwaway new game, with the Cortex bomb off. Nothing is saved. Its music is on whatever the option says, because `$80:A0BD` writes **3** to `$1FF2` and the saved option is read only when a game starts (`$80:A0C9`). Jake is not in the room. Script **393** ends it after waits of **1**, **1300**, **100**, and **50** frames, or as soon as a button other than the D-pad is held. The room then ends and the title sound set loads again; the menu song starts **84** frames after the room ends, measured in Mesen.

**Reset** (`$80:9DAF`-`$80:9DD8`). Holding L, R, Start, and Select with nothing else starts the game over from the legal screen, without saving. `$80:9D9D` compares the held word with `$3030` wherever the game reads the pad: rooms, windows, scenes, the prologue, the title, and the start menu. The boot screens, fades, and loading do not read it.

`START NEW GAME` returns `$FFFF` and begins location **3**. `START SAVED GAME` lists `RESUME GAME 1`, `RESUME GAME 2`, and `EXIT`. A resume row stays disabled when that slot’s checksum fails. Choosing a valid resume row loads that slot and enters the saved location at that location’s entrance. Options lists control type, stereo, and background music, then `EXIT` (`$81:E407`). Confirm toggles the highlighted option and writes the option checksum. Stereo changes at once (`$81:EEF7`). Confirm steps the music from full to event to off and back to full (`$81:E1E0`). The credits belong to the ending. The finished Host loads committed `assets/` and a local SRAM image; it does not open the ROM.

### Not verified

- **Glint seed.** The random restarts start from work RAM that nothing clears. The port starts from **0**, so glints restart at different moments than on a given console.
- **Loading gaps.** The black frames between pictures are the time the cartridge spends unpacking. The port uses counts measured in Mesen from a cold start: **8** before the legal screen, **11** before the publishers, **81** before the prologue (**4** when a menu timeout replays it, because the sound set is already loaded), **42** before the title, **11** before the tower, and **54** before the menu.

## Save slots

The cartridge keeps two save slots and a separate options block (stereo, control type, background music). An occupied slot is one whose checksum matches. Saving copies Jake’s current location, party, runner equipment rows, nuyen, karma, spells, keywords, object pool, and script words. Loading restores that blob and enters the saved location at that location’s entrance. The chosen spell comes back with it and casts at its current level (`$7E:3C13`, `$7E:3C1A`). The Cortex bomb timer lives outside the slot. New game starts at location **3** with an empty keyword list. Format: `docs/reverse-engineering/sram-and-player-state.md`.

A bed save is refused while the Cortex bomb is active, including after the timer has expired. The game prints `You cannot save the game with the Cortex bomb active!` (`$80:CDA6`) in a menu window at `(10,10)` size `14×6` until a button is pressed (`$80:CE0D`), then the sleep menu opens again. Game start (`$80:A0BC`) stops the timer before a new game or a resume.

Bed actors wait Use, then native `$56` (`$80:CC67`) stores the destination location and requests scene `$7FFF`, which reloads that room. Native `$DA` (`$80:CC74`) raises progress. Location **120** actor **927** stores return location **344** and enters sleep room **347**. Sleep script **468** waits **200** frames, then calls native `$3C` (`$80:CE3D`), which opens Exit, Save game, Use karma in a window at `(10,10)` size `12×5`. Use karma opens the karma spend screens. Exit or Select on those screens returns to the sleep menu. Save game offers Exit, Save game 1, and Save game 2 in a window of the same place and size (`$80:CDAB`, `$80:CE35`). A save plays effect-table offset `$36` at full level on every voice (`$80:CDED`). All three return to the sleep menu. A successful save writes that slot, including location **344**. Loading a slot restores the saved blob and enters the saved location at that location’s entrance. Format: `docs/reverse-engineering/save-round-trip.md`.

## New game

New game (`$80:9590`, `$80:986C`) unpacks the object pool, zeros the 32 script words, copies the 13 starting equipment rows and magic-point bytes, and writes Jake’s record. Location is **3**. Progress is **1**. Hired-group tail `$7E:2DE6` is `$FFFE`. Location load (`$80:A287`) places the current party at the location spawn and places nobody while that tail is negative. Nuyen and karma are **0**. The phone-number list is empty. The selected spell is `none`. Keywords are empty. Body, Strength, and Charisma are **3**. Magic is **0**. Max health is **30** (`10 * Body`). Firearms and Computer are **1**. The other skills and all six spell levels are **0**. Dermal armor, Wired reflexes, and the alternate portrait flag are clear. Format: `docs/reverse-engineering/sram-and-player-state.md`.

## Jake

Jake’s saved record holds Body, Magic, Strength, Charisma, max health, six skills, and six spell levels. Status (`$80:EA53`) shows Body, Magic, Strength, Charisma, current health over max health, and current magic points over `10 * Magic`. Combat (`$80:8860`) reads Firearms, Unarmed combat, and Armed combat from record bytes 6–8. Skill names on the skills window (`$80:E834`) are Firearms, Unarmed combat, Armed combat, Computer, Leadership, Negotiation. Spell names on the karma spell list (`$80:F17F`) are Powerball, Invisibility, Summon spirit, Freeze, Heal, Armor.

Karma attribute caps on that screen: Body **20**, Magic **20**, Strength **6**, Charisma **6**. Skill caps: Firearm **16**, Computer **6**, Leadership **6**, Negotiation **6**. Spell-level cap **6**. The karma lists skip a value of **0** and skip a value already at its cap. Raising Body also adds **10** to max health and **10** to current health, capped at the new maximum (`$80:F0BD`, `$80:CE9B`). Magic-point maximum is `10 * Magic`.

Cyber (`$80:E8CA`) always lists Head computer and Datajack, then Dermal armor if that flag is set, Skillsoft if Leadership is nonzero, and Wired reflexes if that flag is set. Dermal armor adds **2** to Jake’s armour rating (`$80:A32C`).

Script state `$3C18` is that Dermal armor byte. New game (`$80:986C`) writes **0**. Scripts read and write the same byte. Location **238** dialog **29** Ask **Cyberware** runs script **248**, which reads `$3C18` before it chooses a stock line.

Script state `$3C19` is Jake’s Wired reflexes byte. New game (`$80:986C`) writes **0**. Scripts read and write the same byte. A nonzero value lists Wired reflexes on Cyber (`$80:E8CA`). Script **248** reads `$3C19` after `$3C18`.

Script state `$3C05` is Jake’s Leadership byte. New game (`$80:986C`) writes **0**. Scripts read and write the same byte. A nonzero value lists Skillsoft on Cyber (`$80:E8CA`) and adds to the fights a new runner stays for (`$80:A173`). Location **238** Skill Software actor **134** runs script **244**, which calls helper **716**. After Yes spends **3,000** nuyen, helper **716** writes **1** to `$3C05`.

Script state `$3C06` is Jake’s Negotiation byte. New game (`$80:986C`) writes **0**. Scripts read and write the same byte. The arena manager is actor **1002**. Asking about **Negotiation** in dialogs **0**, **1**, **3**, **5**, **7**, and **12** runs script **633**, which prints text numbers through the `$80:D980` table. When Negotiation is not **0**, it only prints **`$CC`** `I can negotiate with the president, my boy!`. Otherwise it prints the offer **`$CB`** with `$99` and opens Yes/No with `$72`. No prints **`$C9`**. Yes tries to spend **1,000** nuyen with `$BE`. When that succeeds it prints **`$CA`** and writes **1** to `$3C06`. When cash is short it prints **`$C8`**, and neither the cash nor Negotiation changes.

## Status screen and magic list

Start and Y open the sheet of the party member under the pointer, or Jake's when there is none (`$80:EA71`). Native `$AF` (`$80:EA38`) opens the sheet of its argument. An object outside the party falls back to Jake (`$80:EA76`). A hired runner's sheet uses that runner's own record, health, magic points, equipment row, held items, and portrait (`$80:96D1`). It leaves out Karma, Money, and the spell row (`$80:EBB2`). A runner's Magic list can be read, but choosing a spell does nothing (`$80:E74D`). Cyber shows only Datajack, for runner indexes **2**, **8**, and **10** (`$80:96EB`), and does not open for the others.

Start (`$80:EA53`) opens Jake’s status. The sheet shows Body, Magic, Strength, Charisma, health `current/max`, magic `current/max`, Karma as karma `>> 3`, Money, the selected spell name or `none`, Weapon (A), and Armor. New-game Jake shows spell `none` and no weapon or armour. Dermal armor adds **2** to the displayed armour rating. The sheet window, portrait, and menu cells are in the Windows and text section. Format: `docs/reverse-engineering/status-and-magic.md`, `docs/reverse-engineering/windows-and-font.md`.

The status menu (`$80:ECE8`) lists Exit, Items, Magic, Weapon, Armor, Skills, and Cyber. Exit or Select closes status. Confirming a row opens that submenu. After a submenu returns, the menu stays open unless Select cancelled the submenu, which also closes status.

Items, Weapon, and Armor (`$80:E53C`, `$80:E541`, `$80:E549`) list the objects of that class held by the sheet's runner (`$1F76`; Jake is `$08B2`). The list starts with Exit, and the actor with the highest number comes first. A count above **1** follows the name after a space; **0** and **1** are not printed. The window is `(14,15)` size `15×8` and shows **6** rows, a page at a time (`$80:E5E9`-`$80:E611`). The status menu stays open behind it without a cursor. The cursor stops at the first and last rows (`$80:A6C2`-`$80:A6D9`). Select closes the list and status. From Start, an empty category returns to the menu without opening the list. New-game Jake already holds Matchbox, so Items is not empty. Weapon and Armor are empty. Y (`$80:EA58`) skips the menu, opens Items even when the list is empty, then closes status. Confirming a held row (`$80:E4BD`) places that actor at the selected runner’s coarse position, copies the actor record, and runs the actor script until it ends or first waits for a frame. The list stays up without a cursor meanwhile (`$80:A78C`). The temporary object is held, so `$C5` takes the inventory path. Native `$7F` during the script closes status. Such a script then goes on as an ordinary script of the room, so status can be opened again while it runs. Every item script calls `$7F` before its first wait. Otherwise, if the script left a notice up, the game waits for a newly pressed B, Y, Select, A, or X (`$80:F91D`, mask `$E0C0`) and closes every notice (`$80:E523`-`$80:E535`). The notice’s own frame count does not run during that wait. Status then redraws Weapon and Armor (`$80:E98F`) and the same list opens again with its cursor on Exit. New-game Matchbox actor **322** runs script **294**. Script word `$18` is **0**, so confirming Matchbox opens the action list **Exit**, **Examine**. Examine prints `The matchbox has a "WASTELANDS club" logo on the back.` (text number **`$81`**). When script word `$18` is `$FFFF`, the same script opens **Exit**, **Open**. Open writes progress to script word `$1A`, calls `$7F`, and requests location **210**. Exit on that action list returns to Items.

Magic (`$80:E658`) walks Jake’s spell levels in record order Powerball, Heal, Invisibility, Armor, Summon spirit, Freeze and lists each nonzero level as `Name lvN (cost)`. An empty magic list returns to the menu. Confirming a spell writes that spell’s Jake script to the selected-spell word, stores the level-byte pointer, and stores the short spell name. Native `$93` later reads the current level byte. After the choice, status redraws the selected spell name. New-game Jake has every spell level **0**, so Magic is empty until a level is raised.

Skills (`$80:E7FE`) lists each nonzero skill, in record order, with its name at column **0** and its value at column **11** (`$80:E855`). An empty skills list returns immediately. Cyber lists Jake’s cyberware. Both wait for a newly pressed B, Y, Select, A, or X (`$80:F91D`, mask `$E0C0`), then return to the menu with the cursor on Exit (`$80:A65A`). Start does nothing there. Select on Skills also closes status (`$80:E86F`); on Cyber it does not (`$80:E96B`). The windows are Magic `(11,15)` `18×(spells + 3)`, Skills `(13,12)` `15×(skills + 2)`, and Cyber `(17,16)` `12×(rows + 2)`.

Select opens the party sheet (`$80:ED06`). It puts the glove away, closes every notice, and opens a window at `(1,1)`, **30** columns by party members + **4** rows. While encounter lock `$1D87` is not **0**, the window has **5** rows and lists only Jake (`$80:ED18`, `$80:EE0D`). The heading is `PARTY STATUS`, `STAMINA`, `SPELL PTS` on interior row **0**. Members follow in party order from row **2**, one row each:

| Interior column | Shown |
| --- | --- |
| **0** | the runner's own name (`$80:9705`) |
| **11** | current health |
| **14** | `/` and max health, record byte **5** |
| **20** | magic points (`$7E:3C96`) |
| **23** | `/` and **10** × Magic, record byte **1** |

A runner with no Magic shows `0/0`. Fights left are not shown. The sheet has no cursor. The world stands still until B, Y, Select, A, or X is newly pressed (`$80:F91D`, mask `$E0C0`); Start does not close it.

The phone-number list (`$7E:3C1C`) is a word list of `$80:D980` text numbers with a **0** terminator. Native `$6D` (`$80:E17D`) appends a new id and skips a duplicate. Status Magic does not walk that list.

## Hired runners

Each of the **12** hired runners has a fixed record of attributes, skills, and spell levels in ROM, so nothing in play raises them: karma is spent on Jake only. They start a new game at full health and with full magic points, `10 * Magic`. Values: `docs/reverse-engineering/hired-runners.md`.

The party has four slots. Native `$78` (`$80:A173`) adds a party member. `$80:F495` puts the last pushed word in argument **0**. The seven words are kind, coarse X, coarse Y, coarse Z, facing, actor-table offset, and the number of fights the runner stays for. The tail grows by **2**. `$7E:2DE8` stores the kind, and both the hire and every later room build the runner from that word, not from the actor table (`$80:A2A8`). The two differ for Jetboy, hired as kind **12** (Decker; table **0**, Heavy Dude), and Steelflight, hired as kind **13** (table **12**). In each new room the runners take the entrance’s facing (`$80:A2C9`). The fights word becomes `fights + Leadership * (fights >> 3)` in `$7E:2DF8`. `$7E:2DF0` stores the table offset. `$80:A7C2` creates the actor at those coarse coordinates `<< 2`, using the table script. Facing comes from argument **4**. When the tail becomes **0**, that object is the player: `$0CDE` stores the slot and flags `$1474` gain bits **0** and **1**. A later member is a hired runner and gains neither bit until the next room. The native tests neither for a full party nor for a runner already in it. The scripts do: a hired runner’s record bit `$80` stops a second hire, and offer script **354** refuses at Charisma **3** with **1** runner, **4** or **5** with **2**, and **6** with **3**. Script **907** (table offset `$1B6D`) joins without that check, and a fifth member would overwrite Jake’s object number at `$7E:2DF0`. The port refuses a fifth member instead (known difference). Hired runners follow Jake’s trail. Select lists the party. Location **220** actor **746** runs script **80**. Asking **Hiring** in dialog **117** runs script **70**, which offers the hire for **2000** nuyen at Negotiation **0**. Yes spends that nuyen, sets actor **744** record bit **`$80`**, and script **80** then removes actor **746** with native `$B8` (`$80:A882`) and calls `$78` with kind **5**, four zeros, table offset **`$1458`**, and **40** fights. Native `$B8` frees the object slot and leaves the calling script running. Format: `docs/reverse-engineering/hired-runners.md`.

## Cutscenes

Native `$54` (`$80:CC03`) requests a scene, an argument, and a return location. `$FFFE` is the Matrix (`$80:CC36`). Any other scene plays that cutscene, then enters the return location. Bit `$8000` of any other scene plays the scene in the low bits with its near layer flipped left to right (`$81:CF36`); the far layer, the hold and end counts, and the return location are the same. The trains play scene **0**. Tenth Street Station (**138**) to Oldtown (**149**), script **336**, and Oldtown (**396**) to Daley Station (**32**), script **344**, request `$8000`. The trains back, scripts **337** (to **139**) and **345** (to **397**), request **0**. Script **369** `$8001`, and scripts **900** and **922** `$8002`. B or Start skips the scene, except in the credits. USA lists live at `$81:F44E`. Location **395** actor **467** runs script **37**, which sets dialog **48**. Asking **Volcano** runs script **481**, which sets that actor’s record bit **0**. Script **37** then raises progress **5** and requests scene **2** with return location **243**. Format: `docs/reverse-engineering/cutscenes.md`.

`$80:CC1B` plays a requested scene through `$81:CDB5`. That handler runs the scene list, which unpacks the picture streams and copies the palettes, then holds the composed picture. Scene **3** and scene **4** share list `$81:F547`. The hold uses the USA wait counts for that scene: the first wait plays hold-count plus **1** frames, then the end wait plays end-count plus **1** frames. Scene **3** holds **220** then **4**. B or Start ends either wait. After the scene, `$80:A44C` enters the return location. The up elevator of location **370** requests scene **3** with return **376** (**Elevators**).

**Train scene** (scene **0**, `$81:CDB5`, `$81:CF89`, `$81:D436`). The city moves past the carriage window with Jake sitting in front. It lasts **596** frames.

- **Speed.** Each frame the speed gains **3** up to `$0200`. After **481** frames it loses **7** a frame down to **0**, for **99** frames more. The distance adds the speed each frame, and the city has moved `distance >> 7` pixels to the left: **4** a frame at full speed. A mirrored scene moves it to the right (`$81:D43A`).
- **Bumps.** The carriage and Jake rise together by **1, 0, 1, 0, 0, 1, 3, 2** pixels, picked by `(distance >> 11) & 7` (`$81:CFDF`).
- **Jake.** Two **64×64** sprites at `(58, 96)` and, behind it, `(42, 136)` (`$81:D4A5`). Mirrored, they are flipped at `(134, 97)` and `(150, 135)`.
- **Window.** Only rows **58**–**155** show, columns **8**–**247**, with two-step rounded corners (`$81:D3F4`).
- **Fades.** Brightness rises one step a frame from **0** to **15**, and falls the same way in **15** frames after the ride, with one black frame last. Held B or Start ends the ride early with the same fade (`$81:CEBC`).
- **Sound.** The music stops (`$81:CE73`). Every **8** frames sound **14** plays on voices **0** and **1** with volume byte `(speed >> 6) * $11` (`$81:CF92`). The fade starts with sound **46** at volume **0** (`$81:CEFA`).

Scenes **1**–**4** also stop the music. Scene **5** does not (`$81:D37C`).

They share the train's fades, its early end, and its closing sound **46**. The far layer and the bump stand still while the picture gets dark, because only the main loop moves them (`$81:CF04`). Jake's head is at the position in `$81:D3D0`, and his lower part is **16** pixels left of it and **40** down. Each of these scenes was checked in Mesen: **70** screenshots, mirrored ones included, match the port in every pixel.

**Boat scene** (scene **1**, `$81:CFE7`). The harbour passes behind the boat's rail. It lasts **502** frames.

- **Speed.** It gains **3** a frame up to `$0020`, and loses **3** a frame in the last **5** frames before the fade.
- **Shore and water.** The far layer starts at row **80**. The shore, picture rows **0**–**102**, has moved `distance >> 7` pixels to the left. From row **103** every row is `(distance + $3F00) >> 4` further than the row above, in **256**ths of a pixel. Mirrored, both go the other way (`$81:D006`, `$81:D01B`).
- **Swell.** The boat and Jake rise together by **0, 1, 2, 3, 4, 5, 5, 6, 6, 6, 5, 4, 3, 1, 0, 0** pixels, picked by `(distance >> 8) & 15` (`$81:D0BA`).
- **Motor.** Sound **39** starts again every frame on voice **0** with volume byte `$44` (`$81:CFF1`). Driver command `$18` then sets the pitch of voice **0** to `$0264 + 16 * rise` (`$81:D0AA`, driver `$0998`). The new sound is still waiting for the old one to die away, and then starts at its own pitch, so only the tail of the old sound gets that pitch.

**Helicopter scene** (scene **2**, `$81:D11D`). The city sinks and turns as the helicopter speeds up. It lasts **548** frames.

- **Speed.** It gains **1** a frame up to `$0040`, and loses **1** a frame in the last **51** frames before the fade. The far layer starts at row `8 - speed`.
- **City.** The first `max(speed - 6, 1)` picture rows do not move sideways. The next **45** rows move `distance >> 7` pixels to the left plus **44, 43 … 0** times `distance >> 4`, in **256**ths of a pixel. The rows below move like the last of them. Mirrored, both go the other way (`$81:D126`, `$81:D139`).
- **Rotor.** Sound **54**, with its sample set, starts once on voice **0** with volume byte `$99` and plays until the fade (`$81:CE77`, `$81:D388`).

**Elevator scenes** (scene **3** up, `$81:D103`; scene **4** down, `$81:D110`). They last **242** frames.

- **Light.** The far layer, seen through the gap between the doors, moves one pixel a frame for **128** steps: down in scene **3**, up in scene **4**. The first step comes before the first frame.
- **Lamp.** An **8×8** sprite, tile **8**, lights the floor on the panel at `(175, 138 - 3 * floor)` (`$81:D0EB`). The floor is the scene's argument, `$117A`. When the **128** steps are done it becomes that floor plus or minus **1**, `$117C`.
- **Sound.** None but the closing sound.

**Not verified**

- **Closing sound of the elevators.** The cartridge plays silent sound **46** on the voices the last effect named (driver `$5F`). The port uses voices **0** and **1**.
- **Scene loading.** In Mesen the cartridge was black for about **30** frames while it unpacked scenes **0**–**2**, and **10** for scenes **3** and **4**. The port starts at once.

## Ending

Script word byte offset **`$2C`** (word **22**) is the step of the ending. It is **0** until script **261** (location **160** actor **1005**, record bit **`$40`**) sets it to **1**. That script runs before Jake's in the same frame, so step **1** plays in that visit. Script **88** (actor **79**, location **3**) can also set it to **2** and enter location **395**.

Player script **473** (`$82:FC03`) reads the word once, as it starts. When it is not **0**, it calls script **38** before it gives Jake an action or reads the pad. Script **38** calls `$45`, which clears `$1D7D`, then calls the script for the step. When that returns, script **473** finds `$1D7D` at **0** and ends. So Jake takes no input, has no health bar, and is not drawn until the step gives him an action. The scripts move him with the same natives as any other object.

| Step | Script | Room | Next |
| --- | --- | --- | --- |
| 1 | **311** | 160 | Scene **3**, argument **5**, then 395 |
| 2 | **869** | 395 | Scene **`$14`**, then 242 |
| 3 | **187** | 242 | 181 |
| 4 | **623** | 181 | 180 |
| 5 | **650** | 180 | 239 |
| 6 | **883** | 239 | 217 |
| 7 | **47** | 217 | 179 |
| 8 | **457** | 179 | 214 |
| 9 | **485** | 214 | 177 |
| 10 | **748** | 177 | 176 |
| 11 | **387** | 176 | 240 |
| 12 | **151** | 240 | 237 |
| 13 | **465** | 237 | Jake stands with action **0**, facing **7**. Script **66** ends the room |

The credits are not the end of the game. They play after step **2**, and the rooms of steps **3**-**13** follow. The last room then goes back to the start menu.

In location **237**, actor **291** runs script **66**. After its two lines of talk it writes **1** to `$1FF8`, which darkens the room, and shows four notices: `You have reached the end.`, `Thank you for playing Shadowrun.`, `(C) 1993 DATAEAST.`, and `Developed by BEAM Software.` They come **240** frames apart. **300** frames after the last one it calls native `$11` (`$80:D968`), which writes `$FFFF` to `$1FF6`. The location loop returns (`$80:966A`), and its caller opens the start menu with argument **0** (`$80:A0D7`-`$80:A0DD`).

Script **311** waits **350** frames, then walks Jake to coarse `(610, 480)` with native `$B9`. Steps **3**-**12** end in script **139**, which removes Jake, adds **1** to the word, and changes room with `$56`. Every step from **3** on first runs script **859**, which waits **2** frames and sets encounter lock `$1D87` to `$FFFF`.

### Ending scene

Scene **`$14`** (`$81:DFA8`) shows the title city without its pan, in the same band of rows **56**-**167**, with its own sprites. It is black for **117** frames while it loads (measured in Mesen). It fades in over **16** frames, stays for **300**, and fades out over **16** (`$81:EE9E`, `$81:E03B`, `$81:EEB2`). Any button held during the **300** frames, the D-pad included, starts the fade out at once (`$81:E0CB`).

The frame count `$11BE` starts again from **0** when the city is fully lit (`$81:E034`). A sprite picture changes every **4** frames (`$81:DF07`), and nine places hold the sprites:

- **Fires** (places **0** and **1**). Two fires burn at `(75, 142)` and `(123, 103)`.
- **Bursts** (places **3**-**7**). Every **8** frames from frame **8** to **96** a fireball starts in the highest free place, at the next of eight points (`$81:E0EB`, `$81:E0FB`), and lasts **48** frames. It plays title sound **4** plus the low two bits of its place, with the volume byte for its column (`$81:E8C1`), here always `$FA`. When all five places are busy there is no burst and no sound, so **10** of the **12** bursts show.
- **Helicopter** (place **8**). It stands at `(108, 76)`. From frame **100** on it moves `(frame - 70) / 256` pixels left each frame and half as far up (`$81:E09C`). On frame **300** it is at `(6, 25)`.
- **Flash** (place **2**). From frame **100** on, an explosion at `(100, 99)` plays over and over (`$81:E052`). It uses the second sprite palette.

**Sound.** The music stops and the title sound set loads (`$81:DFB0`, `$81:DFB7`). As the picture starts to fade in, main volume goes to **`$7F`** at once and title song **2** plays once. Sound **10** plays with volume byte `$44` on voice **0**, and the bursts use voices **6** and **7** (`$81:E000`-`$81:E028`).

### Credits

Scene **`$14`** ends by playing scene **5** mirrored (`$8005`, `$81:E0DE`), after **32** black frames (measured in Mesen). It is the helicopter scene **2** again with text over it. It lasts **7068** frames: a hold of **7001**, an end of **51**, and the **16** of the fade. The song plays on and stops when the fade starts (`$81:CEF6`).

- **No skip.** The scene clears the held buttons every frame before it tests them (`$81:D1AD`), so B and Start do nothing. The reset buttons still work.
- **City.** Speed and far row are those of scene **2**. The first `max(speed - 6, 1)` picture rows do not move. The next **40** rows move twice as far as the rows below them, which move `distance >> 7` pixels (`$81:D1DB`-`$81:D22E`).
- **Pages.** There are **14**. Each stays for **501** frames: the wait `$11BC` starts at **500**, and the next page is written on the frame after it reaches **0** (`$81:D252`). The city then flies on without text.
- **Layout.** Text is white. A page of `n` lines starts on text row `14 - n`, its lines are two rows apart, and each is centred (`$81:D276`, `$81:D2F3`).
- **Rows.** The text appears and goes one picture row at a time, over **64** frames each, in rows **76**-**139** (`$81:D29C`-`$81:D2F2`). With `w` the wait minus **436**, or the wait itself below **64**, the row is `76 + r`: `r` is `63 - w`, doubled, less **63** once it passes **63**. So the even rows come first. In the first **35** frames a second, odd row changes too: `76 + ((2 * (92 - w) + 1) & 63)`.

After the credits the game's sound set loads again (`$81:EF24`), which adds **105** black frames before location **242** loads. Both scenes were checked in Mesen: **115** screenshots match the port in every pixel.

## Nuyen and karma

Nuyen is a 32-bit total. Add (`$80:CCAB`) saturates at `0xFFFFFFFF`. One subtract path (`$80:CCCF`) clamps at **0**. The shop spend path (`$80:CCF0`) leaves the total unchanged and fails when the party cannot pay. Native `$72` (`$80:CD13`) asks `Yes` / `No` before a purchase. Yes returns `$FFFF`.

Karma is a 16-bit total. Add (`$80:CD82`) wraps at 16 bits. Subtract (`$80:CD8E`) clamps at **0**. Fight rewards use karma `>> 3`.

Use karma (`$80:EE21`) opens a balance window that prints `Karma` and karma `>> 3`, then a category menu **Exit**, **Attribute**, **Skills**, **Magic**. Exit or Select closes the karma screens. Confirming a category opens that list. Each list starts with **Exit**. Attribute lists Body, Magic, Strength, and Charisma. Skills lists Firearm, Computer, Leadership, and Negotiation. Magic lists Powerball, Invisibility, Summon spirit, Freeze, Heal, and Armor (names at `$80:EFB8`). Each name is followed by a space and its value (`$80:A5D7`-`$80:A5E6`), so the values do not line up. A row appears only when that value is nonzero and below its cap. Confirming a raiseable row spends karma equal to the current value times **8**, then adds **1**. When karma is short, the game prints `Not enough Karma` and waits for A, B, X, Y, or Select (`$80:F91D`); Start does not end that wait, and the list shows no cursor meanwhile. After a raise or that notice, the same list opens again with the cursor on the same row. When the number of rows changed, because the raised value reached its cap, the cursor goes back to Exit (`$80:F10F`, `$80:F070`, `$80:F1D1`). Exit or Select on a list returns to the category menu with the cursor on Exit. The cursor stops at the first and last row (`$80:A6C2`, `$80:A6D2`). Leaving the karma screens, with or without a raise, fills Jake's health to its maximum and his magic points to `10 * Magic` (`$80:EF27`-`$80:EF3E`). Format: `docs/reverse-engineering/status-and-magic.md`.

## Inventory

Each of the 13 runners has an 8-byte equipment row: armour object (`0xFFFF` = none), armour rating, weapon object (`0xFFFF` = none), weapon kind, weapon damage, and signed weapon range. Magic points are one byte per runner. New-game rows and magic bytes are the ROM tables copied at `$80:986C`.

A pool record holder of `$FFFF` leaves the object in the room. Pickup (`$80:9CED`) writes Jake’s object number `$08B2`. Shop stock (`$80:9CFD`) writes `$1538`. Drop (`$80:9D0C`) writes `$FFFF`. A held object leaves the room and appears on Jake’s Items list. Morgue Scalpel actor **188** waits Examine and Pickup. Pickup holds the scalpel and removes it. Format: `docs/reverse-engineering/shops-and-items.md`.

Confirming a held Items, Weapon, or Armor row runs `$80:E4BD`. The cartridge creates a temporary object of that actor’s kind at the selected runner, stores the actor-table offset, copies the state record, and runs the actor script until that script waits or ends. Native `$C5` (`$80:9D1B`) reports held because the copied record still names Jake. A held Beretta actor **926** calls helper **17**, which opens **Exit**, **Use**, **Give**. Use reads the selected runner slot from `$1F78`. Native `$0F` (`$80:D037`) returns that runner’s Strength (record byte **2**). When Strength is below the weapon’s required value, the script prints `Not strong enough.` and does not equip. Otherwise native `$23` writes the weapon row. Beretta Use writes kind **6**, damage **3**, and range **1**. Give calls helper **575**, which closes status with `$7F` and prints `Give to:` (text number **16**). Native `$8E` (`$80:9B3C`) then opens the same action glove as `$D7`, except `$1D89` lets the glove hit Jake. Cancel, no hit, or too far returns `$FFFF` and keeps the Beretta. An in-range hit returns that object’s actor-table offset. A held Leather Jacket actor **407** calls helper **658** then **800**, with the same Strength check, then native `$34` writes armour rating **1**. After Use, Jake’s sheet shows that weapon or armour. An armed Jake can open the crosshair.

A held Scalpel actor **188** runs script **827**. Helper **682** opens **Exit**, **Examine**, **Use**. Use calls helper **249**, which closes status with `$7F` and prints `Use on:` (text number **15**). Native `$D7` (`$80:9B49`) then opens the action glove over Jake and waits for a newly pressed A, B, X, or Y. The glove still skips Jake. A confirm with no hit returns `$FFFF`. A hit whose fine `|dx| + |dy|` is **129** or more, or whose `|dz|` is **129** or more, prints `Too far away.` (text number **0**) for **60** frames and also returns `$FFFF`. An in-range hit returns that object’s actor-table offset from `$1526`. Actor index `n` is offset `n * 7`. Script **827** treats `$FFFF` as cancel. Offsets **`$1634`**, **`$163B`**, **`$1642`**, and **`$1649`** (morgue Crypt Door actors **812–815**) take native `$0D` with flag **`$80`**. Any other offset calls script **133**. Format: `docs/reverse-engineering/shops-and-items.md`.

Script **133** reads that actor-table offset with native `$5C` (`$80:CAD6`). `$5C` loads the actor’s kind index from `$8D:B034` and returns the kind-flag word at `$8C:EFB4 + 6 * kind`. When those flags lack `$8000`, the script prints `I'm not using it on THAT!` (text number **10**) for **120** frames. When `$8000` is set and `$4000` is set, it prints `I'm not using it on HER!` (text number **8**). When `$8000` is set and `$4000` is clear, it prints `I'm not using it on HIM!` (text number **9**). Morgue Fridge Door actor **688** is kind **27** with flags **0**, so Use on that door prints the THAT line. The Scalpel stays held.

Morgue Slap Patch actor **132** waits Examine and Pickup. Pickup adds **1** to actor **131** (`$395`) count with `$26`, holds that actor, and shops the room patch. Actor **131** record **32** starts at count **0**. A held Slap Patch runs script **788**. Native `$13` with mask `$180` opens **Exit**, **Examine**, **Use**. Examine prints `This is a healing patch.` (text number **`$8D`**). Use calls helper **249**, which prints `Use on:`, then native `$C0` (`$80:9BB6`). `$C0` uses the same glove wait as `$D7`, except `$1D89` lets the glove hit Jake. Cancel, no hit, or too far returns `$FFFF`. An in-range hit returns that object’s slot, not the actor-table offset. Script **788** reads the slot’s actor-table offset with `$CB`. Offset **`$BC9`** (actor **431**, Indian Shaman) takes native `$33` with flag **`$80`**. Jake and the other helper-**407** party actors take native `$27` health **10**, capped at max health. Either success plays the patch effect and drops the held count by **1**. A remaining count stays held. Count **0** shops the patch with `$C4`. Any other target calls script **133**.

Location **5** Iced Tea actor **433** waits Examine and Pickup. Pickup holds the tea. A held Iced Tea runs script **89**. Helper **682** opens **Exit**, **Examine**, **Give**. Examine prints `The iced tea is chilled.` Give calls helper **575**, which prints `Give to:`, then native `$D7`. The glove still skips Jake. Offset **`$185D`** (bartender actor **891**) calls native `$75` (`$80:9C98`) with the tea slot and that actor-table offset. Any other in-range hit calls script **433**.

Native `$75` writes the target actor-table offset into the item record holder. The item leaves Jake’s list. If that item’s actor-table offset is a runner’s equipped armour object, `$75` restores that runner’s new-game armour object and rating. If it is a runner’s equipped weapon object, `$75` writes that runner’s new-game weapon object, then writes that same 16-bit object word into weapon kind and damage, and writes the object’s low byte into weapon range.

Morgue Credstick actor **825** waits Examine and Pickup after record **29** flag `$80`. Pickup holds the stick. A held Credstick runs script **683**. Helper **682** opens **Exit**, **Examine**, **Use**. Examine prints `Universal Cash CredStick.` (text number **`$8E`**). Use calls helper **249**, which prints `Use on:`, then native `$D7`. Offsets **`$15E`**, **`$165`**, **`$16C`**, **`$173`**, and **`$17A`** are Video Phone actors **50–54**. Those hits, and offset **`$173`** when actor **427** record flags lack `$40`, take native `$0D` with flag **`$80`**. Any other in-range hit calls native `$1F` (`$80:D0CC`) for that actor-table offset. Kind **`$22`** (Video Phone) prints `Video Phone not accessible!` (text number **`$1A`**). Any other kind calls script **133**. Morgue Fridge Door actor **688** is kind **27**, so Use on that door prints `I'm not using it on THAT!`.

Morgue Tickets actor **81** waits Examine and Pickup after record **26** flag `$80`. Pickup holds the tickets. A held Tickets runs script **910**. Helper **682** opens **Exit**, **Examine**, **Give**. Examine prints `The tickets to the Maria Mercurial concert!` (text number **`$8F`**). Give calls helper **575**, which prints `Give to:`, then native `$D7`. Offset **`$FCE`** (Heavy Bouncer actor **578**) calls native `$75` with the tickets slot and that actor-table offset. Any other in-range hit calls script **433**. Location **8** actor **578** runs script **409**. While record **47** flag bit **1** is clear, the script sets dialog **13** and waits. Native `$42` (`$80:9D31`) then checks whether Tickets offset **`$237`** is held by **`$FCE`**. Success ORs record **47** bit **1**, prints `Ok, buddy. Go on in...` (text number **`$A9`**), and walks the bouncer aside. Dialog **13** is `Duuuh, no entry without an official ticket!`.

Location **8** Video Phone actor **51** runs script **518**. After a Credstick Use sets record **49** flag `$80`, the script clears that bit and reads script word **0** with native `$57`. A zero word prints `You don't have any numbers to call.` (text number **`$4A`**) and calls native `$A2` (`$80:F91D`). `$A2` waits until newly pressed `$01EA` AND `$E0C0` (B, Y, Select, A, or X). New-game script word **0** is **0**, so Use on that phone takes this path.

A nonzero script word **0** calls native `$A6`, prints `Please dial number.` (text number **`$49`**), then native `$89` (`$80:E199`). `$89` returns **0** when the phone-number list is empty. Otherwise it opens a menu whose first row is **Exit** and whose later rows are the `$80:D980` strings for each list id. Select cancels. Confirming **Exit** or cancel returns **0**. Confirming a number row returns that list id. Script **518** skips the call when `$89` returns **0**. A nonzero id is kept in a local, then script **918** is called with that id. After **918** returns, the script prints `Thank you for using ECOTEL.` (text number **`$4D`**).

Location **68** Ripped Note actor **229** runs script **581**. Helper **682** opens **Exit**, **Examine**, **Pickup**. Examine prints `Sassie 702-826.` (text number **`$88`**), then native `$6D` appends text number **`$4F`** `Sassie 702-826` to the phone-number list and increments script word **0**. Pickup holds the note.

Dialog **71** Talk learns keyword **Calls** (**5**). Ask about **Calls** shows `Some Glutman guy keeps calling. His number is 934-782.` and runs script **346**. That script appends text number **`$50`** `Glutman 934-782` with `$6D`, removes keyword **Calls** with `$8F`, then native `$9A` (`$80:CBE9`) ORs bit **1** into script word **1** (byte offset **2**). After that bit is set, dialing Sassie again prints `There is no answer.`

Shop script **77** asks Yes/No, spends **150** nuyen, and on success gives the item to Jake. A shortfall leaves nuyen unchanged.

Jake’s new-game row is no armour, rating **0**, no weapon object, weapon kind **5**, damage **1**, range **0**. New-game magic points: `00 50 00 00 00 00 C8 AA 00 28 00 00 32`.

### Serpent Scales

The Serpent Scales in header **169** (actor **139**, script **383**) slip away when picked up. Each pickup gives them a random X and Y speed, `$3E` below **8** minus **4**, so **-4** to **3**. One frame later the script tests both speeds with opcode `$AC` (`$80:F81C`), which is true only for a speed above **0**. When both are above **0**, a **9** in **64** chance, Jake has them. Otherwise they slide on for **18** more frames, with three sounds, and stop. After **3** slips the next pickup always works.

## Keywords

Jake’s known keywords are a sorted list of unique ids at `$7E:3CA3`, ended by `$FF`. A new game starts with none (`$80:9593`). `$80:908C` inserts each id of an entry in ascending order and skips a duplicate. `$80:9104` reports whether an id is already known. There are **64** keyword names, ids **0–63** (`Akimi` … `Volcano`), found through the pointer table at `$8D:8000`. The Ask list (`$80:91CF`) shows every known id in list order, whether or not the person has an entry for it. It closes (`$80:9241`) before the answer is looked up.

Native `$71` (`$80:90CF`) inserts the low byte of argument **0** into that same sorted list and skips a duplicate. Location **75** actor **421** (Jester Spirit, kind **120**) runs script **414**, which learns **Drake** (keyword **14**). Native `$8F` (`$80:D166`) removes that same low byte when it is present, compacting the list through the `$FF` terminator. Format: `docs/reverse-engineering/scripts.md`.

Native `$9A` (`$80:CBE9`) ORs argument **1** into the script word at even byte offset argument **0**. It takes two argument words and returns **0** bytes. `$80:CBE9` loads `$7E:3BBB,X` with `X` from `$00`, ORs `$02`, and stores the word back. Sassie script **346** calls `$9A` with offset **2** and bits **1**.

Script opcode `$36` (`$80:F8CC`) stores a word at `$7E:0000` plus the bytecode address. Opcode `$18` (`$80:F8AE`) reads that word. After learning Drake, script **414** writes circling-leader word `$1D25` to `$FFFF`. Engine routines never name `$1D25`. The same word sits in the shared swarm and orbit area: `$80:D5EA` fills `$1D0B`–`$1D29` with `$0180`, and the circle step stores follower slots at `$1D1B,Y`, so `$1D25` is follower index **5**. Follower scripts **85**, **90**, **95**, **99**, **102**, **105**, **106**, and **112** read `$1D25` and treat **0** as the leader gone. Scripts **276**, **301**, and **456** read the same word. After the leader is defeated, script **414** writes **0**.

The same opcode pair reads and writes circle phase speed `$1D53`. `$80:D5CC` clears that word when the swarm orbit starts. `$80:D604` adds it to circle phase each orbit step. Script **414** leaves the speed at **0** until its orbit counter reaches **`$00F0`**, then writes **8**. When the counter reaches **`$0130`**, the script writes **0** and resets the counter.

## World flags

The progress word starts at **1**. Native `$DA` (`$80:CC74`) raises it to the one-hot mask for stage `n` (`1`, `2`, `4`, …) and never stores a smaller value.

Scripts read and write 32 saved words (`$80:CBD7`, `$80:CBE0`). The script argument is an even byte offset into that table. New game zeros them. A script may set a word, OR bits into it, or AND bits out of it.

Native `$03` (`$80:CBF6`) ANDs argument **1** into the script word at even byte offset argument **0**. It takes two argument words and returns **0** bytes. `$80:CBF6` loads `$7E:3BBB,X` with `X` from `$00`, ANDs `$02`, and stores the word back. Location **461** door actors **1153** and **1147** call helper **10**. When that helper’s count reaches **7**, it calls `$03` with bits **0**.

## Cortex bomb

The timer is hours plus frames, `$0DD4` frames per hour. It is not saved in a slot. Stop (`$80:E218`) writes hours `$FFFF` and leaves frames alone. Native `$2A` is that stop. Start (`$80:E21F`) writes **29** hours and a full hour of frames. Native `$C8` (`$80:E21F`) is that start. It takes **0** argument words and returns **0** bytes. `$80:E22C` reports running while hours or frames are nonzero. Location **346** actor **525** runs script **689**, which calls `$45` and then `$2A`.

`$80:E23A` is the last step of a room frame (**Location frame**), so the clock only runs while the room does. Windows, conversations, scenes, and the Matrix hold it, and so does a frame that ends in an exit. It does nothing while stopped or expired.

- **Count.** Each frame takes one off frames (`$1DA3`). When frames are already **0**, that frame reloads `$0DD4` and takes one off hours (`$1DA5`) instead. From the start to the end is **30** hours and **29** reload frames, **106229** frames.
- **Notice.** The reload frame first shows the hours left, from **29** down to **1**: the number, then `hours before your Cortex bomb goes off.` (`$9D:F46D`), or `hour before your Cortex bomb goes off.` (`$9D:F484`) for the last one. It is an ordinary notice at `(8,2)` size `17×4` for **180** frames (`$80:FE8B`).
- **Ticking.** The bomb can be heard. After taking a frame off, it plays effect offset **`$26`** at level **`$FF`** on voices **7** with no actor (`$80:E2C1`) when frames are a multiple of **64** (`$80:E2B9`), or of **32** in the last hour (`$80:E2A8`). Reload frames are silent.
- **End.** At **0** hours and **0** frames, Jake's control loop takes the death path on the next frame (**Enemy AI**).

Checked in Mesen with forced counts: the clock stood still through a train scene and an open status window, `2 hours` and `1 hour` were printed before the hour came off, and location **346** was entered **31** frames after the count reached **0**.

Street Doc actor **113** runs script **158**. After Ask **Examination** spends **500** nuyen, script **486** ORs record bit **`$80`**, and location **236** enters **476**. Script **158** then clears that bit, prints `Let me find a needle now, and not too rusty! He He! Just kiddin'` (text number **`$AE`**), then `Ooops!` (**`$AF`**), and calls `$C8`. After the start it prints `What do you mean 'Ooops'!?` (**`$B0`**), `What's the loud ticking noise?` (**`$B1`**), and `Ummm.. A cortex bomb I think...` (**`$B2`**), learns keyword **Cortex Bomb** (**7**), and enters location **236**.

## Debug room

The cartridge ships a debug room: location **210**. It is opened with the Matchbox, and only scripts and script words are involved.

Script word **12** (byte offset `$18`) counts the steps. It is one of the saved words at `$7E:3BBB`, so an unlocked Matchbox stays unlocked in a save. New-game script **435** zeroes it.

- **Arming.** The flickering light by the morgue steps is location **1** actor **1046**, script **212**, which calls helper **798**. Each round waits **200** to **263** frames, then flickers for **16** frames. The helper turns a count of **0** into **1** as the flicker starts, and turns a count still at **1** back into **0** when it ends.
- **Counting.** Matchbox script **294** (actor **322**) tests the count after Examine. It compares Jake's coarse position (`$80:A8E6`, `$80:A8F0`) with `(614, 469)`, and the current location's header (`$80:CC89`) with that of location **1** or **31** (`$80:CC9C`). In any other room the count is left alone. A step that fails sets it to **0**.

| Count | Where Examine must happen | Sounds (`$80:C43E`) |
| --- | --- | --- |
| **1** | Street, X above **614** and Y above **469** | `$4E` |
| **2** | Street, Y above **469** | `$4E` |
| **3** | Street, X above **614** | `$50`, `$4E` |
| **4** | Street | `$4E` |
| **5** | Morgue hall, location **31** | `$66`, `$4E` |

Steps **2** to **4** also test for the opposite side of the light with opcode `$8C`, but that compare is always true against **0**. One spot that passes step **1** therefore passes all four. Success adds **1**. Step **5** writes `$FFFE` first, so the count ends at `$FFFF`.

At `$FFFF` the Matchbox offers **Open** instead of **Examine**, in any room. Open stores the current location (`$7E:2DE2`) in script word **13** (byte offset `$1A`), closes the status screen (`$80:CD9F`), and enters location **210** (`$80:CC67`). Standing at the Mobile TV phone runs trigger script **760**, which prints `ADIOS!` and enters the location kept in word **13**. The six doorways are ordinary exits to locations **345**, **476**, **170**, **122**, **243**, and **461**.

Examining a waitress runs helper **651**. It adds nuyen once with `$98`, and calls `$7B` **8** times with the karma amount, so the shown karma rises by that amount.

| Actor | Nuyen | Shown karma | Also |
| --- | --- | --- | --- |
| **1010** | **5,000** | **20** | Magic **0** becomes **10**, then `$CA` adds **100** magic points. Powerball, Invisibility, Armor, Summon spirit, and Freeze go from **0** to **1** |
| **1011** | **10,000** | **42** | |
| **1008** | **19,000** | **70** | Learns keyword **22** (`$80:90CF`) |
| **1007** | **26,000** | **100** | ORs record flag **2** into the actor at table offset `$1C0E` (`$80:CB83`) |
| **1006** | **34,000** | **125** | |
| **1012** | **60,000** | **145** | |

Script **837** reads and writes Jake's record directly: `$3BFC` is Magic, and `$3C07` to `$3C0C` are the Powerball, Heal, Invisibility, Armor, Summon spirit, and Freeze levels (`$80:98D6`-`$80:98EE` zeroes them for a new game).

Picking up the Dog Food (actor **777**, script **278**) prints `INVINCIBILITY CHEAT FOR JAKE` and writes `$FFFF` to script word **5** (byte offset `$0A`). Nothing clears that word except a new game. While it is set:

- Player script **473** skips the death path at health **0** (see **Enemy AI**). Jake still takes damage.
- Script **473** adds **255** health (`$80:CE9B`) and **255** magic points (`$80:CEFE`) before its control loop, each capped at Jake's maximum. The script starts once per room, so Jake enters every room at full health and magic.

## Combat

`$80:8860` loads a party runner’s weapon from the equipment row and that runner’s record. Close bonus is Firearms (record byte 6). Unarmed bonus is Unarmed combat (byte 7). Armed bonus is Armed combat (byte 8) halved and rounded up. Weapon kind, damage, and signed range come from the equipment row. Format: `docs/reverse-engineering/combat.md`.

A shot first traces line of sight (`$81:A25F`). A blocked line misses. A clear line with a low wall lowers the close bonus by **2**, not below **0** (`$80:8A43`). The unarmed and armed bonuses stay unchanged.

`$80:8904` resolves the shot. Weapon kinds below **4** and kind **6** skip the range check and roll against the close bonus with offset **2**. Other kinds miss when any fine axis differs by **64** or more. Kind **5** then rolls against the unarmed bonus with offset **3**. Remaining ranged kinds roll against the armed bonus with offset **2**.

A hit roll draws below **8** (`$80:C4EF`). The shot hits when `draw + 1 - offset - bonus - range` is negative. The three subtractions at `$80:8962` share one carry, so when the value is already negative before the range is applied, it drops by one more. That only matters for a negative range: script **160** shoots with offset **3**, bonus **3**, and range **−1**, and hits on **5** of the **8** draws, not **4**. New-game Jake is unarmed kind **5**, Unarmed combat **0**, range **0**, so draws **0** and **1** hit.

The shot natives return `$FFFF` when the hit takes the last health, **1** when it opened one of the harmless-attack notices below, and **0** otherwise. Loading a weapon plays effect offset `$0C` for kind **0**, `$40` for kind **1**, and `$0E` for kind **6** (`$80:88C3`).

On a kind **5** hit, damage becomes weapon damage plus Unarmed combat halved, rounding down. Other hits keep the weapon damage.

`$80:8691` applies a hit. Object flag `$2000` marks a damageable target. Otherwise a hittable target (`$8000`) counts as a harmless hit: the **4th** prints `Jake, do not attack those who mean you no harm.` and the **8th** prints `Jake, I must punish you for your lack of compassion. -1 Karma.`, subtracts **8** karma, and clears the count. With less than **8** karma the total becomes **0** and nothing is printed (`$80:87CF`). Both notices stop the game for **30** frames and then wait for a button other than Start, L, or R (`$80:F91D`). Kind **0** Heavy Dude is damageable and hittable. Kind **3** Mortician is hittable and not damageable. Kind **11** Jake is damageable and hittable.

A damageable hit draws below the incoming damage, then subtracts the target’s armour byte. Dealt damage is `draw + 1 - armour` as an 8-bit value. Zero or a value with bit 7 set deals no damage. Otherwise that amount is subtracted from state-record byte 2, clamped at **0**. Armour lives on the object. Party placement (`$80:A287`) copies the equipment armour rating onto the object. Jake’s rating then gains **2** when dermal armour is set (`$80:A32C`). New-game Jake has rating **0**.

`$80:C4EF` draws a number below a range. Range **0** returns **0**. Otherwise the cartridge masks a random word to the range’s bit length and draws again until the value is below the range. The word mixes a permutation table with the frame counter and PPU beam counters. Its own state is the last byte `$1D04`, which only `$80:C530` reads or writes, so a room load does not restart it and the same room rolls differently on each visit. The port keeps the mask-and-reject rule and draws the word from one generator that lasts the whole run and starts differently each time.

## Targeting cursor and shots

Player script **473** calls native `$CF` (`$80:DFDE`) each free frame. `$80:BC50` opens the crosshair over Jake and sets aim flag `$1D79`. The crosshair uses the same move and clamp as the action glove. A fire press is newly pressed A. Weapon kind **1** also fires on held A while a hittable object is under the crosshair. X never fires; it switches to the spell glove (see below). A hittable object under the crosshair (`$1474` bit `$8000`) becomes the aim target at `$1D83`. Native `$58` (`$80:8A51`) then loads Jake’s weapon, marks that object attacked, traces line of sight, and resolves `$80:8904`. No object leaves the shot unused. An object that is not hittable is still marked attacked (flag `$0010`), traced, and rolled against: it can block the shot or take a miss marker, but a hit does nothing. A result of **1** counts as a blocked shot, including the harmless-attack notices. A blocked line returns **1**. After **5** blocked shots the cartridge prints `Target not visible.` (text number **6**) for **60** frames. After a shot that is not blocked, including a shot at nothing, Jake waits for the fire animation (**24** frames), then **10** frames unless wired reflexes are set. A blocked shot waits **20** frames, then the same **10**. The crosshair stays open after the shot.

Opening the crosshair starts aim action **4** when weapon damage is below **7**, otherwise **7** (`$80:E07A`). `$1D85` keeps that number plus **1**, the fire action. Script **473** (`$82:FC03`) resolves the shot first, then starts the fire action from `$1D85`, waits on mask `$0808`, and after the **10** frames starts the aim action again. Fire actions **5** and **8** have speed **16** and **3** frames and play once, so they end on step **24**. A blocked shot never starts the fire action.

`$80:E0F5` first turns Jake toward the open pointer (`$80:DF35`), for the action glove, crosshair, and spell glove alike. It runs only while script **473** is not waiting, so Jake does not turn, walk, close the pointer, or open a menu during a shot or cast. The pointer itself still moves. The turn compares the pointer with a point on Jake’s body, projected with bases `$05EC` and `$0BAB`. When the vertical distance is at least twice the horizontal one he faces **5** (pointer below) or **1** (above). When the horizontal distance is at least twice the vertical one he faces **7** (right) or **3** (left). Otherwise he faces **6** (right and below), **0** (right and above), **4** (left and below), or **2** (left and above).

Opening the action glove, or closing any pointer with B, L, or R, starts action **0** (`$80:E03F`, `$80:E164`). Opening the status or party menu closes the pointer without starting an action, so Jake keeps the aim pose until he walks or a pointer changes it.

With the spell glove open and a weapon held, newly pressed A switches to the crosshair. Held A is enough when Summon spirit is selected, or when the weapon is kind **1** and a hittable object is under the glove (`$80:E108`–`$80:E132`). With the crosshair open, a spell selected, `$1D8E` clear, and a hittable object under it, newly pressed X switches to the spell glove. The pointer keeps its place (natives `$B7` at `$80:BC53` and `$6B` at `$80:BC6C`). Script **473** then waits **1** frame before it starts the new aim action. A missing weapon or spell does nothing and prints nothing.

A damageable hit on Jake starts his **11** hit frames and plays effect offset `$20` even when armour stops all the damage (`$80:881C`).

A miss, including a ranged miss from the **64**-unit reach check, places kind `$E6` near the target (`$80:89B0`). Coarse height is `(draw below ((box height + 10) * 4) + fine Z) >> 2`. One of eight spots adds the `$80:8A23` / `$80:8A33` offsets to coarse X/Y. The object’s armour word stores the spot facing from `$80:8A13`. Script **128** sets action **0** and that facing, waits for animation end, then removes the object. At most **12** of these effect objects run at once (`$1FEC`).

A damaging hit places kind `$A1` at the target’s coarse XY and coarse Z plus box height plus **4**, script **271**. Its armour word is the damage draw’s high byte with the dealt amount, minus **1**. Script **271** splits that word into facing `armour & 7` and action `armour >> 3`, sets Z velocity **1**, waits **40** frames, then removes the object. The same location frame then applies that velocity, so fine Z is already **1** above the placed height. When a shooter is known, the hit also places kind `$E7` at the target, shifted by **−1** or **+1** on both coarse axes from `$80:8850` using the shooter’s facing, with armour/facing from `$80:8840`, script **128**. Format: `docs/reverse-engineering/combat.md`.

### Not verified

- **First switch from the spell glove.** Only opening the crosshair writes `$1D85`. When Jake switches from the spell glove without ever having opened the crosshair, script **473** subtracts **1** from whatever that word holds. The port picks the aim action from weapon damage instead.


## Hired runner orders

A hired runner's actor script calls fight script **429**, **489**, or **808**. While `$59` finds a target, the runner shoots or casts without being told. The waits in those scripts also accept orders from the action menu: **Target** (`$2000`), **Move to** (`$4000`), **Cast spell** (`$0600`), and **Examine** (`$0080`). A runner whose record flag `$80` is clear (never hired), or who is in a location with encounter lock `$1D87` set, leaves instead.

Native `$6E` (`$80:BB60`) takes a slot and returns `$FFFF` when that object has never started an action (`$1054` is `$FFFF`), otherwise **0**. A finished one-shot action still returns **0**. The fight scripts use it to call script **404**, which brings the runner in from the door.

Target: native `$A5` (`$80:8D0B`) opens the action glove over Jake and waits for newly pressed A, B, X, or Y (`$C0C0`). It returns the slot under the glove, or `$FFFF`. Unlike `$C0` it has no reach check and no too-far notice, and the glove skips Jake.

Move to: the script looks at the runner every **15** frames and gives up the order when a wall or object blocks the runner (flag `$0008`). Native `$A7` (`$80:C6F4`) opens the same glove and waits for the same buttons. The destination is the spot under the glove at the runner's own height. With `px` and `py` the pointer pixel, `Y = (2 * ($900 + 2*px - cameraY - 4*py - fine Z) + cameraX) >> 1` and `X = Y + $600 - 4*px - cameraX`. The runner then walks there with motion mode **0** (`$4114`). With the camera at **0**, pixel (**120**, **100**) at height **64** is fine (**3136**, **2080**).

Examine: native `$AF` (`$80:EA38`) opens that runner's status sheet. See **Status screen and magic list**.

Cast spell: scripts **461** and **670** call native `$01` (`$80:F21E`), which selects the runner in `$1F7C` and `$1F78` and lists the runner's spells at window (**11**, **15**), **18** columns wide. With no spells it returns at once. A choice starts that runner's spell script with its level and runs it until it first waits or ends (`$80:C31A`, `$80:C19A`). The script pays first, then calls native `$BC` (`$80:9B56`), which opens the spell glove, so Jake can be the target. Pressing a button over an object that cannot be hit (`$1474` bit 15 clear) keeps the glove open. Over empty ground it returns `$FFFF`, and the script gives the points back with `$8B`. Either way the answer is stored at `$1FEE`, and the runner turns toward that object. Summon spirit asks for no target; it gives the points back when the fight list is empty.

After paying, scripts **728**, **524**, **119**, **508**, **517**, and **55** do what Jake's six scripts do (**Spell casting and drain**), with the same amounts and times. Only the target differs: the `$BC` answer, or for Powerball and Summon spirit a start **32** above the runner in `$1F78` instead of above Jake. Powerball (**728**) does not check that the target is a fighter or in sight.

After a cancel, the spell scripts still ask `$92` for the flags of slot `$FFFF`. The answer cannot change the result, so the port returns **0** for an object that is not there.

All of these prompts, and `$D7`, `$C0`, and `$8E`, loop on the vertical blank inside the native (`$81:B05D`). Nothing else moves until the player answers.

## Enemy AI

Fighting is script-driven. There is no separate enemy state machine. A placed actor starts its table script; that script chooses a target, joins the fight list, shoots, and leaves when health reaches **0**. Format: `docs/reverse-engineering/combat.md`.

New-game morgue Heavy Dude actor **515** runs script **719**, a notice script. Actor **524** runs script **210**, which waits **1** frame, writes encounter lock `$1D87` to `$FFFF`, and removes itself. Location **31** actor **570** also runs script **210**. Those rooms have no generic fighter at new game. The generic Heavy Dude fight is USA script **360**.

Script **360** calls gate script **126** with argument **3**. Script **126** draws below **10**. The gate fails unless that draw is below the argument **and** script word offset `$2A` is below **4**. Success increments that word and returns `$FFFF`. Failure returns **0**, and script **360** removes the object.

On success, health becomes `10 + draw below 3`. Facing is a random word AND **7**, action **0**. The actor then waits `90 + (random word AND $1F)` frames.

Each fight loop asks native `$07` (`$80:8BC5`) for a target. An off-screen caller returns `$FFFF` and draws nothing. Otherwise, while encounter lock `$1D87` is **0**, the cartridge draws below `(group tail >> 1) + 1` and uses that party slot. A nonzero lock uses party slot **0**. New game writes group tail `$2DE6` as `$FFFE`; placing Jake increments it to **0**, so Jake alone is always slot **0**. Hired runners can therefore be the target. The chosen member is rejected when flag `$1000` is set or line of sight is blocked. With no target, script **360** waits **30** frames on mask `$0801` and asks again; its turn call returns at once for slot `$FF` (`$80:CF63`). A seen target makes it join the fight list the first time (`$80:8521`) and call shot script **565** with a wait of `90 + (random word AND $1F)`.

Native `$4F` (`$80:A8E6`) returns the object’s fine X shifted right by **2**. `$50` (`$80:A8F0`) and `$51` (`$80:A8FA`) do the same for Y and Z. Each routine indexes that position word with the slot and does not reject `$FFFF`. Location **192** Peephole actors **269** and **249** run script **220**, which calls fight script **372**. After `$07` returns `$FFFF`, script **372** still reads coarse X of that missing slot and of the caller. It ANDs the comparison with the failed “not `$FFFF`” test and skips the shot. A slot that is not placed returns coarse coordinate **0**. A placed object still returns its own fine position `>> 2`.

Native `$91` (`$80:C664`) returns the distance between two object slots: `max(|dx|, |dy|) >> 2` on fine X and Y. Argument **0** is the first slot and argument **1** is the second. `$0A` (`$80:C65D`) is that same measure with the player slot loaded as the second object. Location **192** Gang member actors **675** and **667** run scripts **566** and **216**, which call fight script **758**. When `$07` finds a target, **758** closes in only when that distance is below **40** and the two coarse Z values match. It does not refuse slot `$FFFF` either: that slot reads as X **0** and Y below **16** (see Actor motion and waits), so a missing target is far away, not close. The port uses exactly **0, 0**. Only script **551** depends on it. At the location **192** spawn both gang members are farther than **40** from Jake, so the idle fight does not close in. The far path still creates kind `$BB` running script **842**. Native `$9B` (`$80:A904`) adds argument **1** shifted left by **2** to that object’s fine Z, wrapping in 16 bits. Native `$62` (`$80:8D3F`) then sets velocity toward argument **1**. The step count is `(|dx| + |dy| + |dz|) >> 4`, or **1** when that sum is **0**, because `$04` starts at **0** and the extra shift is skipped. Each axis velocity is the signed delta divided by that count. `$80:8D44` then adds half the step count, rounded down, to the Z velocity. The native returns the step count. An unplaced slot leaves the object unchanged and returns **0**.

Native `$4E` (`$80:8C8D`) is the hired runner’s version. An off-screen caller or an empty fight list returns `$FFFF`. Otherwise it draws one fight-list entry, and rejects it when it is off-screen, has flag `$1000`, or line of sight is blocked. Native `$5A` (`$80:8A8C`) then shoots with the caller’s own weapon row and skill record.

The first fighter to leave the list in a location takes **1** from each nonzero party fights word `$7E:2DF8`, unless `$1D87` is negative (`$80:857C`). `$1FEA` remembers that until the next location. When the list empties and karma `>> 3` differs from its value at the first entry, the gain and `Karma` print for **120** frames with effect offset `$32` (`$80:85A7`).

Script **565** sets action **4**, turns toward the target, plays a shot sound, and calls native `$10` (`$80:8AB5`) with bonus **1**, weapon kind **0**, damage **4**, and range **0**. Kind **0** is a close weapon, so the **64**-unit reach check is skipped. The close roll uses the caller bonus. A blocked line returns `$FFFF` and does not place a miss marker. After the shot the script waits `caller frames + (random word AND $1F)` on mask `$0801` and returns whether the defeated bit `$0800` woke the wait.

Health **0** wakes the object task with event `$0800` (`$80:8691`). Script **360** then adds **2** karma, leaves the fight list (`$80:855E`), and runs death scripts **104** and **436**. Script **104** creates kind `$99` body with script `$90` at coarse `(slot, Y, Z)`. Script `$90` (**144**) reads the corpse's slot back from its own X, then copies the corpse's position, facing, and depth mode. Script **104** waits **5** frames, removes the corpse, and waits **10** frames. Script **436** creates kind `$9E` nuyen at coarse `(X − 1, Y − 4, Z)` with script `$15C`.

An object is on screen when flag `$0004` is set. Only drawing writes it (`$80:B1DB`, `$80:B726`): it is cleared, then set again unless the picture is off the screen by the edge rule under Objects and scenery. An object that is not drawn keeps its last answer. A new object starts with the bit from its kind flags, which is clear for all but kinds **78**, **79**, **114**–**116**, **155**, and **159**, so in a room’s first frame no script finds a target.

Jake is actor **318**, kind **11**, state record **300**. New-game pool record **300** is health **30**. The port places that record on Jake and leaves player script **473** in the host loop. Enemy shots use the same hit, armour, and health rules as Jake’s shots.

Player script **473** reads Jake’s health with native `$08` at the start of each control loop. Health **0** and script word **5** (byte offset `$0A`) equal to **0** take the death path. New-game script word **5** is **0**. A wait on mask `$0801` can also wake on defeated bit `$0800`; the loop then takes that same death path when word **5** is **0**. Native `$C3` (`$80:E22C`) returns `$FFFF` while Cortex bomb hours `$1DA5` or frames `$1DA3` are nonzero, including stopped hours `$FFFF`. While `$C3` is **0**, the control loop also takes the death path at the end of a pass, whatever word **5** holds: invincibility does not stop the bomb. A shot or cast finishes first.

The death path zeros Jake’s velocity, plays effect-table offset **`$14`** twice with native `$4C` (voice masks **`$55`** and **`$AA`**), and waits **30** frames. When `$C3` is **0**, it first creates kind **`$B8`** at coarse `(X − 1, Y − 1, Z + 16)` running script **381**. Game start stops the bomb, so a combat death skips that object. After the wait the script writes **3** to `$1FF2` and native `$56` loads location **346**.

Location **346** actor **525** runs script **689**. That script puts the glove away, stops the Cortex bomb, waits **100** frames, prints `Jake is dead.` (text number **`$EE`**) for **240** frames, waits **400** frames, prints `Game Over` (text number **`$EF`**) for **2000** frames, waits **400** frames, and native `$D9` ends the location loop. The host then opens the start menu.

### Other fight scripts

Most enemies loop as script **360** does: target, shot, then a wait on `$0801` until defeated bit `$0800` ends the fight. Their numbers are in their scripts. These four needed a closer look:

- **Window and rooftop shooters.** Snipers (**420**, **159**, **544** through **131**), Hitmen (**703** through **895**, **540**, **899**, **555**, **82** through **405**, and **801**), and Peepholes stand in the street headers. Each one passes gate script **126** on room entry or removes itself, so who is there changes with each visit. Gates are **2** for **159**, **544**, and Peephole script **107**, **3** for **420** and **703**, **4** for **540** and **899**, and **5** for **555**, **82**, and **801**, each out of **10**. The street headers also hold an actor with script **96**, which sets the gate's count in script word `$2A` back to **0** and removes itself. Scripts run newest first, so actors listed after it are counted on top of what the room before left, and those listed before it start from **0**. With every draw **0**, location **72** therefore shows **5** of its **9**: the last **4**, then Hitman **457**, listed before the reset.
- **Peepholes, 372 and 927.** Callers **220** and **736** pass gate **4**, health **15**, bonus **1**, damage **5**, range **0**. After **60** frames, **372** fires only at a target whose coarse X is below its own, and **927** only at one whose coarse Y is below its own. They join the fight list with the first shot. Each pass waits `100 + (random word AND $1F)` frames, shot or not. Death adds **1** karma, starts action **6**, and leaves the body in place.
- **Gang members, 758.** Script **216** passes gate **3**, armour **2**, bonus **2**, damage **4**, range **0**, and wait **50**. Script **566** passes gate **5**, armour **3**, bonus **3**, damage **5**, range **1**, and wait **30**. Script **758** then sets health to `20 + (random word AND 15)`, over what its caller set, and adds **1** to script word `$2A` again, so a gang member that passed the gate counts twice. It joins the fight list after **61** frames, target or not. Closer than **40** on the same height it walks at the target for up to the wait. Closer than **10** it strikes with weapon kind **4**, and strikes again after each wait until the target is farther than **15**. Otherwise it aims for `wait + 20 + (random word AND $1F)` frames and throws kind `$BB` at the target. Death adds **2** karma.
- **The thrown grenade, 842.** It starts **32** above the thrower, flies to the target with `$62`, turns into kind `$B8`, and after **10** frames `$7C` deals damage **6** to everything within reach, other enemies included.
- **Heavy Dude 564, script 551.** Beyond **80** from its target it turns and waits **6** frames. Otherwise it calls script **565** with bonus **3**, kind **0**, damage **2**, range **1**, and wait **30**. It never tests for `$FFFF`. A missing target counts as far, so it holds its fire until it sees somebody.

## Spell casting and drain

Player script **473** opens the spell glove through native `$CF` (`$80:DFDE`). `$80:BC69` places that glove over Jake with the action-glove bases and kind `$FFFD`, sets spell-aim flag `$1D7B`, and uses action **3**. The spell glove can hit Jake. A held A or X with a hittable object under the glove stores that slot at `$1D83`. A cast is newly pressed X with a hittable object under the glove. Summon spirit (script **492**) needs no object. A never casts; it switches to the crosshair (**Targeting cursor and shots**). Script **473** starts cast action **6**, waits on mask `$0808` until it ends on step **24**, and then native `$93` (`$80:8EDA`) starts the selected script at `$7E:3C13` with the level byte named by `$7E:3C1A`. After **1** more frame Jake returns to action **3**. A cast is ignored while `$1D8E` is set.

The member spell list (`$80:E65D`) walks record bytes 12–17, so the order is Powerball, Heal, Invisibility, Armor, Summon spirit, Freeze. Jake’s scripts are **713**, **499**, **98**, **482**, **492**, and **34**. A hired runner uses **728**, **524**, **119**, **508**, **517**, and **55**. Status Magic (`$80:E658`) uses that list to write Jake’s selected spell.

Each of those scripts spends magic through native `$AA` (`$80:8B43`). Powerball, Heal, Invisibility, Armor, and Freeze cost `4 + level`. Summon spirit costs `8 + 2 * level`. The spell menu prints those costs: level **1** is **5**, except Summon spirit **10**. Spend subtracts the cost from the selected runner’s magic-point byte. A shortfall leaves the points unchanged, prints `Not enough spell points` (text number **1**) for **60** frames, and returns **0**. Success returns `$FFFF`. New-game Jake has **0** magic points. `$80:8B8A` adds to the same byte as an 8-bit wrap.

Powerball (**713**) spends only when Jake can attack the aim target (`$80:8CCF`): both on-screen, target not marked `$1000`, target in the fight list, and line of sight clear. It then creates kind `$DC`, steps that object toward the target (`$80:8D7F`), and after the step count that native returns, in frames, replaces it with kind `$B8`. After **10** frames, native `$7C` (`$80:8E36`) hits every hittable object within **96** fine units of that blast on each axis. Damage is `level * 6`.

Heal (**499**), Invisibility (**98**), and Armor (**482**) spend only when the aim target is Jake or a party object whose flag class bits are **3**. Heal adds `level * 15` health, capped at that runner’s max health, record byte **5** (`$80:CE9B`). A target outside the party passes the healing on to Jake. Invisibility sets flag `$1000` for `level * 150` passes of a loop that waits **2** frames, so `level * 300` frames, so enemies skip that member. Armor allows at most **4** concurrent casts, adds **30** armour for `level * 300` frames, then subtracts **30**.

Freeze (**34**) allows at most **4** concurrent casts and spends only when the aim target is in the fight list (`$80:8656`). It halts that object (`$80:8E96`) for `level * 300` frames, then resumes it (`$80:8EB8`). The ice picture flickers for the last **120**.

Summon spirit (**492**) spends only when no spirit is already active. Native `$48` (`$80:8631`) with `$FFFF` must name a fight-list object; otherwise the cost is refunded. The spirit is kind `$C4`. It walks the fight list, shoots with bonus `$FF`, kind **0**, damage `level * 6`, and range **0**, then leaves when no previous fighter remains. That bonus hits on every draw unless the line is blocked.

Native `$73` (`$80:8D7F`) sets velocity from the fine deltas. The step count is `(|dx| + |dy| + |dz|) >> 5`: `$04` starts at `$FFFF`, so the increment at `$80:8DD7` reaches **0** and the fifth shift runs. Natives `$62` and `$D8` start `$04` at **0** and shift only **4** times. A count of **0** becomes **1**. Each axis velocity is the signed delta divided by that count. The native returns the count. Format: `docs/reverse-engineering/combat.md`.

## Matrix

Native `$7D` (`$80:E2D9`) requests the Matrix. Arguments are the system, the return location, extra-node bits, the message list, and the decker object. Deck memory is **`$40`**. Computer skill is runner-record byte **9**. Decker health is the party object’s record health. `$80:CC1B` runs `$81:C387`, then writes health back and reloads the return location. Format: `docs/reverse-engineering/matrix.md`.

**Decker** (`$80:E2FD`-`$80:E348`). The Computer skill and the health are found separately, and each keeps its value from the run before when it is not found (`$1DA8`, `$1DA7`). The party search starts at the word with the runner's own number, **0** for Jake, and goes down. Three hired runners have a datajack: Jetboy (**2**), Steelflight (**8**), and number **10**.

- Jetboy in the fourth party slot is missed. That run starts with the health left by the last run, and ends by writing the result to that run's record (`$1DAF`).
- The search for the other two starts past the end of the party. Dismissing a runner (`$80:A255`) leaves a copy of the last member in the word after the party, with its object slot (`$1FC4`). Each room places the party from the last member to Jake (`$80:A299`), so a copy usually still names the decker's own object. After another runner is hired, that object is someone else. The decker then enters with that runner's health, and that runner takes the damage.

The Matrix is a separate 32×32 grid. There are **17** systems, **0–16**. System **16** is the AI computer, location **374** actor **1005**: script **261** asks for it through script **743**, with message list **3** and return location **160**. Its map is a separate stream that unpacks right after the other sixteen (`$81:C3D9`, index at `$81:C3E6`). Tile **`$59`** is the persona start. System **0** starts at column **10**, row **13**. Message list **0** is a datajack malfunction and never shows the grid. Lists **1–5** type a system login, then the grid. Shown health starts at **0** and steps toward live health; the run ends when shown health is **0** or X is pressed. Jack-out prints `JACKED OUT..` for **60** frames. Data bits return in `$1DAE` and download bits in `$1DAD`.

The persona moves only on tile centres. One held direction steers; any two together stop it (`$81:BB13`). A turn goes **2** headings every **5** frames, so the persona walks on the **17th** frame after a quarter turn from standing (`$81:BA67`). Tiles **`$00`**, **`$58`**, and **`$10`–`$4F`** block. Paths **`$01`** and **`$02`** run at **4** pixels per frame; other open tiles step at **1**. Track tiles **`$03`–`$06`** keep a run going. Standing on IC **`$08`–`$0F`** deals damage and knocks the persona back. Nearby IC prints `FOUND X IC!` once, until the next step or hit (`$1762`). Nothing clears `$1762` when a run starts, but no start tile has IC beside it, so this never shows.

Opening a node's gates moves its record to the tile **`$07`** between them (`$81:B564`). A second opening finds no such tile and reads outside the map, where it opens nothing. System **9** does this when extra bits **2** opened its node before its download did.

A reads the node ahead. CPU tiles **`$20`–`$27`** take **10** memory and print `PHONEBOOK RECEIVED.` Data tiles **`$10`–`$17`** store `index + 1` memory and become **`$40`**. Download tiles **`$18`–`$1F`** store `index + 1` memory, may open gates, and become **`$42`**. Memory that would reach **`$40`** prints `ERROR : OUT OF STORAGE`.

B uses the node ahead. Tile **`$07`** costs **1** health. CPU tile **`$20`** opens gates. An opened gate becomes a path: tile **`$02`** above and below the node, tile **`$01`** to its sides. Defeated IC becomes tile **`$07`** (`$81:B90C`). Password tiles **`$21`–`$27`** print `PASSWORD NEEDED..` until the matching CPU bit is set. IC combat draws below **7** and succeeds when the draw is below Computer skill. A taken data tile **`$40`**, or a live data tile, drops the room’s IC and can print `GUARD IC DESTROYED...`. New-game Jake has Computer **1** and health **30**.

### Matrix screen

`$81:C387` starts music **8**, unpacks for **46** black frames (measured in Mesen), and shows the run in this order:

1. The login page fades in over **16** frames (`$81:EE9E`) and types its text.
2. White is added to the page, one step of **31** a frame, for **32** frames (`$81:BF95`). List **0** skips to step 6.
3. The grid appears and the white falls again over **32** frames (`$81:BFB5`). Sprites keep their colours. Text and meters are not shown yet.
4. The run. Each frame steps the meters, types, moves the camera, steers the persona, uses B, then A, changes the tiles under opened gates and defeated IC, then moves and draws the sprites (`$81:C460`).
5. Jacking out hides the persona and types for **60** frames.
6. The picture fades out over **16** frames (`$81:EEB2`).

**Text** (`$81:B28E`). A page is **32** columns; lines start in column **2**. Up to **16** letters a frame are typed in the login and **32** on the grid. A new line waits **3** frames. The page scrolls **8** pixels per new line from line **24** in the login and line **9** on the grid. Text on the grid shows only in rows **6**–**73** of the screen. Colour **1** is green, **2** bright green, and **3** blinks every **16** frames; the block cursor blinks every **8** (`$81:BE80`). Text and meters are added to the colours of the grid, and sprites cover them. The queue holds **8** texts (`$81:B23F`).

**Meters** (`$81:B442`). Health is **96** pixels wide and shows half the health. Memory is **64** pixels wide. At **208** shown health the cartridge writes past the meter and hangs (`$81:B3D6`-`$81:B3F9`, confirmed in Mesen). Jake cannot get there: Body **20** gives **200** health. The port keeps the meter full.

**Slowdown.** Each sound waits for the sound chip (`$81:EFCF`). When a data node drops a room of IC, that frame takes **2** frames in the cartridge (measured in Mesen). The port does not copy the delay.

**Camera** (`$81:B807`). It moves just enough to keep the persona between **96** and **145** pixels from the left and top edge. The far grid scrolls at half speed.

**Sprites** (`$81:BD39`). The persona has one standing picture for each of **8** headings and **4** walking pictures for each of **4**, **8** frames each. Opened gates and defeated IC play **8** pictures of **6** frames. The new tile can be walked on at once, and is drawn when the pictures have ended. After a hit the persona blinks: every second frame it turns hidden or shown, **15** times, and then stays shown (`$81:BCCA`).

Lists **0**–**5** type for **521**, **604**, **613**, **521**, **587**, and **220** frames (measured in Mesen).

**Sounds.** Opened gates and defeated IC play sound **5** and a hit plays sound **19** (`$81:B183`). Newly found IC plays sound **23** at note **`$50` + 2 × count** (`$81:B969`), so more IC sounds higher. All use volume **`$7F`** on voices **0**–**3**.

### Not verified

- **Leftover decker.** A copy left past the end of the party can hold an object slot from the room where that runner was hired. In later rooms the slot belongs to some other object, whose health the run would use. Matching this needs the cartridge's object slot numbers. The port uses the decker's own health. The same goes for a copy whose object was replaced in the same room, and for copies kept in a saved game: the save holds `$7E:2DF0` but not `$1FC4`, and the port does not save them.
- **First run.** Power-on does not clear `$1DA7`, `$1DA8`, or `$1DAF` (`$80:E34C`). The port starts with health **0**, Computer **0**, and no record in each game, so a decker missed on the first run is thrown out at once.

## Audio

Game code requests a music mode or an effect-table index. The sequencer and mixer play extracted song, sound, and sample records. Format: `docs/reverse-engineering/audio.md`.

Playback is **32 kHz**. Every fourth sample is an **8 kHz** clock. A song step occurs every `tempo` clocks. Morgue song `$F8` tempo is **50**, so one second of play is **160** steps. Pitch `$1000` plays a sample at its native 32 kHz rate. A note’s low nibble is the semitone and the high nibble is the octave; octave **5** keeps the note-table pitch.

A note’s volume nibble becomes level `(nibble << 4) | $0F`. Track volume then song volume scale that level: `((level * track volume) >> 8 * song volume) >> 8`. `$81:EEC8` and `$81:EF08` set song volume to **`$20`**. Voice volume is `(patch volume * note volume) >> 8`. The mixer scales each voice by `(sample * voice volume) >> 7`, then scales the dry mix by `(mix * main volume) >> 7`. `$81:EF08` fades main volume toward **`$7F`**. Sounds with flags bit **1** feed echo. Echo volume is `(main volume * echo factor) >> 8`. Morgue song `$F8` patch volumes are **255** except sounds **74**, **60**, **59**, and **67** (**143**, **199**, **247**, **222**). Sample **40** is the loudest morgue BRR; track **6** plays it at left **97** and right **190**.

A track that reaches the end of its pattern list goes silent and stays silent. When every track has ended, a game song starts again from the top; a title song does not (driver `$0AB4`, bit **0** of variable `$89`; set by `$81:F21B`, clear through `$81:F1EA`).

The driver counts groups of **96** song steps in variable `$8A`. The count returns to **0** whenever any track begins a pattern. The title pictures wait on this marker. A theme pattern is **384** steps, about **121** frames.

A main-volume fade moves **12.5** times a second and stops at its target (driver `$03DF`). Each move is **8** in the game (`$81:EF24`) and **10** on the title (`$81:DD6E`).

**Title volume.** When a menu timeout replays the title, the menu song does not stop. Its volume falls for the **16** frames of the picture fade, to **97**, and `$81:D65A` sends it back to **`$7F`**. The song plays on under the prologue until the theme replaces it, **157** frames after the fade began (measured in Mesen). Entering a game from the menu is different: nothing raises the volume until `$81:EF08` starts the room's song, and by then it has reached **0**, so that song fades in from **0** (measured for a new game and the attract scene). See Room changes for the black frames between.

**Title song volume.** The title code never sends a song volume, and starting a song does not change it (driver `$0698`). The title songs play at the volume the last room left in driver `$86`/`$87`. That is **`$20`** from power-on (`$81:EEC8`) and after any `$81:EF08`; only native `$52` leaves another value.

Room header music **`$FF`** keeps the current song (**136** of the 192 headers). New-game morgue music is **7**. Magic Shop music is **`$FF`**. Fight start plays music **6**. Effect offset **`$32`** plays with the karma gain at the end of a fight (`$80:860F`). Matrix play starts music **8**. Dialog music **1** and **2** play modes **9** and **10**. Option background music `$70:1FFE` is **`$03`** full, **`$01`** event, **`$00`** off. Bit **1** gates room music. Bit **0** gates fight and dialog music. The game tests the copy at `$1FF2`, read from the saved option when a game starts (`$80:A0C9`). Scripts **261** (the AI computer is beaten) and **473** (Jake dies) write **3** there, so the escape and the death scene have music whatever the option says. The saved option does not change.

The current mode is `$1CFA`. It carries over from room to room, so a talk in a room with header **`$FF`** returns to the song that came in with Jake. The loader (`$80:A474`-`$80:A50D`) fades the current song and writes **`$FFFF`** there when room music is off, when the fight list is not empty, or when the header names another song than the current one. After the load, music off starts mode **0**. Otherwise a mode other than **`$FFFF`** goes on playing, and **`$FFFF`** starts the header song, or the fight save slot `$1FE6` when the header is **`$FF`** (`$80:A50A`). So leaving a fight for such a room brings back the song from before the fight. The Matrix and the scenes also leave **`$FFFF`** (`$81:EEE7`, `$81:CF29`), so such a room then plays the song from before the last fight. Every room with a Matrix jack is such a room. Only a fight start writes `$1FE6` (`$80:8540`, `$80:8556`), so it also survives a return to the start menu. The Matrix leaves through `$80:95AC`, which calls `$81:EEE7`. Fight start clears the fight save slot, then (event music on, not already music **6**) saves the current song and starts music **6**. Fight end restores the fight save slot when bit **1** is set; otherwise it stops music. Dialog start keeps its own saved song, separate from the fight slot, then starts the dialog mode. Dialog end restores that dialog song, so a dialog during a fight returns to fight music and fight end still returns to the pre-fight song. Matrix jack-out returns to the named location, which then applies that room’s header music.

An effect request stores an even byte offset into the **54**-word table. The low byte is the sound number. Bit **15** loads the named sample set first. `$80:C43E` then sends the pan word from `$80:C3E6` as the left and right sound volumes, then the sound. The karma gain uses level **`$FF`** at center pan **`$80`** with no actor, which yields left **`$3E`** and right **`$3F`**. Voice volume is still `(patch volume * sound volume) >> 8`.

`$80:C3E6` builds those left and right volumes from a level and an object slot. A slot with bit **15** set, including `$FFFF`, uses pan **`$80`**. Otherwise pan starts from fine Y minus fine X plus **`$0600`**. A negative 16-bit result becomes **0**. The camera X word is subtracted; a borrow yields pan **0**. Otherwise pan is that difference shifted right by **2**, capped at **255**. Left volume is `(level * (((pan >> 1) XOR $7F))) >> 8` and right volume is `(level * (pan >> 1)) >> 8`, using the level’s low byte. Center pan **`$80`** with level **`$FF`** yields left **`$3E`** and right **`$3F`**. `$81:EF08` restores song volume **`$20`/`$20`** when a mode starts.

### Voices

The song and the effects share eight voices. Every sound has a rank, and each voice remembers the rank of the sound that holds it (driver `$69`-`$70`). A free voice has rank **0**.

- **Choice** (driver `$043B`). A sound may only use the voices in its mask. A song track has its own mask in the song header. The search starts after the voice that track used last (driver `$60`-`$67`) or, for effects, the last effect voice (driver `$68`). It takes the first free voice, else the lowest rank.
- **Refusal** (`$0731`). A sound does not start when the chosen voice has a higher rank. An equal rank is replaced, unless the new sound's flag bit **3** is set. No USA sound sets it.
- **Holding.** A sound with a duration keeps its rank until the duration ends. A held sound (flag bit **2**) keeps it until its note is released. Any other sound gives up its rank at once and only plays on until something takes the voice (`$08AC`).
- **Restart** (`$02F8`). A busy voice is released first. The new sound starts when the old level is below **`$1C0`** of **`$7FF`**.

Each voice is updated **50** times a second: timer 1 runs at **400** Hz and updates one voice a tick (`$0BDD`). A duration counts these updates. The morticians' scream is effect offset **`$16`**, sound **13**, duration **29**, so it holds for about **35** frames.

A note's release event only ends a held sound with the same track, instrument, and note (`$0B5C`). Ending a sound writes its release byte over ADSR2, so the note falls at that byte's rate. A release byte of **0** releases the voice at once, over **256** samples.

Stopping or changing the song frees only the voices the song started (driver `$71`). Effects play on (`$0595`). A song that starts again from the top releases nothing (`$0ABC`). Loading another sound set silences everything.

### Envelope

A level runs from **0** to **`$7FF`**. With ADSR1 bit **7** set, it rises by **`$20`** at the attack rate (by **`$400`** at rate **31**), then falls by `((level - 1) >> 8) + 1` at the decay rate to the sustain level `ADSR2 >> 5`, then keeps falling at the sustain rate `ADSR2 & $1F`. Sustain rate **0** never falls. With bit **7** clear, the level stays at `gain << 4`; every USA gain byte is below **`$80`**. A released voice falls by **8** a sample. All of these run per 32 kHz sample.

A looping sample repeats from its instrument's loop block, and its decoder carries on from the last samples.

### Pitch changes

- **Fixed pitch** (`$07BD`). Flag bit **4**, or a note whose low nibble is **`$F`**, plays the patch pitch. Effects always send note **`$FF`**.
- **Vibrato** (`$0CB2`). On each voice update the phase grows by the rate. The high byte, **0**-**63**, picks a point on a sine of height **`$7F`** (`$0D07`), and `(sine * depth) >> 7` is added to the starting pitch.
- **Glide** (`$0C0F`). Flag bits **6**-**7** give a rate from **1** to **3**. The voice starts at the last gliding note it played and moves one semitone every **1**, **2**, or **4** updates. Only sound **80** glides.

### Song volume list

After its last event the tempo list stays at its end (`$0A13`). It does not start again until the song does. A ramp adds a signed step to a track's left and right volume every **16** song steps, and stops at **0** or **`$FF`** (`$0BB2`). A volume event cancels the ramp. There is no pitch bend event, and no USA song contains one.

### Effect requests

Native `$4C` (`$80:C43E`) takes the object slot, the effect offset, a level, and a voice mask. The slot and level are panned as above. Mask **0** plays nothing (`$80:C465`). Most scripts use level **`$FF`** and mask **3**. A level of **0** silences what the voice was playing: script **43** ends effect **`$2A`** this way on voices **0** and **1**. Shots use mask **`$FF`** and the shooter's slot (`$80:88EB`). Jake being hit (`$80:881C`) and the karma gain (`$80:8600`) use mask **7**.

The status sheet fades main volume to **`$2F`** while it is open (`$80:EA5E`, `$80:EA3B`) and back to **`$7F`** when it closes (`$80:ECCD`). The monophonic option gives both sides `(left + right) >> 1` (driver `$07AE`).

### Not verified

- **Matrix or scene before the first fight.** Nothing clears `$1FE6` at power-on or for a new game, so its value is whatever work RAM held, and the song after such a run is undefined. The port brings back the song from before the run or scene.

## Script natives

An unhandled script native faults. The interpreter does not treat a missing native as a silent **0**. An unmapped script-state word also faults.

Script state read `$01E6` returns the held pad word. `$80:9D8E` copies auto-joypad `$4218` there each frame. Idle play with no buttons held returns **0**. Location **171** kind **213** actors **1065** and **1053** run script **393**. After a one-frame wait that script reads `$01E6` and ANDs it with `$F0F0` (B, Y, Select, Start, A, X, L, R). A nonzero result writes `$FFFF` to `$1FF4`. Format: `docs/reverse-engineering/pointer.md`.

Native `$55` (`$80:D975`) starts a brightness fade. It takes one argument word and returns no bytes. The signed fade step is the negated argument. The fade timer is the absolute step plus **8**. Script **393** calls `$55` with **4**, so the step is **−4** and the timer is **12**. `$81:B08D` steps the brightness from those words; see Room changes.

Script state `$1FF4` is the location-loop word. Location start `$80:961C` zeros `$1FF4` and `$1FF6`. The location loop `$80:962E` returns when `$1FF6` is nonzero, otherwise when `$1FF4` is nonzero. After that return, `$80:A0BC` with argument **0** opens the start menu. Script **393** writes `$FFFF` to `$1FF4` after the **`$32`**-frame wait that follows `$55`, and also when a wait sees a held `$F0F0` button. Native `$D9` (`$80:CFE6`) writes `$FFFF` to `$1FF4`. It takes no argument words and returns **0** bytes. Location **346** actor **525** runs script **689**, which calls `$D9` after two notice waits. Native `$11` (`$80:D968`) writes `$FFFF` to `$1FF6`.

Script state `$1D81` is the player-hit frame count. A hit on the player slot `$0CDE` writes **11** (`$80:881C`). Fight reset `$80:DE5A` zeros the count. Each location frame `$80:DE5E` decrements a nonzero count; while it remains nonzero Jake’s velocity X/Y alternate `−4`/`4` and `4`/`−4`, and the last step zeros those velocities. `$80:BAA5` skips the follow-trail record while the count is nonzero. Idle play with no player hit returns **0**. Location **176** actor **749** runs script **415**, whose helper reads `$1D81` and calls native `$1E` only when the count is nonzero.

Native `$28` (`$80:D15A`) returns the player object slot at `$0CDE`. Location load writes `$FFFF` there, then stores the slot of the kind **`$0B`** party member. New-game play with Jake alone returns slot **0**. Powerball script **713** reads that slot.

Native `$79` (`$80:A8BC`) writes signed velocity X, Y, and Z for the object slot. `$80:AAB3` then adds those velocities to fine XYZ each frame. Hit-spark script **271** sets Z velocity **1**. Mortician scripts **632** and **822** set walk velocities on the flee path.

Native `$44` (`$80:A8CE`) returns that object’s signed velocity X word. Native `$46` (`$80:A8D6`) returns the signed velocity Y word. A slot that is not placed returns **0**. Location **160** Mage actors **383** and **385** run scripts **640** and **668**, which call helper **122**. That helper calls helper **576**. After a one-frame wait, script **576** reads velocity X with `$44` and velocity Y with `$46`, and treats a zero pair as standing still.

Native `$4D` (`$80:D10E`) zeros those three velocities. Native `$3B` (`$80:C792`) clears the object motion flag at `$7E:40BC`. Native `$6C` (`$80:D19A`) turns the object toward the player and writes that facing.

Native `$29` (`$80:D1A5`) returns that same 8-way facing from argument **0** toward the player. It takes one argument word and returns **2** bytes. `$80:D1AB` uses fine X/Y deltas: a half-step on one axis that still covers the other axis picks the cardinal; otherwise the diagonal. Equal positions return facing **0**. Location **177** actors **171**, **173**, and **174** run script **572**, which calls `$29` when native `$0A` distance to the player is at least **30**, then walks with velocity **±2** on the matching axes.

Native `$34` (`$80:8B16`) wears armour. It takes two argument words and returns no bytes. Argument **0** is the object slot. Argument **1** is the armour rating. `$1F7C` is the selected-runner word index. The routine stores that object’s actor-table offset from `$1526` as the selected runner’s armour object and the low byte of argument **1** as the armour rating. It then writes argument **1** to object armour of the pointer hit at `$01FA`, or of the player slot `$0CDE` when `$01F6` is negative. Opening status releases the pointer hit (`$80:BE2B`), so armour put on a hired runner from the sheet changes that runner’s equipment row but writes the rating to Jake’s object until the next location load. Location **181** actor **529** runs script **124**, which writes **0** to `$1F7C`, pushes **`$23`** and its slot, calls `$34`, waits one frame, and removes itself with `$B8`. Idle play with no pointer hit equips Jake with actor **529** and rating **`$23`**. Format: `docs/reverse-engineering/sram-and-player-state.md`.

Native `$23` (`$80:8B9F`) equips a weapon. It takes four argument words and returns no bytes. Argument **0** is the object slot. `$1F7C` is the selected-runner word index. The routine stores that object’s actor-table offset from `$1526` as the selected runner’s weapon object, then the low bytes of arguments **1**, **2**, and **3** as weapon kind, damage, and signed range. Location **181** actor **530** runs script **770**, which writes **0** to `$1F7C`, pushes **0**, **0**, **0**, and its slot, calls `$23`, waits one frame, and removes itself with `$B8`. Idle play equips Jake with actor **530**, kind **0**, damage **0**, and range **0**. Format: `docs/reverse-engineering/sram-and-player-state.md`.

Native `$4C` (`$80:C43E`) plays the effect-table offset in argument **1**. Native `$24` (`$80:8AF1`) writes the object armour word. Native `$97` (`$80:9104`) returns `$FFFF` when Jake’s sorted keyword list contains the argument byte.

Native `$20` (`$80:D049`) restores the **13** runners. For each runner whose actor-table record is nonzero, magic points become Magic `* 10` and object-record health becomes max health. Sleep script **468** calls that restore. Native `$CA` (`$80:CEFE`) adds argument **1** to the runner’s magic points and caps the sum at that same Magic `* 10`. An object outside the party adds to Jake’s (`$80:CF12`). Native `$45` (`$80:CD6D`) puts the glove away.

Native `$D5` (`$80:A224`) returns the party fights word `$7E:2DF8` of the matching object slot. Script **429** dismisses the runner when it is **0**. It returns **0** when the object is not in the party. Native `$83` (`$80:A242`) removes that party member and compacts the four party slots. Native `$59` (`$80:866F`) returns `$FFFF` when the fight list holds an object with flag `$0004` and without `$1000`. Native `$5B` (`$80:A8AA`) clears the object’s task word. Native `$1A` (`$80:BB70`) faces a party object from the location facing: the second party member (byte index **2**) uses that facing plus **1**, the third (index **4**) minus **1**, and the fourth the facing itself, masked to **0–7**, sets walk action **2**, and writes speed-**4** velocity for that facing.

Native `$0B` (`$80:BAFC`) places a party object on Jake’s follow trail. Party index **1** uses the sample **16** steps behind Jake, index **2** uses **32**, and index **3** uses **48** (`$80:BB58`, in bytes, two a step). Until the trail is that long, the native does nothing: a room load clears it (`$80:BA8B`) and an unused sample has Z **0**. The object takes that sample’s XYZ and facing, then action **2**, or action **0** while Jake stands still (`$0D36`). Only the hired-runner scripts **429**, **489**, and **808** call this, once a frame while no fight is visible, so a runner in a fight or under a Move to order does not follow Jake.

Native `$B1` (`$80:8371`) tests the object slot against action argument **1**. It builds that action’s coarse box at the object’s current XYZ, then searches the solid-object cells of the four box corners (`$80:8486`). Walls and furniture do not count. The tester skips its own volume, and a class-**3** object skips Jake. `$B1` returns **0** when every corner is clear and `$FFFF` when any corner overlaps (`$80:847B`). Door scripts **674**, **116**, and **320** call it part way through the swing, and swing back when it is not **0**.

Native `$21` (`$80:C6E6`) loads the player slot from `$0CDE` and starts mode-**0** straight motion of the argument object toward that player (`$80:C6C3`, `$80:C6CB`). Street Doggie actor **769** script **321** calls `$21` on location **1**.

Native `$2F` (`$80:C76C`) starts straight motion toward a coarse point. Argument **0** is the object slot, argument **1** is coarse X, and argument **2** is coarse Y. `$80:C774` writes motion mode **0**, stores fine X and Y as those words shifted left by **2** in 16 bits, sets the motion flag, and leaves Z unchanged. Busy Man actors **1016**, **1017**, **1023**, and **1024** on locations **194**, **467**, and **468** (header **59**) run script **246**, which calls wander script **876** with limit **30**. That script reads coarse X and Y, subtracts the limit, and calls `$2F` with a random point inside the doubled limit.

Native `$B9` (`$80:C771`) is `$2F` with motion mode **1**: one axis at a time. Only script **311** calls it, in the first step of the ending (**Ending**).

Native `$00` (`$80:D156`) reads its argument and runs into a `BRK`. Script **681** calls it when its patrol leg is not **0**-**6**. The leg starts at **1**-**4** and goes back to **0** after **6**, so play never reaches the call. The port faults there.

Natives `$58`, `$87`, `$B7`, `$C1`, `$C3`, and `$CF` are called only by player script **473**, which the port plays in C#. `$87` (`$80:DE48`) sets standing flag `$1D77` to `$FFFF` and clears `$1D79`, `$1D7B`, `$1D81`, `$1D87`, and `$1D89`; `$B7` (`$80:BC53`) turns the open pointer into the crosshair where it is.

Native `$3F` (`$80:C9DD`) replaces the object flag word at `$1474` with argument **1**. Location **185** actors **1156** and **1157** run script **399**, which writes flags **0**, sets action **0** and facing **4**, then clears the task.

Natives `$92` (`$80:C9D5`), `$CE` (`$80:C9E5`), and `$2C` (`$80:C9F0`) read, OR, and AND that whole word. It includes blocked bit `$0008`, which `$80:AAB3` clears and sets on every move, and on-screen bit `$0004`, which each draw rewrites (`$80:B202`). A script's write to either bit lasts until then, and a hidden object, which is not drawn, keeps it. Hired runner scripts **429**, **489**, and **808** test `$92` for bit `$0008` during a Move to order.

Object record natives use the record address at `$13C4`, and actor record natives the one at `$8D:B032`. A record holds script flags at byte **1**, health or count at byte **2**, and the holder at bytes **3**–**4**. `$02`, `$08`, `$BA`, `$C6`, and `$CC` read them; `$95`, `$33`, `$7A`, `$9F`, `$60`, `$0D`, `$4B`, `$26`, `$6F`, `$C4`, and `$74` write them. A write with no record does nothing. The holder writers, `$6F` (`$80:9CED`), `$C4` (`$80:9CFD`), and `$74` (`$80:CBC7`), write only the holder: the object stays in the room until a script calls `$B8`. All **29** scripts that call `$6F` do so later.

Native `$2B` (`$80:9D4B`) subtracts **1** from record byte **2** and returns `$FFFF` when the result is **0**. A count of **0** wraps to **255** and returns **0**. With no record it returns `$FFFF`.

Native `$CB` (`$80:D192`) returns the actor-table offset at `$1526`. An object made by `$A8` has none and returns `$FFFF`.

Native `$A8` (`$80:A7C2`) creates an object. It has no record, facing **0**, no velocity, and no action, and its box is empty until its script starts an action. Room actors, hired runners, and held items are created the same way and then get their record.

Native `$B0` (`$80:C6C8`) starts mode-**1** straight motion of argument **0** toward the object slot in argument **1**. It writes mode **1**, a zero absolute-X word, that target slot, and the motion flag. Giant Rat actors **625** and **630** on location **295** run script **408**, which calls fight script **821**. That script calls `$B0` to close on the target from native `$07`. Native `$AD` (`$80:C6ED`) is that same mode-**1** motion with the player slot loaded from `$0CDE`. Script **821** calls `$AD` after a close shot. Neither checks the slot; see Actor motion and waits.

Native `$26` (`$80:9D6F`) takes an actor-table offset and an amount. It reads that actor’s state-record address from `$8D:B032`. A zero address leaves the record unchanged. Otherwise it adds the amount’s low byte to record byte **2** and stores **6** when the 8-bit sum is **7** or more. Slap Patch script **60** calls `$26` after Pickup.

Native `$AE` (`$80:A9D9`) resets the object slot: it clears the motion flag (`$7E:40BC`), the current action (`$1054` = `$FFFF`), its box (`$7E:421C`–`$7E:437C`) and its picture, and releases animation frames. Velocity (`$0D3C`, `$0D94`, `$0DEC`), flags, and facing stay, so a moving object coasts on until `$4D` or `$79`. `$80:A882` (`$B8`) calls `$AE` and then marks the slot free. Street helper script **798** calls `$AE`.

Native `$D4` (`$80:D104`) returns the low byte of the progress word at `$7E:2DE4`. New-game play returns **1**. Glass Door actor **603** script **893** compares that byte with **1** on locations **17**, **420**, and **421**.

Native `$A6` (`$80:FF43`) closes every live notice window. Gun Case helper script **652** calls `$A6` after Examine and Buy. Location **380** actor **586** is a Gun Case that waits Examine and Buy.

Native `$C6` (`$80:CB0C`) returns actor record byte **2**, the item count. Gun Case helper script **652** reads that count on the Buy path.

Native `$CC` (`$80:CB1D`) returns the actor record holder word. Unheld stock is `$FFFF`. Gun Case actor **586** Buy reads that holder. Script **180** calls helper **652** with price **3000** and actor offset **343** (actor **49**, Viper H. Pistol, record **514**). Yes spends **3000** and writes Jake’s object number into that pistol’s holder. The case stays in the room, its record flags gain bit **0**, and it no longer waits Buy. A shortfall prints `Not enough money!` and leaves nuyen unchanged. Format: `docs/reverse-engineering/scripts.md`.

Native `$52` (`$80:C431`) pans song volume to argument **0** at the level in argument **1**. `$80:C3E6` builds the left and right volumes, then command **`$0D`** stores them as song volume. Location **8** actor **348** (Maria Mercurial) runs script **460**. While Jake is farther than **100**, that script calls `$52` with slot `$FFFF` and level `255 - (distance >> 1)`, so the song stays centered and quieter with distance.

Native `$77` (`$80:D7A5`) starts a path swarm around argument **0**. Bit **`$80`** of that argument is a kind flag: set creates kind **262**, clear creates kind **140**. The origin object is the argument with bit **`$80`** cleared. The native stores that origin’s fine XYZ, creates **4** members with script **814**, and sets the path XY goals to **`$0100`**. Location **29** actor **747** (Drake, kind **262**) runs script **349**, which calls `$77` with its slot OR **`$80`**. With the bit clear, the members start at the origin coarse position. With it set, `$80:D7D4` reads the position with the bit still in the index, so the members start at values that belong to another object. That is never seen, because script **349** calls `$1E` before it waits and `$1E` places all of them. The port starts them at the origin in both cases. Format: `docs/reverse-engineering/scripts.md`.

Native `$A1` (`$80:D94D`) sets the path swarm XY start-phase goal to argument **0** AND **`$01FE`**. `$77` leaves that goal at **`$0100`**. Script **349** then calls `$A1` with **`$0140`**. Format: `docs/reverse-engineering/scripts.md`.

Native `$BD` (`$80:D956`) sets the path swarm XY speed goal to argument **0** AND **`$01FE`**. `$77` leaves that goal at **`$0100`**. Script **349** then calls `$BD` with **`$40`**. Native `$05` (`$80:D944`) sets the height start-phase goal the same way. Native `$16` (`$80:D95F`) sets the height speed goal the same way. Script **349** calls `$05` and `$16` with **`$0180`**. Format: `docs/reverse-engineering/scripts.md`.

Native `$1E` (`$80:D823`) moves the path swarm one frame. It ignores the argument word. The path starts from the origin XYZ stored by `$77`. Five objects are placed in order: the four members, then the origin. Each placement adds the wave-table sample at the current XY phase, minus **`$40`**, onto a doubled X accumulator and writes fine X as that sum halved. Y uses the same phase plus **`$80`**. Height uses the height phase on a quadrupled Z accumulator and writes fine Z as that sum quartered. After each object, the XY phase advances by `(sample >> 2) - $10` and the height phase by `(sample >> 1) - $20`. A speed index of **`$80`** reads sample **`$81`**. After the five placements, each current speed and start phase steps by **2** toward its goal. Script **349** calls `$1E` once per frame for **200** frames. Format: `docs/reverse-engineering/scripts.md`.

Native `$71` (`$80:90CF`) learns the keyword in the low byte of argument **0**. It walks Jake’s sorted list at `$7E:3CA3` until the `$FF` terminator, skips the insert when that byte is already present, and otherwise inserts it in ascending order. Location **75** actor **421** runs script **414**, which calls `$71` with **Drake**. That script then writes circling-leader word `$1D25` to `$FFFF`. Follower scripts treat **0** in that word as the leader gone. Format: `docs/reverse-engineering/scripts.md`.

Native `$AC` (`$80:D5CC`) starts the swarm orbit around argument **0**. It stores that leader slot, sets circle phase **`$0100`**, clears height phase, both bob phases, circle speed, and circle phase speed, then resets the follower spawn: index **0**, countdown **100**, and shared words `$1D0B`–`$1D29` filled with **`$0180`**. That fill overwrites `$1D25`, so the earlier `$FFFF` write is replaced by **`$0180`**. Script **414** calls `$AC` with the Jester Spirit slot after joining the fight list. Format: `docs/reverse-engineering/scripts.md`.

Native `$8C` (`$80:D604`) moves the swarm orbit one frame. It ignores the argument word. Each call stores circle speed **`$FFEC`**. Circle phase adds circle phase speed `$1D53`, masked to **`$01FF`**. Height phase adds that stored speed, masked the same way. `$AC` leaves circle phase speed at **0**, so the leader stays on circle phase **`$0100`** until a script writes that word. The leader’s fine Z becomes `(wave[height] >> 1) + $0160`. Fine X becomes `wave[circle] + $0680`. Fine Y becomes `wave[(circle + $80) & $01FF] + $0AC8`. Facing is the 8-way direction of circle phase plus **`$20`**. A negative spawn countdown skips followers. Otherwise the countdown drops by **1**. When it reaches **0**, the native creates kind **120** at coarse `(0x019B, 0x0293, 0x0065)` with the next follower script from **85**, **90**, **95**, **99**, **102**, **105**, **106**, and **112**, stores that slot, and sets the countdown to **8**. After the eighth follower the countdown is **`$FFFF`**. The first follower waits **100** `$8C` calls after `$AC`. Follower index **5** writes circling-leader word `$1D25`. Script **414** calls `$8C` in its orbit loop, then writes circle phase speed **8** at counter **`$00F0`** and **0** at **`$0130`**. Format: `docs/reverse-engineering/scripts.md`.

Native `$5E` (`$80:D6DC`) bobs argument **0** one step on the first bob phase. Each call adds **`$20`** to that phase and keeps **`$01FF`**. Fine Z becomes `(wave[phase] >> 3) + $0160`. Fine X and Y stay put. `$AC` leaves the first bob phase at **0**, so the first `$5E` uses phase **`$20`**. Location **75** actor **419** (Jester Spirit, kind **120**) runs script **276**, which sets action **2** facing **3**, waits one frame, then calls `$5E` each loop while circling-leader word `$1D25` is nonzero. Format: `docs/reverse-engineering/scripts.md`.

Native `$65` (`$80:D703`) bobs argument **0** one step on the second bob phase. Each call adds **`$20`** to that phase and keeps **`$01FF`**. The wave sample is taken at `(phase + $0100) & $01FF`. Fine Z becomes `(wave[sample] >> 3) + $0160`. Fine X and Y stay put. `$AC` leaves the second bob phase at **0**, so the first `$65` uses phase **`$20`** and sample **`$120`**. Location **75** actor **418** (Jester Spirit, kind **120**) runs script **301**, which sets action **2** facing **4**, waits one frame, then calls `$65` each loop while circling-leader word `$1D25` is nonzero. Actor **422** runs the same script. Format: `docs/reverse-engineering/scripts.md`.

Natives `$31`, `$32`, `$35`, `$36`, `$37`, `$38`, `$39`, and `$3A` (`$80:D731`–`$80:D75B`) each advance argument **0** one orbit step on one follower phase. `$31` uses follower phase **0**; `$32` uses **1**; `$35`–`$3A` use **2**–**7**. Each call adds **8** to that phase and keeps **`$01FF`**. `$AC` leaves every follower phase at **`$0180`**, so the first call uses phase **`$0188`**. Fine Z is `(rise + $0174)`. Rise is `wave[phase] * 2` when that product is at least **`$28`**; otherwise rise is `((`$28` - wave[phase] * 2) >> 1) + `$28``. Fine X becomes `wave[(phase + $80) & $01FF] + $0648`. Fine Y stays put. Location **75** follower scripts **85**, **90**, **95**, **99**, **102**, **105**, **106**, and **112** each set action **5** and a sprite mode, then call their matching native and wait one frame for a script-local count while circling-leader word `$1D25` is nonzero. Script **85** uses sprite mode **`$8001`** and count **`$BE`**. After that count, a living leader makes the follower call helper **628**. Script **85** passes point **0**; **90**, **95**, **99**, **102**, **105**, **106**, and **112** pass points **1**–**7**. Format: `docs/reverse-engineering/scripts.md`.

Native `$D8` (`$80:8D4E`) jumps argument **0** toward location point argument **1**. The point’s coarse XYZ become fine coordinates `<< 2`, the same lookup `$B5` uses. `$80:8D95` then sets velocity toward that fine point. The step count is `(|dx| + |dy| + |dz|) >> 4`, or **1** when that sum is **0**. Each axis velocity is the signed delta divided by the low byte of that count. A count of **256** divides by **0**, and `$80:8DF2`–`$80:8E32` turn that quotient into velocity **0** for either sign. Height velocity then adds half the step count, so the object rises. The native returns the step count. Helper **628** uses that count as the timer wait after the jump. Script **414** writes script word offset **`$12`** to **`$FFED`** on the first orbit-loop increment, so **628** takes the `$D8` path. An unplaced slot or a point index past the location list leaves the object unchanged and returns **0**. Format: `docs/reverse-engineering/scripts.md`.

Native `$18` (`$80:D5EA`) resets the circle follower spawn. It takes no argument words. Follower index becomes **0**, spawn countdown **100**, and shared words `$1D0B`–`$1D29` fill with **`$0180`**. Leader slot, circle phase, height phase, both bob phases, circle speed, and circle phase speed stay as they were. `$AC` already runs this reset when the swarm orbit starts. After helper **628** returns, follower script **112** calls `$18` and ends. That fill overwrites circling-leader word `$1D25` with **`$0180`**, so later `$8C` calls spawn the eight followers again after another **100** steps. Format: `docs/reverse-engineering/scripts.md`.

Native `$09` (`$80:D228`) starts a **12**-member Naga swarm around argument **0**. Cartridge object slots are even bytes, so bit **0** of that argument is a kind flag: set creates kind **223**, clear creates kind **77**. The origin object is the argument with bit **0** cleared. The native stores that origin’s fine XYZ, then creates the **12** members at coarse `(160, 380, 64)`. The first four members run scripts **647**, **643**, **634**, and **627**. The other eight run script **621**. It then copies the origin XYZ and clears three swarm timers. Only helper **11** calls `$09`, always with the calling Naga's own slot, and it sets bit **0** when bit **`$40`** of its fourth local is set. Scripts **496** and **501** (actors **283** and **286**, kind **77**) pass **1** there, so the bit is clear. Scripts **506** and **392** (actors **285** and **287**, kind **223**) pass **`$C0`**, so it is set. The members therefore always have the Naga's own kind. The port keeps slot indices **0–43**, where bit **0** is part of the index, so it uses the calling object as the origin and gives the members its kind. Format: `docs/reverse-engineering/scripts.md`.

Native `$A9` (`$80:D2AF`) aims or steps that Naga swarm. It takes four argument words and returns no bytes. Arguments **2** and **3** are unused. When argument **0** is **1**, argument **1** is a location point index: that point’s coarse XYZ become fine goals `<< 2`. A point index past the location list leaves the goals unchanged. Any other argument **0**, including **0**, steps the swarm one frame. Origin fine X and Y each move **2** toward the matching goal. An origin already on the goal still steps **2** past it, so a settled origin oscillates by **2**. Origin fine Z stays put; the stored Z goal is unused. The first height timer (`$1D4F`) adds **`$0A`** and the second (`$1D51`) subtracts **8**, both kept to **`$01FF`**. Thirteen objects are placed in order: the **12** members, then the origin. Each object takes the current origin fine X. Fine Y starts **24** below that origin and drops another **24** for each later object. Fine Z is the two wave-table samples at the current timers, plus **`$E8`**. The first object of a step whose second timer was **8** or more also adds **1**: `$80:D356` adds with the carry left by `$80:D32E`. After each object the first phase drops by **2** and the second rises by **`$1E`**; these are copies (`$1D53`, `$1D55`), so the timers keep their values. Helper **11** on location **153** sets the goal to point **0** on the first loop, then waits one frame and steps. Point **0** is coarse `(436, 592, 64)`. When the loop counter reaches **800**, helper **11** sets the goal to point **1**. Format: `docs/reverse-engineering/scripts.md`.

Native `$85` (`$80:8C08`) returns the nearest party member to argument **0**. An off-screen caller returns `$FFFF`. While encounter lock `$1D87` is **0**, the search walks party slots from group tail `$2DE6` down to **0**. A nonzero lock searches only party slot **0**. Distance is `|dx| + |dy| + |dz|` on fine XYZ. A member with flag `$1000` or a blocked line of sight is skipped. The nearest remaining member wins; equal distances keep the later party slot because the walk starts at the tail. No remaining member returns `$FFFF`. Location **153** helper **11** creates kind **220** running script **260**. That script sets action **0** facing **0**, waits **2** frames, then calls `$85` with its object slot. `$FFFF` frees the object. Format: `docs/reverse-engineering/scripts.md`.

Native `$60` (`$80:CB6F`) writes actor record flags. It takes two argument words and returns no bytes. Argument **0** is an actor-table offset. The routine reads that actor’s state-record address from `$8D:B032`. A zero address leaves the record unchanged. Otherwise it stores the low byte of argument **1** as record byte **1**. Location **189** actor **114** (Street Doc) runs script **196**, which pushes **0** and **`$3F0`** and calls `$60`, writing **0** to actor **144** (Secretary, record **271**). Format: `docs/reverse-engineering/scripts.md`.

Native `$11` (`$80:D968`) writes `$FFFF` to location-end word `$1FF6`. It takes no argument words and returns no bytes. Location **237** actor **291** runs script **66**, which calls `$11` after its notice waits. The location loop then returns because `$1FF6` is nonzero.

Native `$25` (`$80:C6C3`) starts mode-**0** straight motion of argument **0** toward the object slot in argument **1**. It writes mode **0**, a zero absolute-X word, that target slot, and the motion flag. Native `$21` is that same mode-**0** motion with the player slot loaded from `$0CDE`. Location **239** Ghoul actors **638** and **639** run script **108**, which calls `$07` and then `$25` to close on that target.

## Actor motion and waits

`$80:C68F` (`$80`) and `$80:C694` (`$1D`) start a walk to a location point. Argument **0** is the object slot. Argument **1** is the point index. The point’s coarse X and Y become fine destination words `<< 2`. Z is unused. `$80` writes motion mode **0**. `$1D` writes mode **1**. Both set the motion flag to **1**. A point index past the location list leaves the object unchanged. Native `$B5` (`$80:D0D5`) still places the object on the point immediately, including Z, and clears motion.

Each location frame, after the scripts, `$80:AF51` updates every object that is not halted, Jake included. `$80:AAB3` runs pathing while the motion flag is nonzero, then applies velocity. Pathing decrements the motion flag and returns while the result is still nonzero, so a newly started walk aims on the first update and then every **2** frames. `$80:C7DC` measures `|dx| + |dy|` on fine X/Y. When destination X is **0**, destination Y is an object slot and the goal is that object’s current fine X/Y. A removed object’s slot keeps its last position, so the walk goes on to there. Slot `$FFFF` (no target) is not refused: `$0E44` and `$0E9C` plus `$FFFF` read `$0E43` and `$0E9B`, the unused high byte of the last slot’s velocity Z and the high byte of the first placed object’s X, next to the first slot’s empty position. That is X **0** and Y below **16**, so the object walks toward the room’s **0, 0** corner. The port uses exactly **0, 0**. Fight script **394** does this when `$07` finds nobody. The differences are signed 16-bit words, so a goal of `$FFEC` lies left of the room. A sum below **16** zeros X/Y velocity and ORs arrived bit **4** into the waiting script. The object stays where that last step left it.

Mode **0** (`$80:C8E3`) picks an 8-way facing toward the goal: Y-cardinal when `(|dy| >> 1) >= |dx|`, X-cardinal when `(|dx| >> 1) >= |dy|`, otherwise the matching diagonal. The new velocity applies at once, but the object turns only when the facing equals the one from the aim before, which the mode word `$7E:4114` keeps as `facing * 4 + 2`. The first aim always turns. Mode **1** (`$80:C81D`) walks one axis at a time: X while `|dx|` is at least **12**, otherwise Y while `|dy|` is at least **12**. A previous blocked step sets flag `$0008`; mode **1** then walks the other axis for **30** frames. `$80:C89F` does not change the preferred axis (bit **2** of `$7E:4114`), so the next free aim returns to it. Facing **2** / **6** are `+X` / `-X`. Facing **0** / **4** are `+Y` / `-Y`. Action **2** uses speed-**4** steps: cardinals **4**, diagonals **3**. Any other action uses speed-**2** steps: cardinals **2**, diagonals **2**. The test compares the whole action word `$1054`, and a finished one-shot has bit `$8000` set (`$80:AC28`), so a finished action **2** walks at speed **2**. Objects whose flags include `$0040` test walk volumes after each axis, same step and climb limits as Jake. `$80:C792` (`$3B`) clears the motion flag and leaves velocity.

Street Doggie script **321** calls `$80` with points **12**, **8**, **11**, **13**, and **14**, and waits mask **4** after each of those walks.

`$80:A912` starts an action. Speed is record byte **0**. The frame-count byte XOR `$80` supplies the cycle length in bits **0–6**. The action timer starts at `$80` and adds speed each frame; a sum of `$80` or more advances a frame. A speed of **0** advances on that first frame, then stays put. A looping action has ROM count-byte bit **7** set and never raises animation-end. Jake walk action **2** count byte `$84` loops. A one-shot action has that bit clear, plays the cycle once, then on the next advance ORs animation-end bit **8** into the waiting script and marks the action finished. Setting the same unfinished action is a no-op. Setting a finished action starts it again. Miss-spark script **128** sets action **0**, waits mask **8**, then removes the object. Kind **230** action **0** has speed **64** and frame count **3**. Fridge Door script **320** waits mask **8** after the open action. `$80:A9D9` (`$AE`) clears motion, velocity, and the action timer.

The first advance shows frame **0**, and each later advance shows the next picture in the facing’s list (`$80:ABBC`). A looping action returns to frame **0** after its last frame. A finished one-shot keeps its last frame. Jake’s walk has speed `$11` and **4** frames, so on steps counted from **1** it shows frame **0** at step **1**, frame **1** at **8**, frame **2** at **16**, frame **3** at **23**, and frame **0** again at **31**.

`$80:AA3C` (native `$6A`) turns an object. The same facing is a no-op. A looping action keeps its place in the cycle and sets the timer to `$80`, so the next step advances one frame in the new facing. A one-shot action, finished or not, starts again in the new facing. Pathing, party trail, combat, and player turns all use this routine.

`$80:DE91` animates Jake from the pad. A direction starts action **2** when the standing flag `$1D77` is nonzero, clears that flag, then turns Jake. A blocked step still animates. No direction starts action **0** when `$1D77` is **0**, then sets it to `$FFFF`. Location setup starts with `$FFFF`, and script **473** starts with action **0**.

A follower on the party trail uses action **2** while Jake moves and action **0** while the trail is still. `$80:BAA5` compares Jake’s position with the last trail entry and sets still flag `$0D36` to `$FFFF` when they match or while hit frames `$1D81` are nonzero, otherwise **0**.

A wait whose mask includes arrived or animation-end stays waiting until that bit is set in the script event word. The wait does not complete those bits on the next frame.

Native `$47` (`$80:A8DE`) returns argument **0**’s signed velocity Z word. It takes one argument word and returns **2** bytes. A slot that is not placed returns **0**. Location **290** actor **748** (Drake) runs script **415**, which creates kind **`$8D`**, aims it with `$73`, then reads that object’s velocity X, Y, and Z with `$44`, `$46`, and `$47`.

Native `$B3` (`$80:D96F`) returns the signed half of argument **0**. It takes one argument word and returns **2** bytes. `$80:D96F` is `LDA $00` / `ASL A` / `ROR $00`, an arithmetic right shift. Script **415** halves the `$47`, `$46`, and `$44` results, then writes those three words back with `$79`.

Native `$8F` (`$80:D166`) forgets the keyword in the low byte of argument **0**. It takes one argument word and returns **2** bytes. It walks Jake’s sorted list at `$7E:3CA3` until the `$FF` terminator. A missing id returns **0**. A match copies the following bytes, including that terminator, down by one and returns `$FFFF`. Location **321** actors **1152** and **1154** run script **757**, which waits **`$4F6`** frames or a held `$F0F0` button, then forgets **HitMen**, **Maria**, **Lone Star**, **The Cage**, **Grinder**, and **Tickets**.

Native `$2A` (`$80:E218`) stops the Cortex bomb. It takes no argument words and returns **0** bytes. It writes hours `$FFFF` and leaves frames unchanged. Location **346** actor **525** runs script **689**, which puts the glove away with `$45` and then calls `$2A`.

Native `$D7` (`$80:9B49`) chooses a Use-on target. It takes no argument words and returns **2** bytes. `$80:9BC3` opens the action glove, moves it, and waits for newly pressed `$C0C0` (A, B, X, or Y). No hit, or a hit outside fine reach `|dx| + |dy|` below **129** and `|dz|` below **129**, returns `$FFFF`. Too far also prints text number **0** for **60** frames. An in-range hit returns `$1526` of that slot, the actor-table offset. Held Scalpel script **827** calls `$D7` after `Use on:`.

Native `$5C` (`$80:CAD6`) returns the kind flags of an actor-table offset. It takes one argument word and returns **2** bytes. `$80:CAD6` loads the kind index at `$8D:B034,X`, multiplies by **6**, and returns `$8C:EFB4,X`. Script **133** uses bits `$8000` and `$4000` of that word to choose the Scalpel refusal notice.

Native `$C0` (`$80:9BB6`) chooses a Use-on target and returns the object slot. It takes no argument words and returns **2** bytes. `$80:9BB6` writes `$FFFF` to `$1D89`, calls `$80:9BC3`, then clears `$1D89`. While `$1D89` is set, the action glove can hit Jake. The reach, cancel, and too-far rules match `$D7`. The result is the hit slot from `$01FA`, or `$FFFF`. Held Slap Patch script **788** calls `$C0` after `Use on:`.

Native `$8E` (`$80:9B3C`) chooses a Give-to target and returns the actor-table offset. It takes no argument words and returns **2** bytes. `$80:9B3C` writes `$FFFF` to `$1D89`, calls `$80:9B49` (`$D7`), then clears `$1D89`. While `$1D89` is set, the action glove can hit Jake. The reach, cancel, too-far, and actor-table offset rules match `$D7`. Held Beretta helper **17** calls `$8E` after `Give to:`.

Native `$75` (`$80:9C98`) gives the item in argument **0** to the actor-table offset in argument **1**. It takes two argument words and returns **0** bytes. A slot with no record returns immediately. Otherwise `$80:9C98` writes argument **1** into that record’s holder. It then walks the **13** runner rows from the last to Jake, comparing the armour object and then the weapon object of each, and stops at the first match. When two runners have the same item equipped, only the later one in the list changes. A matching armour object restores that runner’s new-game armour object and rating. A matching weapon object writes that runner’s new-game weapon object, then writes that same 16-bit object word into weapon kind and damage, and writes the object’s low byte into weapon range. Held Iced Tea script **89** calls `$75` after a Give-to hit on bartender actor **891**. The walk starts one row too far, at `X` = `$68`, and so compares magic-point bytes first; the port leaves that row out.

Native `$BB` (`$80:9C67`) does the same for an item with no object in the room. Argument **0** is the item’s actor-table offset and argument **1** the new holder. Fence script **483** (dialogs **16**, **21**, and **26**) reads the item from script word **14** (byte offset `$1C`), and after Yes calls `$BB` with holder **`$BAD`** and adds the price with `$98`. Item `$B21` sells for **1,000** nuyen.

Native `$84` (`$80:CD67`) returns the player object slot `$0CDE`, the same as `$28`. **14** scripts call it, mostly to aim a shot (`$10`) or a throw (`$62`) at Jake.

Native `$1F` (`$80:D0CC`) returns the kind index of an actor-table offset. It takes one argument word and returns **2** bytes. `$80:D0CC` loads the kind index at `$8D:B034,X`. Held Credstick script **683** calls `$1F` after a Use-on hit that is not one of its listed Video Phone offsets.

Native `$42` (`$80:9D31`) returns `$FFFF` when the actor-table offset in argument **1** has a record whose holder equals argument **0**. It takes two argument words and returns **2** bytes. A zero record pointer returns **0**. `$80:9D31` loads `$02` as the actor-table offset, reads that actor’s record at `$8D:B032,X`, then compares the holder at `$7E:0003,X` with `$00`. Bouncer script **409** calls `$42` with Tickets offset **`$237`** and holder **`$FCE`**.

Native `$A2` (`$80:F91D`) waits for a newly pressed B, Y, Select, A, or X. It takes no argument words and returns **0** bytes. Each loop waits one frame (`$81:B05D`), updates newly pressed `$01EA` (`$80:9D9D`), and repeats while `$01EA` AND `$E0C0` is **0**. That loop is inside the native, so scripts, objects, and notice timers all stand still until the press. Phone script **518** calls `$A2` after `You don't have any numbers to call.`

Native `$6D` (`$80:E17D`) appends argument **0** to the phone-number list at `$7E:3C1C`. It takes one argument word and returns **0** bytes. `$80:E180` walks that word list, returns when the id is already present, and otherwise writes the id into the first **0** slot and writes a new **0** terminator in the following word. Ripped Note script **581** calls `$6D` with **`$4F`** after Examine.

Native `$89` (`$80:E199`) lists the phone-number ids at `$7E:3C1C` and returns the chosen `$80:D980` text number. It takes no argument words and returns **2** bytes. An empty list returns **0** and opens no menu. Otherwise `$80:E199` opens a window at left **14**, top **5**, **16** columns, **7** rows, looks up each list id in `$80:D980`, and calls menu `$80:A654` with **Exit** (`$70C8`) as row **0**. `$80:A654` moves with up and down, confirms on newly pressed B, Y, Start, A, or X (`$D0C0`), and returns the selected row. Select (`$2000`) returns `$FFFF`. `$89` returns **0** for `$FFFF` or row **0**. Any later row returns the matching list id. Phone script **518** calls `$89` after `Please dial number.`

Native `$9A` (`$80:CBE9`) ORs argument **1** into the script word at even byte offset argument **0**. It takes two argument words and returns **0** bytes. `$80:CBE9` loads `$7E:3BBB,X` with `X` from `$00`, ORs `$02`, and stores the word back. Sassie script **346** calls `$9A` with offset **2** and bits **1**.

Scripts run newest first, and each one counts its wait down just before it runs (`$80:C1B3`). A script that another script calls runs in its caller's place, and the caller goes on in the frame the called script ends. Halting an object (`$80:8E96`) holds the script bound to it, with the frames left in its wait, and no other script. Format: `docs/reverse-engineering/scripts.md`.

### Window and target natives

Native `$13` (`$80:9B23`) opens the action list for the mask in its argument and returns the chosen bit, or **0** for Exit and cancel. A mask with no action returns **0** and opens no window (`$80:9AB8`).

Native `$72` (`$80:CD13`) opens Yes and No in a window of `6×4`. Argument **0** is its left cell and argument **1** its top cell. Shop script **77** asks at `(24,9)`.

Natives `$D7`, `$8E`, and `$C0` open the glove and wait for a target. `$D7` (`$80:9B49`) and `$8E` (`$80:9B3C`) return the target's actor-table offset from `$1526`, `$C0` (`$80:9BB6`) its slot. No target returns `$FFFF`, and so does a target that is too far away. An object with no actor holds `$FFFF` at `$1526`, so `$D7` and `$8E` treat it as no target.

Native `$7D` (`$80:E2D9`) asks for the Matrix. Argument **4** is the decker. The Computer skill comes from byte **9** of that runner's record (`$80:E31B`), and the health from the object record of the party member (`$80:E335`). The health at the end goes back to that same record, whose address is kept at `$1DAF` (`$80:CC45`), so a hired decker does not change Jake's health. See **Decker** under Matrix for the cases where the search goes wrong.

### Not verified

- **Object bound to a finished script.** `$136C` keeps an object's task slot after its script ends, unless the script calls `$5B`. The next script to start takes that slot (`$80:C366`, `$80:C298`), so events and halts for the old object would reach the new script. The port never delivers them. Matching this needs the cartridge's task slot numbers. An object created without a script would keep a stale `$136C` too, but every shipped creator passes a script.
- **Script scratch bytes.** The cartridge does not clear a new script's scratch bytes, so a script that reads one before writing it gets whatever the last task left there. The port starts them at **0**. A static check flags **14** scripts that might do this (such as **151** and **794**); they have not been read one by one.
