---
title: "How to add an M attack"
date: 2026-12-28
tags: [cybernet, code, howto]
---

# How to add an M attack

Examples to copy: the Harpoon (a projectile), the Vine Trap (a cast that catches) and the Truck (something that falls on its own).

1. **Direction:** `PowerUser.OnM` picks the attack by `HeldDirection`. For a new direction add a value at the *end* of `MotionInput` (assets store its number) and handle it in `MotionInputReader.HeldFor`.
2. **Power:** a new subclass of `HealthPower`. It has the cost (`_healthCost`, `_costOf` = current or full health, `_atMostOfWhatHeHas` = never more than this share of what he has left; the three use 0.3), `CanPay`, the refusal signs and the cooldown. Write only `CanStart` if it is special, `NotReady`, `CanCatch` and `Begin`.
3. **Move:** a serializable class with the numbers, and a state from `CastState`, added to `StateSimulation`.
4. **Asset:** in `Assets/Powers`, and add it to the inventory in FightSpace (keep Windows line endings).
5. **Drawing:** a clip in `Biker.asset`, cases in `FighterAnimation` and `FighterPose`, and a view like `VineView` or `TruckView`. `EffectArt` has star, ring, glow and parts on the right layer; `PixelBurst` and `ShockWave` are ready to use. Don't use the Darklings effects ("KnockdownHard", "HurtHeavy"): they are purple and yellow and hide everything.
6. **Phone:** the AI button presses M. `TouchView.CanPayOnM` darkens it for the attack the stick points to.
7. **Bots:** `CastDefense` if one should answer it. Add the state to `BotAbilities.OpenStates` and to `HarpoonState.Catchable`, and count its use in `BotAbilities.Expect`, so bots see it coming when it is repeated.
8. **Edge cases:** air, wall, knockdown, both hit at once, knockout and time-up in the middle, next round.
9. **Tests** in `MAttackTests` (base class `MAttackTestBase`), then play it against both bots and measure the win rates with the [balance simulator](../Tools/Balance/README.md).

Related: [Harpoon and M attacks](../Game/Harpoon%20and%20M%20attacks.md), [Fight simulation](Fight%20simulation.md), [Testing](../Workflow/Testing.md)
