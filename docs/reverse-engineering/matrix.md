# Matrix

USA Matrix maps, texts, cyberdeck entry, ICE, and downloads. Confirmed against `rom/Shadowrun (USA).sfc` and bank `$80` / `$81` assembly. Skip PPU map upload, HDMA window split, and OAM packing. Runtime C# loads decoded `assets/matrix/`.

Observable rules: `docs/behavior.md`.

## Entry

Native **`$7D`** (`$80:E2D9`) takes five argument words: system, return location, extra-node bits, message list, decker object number. It writes scene request `$1D05` = `$FFFE`, stores the return location at `$7E:2DE2`, sets deck memory `$1DA9` to **`$40`**, and copies the three bytes to `$1DAB` system, `$1DAA` extra nodes, `$1DAC` messages.

The decker object is looked up in the 13-word table `$80:9683`. The matching runner record pointer comes from `$80:969D` / `$80:96B7`. Computer skill is record byte **9**, stored at `$1DA8`. Jake’s record is `$7E:3BFB`. The same object is then found in the hired party at `$7E:2DF0`; that member’s object record health (record byte 2) is stored at `$1DA7`, and the record pointer at `$1DAF`. A miss leaves the previous Computer or health bytes. The party search starts at the runner's own table index, not at the group tail (`$80:E329`), so Jetboy (index **2**) is missed in the fourth party slot. Indexes **8** and **10** start past the four words, in `$7E:2DF8` (fights left) and `$7E:2E00` (object pool), which never hold their numbers. Then come the words past the tail, which `$80:A255` leaves behind.

`$80:CC1B` sees request `$FFFE` and calls `$81:C387`. After the Matrix returns, `$80:CC45` writes `$1DA7` back to the record at `$1DAF` and reloads the return location.

Scripts **645**, **743**, **868**, **873**, **874**, **878**, **882**, **885**, and **888** call native `$7D`. Script **743** is the jack-in used with object `$08B2`.

## Scene load

`$81:C387` first runs the scene list at `$81:CD6F`, then unpacks four Golomb-LZ streams through `$80:F26E`. Runtime `assets/matrix/` stores the seventeen system maps, the far map, the character map, and the scene-list CHR.

| Stream | USA PC | Size | Role |
| --- | --- | --- | --- |
| `$86:FC24` | `0x37C24` | `$140` | Matrix character map |
| `$89:EC9C` | `0x4EC9C` | `$800` | Far background map |
| `$89:E1CF` | `0x4E1CF` | `$8000` | 32×32 system maps **0–15**, unpacked to `$7F:0216` |
| `$89:EBCC` | `0x4EBCC` | `$800` | System map **16**, unpacked to `$7F:8216` |

System `n` uses the map at `$7F:0216 + n * $800` (`$81:C3E6`-`$81:C3F3`). The last stream lands right after the first sixteen maps (`$81:C3D9`-`$81:C3E2`), so it is system **16**, the AI computer. Each cell is a little-endian word; the tile id is the low **10** bits and the palette is bits **10**–**12**. Tile **`$07`** has palette **5**, **6**, or **7**, so the palette is stored per cell. A tile changed during a run gets palette **4** (words `$1001`, `$1002`, `$1007`, `$1040`–`$1042`). `$81:B490` records every tile **`$21`–`$27`** as a password-node column and row. `$81:B7D5` places the persona on the first tile **`$59`**. System **0** starts at column **10**, row **13**. System **2** starts at **(13, 14)** and has a CPU tile **`$20`**.

`$81:C35C` queues message list `$1DAC` from the six pointers at `$81:C4D2`. Each list is a count byte and long text pointers. List **0** is the datajack malfunction text. Lists **1–5** are the Allegiance Alpha, Drake HQ, Aneki, Drake volcano, and Matrix Systems logins.

## Texts

`$81:C4F6`–`$81:CD6F` holds **22** zero-terminated texts. Bytes **`$20`** and above are characters. `$01`–`$03` select a palette, `$04` is a newline, `$05 n` waits `n` writer steps, `$06` steps one character back. The port stores the texts with these codes. In `FOUND X IC!` letter **8** is replaced by the count (`$81:B945`).

| USA | Text |
| --- | --- |
| `$81:C4F6` | Datajack malfunction |
| `$81:C57D` | `ATTACKED BY IC` |
| `$81:C58F` | `EXEC. COMBAT.EXE` |
| `$81:C5A3` | `COMBAT SUCCESSFUL` |
| `$81:C5B8` | `COMBAT FAILED!` |
| `$81:C5CA` | `FOUND X IC!` |
| `$81:C5D9` | `JACKED OUT..` |
| `$81:C5EB` | `CONDITION: OK` |
| `$81:C5FF` | `EXEC. TRANSFER.EXE` |
| `$81:C615` | `PHONEBOOK RECEIVED.` |
| `$81:C62C` | `DATA RECEIVED.` |
| `$81:C63E` | `PROGRAM MODIFIED.` |
| `$81:C653` | `GUARD IC DESTROYED...` |
| `$81:C66E` | `LINES OPENED..` |
| `$81:C680` | `PASSWORD NEEDED..` |
| `$81:C695` | `ERROR : OUT OF STORAGE` |

## Grid run

After the login texts, `$81:C387` copies decker health to `$1770`, zeros shown health `$176E`, memory, and the data / CPU / download bits, and sets the memory limit from `$1DA9`. A zero message list jumps to `$81:C4B7` and never shows the grid.

