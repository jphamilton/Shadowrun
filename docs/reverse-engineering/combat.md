# Combat, armour, and drain

USA hit rolls, armour, health, random draws, and spell drain. Confirmed against `rom/Shadowrun (USA).sfc` and bank `$80` / `$81` assembly. Runtime C# keeps the integer formulas, not WRAM scratch or PPU counters.

Observable rules: `docs/behavior.md`.

## Weapon load

`$80:8860` finds the shooter’s object number in the 13-word table at `$80:9683`, then reads that runner’s 18-byte record through `$80:969D` / `$80:96B7`. Jake’s record is `$7E:3BFB`. Hired records sit in bank `$80`.

| Record byte | Skill | Shot use |
| --- | --- | --- |
| 6 | Firearms | Close bonus |
| 7 | Unarmed combat | Kind **5** bonus; a hit adds this value `>> 1` to damage |
| 8 | Armed combat | Ranged bonus `(skill >> 1) + (skill & 1)` |

The equipment row then supplies kind, damage, and signed range. `$80:8B9F` writes those fields. Range bit 7 sign-extends.

Weapon kinds **0**, **1**, and **6** play shot sounds. Sound is presentation.

## Shot natives

| Id | Address | Role |
| --- | --- | --- |
| `$07` | `$80:8BC5` | Enemy chooses a party target |
| `$08` | `$80:CA19` | Object record health (record byte 2) |
| `$10` | `$80:8AB5` | Shoot with caller bonus, kind, damage, and range |
| `$1B` | `$80:CF63` | Turn object `$00` toward object `$02` |
| `$3E` | `$80:C4EF` | Draw below a range |
| `$49` | `$80:D0A3` | Fix the depth-mode word at `$0001` or `$8001` |
| `$4F` | `$80:A8E6` | Coarse X (`fine >> 2`) |
| `$50` | `$80:A8F0` | Coarse Y |
| `$51` | `$80:A8FA` | Coarse Z |
| `$58` | `$80:8A51` | Player figure shoots the glove target |
| `$5A` | `$80:8A8C` | Object shoots with its own weapon |
| `$63` | `$80:C530` | Random word |
| `$7B` | `$80:CD82` | Add karma |
| `$9F` | `$80:CAB0` | Set record health |
| `$A3` | `$80:D14B` | Depth-mode word AND `$8001` |
| `$A8` | `$80:A7C2` | Create object: kind, coarse X/Y/Z, script |
| `$AA` | `$80:8B43` | Spend magic points |
| `$AB` | `$80:8521` | Append fight list |
| `$B2` | `$80:D13D` | Depth-mode `(word AND $7FFE) OR arg` |
| `$BF` | `$80:855E` | Remove fight list |
| `$C3` | `$80:E22C` | `$FFFF` while Cortex bomb hours `$1DA5` or frames `$1DA3` are nonzero |
| `$56` | `$80:CC67` | Write location `$7E:2DE2` and request scene `$7FFF` |

`$80:8A51` marks the glove target attacked. `$80:8A8C` and `$80:8AB5` turn the shooter toward the target. A blocked glove shot returns **1**. Other blocked shots return `$FFFF`.

## Line of sight on a shot

`$81:A25F` returns carry set when the line is blocked. A clear line returns the low-wall flag in `$68`. `$80:8A43` runs only on a clear line. A nonzero flag subtracts **2** from the close bonus and stores **0** when that result is negative.

## Hit roll

`$80:8904`:

1. Kind `< 4` or kind `== 6`: close roll.
2. Else if `|dx|`, `|dy|`, or `|dz|` is `>= $40`: miss.
3. Else if kind `== 5`: unarmed roll, offset **3**.
4. Else: ranged roll.

Each roll stores **8** as the random range, draws, then computes `draw + 1 - offset - bonus - range` with one `SEC` before three `SBC`s. A borrow from the first two costs one more point in the last. `BPL` is a miss. A hit calls `$80:8691` with the weapon damage.

A miss, including a ranged miss that fails the **64**-unit reach check, places kind `$E6` near the target at `$80:89B0`.

