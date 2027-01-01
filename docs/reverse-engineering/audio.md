# Audio

USA song, sound-effect, and sample records. Confirmed against `rom/Shadowrun (USA).sfc` and the named bank `$80` / `$81` loaders. Runtime C# loads decoded `assets/audio/`, not these ROM tables. Playback is a C# sequencer and mixer. The SPC700 driver at `$97:8000` is the cartridge player; the port does not upload or interpret it.

The driver starts timer 1 at `$14` (`$97:8000` writes `$FB` and enables `$F1` bit 1). The main loop reads timer 0 at `$FD` and timer 1 at `$FE`. Both timers are 8 kHz. Song tempo is the timer-0 period: one song step every `tempo` clocks.

## Directories

`$81:F053` reads a 24-bit directory pointer from `$8B:FFFA + X`. `$81:EF24` loads set **0**. `$80:A113` (and `$81:DFA3`) load set **3**.

| Set | Pointer | Directory | Length word | Base list |
| --- | --- | --- | --- | --- |
| Game **0** | `$8B:FFFA` | `$9F:FE10` | **94** | `$99:FED5` |
| Title **3** | `$8B:FFFD` | `$98:FFF0` | **14** | `$9F:FD7F` |

A directory is:

```
+0  uint16le  length, also the mode-list offset
+2  uint24le  base block list
+5  items     until $FF: uint8 id, uint24le block list
then modes    until 0: uint8 mode, uint8 item
```

Game items: songs `$F3`–`$FE`, sample sets `$2F`–`$38`. Title items: song `$FC`, sample set `$0A`. Game modes: **2** and **12** load `$38`, **5** loads `$37`, **6** names `$39` (no directory item). Title mode list is empty.

## Block lists

`$81:F053` sends the base list with driver command **01**. `$81:F0F1` sends a named item with command **10**. A list is:

```
+0  uint16le  payload length + 2
+2  uint16le  destination
then chunks until the payload is consumed:
  uint16le n < $8000, uint24le source     ; n raw bytes
  uint16le $8000|n, uint16le fill word   ; n copies of the word
```

List pointers stay in their bank and wrap from `$xx:FFFF` to the next bank’s `$8000`. Game base payload is **49535** bytes to destination `$0DFE`. Title base payload is **29001** bytes to the same destination. Song banks load **2** bytes after the base end: game `$CF7F`, title `$7F49`. Sample sets load at the shared slot named by the instrument directory.

## Base sections

The loaded base is a run of sections. Each section is a count word, then `count * factor` bytes:

| Section | Factor | Game count | Title count |
| --- | --- | --- | --- |
| Sample directory | 4 | **41** | **15** |
| BRR samples | 9 | **5285** blocks | **2874** blocks |
| Echo header | 1 | **14** | **14** |
| Sounds | 16 | **81** | **22** |
| Vibrato pointers | 2 | **12** | **1** |
| Vibrato records and note tables | 1 | **432** | **174** |
| Unused sequence pointers | 2 | **12** (all `$CF7F`) | **3** |
| Sequence / title base songs | 1 | **0** | **2511** |
| Song pointer table | — | not in the base; song items load at `$CF7F` | not in the base; items load at `$7F49` |
| Songs | 1 | loaded from items `$F3`–`$FE` | item `$FC` at `$7F49` |

Each sample-directory entry is start word, loop word. Game instruments **17**–**22** share slot `$B48D`. Instruments **23**–**24** share `$BF58`. Title instrument **3** uses slot `$70C0`. A BRR sample is 9-byte blocks: header (shift, filter, loop, end) and 16 signed nibbles. The end bit is set only on the last block.

Echo header: left, right, feedback, start page, delay, eight FIR taps, flags. Game echo is left `$48`, right `$48`, feedback `$10`, start `$E7`, delay **2**, flags `$07`.

A sound record is 16 bytes: vibrato, volume, pitch word, instrument, ADSR1, ADSR2, gain, release, duration word, unused **0**, flags, rank, unused **0**, note-table word. Flags are byte **11**. Bit **0** is noise, bit **1** is echo, bit **2** is held, bit **4** is fixed pitch. Vibrato records are 6 bytes. Note tables are 12 pitch words.

## Songs

A song header is tempo, eight track-list pointers (`0000` = none), tempo-list pointer, eight voice masks, eight left volumes, eight right volumes, then the instrument sound numbers. A track list is pattern pointers ended by `0000`. A pattern or tempo list ends with `$FF`.

Pattern events:

| Byte | Meaning |
| --- | --- |
| `$00`–`$7F` | wait `n + 1` steps |
| `$8n` | note, next bytes note and instrument, volume nibble `n` |
| `$An` | release note, instrument `n` |
| `$C0`-`$FF` | end of the pattern (`$0AEC`). Songs only use `$FF` |

Tempo-list events: wait `n + 1` groups of four steps; `$F8` sets tempo; otherwise bits **0**-**2** name a track, and bits **3**-**6** choose between a new left/right volume (zero) and a signed left/right ramp step (not zero).

Game songs `$F3`–`$FE` are the twelve item banks. The twelve unused sequence pointers all name `$CF7F`, the song-bank slot. Morgue music **7** loads song `$F8` (`$81:F1EA` computes item `$80FF - mode`). Fight music **6** loads `$F9`. Matrix music **8** loads `$F7`. Dialog music **1** and **2** index `$80:946B` and play modes **9** and **10** (songs `$F6` and `$F5`). Title song pointers are `$7578`, `$7D5C`, and `$7F49`. The first two songs live in the title base; `$7F49` is item `$FC`.

