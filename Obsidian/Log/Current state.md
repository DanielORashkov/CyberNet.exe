---
title: "Current state"
date: 2026-12-28
tags: [cybernet, log, status]
---

# Current state

*Update this note at the end of every working session.*

**As of 2026-12-28**
- On `main`: the new balance of the attacks on M, the end of the freeze after a knockout, the [balance simulator](../Tools/Balance/README.md) and `LongFightTests`.
- On the branch `examples`: `Assets/Examples`, five playable suggestions with their own tests, and the note with the research behind them. The game doesn't use them. The user tries 1 (training room), 2 (parry) and 4 (more impact) before anything goes into the game.
- Online is that new balance, and the examples in a folder of their own: https://danielorashkov.github.io/CyberNet.exe/examples/ (`gh-pages` `d656448`).

**Tests**
- `TESTING.md` in the project root tells another session how to test, what is still unchecked and which 53 failures are known. Keep it up to date.
- All 702 ran twice on 2026-12-28 with the same result: 649 passed, the known 53 failed.
- On the branch `examples`, after the question for the parry (`Parries` in `GroundParentState.cs`): the state tests again (108, only known failures), and all 62 of the examples pass. Not run again after it: the rest of the 702.

**Open**
- The 53 older failures, see [Testing](../Workflow/Testing.md).
- Never tried on a real phone by Claude; the sounds were never heard.
- No gamepad button for the attacks on M.
- On a computer the score is small and close to the upper edge.

Related: [Project history](Project%20history.md), [Harpoon and M attacks](../Game/Harpoon%20and%20M%20attacks.md), [Building and publishing](../Workflow/Building%20and%20publishing.md)