## Damage and health

`$80:8691` reads object flags at `$1474`. Bit `$2000` is damageable. Bit `$8000` is hittable.

Damageable path, 8-bit:

1. Draw below the incoming damage.
2. `dealt = draw + 1 - armour`. Armour is the object word at `$7E:43D4`, low byte.
3. `BMI` or `BEQ` skips damage.
4. State-record pointer `$13C4` names the 5-byte pool record. Byte 2 is health. Subtract `dealt` and clamp at **0**.

A zero record pointer skips the health write and wakes the object task with event `$0800`. Health **0** also wakes that event. Player script **473** then reads Jake health with `$80:CA19`. Health **0** and script word offset `$0A` equal to **0** run the death path: `$80:A8BC` zeros velocity, `$80:C43E` plays effect offset `$14` twice, `$80:E22C` skips kind `$B8` script `$381` while `$1DA5` or `$1DA3` is nonzero, wait **30** frames, `$1FF2` = **3**, `$80:CC67` writes location **346** and scene `$7FFF`.

Harmless path (`$80:8778`): increment `$1FF0`. Count **4** warns. Count **8** subtracts **8** from karma, clamped at **0** (`BCC $880C` writes **0** and skips the notice when karma is below **8**), and always zeros the count. Counts **4** and **8** set the result `$B4` to **1**. Karma is stored in eighths; fight rewards use `karma >> 3`.

Party placement `$80:A287` copies equipment armour rating to `$7E:43D4`. Kind **11** then adds **2** when `$7E:3C18` dermal armour is set.

## Random below a range

`$80:C4EF`:

1. Range **0** returns **0**.
2. Shift the range left until carry, counting word steps from `$FFFE`.
3. The mask is the word at `$80:C510 + step`. Range **8** uses mask `$000F`.
4. Draw a word at `$80:C530`, AND the mask, and repeat while the value is `>= range`.

`$80:C530` builds the word from table `$80:C55D`, last byte `$1D04`, frame counter `$7E:1C92`, and PPU `$213C` / `$213D`. The new last byte never equals the previous one. The port does not read the PPU.

## Spell scripts and drain

`$80:F21E` (native `$01`) sets the record pointer to `$80:969D + 6` and opens the member spell list at `$80:E65D`. The list walks bytes 6–11 of that pointer, which are record bytes 12–17. Status Magic `$80:E658` uses the same list. Format: [status-and-magic.md](status-and-magic.md).

| Spell | Record byte | Jake script | Hired script | Drain |
| --- | --- | --- | --- | --- |
| Powerball | 12 | 713 | 728 | `4 + level` |
| Heal | 13 | 499 | 524 | `4 + level` |
| Invisibility | 14 | 98 | 119 | `4 + level` |
| Armor | 15 | 482 | 508 | `4 + level` |
| Summon spirit | 16 | 492 | 517 | `8 + 2 * level` |
| Freeze | 17 | 34 | 55 | `4 + level` |

`$80:E0A3` reads `$7E:3C13`. A zero word prints pointer `$74B7` (`No spell selected!`) and leaves the glove closed. `$80:E0DB` opens the spell glove, writes `$1D7B = $FFFF`, and sets action **3**. Native `$93` (`$80:8EDA`) starts `$7E:3C13` with the level byte at the long pointer `$7E:3C1A`. Native `$AA` reads one argument word, subtracts the low byte from `$7E:3C96` of the selected runner (`$1F7C >> 1`), and returns `$FFFF` or **0**. The fail notice uses text number **1** and **60** frames.

`$80:8B8A` adds to the same magic-point byte as an 8-bit wrap. Raise and rest refill are later natives.

