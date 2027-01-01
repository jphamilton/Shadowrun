# Status screen and magic list

USA status sheet, status menu, and the member spell list that writes Jake’s selected spell. Confirmed against `rom/Shadowrun (USA).sfc` and bank `$80` assembly. Skip window upload, portrait DMA, and sound-volume commands. Runtime C# keeps named status fields, menu rows, and the selected spell.

Observable rules: `docs/behavior.md`. Selected-spell words: [sram-and-player-state.md](sram-and-player-state.md). Spell scripts and drain: [combat.md](combat.md).

## Open

`$80:DFDE` reads newly pressed Select (`$2000`), Start (`$1000`), and Y (`$4000`) before the glove buttons.

| Entry | Address | `$1F80` |
| --- | --- | --- |
| Start | `$80:EA53` | **0** |
| Y items | `$80:EA58` | `$FFFF` |
| Script native `$AF` | `$80:EA38` | argument object; `$1F80` = 0 |

`$80:EA53` and `$80:EA58` close the pointer, then use the pointer hit when `$01F6` is non-negative, otherwise Jake at `$0CDE`. The object must belong to the hired group at `$7E:2DF0`; otherwise the screen falls back to Jake. `$80:BC82` puts the glove away. `$1F7C` is the runner word index from object-number table `$80:9683`. Jake’s object number is `$08B2`. `$F9` is the runner record pointer from `$80:969D`. Jake’s record is `$7E:3BFB`.

Party status `$80:ED06` is a separate Select screen; see Party sheet below.

## Party sheet

`$80:ED06` prints heading `$7537`, whose control characters `$08` are **8**-pixel gaps between the columns. Each member's object number at `$7E:2DF0` is looked up in `$80:9683`. That index picks the name pointer in `$80:9705`, the record pointer in `$80:969D` / `$80:96B7`, and the magic-point byte at `$7E:3C96`. Current health is byte **2** of the pool record at `$13C4`. The loop runs up to group tail `$7E:2DE6`.

| Index | Name pointer | Text line | Name |
| --- | --- | --- | --- |
| 0 | `$7534` | 997 | Jake |
| 1 | `$8F0D` | 1329 | Spatter |
| 2 | `$8F01` | 1327 | Jetboy |
| 3 | `$0653` | 36 | Norbert |
| 4 | `$8EEC` | 1324 | Frogtongue |
| 5 | `$057D` | 1 | Anders |
| 6 | `$0578` | 0 | Akimi |
| 7 | `$0612` | 27 | Kitsune |
| 8 | `$06E3` | 55 | Steelflight |
| 9 | `$8EFA` | 1326 | Jangadance |
| 10 | `$8EF4` | 1325 | Hamfist |
| 11 | `$8F07` | 1328 | Orifice |
| 12 | `$7559` | 999 | Dances |

## Sheet

`$80:EA53` asks for the sheet at cells `(2,2)` size `30×26`; `$80:F92D` clamps it to `(1,1)`. `$80:EAAB` draws Body, Magic, Strength, and Charisma from record bytes 0, 1, 2, and 4, skipping unused byte 3. Labels sit at column 1; values sit at column `$0A`. Health is object-record byte 2 over record byte 5. Magic points are `$7E:3C96` of that runner over Magic `* 10`. Those counts sit at column `$0C`. Karma, money, spell, weapon, and armour print on rows `$10`, `$12`, `$14`, `$15`, and `$16`. The menu window is `(21,3)` size `8×9`. Portrait and font layout: [windows-and-font.md](windows-and-font.md).

Jake alone also draws Karma `$7E:3C11 >> 3`, Money `$7E:3C0D`, and the selected-spell name at `$7E:3C15`. Every runner draws Weapon (A) and Armor. `$80:E972` prints `none` when the equipment object word is negative. `$80:E98F` reprints spell, weapon, and armour. Dermal armour `$7E:3C18` adds **2** to Jake’s displayed armour rating.

New game writes `$7E:3C13 = 0` and `$7E:3C15 = $716C` (`none`).

## Menu

