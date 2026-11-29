# Mirror Run

**One pair of hands, two worlds.** A 2D puzzle platformer for the *Between Two Worlds* game jam.

During a storm, Mina and Eli were pulling in opposite directions when lightning split their reality in two.
Now they live on opposite sides of the same floor, and you control both of them with one set of keys,
but they always move in opposite directions.

## Play
1. Open this folder in **Unity 6.6** (6000.6.6f1).
2. Open `Assets/MirrorRun/Scenes/MirrorRun.unity` and press **Play** (click the Game view so it gets keyboard focus).

| Key | Action |
|---|---|
| ← → / A D | Move (Mina and Eli move opposite ways) |
| Space / W / ↑ | Jump (both jump) |
| R | Restart level |
| Esc | Pause |
| Enter | Skip prologue |
| F2 | Skip level (demo) |

## Project layout
- `Assets/MirrorRun/Scripts/Levels.cs`: all 8 levels as ASCII maps (edit them like a grid)
- `Assets/MirrorRun/Scripts/Story.cs`: every voice line and subtitle
- `Assets/MirrorRun/Resources/Voice/`: voice clips (replace with real recordings, same file names)
- `Assets/MirrorRun/Scripts/Sim.cs`: movement and puzzle rules (feel constants at the top)
- `Assets/MirrorRun/Scripts/Synth.cs`: procedural music and sound effects
- `MIRROR_RUN_DESIGN.md`: design notes, 3-day plan, judge strategy and pitch

## Credits
Original repository: [EndgameToxic1624/Mirror-Run](https://github.com/EndgameToxic1624/Mirror-Run) by @EndgameToxic1624.
This copy is maintained by [@MzN001](https://github.com/MzN001).
