---
title: "Testing"
date: 2026-12-28
tags: [cybernet, workflow, tests]
---

# Testing

PlayMode tests are in `Assets/Tests/PlayMode`. Fight tests derive from `FightTestBase`: a real fight in FightSpace, a virtual keyboard, the CPU switched off. While tests run, one drawn frame is one fight frame.

## Running them without disturbing the user
1. Copy `Assets`, `Packages`, `ProjectSettings` and `Library` to a scratch folder, mapped to a drive letter (`subst W:`).
2. Mirror `Assets` into the copy after each change. Never copy back.
3. Run Unity in batch mode with `-runTests -testPlatform PlayMode -testFilter "ClassA;ClassB.Method"` (scripts in [Tools](../Tools/README.md)).
4. At most **two** Unity instances (only one of them running fight tests): the computer has 16 GB. Start the second only once the first is past its start, or the package manager times out after 30 s.
5. At most about **80 fight tests per run**, one run at a time; about 40 with 8 GB free. `MAttackTests` has 106: split it by test name. Every loaded fight leaves some 2900 objects (about 75 MB) in the test runner; two runs of 200 used 30 GB on 2026-12-27 and the computer ran out of memory. Never start more before the last ones have ended.

Quick check first: compile with Unity's own `csc.dll` outside the editor. It takes seconds.

## Known failures
48 tests are known to fail (53 until 2026-12-28, five were about the old bars at the top; full names in `TESTING.md` in the project root). They failed before the attacks on M too, so they are not regressions:

| Class | Failing |
|---|---|
| ShortKnockdownTests | 23 |
| SuperUppercutTests | 8 |
| AttackAnimationTests | 5 |
| AwkwardMomentsTests (`AnyButtons...`) | 3 |
| SmoothDrawingTests | 3 |
| SuperCancelTests | 3 |
| PlatformerTests | 2 |
| UppercutFightTests | 6 (first noticed 2026-12-27; the same on `868467e`) |

Compare failures **by name**, not by count. Fixing these is open work.

Related: [Gotchas](../Code/Gotchas.md), [Fight simulation](../Code/Fight%20simulation.md), [Tools](../Tools/README.md)
