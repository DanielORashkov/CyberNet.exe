---
title: "Balance simulator"
date: 2026-12-28
tags: [cybernet, tools, balance]
---

# Balance simulator

Plays whole fights (best of three) against both opponents without drawing anything, about 50 fights a minute, and counts who wins, how, and what the attacks on M did. A stand-in player presses real keys, sees everything a little late, drops combos and makes mistakes. **It is not a person:** use it to compare two sets of values, not to say how many real players win.

1. `powershell -File simulator.ps1` builds the simulator in a copy of the project (`C:\cntest`). Never put `BalanceSim.cs` or `SimPlayer.cs` into the project's `Assets` or into a published build: `simulator.ps1 -Remove` takes them out of the copy.
2. Write a small file, `try.json`: `{"name":"try","truck":{"_healthCost":0.2},"second":{"blockChance":0.5}}`. What it names is laid over the values of the project (`harpoon`, `vines`, `truck`, `first`, `second`), so trying values needs no new build. `{"name":"now"}` = the values of the project.
3. `python sim.py run try.json -n 12 -p 8 -c 2:average:never,2:average:smart` plays 12 fights each. `-c main` = all, `phone`, `single`. `python sim.py why try -c 2:average:smart` shows what the health was lost to.

- Players: `novice`, `average`, `expert`, `master`, `phone`; and `only-kicks`, `only-lows`, `only-throws`, ... (one thing only; `only-novice-kicks` = a beginner who does that).
- The button: `never`, `smart` (each attack when it fits), `mash` (again and again), or only `harpoon`, `vines`, `truck`.
- 12 fights say little: the column `+-` is the error. Play at least 24 before you decide.
- It stops a fight that throws an error in every frame and says so: that is how the freeze at the wall was found (`BothAreHitAtTheWall_ByAHitThatDoesNotPush_TheFightGoesOn`).

Related: [Opponents](../../Game/Opponents.md), [Harpoon and M attacks](../../Game/Harpoon%20and%20M%20attacks.md)
