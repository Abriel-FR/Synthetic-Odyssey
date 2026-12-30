# Synthetic-Odyssey
A living universe on your desktop.  Odyssey Protocol is a sci-fi idle desktop experience where small autonomous lifeforms inhabit your computer screen. They explore, interact, evolve and live their own lives while you work, play or simply go about your day. Your desktop is their universe. Their journey never stops.


## Try it

Needs Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/SyntheticOdyssey.App -c Release
```

The first launch asks for the name of your pet and a few settings. Then:

- Drag the pet to move it, click it to please it.
- A glitch attacks every 1 to 3 minutes. Click it to help: one click is worth one blow of the pet.
- When the pet loses, it switches off for 2 to 3 minutes and loses nothing. Click it to start it again sooner.
- Right-click it, or click its icon next to the clock, to pause it, change the settings or quit. Windows may keep that icon behind the `^` arrow.
- It hides by itself while a game, a video or a presentation is full screen.

To see fights without waiting, quit your pet, then add options: `--fight` for one fight after another, `--lose` to see a defeat.

```powershell
dotnet run --project src/SyntheticOdyssey.App -c Release -- --fight
```

The save is `%APPDATA%\SyntheticOdyssey\save.json`. Delete it to see the first launch again.

## Code

- `src/SyntheticOdyssey.Core`: rules of movement, fights, emotes, full screen and save, with no display code.
- `src/SyntheticOdyssey.App`: transparent window, window detection, settings, icon next to the clock and drawing. The look is only in `PetSkin.cs`, `GlitchSkin.cs`, `EmoteBubble.cs` and `pet.ico`.
- `tests/SyntheticOdyssey.Core.Tests`: run with `dotnet test`.
- `tools/measure.ps1`: RAM, CPU and GPU use.
