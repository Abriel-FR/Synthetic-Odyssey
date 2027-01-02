# Roadmap

One sprint = one version that Abriel-FR can run and try. Their feedback shapes what comes next.

**Where we are:** design done, sprints 1 to 11 finished and approved by Abriel-FR. Version 1.0.0 is out, with sprints 10 and 11. The [backlog](#backlog) sorts the next changes into versions 1.1.0, 1.2.0 and 1.3.0. None has started yet.

## Overview

| Sprint | At the end, you can… | Status |
| --- | --- | --- |
| 0. Design | read all the rules of the game | ✅ Done |
| 1. It walks | see the pet walk on your taskbar and your windows | ✅ Done |
| 2. It settles in | let it run all day without it getting in the way | ✅ Done |
| 3. First fight | see it beat a glitch and help it with a click | ✅ Done |
| 4. It grows | find it stronger every day | ✅ Done |
| 5. Art direction | discover the real look of the game: pet, enemies, gear and menu | ✅ Done |
| 6. Loot | equip it and see its armor change | ✅ Done |
| 7. Variety | see several fighting styles, weapons and sets | ✅ Done |
| 8. Props | grab an object and throw it at an enemy | ✅ Done |
| 9. Events | help it reach a place with your windows | ✅ Done |
| 10. Merchant and rarities | buy, sell and hunt for unique items | ✅ Done |
| 11. Movement abilities | spend your cores to teach the pet new moves | ✅ Done |
| Later: Assistant | get your Windows notifications from the pet | Put off |

The game becomes playable in sprint 3, and its starting content is complete in sprint 11.

## Sprint details

Only the current sprint is really detailed. The others are refined when they start.

### Sprint 1: It walks

- [x] Simple version of the pet: stocky shape and visor, no details (the real design comes in sprint 5)
- [x] Animations: rest, walk, fall
- [x] Walks on the taskbar
- [x] Walks on top of windows, without ever going inside them
- [x] Falls without harm when the window disappears
- [x] Clicks go through, except on the pet
- [x] RAM, CPU and GPU measured on Abriel-FR's PC

**Measured result** (Ryzen 5 3600, RTX 3060, 3840 × 1080 screen, `tools/measure.ps1`, 12 seconds per measurement):

| Drawn by | Action | Private RAM | CPU (% of one core) | GPU |
| --- | --- | --- | --- | --- |
| Processor (chosen) | Rest | 21 MB | 0.9% | 0% |
| Processor (chosen) | Walk | 22 MB | 2.9% | 0% |
| Graphics card | Rest | 31 MB | 5.3% | 0.1% |
| Graphics card | Walk | 29 MB | 4.7% | 0.2% |

Counting the libraries shared with Windows, RAM is around 80 MB.

**Decision (2026-12-30):** keep WPF, with drawing done by the processor. The targets (under 100 MB of RAM, under 2% of one core at rest) are met.

Added so that it could be tried: pick the pet up with the mouse and drop it, and right-click then "Quit" to close it.

### Sprint 2: It settles in

- [x] Automatic pause in full screen: the pet hides during a game, a video or a presentation
- [x] It holds on when the window moves slowly (done in sprint 1)
- [x] Visor expressions and emote bubbles
- [x] First launch: name of the pet, screen, sounds (off, and with no effect for now), start with Windows
- [x] Icon next to the clock: pause and settings
- [x] Settings and position are saved

**Measured result** (same PC, `tools/measure.ps1`):

| Action | Private RAM | CPU (% of one core) | GPU |
| --- | --- | --- | --- |
| Rest | 21 MB | 1.0% | 0% |
| Walk | 23 MB | 3 to 4% | 0% |
| Paused | 15 MB | 0% | 0% |

Measured side by side, the versions of sprints 1 and 2 use the same amount while walking (3.5%). After the settings have been opened, RAM goes up to about 31 MB until the next launch.

Not checked yet: several screens, because the PC has only one, and the pause during a real game.

Added: a click on the pet pleases it (a heart), until the stats page of sprint 4.

### Sprint 3: First fight

- [x] First glitch, which appears every 1 to 3 minutes, sometimes in pairs (40 seconds to 1 minute since sprint 4)
- [x] Blade and quick blow, fights of 5 to 15 seconds
- [x] A click on the enemy = one blow of the pet, with an impact effect
- [x] Defeat costs nothing, and the restart is faster with help

**Rules chosen:** without help, the pet wins between 80 and 93% of its fights, in about 8 seconds. After 15 seconds, the glitches leave. After a defeat, each click on the pet saves 15 seconds of the 2 to 3 minutes of waiting, and the bar on its visor shows how far along it is. All these numbers are in `CombatTuning.cs`.

**Measured result** (same PC, `tools/measure.ps1`, 24 seconds, all four at the same time):

| Action | Private RAM | CPU (% of one core) | GPU |
| --- | --- | --- | --- |
| Rest | 23 MB | 1.2% | 0% |
| Walk | 26 MB | 2.6% | 0% |
| Non-stop fights | 23 to 32 MB | 3.7% | 0% |
| Paused | 15 MB | 0% | 0% |

RAM does not grow from one fight to the next (checked during one minute of non-stop fights).

**Abriel-FR's feedback:** the glitch is a bit strong, the pet often loses. Balancing is planned for sprint 10.

To see fights without waiting: option `--fight`, and `--lose` to see a defeat (see the README).

### Sprint 4: It grows

- [x] Levels and 5 stats: health, attack, defense, speed, luck
- [x] Stats page by clicking the pet, or from the right-click menu
- [x] Stats page that can be dragged with the mouse and opens again in the same place (Abriel-FR's request)
- [x] Enemies get more dangerous with levels
- [x] Small progress while the PC is off
- [x] Save that survives a power cut during writing, before levels are stored in it

**Rules chosen:**

- A glitch arrives 40 seconds to 1 minute after the end of the previous fight, instead of 1 to 3 minutes: Abriel-FR found the pace too slow.
- A glitch alone gives 6 XP, a glitch in a pair 4 XP, even if the fight is lost afterwards. There is no maximum level.
- At 8 hours of use a day, a simulation reaches level 30 in 3 to 4 weeks.
- The health and damage of glitches follow the level of the pet, and pairs become a little more frequent. Without help, the pet wins between 80 and 93% of its fights at levels 1, 10, 30 and 60 in simulation, always in under 15 seconds.
- PC off, asleep or pet paused: 60 XP per hour, about a quarter of the normal pace, with 8 hours counted at most. The summary shows after an hour away.
- Luck is displayed and goes up, but it does nothing before the loot of sprint 6.
- The save is written after each fight won, with a copy of the previous one. If it is damaged, the game uses the copy.
- The numbers are in `CombatTuning.cs` and `Progress.cs`. The strength of the click now has its own setting (`ClickPower`), still at 1.

**Measured result** (same PC, `tools/measure.ps1`, 24 seconds, versions of sprints 3 and 4 at the same time):

| Action | Private RAM, sprint 3 | Private RAM, sprint 4 | CPU, sprint 3 | CPU, sprint 4 | GPU |
| --- | --- | --- | --- | --- | --- |
| Rest | 23 MB | 23 MB | 1.4% | 1.2% | 0% |
| Walk | 26 MB | 25 MB | 3.4% | 3.3% | 0% |
| Non-stop fights | 27 MB | 27 to 30 MB | 4.1 to 5.5% | 4.6 to 5.2% | 0% |

So sprint 4 costs nothing more. Both versions exceed the 3.7% noted in sprint 3, because more pets were running during the measurement. Opening the stats page adds 4 to 8 MB.

Not tested: a real power cut. The tests simulate a save that is damaged or half written.

### Sprint 5: Art direction

Placed before loot, because visible gear depends on the final style.

**Method:** each element is modeled in 3D in Blender, then turned into pictures that the game displays. Abriel-FR approves the elements one by one, before they go into the game.

- [x] Character: "Sentinelle", with a black visor and glowing eyes with 4 expressions
- [x] Armor: 4 sets, which are the base set (white, based on the Sentinelle), salvage, military and advanced prototype
- [x] Weapons: 20 weapons, which are 5 types (blade, cannon, fists, two-handed great axe, pair of daggers) for each of the 4 sets
- [x] Combat effects
- [x] Enemies, with a light glitch effect: drone, spider, hound, big ape-like brute, "plug and play" jellyfish and biped
- [x] Small props: 21 objects, 7 per place (scrapyard, neon alley and laboratory)
- [x] Pet reactions: hit and defeat
- [x] Movements on windows: jump, climb by the edge, hold on, fall, pet picked up with the mouse
- [x] Module skills: shield (Barrier), healing (Nano Repair), shockwave (Shockwave), beam (Rail Beam) and missile salvo (Missile Swarm)
- [x] Mock-up of the menu and inventory
- [x] Integration into the game: pet 150 pixels tall, walking speed matched to that size, resource use measured
- [x] Tried by Abriel-FR: approved on 2026-12-31

**In the game:** the pet with the base set and the sword, its reactions, its movements on windows and the six enemies. The other armor and weapons, the skills, the props and the menu arrive with their sprints (6 to 8).

**Resource use:** the pictures stay compressed inside the program and only one is read at a time. The game hands them directly to Windows, and redraws nothing when the picture does not change.

| Situation | RAM | Processor (one core) | Graphics card |
| --- | --- | --- | --- |
| Rest | 14 MB | 0.4 to 0.8% | 0% |
| Walk | 14 MB | 1 to 1.6% | 0% |
| Non-stop fights | 20 MB | 1.7 to 2.2% | 0% |
| Paused | 7 MB | 0% | 0% |

### Sprint 6: Loot

- [x] Draw 9 armor pieces that belong to no set, mismatched on purpose: 3 heads, 3 torsos and 3 pairs of legs. They add randomness to the loot
- [x] Put these 9 pieces into the game, with their pictures for fights, jumps and reactions
- [x] Treasure digging
- [x] Digging animation
- [x] 5 slots: weapon, helmet, torso, legs, module
- [x] Rarities from Common to Legendary
- [x] Base set: the pet starts with the white armor and the sword
- [x] The 4 sets and the 4 swords, visible on the pet on the desktop
- [x] Full set bonus
- [x] Module: a stat bonus, then a skill in sprint 7
- [x] Inventory with 20 slots, automatic equipping; a piece equipped by the player gets locked
- [x] Recycling: scrap for Common and Rare, cores for Very rare and Legendary
- [x] Gear upgrades, up to +5
- [x] Page of the pet, from the approved mock-up: stats, equipment, bag and menu. The menu replaces the settings window
- [x] Reset button in the menu, with a warning and a confirmation (Abriel-FR's request)
- [x] Tried by Abriel-FR: approved on 2026-12-31

**Rules chosen:**

- After every 2 or 3 fights won, the pet searches the remains of the enemy (Abriel-FR's request, instead of a search every 8 to 12 minutes): 1 to 4 scrap, an item a little more than 1 time in 3, a core 1.5% of the time. Luck raises the chance of items and their rarity.
- In simulation, at 8 hours of use a day: 70 to 80 items a day, of which about 5 Very rare and 1 Legendary. The first full salvage set of Rare pieces or better takes 2 to 3 days.
- Salvage pieces and the 9 mismatched ones drop from level 1, military from level 10, prototype from level 20.
- PC off or pet paused: 8 scrap and one item per hour, with 8 hours counted at most.
- Full set, +5%: Health for the base set, Luck for salvage, Attack for military, Speed for prototype.
- Glitches are measured against a pet that wears the starting equipment. With it, the pet wins between 80 and 93% of its fights without help, as before. Better equipment also makes the glitches stronger, but less than it helps the pet (Abriel-FR found the fights a bit easy). In simulation, a pet with about 60 items wins 92 to 95% of its fights instead of nearly all, in about 7 seconds.
- A save from before the loot keeps its level, and starts with the base set.
- When a bag is full of locked or legendary pieces, a new legendary still goes in: it is never lost.
- To choose what it wears, the pet counts attack more than defense, speed and luck. Otherwise some pets traded their attack for luck and lost more fights.
- The numbers are in `Item.cs` and `Loot.cs`.

**Visible gear:** each piece is drawn apart, with its depth. The game puts the outfit together, so 7 heads, 7 torsos, 7 pairs of legs and 4 swords give 1,372 looks without storing them all. It takes 4 to 5 seconds in the background for each change of outfit, and the pet keeps its previous look meanwhile. On the very first start, the pet appears after these few seconds. The result, about 5 MB, is kept in `%LOCALAPPDATA%\SyntheticOdyssey\Outfit`, so the next starts are immediate.

**Resource use:** measured on Abriel-FR's PC, 3 pets at the same time, outfit already put together.

| Situation | RAM | Processor (one core) |
| --- | --- | --- |
| Rest | 14 MB | 0.9% |
| Walk | 15 MB | 1.8% |
| Non-stop fights | 21 MB | 3.1% |

Right after a change of outfit, RAM is about 4 MB higher until the next start. The graphics card stays at 0%. Opening the page of the pet takes RAM to 33 MB (measured on a Windows machine of GitHub), and it stays there after the page is closed.

The `.exe` goes from 9.5 to 19.9 MB. All the gear takes 15.4 MB in it: storing the pieces apart, in a compression format made for them, avoids about 70 MB of pictures.

### Sprint 7: Variety

- [x] Rules: quick blow, charged blow, dodge with counter, special attack per weapon
- [x] Rules: weapons of the 5 types as loot, in the 4 styles
- [x] Rules: each module carries one of the 5 skills at random, which triggers again after a delay
- [x] The page of the pet tells the special attack of a weapon and the skill of a module
- [x] Animations: the attack of each weapon, the dodge, the gestures and effects of the skills
- [x] Pictures of the 20 weapons on the pet and in its page
- [x] Smooth walk: the head, the torso and the legs were rounded apart, and moved one pixel from each other in 16 pictures out of 24
- [x] Rules: each of the 6 glitches has its own attack, played with its approved animation
- [x] Tried by Abriel-FR: approved on 2026-12-31

**Rules chosen:**

| Weapon | Hits per blow | Speed | Special attack |
| --- | --- | --- | --- |
| Blade | 1 | normal | Cyclone: 2 wide cuts, on every enemy around |
| Cannon | 2 | normal, from farther away | Barrage: 6 shots |
| Fists | 2 | a little faster | Knockout: 4 punches, the last one stuns for 1.2 s |
| Axe | 1, the strongest | slow | Quake: hits and stuns every enemy around for 1.2 s |
| Daggers | 3 | fast | Flurry: 9 cuts |

- One blow in 4 is charged, when the enemy can take more than a quick one: 0.55 s of preparation, 1.8 times the damage.
- The special attack comes after 4 other blows. They count from one fight to the next.
- When an attack comes while the pet is on guard, it dodges it a little more than 1 time in 3, more often with speed, then answers with a counter worth 1.3 blows.
- Skills have the effects and delays of the approved mock-up. Barrier starts under 60% of health, Nano Repair too, the others as soon as an enemy is worth it. Shockwave also stuns for 0.6 s: without that, it was worth less than a blow.
- The delay of a skill passes at full speed in a fight, and about 3 times slower between fights. In simulation, an attack skill is used in a little more than half of the fights with a Common module, and in 3 out of 4 to nearly all of them with a Legendary one.
- With the starting equipment, the 25 pairs of weapon and skill win about 77 to 94% of the fights, simulated one after another with a pet that walks in between. Half of the won fights last more than 7 to 9 seconds. Nano Repair with the cannon is the weakest pair, the fists are the strongest weapon.
- Glitches also get tougher in the fights where a rare attack skill is ready, by 85% of what it adds to a Common one. With good equipment, their damage follows it a little more than in sprint 6 (0.65 instead of 0.6). In simulation, from a Rare set to a full Legendary one, the pet wins about 90 to 97% of its fights, and the typical fight lasts 5 to 8 seconds. The shortest ones, about 1 in 50, still take 2 to 3 seconds with a Legendary attack skill.

Each glitch makes its own attack every other time, and a plain one in between. The names of the attacks are only used here.

| Glitch | Its own attack | What makes it dangerous | Won alone |
| --- | --- | --- | --- |
| Drone | Overload: charges its eye for long, then a beam | burns 3 times | 91% |
| Jellyfish | Leech: stays plugged into the pet, 4 shocks | each one repairs 4% of its health, so the fight lasts longer | 87% |
| Spider | Impale: plants its legs | pins the pet for 1 s: no blow, no dodge, no skill | 89% |
| Hound | Frenzy: 3 bites in a row | a dodge only avoids the first two | 88% |
| Brute | Earthquake: rises slowly, slams the ground | the strongest hit, and pins for 0.5 s, but easier to dodge | 84% |
| Stalker | Feint: a false start, then the scythe | much harder to dodge | 90% |

- The last column is the part of the fights won against this glitch alone, at level 1 with the starting equipment.
- A stun cancels an attack that is being prepared, or the rest of it.
- `GlitchAttack.cs` holds, repeats or rewinds pictures of the one attack animation of each glitch, as `Blow` does for the weapons.
- One attack animation is enough for each weapon: `Blow` in `Weapon.cs` holds or repeats some of its pictures for the other attacks. The numbers are in `Weapon.cs`, `Skill.cs` and `CombatTuning.cs`.

**Resource use:** measured on Abriel-FR's PC, 3 pets at the same time, outfit already put together.

| Situation | RAM, sprint 6 | RAM, sprint 7 | Processor (one core), sprint 6 | Processor (one core), sprint 7 |
| --- | --- | --- | --- | --- |
| Rest | 14 MB | 15 MB | 0.9% | 1.1% |
| Walk | 15 MB | 15 MB | 1.6% | 2.5% |
| Non-stop fights | 22 MB | 25 MB | 2.5% | 3.1% |

The `.exe` goes from 19.9 to 36.7 MB: 16 more weapons, and 8 more moves drawn for each piece of armor, on both sides. Putting an outfit together takes 5 to 6 seconds.

### Sprint 8: Props

- [x] Rules: small breakable objects, which give scrap
- [x] Rules: objects to grab and throw, worth 3 blows of the pet, and the enemy is stunned
- [x] Rules: props that change with time and with level tiers, using the 3 places of sprint 5
- [x] Pictures of the 21 props in the game, with the grab and the throw. They add 1.4 MB to the `.exe`
- [x] RAM and CPU measured with the props on the screen
- [x] Tried by Abriel-FR: approved on 2026-12-31

**Rules chosen:**

- Three props at a time on the taskbar, one to break and two to throw. The mock-up shows four: each one hides a bit of the screen, so there is one less.
- The scrapyard from level 1, the neon alley from level 10, the laboratory from level 20, like the sets of the same style. The props of the old place leave when the level is reached.
- Three clicks break a prop, which gives 1 to 3 scrap. Another one comes 6 to 12 minutes later. A prop that nobody touches is replaced after 20 to 30 minutes, for nothing.
- A throw stuns for 3 seconds, as in the mock-up. The prop breaks on the glitch and gives its scrap too. A prop that falls from high breaks, and stays whole when it is put down gently.
- Every 10 to 20 minutes, the pet breaks a prop itself. It never touches the ones to throw.
- In simulation, 8 hours give about 30 to 50 scrap when the pet is alone, and about 320 when every prop is broken as soon as it comes. The searches of the pet give an estimated 400 to 500.
- Props only stand on the taskbar. They fly in front of the windows and do not land on them.
- Props are not saved: others come at the next start.
- The numbers are in `PropTuning.cs`, and the names and sizes in `Prop.cs`.

**Resource use:** measured on Abriel-FR's PC, 3 pets at the same time, each with its 3 props. The props cost 1 to 2 MB of RAM.

| Situation | RAM | Processor (one core) |
| --- | --- | --- |
| Rest | 17 MB | 1.2% |
| Walk | 17 MB | 2.2% |
| Non-stop fights | 26 MB | 3.8% |

### Sprint 9: Events

- [x] Rules: one every 20 to 40 minutes, announced by a silent bubble, nothing lost if ignored
- [x] Rules: staircase of windows
- [x] Rules: wave of enemies
- [x] Rules: rhythm chest
- [x] Rules: thief glitch
- [x] Rules: boss and duel, which replace the stuck pet (Abriel-FR's choice)
- [x] Pictures of the cache, the rift and the chest, and the first bubbles
- [x] Pictures of the thief, with its arrival, escape and capture
- [x] Events in the game, with an option to try each one without waiting
- [x] RAM and CPU measured during an event
- [x] Boss and duel on the screen, with their pictures and bubbles
- [x] RAM and CPU measured during a boss and a duel
- [x] First try by Abriel-FR: a chest that punishes mistakes, and more impact on parries and weak spots
- [x] Mistakes and jammed lock of the chest on the screen
- [x] Tried by Abriel-FR: approved on 2026-12-31

**Rules chosen:**

- 20 to 40 minutes between the beginnings of two events, never the same kind twice in a row. The bubble shows for 8 seconds, then for 4 seconds every 2 minutes. An event nobody begins leaves after 10 to 15 minutes.
- **Stairs:** a cache floats 540 to 640 pixels above the taskbar, out of reach from a single window. As soon as the windows make a way up, the pet climbs by itself. It must climb: dropped up there with the mouse, it has to start again from the taskbar. In simulation, it gets there more than 95% of the time once it has seen a way.
- **Wave:** a click on a rift lets out 3 pairs of weak glitches, one pair after the other. The pet does not recover in between. In simulation it wins 30 to 60% of the waves alone, and more than 85% with one click a second. A defeat is an ordinary one.
- **Chest:** the first click starts 8 beats, for about 7 seconds. A ring closes on the chest for each one. The short and long gaps are shuffled for every chest, so the rhythm changes but stays as hard (Abriel-FR's question). A click counts within 0.16 seconds of the beat. Every other click is a mistake, and so is a beat without a click. Only a double click at the very start is forgiven. Without a mistake, the chest gives the whole reward, with twice the bonus of the other events for the high rarities. One mistake leaves 60% of it and two leave 25%: less scrap, fewer chances of an item or a core, and lower odds for the high rarities. The third one jams the lock: no item and no core, only 1 or 2 scrap (rules approved by Abriel-FR after a first try).
- **Thief:** it strolls on the taskbar with a bag stolen from someone else. From the first click it runs for 20 seconds. Six clicks catch it, and each one already gives 1 scrap.
- **Boss:** a click on a big rift lets out a giant glitch, 2.2 times the normal size, for a fight of 30 seconds at most. Its weak spots light up one at a time, for 1.8 seconds. A click on one is worth 2.6 blows of the pet, and every third one stuns the boss. Clicks elsewhere do nothing, and the boss does not attack while a spot is lit. In simulation the pet wins 15 to 20% of these fights alone, about 85% with half of the spots, and more than 95% with 8 out of 10.
- **Duel:** a rival pet waits on the taskbar, with a random look and weapon. It shows each blow 0.85 to 1.4 seconds in advance. A click in the last 0.3 seconds parries it, hurts the rival and stuns it for 1 second. A click that is too early wastes the try. The rival stands still as long as the pet is about 220 pixels away, and otherwise walks to its place. When that is more than 400 pixels away, it vanishes and comes back there. It waits while the pet is carried, and a pet put on a window comes down again. In simulation the pet wins less than 1 duel in 3 alone, and nearly all of them with 8 parries out of 10.
- For these two, a pet that stands on a window first comes down to the taskbar. A defeat is an ordinary one.
- The stuck pet and the data rain are gone: Abriel-FR did not like them.
- **Reward:** 8 to 15 scrap, one item with better odds for the high rarities, and a core 1 time in 10. The boss gives more: 12 to 20 scrap, better odds, and a core 1 time in 4. That makes about 16 items in 8 hours for someone who wins every event, next to the 70 to 80 of the searches.
- No new fight begins during the rhythm of the chest or the chase of the thief.
- Events are not saved: a new wait begins at each start.
- The merchant of sprint 10 will be one more kind, with its own weight in `EventTuning.cs`. The numbers are there, and in `CombatTuning.cs` for the fights.

**Boss and duel on the screen:** all six glitches have giant pictures of their own, drawn at the right size with half as many frames. They add 2.1 MB to the `.exe`. The rival uses the pieces of the pet, with its colors changed when the file is opened, so any look and weapon costs nothing more. Its pictures take a few seconds to put together, then it shows up.

**Impact of a good click:** a parry or a weak spot stops the game for 0.09 seconds, with a star, a ring and sparks at that place, and the enemy shakes.

**Steps of the rival:** its walk follows the way it covers, forward and backward, so its feet do not slide. It puts its weapon down to walk and draws it again. When it is too far, it breaks up into a thin line with fragments, and opens again at its place.

**Mistakes on the chest:** three crosses above it turn red one by one, and it shakes under a red cross. At the third one, a padlock snaps shut on it.

**Resource use:** an event adds about 4 MB of RAM while it lasts: 21 MB with the chest, the thief or the wave, against 17 MB at rest. The processor stays between 3 and 4% of one core, measured with 4 pets at the same time while the PC was rendering pictures. With a boss, it is 27 MB and 12% of one core, with one boss after the other. A duel first puts its rival together: about 3 seconds on one or two cores, up to 155 MB, which it then gives back. The pictures of the pet are stored with the animations of a duel first, so that the reading stops there.

### Sprint 10: Merchant and rarities

- [x] Rules: credits, selling and the traveling merchant
- [x] Rules: 5 unique weapons, one per type, each with its own effect
- [x] Pacing: first full set in 2 to 3 days, all the content in 3 to 4 weeks, checked in simulation
- [x] Weaker enemies after a defeat, while the pet grows
- [x] Click balance: one click is worth 0.6 blow of the pet instead of 1 (Abriel-FR found it a bit too strong)
- [x] Pictures of the merchant, its bubble, its shop, the credits and the boosts
- [x] Pictures of the 5 unique weapons and of their effects
- [x] Merchant, shop and unique weapons in the game
- [x] RAM and CPU measured with the merchant on the screen
- [x] Tried by Abriel-FR: approved on 2027-01-01

**Rules chosen:**

- **Credits:** a glitch alone drops 1 to 3, each one of a pair 1. A won event gives 15 to 30, a perfect chest 30 to 50, a boss 40 to 60. PC off or pet paused: 20 an hour, with 8 hours counted at most.
- **Merchant:** a smuggler in a long coat who waits on the taskbar for 10 minutes, and 2 more when its shop is open. It comes after 2 or 3 other events, so 4 or 5 times in 8 hours. The other events are now 11 or 12 in 8 hours instead of 16. It takes 1.6 seconds to arrive, and its shop only opens after that. It leaves in 1.4 seconds.
- It sells 3 or 4 things, taken from two items, 1 to 3 cores (100 credits each) and a boost (80 credits). Its items are never Common: 60 credits for Rare, 220 for Very rare, 700 for Legendary, 2,500 for a unique one.
- It buys the unlocked pieces of the bag: 4, 10, 35, 110 or 400 credits by rarity, and 10% more for each upgrade.
- **Boosts** last one hour of play, and buying the same one again adds an hour: Overclock (+15% attack), Plating (+20% health), Lucky Signal (+50 luck), Data Stream (+50% experience). The glitches do not get stronger with them.
- **Unique weapons** have fixed stats, close to those of a Legendary Prototype weapon. They are never recycled automatically, and recycling one by hand gives 8 cores.

| Weapon | Type | Effect | Fights won, against a Legendary one |
| --- | --- | --- | --- |
| Afterimage | Blade | a ghost blade follows each hit 0.2 seconds later, for 25% of its damage (Abriel-FR's idea) | 98%, 94% |
| Supernova | Cannon | each hit in a row on the same enemy adds 5%, up to 50% | 98%, 95% |
| Thunderclap | Fists | 1 punch in 6 stuns the enemies around for 0.6 seconds | 98%, 97% |
| Last Word | Axe | finishes off an enemy under 18% of its health, 8% for a boss or a rival | 99%, 95% |
| Twin Leeches | Daggers | each cut repairs 0.8% of the health of the pet | 99%, 96% |

- They come mostly from events: a chance of 1.5% each, 3% for a perfect chest, 4% for a boss. A search or the merchant gives one much more rarely. The pet first gets the ones it does not have.
- **Pace:** in simulation, an owner who wins 2 events out of 3 gets the first unique weapon after 5 or 6 days and the fifth after about 24 days. They earn about 1,400 credits a day when they sell nearly everything, and 10 cores. Sprint 11 will need these cores.
- **After a defeat,** the next glitches have 12% less health and damage, up to 36% after three defeats in a row. Each win brings 3% back. In simulation, a pet with its first equipment wins 90% of its fights alone instead of 87%, and never loses three in a row. Waves, bosses and duels do not change.
- The glitches of a wave are 3% weaker, because of the weaker click. One click a second wins about 80% of the waves, instead of more than 85%.
- **Shop:** a click on the merchant opens it, and another one closes it. The merchant opens the module on its arm meanwhile, and thanks for each trade. A Very rare, Legendary or unique piece needs a second click to be sold.
- **Pictures:** the merchant is drawn in Blender, with its flames and its dust in the pictures. The pictures of the unique weapons follow the same way as the other weapons. Their effects on the enemies are drawn by the code, in a window that only exists while one of them shows. The ghost of Afterimage is a blade alone that leaves when the blow lands and goes through the enemy. The five axes no longer swing from one side of the hand to the other when they come close to the ground.
- The numbers are in `Merchant.cs`, `EventTuning.cs`, `CombatTuning.cs`, `Item.cs` and `Loot.cs`.

**Resource use:** measured on Abriel-FR's PC, 2 to 4 pets at the same time. The `.exe` goes from 40.6 to 44.4 MB, of which 2.9 MB for the unique weapons.

| Situation | RAM | Processor (one core) |
| --- | --- | --- |
| At rest | 15.7 MB | 1.3% |
| At rest, merchant on the screen | 17.4 MB | 1.1% |
| Non-stop fights | 19.7 MB | 2.0% |
| Non-stop fights with a unique weapon | 22.5 MB | 3.0% |

### Sprint 11: Movement abilities

**Rule chosen by Abriel-FR:** the level of the pet makes an ability available, then cores unlock it and improve it, in 3 ranks. The player picks what comes first, and the pet uses its abilities on its own.

- [x] Rules: abilities, ranks and their cost in cores
- [x] Models of the six animations, approved by Abriel-FR on 2027-01-01, who asks for rich effects: lightning, shock waves, particles
- [x] Model of the screen, approved by Abriel-FR, who asks for richer icons
- [x] Screen to unlock and improve an ability, with pictures of the pet as icons
- [x] Pictures of the six abilities on every outfit and weapon, with their effects in the color of the weapon
- [x] Abilities in the game, with their page in the gear panel
- [x] Parry and double jump approved by Abriel-FR in video
- [x] Dash, hook, jets and magnetic soles drawn again after the remarks of Abriel-FR: more depth, a hook in 3D, jets that follow the feet, soles that light up
- [x] Smooth shadows, chosen by Abriel-FR, on the pet, its gear, the glitches, the bosses and the props
- [x] RAM and CPU measured
- [x] Tried by Abriel-FR: approved on 2027-01-01

**How the effects follow the feet:** `Soles.points` has the place of both soles in each picture of the glide and of the moves under a window. `Hook.png` is the head of the hook: six pictures as it turns in flight, then three as its claws open. Both come from the Blender model.

**Measured result** (Ryzen 5 3600, 24 seconds per measurement, next to the sprint 10 version):

| Action | Private RAM, sprint 10 | Private RAM, sprint 11 | CPU, sprint 10 | CPU, sprint 11 |
| --- | --- | --- | --- | --- |
| Rest | 15.9 MB | 16.0 MB | 1.4% | 1.2% |
| Walk | 16.4 MB | 15.9 MB | 1.3% | 1.1% |
| Fight | 23.1 MB | 23.2 MB | 3.2% | 3.4% |
| Abilities used without a stop (`--abilities`) | | 33.2 MB | | 4.7% |

The CPU is in % of one core. The program goes from 44.4 to 51.5 MB, because of the pictures of the six abilities.

| Level | Ability | What it does | Cores for ranks 1, 2, 3 | What the ranks change |
| --- | --- | --- | --- | --- |
| 5 | Dash | moves up to 420 pixels in a flash, and tackles the thief glitch | 4, 8, 12 | ready again after 9, 7, 5 s |
| 8 | Parry | has a chance to block a whole attack | 5, 10, 15 | 12, 18, 25% of the attacks |
| 12 | Double jump | jumps again in the air | 6, 12, 18 | windows up to 430, 490, 550 pixels high, instead of 360 |
| 16 | Grappling hook | pulls itself up to the edge of a window | 8, 16, 24 | windows up to 600, 750, 900 pixels high |
| 20 | Thrusters | glides down in every high fall | 10, 20, 30 | flies for 1.5, 2.5, 4 s |
| 25 | Magnetic boots | walks upside down under a window (Abriel-FR's favorite) | 12, 24, 36 | 1, 1.4, 1.8 times its walking speed |

The levels, their order and the prices are a proposal, to adjust while playing. They are all in one table, in `Ability.cs`. The distances are in `PetTuning.cs`.

**Rules chosen:**

- Everything costs 270 cores. An active player earns about 10 a day in simulation, so all the ranks take about 4 weeks, like the rest of the content. The last rank of an ability can be taken back at any time, with all its cores, to use them for another one (Abriel-FR's idea).
- **Dash:** during a chase the pet runs after the thief and tackles it, which counts as a click. In simulation that makes 1.7, 2.1 then 2.6 tackles in a chase, out of the 6 clicks it takes. It also dashes now and then on its walk, and on a long way to a cache.
- **Parry:** the pet tries it when it did not dodge, even during its own blow. In simulation, without any help, it raises the ordinary fights won from 91 to 95%, and those against a boss or a rival from about 10% to 35 or 45% at rank 3.
- **High windows:** the pet gets onto a window that only its abilities can reach one time in three, so that it still lives mostly on the taskbar.
- **Thrusters:** they start after 0.2 s in every fall of 200 pixels or more, the falls that would daze it: its window goes away, its owner lets go of it, it jumps down from an edge, or it lets go of a ceiling. They steer to a window nearby, or straight down when its owner let go of it or when it comes down for a fight. It does not use them to come down after a thief, because it is in a hurry. The boots come first close under a window.
- **Put down by its owner:** for 15 seconds, no chance decides. Under a window within reach, its boots take it there at once, even from the hand when its head is close to the window. Otherwise, it walks to the nearest edge of a high window, up to 600 pixels away, and uses its double jump or its hook. In simulation at rank 3, next to one well-placed window, it always does within 30 seconds, instead of 61% of the time for the boots and 21% for the hook. The chances still count for its own walks.
- **Windows behind the one it hangs from** do not stop its boots any more: it passes in front of them.
- **Magnetic boots:** under a window 180 to 460 pixels above its feet, for 10 to 25 seconds, then nothing for 40 seconds. It follows the window when it moves slowly, and comes down for a fight or a thief.

**Smoother walk, added for version 1.0.0:** the walk no longer skips pictures. It has 24 a second, and Windows only woke the game 21 times: about one picture in eight was missing. The game now wakes up for each picture of a walk, on the ground or under a window. While the pet walks, the processor goes from 1.9 to 2.3% of one core.

## Backlog

Ideas and requests not yet placed in a sprint. Add them here, sort them between two sprints.

Abriel-FR agreed on 2027-01-02 to sort them into the versions below. Nothing has started yet.

### Version 1.1.0: comfort

- **Feedback button:** a button in the game to give feedback or report a problem. It opens the matching GitHub form (`feedback.yml` or `bug_report.yml`).
- **New version notice:** tell the players when a new version is available.
- **"Set item" label:** the details of an item say when it belongs to a set, to tell it from the separate pieces.
- **Steady buttons on an item:** they no longer move with the length of the text. A padlock at the top right, lit or gray, locks the item. Equip, Upgrade and Scrap stay on one line at the bottom, and the scrap icon replaces the word in the amounts.
- **Bug, scan beam in front of long weapons:** when the pet faces right and scans for loot with a long weapon such as an axe, the beam must pass behind the weapon, because it comes from the hand at the back.
- **Automatic recycling by rarity:** a checkbox for each rarity. The items of a checked rarity are recycled on their own.
- **Multiple selection in the inventory:** pick several items at once, to recycle or sell them together.

### Version 1.2.0: goals, quests and sounds

- **Zone bosses**, to design: a boss at levels 10, 20, 30 and so on, which the player starts and which opens the next zone. The three places of the game, the dump, the neon alley and the laboratory, become zones.
  - Its stats are fixed, with a recommended level. The player can try at any time, and a defeat costs nothing.
  - Each boss has a move that the player must counter: break its shield, interrupt its charge or throw a prop at it. Playing well makes up for a small delay, but not for everything.
  - Reward: the next zone with its enemies and its loot, and one guaranteed good item.
- **Story:** each boss gives back a fragment of the pet's memory. Where does it come from, and who made the glitches?
- **Codex:** a collection of the enemies, items and sets found, to complete.
- **Trophies:** for example, a boss beaten without a click, or with a full set.
- **After the end:** the bosses can be fought again, stronger each time.
- **Quests**, to design: see what kind of quests the pet could have.
- **New events**, to design with the quests
- **Game sounds** (off by default)

### Version 1.3.0: new gear and enemies

- **Heavy armor set:** massive, heavy armor.
- **Rogue armor set:** light armor with a hood and a cape, and a mysterious look.
- **Scythe and two-handed sword:** two new weapon types, each with its unique weapon.
- **Corrupted Sentinel:** a humanoid enemy with armament plates around its body.
- **Mechanical specter:** an enemy that floats, like a ghost made of metal. Its name is still to find.

### Separate project

- **Assistant**, put off by Abriel-FR on 2027-01-01: read Windows notifications (needs a signed application), announce emails, appointments and system messages, with reactions of the pet that depend on the notification

### Later

- **More content:** other enemies, weapons, armor (gear sets after the first 4), events and so on
- Combat balance: check with Abriel-FR whether the pet still loses often (left from sprint 10)
- Larger pictures for screens set above 100%: the 150-pixel ones are enlarged there, so slightly blurry
- 3D sources (Blender scripts) to store in the repository: they are only on Abriel-FR's PC

## Keeping this up to date

- **New idea:** one line in the backlog.
- **During a sprint:** tick what is delivered.
- **End of a sprint:** Abriel-FR tries it, we note the feedback, update "Where we are" and detail the next sprint.
- **Delivery:** each sprint gives a single GitHub release, after Abriel-FR's approval, with the `.exe`, version `0.<sprint>.0`. In the pull request that closes the sprint, change `<Version>` and `RELEASE_NOTES.md`: the rest is automatic (see "Release" in `README.md`).
