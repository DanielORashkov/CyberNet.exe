# Testing CyberNet.exe

For anyone, person or AI agent, who checks this project without knowing its history. Written 2026-12-27, together with the Vine Trap and the Truck.

## Start here: what is still unchecked

1. Never checked: a real phone, and how anything sounds.

Closed on 2026-12-28, by the new `LongFightTests`:

- The vines that catch him in the air: he is caught in mid-jump, pulled down and held, from both sides, and no drawing jumps. The pictures were looked at.
- `AnyButtons_NeverGetAnyoneStuck_AndNothingJumps` (known failure) stops within the first 5 frames, because a fighter is drawn up to 0.1 units off his place. The same fight now runs to its end (3 fights of 2400 frames, any buttons, M too): nobody gets stuck (at most 94 frames in one state), and afterwards both can do everything again. The drawing is off its place by more than 0.05 units in 28-41% of all looks, at most 2.4 units, right after a hit in the air (a fighter is 28 tall).

All classes were run on 2026-12-28 after the rebalance of the AI button (Harpoon, Vines, Truck, both opponents): 702 tests, 649 passed, twice in a row with the same result for every test. The 53 failures are exactly the known ones below, by name. The 5 tests of `LongFightTests` came after that and pass.

What the rebalance is meant to do (`Obsidian/Tools/Balance` measures it with whole simulated fights):

- Without M the first opponent can be beaten, the second one only by a very good player. With M at the right moment both get clearly easier. With M again and again he mostly loses (measured: 0-25% of the fights against the first one, 0-8% against the second).
- Against the second opponent the harpoon or the vines alone are not enough. The truck alone wins less often than all three for a very good player (67% and 88%); for an average one it is too close to tell (33% and 38%). Against the first one the vines or the truck alone are as good as all three.
- However little health is left, they can still be used.

Not proven by any of it: how it feels to a real person. The simulated players are not people.

Update this list when you have results.

## Rules

- **Test in a copy, not in the project folder.** The Unity editor may be open there, and two Unitys can't share a folder. Never copy anything back.
- Use exactly the Unity version in `ProjectSettings/ProjectVersion.txt`.
- **At most about 80 fight tests per run, and one run at a time.** Every loaded fight leaves about 75 MB in the test runner. Two runs of 200 tests filled 30 GB of memory. With 8 GB free, about 40 per run is right (it peaks near 6 GB). `MAttackTests` has 106: split it by test name, `MAttackTests.TheDrawing;MAttackTests.NoEndlessStun;...`.
- Fights run at normal speed, so tests are slow. That is not a hang.
- Compare failures **by name** with the list below, not by count.
- Don't change a test only to make it pass. First find out whether the game or the test is wrong, for example by running it on an older commit.

## Run tests (Windows PowerShell)

Set the three paths. Keep the copy's path short. It needs about 5 GB.

```powershell
$project = 'C:\path\to\CyberNet.exe'
$copy    = 'C:\cntest'
$unity   = 'C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe'
```

Make or refresh the copy. `/MIR` deletes whatever else is in `$copy`, so use a folder of its own. `Library` is only needed the first time, and only saves a long import.

```powershell
foreach ($d in 'Assets', 'Packages', 'ProjectSettings') { robocopy "$project\$d" "$copy\$d" /MIR /MT:16 /NFL /NDL /NJH /NJS /NP }
if (-not (Test-Path "$copy\Library")) { robocopy "$project\Library" "$copy\Library" /E /MT:16 /NFL /NDL /NJH /NJS /NP }
```

A function that runs some classes or single tests and lists only failures that are not known:

