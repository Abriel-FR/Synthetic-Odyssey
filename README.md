# Synthetic Odyssey

**A little robot lives on your Windows desktop. It walks on your taskbar, climbs your windows, fights glitches and gets stronger while you work.**

![The pet walks on the taskbar, climbs onto a window, walks along it, jumps off and lands badly](docs/images/windows.webp)

It plays on its own, and it is never in the way: clicks go through everything except the pet and its world, and it hides by itself when a game, a video or a presentation is full screen. Look at it when you feel like it, give it a hand when it needs one.

**[Download the latest version](https://github.com/Abriel-FR/Synthetic-Odyssey/releases/latest)** · [Install](#install) · [Good to know](#good-to-know) · [Run it from the code](#run-it-from-the-code)

## It fights on its own

Every minute or so, glitches break into your desktop. Your pet draws its weapon, dodges, counters and strikes back. Fights are short, and each win makes it stronger. So do the glitches.

![The pet fights two glitches at once, one on each side](docs/images/fight.webp)

## You can lend a hand

Click a glitch to hit it too. Or grab something lying on the taskbar and throw it: it hurts, and it stuns.

![The mouse picks up an old robot head, then a crate, and throws them at a flying glitch](docs/images/throw.webp)

It can lose a fight, but nothing else: it switches off, then starts again by itself after 2 to 3 minutes. Each click on it saves 15 seconds.

## Things happen

Every 20 to 40 minutes, a silent bubble announces an event. A thief runs away with a bag that is not its own. A chest opens only to a good sense of rhythm. A cache floats out of reach, unless you place your windows like stairs. And now and then, someone comes by with things to sell.

![A glitch thief runs along the taskbar with a bag, until the mouse catches it](docs/images/thief.webp)

Some rifts are better left closed. You lose nothing by ignoring them.

![A rift opens and a giant jellyfish glitch comes out of it. The pet answers with a beam](docs/images/boss.webp)

## Abilities and skills

**Six abilities** change how your pet moves and defends itself. Its level makes them available, from level 5, and cores unlock them, then improve them up to rank 3. You choose the order, and you can take your cores back at any time to spend them on something else. With the Grappling Hook, a high window is no longer out of reach.

![The pet throws a hook at the corner of a high window, and the cable pulls it up](docs/images/ability.webp)

The five others are yours to discover. One of them makes the top of a window look like the boring side.

**Five skills** come with the modules you find. Each module holds one of them, picked at random, and the pet uses it by itself in a fight as soon as it is ready again. The rarer the module, the stronger the skill and the shorter the wait. This one is the Missile Swarm.

![The pet fires a swarm of missiles at a spider glitch](docs/images/skill.webp)

The others can protect, repair, or clear some space.

## Its gear

Click the pet to open its page. It puts on what is stronger by itself, but you have the last word: compare a piece with the one it wears, equip it, and the pet changes at once.

![The page of the pet: a better helmet, then a cannon, are picked in the bag and equipped](docs/images/inventory.webp)

The bag has 20 places. Scrap upgrades a piece up to +5, a lock keeps it safe, and what you no longer want gets recycled. Five pieces of the same set give a small bonus.

## What it brings back

| | Where it comes from | What it is for |
| --- | --- | --- |
| **Scrap** | Searches, events, broken objects, recycled Common and Rare pieces | Upgrading equipment |
| **Cores** | Recycled pieces of higher rarity, the merchant, and sometimes events or a lucky search | Unlocking and improving abilities |
| **Credits** | Glitches, events, pieces sold to the merchant | Buying from the merchant |

**It keeps going without you.** When the pet is closed or paused, or the PC is off, each hour still brings about 60 experience, 8 scrap, 20 credits and a piece of equipment. Up to 8 hours count each time, so a night away is never lost. Cores are the exception: you only get them from the pieces it found, once recycled.

## What will yours become?

It starts in white armor with a simple blade. The rest is for you to find: other armor sets, five types of weapons, and a few unique weapons that do something no other can. Every piece you equip shows on the pet.

![The pet in its first armor, next to three dark outlines of other armor and weapons](docs/images/sets.webp)

## Light on your PC

It is made to stay open all day. Measured on a Ryzen 5 3600:

| | Private RAM | Processor (one core) |
| --- | --- | --- |
| At rest | 16 MB | 1.2% |
| In a fight | 23 MB | 3.4% |

The processor draws everything, so your graphics card stays free.

## Install

1. Download `SyntheticOdyssey.exe` from the [latest release](https://github.com/Abriel-FR/Synthetic-Odyssey/releases/latest) and keep it in a folder of its own.
2. Start it. Windows may show a warning because the program is not signed: choose "More info", then "Run anyway".
3. Name your pet.

**Check your file:** on January 1, 2027, no antivirus out of 69 flagged the `.exe` of version 1.0.0 on [VirusTotal](https://www.virustotal.com/gui/file/b32dff11d9fe31bfac4ac96b0306c3444668635f5af03d97f46f025ec6e59743). To make sure you have that same file, run `Get-FileHash SyntheticOdyssey.exe` in PowerShell, in its folder. The SHA-256 must be:

```text
B32DFF11D9FE31BFAC4AC96B0306C3444668635F5AF03D97F46F025EC6E59743
```

It needs 64-bit Windows and the [.NET Desktop Runtime 10 (x64)](https://dotnet.microsoft.com/download/dotnet/10.0). If it is missing, Windows offers to download it.

To update, quit the pet and replace the file. Your progress is kept elsewhere and stays.

## Good to know

- **Move it:** drag the pet where you like.
- **See its page:** click it, even during a fight, for its level, stats, equipment, bag and abilities. Click again to hide the page.
- **Menu:** right-click the pet, or click its icon next to the clock, to open the menu, pause it or quit. Windows may keep that icon behind the `^` arrow.
- **Equipment:** it searches the remains after every 2 or 3 wins, and puts on what is stronger by itself. Equip a piece yourself and it gets locked, so it stays on.
- **Full bag:** it recycles its weakest piece, never a locked, legendary or unique one.
- **Save:** `%APPDATA%\SyntheticOdyssey\save.json`. "Reset progress" in the menu starts again from level 1 and keeps the settings. The save from before stays next to it as `save.before-reset.json`. `save.backup.json` is the save before the last one, and the game uses it by itself when the save is damaged.

**Something broken, or an idea?** [Open an issue](https://github.com/Abriel-FR/Synthetic-Odyssey/issues/new/choose). For a security problem, [report it in private](SECURITY.md).

The animations on this page come from the rules and the pictures of the game, played on a staged desktop.

---

## Run it from the code

Needs Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/SyntheticOdyssey.App -c Release
```

To see fights without waiting, quit your pet, then add options: `--fight` for one fight after another, `--lose` to see a defeat, `--loot` for a piece of equipment after each fight, and `--scrapyard`, `--alley` or `--laboratory` for the props of a place, which then come back after a few seconds, and `--stairs`, `--wave`, `--chest`, `--thief`, `--boss` or `--duel` for one event again and again. `--merchant` brings the merchant back after each visit and gives 5,000 credits, `--uniques` puts the five unique weapons in the bag, and `--abilities` gives the six abilities at their last rank. What the pet earns with them is not saved.

```powershell
dotnet run --project src/SyntheticOdyssey.App -c Release -- --fight
```

Delete the [save](#good-to-know) to see the first launch again.

## Release

Each sprint gives one release, numbered `0.<sprint>.0`, once Abriel-FR has tried and approved it. Nothing is published before that: they try the game with `dotnet run`. A fix to a published version raises the last number.

After this approval, in the pull request that closes the sprint, change `<Version>` in `Directory.Build.props` and rewrite `RELEASE_NOTES.md`. Once merged into `main`, GitHub runs the tests, builds the `.exe`, checks that it starts, and publishes the release (`.github/workflows/release.yml`).

Then scan the published `.exe` on VirusTotal, and put its link, result, date and SHA-256 in [Install](#install) and in the notes of the release. They are only true for one file.

To build the same `.exe` by hand: `dotnet publish src/SyntheticOdyssey.App -c Release -o publish`.

## Code

- `src/SyntheticOdyssey.Core`: rules of movement, fights, levels, loot, inventory, props, events, emotes, full screen and save, with no display code. The numbers to adjust are in `CombatTuning.cs`, `Progress.cs`, `Item.cs` and `Loot.cs`.
- `src/SyntheticOdyssey.App`: transparent windows, window detection, settings, icon next to the clock and drawing. `PetAnimator.cs` and `GlitchWindow.cs` choose the picture to show, `SpriteWindow.cs` puts it on the screen.
- `src/SyntheticOdyssey.App/Sprites`: the pictures of the pet and of the six glitches, rendered with Blender and compressed. `SpriteSheet.cs` describes and reads them.
- `src/SyntheticOdyssey.App/Menu`: the pictures of the page of the pet, and its font, [Saira](https://github.com/Omnibus-Type/Saira), under the SIL Open Font License. `GearPanel.cs` draws the page, `Doll.cs` puts the pieces on the pet.
- `tests/SyntheticOdyssey.Core.Tests`: run with `dotnet test`.
- `tools/measure.ps1`: RAM, CPU and GPU use.

## License

You can play, share and change Synthetic Odyssey, as long as it is not for a commercial purpose and you credit Abriel-FR.

- **Code:** [PolyForm Noncommercial 1.0.0](LICENSE.md).
- **Pictures:** [CC BY-NC 4.0](LICENSE-IMAGES.txt).
- **Saira font:** [SIL Open Font License](src/SyntheticOdyssey.App/Menu/Saira-OFL.txt).

## Still in development

Synthetic Odyssey is playable from start to finish, but it is still growing. Your feedback is very welcome: [tell me what you think, or report a problem](https://github.com/Abriel-FR/Synthetic-Odyssey/issues/new/choose).

**Coming next:** a feedback button in the game, a notice when a new version is out, and sounds (off by default). **Later:** new enemies, weapons, armor and events. See the [roadmap](https://github.com/Abriel-FR/Synthetic-Odyssey/blob/main/ROADMAP.md) for the details.