Otherwise `$81:BFE6` starts the persona facing right, `$81:B52C` opens extra-node gates, and the frame loop runs until newly pressed X (`$01EA` bit `$0040`) or shown health reaches **0**. Shown health and shown memory each step by **1** toward the live values (`$81:B430`). The health gauge draws shown health `>> 1`. Jack-out queues `JACKED OUT..` and runs **60** frames. Exit writes health to `$1DA7`, data bits `$1774` to `$1DAE`, and download bits `$1776` to `$1DAD`. Scripts read those two bytes after a run.

## Persona

A map tile is **16** pixels. The persona acts only when X and Y are multiples of **16**. Headings are **0** up, **4** right, **8** down, **12** left. Held pad directions come from `$01E6`. One direction steers; any other combination stops.

`$81:BA34` dispatch: stop, or turn toward the held heading, or step. A turn changes heading by **2** every **5** frames and takes the long way when the delta is **8** or more. The tile ahead is read with the heading’s map step (`$81:BB43`: up `-$40`, right `+$02`, down `+$40`, left `-$02` bytes).

Walkable tiles are **`$01`–`$0F`**, **`$50`–`$57`**, and **`$59`**. Tile **`$00`**, tile **`$58`**, and tiles **`$10`–`$4F`** block. Path tiles **`$01`** and **`$02`** run at **4** pixels per frame. Other open tiles step at **1** pixel per frame. Track tiles **`$03`–`$06`** keep the run going and can turn the heading (`$81:BC30`).

On a grid point the persona counts IC tiles **`$08`–`$0F`** in the eight neighbours (`$81:B97D`). The first nonzero count writes that digit into `FOUND X IC!`. Standing on an IC tile deals `draw below damage + 1`, pushes the persona one tile backward, and queues `ATTACKED BY IC`. IC damage ranges at `$81:B9FB` are **6, 12, 18, 24, 30, 36, 42, 48**.

## Node actions

A and B act on the tile one step ahead while the persona is on a grid point in the control state. Newly pressed B is `$01EA` bit `$8000`. Newly pressed A is bit `$0080`.

**B** (`$81:C0CE`):

- Tile **`$07`**: lose **1** health.
- Tile **`$20`**: open gates on the four sides whose tiles match `$81:B617` (**63**, **62**, **63**, **62**). A nonzero gate count queues combat and `LINES OPENED..`.
- Tiles **`$21`–`$27`**: if the matching CPU bit is clear, queue `PASSWORD NEEDED..`. Node `$21` uses bit **1**.
- Tiles **`$08`–`$0F`**: COMBAT.EXE. Draw below **7**. The fight succeeds when that draw is below Computer skill. Success places an IC object on the tile ahead and queues `COMBAT SUCCESSFUL`. Failure deals `draw below damage + 1` and queues `COMBAT FAILED!`.
- Tiles **`$10`–`$17`** or **`$40`**: OR the data bit (tile `$40` uses word **`$0605`**), write tile **`$41`**, drop every IC in the surrounding room (`$81:B6DC`), and queue `GUARD IC DESTROYED...` when any IC fell. The room is the rectangle bounded by tile **`$00`**, found by walking left and up to a tile **`$00`–`$02`**.

**A** (`$81:C249`):

- Tiles **`$20`–`$27`**: store **10** memory, then queue `PHONEBOOK RECEIVED.`
- Tiles **`$10`–`$17`**: OR the data bit, store `index + 1` memory, write tile **`$40`**, queue `PROGRAM MODIFIED.`
- Tiles **`$18`–`$1F`**: OR the download bit, store `index + 1` memory, open gates for that bit, write tile **`$42`**, queue `DATA RECEIVED.`

`$81:C219` adds the size to memory `$176C`. A sum at or above the limit becomes **`$40`**. A value at or above **`$40`** queues `ERROR : OUT OF STORAGE` and leaves memory unchanged. Download sizes at `$81:C2ED` and `$81:C353` are **1** through **8**. Bit masks at `$81:C291` are `1 << index`.

An object writes its tile to the map from the first frame, and to the screen when its animation ends (`$81:B8CC`). The words are at `$81:B90C`: kind **2** (IC) `$1007`, kind **3** (gate above or below) `$1002`, kind **4** (gate at the side) `$1001`.

## Pictures

The scene list loads four-colour letters at word `$0000` and sixteen-colour tiles at `$4000`. The same **128** colours at `$89:E0CF` go to the backgrounds and the sprites. Map tile `id` is a 16×16 cell that starts at tile `(id & ~7) * 4 + (id & 7) * 2` (`$81:B476`). The far map is tile **`$5A`** everywhere.

| Item | USA |
| --- | --- |
| Standing pictures, by heading | `$81:BBA3` |
| Walking pictures, by heading | `$81:BB93` |
| IC and gate pictures | `$81:BE6E` |
| Blink colours **0** and `$01E0` | `$81:BF91` |
| Meter tiles | character map letters `$80` full, `$81`–`$87` part, `$88` empty, `$89` end |

Sprite tile numbers start at `$180`. The persona uses sprite palette **2**, the vanish pictures palette **1**. `$81:BD82` clears carry before the Y subtraction, so a sprite is one row higher than its position and lines up with the tiles.

Checked on **2026-12-31** against Mesen screenshots of systems **0**, **2**, **5**, and **7**: login, flash, grid, opened gates, a run, and a jack-out match in every pixel, and the persona, camera, cursor, and meters match in each of **455** frames.

## Cyberdeck stats

New-game Jake has Computer **1**, health **30**, and deck memory **`$40`**. COMBAT.EXE with Computer **1** succeeds only on draw **0**. Memory holds at most **`$40`**.

Asset layout: [extracted-assets.md](extracted-assets.md).
