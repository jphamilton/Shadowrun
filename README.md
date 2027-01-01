# Shadowrun SNES in C#

An unofficial C# / MonoGame rewrite of *Shadowrun* for the Super Nintendo (1993, USA version). It plays from a new game to the credits.

It is not an emulator. The game rules were worked out from the original cartridge and written again as ordinary C# code.

**No ROM or extracted game files are included.** You need your own copy of the USA cartridge image. The art, music, text, and maps are read from it once, on your computer.

| | |
| --- | --- |
| ![Jake in a bar with customers at the tables](screenshots/club.png) | ![A conversation with the Dog spirit](screenshots/talk.png) |
| ![Jake shooting at a ghoul in a graveyard](screenshots/fight.png) | ![Combat inside the Matrix](screenshots/matrix.png) |

*Screenshots show this version running with content from the user's own ROM. The game art belongs to its respective owners.*

## Play

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later.

1. Put your ROM in the `rom` folder as `Shadowrun (USA).sfc`. [rom/README.md](rom/README.md) has the size and checksum of the right version.
2. Extract the game content. This takes a few seconds and creates the `assets` folder:

   ```
   dotnet run --project src/Shadowrun.Assets
   ```

3. Start the game:

   ```
   dotnet run --project src/Shadowrun.Host
   ```

After step 2 the game no longer reads the ROM. It writes saved games to `saves/`.

## Controls

| SNES | Keyboard |
| --- | --- |
| D-pad | Arrow keys |
| A | S |
| B | A |
| X | X |
| Y | Z |
| L | Q |
| R | W |
| Start | D |
| Select | E |

F11 or Alt+Enter switches full screen on and off. P pauses the game. Escape cancels a menu, and otherwise quits. Q, W, E, and D held together reset the game.

## Code

| Path | Contents |
| --- | --- |
| `src/Shadowrun.Core` | The game rules, with no graphics or sound |
| `src/Shadowrun.Assets` | Extracts the content from the ROM and loads it |
| `src/Shadowrun.Host` | The window, drawing, keyboard, and sound |
| `tests/Shadowrun.Tests` | Tests of the game rules |
| `tests/Shadowrun.Playthrough` | Plays the whole game by itself, to check that it can be finished |
| [docs/behavior.md](docs/behavior.md) | How the original game behaves, rule by rule |
| [docs/reverse-engineering](docs/reverse-engineering) | The cartridge's data formats |

The tests need the extracted content too:

```
dotnet test tests/Shadowrun.Tests
dotnet run -c Release --project tests/Shadowrun.Playthrough
```

## License and legal

The code and documentation in this repository are under the [MIT License](LICENSE). It does not cover the original game, the game art in the screenshots, or anything extracted from the ROM.

This is a fan project. It is not affiliated with or endorsed by the owners of *Shadowrun*. *Shadowrun* and the original game belong to their respective owners. Do not ask for the ROM or for extracted content here.