When `$1F80` is **0**, `$80:EC7A` opens the seven-row menu at `$80:ECE8`:

| Row | Text | Submenu |
| --- | --- | --- |
| 0 | Exit | close |
| 1 | Items | `$80:E53C` |
| 2 | Magic | `$80:E658` |
| 3 | Weapon | `$80:E541` |
| 4 | Armor | `$80:E549` |
| 5 | Skills | `$80:E7FE` |
| 6 | Cyber | `$80:E892` |

`$80:A654` moves with Up/Down, cancels on Select, and confirms on B, Y, Start, A, or X. Choice **0** or a negative cancel closes status. Y sets `$1F80`, forces row **1**, then closes status after Items returns.

## Inventory lists

`$80:E54F` walks actor-table offsets from `$208A` down by **7**. An actor is listed when `(flags AND progress AND $7F)` is nonzero, the state record is nonzero, `(kind flags AND 3)` equals the class, and record holder bytes 3–4 equal the runner object number. Class **0** is Items, **1** Weapon, **2** Armor. Scalpel kind flags are **4**, so class **0**. Beretta Pistol flags are **1**. Leather Jacket flags are **2**. Record byte 2 is the count; count **1** is stored as **0**. The name pointers go to `$1DC5`, the actor-table offsets to `$1E49`, and the counts to `$1ECB`, with Exit in entry **0**.

The window `$1F6C` is `(14,15)` size `15×8`, opened once and kept while the list repeats (`$80:E5E4`). `$80:A63A` runs the menu with counts: names at column **1**, **6** rows a page, and for a nonzero count the text `$70BD` (one space) and the number (`$80:A5CE`-`$80:A5E6`). The cursor row `$1DB3` starts at **0** each time (`$80:A65A`).

From Start, a list that still holds only Exit returns without opening. New-game pool record **30** is held by Jake, so Items lists actor **322** Matchbox. Y opens Items even when empty.

Confirming Exit or cancel closes the list. Confirming a held row reads the actor-table offset from `$1E49,X` and calls `$80:E4BD`. `$1F78` is the selected runner’s object slot. `$80:E4BD` places a temporary object at that runner’s coarse XYZ, copies actor flags, record, kind, and script, then runs the script through `$80:C19A`. That runs only the newest task, once (`$80:C1C9`), with any script it calls. A script that waits comes back too, and stays in the task list for the room. Native `$7F` sets `$1D7F`. After the script, a set `$1D7F` closes the list and status. A clear `$1D7F` redraws Weapon and Armor (`$80:E98F`) and opens the same list again (`$80:E555`). Matchbox script **294** opens action mask `$0080` while script word `$18` is not `$FFFF`, and mask `$0200` when that word is `$FFFF`.

## Magic list

`$80:E658` clears `$1F84`. `$80:E65D` sets `$1F84 = $FFFF` for the other caller. After the status sheet, `$F9` points at record byte 6. The list walks bytes 6–11 of that pointer, which are spell levels 12–17.

A zero level is skipped. A nonzero level builds `Name lvN (cost)` from `$80:E786 + 2*Y + 12*(level-1)`. Hired scripts sit at `$80:E7CE`, Jake scripts at `$80:E7DA`, short names at `$80:E7E6`, each indexed by `2*Y` with Y from **6** to **11**.

| Spell | Level byte | Jake script | Hired script | Short name |
| --- | --- | --- | --- | --- |
| Powerball | 12 | 713 | 728 | `$7415` |
| Heal | 13 | 499 | 524 | `$741E` |
| Invisibility | 14 | 98 | 119 | `$742F` |
| Armor | 15 | 482 | 508 | `$7426` |
| Summon spirit | 16 | 492 | 517 | `$743B` |
| Freeze | 17 | 34 | 55 | `$7444` |

An empty list jumps to `$80:E789`: status redraws spell, weapon, and armour, then returns. Confirming a Jake row writes:

- `$7E:3C13` selected script
- `$7E:3C1A` level-byte pointer
- `$7E:3C15` short name

