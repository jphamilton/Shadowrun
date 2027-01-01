# Missable assets

USA pointer-table leaves that a short CDL playthrough does not have to read. Confirmed against `rom/Shadowrun (USA).sfc` and the named bank `$80` / `$81` tables. Do not recapture the whole game for 100% CDL coverage. Runtime C# loads decoded `assets/`.

Locked rule: leftover ROM is classified from pointer tables. Unread CDL bytes, unused table leaves, BRR/music already extracted with the sound sets, and padding are not a reason to replay every room.

## Tables already walked in full

These tables were extracted by index, not by which rooms a playthrough visited:

| Table | USA | Count | Asset |
| --- | --- | --- | --- |
| Drawings | `$8B:FA53` | 165 | `assets/drawings/drawings.json` |
| Locations | `$8D:92AF` | 498 | `assets/locations/locations.json` |
| Occupancy CHR | `$8D:A431` | 1536 | `assets/graphics/occupancy-tiles.bin` |
| Object types | `$8A:C36A` | 548 | `assets/graphics/object-types.json` |
| Object graphics | `$96:C45E` | 658 | `assets/graphics/object-graphics.json` |
| Actors | `$8D:B031` | 1191 | `assets/world/actors.json` |
| Kinds | `$8C:EFB0` | 275 | `assets/world/kinds.json` |
| Action lists | `$8C:ED8A` | 275 | `assets/world/actions.json` |
| Pictures named by frames | `$9B` / `$9C` | 2329 | `assets/graphics/actor-pictures.json` |
| Scripts | `$82:DD18` | 936 | `assets/scripts/scripts.json` |
| Dialogs | `$80:947A` | 139 | `assets/conversations/dialogs.json` |
| In-game cutscenes | `$81:F44E` | 6 | `assets/cutscenes/` |
| Matrix systems | `$89:E1CF` | 16 | `assets/matrix/matrix.json` |
| Sound sets | `$8B:FFFA` | 0 and 3 | `assets/audio/` |

Location headers name every drawing index **0**–**164**. Object types name **657** of **658** graphics; graphic **657** stays in the table dump. Kind **274** has no action records.

## Leaves this step extracts

A morgue-to-shop CDL capture can miss the frontend, palette cycles, and Matrix streams that the current Matrix catalog did not store:

| Leaf | USA | Asset |
| --- | --- | --- |
| Boot, title, prologue, intro, start menu lists and streams | [frontend.md](frontend.md) | `assets/frontend/` |
| Prologue text, credits, menu labels, character maps | [frontend.md](frontend.md) | `assets/frontend/frontend.json` |
| Palette cycles | `$8B:FDE5` | `assets/graphics/palette-cycles.json` |
| Matrix character map | `$86:FC24` | `assets/matrix/` |
| Matrix far background | `$89:EC9C` | `assets/matrix/` |
| Matrix system map **16** | `$89:EBCC` | `assets/matrix/` |
| Matrix scene list and CHR | `$81:CD6F` | `assets/matrix/` |

## Left classified, not dumped as play assets

- Unused OBJ halves that no extracted picture names
- SPC700 driver bytes at `$97:8000` (the port plays extracted song records)
- ROM header, vectors, and code banks
- Repeated padding and bank-end fill
- Unidentified short ranges with no owning reader

Those leftovers stay outside `assets/`. The game plays without them.
