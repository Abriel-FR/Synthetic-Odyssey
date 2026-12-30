# Synthetic-Odyssey
A living universe on your desktop.  Odyssey Protocol is a sci-fi idle desktop experience where small autonomous lifeforms inhabit your computer screen. They explore, interact, evolve and live their own lives while you work, play or simply go about your day. Your desktop is their universe. Their journey never stops.


## Try it

Needs Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/SyntheticOdyssey.App -c Release
```

Drag the pet to move it. Right-click it to quit.

## Code

- `src/SyntheticOdyssey.Core`: movement rules, with no display code.
- `src/SyntheticOdyssey.App`: transparent window, window detection and drawing. The look is only in `PetSkin.cs`.
- `tests/SyntheticOdyssey.Core.Tests`: run with `dotnet test`.
- `tools/measure.ps1`: RAM, CPU and GPU use.
