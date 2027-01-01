# Testing — Local runs and CI

This document explains how to compile the project and run Unity Test Runner tests locally and in CI, how to build and
smoke-test the game, how to rebuild generated files, and how to test by hand. What a test checks is in the test itself
(its name and its class's summary), and what the game does is in [DESIGN.md](../DESIGN.md) (rule T6 in
[CodingRules.md](CodingRules.md)).

Local test runner helper

At the repository root there is a PowerShell script `run-unity.ps1` which can be used to force a Unity script compile or run EditMode/PlayMode tests.

Examples (PowerShell):

- Force a compile (no tests):

```powershell
.\run-unity.ps1
```

- Run EditMode tests:

```powershell
.\run-unity.ps1 -RunEditModeTests
```

- Run both EditMode and PlayMode tests (runs EditMode then PlayMode):

```powershell
.\run-unity.ps1 -RunEditModeTests -RunPlayModeTests
```

By default the script attempts to detect the Unity executable via the `UNITY_PATH` environment variable, or by reading `ProjectSettings/ProjectVersion.txt` and probing common install locations. You can also pass `-UnityPath` to the script to point to the editor directly.

Output

Test results and logs are written to the `TestResults/` directory (git-ignored): XML result files,
`unity.log` for compile-only runs, and `unity-EditMode.log` / `unity-PlayMode.log` for test runs.
The script prints a pass/fail summary per platform and returns a non-zero exit code when Unity fails,
any test fails, or a run produces no results file (usually a compile error — check the log).

Notes on how the script drives Unity (both were bugs before M1, and made every run "pass" silently):

- `Unity.exe` is a GUI-subsystem program, so PowerShell's `&` does not wait for it. The script uses
  `Start-Process` and waits for the exit code, up to `-TimeoutSeconds` (default 600).
- Test runs must **not** pass `-quit`: Unity then quits before the test runner starts.

## Playtest build (#31)

```powershell
.\run-unity.ps1 -Build                                        # build, smoke test, zip
.\run-unity.ps1 -RunEditModeTests -RunPlayModeTests -Build    # tests first; builds only if they pass
```

`-Build` checks that Windows Build Support (Mono) is installed for the project's editor version (it stops with how to
add it in Unity Hub if not), then runs `RpgGame.Editor.BuildScript.BuildWindowsFromCommandLine` (`Assets/_Project/Editor/BuildScript.cs`;
also **RpgGame → Build Windows Release** in the editor). That makes a Windows 64-bit **release** build of FirstCase in
a fresh folder `Builds\staging\<commit>-<time>\rpg-game-<VERSION>-win64\` (git-ignored; decision `fresh-build-folder`), with the version `<VERSION>+<short commit>` and `HOW-TO-PLAY.txt` next
to the exe; log in `TestResults\unity-build.log` (`-BuildTimeoutSeconds`, default 3600).

**Smoke test:** the script then starts the built exe with `-batchmode -nographics -smoketest` (`SmokeTest.cs`): it loads
FirstCase, checks that the case, the player and the first screen are there, that it is a release build with no debug
panel, that no playtest log was started and that nothing logged an error, writes `[Smoke] OK` (or `[Smoke] FAIL: why`)
to `TestResults\smoke.log` and quits with exit code 0 (or 1). Only then is the folder zipped to
`Builds\rpg-game-<VERSION>-win64.zip`. Publishing it is in [Releasing.md](Releasing.md).

**Smoke flags, to test the built game by hand.** To see what the built game shows at full screen (it also works while
the desktop is locked), run it with graphics: `rpg-game.exe -smoketest -smoketest-screenshot C:\path\shot.png -logFile smoke.log`:
the same checks, then a screenshot from inside the game (its first screen, at the size and full-screen mode it started
in), then it quits. Add these to show something else first:

- `-smoketest-talk Hollen -smoketest-choose "Look him over"`: answers the first screen with the log off and shows that
  conversation (`035-Dialogue.png`, `039-DialogueTitle.png`).
- `-smoketest-use Study_Desk -smoketest-choose "Look|Examine the bottle"`: walks to an object, opens its window and does
  those actions in order (`036-ObjectWindow.png`).
- `-smoketest-intro 5`: answers the first screen with the log off and shows that intro screen (5 is the controls:
  `036-Controls.png`).
- `-smoketest-walk -3.2,-1.2`: walks the player to that x,z first (the study with both windowsills: `037-Windowsills.png`).
- `-smoketest-ending "hollen;firing=triggered;school=life;target=aldric;cause=weakness"`: closes the case with that
  answer and shows the ending (`040-Ending.png`).
- `-smoketest-exit`: then presses the ending's Exit; the game must quit by itself within 10 s, otherwise it logs
  `[Smoke] FAIL` and quits with 1.
- `-smoketest-journal`: opens the journal's notes last (with `-smoketest-talk`: the entries as cards to drag,
  `040-JournalDrag.png`).
- `-smoketest-log-on`: answers the first screen with the log on (decision `logs-next-to-game` says where it goes).
- `-smoketest-throw`: throws one exception nothing catches, which must show in that log (the smoke test doesn't count it
  as a failure).

**The first screen and the intro in the editor:** `PlaytestConsentUi` and `IntroScreensUi` show only in a built game
(not in the editor, not in batch mode, not after "Start again"). To see them in the editor, set
`PlaytestConsentUi.ShowInEditor = true` before the scene starts (the PlayMode `PlaytestConsentTests` do). Editor play
never writes a playtest log. The smoke test's `-smoketest-talk/-walk/-use` answer the first screen and skip the intro.

## Rebuilding the FirstCase scene

`Assets/_Project/Scenes/FirstCase.unity` holds the layout, placed by hand (decision `scene-owns-layout`, #52; how to
edit it: [LevelDesign.md](LevelDesign.md)). `Assets/_Project/Editor/FirstCaseSceneBuilder.cs` updates its generated
parts: it opens the saved scene, replaces the roots listed in `FirstCaseSceneBuilder.GeneratedRoots` (the UI, the case
and dialogue runners, the playtest recorder), connects the Player to them, redraws the clock face from the
`stopped_clock` clue, rebakes the NavMesh and regenerates the placeholder materials. Everything else in the scene stays
as it is. It stops if the scene file is missing (restore it from git), and never discards unsaved changes: the editor
offers to save them or cancel, batch mode stops with an error.
In the editor: **RpgGame → Rebuild FirstCase Scene**. From the command line:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe' -batchmode -nographics -projectPath . `
  -executeMethod RpgGame.Editor.FirstCaseSceneBuilder.BuildFromCommandLine -logFile TestResults\build-scene.log
