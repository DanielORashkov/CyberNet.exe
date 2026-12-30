---
title: "Bars and buttons"
date: 2026-12-30
tags: [cybernet, game, hud, ui, touch]
---

# Bars and buttons

Everything drawn over the picture has one look: night blue inside, neon outlines, corners cut in steps like big pixels. Colours and font: `Assets/Resources/TouchLook.asset`.

**Rule from the user (2026-12-30): no text above the characters.** The names of the animations ("Idle", "5H") that used to float there are gone.

## The fight
`FightHud` draws it, the same on a computer and on a phone.

| What | Shows |
|---|---|
| Face | head of his standing picture; red for a moment when he loses health. Pink frame = player, cyan = opponent |
| Health | green, orange below 25%. What was just lost stays white for half a second. Blinks red when an attack on M is paid or refused |
| Burst (star icon) | yellow, flashes when it is ready |
| Super (bolt icon) | purple, a notch between two bars |
| Diamonds | rounds won |
| Clock | pulses red in the last ten seconds |
| Beside the bars | hits in a row, and short messages: PUNISH, KNOCKDOWN, NOT ENOUGH HEALTH, ... NOT READY |

- **Computer only:** bottom left, the three attacks on M with their picture, the key and the direction to hold. The arrows turn when the fighters change sides. The box fills up while the attack is not ready.
- The scene's own bars and the Darklings ones still exist and decide how full everything is. They are only not drawn.
- **At the bottom** (a computer's super bar; burst and super of a phone held sideways) they are big on purpose: the user asked for it on 2026-12-31.
- Places: a phone's are in `TouchLayout`, a computer's in `FightHud.ArrangeForAComputer`.

## The phone's buttons
`TouchView` draws them. Each has a picture and its name.

| Button | Picture | Colour |
|---|---|---|
| Light, Medium, Heavy | fist, boot, fist with an impact | blue, yellow, red |
| Grab | open hand | white |
| Super | lightning | purple when it can be paid |
| Burst | explosion | yellow, fills up |
| AI | **the attack that would come out now**: vines, harpoon towards him, truck away from him | red, fills up while not ready |

## Icons
16 x 16 pixels, drawn with letters in `HudIcons.cs` (`#` colour, `+` shadow). To change one, move the letters.

## Menus
`MenuLook` recolours the Darklings menus (pause, options, end of the match) and the announcements. Their places and what they do stay as they were.

## The web page
`Assets/WebGLTemplates/CyberNet`: on a computer the game is as big as the window allows, up to 1280 wide. Phones: `TemplateData/touch.css`.

Related: [Controls](Controls.md), [Code map](../Code/Code%20map.md), [Level and rounds](Level%20and%20rounds.md)
