---
title: "Building and publishing"
date: 2026-12-27
tags: [cybernet, workflow, web]
---

# Building and publishing

Only when the user says so ("put it online").

1. Mirror the project's `Assets` into the scratch copy. Make sure the debugging probe is **not** in it.
2. Build: Unity with `-quit -buildTarget WebGL -executeMethod WebBuild.Build`. Takes 8 to 25 minutes; output in `Builds/WebGL`. "Succeeded: 1 errors" in the log is normal.
3. Try exactly those files in a hidden browser.
4. Publish to the branch `gh-pages`: the build plus an empty `.nojekyll`, committed on top of `origin/gh-pages` with a separate git index, so the working folder is never touched. Use `core.autocrlf=false`.
5. Compare the sha256 of `WebGL.wasm.unityweb` and `WebGL.data.unityweb` at the public address with the local files. GitHub usually switches within a minute or two; caches last up to 10 minutes.
6. Play it from the public link.

**The examples** (`Assets/Examples`, only on the git branch `examples`) are published on `gh-pages` too, in the folder `examples`: build them with `ExamplesBuild.Web` (output `Builds/ExamplesWeb`) and replace only that folder. Publishing the game replaces everything else and leaves that folder alone.

The web template is `Assets/WebGLTemplates/CyberNet` (its own start screen for phones).

Related: [Testing](Testing.md), [Rules from the user](Rules%20from%20the%20user.md), [Current state](../Log/Current%20state.md)
