# Synthetic-Odyssey
A living universe on your desktop.  Synthetic Odyssey is a sci-fi idle desktop experience where small autonomous lifeforms inhabit your computer screen. They explore, interact, evolve and live their own lives while you work, play or simply go about your day. Your desktop is their universe. Their journey never stops.


## Install

Download `SyntheticOdyssey.exe` from the [releases](https://github.com/Abriel-FR/Synthetic-Odyssey/releases) and keep it in a folder of its own. It needs 64-bit Windows and the [.NET Desktop Runtime 10 (x64)](https://dotnet.microsoft.com/download/dotnet/10.0): Windows offers to download it when it is missing. To update, quit the pet and replace the file: the save is elsewhere and stays.

## Run it from the code

Needs Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/SyntheticOdyssey.App -c Release
```

The first launch asks for the name of your pet and a few settings. Then:

- Drag the pet to move it. Click it to please it and see its page, even during a fight: level, stats, equipment, bag and menu. Click it again to hide the page. Drag the page where you like: it opens there from then on.
- A glitch attacks 40 to 60 seconds after the last fight. Click it to help: one click is worth one blow of the pet.
- It jumps on low windows, and climbs higher ones by the edge. On a window, only flying glitches attack.
- When the pet loses, it switches off for 2 to 3 minutes and loses nothing. Click it to start it again sooner.
- Every glitch beaten gives experience. Each level raises the five stats, and glitches grow with the pet.
- After every 2 or 3 fights won, it searches the remains: scrap, and often a piece of equipment. It puts on what is stronger by itself.
- In its bag, equip a piece yourself to keep it on: it gets locked. Upgrade a piece up to +5 with scrap, or recycle it. When the 20 places are taken, the pet recycles the weakest piece, never a locked or a legendary one.
- Salvage gear drops from the start, military gear from level 10 and prototype gear from level 20. Five pieces of the same set give a small bonus.
- While it is closed, paused or the computer is off, it still earns a little, for 8 hours at most.
- Right-click it, or click its icon next to the clock, to open its page or its menu, pause it or quit. Windows may keep that icon behind the `^` arrow.
- It hides by itself while a game, a video or a presentation is full screen.

To see fights without waiting, quit your pet, then add options: `--fight` for one fight after another, `--lose` to see a defeat, `--loot` for a piece of equipment after each fight, and `--scrapyard`, `--alley` or `--laboratory` for the props of a place, which then come back after a few seconds, and `--stairs`, `--wave`, `--chest`, `--thief`, `--boss` or `--duel` for one event again and again. `--merchant` brings the merchant back after each visit and gives 5,000 credits, `--uniques` puts the five unique weapons in the bag, and `--abilities` gives the six abilities at their last rank. What the pet earns with them is not saved.

```powershell
dotnet run --project src/SyntheticOdyssey.App -c Release -- --fight
```

The save is `%APPDATA%\SyntheticOdyssey\save.json`. Delete it to see the first launch again. "Reset progress" in the menu starts again from level 1 and keeps the settings; the save from before the last reset stays next to it as `save.before-reset.json`. `save.backup.json`, next to it, is the save before the last one. The game uses it by itself when the save is damaged.

## Release

Each sprint gives one release, numbered `0.<sprint>.0`, once Abriel-FR has tried and approved it. Nothing is published before that: they try the game with `dotnet run`. A fix to a published version raises the last number.

After this approval, in the pull request that closes the sprint, change `<Version>` in `Directory.Build.props` and rewrite `RELEASE_NOTES.md`. Once merged into `main`, GitHub runs the tests, builds the `.exe`, checks that it starts, and publishes the release (`.github/workflows/release.yml`).

To build the same `.exe` by hand: `dotnet publish src/SyntheticOdyssey.App -c Release -o publish`.

## Code

- `src/SyntheticOdyssey.Core`: rules of movement, fights, levels, loot, inventory, props, events, emotes, full screen and save, with no display code. The numbers to adjust are in `CombatTuning.cs`, `Progress.cs`, `Item.cs` and `Loot.cs`.
- `src/SyntheticOdyssey.App`: transparent windows, window detection, settings, icon next to the clock and drawing. `PetAnimator.cs` and `GlitchWindow.cs` choose the picture to show, `SpriteWindow.cs` puts it on the screen.
- `src/SyntheticOdyssey.App/Sprites`: the pictures of the pet and of the six glitches, rendered with Blender and compressed. `SpriteSheet.cs` describes and reads them.
- `src/SyntheticOdyssey.App/Menu`: the pictures of the page of the pet, and its font, [Saira](https://github.com/Omnibus-Type/Saira), under the SIL Open Font License. `GearPanel.cs` draws the page, `Doll.cs` puts the pieces on the pet.
- `tests/SyntheticOdyssey.Core.Tests`: run with `dotnet test`.
- `tools/measure.ps1`: RAM, CPU and GPU use.