```powershell
function Invoke-GameTest([string]$Tests, [string]$Name) {
    $xml = "$copy\$Name.xml"; $log = "$copy\$Name.log"
    if (Test-Path $xml) { throw "$xml exists: choose another name" }
    $p = Start-Process $unity -PassThru -ArgumentList '-batchmode', '-projectPath', "`"$copy`"", '-logFile', "`"$log`"",
        '-runTests', '-testPlatform', 'PlayMode', '-testResults', "`"$xml`"", '-testFilter', "`"$Tests`""
    $p.PriorityClass = 'BelowNormal'
    $p.WaitForExit()
    if (-not (Test-Path $xml)) { Select-String $log -Pattern 'error CS|another Unity|Aborting' | Select-Object -First 5; throw "No result, see $log" }
    $guide = [IO.File]::ReadAllText("$project\TESTING.md") -replace "`r", ''
    $known = ($guide -split '<!-- known -->')[-1] -split "`n"
    $run = ([xml][IO.File]::ReadAllText($xml)).'test-run'
    "$Name`: $($run.total) tests, $($run.passed) passed, $($run.failed) failed"
    foreach ($t in ([xml][IO.File]::ReadAllText($xml)).SelectNodes('//test-case[@result="Failed"]')) {
        if ($known -notcontains $t.fullname) { "NEW: $($t.fullname)`n     $($t.failure.message.InnerText.Trim())" }
    }
}
```

```powershell
Invoke-GameTest 'HarpoonTests' 'harpoon1'
Invoke-GameTest 'ResponsivenessTests;AwkwardMomentsTests' 'small1'
Invoke-GameTest 'MAttackTests' 'mattacks1'
```

Exit code 2 only means that some test failed. Tests save pictures if the environment variable `CYBERNET_SHOT_DIR` names a folder.

## Which tests cover what

| Changed | Run |
|---|---|
| Vines, truck, health costs, M and its directions | `MAttackTests`, `HarpoonTests`, `ResponsivenessTests`, `TouchFightTests` |
| States or the simulation (`Assets/Darklings/Scripts/SimulationScripts`) | also `AwkwardMomentsTests`, `LongFightTests`, `ShortKnockdownTests`, `ThrowBreakTests`, `FightSpeedTests` |
| Bots | `BotLevelTests`, `BotAbilitiesTests`, `ThrowBreakTests` |
| Fireball, uppercut, supers | `FireballPowerTests`, `UppercutFightTests`, `SuperUppercutTests`, `SuperCancelTests` |
| Animations and poses | `AttackAnimationTests`, `SmoothDrawingTests` |
| Touch controls | `TouchFightTests`, `TouchGameTests`, `TouchLayoutTests` |
| Level, scenes, score | `PlatformerTests`, `FightSpaceSceneTests`, `ScoreTests` |
| `Assets/Examples` (suggestions, not part of the game) | `CyberNetExamples.Tests.*`, in `Assets/Examples/Tests`; `PhoneTests` for everything a finger sees |

They are in `Assets/Tests/PlayMode`. Fight tests derive from `FightTestBase`: a real fight, a virtual keyboard, the CPU switched off.

## Check by playing

Open `Assets/Scenes/FightSpace.unity` and press Play. Forward is towards the opponent. On a phone M is the AI button and the direction is the stick.

| Input | Expect |
|---|---|
| M alone | Vines hit 12 frames after the button and hold him 90 frames (1.5 s), no damage. Costs 300 (3% of full health). Cooldown 3 s |
| M, he blocks (standing, low or in the air) | No stun |
| M, he dashes, jumps low or hangs on the Harpoon | Caught, dragged to the floor, held 90 frames |
| back + M | Red warning, then a truck about 44 frames after the button. 3000 damage (30% of full health), 750 through a standing block. Costs 1400 (14%). Cooldown 8 s |
| back + M, he dashes away as it falls | No damage |
| forward + M | Harpoon: 450 damage, pulls him in. Costs 400 (4% of full health). Cooldown 1.5 s |
| forward + M, M while he is pulled, back + M | A combo: costs 2100, does about 3470. None of them works again right after it |
| Any of them with little health left | Costs less: never more than 30% of what is left |
| K again and again | The opponent blocks it more and more often |
| M with one point of health, or too early | "NOT ENOUGH HEALTH" or "... NOT READY"; nothing is paid |

Also try both sides of the opponent, the wall, being hit during the cast, and a knockout in the middle. Nobody may stay stuck, and nothing may be left in the next round.

Values: `Assets/Powers/VineTrap.asset`, `Truck.asset`, `Harpoon.asset`; the opponents: `Assets/Scripts/Battle/BotLevel.cs`. 60 frames are one second. To see what other values do to the win rates: `Obsidian/Tools/Balance`.

## Known failures

These 53 failed before the vines and the truck too. Fixing them is open work; remove a name once it passes.

```text
<!-- known -->
AttackAnimationTests.Cyborg_ShowsHisOwnClips("2H")
AttackAnimationTests.Cyborg_ShowsHisOwnClips("2L")
AttackAnimationTests.Cyborg_ShowsHisOwnClips("2M")
AttackAnimationTests.HitInTheMiddleOfAnAttack_ShowsTheHitAtOnce_ThenStands
AttackAnimationTests.KnockedOutInTheMiddleOfAnAttack_FallsDown
AwkwardMomentsTests.AnyButtons_NeverGetAnyoneStuck_AndNothingJumps(1)
AwkwardMomentsTests.AnyButtons_NeverGetAnyoneStuck_AndNothingJumps(2)
AwkwardMomentsTests.AnyButtons_NeverGetAnyoneStuck_AndNothingJumps(3)
PlatformerTests.FallingIntoAPit_StartsThePartOver
PlatformerTests.ReachingTheEnemy_HidesThePlatformer_AndStartsTheFight
ShortKnockdownTests.AgainstTheCpu_EveryHitEndsTheSameWay
ShortKnockdownTests.AtTheWall_DropsDownTheWall(SuperFireball,-1)
ShortKnockdownTests.AtTheWall_DropsDownTheWall(SuperFireball,1)
ShortKnockdownTests.AtTheWall_DropsDownTheWall(SuperUppercut,-1)
ShortKnockdownTests.AtTheWall_DropsDownTheWall(SuperUppercut,1)
ShortKnockdownTests.AtTheWall_DropsDownTheWall(Uppercut,-1)
ShortKnockdownTests.AtTheWall_DropsDownTheWall(Uppercut,1)
ShortKnockdownTests.DownedOrGettingUp_CannotBeHit_AndIsNotHeldDown
ShortKnockdownTests.HitAgainWhileFalling_IsJuggledAsBefore_AndNeverGetsStuck(SuperFireball)
ShortKnockdownTests.HitAgainWhileFalling_IsJuggledAsBefore_AndNeverGetsStuck(SuperUppercut)
ShortKnockdownTests.HitAgainWhileFalling_IsJuggledAsBefore_AndNeverGetsStuck(Uppercut)
ShortKnockdownTests.HitInTheAir_FallsNaturally_OntoTheBack(SuperFireball)
ShortKnockdownTests.HitInTheAir_FallsNaturally_OntoTheBack(SuperUppercut)
ShortKnockdownTests.HitInTheAir_FallsNaturally_OntoTheBack(Uppercut)
ShortKnockdownTests.KnockedOut_StaysOnTheBack_UntilTheNextRound(SuperFireball)
ShortKnockdownTests.KnockedOut_StaysOnTheBack_UntilTheNextRound(SuperUppercut)
ShortKnockdownTests.KnockedOut_StaysOnTheBack_UntilTheNextRound(Uppercut)
ShortKnockdownTests.PopsUp_LandsOnTheBack_AndGetsUp(SuperFireball,-1)
ShortKnockdownTests.PopsUp_LandsOnTheBack_AndGetsUp(SuperFireball,1)
ShortKnockdownTests.PopsUp_LandsOnTheBack_AndGetsUp(SuperUppercut,-1)
ShortKnockdownTests.PopsUp_LandsOnTheBack_AndGetsUp(SuperUppercut,1)
ShortKnockdownTests.PopsUp_LandsOnTheBack_AndGetsUp(Uppercut,-1)
ShortKnockdownTests.PopsUp_LandsOnTheBack_AndGetsUp(Uppercut,1)
SmoothDrawingTests.Fighting_GoesOverSmoothly_WhateverHappens
SmoothDrawingTests.Knockback_SlowsDownEvenly_AndGoesAsFarAsBefore(True)
SmoothDrawingTests.Moving_GoesOverSmoothly_FromEveryPoseToTheNext
SuperCancelTests.BlockedUppercut_CancelsIntoTheSuperFireball_AndHeIsFreeFirst
SuperCancelTests.Uppercut_ThatConnects_CancelsIntoTheSuperUppercut("blocked",False)
SuperCancelTests.Uppercut_ThatConnects_CancelsIntoTheSuperUppercut("blocked",True)
SuperUppercutTests.Blocked_OnlyChips_CostsTheBar_AndIsPunishable
SuperUppercutTests.BothFightersStayOnTheScreen_ClearOfTheHud("air")
SuperUppercutTests.BothFightersStayOnTheScreen_ClearOfTheHud("far")
SuperUppercutTests.BothFightersStayOnTheScreen_ClearOfTheHud("open")
SuperUppercutTests.BothFightersStayOnTheScreen_ClearOfTheHud("villain at the wall")
SuperUppercutTests.BothFightersStayOnTheScreen_ClearOfTheHud("wall")
SuperUppercutTests.KnocksOut_OnTheScreen_AndTheNextRoundStarts
SuperUppercutTests.OnAnotherScreenShape_StaysBelowTheHud
UppercutFightTests.AtRange_Whiffs_AndLeavesHimOpen
UppercutFightTests.BetweenTwoUppercuts_TheOpponentGetsAMoment(SuperUppercut,"blocked")
UppercutFightTests.BetweenTwoUppercuts_TheOpponentGetsAMoment(Uppercut,"blocked")
UppercutFightTests.Blocked_OnlyChips_AndCannotBeCancelledToSafety
UppercutFightTests.UpClose_HitsOnce_KnocksBackAndDown_AndTheOpponentRecovers(-1)
UppercutFightTests.UpClose_HitsOnce_KnocksBackAndDown_AndTheOpponentRecovers(1)
```
