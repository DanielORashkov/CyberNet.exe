---
title: "CyberNet.exe brain"
date: 2026-12-27
tags: [cybernet, index]
---

# CyberNet.exe brain

Claude's memory of the CyberNet.exe project. Start here, then open only the note you need. Numbers here are a snapshot: the code and the Inspector win when they differ.

**In one paragraph:** a Unity 6.3 2D fighting game built on the Darklings framework. A Biker (the player) runs through a short platformer, touches an enemy, fights him in a best-of-three, wins, and goes on to a second, harder enemy. It runs in the browser, also on phones with touch.

- Project: `E:\CyberNet.exe` (branch `main`)
- This vault: written in `E:\Obsidian\CyberNet.exe`, with a copy in the repo folder `Obsidian/`
- GitHub (public): <https://github.com/DanielORashkov/CyberNet.exe>
- Play it: <https://danielorashkov.github.io/CyberNet.exe/>

## Read first
- [Rules from the user](Workflow/Rules%20from%20the%20user.md): before doing anything at all
- [Current state](Log/Current%20state.md): what is committed, what is online, what comes next

## Game
- [Controls](Game/Controls.md): when keys, touch buttons or motions are involved
- [Moves and powers](Game/Moves%20and%20powers.md): for costs, ranges and damage
- [Harpoon and M attacks](Game/Harpoon%20and%20M%20attacks.md): before adding or changing an attack on M
- [Opponents](Game/Opponents.md): for bot difficulty and behaviour
- [Level and rounds](Game/Level%20and%20rounds.md): for the platformer, fight order and score
- [Bars and buttons](Game/Bars%20and%20buttons.md): before changing anything drawn over the picture: bars, icons, menus, colours

## Code
- [Code map](Code/Code%20map.md): to find where something lives
- [Fight simulation](Code/Fight%20simulation.md): before touching states, hits or timing
- [How to add an M attack](Code/How%20to%20add%20an%20M%20attack.md): the steps, in order
- [Gotchas](Code/Gotchas.md): when something behaves strangely

## Workflow
- [Testing](Workflow/Testing.md): how to run tests, and which ones are known to fail
- [Building and publishing](Workflow/Building%20and%20publishing.md): to put it online
- [Tools](Tools/README.md): saved scripts for tests and for playing the game automatically

## Log
- [Decisions](Log/Decisions.md): why things are the way they are
- [Project history](Log/Project%20history.md): what was built when
