# Shops and items

USA item holder, pickup, shop confirm, and nuyen spend. Confirmed against `rom/Shadowrun (USA).sfc` and bank `$80` assembly. Runtime C# loads decoded `assets/`, not these ROM addresses.

Observable rules: `docs/behavior.md`. Object-pool records: [sram-and-player-state.md](sram-and-player-state.md), [actors-and-kinds.md](actors-and-kinds.md).

## State-record holder

Each 5-byte pool record stores the holder in bytes 3–4. `$FFFF` means the object is unheld and may be placed. `$80:A343` skips a held record.

| Native | Address | Rule |
| --- | --- | --- |
| `$C5` | `$80:9D1B` | Returns `$FFFF` when the object’s record holder is not negative. `$FFFF` is negative, so an unheld object returns **0**. |
| `$6F` | `$80:9CED` | Pickup. Writes Jake’s object number `$7E:2DF0` into the holder. New-game Jake is `$08B2`. |
| `$C4` | `$80:9CFD` | Shop stock. Writes holder `$1538`. |
| `$70` | `$80:9D0C` | Drop. Writes `$FFFF`. |
| `$74` | `$80:CBC7` | Sets the holder of an actor-table offset to the given object number. |
| `$42` | `$80:9D31` | Argument **1** is the actor-table offset. Argument **0** is the expected holder. Returns `$FFFF` when that record’s holder equals argument **0**. A zero record pointer returns **0**. |
| `$2B` | `$80:9D4B` | Decrements record byte 2 as 8 bits. Returns `$FFFF` when the count reaches **0** or there is no record. A count of **0** becomes **255**. |
| `$26` | `$80:9D6F` | Adds the low byte of argument **1** to record byte 2 of the actor-table offset. Caps the stored count at **6**. A zero record address leaves the count unchanged. |
| `$C6` | `$80:CB0C` | Returns record byte 2 of the actor-table offset. A zero record address reads `$7E:0002`. |
| `$CC` | `$80:CB1D` | Returns the holder word of the actor-table offset. A zero record address reads `$7E:0003`. |
| `$75` | `$80:9C98` | Give. Argument **0** is the item slot. Argument **1** is the recipient actor-table offset. A zero `$13C4` record pointer returns immediately. Otherwise writes argument **1** into the record holder at `$7E:0003,X`. Walks from X=`$68` down by **8** while X is still non-negative, comparing `$1526` of the item slot to `$7E:3C2E,X` and `$7E:3C31,X`. A match on the armour object restores `$80:972C` armour object and `$80:972E` rating. A match on the weapon object loads `$80:972F` and writes that 16-bit word to `$7E:3C31`, `$7E:3C33`, and the low byte to `$7E:3C35`. Either match ends the walk. |
| `$BB` | `$80:9C67` | Same as `$75`, but argument **0** is the item’s actor-table offset. |

The holder natives do not remove the object from the room. The scripts do that with `$B8`. The next location load still skips that record.

Morgue Scalpel actor **188** runs script **827**, which calls helper **682**. **682** waits Examine `$80` and Pickup `$10`. Pickup then calls `$6F`, and `$B8` removes the object. Examine prints the item notice. A held Scalpel takes the same helper with mask `$100`, so the list is **Exit**, **Examine**, **Use**. Use calls helper **249** (`Use on:`) and native `$D7`.

## Use-on native

Native `$D7` (`$80:9B49`) takes no argument words and returns **2** bytes. `$80:9BC3` opens the action glove (`$80:BC37`) and loops until newly pressed `$01EA` AND `$C0C0`. `$01F6` negative returns `$FFFF`. Otherwise `$80:9BC3` compares the hit slot with player slot `$0CDE`: fine `|dx| + |dy|` must be below `$0081`, and `|dz|` must be below `$0081`. A far hit prints notice `$80:FE8B` at `(2,2)` size `12×3`, text number **0**, **60** frames, then returns `$FFFF`. An in-range hit closes the glove and returns the slot. `$80:9B49` then replaces a non-negative slot with `$1526,Y`.

