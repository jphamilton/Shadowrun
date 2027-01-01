# Hired runners

USA hire placement and the four-slot party. Confirmed against `rom/Shadowrun (USA).sfc` and bank `$80` assembly. Observable rules: `docs/behavior.md`. Save fields: [sram-and-player-state.md](sram-and-player-state.md).

## Party words

| WRAM | Role |
| --- | --- |
| `$7E:2DE6` | Hired-group tail. New game writes `$FFFE`. Placing Jake (`$80:A173`, native `$78`) adds **2**, so Jake alone has tail **0**. Each hire adds **2**. Four slots, tail **0**, **2**, **4**, **6**. |
| `$7E:2DE8` | Four group kind words. Jake is kind **`$0B`**. Location restore (`$80:A287`) writes that kind into create argument `$00`. Scripts **258** (Jetboy, **12**) and **935** (Steelflight, **13**) push a kind other than the actor table's (**0** and **12**). |
| `$7E:2DF0` | Four group object-number words. Jake is `$08B2`. |
| `$7E:2DF8` | Four fights-left words. `$80:855E` takes **1** from each at the first fight of a location; script **429** dismisses the runner at **0**. |

`$80:9683` lists the **13** runner object numbers. Jake is index **0**.

## Runner records

`$80:969D` holds the address and `$80:96B7` the bank of each runner's 18-byte record, in the order of `$80:9683`. Jake's is `$7E:3BFB`. The other twelve are in ROM bank `$80`, so no routine can change them.

| Byte | Value | Read by |
| --- | --- | --- |
| 0 | Body | status sheet `$80:EB41`, native `$41` (`$80:D028`) |
| 1 | Magic | status sheet, party sheet `$80:ED06`, restore `$80:D05A`, add magic `$80:CEFE`, native `$90` (`$80:D02E`) |
| 2 | Strength | status sheet, native `$0F` (`$80:D037`) |
| 3 | not read by any routine; the sheet steps over it (`$80:EB4C`) | none |
| 4 | Charisma | status sheet, native `$D3` (`$80:D040`) |
| 5 | max health | status sheet, party sheet, restore, heal `$80:CE9B` |
| 6, 7, 8 | Firearms, Unarmed combat, Armed combat | combat `$80:8860`, Skills page `$80:E83A` |
| 9 | Computer | Matrix `$80:E31B`, Skills page |
| 10, 11 | Leadership, Negotiation | Skills page. Hiring and prices read Jake's bytes only |
| 12-17 | Powerball, Heal, Invisibility, Armor, Summon spirit, Freeze level | spell list `$80:E65D` |

No script calls natives `$41`, `$90`, or `$D3`.

| Index | Name | Record | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15 | 16 | 17 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | Spatter | `$80:9794` | 6 | 8 | 4 | 5 | 1 | 60 | 4 | 0 | 0 | 0 | 0 | 2 | 5 | 3 | 0 | 4 | 0 | 0 |
| 2 | Jetboy | `$80:9812` | 3 | 0 | 3 | 2 | 1 | 30 | 2 | 0 | 1 | 3 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| 3 | Norbert | `$80:97B8` | 6 | 0 | 5 | 2 | 2 | 60 | 8 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| 4 | Frogtongue | `$80:97CA` | 7 | 0 | 5 | 1 | 1 | 70 | 8 | 0 | 5 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| 5 | Anders | `$80:97DC` | 5 | 0 | 5 | 4 | 1 | 50 | 10 | 6 | 6 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| 6 | Akimi | `$80:97EE` | 7 | 20 | 1 | 1 | 6 | 70 | 0 | 0 | 0 | 0 | 4 | 3 | 5 | 4 | 5 | 2 | 4 | 3 |
| 7 | Kitsune | `$80:9800` | 5 | 17 | 1 | 7 | 7 | 50 | 0 | 0 | 0 | 0 | 1 | 3 | 4 | 6 | 2 | 0 | 5 | 0 |
| 8 | Steelflight | `$80:97A6` | 10 | 0 | 4 | 4 | 2 | 100 | 4 | 0 | 0 | 6 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| 9 | Jangadance | `$80:9824` | 3 | 4 | 3 | 2 | 3 | 30 | 1 | 0 | 1 | 0 | 1 | 2 | 2 | 2 | 0 | 1 | 0 | 0 |
| 10 | Hamfist | `$80:9836` | 3 | 0 | 4 | 2 | 4 | 30 | 1 | 0 | 1 | 3 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| 11 | Orifice | `$80:9848` | 4 | 0 | 4 | 1 | 1 | 40 | 4 | 0 | 3 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| 12 | Dances | `$80:985A` | 3 | 5 | 4 | 1 | 1 | 30 | 0 | 0 | 0 | 0 | 3 | 1 | 3 | 1 | 5 | 1 | 3 | 0 |