| Native | Address | Role |
| --- | --- | --- |
| `$14` | `$80:8AFA` | Add object armour |
| `$27` | `$80:CE9B` | Add party health, capped at record byte 5 |
| `$28` | `$80:D15A` | Player object slot at `$0CDE` |
| `$79` | `$80:A8BC` | Set signed velocity XYZ |
| `$2C` | `$80:C9F0` | AND object flags |
| `$30` | `$80:8B08` | Subtract object armour |
| `$48` | `$80:8631` | Fight-list object: `$FFFF` returns the last entry; a listed slot returns the previous entry |
| `$5F` | `$80:8656` | `$FFFF` when the slot is in the fight list |
| `$64` | `$80:8E96` | Halt object, flag `$0400` |
| `$69` | `$80:8CCF` | `$FFFF` when the attacker can attack the target |
| `$73` | `$80:8D7F` | Velocity toward an object, `>> 5` steps; returns the step count |
| `$7C` | `$80:8E36` | Blast hit, **96** fine units on each axis |
| `$82` | `$80:D11A` | Set fine XYZ |
| `$8B` | `$80:8B8A` | Add magic points |
| `$92` | `$80:C9D5` | Object flags |
| `$93` | `$80:8EDA` | Start the selected spell script |
| `$9D` | `$80:8EB8` | Resume a halted object |
| `$CE` | `$80:C9E5` | OR object flags |

`$80:8CCF` requires attacker flag `$0004`, target flags `$0004` and not `$1000`, the target in the fight list, and a clear `$81:A25F` line. `$80:8E36` walks live objects from slot `$56` down and calls `$80:8691` when the object is hittable and each fine axis differs by less than `$60`. `$80:8D7F` writes velocities at `$0D3C`, `$0D94`, and `$0DEC`.

## Targeting cursor

`$80:DFDE` is native `$CF`. `$80:BC50` opens pointer kind `$FFFE` with projection bases `$05E4` / `$0BE8`. `$80:BC69` opens pointer kind `$FFFD` with the action-glove bases. `$7E:3C31` is Jake’s weapon object; a negative word prints text number **3** (pointer `$757C`). `$7E:3C13` is the selected spell script; a zero word prints pointer `$74B7`. `$7E:3C33` is weapon kind. `$7E:3C34` is weapon damage: aim action **4** when damage is below **7**, otherwise **7**. `$1D85` stores that action plus **1**. `$1D79` is `$FFFF` while the crosshair aims. `$1D7B` is `$FFFF` while the spell glove aims.

`$80:E0F5` faces Jake toward the pointer, then reads the crosshair or spell glove. Held A or X is required to return a fire or cast result. A hittable hit stores the slot at `$1D83`. Kind **1**, or spell aim with selected script `$01EC`, returns held A or newly pressed X. Other kinds return newly pressed A or X. No hittable hit returns newly pressed A. The result keeps the pad bits: `$80` is A and `$40` is X.

Script **473** is `$82:FC03`. After `$CF` returns bit `$80` and Jake has a weapon, it switches an open spell glove to the crosshair (native `$B7`), or calls native `$58` when the crosshair is open. Any result but **1** starts the action in `$1D85`, waits on `$0808`, then waits **10** frames unless `$3C19` is set. Result **1** is a blocked line. `$80:8A51` uses the glove hit slot `$01FA`, not `$1D83`. After `$CF` returns bit `$40`, a selected spell, and a clear `$1D8E`, the script switches an open crosshair to the spell glove (native `$6B`), or, when the glove is open, sets action **6**, waits for animation end, calls native `$93`, then restores action **3**.

## Miss marker

`$80:89B0` creates kind `$E6` with script `$80` (**128**):

1. Draw below `(target box height + $0A) * 4`, add the target’s fine Z, then `>> 2`.
2. Draw below **8**. Coarse X/Y add the signed words at `$80:8A23` and `$80:8A33`.
3. Armour word is the spot facing at `$80:8A13`. The shooter-facing load is unused.

| Spot | Facing `$8A13` | dX `$8A23` | dY `$8A33` |
| --- | --- | --- | --- |
| 0 | 4 | 4 | −5 |
| 1 | 4 | 5 | −6 |
| 2 | 4 | 6 | −7 |
| 3 | 4 | 7 | −8 |
| 4 | 6 | −5 | 4 |
| 5 | 6 | −6 | 5 |
| 6 | 6 | −7 | 6 |
| 7 | 6 | −8 | 7 |

