---
title: "Current state"
date: 2026-12-31
tags: [cybernet, log, status]
---

# Current state

*Update this note at the end of every working session.*

**As of 2026-12-31**
- **On `main`, not online yet:** the new look: bars, icons on the phone's buttons, menus and the web page, and no text above the characters any more. See [Bars and buttons](../Game/Bars%20and%20buttons.md).
- **On `main`, not online yet either:** the truck falls nose first and stands on its nose (`TruckView`; looks only). `MAttackTests` for the truck and all drawings pass; the other tests were not run again for it.
- On `main`: the new balance of the attacks on M, the end of the freeze after a knockout, the [balance simulator](../Tools/Balance/README.md) and `LongFightTests` (5 tests, added after the full run below; they pass too).
- On the branch `examples`: `Assets/Examples`, five playable suggestions with their own tests, and the note with the research behind them. The game doesn't use them. The user tries 1 (training room), 2 (parry) and 4 (more impact) before anything goes into the game. The research is in `Obsidian/Log/Ideas for the fight.md`, only on that branch.
- Online is that new balance, and the examples in a folder of their own: https://danielorashkov.github.io/CyberNet.exe/examples/ (`gh-pages` `d656448`).

**Tests**
- `TESTING.md` in the project root tells another session how to test, what is still unchecked and which 48 failures are known. Keep it up to date.
- All 702 ran twice on 2026-12-28 with the same result: 649 passed, the known 53 failed.
- For the new look ran: `HudTests`, `TouchLayoutTests`, `TouchFightTests`, `TouchGameTests`, `HarpoonTests`, the level, scene and score tests, `SuperUppercutTests`, `SuperCancelTests`, `FireballPowerTests` and one test of `MAttackTests`. Nothing new failed; five of the known failures pass now. **Not run for it** (the user wanted it quickly): the rest of `MAttackTests`, uppercut, bots, awkward moments, knockdowns, animations.
- The web version with the new look was built and played in the hidden browser, on a computer screen and an iPhone held sideways: level, dialogue, fight, attacks on M and the pause menu work.

**Open**
- The 48 older failures, see [Testing](../Workflow/Testing.md).
- Never tried on a real phone by Claude; the sounds were never heard.
- No gamepad button for the attacks on M.

Related: [Project history](Project%20history.md), [Harpoon and M attacks](../Game/Harpoon%20and%20M%20attacks.md), [Building and publishing](../Workflow/Building%20and%20publishing.md)
