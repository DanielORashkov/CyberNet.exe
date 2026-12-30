---
title: "Code map"
date: 2026-12-30
tags: [cybernet, code]
---

# Code map

| Where | What |
|---|---|
| `Assets/Darklings/Scripts` | the Darklings framework (assembly `Scripts`): simulation, states, UI, CPU |
| `Assets/Scripts` | our code (assembly `CyberNet`, uses `Scripts`, never the other way round) |
| `.../Battle` | dressing the fight: `CyberNetBattleLoader`, `FighterSkin`, `FighterAnimation`, `FighterPose`, `BotLevel` |
| `.../Powers` | `PowerItem` and subclasses, `PowerUser`, `MotionInputReader`, `HealthPower` (base of the attacks on M), `BotAbilities`, defences, drawings (`HarpoonLine`, `VineView`, `TruckView`, `EffectArt`) |
| `.../Platformer` | `PlatformerLevel`, `ScreenFade` |
| `.../Hud` | everything over the picture: `FightHud` (bars, faces, clock, hits, messages), `HudIcons`, `MenuLook`, and the shapes `PixelShape` and `PixelBar`. See [Bars and buttons](../Game/Bars%20and%20buttons.md) |
| `.../Touch` | layout, drawn buttons, stick and cameras for phones |
| `Assets/Powers` | values of the powers |
| `Assets/Snimki/1 Biker`, `3 Cyborg` | sprites and `FighterSheet` assets (one clip per move) |
| `Assets/Tests/PlayMode` | tests |
| `Assets/Editor/WebBuild.cs` | the browser build |

**Entry points**
- Keys to powers: `PowerUser.Update` → `HandleButton` → `PowerItem.TryActivate`
- Powers the villain has: the `PowerInventory` list in FightSpace
- One fight frame: `GameManager.RunFrames` → `GameSimulation.Update` → `PlayerLogic`
- Rounds, score, menus: `GameplayManager`

Unity 6000.3.11f1, URP 17.3, Input System 1.19, Cinemachine 2.10, uGUI.

Related: [Fight simulation](Fight%20simulation.md), [Gotchas](Gotchas.md)