`$1FEC` counts live effect objects. `$80:8511` zeros it. Scripts **128** and **271** skip the animation when the count is already **12**.

## Hit spark and impact

`$80:8691` creates kind `$A1` with script `$10F` (**271**) at the target’s coarse XY. Height is coarse Z plus box height plus **4**. The armour word is `((draw & $FF00) | dealt) - 1`.

When shooter slot `$B7` is not negative, `$80:8723` also creates kind `$E7` with script **128**. Height is `((fine Z + box height) >> 1) + box height) >> 1`. Facing index is shooter facing `<< 1`. Coarse X and Y each add the signed word at `$80:8850`. The armour word is `$80:8840`.

| Facing | `$8840` | `$8850` |
| --- | --- | --- |
| 0–3 | 4–7 | −1 |
| 4–7 | 0–3 | 1 |

Native `$22` (`$80:8EF5`) returns the object armour word at `$7E:43D4`.

## Fight list and party slots

`$80:8511` writes fight-list tail `$1FCC` as `$FFFE` and zeros `$1FEA`, `$1FEC`, and `$1FF0`. `$80:8521` increments the tail by **2** and stores the object slot at `$1FCE + tail`. The first entry snapshots karma `>> 3` at `$1FE8`. Fight music is presentation.

`$80:855E` walks from the tail down, closes the gap, and decrements `$1FCC` by **2**. The first removal, while `$1D87` and `$2DE6` are non-negative, decrements each nonzero `$7E:2DF8` party word. An empty list compares karma `>> 3` with `$1FE8` and may print the gain. `$80:866F` returns `$FFFF` when any listed object is on-screen and lacks `$1000`.

Party placement `$80:A1FD` writes the new slot at `$1FC4 + $2DE6`. `$80:A173` (native `$78`) increments `$2DE6` by **2** when a group member is added. New game `$80:9590` writes `$2DE6 = $FFFE`. After Jake is placed the tail is **0**.

`$80:8BC5` requires caller flag `$0004`. `$1D87 != 0` selects index **0**; otherwise the index is `draw below ((tail >> 1) + 1) << 1`. The party slot is `$1FC4 + index`. Flag `$1000` or a blocked `$81:A25F` line returns `$FFFF`. `$80:8C08` is native `$85`: an off-screen caller returns `$FFFF`. A zero `$1D87` walks party slots `$1FC4` from group tail `$2DE6` down to **0**; a nonzero lock uses only slot **0**. The nearest member by `|dx| + |dy| + |dz|` wins when flag `$1000` is clear and `$81:A25F` is unblocked. `$80:8C8D` and `$80:8CCF` are the random fight-list and can-attack queries.

`$80:8AB5` copies the caller bonus into close, unarmed, and armed bonuses, then uses caller kind, damage, and signed range. A negative target returns **0** (`STZ $B4` first). A blocked line returns `$FFFF`. `$80:8497` faces the shooter toward the target: Y-major `0`/`4`, X-major `2`/`6`, diagonals `1`/`3`/`5`/`7`.

`$80:B1DB` clears flags `$0004`, `$0200`, and `$0800`. Projection uses `$0C00 − diagonal − fine Z − camera Y` and `$0600 + fine Y − fine X − camera X`. A projected Y at least `$00D8` or X at least `$00F8` marks hidden `$0800`. A drawn part sets `$0004` when screen X is in `−8`…**247** and Y is in `−8`…**215**. `$80:B7E5` commits those bits.

`$80:A7C2` finds a free object slot in `$00`–`$56`, writes kind and fine XYZ as coarse `<< 2`, copies kind flags, and starts the script when it is not `$FFFF`. The native returns the new slot. `$80:A882` frees that slot for reuse.

USA actor **318** is Jake, record **300**, script **473**. New-game record **300** is `00 00 1E FF FF`. Generic Heavy Dude fight script **360** is the slice AI; morgue scripts **719** and **210** do not fight.
