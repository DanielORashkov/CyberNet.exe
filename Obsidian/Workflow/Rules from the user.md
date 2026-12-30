---
title: "Rules from the user"
date: 2026-12-30
tags: [cybernet, workflow, rules]
---

# Rules from the user

## Working on the project
- Work and commit directly on `main`. No feature branches unless asked.
- Commit, push and publish **only when asked**.
- Commit titles are in Bulgarian, meaningful, and say what changed for the player. Split unrelated work into separate commits, unless told otherwise (on 2026-12-26: "just make 1 commit").
- Never commit or unstage these files, they are left out on purpose:
  - `ProjectSettings/ShaderGraphSettings.asset` (only line endings)
  - the 75 staged files under `Assets/Snimki`
- `Assets/Scenes/FightSpace.unity` has Windows line endings. Keep edits to it small: the editor may be open.
- The vault has a copy in the repo (`Obsidian/`). Edit the original in `E:\Obsidian\CyberNet.exe`, then mirror it there. **The repo is public:** no email, user names, home folders or keys in any note or script.

## This vault
- Always update it when something changed: at least [Current state](../Log/Current%20state.md), plus every note the change touches (2026-12-30).
- Read it before working whenever the project is not fresh in memory: a new session, after a summary, or after a long break. Start with [INDEX](../INDEX.md).
- On a computer without the `E:` drive, the copy in the repo is the one to read and edit.

## The computer
- Do not drive the desktop or the Unity window. Hidden browsers and batch-mode Unity on a copy are fine.
- Use only Unity **6000.3.11f1** (`F:\Unity\6000.3.11f1`). Never launch 6000.6.9f1.
- Tests: on 2026-12-15 the user wanted to run them personally. On 2026-12-26 they asked for the Harpoon tests to be run. If unsure, run them only on a copy.

## Assets
- Use only the Craftpix Biker and Cyborg sheets, or original drawings. No Street Fighter sprites: the repo is public.
- `Assets/Snimki/SF3_Alex.png` and `.gif` (Street Fighter) are still in the repo from an early commit. Offered to delete them; not taken up.

## Answers
- Say plainly what was checked, what was not, and what failed.
- Do not repeat an offer the user has passed over.

Related: [Building and publishing](Building%20and%20publishing.md), [Testing](Testing.md), [Decisions](../Log/Decisions.md)