Native `$5C` (`$80:CAD6`) takes one argument word and returns **2** bytes. `$82:D604` maps id `$5C` to `$CAD6`. `$82:D895` stores **1**. `$82:D7BA` stores **2**. The routine is `LDX $00` / `LDA.L $8DB034,X` / `ASL` / `STA $00` / `ASL` / `ADC $00` / `TAX` / `LDA.L $8CEFB4,X` / `STA $00`. Argument **0** is the actor-table offset. The result is that actor’s kind flags. Script **133** calls `$5C` twice on the `$D7` offset.

Native `$1F` (`$80:D0CC`) takes one argument word and returns **2** bytes. The routine is `LDX $00` / `LDA.L $8DB034,X` / `STA $00`. Argument **0** is the actor-table offset. The result is that actor’s kind index. Script **683** calls `$1F` on a Credstick Use-on hit that is not a listed Video Phone offset.

Native `$C0` (`$80:9BB6`) takes no argument words and returns **2** bytes. `$82:D604` maps id `$C0` to `$9BB6`. `$82:D895` stores **0**. `$82:D7BA` stores **2**. The routine is `LDA #$FFFF` / `STA $1D89` / `JSR $9BC3` / `STZ $1D89`. `$80:9BC3` is the same glove wait as `$D7` and returns the hit slot or `$FFFF`. `$C0` does not replace that slot with `$1526`. `$80:BCB3` skips kind **11** unless `$01F4` is `$FFFD`, `$1D7B` is set, or `$1D89` is set. Script **788** calls `$C0` after helper **249**.

Native `$8E` (`$80:9B3C`) takes no argument words and returns **2** bytes. `$82:D604` maps id `$8E` to `$9B3C`. `$82:D895` stores **0**. `$82:D7BA` stores **2**. The routine is `LDA #$FFFF` / `STA $1D89` / `JSR $9B49` / `STZ $1D89`. `$80:9B49` is `$D7` and returns the hit actor-table offset or `$FFFF`. `$80:BCB3` skips kind **11** unless `$01F4` is `$FFFD`, `$1D7B` is set, or `$1D89` is set. Helper **17** calls `$8E` after helper **575**.

Location **380** Gun Case actor **586** runs script **180**, which calls helper **652** with price **3000** and actor offset **343**. **652** waits Examine `$80` and Buy `$20`. After those waits it calls native `$A6` (`$80:FF43`) to close the notice windows. Buy then reads the item count with native `$C6` (`$80:CB0C`) and the holder with native `$CC` (`$80:CB1D`). Yes spends **3000** and gives actor **49** (record **514**, Viper H. Pistol) to Jake. The case record flags gain bit **0** and the case stays in the room.

## Action menu native

Native `$13` (`$80:9B23`) opens the action list `$80:996E` with the argument mask and returns the chosen action bits. Item helpers use this when the caller passes a nonzero mask.

## Nuyen

Nuyen is a 32-bit total at `$7E:3C0D` low and `$7E:3C0F` high.

| Native | Address | Rule |
| --- | --- | --- |
| `$98` | `$80:CCAB` | Adds a 16-bit amount. Carry increments the high word. A wrapped high word saturates the total at `$FFFFFFFF`. |
| `$B6` | `$80:CCCF` | Subtracts a 16-bit amount and clamps at **0**. |
| `$BE` | `$80:CCF0` | Shop spend. Success stores the new total and returns `$FFFF`. A shortfall leaves the total unchanged and returns **0**. |

Native `$72` (`$80:CD13`) opens a Yes/No window of `6×4` at the left and top cells in its two arguments. Menu pointers `$80:CD61` are `Yes` and `No`. Confirming Yes returns `$FFFF`. No or cancel returns **0**.

Shop script **77** asks `$72`, spends `$96` (**150**) with `$BE`, then gives the item to Jake with `$74` holder `$08B2`. A failed spend prints the conversation refusal and leaves the item unheld.

Negotiation skill is Jake record byte `$7E:3C06`. Script **63** (`byNegotiation`) returns one of three caller values from Negotiation **0–2**, **3–4**, and **5+**.