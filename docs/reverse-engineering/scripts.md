# Scripts

USA Beam script tables, interpreter, wait, and the natives required to talk in the new-game morgue. Confirmed against `rom/Shadowrun (USA).sfc` and bank `$80` / `$82` assembly. Runtime C# loads decoded `assets/scripts/`, not ROM tables.

## Tables

`$80:C298` loads a script:

| Table | USA address | Contents |
| --- | --- | --- |
| Banks | `$82:D970` | **936** bank bytes |
| Pointers | `$82:DD18` | 936 little-endian addresses |
| Return bytes | `$82:E468` | bytes pushed back to the caller |
| Argument bytes | `$82:E810` | argument block size; actor scripts use **2** |

Native calls use `$80:F495`:

| Table | USA address | Contents |
| --- | --- | --- |
| Pointers | `$82:D604` | **219** bank-`$80` addresses |
| Return bytes | `$82:D7BA` | |
| Argument words | `$82:D895` | |

`$80:F495` pops each argument word from the operand stack into `$00`, `$02`, `$04`, …. The last pushed word is argument **0**. Wait `$80:C3D1` therefore reads the event mask from `$00` and the frame count from `$02`. Notice `$80:FE8B` reads the text number from `$0A`. Set-action `$80:A912` and set-facing `$80:AA3C` read the object slot from `$00`. Script-word get `$80:CBD7` and set `$80:CBE0` take an even byte offset in `$00` into the 32 saved words at `$7E:3BBB`; word `n` is offset `n * 2`.

Script **632** is `$83:E924`. Script **822** is `$83:EC1B`. Actor scripts receive the object slot as local 0.

## Interpreter

`$80:F353` reads an even opcode and jumps through `$80:F27E`. `$80:F8F1` is the fault handler. Each script starts with two header bytes: scratch size and stack size. Bytecode begins at header+2. Jump targets are bytecode offsets.

Values are 16-bit words. True is `$FFFF`. Locals sit at direct-page `$13`. Opcode `$58` calls a native. Native `$9E` is wait. Native `$94` opens a conversation.

`$80:C298` copies a callee’s argument words onto that task’s operand stack in caller push order. The last pushed word is the first the callee pops. Actor scripts receive the object slot that way and store it with `$2C` into local 0. A call or conversation entry script runs until that script waits or ends, then the caller continues. Hire script **70** calls helpers **63** and **178**, then offer script **354**, in that same run.

A call (`$52`, `$80:F42A`) pushes the callee's result only when the **callee's** return byte at `$82:E468` is nonzero. The caller's own return byte plays no part. With that rule, every reachable path in all **841** scripts ends with exactly its return value on the stack. `$56` (`$80:F488`) pops the result word into `$0000`. `$50` (`$80:F41E`) with no open `$4C` reads local 0 as an address; no script does that. Arguments arrive on the operand stack only. Scratch bytes are not cleared.

Compare handlers pop the right operand and compare it with the left. All compare unsigned words. The variants first test one operand's sign:

| Opcode | True when | Sign test |
| --- | --- | --- |
| `$8A`, `$A2` | left < right, or right is **0** | none |
| `$8C` | as `$8A` | left negative: true |
| `$8E` | as `$8A` | right negative: false |
| `$92` / `$94` / `$96` | left <= right | none / left negative: true / right negative: false |
| `$9A` / `$9C` / `$9E` | left > right | none / left negative: false / right negative: **true** |
| `$A4` / `$A6` | left >= right, and right is not **0** | left negative: false / right negative: **true** |
| `$AA`, `$B0` | equal | none |
| `$AC` (`$80:F81C`) | **not** equal | left negative: false |
| `$AE` (`$80:F838`) | always | right negative: false |
| `$B2`, `$B8` | not equal | none |
| `$B4` / `$B6` | not equal | left negative: true / right negative: **true** |

`$90`, `$98`, `$A0`, and `$A8` fault. Reachable bytecode never uses `$8E`, `$96`, `$9E`, `$A2`, `$A4`, `$A6`, `$AE`, or `$B6`.

Multiply (`$60`–`$66`, `$80:F54B`) keeps the low word. Its last partial product uses the right operand's high byte where the low byte belongs, so the result is `(left & $FF) * right + ((left >> 8) * (right >> 8) << 8)`. Every multiply in the scripts has a left value below **256**, where that is exact. `$62` takes the left operand's sign, `$64` the right's, `$66` both.

Divide (`$68`–`$6E`, `$80:F5D3`) shifts both operands right until the divisor is below `$100`, then divides. Its correction step reads bytes that are always **0**, so it never corrects. Dividing by **0** gives `$FFFF`. Remainder (`$70`–`$76`, `$80:F678`) returns the left value unchanged when right >= left, equal values included. No script divides or takes a remainder.

Shifts (`$7A`, `$7C`) move one bit per count, so a count above **15** gives **0**.

## Tasks and wait

`$80:C1B3` runs the script tasks once per location frame, after the pointer and before the header triggers (`$80:8000`). It starts at the list tail `$0268` and follows the previous links at `$032E`, so the **newest task runs first**. For each task `$80:C1C9` checks its wait (`$80:C399`) and, when that is over, runs it before going on to the next. `$80:C31A` adds a task at the tail, so a task started during the walk first runs on the next frame. Three places run a new task at once through `$80:C19A`: a conversation entry script (`$80:917F`), a held item's script (`$80:E50F`), and a hired runner's spell (`$80:E758`).

`$80:C33A` links a called script right after its caller and writes `$FFFF` to the caller's wait mask `$0BBE`. The callee runs at once. When it ends, `$80:C1F1` finds the negative mask, clears it, and resumes the caller in the same frame. A task whose mask is **0** after it runs has ended and `$80:C366` frees it. A wait on mask **0** therefore ends the script. No script does that with a constant mask.