## Music and effects

`$80:A44C` reads header music. `$FF` keeps the current song `$1CFA`, or plays `$1FE6` when `$1CFA` is `$FFFF` (`$80:A4F5`-`$80:A50D`). Option `$70:1FFE` is copied to WRAM `$1FF2`. Bit **1** gates room music; bit **0** gates event music. `$81:EF08` stores the mode in `$1CFA` and starts it through `$81:F21B`. `$81:F1EA` loads the song item `$80FF - mode`. `$81:F21B` starts a mode and the song. Fight start (`$80:8540`), on the first fight-list entry, writes `$FFFF` to `$1FE6`; when bit **0** is set and `$1CFA` is not **6**, it saves `$1CFA` to `$1FE6` and plays mode **6**. Fight end (`$80:8617`) plays `$1FE6` when bit **1** is set and the word is not negative; with bit **1** clear it plays mode **0** (stop) and leaves `$1FE6` alone. Dialog start (`$80:92EF`) indexes `$80:946B + 2 * music` and plays the word; music **1** and **2** are modes **9** and **10**. Dialog start pushes the old `$1CFA` on the stack before playing (`PHY` at `$80:933B`), or `$FFFF` when no dialog mode plays (`$80:9345`). Dialog end (`$80:9450`) pulls that word and plays it when it is not negative. The dialog slot is separate from the fight slot `$1FE6`. Matrix `$81:C387` plays mode **8**.

`$80:C43E` plays a game sound. The caller stores an even byte offset at `$02`. `$80:C43E` reads the word at `$80:C483 + offset`. The table has **54** words. The low byte is the sound number. Bit **15** loads that sample set through `$81:F0F1` first. `$80:C43E` then sends pan, voice mask, and the sound. The karma gain at `$80:8614` uses offset **`$32`**, word **25**, sound **29**. Fight start plays no effect.

`$80:C3E6` pans a level to the object slot at `$00`. `$80:C431` (native `$52`) loads argument **1** as that level, calls `$80:C3E6`, and sends command **`$0D`**. Object fine X and Y are `$0E44` and `$0E9C`. Camera X is `$0CE0`. A negative slot uses pan **`$80`**. The packed result is left in the low byte and right in the high byte.

`$81:EEC8` uploads the driver, sends command **08** main volume **`$0000`**, then command **0D** song volume **`$2020`**. `$81:EF08` starts a mode, sends command **0D** **`$2020`**, then command **02** fade target **`$7F7F`**. USA command **0D** stores the parameter word as song volume. Command **08** writes main volume immediately. Command **02** stores the fade target. Command **06** stores the parameter word as the left and right sound volumes. A note builds level `(nibble << 4) | $0F`, multiplies by the track volume and song volume, and keeps each high byte. Start-sound multiplies patch volume by that level and writes the high byte as the voice volume. The driver writes those bytes to the voice volume registers.

## Driver addresses

The upload at `$97:8000` runs at driver address `$0200`.

| Driver | Role |
| --- | --- |
| `$02C4`, `$02DE` | Low and high bytes of the command table, indexed by command number |
| `$02F8` | Starts waiting voices (`$4C`) whose level is low enough |
| `$043B` | Picks the lowest-ranked voice in mask `$2F` |
| `$0475` | Counts a voice's duration (`$34`, `$3C`) and ends the sound |
| `$0595` | Command **0C** and the start of command **04**: frees the song's voices (`$71`) |
| `$0731` | Starts a sound, or refuses it by rank |
| `$0703`, `$08C6` | Command **05** starts a sound at the note in its high byte, at the volumes from command **06** |
| `$08CB`, `$0930`, `$0602` | Commands **07** sound with a volume byte, **0F** effect voice mask (`$5F`), **14** stereo when bit **7** is set |
| `$09D1` | Tempo list. `$FF` waits **255** groups and is read again |
| `$0B5C` | Release event |
| `$0BB2` | Track volume ramps |
| `$0BDD` | Timer 1: updates one voice a tick |
| `$0C0F`, `$0CB2` | Glide, vibrato |
| `$0252` | Copies marker `$8A` to port 2, where the title code reads it |
| `$0A75` | A track beginning a pattern clears the marker |
| `$0AA2` | After the tracks move, counts **96** steps, then raises the marker |
| `$0AC6` | A track at the end of its list clears its bit in `$4E` |
| `$0AB4` | With every bit of `$4E` clear, restarts the song when `$89` bit **0** is set |
| `$03DF` | Moves main volume toward its target; timer 1 at **400** Hz, divided by **8** and by **4** |
| `$060E` | Command **00**: mutes the chip and returns to its boot ROM. The reset buttons send it (`$80:9DC8`) |
| `$0698` | Command **04**: stops the song, then starts the song in its low byte. Does not touch the song volume `$86`/`$87` |
| `$090E` | Command **0D**: song volume `$86`/`$87` |
| `$067D`, `$0682`, `$0687` | Commands **02** fade target, **03** fade step, **08** immediate main volume |
| `$0998` | Command **18** writes its word to the pitch registers of every voice in `$5F`, at once |
| `$08CB` | Command **07** starts a sound; left is the high nibble times `$11`, halved, and right the low nibble |

Title song **0** is the theme and song **1** is the menu.

## Extracted files

`assets/audio/sound.json` holds decoded sets, songs, sounds, and the effect table. `assets/audio/samples.bin` holds the BRR sample records. Runtime never opens the ROM.
