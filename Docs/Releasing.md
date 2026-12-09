# Releasing a playtest build

How a playable build is made, versioned and published (#31). The tester never needs Unity: they get a zip.

## Versions

- **Semantic versioning, pre-1.0.** The first playtest build is **0.1.0**; fixes after it are 0.1.1, 0.1.2, …;
  the next feature release is 0.2.0.
- **One source of truth: the [`VERSION`](../VERSION) file** at the repository root (just `0.1.0`).
  The build copies it into `PlayerSettings.bundleVersion` with the short commit hash as build metadata
  (`0.1.0+abc1234`; `0.1.0+abc1234.dirty` if tracked files had uncommitted changes), then sets ProjectSettings back to
  the plain number. `PlaytestBuildTests` (EditMode) fails if ProjectSettings and `VERSION` disagree.
- The version is shown on the game's first screen and in the debug panel's **Version** section (editor and
  development builds), written at the top of the playtest log and in HOW-TO-PLAY.txt, and used in the zip's name
  (`rpg-game-0.1.0-win64.zip`), the git tag (`v0.1.0`) and the GitHub Release.

## Steps

1. **Bump the version** (on a branch, in a PR): edit `VERSION`, and add a `## [x.y.z] - Unreleased` entry at the
   top of [`CHANGELOG.md`](../CHANGELOG.md) with what changed for players.
2. **Merge to main.**
3. **Build from a clean main:**
   ```powershell
   git switch main; git pull
   .\run-unity.ps1 -Build
   ```
   This checks that Windows Build Support is installed, makes a **release** build (no debug panel, no F1–F4) in
   a fresh folder under `Builds\staging\` (so a copy someone is playing never blocks a build; its path is in `Builds\last-build.txt`) with `HOW-TO-PLAY.txt` next to the exe, smoke-tests it (the exe starts in batch
   mode, loads FirstCase and quits cleanly; log in `TestResults\smoke.log`) and zips it to
   `Builds\rpg-game-<version>-win64.zip`. Add `-RunEditModeTests -RunPlayModeTests` to run the tests first.
4. **Play the zip** on a Windows machine: unzip it somewhere new, run `rpg-game.exe`, check the first screen
   (version, disclaimer, both answers), play through to an ending, and read the playtest log it wrote.
5. **Date the changelog entry** (`## [x.y.z] - 2026-12-10`), commit and push it to main, and build again
   (step 3), so the build's commit is the one that gets tagged.
6. **Publish** (owner's approval): `.\publish-release.ps1 -WhatIf` checks everything without changing anything;
   `.\publish-release.ps1` asks once more, then tags `v<version>` on HEAD, pushes the tag, and creates the GitHub
   Release with the zip and the changelog entry as its notes. The repository is public, so the release is too.

`Builds/` is git-ignored: the zip is only ever published through the GitHub Release.

## If the build says Windows Build Support is missing

`run-unity.ps1 -Build` stops before starting Unity if the editor version in `ProjectSettings/ProjectVersion.txt`
(6000.3.5f2) has no Windows player module. Add it in **Unity Hub > Installs > 6000.3.5f2 > (gear) Add modules >
Windows Build Support (Mono)** (IL2CPP instead if the project's Standalone scripting backend is ever switched to it),
then run the build again.

## Screen

The build starts as a borderless full-screen window at the display's native resolution; Alt+Enter switches to a
resizable window (`BuildScript.ApplyScreenDefaults`). Unity remembers the window per company and product in
`HKCU\Software\vomicz\rpg-game`; so that an old small window never sticks, the first launch of each version goes full
screen again (`DisplayDefaults`), unless `-screen-*` arguments are given. Every UI canvas scales with the screen from
1920×1080 with one text size (`UiStyle`), so text takes the same share of the screen at any resolution.

## The playtest log

When the tester chooses **Play with the log on**, the game writes a text file per run to a **`Game Logs`** folder
next to `rpg-game.exe` (owner, #8), made when the first log is written and only with the log on. If that folder can't
be written (the game unzipped under Program Files, a read-only folder), it falls back to
`%USERPROFILE%\AppData\LocalLow\<company>\<product>\playtest-logs\` (`vomicz\rpg-game`, from ProjectSettings) and
logs a warning (`PlaytestSession.ChooseFolder`). The first screen names the folder actually used: "the Game Logs
folder next to the game", or the full fallback path. HOW-TO-PLAY.txt is written at build time, so it names the usual
folder and says where the fallback is. The build's zip never contains a `Game Logs` folder: `run-unity.ps1` leaves it
out when it zips, and `publish-release.ps1` refuses a zip that has one, so a tester never gets someone else's logs.
The log holds the version, then one line per event with the local time and the time since the start: notes
added to the journal, object actions, conversations and the questions asked, presentations, opening and leaving the
Close the case panel, the final answer, the ending, "Start again" and quitting, and (owner, PR #40) every error or
exception inside the game, with its stack trace (each distinct one at most 20 times, then counted). The header names
Unity's own log of the run (Player.log), to match a crash the game couldn't record. The user folder is always written
as `%USERPROFILE%`. **Play with the log off** writes
nothing. Nothing is ever sent anywhere; the tester decides whether to send the file back. The text of the disclaimer
lives in `PlaytestConsent` and is used for both the first screen and HOW-TO-PLAY.txt, so a new kind of logged event
must be added there too.
