---
title: "Opponents"
date: 2026-12-27
tags: [cybernet, game, bot]
---

# Opponents

Both are the Cyborg, with the same health and damage as the player. Only how they play differs (`BotLevel`, field "Bot Levels" on `Battle/CyberNetBattle` in FightSpace).

| | First | Second | Fight on its own |
|---|---|---|---|
| Seconds between attacks | 0.25 to 0.45 | 0.10 to 0.22 | 0.15 to 0.30 |
| Attacks within (units) | 80 | 50 | 80 |
| Blocks attacks | no | 50% | no |
| Handles fireballs | no | 80%, 40% of those by jumping | no |
| Jumps over the Harpoon | no | 35% | no |
| Blocks the vines | no | 40% | no |
| Dashes away from the truck | no | 45% | no |
| Bursts out of combos | 30% | 80% | 50% |
| Breaks throws | 20% | 50% | 33% |
| Uses a power that fits | 45% | 85% | 60% |

- Neither uses the attacks on M.
- `CpuController` thinks once per fight frame and asks `BotAbilities` first (throws, powers, `HarpoonDodge`, `CastDefense`, `FireballDefense`).
- From far away the second one throws fireballs almost constantly.

Related: [Moves and powers](Moves%20and%20powers.md), [Level and rounds](Level%20and%20rounds.md), [Code map](../Code/Code%20map.md)
