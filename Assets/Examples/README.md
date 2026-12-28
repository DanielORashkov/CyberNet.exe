# Examples: five ways the fight could go on

Playable suggestions, made 2026-12-28. **They are not part of the game**: nothing in it uses this folder and its scene list stays as it is. (Its web build gets about 30 KB bigger, of 60 MB.) Without them, delete `Assets/Examples` and the two places that say `Parries` in `GroundParentState.cs`: the fight asks there whether a hit is parried, and in the game itself nobody answers.

## Play them

- **Windows:** double-click `Builds/Examples/CyberNet examples.exe`, choose with 1-5.
- **Phone or any browser:** https://danielorashkov.github.io/CyberNet.exe/examples/ (the game itself is one folder up and knows nothing about it).
- **Unity editor:** open one of the scenes in `Assets/Examples/Scenes` and press Play.
- Backspace goes back to the menu, G switches the additions of 2, 4 and 5 off and on, to compare. On a phone these keys are buttons at the top (MENU, ON / OFF, OPPONENT, LESSON), and the lessons say LIGHT, MEDIUM, HEAVY and AI instead of J, K, L and M. The frame meter is only on a computer.

| Scene | What it shows |
|---|---|
| 1 Training room | Eight lessons with the real keys (N / B next and last), what the opponent does (C), list of moves with their price (V), last hit and combo, a meter with every frame of both fighters. Nobody runs out of health, meter or time |
| 2 Parry | Tap towards him at most 10 frames before his attack lands: it takes nothing, and he is open for 24 frames (K, L or J K fit in; the harpoon too). Too early or too late: the whole hit. It stops everything but throws, the harpoon and the vines. He starts by repeating one attack, C goes on to the next and in the end he fights. Also: what M costs stays orange in the bar for 2.5 seconds, hits win it back (35% of their damage) |
| 3 Boss in three phases | One long round. He uses Harpoon, from two thirds of his health the vines, from one third the truck. Each is announced 34 / 28 / 22 frames before, and a hit in that moment stops him |
| 4 More impact | Only looks: what a hit took stays in the bar for a moment, damage numbers, the damage of the combo under the game's hit counter, COUNTER for a hit into the start of an attack (the game says PUNISH for all), slow motion at the knockout, no names of animations over the heads |
| 5 All together | 2, 3 and 4 at once |

## Where things are

- `Scripts/ExampleDirector.cs` loads the game's own fight and puts an example on it; `ExampleFight.cs` watches every fight frame and tells the parts what happened. One part = one class (`ExampleFeature`), with its numbers as constants at the top.
- `Scripts/ExampleTouch.cs`: all of that on a phone, between the bars and the fighters. The game hides its own hit counter and bars there, so the counter and the stripes in the bars are drawn again.
- `Editor/ExamplesBuild.cs`: menu **CyberNet > Examples** makes the scenes and builds for Windows or the web, into `Builds/Examples` and `Builds/ExamplesWeb` (git ignores both).
- `Tests`: every lesson, rule and announced attack is played in a real fight with a virtual keyboard. Run them like the game's own tests (`TESTING.md`), test names `CyberNetExamples.Tests.*`.

## If one of them should go into the game

Take over the class and call it from the fight instead of from `ExampleDirector`. Easiest first: 4 changes nothing about who wins. 1 needs a menu entry. 2 has two parts that don't need each other: `Parry.cs` changes who wins against whom (the opponents know nothing about it yet), `RiskAndReward.cs` changes the balance of M. Measure both with `Obsidian/Tools/Balance`. 3 lets an opponent use the attacks on M, which so far are the player's own: that is a decision about the game, not about code.