`$80:8E96` (native `$64`) sets bit `$1000` in the wait mask of the object's task, following `$038E` to the innermost called script. `$80:C399` leaves such a task alone, timer included. `$80:8EB8` (native `$9D`) clears the bit. Only the task bound at `$136C` is held, and starting a new wait overwrites the bit.

`$80:A7C2` creates an object and, when the actor script id is not `$FFFF`, starts that script through `$80:C336`. The task slot is stored at `$136C`. `$81:A772` writes `$FFFF` to kind word `$7E:3F04` for even slots `$56` down to `$00`. `$80:A7C2` starts at `$58`, steps down by **2**, and takes the first slot whose kind word is negative. `$80:A882` writes `$FFFF` back to that kind word. Actor scripts store the returned slot as a byte in local 0.

Native **`$A2`** (`$80:F91D`) waits one frame, refreshes newly pressed `$01EA`, and repeats until `$01EA` AND `$E0C0` is nonzero. That mask is B, Y, Select, A, or X.

Native **`$6D`** (`$80:E17D`) appends argument **0** to the `$7E:3C1C` phone-number list when that id is not already present.

Native **`$89`** (`$80:E199`) returns **0** when `$7E:3C1C` is empty. Otherwise it fills `$1D8F` with **Exit** pointer `$70C8`, looks up each list id in `$80:D980` into `$1D91`, and calls `$80:A654`. `$FFFF` or row **0** returns **0**. Row `n` returns the list word at offset `(n - 1) * 2`.

Native **`$9A`** (`$80:CBE9`) ORs argument **1** into the script word at `$7E:3BBB` plus argument **0**.

Native **`$03`** (`$80:CBF6`) ANDs argument **1** into that same word. `$80:CBF6` is `LDX $00` / `LDA $7E:3BBB,X` / `AND $02` / `STA $7E:3BBB,X`. `$82:D895` stores **2** argument words. `$82:D7BA` stores **0** return bytes.

Wait native **`$9E`** (`$80:C3D1`) stores the event mask at `$0BBE` and the frame count at `$0C1E`. `$80:C399` lets a task with mask **0** run; that is how a new task starts. A negative mask stays waiting. Otherwise the wait ends when a watched event bit is set in `$0C7E`, or when the timer bit is set and the frame count reaches 0. The count is decremented before the test, so **0** frames lasts **65536**. Bits `$8000` and `$1000` never match an event. The wait returns the matched event bits. Event bits: timer **1**, talk **2**, arrived **4**, animation end **8**, pickup **`$10`**, examine **`$80`**, defeated **`$800`** (`$80:86DF`). `$80:C8C3` / `$80:C990` OR arrived when pathing `|dx|+|dy|` is below **16**. `$80:AC42` OR animation-end when a one-shot action finishes. `$80:BFCB` walks `$038E` while `$0BBE` is negative, so a child script’s wait is the object’s glove wait.

`$80:C01C` ORs the chosen action into `$0C7E`.

`$80:A343` writes the actor-table offset to `$1526` and the state-record WRAM pointer to `$13C4`. Native **`$0D`** indexes `$8D:B032` by that table offset. Decoded actor index `n` is table offset `n * 7`. Actor **290** is offset **2030**. Actor **292** is offset **2044**.

## Talk natives

