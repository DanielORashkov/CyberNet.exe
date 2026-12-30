---
title: "Level and rounds"
date: 2026-12-30
tags: [cybernet, game, level]
---

# Level and rounds

Everything starts from the scene `Assets/Scenes/FightSpace.unity`.

1. Platformer Part1 → Part2, with the first enemy. Touching him starts fight 1.
2. Winning reloads the scene at Part3, with the second enemy: fight 2.
3. Losing, or winning the last fight, shows the match-over menu. Rematch fights again, Quit starts over.

- A fight is won with **two rounds**. Each fighter has two lives (`Player.FullLives`).
- The score is a diamond for every round won: on a computer under the inner end of the health bar, on a phone beside the clock. It lights up as soon as the round is decided, and starts empty for each opponent and after a rematch.
- When the time is up, the one with more health wins the round.
- `PlatformerLevel.FightNumber` is 1 or 2, and 0 for a fight loaded on its own. It picks the bot level.

Related: [Opponents](Opponents.md), [Code map](../Code/Code%20map.md)