```

(As above, `&` returns before Unity finishes — wait for the Unity process to exit before running tests.)

**After a pull that changes the scene, reopen it.** If the Unity editor is open on `FirstCase` when a pull changes `FirstCase.unity`, the editor imports the new file but keeps playing the scene it has in memory (after a script reload it is restored from `Temp/__Backupscenes`). New code then runs against the old scene. In PR #23 that showed only the dialogue's option buttons and no text. Fix: **File > Open Scene > Assets/_Project/Scenes/FirstCase.unity**, and choose **Don't Save** if asked (saving would write the old scene over the new one). **RpgGame > Rebuild FirstCase Scene** also works, unless it asks to save: then choose **Cancel** and reopen the scene
instead, for the same reason. `DialogueUi` logs an error naming this fix when its scene is out of date.

## Case report (#66)

**Tools → Case Report** opens a case's report in the editor: the clue map, where each clue is found, who claims what,
the facts, the endings and the checks. **Export to HTML** saves it as one page for someone without Unity. The tool is
in `Assets/CaseEditor` (decision `case-tool-apart`); this game's data reaches it through
`Assets/_Project/Editor/CaseReportSource.cs`. The checks also run in the EditMode tests, and
`CaseReportTests` writes the first case's report to `TestResults/CaseReport-stopped_clock.html` on every run.
The clue map reads **Supported By** on each suspect and method option of the case asset.

The **Graph** tab (#70) and the export's Graph section draw the case's evidence flow; `CaseGraphTests` (in
`Assets/CaseEditor/Tests`) checks its layout and "what if missed". The export re-runs reachability in the page from the
conditions C# writes into it; if the page ever finds different clues than C#, it shows a red warning line above the graph.
A screenshot of the window needs a normal editor (batch mode shows no windows); it opens, captures and quits:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe' -projectPath . -executeMethod CaseEditor.CaseReportCapture.FromCommandLine `
  -captureTab Graph -captureFile TestResults\070-CaseGraph.png -logFile TestResults\capture.log
