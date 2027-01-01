# Animation inventory

Everything the USA cartridge changes on screen over time, and whether the port plays it. Confirmed against `rom/Shadowrun (USA).sfc` and banks `$80` / `$81`.

A row is **working** only when a test covers every user of that system. Matching timing and pictures does not prove it looks right; each system also needs a look in the running Host.

## How the list was built

- The location loop is `$80:962E`. Each frame it calls `$81:8877` (flash), `$81:8076` (colour cycles), input, pointer, scripts, `$80:DE5E` (player hit), `$80:AF51` (motion, then action frames), `$80:BAA5` (party trail), camera, sprite drawing, notices, and the Cortex bomb.
- The location vertical-blank routine is `$80:C122`. It copies scroll, palettes, colour cycles, sprite tiles, and the pointer, then steps the brightness fade `$81:B08D`.
- `$80:C0D9` installs the vertical-blank routine. Its only two callers install `$80:C122` and the empty routine `$81:EBD6`. Scene lists install the callbacks for the other screens.
- Every other frame wait (`$81:B05D`, `$81:EE7C`) in banks `$80` and `$81` was listed and its loop identified.
- All **936** scripts were searched for writes to the flash word `$1FF8` and calls to fade native `$55`.

## Rooms and combat

| System | USA | Users | Port |
| --- | --- | --- | --- |
| Action frames | `$80:ABBC`, `$80:A912`, `$80:AA3C` | **175** of **275** kinds have a multi-frame action | **working** |
| Object and pointer motion, camera follow | `$80:AAB3`, `$80:BE3D`, `$81:8C2E` | All rooms | Played; not part of this check |
| Player hit shake | `$80:DE5E` | Jake, **11** frames | Played; not part of this check |
| Hidden objects | `$80:B8AF` | Every room; see below | **working** |
| Colour cycles | `$81:8076`, `$81:80C4` | **30** drawings; see below | **working** |
| Jake’s aim, fire, and cast poses | `$80:DFDE`, script **473** | Jake | **working** |
| Screen flash | `$81:8877`, word `$1FF8` | Scripts **43**, **66**, **325**, **328**, **335**, **341**, **349**, **415**, **480**, **492**, **517**, **743** | **working** |
| Brightness fade | `$81:B068`, `$81:B08D` | Every room change (`$80:A44C`); native `$55` in script **393** | **working** |
| Talk portrait wipe | `$80:8F3A` opens, `$80:8F97` closes, **11** frames each | Conversations | **working** |
| Status portrait wipe | `$80:E3FD`, **11** frames | Status sheet | **working** |

### Hidden objects

`$80:B8AF` skips an object when flag `$0080` is set or its picture word `$7E:3F5C` is **0**. `$80:A7C2` clears that word when the object is placed, `$80:A9D9` (native `$AE`) clears it again, and only a frame advance writes it. So an object is invisible until a script starts an action on it.

The port once drew them. After **60** idle frames across the **189** room headers that was **121** objects with no action started and **29** with flag `$0080`. The new-game morgue has several: two `JAKE` objects, Tickets, Torn Paper, a Credstick, and a Heavy Dude.

### Screen flash

`$1FF8` bit **0** darkens the scenery, bit **1** plays one **8**-frame white flash, bit **2** pulses red every **32** frames, and a negative word removes the colour. The wave table is `$80:D399`, not in bank `$81`. Rules: `docs/behavior.md`, **Screen flash**.

### Colour cycles

| Palette | Furniture types | Drawings |
| --- | --- | --- |
| `$20` | **511**, **517** | 6, 79, 80, 131, 133–136, 152–157 |
| `$21` | **512**, **518** | 6, 106, 131, 133–137, 152–157 |
| `$25` | **92**, **164**, **178** | 16, 17, 19, 25, 28, 55, 56, 65 |
| `$2A` | **192**–**203** (most), **329**, **347**, **348** | 70, 71 |
| `$31` | **230**, **231** | 9 (locations **1**, **13**, **14**, **16**, **416**–**419**) |
| `$3C` | **220**, **326**, **328**, **412**–**414**, **481** | 38, 86 |

Floor tiles use a cycle palette only in tileset **5**, palette `$2A`: drawings **28**, **37**, **55**, **56**, **65**, **70**, and **71**. Drawing **37** cycles through its floor alone. In drawing **38** (location **220**) the cycling colour never reaches a visible pixel. The same holds for drawings **16**, **17**, **19** and **25** (locations **312**, **314**, **239** and **310**): their only cycle furniture is type **164**, whose graphic **192** uses colours **0**, **1**, **3**, **5** and **7**, never the cycling **10**–**14**.

## Special screens

| Screen | USA | What moves | Port |
| --- | --- | --- | --- |
| Boot logos | `$81:E77D` | Fade in and out around **150** and **180** frames | plays |
| Prologue | `$81:DD9C`, `$81:DE54` | Text scrolls one pixel every **3** frames, with fades | plays |
| Title | `$81:D651` | Pan callback, then scroll callback, with palette fades (`$81:D7DC`, `$81:D8A2`) | plays |
| Start menu | `$81:E10B`, `$81:E4CD`, `$81:E53F` | Palette fade-in; four background strips advance one step every **8** frames and restart at random with a sound | plays |
| Matrix | `$81:C387` | Typed text (`$81:B28E`), scrolling map, stepping meters, persona and IC sprites (`$81:BD39`) | plays |
| Train scene **0** | `$81:CF89` | City scroll, bumps, Jake, and fades | plays |
| In-game scenes **1**–**4** | `$81:CDB5` | Per-scene motion below, with fades | done |
| Credits, scene **5** | `$81:D1AD` | Pan with credits | plays |
| Ending scene `$14` | `$81:DFA8` | Moving sprites for up to **300** frames, then scene **5** mirrored with the credits | plays |

### Scene motion

Tables at `$81:D394`–`$81:D3E7`, indexed by scene. Speed climbs to its target by the first step, then falls to **0** by the second during the end wait.

| Scene | Target speed | Speed up / down | Hold | End | Routine |
| --- | --- | --- | --- | --- | --- |
| 0 | `$0200` | 3 / 7 | `$01E0` | `$62` | `$81:CF89` pan with a vertical bump |
| 1 | `$0020` | 3 / 3 | `$01E0` | `$04` | `$81:CFE7` pan with per-line scroll |
| 2 | `$0040` | 1 / 1 | `$01E0` | `$32` | `$81:D11D` pan with per-line scroll |
| 3 | 0 | 0 / 0 | `$DC` | `$04` | `$81:D103` elevator to the floor number plus **1** |
| 4 | 0 | 0 / 0 | `$DC` | `$04` | `$81:D110` elevator to the floor number minus **1** |
| 5 | `$0040` | 1 / 1 | `$1B58` | `$32` | `$81:D1AD` pan with credits |

Scene **5** prints a new credits page every **501** frames, **14** in all. Scene `$14` is requested by script **869** and chains to scene **5**, so it is the ending, not an intro.

## Not animated

- Menus redraw only on input. The selection mark does not blink.
- Conversation text appears at once in the port. The cartridge takes a few frames; see **Not verified** under Windows and text in `docs/behavior.md`.
- No sprite shadow system was found. The signed byte before a picture (`$0FFC`) is a draw-order depth offset, used by `$80:B032` and `$80:B07A`.
