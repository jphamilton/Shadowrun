# Frontend

USA boot, title, prologue, start menu, credits, and start-menu labels. Confirmed against `rom/Shadowrun (USA).sfc` and banks `$80` / `$81`. Runtime C# loads decoded `assets/frontend/`. Skip PPU registers, HDMA windows, and VRAM DMA lengths.

Observable rules: `docs/behavior.md`. In-game cutscene lists: [cutscenes.md](cutscenes.md). Matrix scene load: [matrix.md](matrix.md).

## Startup

`$80:A113` loads title sound set **3**. A zero argument plays the title-song setup `$81:DD6E` and opens the start menu. A nonzero argument runs `$81:D651`: prologue `$81:DD9C`, then title `$81:D5CC`. `$81:E10B` is the start menu. After the title a `$FFFE` return plays the attract scene (`$80:A0EB`, `$80:9676`), then the menu; the next `$FFFE` replays the title (`$80:A147`), and so on in turn. `$80:9676` turns the bomb off (`$80:E218`), sets up a new game (`$80:9590`), and runs the location loop (`$80:961C`) on location `$AB`. `$80:A0FC` then clears the screen, stops the song, and loads sound set **3** again.

`$81:CDB5` treats scene **`$14`** as the ending and jumps to `$81:DFA8`, which then plays scene **5** with the credits. The “Intro” names below refer to this scene. That path is not one of the six in-game cutscene lists.

Boot screens `$81:E77D` run list `$8A:8000` for **150** frames, then list `$89:ECA7` for **180** frames.

## Scene lists

`$81:EBD7` runs the same byte command stream as the in-game cutscenes:

| Command | Bytes after the opcode | Role |
| --- | --- | --- |
| `$00` | 0 | End |
| `$01`, `$06`–`$08` | 0 | No-op |
| `$02` | 4 | Callback pointer |
| `$03` | 8 | Unpacks a Golomb-LZ stream: VRAM word, source offset, source bank, pad, DMA length |
| `$04` | 6 | Palette copy |
| `$05` | 3 | Register word and value byte |

DMA length can exceed the unpacked size. Runtime stores the unpacked bytes.

| List | USA | Role |
| --- | --- | --- |
| Boot logo | `$8A:8000` | First boot screen |
| Boot second | `$89:ECA7` | Second boot screen |
| Title | `$81:F6B0` | Title picture |
| Title pan | `$81:F6A0` | Pan callback |
| Title scroll | `$81:F6A6` | Scroll callback |
| Prologue | `$81:F729` | Scrolling year text |
| Intro | `$81:F760` | Scene `$14` picture |
| Start menu | `$80:FF62` | New game / saved game / options |
| Matrix | `$81:CD6F` | Matrix screen |

Title scroll also unpacks `$84:DA6A`. Prologue `$81:DD9C` unpacks character map `$81:F776` (**128** words) and text `$81:F58F`. Intro list `$81:F760` unpacks `$84:F535`. Credits unpack `$81:F27E` and character map `$86:FC24` (**160** words).

## Title tables

| Table | USA | Content |
| --- | --- | --- |
| Near-layer maps | `$81:DC4F` | Maps `$81:FB76`, `$FC52`, `$FC68`, `$FCB7`, `$FCF9`, `$FE7C`, swapped at pan `$100`, `$200`, `$300`, `$400` |
| Tower sections | `$81:DD48` | Near-layer sections used past scroll `$03E8` |
| Standing fires | `$81:DC35` | Street fires that burn all the time |
| Fireballs | `$81:DB48` | Bursts, drawn `$38` rows lower |
| Embers | `$81:DB9E` | Drawn `$35` rows lower |
| Fire frames | `$81:DA9A` | Cell numbers; `$FFFE` loops to `$3C`, `$FFFF` ends |
| Fire cells | `$81:E952`, `$E9B4`, `$EA16`, `$EA78`, `$EADA` | Tile, width, height, x offset, y offset |
| Fireball volume | `$81:E912` | Volume byte for sounds **4**–**7** |
| Logo shadows | `$81:D8E4` | Vertical offsets `$9C`, `$BE`, `$DF` |
| Menu glints | `$81:E53F` | Positions (`$70`,`$23`), (`$A2`,`$3A`), (`$40`,`$22`), (`$C0`,`$22`); streams `$87:D715` tall and `$84:F7DF` flat |
| Glint sounds | `$81:E775` | `$7700`, `$6801`, `$A402`, `$4A03`: volume byte, sound |

`$81:E749` restarts the glints. It adds `$0ADB` plus carry to the seed XOR its other word XOR the frame count. Bits **1**–**2** pick the glint, which restarts when the low **11** bits are below `$1E`.