| Id | Address | Role |
| --- | --- | --- |
| `$02` | `$80:CA0A` | Object record flags (record byte 1) from `$13C4` |
| `$0A` | `$80:C65D` | Distance to the player: `max(|dx|,|dy|) >> 2` on fine coordinates |
| `$91` | `$80:C664` | Distance between argument **0** and argument **1**, same measure. An unplaced slot returns **0** |
| `$0D` | `$80:CB83` | OR record flags of the actor-table offset |
| `$4B` | `$80:CB9B` | AND record flags of the actor-table offset |
| `$17` | `$80:CC9C` | Header word of a location-table entry. Runtime compares the decoded header index. |
| `$22` | `$80:8EF5` | Object armour word at `$7E:43D4` |
| `$28` | `$80:D15A` | Player object slot at `$0CDE`. `$80:D15A` loads that word and returns it. |
| `$58` | `$80:8A51` | Jake shoots the glove target |
| `$CF` | `$80:DFDE` | Player control; returns the fire or spell bits |
| `$B9` | `$80:C771` | Walk to coarse X, Y in motion mode **1**. `$2F` (`$80:C76C`) is the same in mode **0** |
| `$7E` | `$80:CC89` | Header word of the current location. Runtime compares the decoded header index. |
| `$BA` | `$80:CAFB` | Record flags of the actor-table offset |
| `$1D` | `$80:C694` | Start mode-1 walk to a location point |
| `$33` | `$80:CA84` | OR record flags of the object slot |
| `$3B` | `$80:C792` | Clear `$7E:40BC` (stop motion) |
| `$6A` | `$80:AA3C` | Set facing |
| `$79` | `$80:A8BC` | Set velocity XYZ at `$0D3C`, `$0D94`, and `$0DEC` |
| `$44` | `$80:A8CE` | Object velocity X word |
| `$46` | `$80:A8D6` | Object velocity Y word |
| `$47` | `$80:A8DE` | Object velocity Z word |
| `$B3` | `$80:D96F` | Signed half of argument **0** |
| `$8F` | `$80:D166` | Forget the keyword byte |
| `$7A` | `$80:CA9A` | AND record flags of the object slot |
| `$80` | `$80:C68F` | Start mode-0 walk straight to a location point |
| `$7F` | `$80:CD9F` | End the open conversation (`$1D7F` = `$FFFF`) |
| `$94` | `$80:92EF` | Open conversation |
| `$95` | `$80:CA72` | Set object record flags |
| `$99` | `$80:92BD` | Print a text number in the conversation window |
| `$D6` | `$80:92DE` | Append a text number at the current conversation cursor |
| `$9E` | `$80:C3D1` | Wait |
| `$B4` | `$80:9471` | Set object dialog word |
| `$B5` | `$80:D0D5` | Place the object at a location point, coarse `<< 2` |
| `$B8` | `$80:A882` | Free the object slot. The calling script keeps running. |
| `$C7` | `$80:FE8B` | Notice window |
| `$D0` | `$80:A912` | Set action |
| `$D1` | `$80:D12C` | Set action and facing |
| `$07` | `$80:8BC5` | Choose enemy target |
| `$08` | `$80:CA19` | Object record health |
| `$10` | `$80:8AB5` | Shoot with caller weapon fields |
| `$1B` | `$80:CF63` | Turn toward an object |
| `$3E` | `$80:C4EF` | Draw below a range |
| `$4F` | `$80:A8E6` | Coarse X (`fine >> 2`). An unplaced slot, including `$FFFF`, returns **0** |
| `$50` | `$80:A8F0` | Coarse Y (`fine >> 2`). An unplaced slot returns **0** |
| `$51` | `$80:A8FA` | Coarse Z (`fine >> 2`). An unplaced slot returns **0** |
| `$63` | `$80:C530` | Random word |
| `$7B` | `$80:CD82` | Add karma |
| `$9F` | `$80:CAB0` | Set record health |
| `$A3` | `$80:D14B` | Depth-mode AND `$8001` |
| `$A8` | `$80:A7C2` | Create object |
| `$AB` | `$80:8521` | Append fight list |
| `$B2` | `$80:D13D` | Set depth-mode bits |
| `$BF` | `$80:855E` | Remove fight list |
| `$14` | `$80:8AFA` | Add object armour |
| `$27` | `$80:CE9B` | Add party health |
| `$2C` | `$80:C9F0` | AND object flags |
| `$30` | `$80:8B08` | Subtract object armour |
| `$48` | `$80:8631` | Fight-list neighbour |
| `$5F` | `$80:8656` | Fight-list membership |
| `$64` | `$80:8E96` | Halt object |
| `$69` | `$80:8CCF` | Can attack |
| `$62` | `$80:8D3F` | Velocity toward argument **1**. Step count is `(|dx| + |dy| + |dz|) >> 4`, or **1**. Adds half that count to Z velocity. Returns the step count |
| `$73` | `$80:8D7F` | Move toward an object |
| `$9B` | `$80:A904` | Add argument **1** `<< 2` to fine Z |
| `$7C` | `$80:8E36` | Blast hit |
| `$82` | `$80:D11A` | Set fine XYZ |
| `$8B` | `$80:8B8A` | Add magic points |
| `$92` | `$80:C9D5` | Object flags |
| `$93` | `$80:8EDA` | Start selected spell |
| `$9D` | `$80:8EB8` | Resume object |
| `$AA` | `$80:8B43` | Spend magic points |
| `$CE` | `$80:C9E5` | OR object flags |
| `$0B` | `$80:BAFC` | Place a party object on Jake’s follow trail |
| `$1A` | `$80:BB70` | Face a party object from the location facing, action **2**, speed **4** |
| `$20` | `$80:D049` | Restore **13** runner magic points and max health |
| `$24` | `$80:8AF1` | Set object armour word |
| `$45` | `$80:CD6D` | Close the glove and hide the health bar until the next room (`$1D7D`). Called before script **473** starts, it also leaves Jake out of the room |
| `$4C` | `$80:C43E` | Play effect-table offset |
| `$4D` | `$80:D10E` | Clear velocity XYZ |
| `$59` | `$80:866F` | `$FFFF` when the fight list has a targetable object |
| `$5B` | `$80:A8AA` | Clear object task word `$136C` |
| `$6C` | `$80:D19A` | Turn toward the player and set facing |
| `$29` | `$80:D1A5` | Facing from argument **0** toward the player |
| `$34` | `$80:8B16` | Wear armour on the selected runner |
| `$23` | `$80:8B9F` | Equip a weapon on the selected runner |
| `$83` | `$80:A242` | Remove party member by object slot |
| `$71` | `$80:90CF` | Insert the keyword byte into Jake’s sorted list |
| `$97` | `$80:9104` | `$FFFF` when the keyword byte is known |
| `$CA` | `$80:CEFE` | Add magic points, capped at Magic `* 10` |
| `$D5` | `$80:A224` | Party fights word of the object slot |
| `$B1` | `$80:8371` | `$FFFF` when the named action box is clear of collision |
| `$21` | `$80:C6E6` | Move the object straight toward the player |
| `$2F` | `$80:C76C` | Straight motion to coarse X and Y (`<< 2`), mode **0**. Z unchanged |
| `$3F` | `$80:C9DD` | Replace the object flag word |
| `$AD` | `$80:C6ED` | Mode-**1** straight motion toward the player |
| `$B0` | `$80:C6C8` | Mode-**1** straight motion toward argument **1** |
| `$26` | `$80:9D6F` | Add to actor record byte 2, cap **6** |
| `$AE` | `$80:A9D9` | Reset object motion, action, box, and frames. Velocity stays |
| `$D4` | `$80:D104` | Progress word low byte |
| `$D7` | `$80:9B49` | Use-on target: actor-table offset, or `$FFFF` |
| `$5C` | `$80:CAD6` | Kind flags of the actor-table offset |
| `$C0` | `$80:9BB6` | Use-on target: object slot, or `$FFFF`. The glove can hit Jake |
| `$01` | `$80:F21E` | Hired runner spell list; runs the chosen spell script |
| `$6E` | `$80:BB60` | `$FFFF` when the object never started an action |
| `$A5` | `$80:8D0B` | Order target: object slot, or `$FFFF`. No reach check |
| `$A7` | `$80:C6F4` | Order the object to walk to the spot under the glove |
| `$AF` | `$80:EA38` | Open the status sheet of the object slot |
| `$BC` | `$80:9B56` | Spell target: object slot, or `$FFFF`. Also stored at `$1FEE` |
| `$A6` | `$80:FF43` | Close every live notice window |
| `$C6` | `$80:CB0C` | Actor record byte 2 count |
| `$CC` | `$80:CB1D` | Actor record holder word |
| `$52` | `$80:C431` | Pan song volume to the object slot |
| `$77` | `$80:D7A5` | Start a four-member path swarm around argument **0** |
| `$A1` | `$80:D94D` | Path swarm XY start-phase goal, argument **0** AND `$01FE` |
| `$BD` | `$80:D956` | Path swarm XY speed goal, argument **0** AND `$01FE` |
| `$05` | `$80:D944` | Path swarm height start-phase goal, argument **0** AND `$01FE` |
| `$16` | `$80:D95F` | Path swarm height speed goal, argument **0** AND `$01FE` |
| `$1E` | `$80:D823` | Move the path swarm one frame |
| `$AC` | `$80:D5CC` | Start the swarm orbit around argument **0** |
| `$8C` | `$80:D604` | Move the swarm orbit one frame |
| `$5E` | `$80:D6DC` | Bob argument **0** on the first bob phase |
| `$65` | `$80:D703` | Bob argument **0** on the second bob phase |
| `$31` | `$80:D731` | Orbit argument **0** on follower phase **0** |
| `$32` | `$80:D737` | Orbit argument **0** on follower phase **1** |
| `$35` | `$80:D73D` | Orbit argument **0** on follower phase **2** |
| `$36` | `$80:D743` | Orbit argument **0** on follower phase **3** |
| `$37` | `$80:D749` | Orbit argument **0** on follower phase **4** |
| `$38` | `$80:D74F` | Orbit argument **0** on follower phase **5** |
| `$39` | `$80:D755` | Orbit argument **0** on follower phase **6** |
| `$3A` | `$80:D75B` | Orbit argument **0** on follower phase **7** |
| `$D8` | `$80:8D4E` | Jump argument **0** toward location point argument **1**. Returns the step count |
| `$18` | `$80:D5EA` | Reset the circle follower spawn |
| `$09` | `$80:D228` | Start a twelve-member Naga swarm around argument **0** |
| `$A9` | `$80:D2AF` | Aim or step the Naga swarm |
| `$85` | `$80:8C08` | Nearest party member to argument **0** |
| `$55` | `$80:D975` | Start a brightness fade from argument **0** |
| `$60` | `$80:CB6F` | Set actor record flags |
| `$11` | `$80:D968` | Write `$FFFF` to `$1FF6` |
| `$25` | `$80:C6C3` | Mode-**0** straight motion toward argument **1** |
| `$2A` | `$80:E218` | Stop the Cortex bomb |
| `$C8` | `$80:E21F` | Start the Cortex bomb |
| `$D9` | `$80:CFE6` | Write `$FFFF` to `$1FF4` |

