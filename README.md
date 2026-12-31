# Synthetic-Odyssey
A living universe on your desktop.  Synthetic Odyssey is a sci-fi idle desktop experience where small autonomous lifeforms inhabit your computer screen. They explore, interact, evolve and live their own lives while you work, play or simply go about your day. Your desktop is their universe. Their journey never stops.


## Try it

Needs Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/SyntheticOdyssey.App -c Release
```

The first launch asks for the name of your pet and a few settings. Then:

- Drag the pet to move it. Click it to please it and see its level and stats, click again to hide them. Drag the stats where you like: they open there from then on.
- A glitch attacks 40 to 60 seconds after the last fight. Click it to help: one click is worth one blow of the pet.
- It jumps on low windows, and climbs higher ones by the edge. On a window, only flying glitches attack.
- When the pet loses, it switches off for 2 to 3 minutes and loses nothing. Click it to start it again sooner.
- Every glitch beaten gives experience. Each level raises the five stats, and glitches grow with the pet.
- While it is closed, paused or the computer is off, it still earns a little, for 8 hours at most.
- Right-click it, or click its icon next to the clock, to see its stats, pause it, change the settings or quit. Windows may keep that icon behind the `^` arrow.
- It hides by itself while a game, a video or a presentation is full screen.

To see fights without waiting, quit your pet, then add options: `--fight` for one fight after another, `--lose` to see a defeat. What the pet earns with them is not saved.

```powershell
dotnet run --project src/SyntheticOdyssey.App -c Release -- --fight
```

The save is `%APPDATA%\SyntheticOdyssey\save.json`. Delete it to see the first launch again: the pet starts from level 1. `save.backup.json`, next to it, is the save before the last one. The game uses it by itself when the save is damaged.

## Code

- `src/SyntheticOdyssey.Core`: rules of movement, fights, levels, emotes, full screen and save, with no display code. The numbers to adjust are in `CombatTuning.cs` and `Progress.cs`.
- `src/SyntheticOdyssey.App`: transparent windows, window detection, settings, icon next to the clock and drawing. `PetAnimator.cs` and `GlitchWindow.cs` choose the picture to show, `SpriteWindow.cs` puts it on the screen.
- `src/SyntheticOdyssey.App/Sprites`: the pictures of the pet and of the six glitches, rendered with Blender and compressed. `SpriteSheet.cs` describes and reads them.
- `tests/SyntheticOdyssey.Core.Tests`: run with `dotnet test`.
- `tools/measure.ps1`: RAM, CPU and GPU use.