Native `$93` (`$80:8EDA`) starts `$7E:3C13` with the byte at `$7E:3C1A`. A hired runner does not write those words; a nonzero `$1F84` (native `$01`) starts that runner’s spell script at once, and **0** (the status menu) does nothing.

`$80:E17D` / `$80:E180` append a `$80:D980` text-number id to the phone-number list at `$7E:3C1C`. Status Magic does not read that list. Native `$89` (`$80:E199`) walks the same list, looks up each id in `$80:D980`, and returns the chosen id or **0**.

## Skills and Cyber

`$80:E7FE` walks the six skill bytes at record+6 and lists each nonzero skill. Names are `$80:E886`, at column **0**; the value goes at column **11** of the same row (`$80:E855`). An empty list returns (`$80:E813`).

Both pages end on `$80:F91D`, which waits until `$01EA` (newly pressed buttons) has a bit of `$E0C0`: B, Y, Select, A, or X, not Start. Skills then writes `$FFFF` to `$1D7F` when Select is among them (`$80:E86F`), which ends the status loop at `$80:ECAD`. Cyber has no such test, so every button leads back to the menu.

`$80:E892` opens Cyber. Jake’s `$80:E8CA` always prints Head computer (`$74DD`) and Datajack (`$05B4`), then Dermal armor, Skillsoft, and Wired reflexes when those flags are set. A hired runner prints only Datajack, when `$80:96EB` is nonzero for that runner (`$80:E89A`, `$80:E8BB`). Without it the page does not open.

## Karma spend

`$80:EE21` opens the balance window at `(3,5)` size `11×3` and the category window at `(3,8)` size `11×6`. `$80:EF4C` prints `$7155` (`Karma`) and `$7E:3C11 >> 3`. Category pointers `$80:EF42` are Exit, Attribute, Skills, Magic (`$70C8`, `$74CE`, `$70FA`, `$70DD`). `$80:A654` returns a 0-based row, **0** for Exit, and `$FFFF` for Select.

Confirming Attribute, Skills, or Magic opens a title window at `(14,5)` size `16×3` and a list window at `(14,8)` size `16×9`. `$80:F0BD`, `$80:F01E`, and `$80:F17F` write Exit first, then each nonzero value below its cap, with the current value beside the name. Attribute bytes are `$7E:3BFB`, `$3BFC`, `$3BFD`, `$3BFF`. Skill bytes are `$7E:3C01`, `$3C04`, `$3C05`, `$3C06`. Spell bytes are `$7E:3C07`, `$3C09`, `$3C0B`, `$3C0C`, `$3C08`, `$3C0A`. Caps sit in `$80:EF8C`, `$80:EFA4`, and `$80:EFC4`.

`$80:EFD0` costs current value times **8**. A short total opens `(14,2)` size `16×3`, prints `$7159` (`Not enough Karma`), and `$80:F91D` waits for `$E0C0`. A paid raise increments the byte. Body also adds **10** to max health `$7E:3C00` and `$80:CE9B` adds **10** to current health, capped at max. After the list returns, `$80:EE7A` reopens the category menu on row **0**.

| Values | Caps |
| --- | --- |
| Body, Magic, Strength, Charisma (`$80:EF8C`) | **20**, **20**, **6**, **6** |
| Firearm, Computer, Leadership, Negotiation (`$80:EFA4`) | **16**, **6**, **6**, **6** |
| Six spells (`$80:EFC4`) | **6** each |

The list loop keeps the chosen row in direct-page `$1A` and the list length in `$1D`. A new length clears `$1A` (`$80:F10F`, `$80:F070`, `$80:F1D1`). `$80:A5D7` prints one space (`$70BD`) between a name and its value; rows with value **0** (Exit) print neither. The spell names end in `$08` spacing characters that line up the values.

On the way out, `$80:EF27` calls `$80:CE9B` and `$80:EF34` calls `$80:CEFE` for Jake (`$0CDE`) with **255**. They add to current health and to magic points `$7E:3C96`, capped at max health and `10 * Magic`, so both end full.
