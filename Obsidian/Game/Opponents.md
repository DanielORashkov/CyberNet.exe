---
title: "Opponents"
date: 2026-12-27
tags: [cybernet, game, bot]
---

# Opponents

Both are the Cyborg, with the same health and damage as the player. Only how they play differs (`BotLevel`, field "Bot Levels" on `Battle/CyberNetBattle` in FightSpace).

| | First | Second | Fight on its own |
|---|---|---|---|
| Seconds between attacks | 0.27 to 0.48 | 0.14 to 0.31 | 0.15 to 0.30 |
| Attacks within (units) | 80 | 46 | 80 |
| Blocks attacks | no | 88% | no |
| Guards first after it was hit | 15% | 70% | no |
| Added to both for every time in a row it sees the same normal attack | 30% | 35% | no |
| Handles fireballs | no | 80%, 40% of those by jumping | no |
| Jumps over the Harpoon | no | 5% | no |
| Blocks the vines | no | 5% | no |
| Dashes away from the truck | 45% | 60% | no |
| Added to those three for every other attack on M in the last seconds | 50% | 40% | no |
| Bursts out of combos | 30% | 80% | 50% |
| Breaks throws | 20% | 50% | 33% |
| Uses a power that fits | 45% | 85% | 60% |

- Neither uses the attacks on M.
- Tuned on 2026-12-28 with the [balance simulator](../Tools/Balance/README.md): the first can be beaten without M, the second hardly.
- `CpuController` thinks once per fight frame and asks `BotAbilities` first (throws, powers, `HarpoonDodge`, `CastDefense`, `FireballDefense`).
- From far away the second one throws fireballs almost constantly.

Related: [Moves and powers](Moves%20and%20powers.md), [Level and rounds](Level%20and%20rounds.md), [Code map](../Code/Code%20map.md)