```

Add `-captureMiss p:Desk -captureSkillOff Medicine` for a "what if", or `-captureSelect "k:Which school of magic? Life"` to select a node (its panel lists its check results). It reads the window's own buffer, not the
screen, so nothing else on the desktop gets into the picture (the window still opens for a moment). As above, `&`
returns before Unity finishes.

## Debug panel (development builds and the editor)

The **Debug (F4)** button under the Journal button (top right), or **F4**, opens and collapses the Debug panel
(decision `debug-panel`). It has one labelled section per thing it debugs:

- **Skills**: Arcane Sense and Medicine, trained or untrained (decision `skills-start-trained`). Shortcuts **F1** and **F2**.
- **Ids**: the debug view of ids. Shortcut **F3**. When on, the journal shows each topic's id before its title and each
  line's id before the line (a skill finding on an observation or statement is `<clue>.finding`); the topic id is also
  what a dragged entry presents. The Conversations tab and the dialogue history show each line's Yarn line id; choices
  have one too, and presenting shows `present:<topic>`. Each "noted" link shows the topic and lines it opens
  ("(noted in journal) → mira_night_before_last/mira_lost_time"). To start a scene with it on, tick **Show Ids** on
  `DebugSkillToggle` (JournalUI › Debug).
- **Version** (#31): the game's version (`VERSION`, plus `+<commit>` in a build; see [Releasing.md](Releasing.md)).
- **Case** (M5): collapsed by default; **Show case state** expands it. It shows what is picked on the Close the case
  panel (culprit and each part of the method) and the ending it leads to ("→ ending: right (Right)"), and
  **Open Close the case** opens the panel straight away.

- **Language** (#43): the next language and the other gender, unfinished languages included; the case starts again. See
  [Localization.md](Localization.md).

The shortcuts work while the panel is collapsed. To start with the panel open, tick **Open At Start** on `DebugPanel`.
To add a section, call `DebugSection(body, "…")` in `BuildDebugPanel` (`FirstCaseSceneBuilder.DebugPanel.cs`) and add its controls there.
In a release build the whole panel, its button and its keys are switched off when the scene starts, and ids stay hidden.

## Play-mode screenshots

`ScreenshotCapture` is an `[Explicit]` PlayMode fixture: normal runs skip it. Each method sets up a moment (its summary says
which) and writes PNGs to `TestResults/Screenshots/`:

| Method | Writes |
|---|---|
| `CaptureFirstCaseInPlayMode` | `FirstCase-play.png` (`M1-FirstCase.png` in `Docs/screenshots/`) |
| `CaptureInteractInPlayMode` | `M2-Interact.png` |
| `CaptureArtInPlayMode` | `011-FirstCase-art.png` |
| `CaptureJournalInPlayMode` | `M3-Journal.png` |
| `CaptureDialogueInPlayMode` | `M4-Dialogue.png`, `M4-Conversations.png` |
| `CaptureDialogueAtCommonSizes` | `M4-Dialogue-<width>x<height>.png` |
| `CaptureDebugInPlayMode` | `024-Debug.png` |
| `CapturePresentInPlayMode` | `024-Present.png` |
| `CaptureTopicsInPlayMode` | `029-Topics.png` |
| `CaptureRugInPlayMode` | `030-Rug.png` |
| `CaptureDeskMenuInPlayMode` | `033-DeskMenu.png` |
| `CaptureCloseCaseInPlayMode` | `M5-CloseCase.png`, `M5-Ending.png` |
| `CapturePlaytestFirstScreenInPlayMode` | `031-FirstScreen.png` |
| `CaptureIntroScreensInPlayMode` | `036-Intro-1.png` … `036-Intro-5.png`, and each at 1280×720 (`036-Intro-1-1280x720.png` …) |
| `CaptureCzechInPlayMode` | `043-Czech-FirstScreen.png`, `043-Czech-Conversation.png` |
| `CaptureTracesInPlayMode` | `008-Study.png`, `008-StudyRugLifted.png`, `008-Kitchen.png`, `008-Yard.png` |

Copy the ones you want to `Docs/screenshots/`. Overlay UI doesn't render into a RenderTexture, so a capture switches
the UI canvas to Screen Space – Camera for the shot. It needs a graphics device, so run it without `-nographics`:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe' -batchmode -projectPath . -runTests `
  -testPlatform PlayMode -testFilter RpgGame.Tests.PlayMode.ScreenshotCapture `
  -testResults TestResults\screenshot.xml -logFile TestResults\screenshot.log
```

## Placeholder art prefabs (KayKit)

The KayKit models live in `Assets/ThirdParty/KayKit/<Pack>/` (Git LFS; see `CREDITS.md`). Their import settings,
atlas materials, the characters' Idle/Run Animator Controllers, the generated low (cutaway) wall (`Assets/_Project/Art/Characters/`) and the prefabs in
`Assets/_Project/Prefabs/` are generated by `Assets/_Project/Editor/PlaceholderArtBuilder.cs`.
In the editor: **RpgGame → Rebuild Placeholder Art Prefabs**. From the command line:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe' -batchmode -nographics -projectPath . `
  -executeMethod RpgGame.Editor.PlaceholderArtBuilder.BuildFromCommandLine -logFile TestResults\build-art.log
```

### Lineup screenshot

**RpgGame → Render Placeholder Art Lineup** renders all prefabs side by side to
`Docs/screenshots/011-KayKit-lineup.png`, using a temporary scene that is never saved. It needs a graphics device,
so from the command line leave out `-nographics`:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe' -batchmode -projectPath . `
  -executeMethod RpgGame.Editor.PlaceholderArtLineup.RenderFromCommandLine -logFile TestResults\lineup.log
```

## Dialogue (Yarn Spinner)

Mira's and Hollen's dialogue is in `Assets/_Project/Dialogue/*.yarn`, compiled by `FirstCase.yarnproject`. The case bridge
(`add_clue`, `has_clue`, `has_finding`, `skill`, `finding`, `fact`, `fact_time`, `presented`) is registered at runtime by `DialogueBridge`;
Yarn learns their types from `Assets/_Project/Dialogue/CaseBridge.ysls.json`, so **a new or changed bridge function must be added there too**
(otherwise inline ones like `{fact_time("...")}` fail with "Can't determine the type of the expression").
