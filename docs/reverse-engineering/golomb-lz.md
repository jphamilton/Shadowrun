# Golomb-LZ packed blocks

USA format for the cartridge unpacker. Confirmed against `rom/Shadowrun (USA).sfc`, bank `$80` assembly, Osteoclave `shadowrun_decomp.py`.

This note is the extraction contract. Runtime C# loads decoded `assets/`, not packed ROM streams. Asset layout: [extracted-assets.md](extracted-assets.md).

## USA entry points

| Routine | Role |
| --- | --- |
| `$80:9DE8` | Bit reader. Refills a 16-bit window, `XBA`, then shifts bits out MSB first. |
| `$80:9E01` | Unpack 128 bytes to WRAM `$7E`. Length is implied; the stream still starts with a leading word the body skips. Occupancy CHR uses this entry. The skipped word is not the output size. |
| `$80:9ECC` / `$80:9ED0` | Length-prefixed unpack to WRAM `$7E`. First word is the output length. |
| `$80:9EEC` / `$80:9EF0` | Same length-prefixed format, destination WRAM `$7F`. |
| `$80:9E1E` | Shared unpack body used by the `$7E` entries. |
| `$80:9FB6` | 256-byte table: bit width of a back-reference source index. Index `n` holds `bit_length(n)` = `floor(log2(n)) + 1` for `n > 0`; index 0 is 0. |

## Block layout

A length-prefixed block:

```
+0  uint16le  decompressed size
+2  uint16le  controlOffset     ; control section starts at block+2+controlOffset
+4  bytes     literal data      ; sequential source for literal commands
    bits      control section   ; commands, MSB first within each byte
```

`controlOffset - 2` is the literal-data length. Oldtown Magic Shop drawing at PC `0x5F163` (`$8B:F163`):

```
0x5F163  8D 00     decompressed size 0x008D (141)
0x5F165  6B 00     controlOffset 0x006B
                   control starts at 0x5F165 + 0x6B = 0x5F1D0
                   packed end 0x5F1E2 (last byte inclusive 0x5F1E1)
                   packed size 0x7F (127)
```

Python decompressor of that block: SHA-256 `05321e8c1d7322b65da8106c23e2114eedbbab4504b67347e61bdca5cd698d7d`.

The bit reader fetches a whole word. An odd control-section length therefore reads one byte past the packed end. That extra byte is not part of the block.

## Control stream

The first command is always a literal. After a literal, a pastcopy always follows if output remains. After a pastcopy, one bit chooses the next command: `0` literal, `1` another pastcopy (`$80:9E36` / `$80:9F1E`: `JSR $9DE8` / `BCS` pastcopy). Decoding stops as soon as the output reaches the declared size.

### Interleaved exponential-Golomb length

Lengths are unsigned interleaved exponential-Golomb, counting from 1 (not bitstring `uie`, which counts from 0):

1. Start with implied leading `1`.
2. While the next bit is `0`, append the following data bit.
3. A `1` stop bit ends the code.

| Bits | Value |
| --- | --- |
| `1` | 1 |
| `00 1` | 2 |
| `01 1` | 3 |
| `00 00 1` | 4 |
| `00 01 1` | 5 |
| `01 00 1` | 6 |
| `01 01 1` | 7 |
| `00 00 00 1` | 8 |

Literal copy length = Golomb value. Pastcopy copy length = Golomb value + 2 (minimum 3). The native pastcopy path does `INC A` then `MVN`, which copies `A+1` bytes, so a Golomb value `n` copies `n+2` bytes.

### Literal

Copy `length` bytes from the literal cursor into the output. The cartridge copies the full token; well-formed streams do not write past the declared size. A defensive decoder may truncate the last token to the remaining output.

### Pastcopy

1. Read an absolute source index with `bitWidth(outputBytesSoFar)` bits. Width is `bit_length(outputBytesSoFar)`: for 1..255 that is the `$80:9FB6` table; for 256 and above the unpacker adds 8 and indexes the table with the high byte (`$80:9E81` / `$80:9F69`).
2. Read Golomb length, add 2.
3. Copy byte by byte from the already-written output. Source and destination may overlap (run fill).

The first command is a literal, so a pastcopy never runs with zero output bytes.

## Compressor

Osteoclave’s encoder is greedy longest-match, minimum match 3, earliest source on a length tie (`>`). The original cartridge is not always greedy, so recompressed bytes are size-matched at best, not byte-identical. The identity check is `decompress(compress(decompress(rom)))`.

The encoder writes a command bit before every token, including the opening literal, then drops that first bit because the decoder assumes the first command is a literal.

Empty input is not a useful cartridge block; Python `compress(b'')` does not round-trip.
