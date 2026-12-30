---
title: "Harpoon and M attacks"
date: 2026-12-30
tags: [cybernet, game, harpoon, vines, truck]
---

# Harpoon and M attacks

M is the button for attacks that cost **health**. The direction held at that moment decides which one. All three share the red look.

| Input | Attack | Costs | Does | Cooldown |
|---|---|---|---|---|
| forward + M | Harpoon | 4% of full health (400) | 450 damage, pulls him here | 1.5 s |
| M alone | Vine Trap | 3% of full health (300) | holds him 1.5 s, no damage | 3 s |
| back + M | Truck | 14% of full health (1400) | 30% of his full health (3000) | 8 s |

None ever costs more than 30% of what he has left, so he can use them until the last point.

- **Free:** down, up and all diagonals. They do nothing.
- Forward and back go by where the opponent *is*, not by where the fighter looks, so they stay right after changing sides.
- M alone waits 3 frames whether a forward or back still comes (nobody presses two keys in the same instant). That wait is part of the vines' 12 frames.
- Always paid on pressing: hit, miss, blocked or interrupted. He must have more health than it costs, else "NOT ENOUGH HEALTH" and nothing happens. Too early: "HARPOON / VINES / TRUCK NOT READY".
- Harpoon > Vines (even while he is still being pulled) > Truck is a real combo. It costs 2100 health and does about 3470. Afterwards nothing goes again.
- No endless stun: vines need 180 frames, the harpoon 120, in which he is free and out of the combo.

## Harpoon
- Paid on throwing, hit or miss. It never knocks him out; with one point left it is refused.
- Goes through every block, and hooks out of attacks and hits. Passes over someone knocked down or getting up.
- Can be jumped over. Catches him in the air if it touches him, and pulls him to the floor.
- On the hook he can't move, block or burst. The first hit frees him into a normal combo.
- In flight and pull it cuts his fireballs. During the wind-up a fireball still stops it.
- It ends by itself, and nothing carries into the next round.

| Value | Now |
|---|---|
| Wind-up | 20 frames |
| Speed / range | 360 / 200 |
| Open after a miss | 34 frames |
| Damage | 450 (can't knock out) |
| Pull | 10 to 24 frames, to 24 units |
| Held after the pull | 50 frames; the thrower is free after 4 |
| Same enemy again | 120 frames after he is free |
| Cooldown | 1.5 s |

All in `Assets/Powers/Harpoon.asset`.

## Vine Trap
- Vines shoot up 12 frames after the button (the uppercut hits on frame 8). Until then a red circle follows him on the floor.
- Catches him walking, dashing, attacking (also through armor), throwing, on the hook, or less than 34 units up in the air. It stops all of that and drags him to the floor.
- Held for 90 frames from the floor on: no move, attack, block or burst. The first hit frees him into a normal combo. Never goes on into the next round.
- Any block stops it: standing, crouching, in the air. Then no stun and no damage.
- Misses: higher in a jump, knocked down, getting up. The caster is open 14 frames after a catch, 28 after a block or miss.
- A hit on the caster during the cast stops it.

## Truck
- 20 frames cast with a red circle and light that follow him; then the spot stays and it falls 28 frames. It lands about 0.8 s after the button; the caster can move after 0.6 s.
- Falls nose first and lands standing on its nose. The picture `Truck.png` looks right; `TruckView` turns it by a quarter and draws it as wide (wheels to roof) as it hits, so it is about 67 units tall. It hits only with the lowest 31.
- 46 units wide, about 2.5 fighters. A dash gets out from under it; walking does not.
- Overhead: blocked standing it does 750, a crouching block does not help. A block never lets it knock out.
- Exactly 3000 whatever his defense or the combo; breaks super armor; knocks down.
- Hit the caster before it drops: called off. After that it falls anyway.
- The wreck has no body. It stands on its nose behind the fighters for 20 frames and falls apart in 26.

Numbers: `Assets/Powers/VineTrap.asset`, `Truck.asset`. Bots use neither; the second one answers them, see [Opponents](Opponents.md).

**Harpoon tip against the second bot:** throw it when he guards, or after blocking his fireball. One after the other he sees coming.

Related: [How to add an M attack](../Code/How%20to%20add%20an%20M%20attack.md), [Opponents](Opponents.md), [Decisions](../Log/Decisions.md)
