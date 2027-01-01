# Save round-trip

USA SRAM serialize and bed save. Slot layout and checksum: [sram-and-player-state.md](sram-and-player-state.md). Observable rules: `docs/behavior.md`.

## Blob

A slot is `$0F04` bytes. Bytes `$0002`–`$0F03` are the `$0F02` payload copied from WRAM `$7E:2DE2`. The checksum word sits at the slot base. `$81:B139` writes the payload, then the checksum. `$81:B154` copies the slot back. Load does not recompute the checksum. `$81:B167` compares the stored word with `$81:B0E8`.

The payload holds location, progress, hired-group words, the `$0DBB` object pool, 32 script words, Jake’s 18-byte record, nuyen, karma, selected spell, portrait/cyber flags, the phone-number list, 13 equipment rows, 13 magic-point bytes, and the keyword list.

Cortex bomb hours and frames stay outside the slot. Options stay at `$70:1FFC`.

## Bed

Bed actors call script **759**, which waits Use `$100`, stores script word **6**, and calls native `$56` (`$80:CC67`) with location **347**. `$80:CC67` writes `$7E:2DE2` and requests scene `$7FFF`. Location **120** actor **927** passes return location **344**. Location **347** actor **1061** runs script **468**, which writes word **6** back to `$7E:2DE2`, waits **200** frames, then calls native `$3C` (`$80:CE3D`).

`$80:CE3D` opens the sleep menu. Pointers `$80:CE93` are Exit, Save game, Use karma.

Save game calls `$80:CDA6`. If Cortex bomb hours are non-negative, the cartridge prints `You cannot save the game with the Cortex bomb active!` and does not write SRAM. Otherwise it opens Exit / Save game 1 / Save game 2 (`$80:CE35`). Exit saves nothing. The others write that slot. The sleep menu then opens again (`$80:CE88`).

Use karma opens the karma spend screen `$80:EE21`. Exit or Select on that screen returns to the sleep menu.

A successful save keeps the current location, party, pool, nuyen, keywords, and script words. Loading that blob restores those fields and enters the saved location at that location’s entrance.
