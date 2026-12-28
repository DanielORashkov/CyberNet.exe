---
title: "Tools"
date: 2026-12-28
tags: [cybernet, tools]
---

# Tools

Copies of working scripts from 2026-12-26. They contain paths of an old temporary folder: adapt `S=` and `W:` before use.

| File | For |
|---|---|
| `unity.ps1`, `tests.sh`, `push.sh` | batch-mode Unity, running tests, mirroring `Assets` into a copy |
| `phone.py` | hidden browser with phone emulation, touch, keys, screenshots |
| `play.py`, `touchplay.py`, `tour.py` | walking through the level, fingers, dialogue |
| `twofights.py`, `harpoonplay.py`, `forwardplay.py` | playing both fights and checking the Harpoon |
| `mplay.py` | plays all three M attacks with real keys or fingers, measures stun, damage and costs, takes pictures |
| `effect_art.py` | draws `VineTrap.png` and `Truck.png` |
| `publiccheck2.py`, `hservep2.py` | checking a build or the public page |
| [`Balance/`](Balance/README.md) | plays hundreds of whole fights without drawing them and counts who wins: for every change of values |
| `Probe.cs`, `probe.jslib` | lets scripts read the game's state. Only for trial builds in a copy, **never in the project** |

Related: [Testing](../Workflow/Testing.md), [Building and publishing](../Workflow/Building%20and%20publishing.md)
