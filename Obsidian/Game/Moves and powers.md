---
title: "Moves and powers"
date: 2026-12-28
tags: [cybernet, game, balance]
---

# Moves and powers

60 fight frames are one second. A fighter is 28 battle units tall; the stage is about 224 wide and the fighters can be at most 220 apart. Full health is 10000. One super bar is 1000, and a fighter holds up to 3.

| Power | Input | Cost | Notes |
|---|---|---|---|
| Fireball | quarter circle back + J K L | free | range 70 / 120 / 180, speed 160, cooldown 0.75 s, one on screen |
| Super fireball | same + O | half a bar | knocks down |
| Uppercut | down, forward + L | free | only right in front, cooldown 1.4 s |
| Super uppercut | same + O | one bar | launches very high |
| Boosted fireball / uppercut | bot only | quarter bar | faster; the uppercut can't be hit at its start |
| Psychic Burst | P | full burst gauge (2400) | out of hits, blocks or neutral |
| Harpoon, Vine Trap, Truck | forward + M, M, back + M | health | see their own note |

- The SUPER button lights up at half a bar, but the super uppercut needs a full one.
- Super cancel: a super may cut short an uppercut that touched him, or a fireball just thrown.
- 5H (heavy) has super armor and costs its user 350 health.
- Standing, J goes over into K or L once it has touched him. L never follows K (`AttackState.AttackCancel`).
- Values live in `Assets/Powers/*.asset`; normals are attack assets plus the cels of the fighter's `AnimationSO`.

Related: [Controls](Controls.md), [Harpoon and M attacks](Harpoon%20and%20M%20attacks.md), [Opponents](Opponents.md)
