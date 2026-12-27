# Testing CyberNet.exe

For anyone, person or AI agent, who checks this project without knowing its history. Written 2026-12-27, together with the Vine Trap and the Truck.

## Start here: what is still unchecked

1. **`HarpoonTests`** (79 tests, about 22 min). No saved result since the Harpoon began to share code with the vines (`State.cs`, `HookedState.cs`, `HealthPower.cs`, `PowerUser.cs`). In play it worked.
2. **`MAttackTests`** (about 30 min): never finished in one go in its final form. Every case has passed at some point.
3. **`ResponsivenessTests`** (6 min) and **`AwkwardMomentsTests`** (3 min): not finished on the final code.
4. Never checked: a real phone, and how anything sounds.

All other classes were run on the final code; only the known failures below came up. Update this list when you have results.

## Rules

- **Test in a copy, not in the project folder.** The Unity editor may be open there, and two Unitys can't share a folder. Never copy anything back.
- Use exactly the Unity version in `ProjectSettings/ProjectVersion.txt`.
- **At most about 80 fight tests per run, and one run at a time.** Every loaded fight leaves about 75 MB in the test runner. Two runs of 200 tests filled 30 GB of memory.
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
| States or the simulation (`Assets/Darklings/Scripts/SimulationScripts`) | also `AwkwardMomentsTests`, `ShortKnockdownTests`, `ThrowBreakTests`, `FightSpeedTests` |
| Bots | `BotLevelTests`, `BotAbilitiesTests`, `ThrowBreakTests` |
| Fireball, uppercut, supers | `FireballPowerTests`, `UppercutFightTests`, `SuperUppercutTests`, `SuperCancelTests` |
| Animations and poses | `AttackAnimationTests`, `SmoothDrawingTests` |
| Touch controls | `TouchFightTests`, `TouchGameTests`, `TouchLayoutTests` |
| Level, scenes, score | `PlatformerTests`, `FightSpaceSceneTests`, `ScoreTests` |

They are in `Assets/Tests/PlayMode`. Fight tests derive from `FightTestBase`: a real fight, a virtual keyboard, the CPU switched off.

## Check by playing

Open `Assets/Scenes/FightSpace.unity` and press Play. Forward is towards the opponent. On a phone M is the AI button and the direction is the stick.

| Input | Expect |
|---|---|
| M alone | Vines hit 12 frames after the button and hold him 90 frames (1.5 s), no damage. Costs 1500 (15% of full health). Cooldown 3 s |
| M, he blocks (standing, low or in the air) | No stun |
| M, he dashes, jumps low or hangs on the Harpoon | Caught, dragged to the floor, held 90 frames |
| back + M | Red warning, then a truck about 44 frames after the button. 2500 damage (a quarter of full health), 625 through a standing block. Costs 3333. Cooldown 6 s |
| back + M, he dashes away as it falls | No damage |
| forward + M | Harpoon: 15% of *current* health, pulls him in |
| forward + M, M while he is pulled, back + M | A combo: costs 6333, does about 2600. None of them works again right after it |
| M with too little health, or too early | "NOT ENOUGH HEALTH" or "... NOT READY"; nothing is paid |

Also try both sides of the opponent, the wall, being hit during the cast, and a knockout in the middle. Nobody may stay stuck, and nothing may be left in the next round.

Values: `Assets/Powers/VineTrap.asset`, `Truck.asset`, `Harpoon.asset`. 60 frames are one second.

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