Menu rows are text rows **16**, **18**, **20**, and **22**. Labels start at column **10**, the cursor sits at column **8**, and the copyright line is row **26**, column **2**. The move sound is `$2209` and the choose sound `$2208`.

## Prologue text

`$81:F58F` unpacks to **351** bytes, packed end exclusive `$81:F6A0`. Lines end with `00`. A `00` at the next line start ends the stream. USA has **28** lines. Line **1** is `THE YEAR IS 2050`. Space-only lines are spacing.

## Credits

`$81:F27E` unpacks to **638** bytes, packed end exclusive `$81:F44E`, where the in-game cutscene table begins. A nonzero count byte is followed by that many `00`-terminated lines. Count **0** ends the page list. USA has **14** pages. Page **0** is `system programming` / `darren bremner` / `andrew bailey`.

`$81:D30E` looks each character up in the map `$86:FC24` at its code minus `$20`, and keeps only the low byte of the word. The font is the 2bpp stream at VRAM word `$1000` of scene **5**'s list; the map is at word `$0800`. Colour **1** is white. `$11BA` is the read position and `$11BC` the wait. The table at `$7E:5E84` switches the text layer row by row.

## Ending scene

`$81:DFA8` loads the title list, then `$81:F760`, which replaces only the sprite tiles and the **32** sprite colours. Its callback `$81:DECF` runs **9** sprite places (`$115A` picture, `$117A` X, `$119A` Y) with the picture lists at `$81:DF38` and the cells of the title fires. In those lists `$FFFF` ends and `$FFFE` loops to `$36`. The burst points are at `$81:E0EB` (X) and `$81:E0FB` (Y), both doubled, and Y is drawn `$38` lower.

## Menu labels

`$81:D4EE` writes a `00`-terminated ASCII label. `$81:D512` writes the copyright line at `$81:D53F`.

| Label | USA |
| --- | --- |
| Copyright | `$81:D53F` `(C) 1993 DATAEAST USA, Inc.` |
| Start new game | `$81:E373` `START NEW GAME` |
| Start saved game | `$81:E382` `START SAVED GAME` |
| Options | `$81:E393` `OPTIONS` |
| Resume game 1 | `$81:E3E6` `RESUME GAME 1` |
| Resume game 2 | `$81:E3F4` `RESUME GAME 2` |
| Exit | `$81:E402` `EXIT` |
| Stereophonic | `$81:E462` `STEREOPHONIC` |
| Monophonic | `$81:E46F` `MONOPHONIC` |
| Control type A | `$81:E47A` `CONTROL TYPE A` |
| Control type B | `$81:E489` `CONTROL TYPE B` |
| Options exit | `$81:E498` `EXIT` |
| Music full | `$81:E49D` `B.G. MUSIC FULL` |
| Music event | `$81:E4AD` `B.G. MUSIC EVENT` |
| Music off | `$81:E4BE` `B.G. MUSIC OFF` |

`$81:E34E` draws the three start rows. `$81:E39B` draws the two resume rows and disables a slot whose checksum fails (`$81:B167`). `$81:E407` draws the options rows from SRAM `$70:1FFC`–`$70:1FFE`. Stereo bit 7 set shows `STEREOPHONIC`. Control bit 0 set shows `CONTROL TYPE A`; clear shows `CONTROL TYPE B`. Music `$00` shows `B.G. MUSIC OFF`, `$01` shows `B.G. MUSIC EVENT`, otherwise `B.G. MUSIC FULL`.

`$81:E10B` waits `$012C` frames when entered with A **1** after the title, otherwise `$0960` frames. `$81:E260` chooses on B or Start (`$9000`), moves back on Up, and moves forward on Down or Select. A timeout returns `$FFFE`. New game returns `$FFFF`. A resume row returns **0** or **1**. Options confirm on the first three rows toggles that option and writes the checksum at `$81:D5A1`. Boot `$81:E7A3` holds `$96` frames, then restores defaults when `$81:D5A9` fails. The second screen holds `$B4` frames.

## Palette cycles

`$81:801A` looks up a background palette number in the **6**-entry table at `$8B:FDE5`. Each entry is a palette byte and a record pointer. Compare stops at **`$12`**. Records lie from `$8B:FDF7` to `$8B:FE85`.

| Palette | Record |
| --- | --- |
| `$20` | `$8B:FDF7` |
| `$21` | `$8B:FE09` |
| `$25` | `$8B:FE1B` |
| `$2A` | `$8B:FE35` |
| `$31` | `$8B:FE4B` |
| `$3C` | `$8B:FE5D` |

A record header is four words: first colour, DMA length, speed, and step count. Bit **15** of the first colour reverses the cycle. Colour bytes follow: `2 * (steps - 1) + length` bytes. Record sizes match the next pointer; the last record is **40** bytes.
