---
title: "Fight simulation"
date: 2026-12-28
tags: [cybernet, code, simulation]
---

# Fight simulation

- Runs at 60 frames a second whatever the screen does (`FightClock`, `FightTiming`). Player 1 is processed before player 2 in every frame.
- A fighter is a `PlayerNetwork`. His `state` is a string; `StateSimulation.SetState` turns it into a state object. **A new state must be added there.**
- Change state with `CurrentState.EnterState(player, "Name")`. The first `UpdateLogic` call is the "enter" call (`player.enter == false`).
- `animation` is separate from `state`: it only supplies hit and hurt boxes from the hidden Darklings animation. What is drawn is chosen by `FighterAnimation` (from `FighterSheet`) and `FighterPose`.
- Hits from outside (fireballs) go through `ExternalHits.Queue` and are picked up by the target's next collision check.
- Impact freeze: `GameSimulation.Hitstop` and `player.hitstop`.
- `GameSimulation.Run` is false between rounds; no presses are read then.
- `combo` counts the hits a fighter has taken in the current combo. `ResetCombo` ends it once he is free again.
- Early presses count for the player (10 frames), hardly at all for the CPU.
- Harpoon states: `HarpoonState` (thrower) and `HookedState` (caught; has its own clock, so nobody gets stuck).
- Vines and truck: `CastState` is the base of `VinesState` and `TruckState` (the caster), `RootedState` is the one held. `TruckDrop.Step` runs the truck in `GameSimulation.PlayerLogic`, on its own, so it falls even if the caster is hit.
- `State.StopEverything`, `Caught` and `Free` are shared by hook and vines. `ResetPlayer` clears everything between rounds; new leftovers belong there.
- `State.PushHeight` gives the height during a knockback (`HurtState`, `HurtAirState`, `HurtAirborneState`, `DeathState`), also when the push goes nowhere.
- `AttackNetwork.exactDamage` (no defense, no combo scaling), `chipDamage` and `breaksArmor` were added for the truck.

Related: [Code map](Code%20map.md), [Gotchas](Gotchas.md), [How to add an M attack](How%20to%20add%20an%20M%20attack.md)