The new-game magic bytes (`$80:971F`) are Magic `* 10` for every runner, and the new-game object pool gives every runner its max health.

Three more tables use the same order: portraits `$80:96D1`, datajack `$80:96EB` (nonzero for indexes **0**, **2**, **8**, and **10**), and names `$80:9705`.

Jake's record is written by new game (`$80:98A4`-`$80:98F8`), karma (`$80:EFD0`, max health `$80:F15F`), and scripts. Scripts **503** and **837** raise Magic and spell levels, **716** Leadership, and **633** Negotiation. Script **285** also sets Magic, Computer, and five spell levels and enters location **210**, but no actor, location, or script starts it, so the port leaves its Computer write unmapped.

## Hire native `$78`

Native `$78` (`$80:A173`) takes seven words. `$80:F495` puts the last pushed word in argument **0**. The USA pointer table `$82:D604` maps id `$78` to `$80:A173`. Argument-count table `$82:D895` stores **7**. Return-count table `$82:D7BA` stores **0**.

The caller pushes the fights, actor-table offset, facing, coarse Z, coarse Y, coarse X, then kind. Argument **0** is kind, arguments **1–3** are coarse XYZ, argument **4** is facing, argument **5** is the actor-table offset, and argument **6** is the number of fights.

Morgue wake script **435** pushes fights **`$32`**, offset **`$08B2`**, facing **6**, Z **`$40`**, Y **`$01F5`**, X **`$0166`**, then kind **`$0B`**. Hire script **80** pushes fights **`$28`**, offset **`$1458`**, four zeros, then kind **5**.

`$80:A173`:

1. Adds **2** to the tail.
2. Stores argument **0** at `$7E:2DE8`.
3. The fights word becomes `fights + Leadership * (fights >> 3)`. Leadership is `$7E:3C05`. The result is stored at `$7E:2DF8`.
4. Stores argument **5** at `$7E:2DF0`.
5. Creates the actor from that table offset (`$80:A7C2`), using the table script at `$8D:B036`. `$80:A7C2` writes fine XYZ as arguments **1–3** `<< 2`.
6. Sets facing from argument **4**.
7. When the tail is **0**, stores the new slot at `$0CDE` and ORs object flags `$1474` with **`$0003`** (`$80:A1EE`). Later members get those bits from the next location load (`$80:A32C`), which skips Jake.
8. Copies the runner equipment armour rating onto the object.

Location load `$80:A287` writes player slot `$0CDE` as `$FFFF`, then places each party member at the location spawn and facing (`$80:A2C9`) while the tail is non-negative. Kind **`$0B`** becomes the player slot.

The routine has no test for a full party; see `docs/behavior.md`. After hire, the runner is a party object and follows Jake.

## Party follow

The cartridge records Jake’s steps and walks each hired runner along that trail. `$80:A242` removes a member and compacts the four party words. Select (`$80:ED06`) opens party status. The port keeps the same four-slot party, follow trail, and Select sheet.

## Scripts

Shared hire helper **354** is the offer script, not the native. Location **220** places actor **746**, whose script **80** calls talk helper **110**. Helper **110** waits Talk, then opens dialog **117**. Asking **Hiring** runs script **70**, then **354**. Yes spends the negotiated price, native `$7F` ends talk, then **354** ORs actor **744** record bit **`$80`**. Helper **110** returns after that bit is set. Script **80** then calls native `$B8` (`$80:A882`) to free actor **746** and native `$78` with table offset **`$1458`**. `$80:A882` writes `$FFFF` to `$7E:3F04` and leaves the current script running.

New-game morgue header actor **429** runs script **435**. After the wake notices that script calls native `$78` with Jake’s kind **`$0B`** and offset **`$08B2`**.