`$80:A8CE` is native `$44`: `LDX $00` / `LDA $0D3C,X` / `STA $00`. `$80:A8D6` and `$80:A8DE` are the matching Y and Z reads at `$0D94` and `$0DEC`. `$80:A8DE` is native `$47`: one argument word, return **2**. `$82:D604` maps id `$47` to `$A8DE`. `$82:D895` stores **1**. `$82:D7BA` stores **2**. Script **415** reads that Z word after `$44` and `$46`. `$80:A8E6` is `LDX $00` / `LDA $0E44,X` / two `LSR` / `STA $00`. `$80:A8F0` and `$80:A8FA` use `$0E9C` and `$0EF4`. A slot of `$FFFF` is still used as the index; fight script **372** discards that comparison when native `$07` returned `$FFFF`. The port returns **0** for a slot that is not placed. `$80:C664` loads Y from argument **1** and falls into `$80:C666`, which returns `max(|x0-x1|, |y0-y1|) >> 2`. `$80:C65D` loads Y from the player slot and uses that same routine.

`$80:D15A` is `LDA $0CDE` / `STA $00` / `RTS`. `$80:A8BC` stores argument words `$02`, `$04`, and `$06` as signed velocities. `$80:C6C3` is native `$25`: two argument words, no return. `$82:D604` maps id `$25` to `$C6C3`. `$82:D895` stores **2**. `$82:D7BA` stores **0**. The routine writes mode **0**, then `$80:C6CB` stores argument **0**, a zero absolute-X word, argument **1**, and the motion flag. `$80:C6E6` is native `$21`: `LDA $0CDE` / `STA $02` / `BRA $C6C3`. Script **108** pushes the `$07` target and its object slot, then calls `$25`. `$80:C76C` is `LDA #$0000` / `BRA $C774`. `$C774` writes mode **0** at `$7E:4114`, argument **1** shifted left by **2** at `$7E:416C`, argument **2** shifted left by **2** at `$7E:41C4`, and **1** at `$7E:40BC`. `$80:C9DD` is `LDX $00` / `LDA $02` / `STA $1474,X` / `RTS`. `$80:C6C8` is `LDA #$0001` and falls into `$80:C6CB`, which stores that mode, writes **0** to `$7E:416C`, stores argument **1** at `$7E:41C4`, and sets `$7E:40BC`. `$80:C6ED` loads `$0CDE` into `$02` and branches to `$80:C6C8`. `$80:9D6F` loads `$8D:B032,X`, adds `$02` to `$7E:0002`, and caps at **6**. `$80:A9D9` zeros `$7E:421C` / `$4274` / `$42CC` / `$4324` / `$437C` and `$7E:40BC`. `$80:D104` is `LDA $7E2DE4` / `AND #$00FF`. `$80:FF43` walks the four notice slots at `$7E:0232`, closes each live window through `$80:FA08`, and writes `$FFFF`. `$80:CB0C` loads `$8D:B032,X` and returns `$7E:0002` of that record. A zero table address reads `$7E:0002`. `$80:CB1D` returns the holder word at `$7E:0003`. A zero table address reads `$7E:0003`. `$80:C431` is `LDA $02` / `JSR $C3E6` / `LDA #$000D` / `JSL $81:EFC8`. `$80:C3E6` writes the level to `$4202`, then pans from argument **0**. `$81:EFC8` sends command **`$0D`** with the packed left/right volumes. `$80:D7A5` is native `$77`: one argument word, no return. It copies argument **0** to X, stores `argument & $FF7F` as the origin slot at `$1D13`, and writes that origin’s fine XYZ from `$0E44` / `$0E9C` / `$0EF4` to `$1D27` / `$1D29` / `$1D2B`. The loop runs Y from **0** to **8** step **2**. Kind is **`$0106`** when `argument & $80` is set, otherwise **`$008C`**. Spawn coarse XYZ is fine XYZ `>> 2`. Script is **`$032E`** (**814**). `$80:A7C2` creates each member; the returned slot low byte is stored at `$1D0B,Y`. Then `$1D45`, `$1D49`, `$1D5D`, `$1D63`, `$1D59`, and `$1D5B` are cleared and `$1D5F` / `$1D61` are set to **`$0100`**. Object slots are even bytes `$00`–`$56`. A flagged argument is outside that table, so the cartridge spawn index is the unmasked X while the stored path origin uses the masked slot. C# slots are list indices, so the port spawns at the masked origin object. Script **349** ORs **`$80`** onto actor **747**’s slot before the call. `$80:D94D` is native `$A1`: one argument word, no return. `$82:D604` maps id `$A1` to `$D94D`. `$82:D895` stores **1**. `$82:D7BA` stores **0**. The routine is `LDA $00` / `AND #$01FE` / `STA $1D5F` / `RTS`. `$1D5F` is the path XY start-phase goal that `$80:D823` later steps `$1D59` toward. Script **349** pushes **`$0140`** and calls `$A1` immediately after `$77`. `$80:D956` is native `$BD`: same mask, `STA $1D61`. `$1D61` is the path XY speed goal that `$80:D823` steps `$1D45` toward. Script **349** pushes **`$40`** and calls `$BD` after `$A1`. `$80:D944` is native `$05`: same mask, `STA $1D5D`, the height start-phase goal. `$80:D95F` is native `$16`: same mask, `STA $1D63`, the height speed goal. Script **349** pushes **`$0180`** for both. `$80:D823` is native `$1E`: one argument word, no return. The routine does not read `$00`. `$82:D604` maps id `$1E` to `$D823`. `$82:D895` stores **1**. `$82:D7BA` stores **0**. It doubles origin fine X/Y from `$1D27` / `$1D29` into `$1D3F` / `$1D41`, quadruples origin fine Z from `$1D2B` into `$1D43`, and copies start phases `$1D59` / `$1D5B` to `$1D55` / `$1D57`. Y runs **0** to **`$0A`** step **2**. `$1D0B,Y` is the object slot: four members, then the origin at `$1D13`. Each axis adds `table[$80:D399 + (phase & $01FF)] - $40` into the matching accumulator, then writes fine X/Y as the sum `>> 1` and fine Z as the sum `>> 2`. XY phase `$1D55` then adds `(sample >> 2) - $10`; height phase `$1D57` adds `(sample >> 1) - $20`. Speed samples use `$1D45` / `$1D49` AND `$01FF`, except index **`$80`** reads **`$81`**. After the loop, `$1D45`, `$1D49`, `$1D5B`, and `$1D59` each step by **2** toward `$1D61`, `$1D63`, `$1D5D`, and `$1D5F`. The USA wave table is **512** bytes at `$80:D399`, PC `0x5399`, SHA-256 `101f05255318a13a48d4135e1420aa7d340b24c849d78e172d60b4a893eece8a`. Runtime loads `assets/world/wave-table.bin`. `$80:90CF` is native `$71`: one argument word, no return. `$82:D604` maps id `$71` to `$90CF`. `$82:D895` stores **1**. `$82:D7BA` stores **0**. The routine is `SEP #$20`, then the same sorted insert as `$80:908C` against `$7E:3CA3`, using the low byte of argument **0** at `$00`. A match or a newly written `$FF` ends the insert. Script **414** pushes **`$0E`** (Drake) and calls `$71`. Opcode `$36` is `$80:F8CC`: `LDA ($00),Y` / `TAX` / `PLA` / `STA.L $7E0000,X`. Opcode `$18` is `$80:F8AE`: the matching `LDA.L $7E0000,X`. Script **414** then stores `$FFFF` at `$1D25`. No USA engine instruction names `$1D25`. `$80:D5EA` writes `$0180` to `$1D0B,X` for X **0**–**`$1E`**, covering `$1D25`. `$80:D604` stores each new circle-follower slot at `$1D1B,Y`; Y **`$0A`** is `$1D25`. `$82:D604` maps native `$8C` to `$D604`. `$80:D6CC` lists follower scripts **85**, **90**, **95**, **99**, **102**, **105**, **106**, and **112**. Those scripts load `$1D25` and compare it with **0**. Scripts **276**, **301**, and **456** load the same word. Script **414** stores **0** at `$1D25` after the leader is defeated. `$80:D5CC` is native `$AC`: one argument word, no return. `$82:D604` maps id `$AC` to `$D5CC`. `$82:D895` stores **1**. `$82:D7BA` stores **0**. The routine is `LDA $00` / `STA $1D69` / `LDA #$0100` / `STA $1D71` / `STZ $1D6F` / `STZ $1D73` / `STZ $1D75` / `STZ $1D51` / `STZ $1D53` / `JSR $D5EA` / `RTS`. `$1D69` is the leader slot. `$1D71` is circle phase. `$1D6F` is height phase. `$1D73` and `$1D75` are the two bob phases. `$1D51` is circle speed. `$1D53` is circle phase speed. Opcode `$36` stores a script word at `$7E:0000` plus the bytecode address, so a script write of `$1D53` is that same WRAM word. Opcode `$18` reads it. `$80:D5EA` is also native `$18`: no argument words, no return. `$82:D604` maps id `$18` to `$D5EA`. `$82:D895` stores **0**. `$82:D7BA` stores **0**. The routine is `STZ $1D4D` / `LDA #$0064` / `STA $1D4F`, then the `$0180` fill of `$1D0B`–`$1D29`. `$1D4D` is the follower index. `$1D4F` is the spawn countdown. Script **112** calls `$18` after helper **628** returns. Script **414** pushes its object slot and calls `$AC` after writing `$1D25` to `$FFFF`; the reset fill then stores `$0180` at `$1D25`. `$80:D604` is native `$8C`: one argument word, no return. `$82:D604` maps id `$8C` to `$D604`. `$82:D895` stores **1**. `$82:D7BA` stores **0**. The routine does not read `$00`. It loads circle speed `$1D51`, and the unsigned compares `CMP #$0014` / `BCC`, then `CMP #$FFEC` / `BCS`, store **`$FFEC`** for every 16-bit speed. Circle phase `$1D71` adds circle phase speed `$1D53` and keeps **`$01FF`**. Height phase `$1D6F` adds the stored speed and keeps **`$01FF`**. Leader slot `$1D69` receives fine Z `(wave[height] >> 1) + $0160` at `$0EF4`, fine X `wave[circle] + $0680` at `$0E44`, and fine Y `wave[(circle + $80) & $01FF] + $0AC8` at `$0E9C`. Facing is `((circle + $20) & $01FF) << 2`, then `XBA` and AND **7**, passed with the leader slot to `$80:AA3C`. A negative `$1D4F` skips the spawn. Otherwise `$1D4F` drops by **1**. A remaining nonzero count returns. Count **0** creates kind **`$0078`** at coarse X **`$019B`**, Y **`$0293`**, Z **`$0065`**, script `$80:D6CC,Y` for follower index Y `$1D4D`. `$80:A7C2` returns the slot, stored at `$1D1B,Y`. Y then adds **2**. The next countdown is **8**, or **`$FFFF`** when Y becomes **`$10`**. `$80:D6CC` lists scripts **85**, **90**, **95**, **99**, **102**, **105**, **106**, and **112**. Y **`$0A`** writes `$1D25`. Script **414** pushes **0** and calls `$8C` after `$AC`, then waits one frame on script word **`$10`** and repeats. After each wait it increments a counter. At **`$00F0`** it calls native `$4C` and stores **8** at `$1D53`. At **`$0130`** it stores **0** at `$1D53` and clears the counter. `$80:D6DC` is native `$5E`: one argument word, no return. `$82:D604` maps id `$5E` to `$D6DC`. `$82:D895` stores **1**. `$82:D7BA` stores **0**. The routine is `LDA $00` / `STA $1D6D`, then `$1D73` adds **`$20`** and keeps **`$01FF`**. Fine Z of slot `$1D6D` becomes `(wave[$1D73] >> 3) + $0160` at `$0EF4`. `$1D73` is the first bob phase that `$AC` clears. Script **276** pushes its object slot and calls `$5E` after a one-frame wait, then reads record flags and `$1D25`. Location **75** actor **419** runs that script. `$80:D703` is native `$65`: one argument word, no return. `$82:D604` maps id `$65` to `$D703`. `$82:D895` stores **1**. `$82:D7BA` stores **0**. The routine is `LDA $00` / `STA $1D6B`, then `$1D75` adds **`$20`** and keeps **`$01FF`**. The sample index is `($1D75 + $0100) & $01FF`. Fine Z of slot `$1D6B` becomes `(wave[sample] >> 3) + $0160` at `$0EF4`. `$1D75` is the second bob phase that `$AC` clears. Script **301** pushes its object slot and calls `$65` after a one-frame wait, then reads record flags and `$1D25`. Location **75** actors **418** and **422** run that script. `$80:D731`, `$D737`, `$D73D`, `$D743`, `$D749`, `$D74F`, `$D755`, and `$D75B` are natives `$31`, `$32`, `$35`, `$36`, `$37`, `$38`, `$39`, and `$3A`: one argument word, no return. `$82:D604` maps those ids to those addresses. `$82:D895` stores **1**. `$82:D7BA` stores **0**. Each entry loads Y with **0**, **2**, **4**, **6**, **8**, **`$0A`**, **`$0C`**, or **`$0E`** and jumps to the shared body at `$80:D75E`, except `$D75B` which falls through. The body is `LDX $00`, then `$1D0B,Y` adds **8** and keeps **`$01FF`**. `$1D0B`–`$1D19` are the eight follower orbit phases that `$AC` fills with **`$0180`**. The wave sample is `wave[phase]`. Rise is that sample doubled. When rise is below **`$28`**, rise becomes `((`$28` - rise) >> 1) + `$28``. Fine Z of argument **0** becomes `rise + $0174` at `$0EF4`. Fine X becomes `wave[(phase + $80) & $01FF] + $0648` at `$0E44`. Fine Y at `$0E9C` is not written. Script **85** sets action **5**, sprite mode **`$8001`**, and count **`$BE`**, then pushes its object slot and calls `$31`, waits one frame, decrements the count, and reads `$1D25`. Scripts **90**, **95**, **99**, **102**, **105**, **106**, and **112** call `$32` and `$35`–`$3A` the same way with their own sprite modes and counts. When the count ends and `$1D25` is still nonzero, the follower calls helper **628**. `$80:8D4E` is native `$D8`: two argument words, return **2**. `$82:D604` maps id `$D8` to `$8D4E`. `$82:D895` stores **2**. `$82:D7BA` stores **2**. The routine is `STZ $04`, then the same point index as `$80:D0D5`: argument **1** times **6**, plus **1**, into the points list at `$F3`. Each coarse word is shifted left by **2** into `$B4` / `$B7` / `$BA`. `$JSR $8D95` sets velocity of argument **0** toward that fine point. `$04` starts at **0**, so `$8D95` does not take the extra move half-shift. After `$8D95`, height velocity `$0DEC,Y` adds `$B1`, half the step count. `$00` still holds the step count, which is the native result. Script **414** stores **`$FFED`** at script-word offset **`$12`**. Helper **628** reads that word with native `$57`; a nonzero value calls `$D8` with the follower slot and the point index the follower passed. Script **85** passes **0**; scripts **90**, **95**, **99**, **102**, **105**, **106**, and **112** pass **1**–**7**. **628** then waits timer for the returned step count. `$80:D228` is native `$09`: one argument word, no return. `$82:D604` maps id `$09` to `$D228`. `$82:D895` stores **1**. `$82:D7BA` stores **0**. The routine copies argument **0** to X, stores `argument & $00FE` as the origin slot at `$1D23`, and writes that origin’s fine XYZ from `$0E44` / `$0E9C` / `$0EF4` to `$1D27` / `$1D29` / `$1D2B`. The loop runs Y from **0** to **`$16`** step **2**. Kind is **`$00DF`** when `argument & 1` is set, otherwise **`$004D`**. Spawn coarse XYZ is **`$00A0`**, **`$017C`**, **`$0040`**. Script is `$80:D2A5,Y` while Y is below **8**, otherwise `$80:D2A5+8`. `$80:D2A5` lists scripts **647**, **643**, **634**, **627**, and **621**. `$80:A7C2` creates each member; the returned slot low byte is stored at `$1D0B,Y`. Then `$1D27` / `$1D29` / `$1D2B` are copied to `$1D33` / `$1D35` / `$1D37`, and `$1D4F`, `$1D51`, and `$1D65` are cleared. Object slots are even bytes `$00`–`$56`. C# slots are list indices, so a live-object argument is the origin. Script **496** stores actor **283**’s slot and calls helper **11** with local byte **3** equal to **0**, so `$09` receives that slot. Helper **11** ORs **1** onto the slot when local byte **3** bit **`$40`** is set. `$80:D2AF` is native `$A9`: four argument words, no return. `$82:D604` maps id `$A9` to `$D2AF`. `$82:D895` stores **4**. `$82:D7BA` stores **0**. The routine reads argument **0** from `$00` and argument **1** from `$02`. Arguments **2** and **3** are unused. `$00` equal to **1** takes the aim path; **0** or any other value takes the step path. Aim uses the same point index as `$80:D0D5`: argument **1** times **6**, plus **1**, into the points list at `$F3`. Each coarse word is shifted left by **2** and stored at `$1D33` / `$1D35` / `$1D37`, then the routine returns. Step compares `$1D27` with `$1D33` and `$1D29` with `$1D35`. Unsigned less adds **2**; otherwise it subtracts **2**. `$1D2B` is not stepped, and `$1D37` is not read. `$1D4F` adds **`$000A`** and keeps **`$01FF`**, then copies to `$1D53`. `$1D51` adds **`$FFF8`** and keeps **`$01FF`**, then copies to `$1D55`. `$1D27` / `$1D29` / `$1D2B` copy to `$1D3F` / `$1D41` / `$1D43`. Y runs **0** to **`$18`** step **2**. `$1D0B,Y` is the object slot: twelve members, then the origin at `$1D23`. Each placement writes fine X from `$1D3F`, subtracts **`$18`** from `$1D41` and writes that fine Y, and writes fine Z as `wave[$1D53] + wave[$1D55] + $E8`. The sample add has no `CLC`, so the first object of a step also adds the carry left by `$1D51 + $FFF8`. After the first object, `$1D55 + $1E` leaves carry clear. After each object, `$1D53` adds **`$0FFE`** and `$1D55` adds **`$001E`**, both kept to **`$01FF`**. `$1D43` is unused. Helper **11** pushes **0**, **0**, **0**, then **1** on the first loop, so argument **0** is **1** and argument **1** is **0**. After the one-frame wait it pushes four zeros and steps. When local word **5** reaches **`$0320`**, it pushes **0**, **0**, **1**, **1**, so argument **1** is **1**. Location **153** header **167** point **0** is coarse `(436, 592, 64)`; point **1** is `(440, 708, 64)`. `$80:D975` is native `$55`: one argument word, no return. `$82:D604` maps id `$55` to `$D975`. `$82:D895` stores **1**. `$82:D7BA` stores **0**. The routine is `LDA $00` / `EOR #$FFFF` / `INC A` / `JSL $81:B068`. `$81:B068` stores that signed step at `$01E2`. `$01E4` is the step's absolute value plus **8**. Script **393** pushes **4** and calls `$55`. Opcode `$36` stores a script word at `$7E:0000` plus the bytecode address, so a script write of `$1FF4` is that WRAM word. `$80:961C` zeros `$1FF4` and `$1FF6`. `$80:9670` returns from the location loop when `$1FF4` is nonzero; `$80:966A` returns when `$1FF6` is nonzero. `$80:CFE6` is native `$D9`: no argument words, no return. `$82:D604` maps id `$D9` to `$CFE6`. `$82:D895` stores **0**. `$82:D7BA` stores **0**. The routine is `LDA #$FFFF` / `STA $1FF4` / `RTS`. `$80:D968` is native `$11`: no argument words, no return. `$82:D604` maps id `$11` to `$D968`. `$82:D895` stores **0**. `$82:D7BA` stores **0**. The routine is `LDA #$FFFF` / `STA $1FF6` / `RTS`. Script **66** calls `$11` after its last notice wait. Script **393** stores `$FFFF` at `$1FF4` after native `$55`. `$80:881C` writes **`$000B`** to `$1D81` when Y equals player slot `$0CDE`. `$80:DE48` zeros `$1D81` (at `$80:DE54`). `$80:DE5E` decrements a nonzero `$1D81` and shakes player velocity. `$80:BAA5` returns immediately when `$1D81` is nonzero. Script **415** loads `$1D81` and calls native `$1E` when that word is nonzero. `$80:D1A5` is native `$29`: one argument word, return **2**. `$82:D604` maps id `$29` to `$D1A5`. `$82:D895` stores **1**. `$82:D7BA` stores **2**. The routine is `JSR $D1AB` / `STY $00`. `$80:D1AB` is `LDX $00` / `LDY $0CDE`, then the same 8-way facing as `$80:D19A`. Script **572** pushes its object slot and calls `$29`. `$80:8B16` is native `$34`: two argument words, no return. `$82:D604` maps id `$34` to `$8B16`. `$82:D895` stores **2**. `$82:D7BA` stores **0**. The routine loads `$1F7C`, shifts it left twice, and uses that as X. Y is argument **0**. It stores `$1526,Y` at `$7E:3C2E,X`, then the low byte of argument **1** at `$7E:3C30,X`. A negative `$01F6` loads player slot `$0CDE`; otherwise X is pointer hit `$01FA`. Argument **1** is then stored at `$7E:43D4,X`. Script **124** writes **0** to `$1F7C`, pushes **`$23`** and its object slot, and calls `$34`. `$80:8B9F` is native `$23`: four argument words, no return. `$82:D604` maps id `$23` to `$8B9F`. `$82:D895` stores **4**. `$82:D7BA` stores **0**. The routine loads `$1F7C`, shifts it left twice, and uses that as X. Y is argument **0**. It stores `$1526,Y` at `$7E:3C31,X`, then the low bytes of arguments **1**, **2**, and **3** at `$7E:3C33,X`, `$7E:3C34,X`, and `$7E:3C35,X`. Script **770** writes **0** to `$1F7C`, pushes **0**, **0**, **0**, and its object slot, and calls `$23`. `$80:8C08` is native `$85`: one argument word, return **2**. `$82:D604` maps id `$85` to `$8C08`. `$82:D895` stores **1**. `$82:D7BA` stores **2**. The routine is `LDY $00` / `LDA $1474,Y` / `BIT #$0004`. A clear on-screen bit stores `$FFFF` at `$00` and returns. Otherwise `$1D87` nonzero starts Y at **0**; a zero lock starts Y at group tail `$7E:2DE6`. Best distance `$A5` and best slot `$A8` start at `$FFFF`. The loop loads party slot `$1FC4,Y`, sums `|dx| + |dy| + |dz|` from fine `$0E44` / `$0E9C` / `$0EF4` against the caller, and keeps a strictly closer candidate whose flags lack `$1000` and whose `$81:A25F` line from the caller is clear. Y then steps down by **2** while it stays non-negative. The result is `$A8`. Script **260** pushes its object slot and calls `$85` after a two-frame wait. `$80:E218` is native `$2A`: no argument words, no return. `$82:D604` maps id `$2A` to `$E218`. `$82:D895` stores **0**. `$82:D7BA` stores **0**. The routine is `LDA #$FFFF` / `STA $1DA5` / `RTS`. Frames `$1DA3` stay unchanged. Script **689** calls `$2A` after `$45`. `$80:E21F` is native `$C8`: no argument words, no return. `$82:D604` maps id `$C8` to `$E21F`. `$82:D895` stores **0**. `$82:D7BA` stores **0**. The routine is `LDA #$0DD4` / `STA $1DA3` / `LDA #$001D` / `STA $1DA5` / `RTS`. Script **158** calls `$C8` after the Street Doc examination notices. `$80:D166` is native `$8F`: one argument word, return **2**. `$82:D604` maps id `$8F` to `$D166`. `$82:D895` stores **1**. `$82:D7BA` stores **2**. The routine walks `$7E:3CA3` until `$FF`. A miss stores **0**. A match copies later bytes down over the found byte, including `$FF`, and stores `$FFFF`. Script **757** calls `$8F` with **`$17`**, **`$1F`**, **`$1D`**, **`$3B`**, **`$13`**, and **`$3D`**. `$80:D96F` is native `$B3`: one argument word, return **2**. `$82:D604` maps id `$B3` to `$D96F`. `$82:D895` stores **1**. `$82:D7BA` stores **2**. The routine is `LDA $00` / `ASL A` / `ROR $00`. Script **415** calls `$B3` on the `$47`, `$46`, and `$44` results. `$80:CB6F` is native `$60`: two argument words, no return. `$82:D604` maps id `$60` to `$CB6F`. `$82:D895` stores **2**. `$82:D7BA` stores **0**. The routine is `LDX $00` / `LDA.L $8DB032,X`. A zero address returns. Otherwise it writes the low byte of argument **1** at `$02` to `$7E:0001,X`. Script **196** pushes **0** and **`$3F0`**, so argument **0** is **`$3F0`** (actor **144**) and argument **1** is **0**. An unhandled native id is a fault, not a **0** result.

Location points are three coarse words. `$80:D0D5` writes fine XYZ as those words `<< 2`. `$80:A44C` stores the points list, including its count byte, at `$F3`.

New-game object-pool records used by the morgue start with flags **0**. Script **632** therefore takes bytecode `$01CE`, sets actor **290** record bit **7**, and later sets its own bit **0**. Script **822** waits for bit **7**, then sets its own bit **0**. After that first-visit opening both scripts wait timer. Talk and flee sit on the flags-bit-**0** paths that run when the location scripts start again: **822** reads `$7E:3C17` immediately; **632** first waits until native `$0A` distance is at most **80**. Clear alternate portrait flees; set alternate portrait waits Talk. **822** opens dialog **78**; **632** opens **79**, **80**, or **77**. Script **403** (`$9B:F492`) toggles `$7E:3C17` on Use.

Asset layout: [extracted-assets.md](extracted-assets.md). Observable rules: `docs/behavior.md`.
