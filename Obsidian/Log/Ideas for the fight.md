---
title: "Ideas for the fight"
date: 2026-12-28
tags: [cybernet, log, ideas, research]
---

# Ideas for the fight

Research of 2026-12-28 on what would make the fight better, and what is already there to try. **Nothing here is decided and none of it is in the game.** Ideas 1 to 4 can be played: `Assets/Examples` (its README says how).

| # | Idea | What is missing today | Where it comes from | To try |
|---|---|---|---|---|
| 1 | Training room: short lessons with the real keys, list of moves, frame meter | nobody tells the player what M, the overhead or a motion does, or that L costs him 350 health | Skullgirls, Street Fighter 6, CritPoints | example 1 |
| 2 | Show what a hit did: stripe in the bar, numbers, COUNTER apart from PUNISH, slow knockout | the game counts the hits, but not what they took; every hit into an attack is PUNISH; the names of the animations (`Idle`, `HurtAir`) float over the heads online too | articles on game feel | example 4 |
| 3 | A parry: tap towards him as the attack lands. And win back what M cost by hitting soon after | blocking is only waiting; M is only a price | Street Fighter III, Bloodborne | example 2 |
| 4 | A boss with phases who announces his attacks | both opponents are the same fighter and play the same way from first to last second | Dark Souls 3, boss design | example 3 |
| 5 | Missions: do this five times, win without M, a grade after the fight | a reason to play the same fight again | CritPoints | no |
| 6 | Health carried over between the two opponents | the first fight has no price | CritPoints | no |
| 7 | A drawn fireball instead of a flat red circle | it is the plainest thing on the screen | seen in the pictures | no |
| 8 | Rematch at once after a loss | fewer steps back into the fight | Street Fighter 6 | no |

**The user's choice (2026-12-28):** 1, 2 and the parry of 3 (it replaced a block at the last moment, which was in example 2 before). They want to try each of them before anything goes into the game or is committed.

Suggested order: 2, 1, 3, 4. Number 2 changes nothing about who wins. 3 changes the balance of M: measure it with the [balance simulator](../Tools/Balance/README.md). 4 lets an opponent use the attacks on M, which so far are the player's own ([Decisions](Decisions.md)).

## What the sources say

- **Teaching:** Skullgirls goes from basics to the system to the fighter's own moves, and lets the player do each thing right after it is explained ([Game Developer](https://gamedeveloper.com/design/celebrating-the-tutorial-design-of-skullgirls)). Street Fighter 6 is praised for its frame meter, move guides, combo trials and instant rematch ([Infil](https://words.infil.net/w04-sf6review-p6.html)). Missions, grades, limits as a challenge, attacks one can react to, health carried over ([CritPoints](https://critpoints.net/2021/05/07/how-fighting-games-can-retain-players/)).
- **Impact:** flash of about 0.08 s, freeze of 0.05 to 0.15 s, no flash over the whole screen ([UhiyamaLab](https://uhiyama-lab.com/en/notes/unity/unity-game-feel-hit-feedback/)). Sparks and sounds should grow with the strength of the hit ([Smooth](https://jayts.neocities.org/guide/smooth.html)).
- **Boss:** warning plus attack last at least about 340 ms, and at least 170 ms remain to hit back ([Game Developer](https://www.gamedeveloper.com/game-platforms/anatomy-of-an-enemy-attack-in-dark-souls-3)). Every attack announces itself; harder means denser and faster, not more random ([molbv](https://molbv.github.io/blog/2025-07-08-boss-phases.html)).
- **Opponents:** in Shadow Fight 3 a bot gets sharper when the player repeats himself, and every bot has its own delay ([80.lv](https://80.lv/articles/ai-in-fighting-games-dissecting-shadow-fight-3/?amp=1)). The first half is in this game already.
- **Parry** (only read as search results): Street Fighter III gives 10 frames on the ground for the tap forward ([Retro XP](https://retroxp.beehiiv.com/p/guest-feature-street-fighter-iii-3rd-strike)), and after a parry no other one for 23 frames ([SuperCombo Wiki](https://srk.shib.live/w/Street_Fighter_3:_3rd_Strike/System)). The example has the same 10; a tap that met nothing blocks the next one for 24, a parry that worked doesn't. Low attacks need down instead of forward there; here forward is enough for all.
- **Winning health back** (only read as search results): Bloodborne returns lost health to whoever hits back soon ([GameSpot](https://www.gamespot.com/articles/ps4-exclusive-bloodborne-features-health-regenerat/1100-6421712/)).

Related: [Current state](Current%20state.md), [Moves and powers](../Game/Moves%20and%20powers.md), [Opponents](../Game/Opponents.md)
