# Playthrough

Plays the whole game from a new game to the credits by pressing pad buttons, with no window and no sound. Use it to check that a change did not break the story.

```
dotnet run -c Release --project tests/Shadowrun.Playthrough
```

A run takes about a minute. The last line says how it ended:

```
Played to the end, back at the start menu: 2275 of 2275 commands, 1451950 frames, 2206 rooms, 6 retries, 57 s
```

| Exit code | Meaning |
| --- | --- |
| 0 | The game reached the credits and went back to the start menu. |
| 1 | It did not get there: a command stalled for good, or the story stopped before the end. |
| 2 | An option was wrong. |

| Option | Meaning |
| --- | --- |
| `--seed N` | Other luck. The default is 1. The same seed plays the same game every time, as long as the code and the story stay the same. |
| `--until LINE` | Stop after this line of the story. The exit code is then 1. |
| `--story FILE` | Play another story file. |
| `--verbose` | Print every command, room, and message. |

## What it checks

It runs the real `GameSession` with the Host's button rules, and it loads rooms the way the Host does. It does not draw or play sound, so it does not check the picture or the audio. It is not part of `dotnet test`.

## Retries

The game has luck in it, so Jake sometimes dies or a runner is in the way. That is a stall. The tool keeps a copy of the game after each of the last 100 commands. After a stall it goes back some commands, changes the luck, and plays on from there. So a finished run shows that the story can be played, but not in one unbroken try.

A few stalls in a run are normal. To judge a run that stalls for good:

- Run it with two or three other seeds. If they finish, it was probably bad luck. Seeds differ, and any change to the game's timing changes the luck of every seed.
- If they all stall at the same line, something is probably broken there. The tool prints its last 25 messages, and `--verbose` prints all of them.

## The story

[story.txt](story.txt) has one command per line. Empty lines and lines that start with `#` are left out.

An object is named by part of its name (`Ghoul`) or by its actor number (`47`). The nearest one is used; `Ghoul#1` is the second nearest. Coordinates are in units of 4 world pixels. A room is a location number, and a trigger is named by its script number.

| Command | What Jake does |
| --- | --- |
| `new` | Starts a new game. |
| `resume 1` | Loads save slot 1. |
| `wait 60` | Waits that many frames. |
| `settle 30` | Waits for the scene to end, and reads messages away. |
| `hold Down+Right,70` | Holds these buttons for that many frames. |
| `exit 31` | Walks out through the exit to room 31. Opens doors on the way. |
| `trigger 923` | Walks onto the trigger. |
| `avoid 622,815` | Keeps off these triggers from now on. `avoid default` goes back to the usual one. |
| `goto 600,458,10` | Walks to a place, to within the third number. |
| `near 47` | Walks close to an object. |
| `board 344,440,400` | Steps onto trigger 344 again and again, waiting at 440,400, until it takes him along. |
| `stay on`, `stay off` | Fights without walking, or as usual. |
| `do Bed,Use` | Picks an action for an object. |
| `get`, `open`, `buy`, `look` | Short for `do` with Pickup, Open, Buy, or Examine. |
| `talk Decker,HitMen,Talk` | Talks to someone and asks about these keywords. |
| `ask HitMen` | Asks about more keywords in the same talk. |
| `bye` | Ends the talk. |
| `pick Yes` | Picks a row of the open menu. |
| `use Door Key,1` | Uses an item, on an object if one is given. |
| `read Password` | Examines an item. |
| `give Tickets,Heavy Bouncer` | Gives an item to someone. |
| `weapon`, `armor`, `spell` | Takes up a weapon, puts on armor, or readies a spell. |
| `cast Heal,me` | Casts a spell on an object, or on Jake. |
| `sleep 1,Attribute/Body/2` | Uses a bed: raises Body twice with karma, then saves in slot 1. Slot 0 does not save. |
| `fight`, `fight Ghoul` | Fights until nobody is left. With a name, it stalls if one is still up. |
| `fight! Dude\|Mage` | Fights for a while. Enemies may be left over. |
| `clear` | `fight`, then `loot`. |
| `hunt Ghoul,14` | Walks up to each one in turn and fights it. Falls back at 14 health. |
| `loot` | Searches the bodies. |
| `farm 50,700,13,Attribute/Body` | Fights in room 50 until he has 700 nuyen. Falls back at 13 health, and then sleeps and spends karma. |
| `coffins` | Opens every coffin in the room and fights what climbs out. |
| `drake 515,442,60,388` | Fights Drake from 515,442. Below 60 health he heals at height 388. |
| `bail 25` | Falls back from fights at 25 health. |
| `healat 45,7` | Casts Heal in fights below 45 health, if he has 7 magic points. |
| `matrix 30` | Plays the open Matrix system. Jacks out at 30 health. |
| `try ...` | Runs a command that may stall. |

To change the story, edit the file and run with `--until` a little past the change.

## The code

| File | What it holds |
| --- | --- |
| `StoryRun.cs` | Reads the story, keeps the copies, and retries. |
| `PlayedGame.cs` | The game without a window. |
| `ObjectSnapshot.cs` | Copies the state of a running game. |
| `Player*.cs` | Plays the commands: walking, windows, and fighting. |
| `MatrixPlayer.cs` | Plays the Matrix. |
