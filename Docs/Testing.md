# Testing — Local runs and CI

This document explains how to compile the project and run Unity Test Runner tests locally and in CI.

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
a fresh folder `Builds\staging\<commit>-<time>\rpg-game-<VERSION>-win64\` (git-ignored; earlier staging folders are removed unless a running copy has them open, so playing a build never blocks the next one), with the version `<VERSION>+<short commit>` and `HOW-TO-PLAY.txt` next
to the exe; log in `TestResults\unity-build.log` (`-BuildTimeoutSeconds`, default 3600).

**Smoke test:** the script then starts the built exe with `-batchmode -nographics -smoketest` (`SmokeTest.cs`): it loads
FirstCase, checks that the case, the player and the first screen are there, that it is a release build with no debug
panel, that no playtest log was started and that nothing logged an error, writes `[Smoke] OK` (or `[Smoke] FAIL: why`)
to `TestResults\smoke.log` and quits with exit code 0 (or 1). Only then is the folder zipped to
`Builds\rpg-game-<VERSION>-win64.zip`. Publishing it is in [Releasing.md](Releasing.md).

To see what the built game shows at full screen (it also works while the desktop is locked), run it with graphics:
`rpg-game.exe -smoketest -smoketest-screenshot C:\path\shot.png -logFile smoke.log`: the same checks, then a screenshot
from inside the game (its first screen, at the size and full-screen mode it started in), then it quits. Add `-smoketest-talk Hollen -smoketest-choose "Look him over"` to answer the first screen with the log off and show that conversation instead (bold names, italic narration: `035-Dialogue.png`; the person's name as the window's title: `039-DialogueTitle.png`). `-smoketest-use Study_Desk -smoketest-choose "Look|Examine the bottle"` walks to an object, opens its window and does those actions in order (`036-ObjectWindow.png`). `-smoketest-intro 5` answers the first screen with the log off and shows that intro screen (#36; 5 is the controls: `036-Controls.png`). `-smoketest-walk -3.2,-1.2` walks the player to that x,z first (the study with both windowsills: `037-Windowsills.png`). PR #40: `-smoketest-ending "hollen;firing=triggered;school=life;target=aldric;cause=weakness"` closes the case with that answer and shows the ending (`040-Ending.png`, with its Exit button); `-smoketest-exit` then presses Exit, and the game must quit by itself (Application.Quit) within 10 s, otherwise it logs `[Smoke] FAIL` and quits with 1; `-smoketest-journal` opens the journal's notes last (with `-smoketest-talk`: the entries as cards to drag, `040-JournalDrag.png`); `-smoketest-log-on` answers the first screen with the log on (in `Game Logs` next to the exe), and `-smoketest-throw` throws one exception nothing catches, which must show in that log (the smoke test doesn't count it as a failure). Text size (PR #34): `UiStyle.FontSize` is 20 at 1080p (was 24); paddings, gaps and button heights are laid out for 24 and scaled by `UiStyle.Px`/`UiStyle.Pad`, and `UiFitTests` (PlayMode) checks on every screen that every fixed-size button label fits on one line.

**First screen and playtest log:** `PlaytestConsentUi` shows only in a built game (not in the editor, not in batch mode,
not after "Start again"). To see it in the editor, set `PlaytestConsentUi.ShowInEditor = true` before the scene starts
(the PlayMode `PlaytestConsentTests` do). The log is written only after **Play with the log on**; editor play never
writes one. **Errors (owner, PR #40):** with the log on, every exception, error and failed assert Unity reports
(`Application.logMessageReceivedThreaded`, any thread) is its own entry: a timed first line with the scene, the time
since it loaded and the version, then the message and the stack trace indented, flushed to disk at once. The user
folder is written as `%USERPROFILE%` (the disclaimer promises nothing about the tester's computer). `ErrorRepeats` caps
it: each distinct error is written at most 20 times, then counted ("Error repeated: N more times, not written: …",
every 1000 repeats and when the game closes), and no more than 200 error entries in a run. A native crash can't be
caught: the header names Unity's own log of the run (`Application.consoleLogPath`, Player.log) to match it with.
`PlaytestBuildTests` checks an entry's format, the cap and the counts, and the user folder; `PlaytestErrorLogTests`
(PlayMode) that an exception thrown in an `Update` every frame is in the log 20 times and its repeats counted. It goes to `Game Logs` next to the exe, or the LocalLow fallback when that can't be written (#8; see
[Releasing.md](Releasing.md#the-playtest-log)). `PlaytestBuildTests` (EditMode) checks the version file, the log's format and opt-out,
the folder choice and its fallback (`ChooseFolder`, `CanWriteTo` making nothing), that the first screen names the folder
actually used, that no Game Logs folder is made with the log off, and that HOW-TO-PLAY.txt has the same disclaimer as
the first screen, the fallback note, and names nothing from the case.

**Intro screens (#36):** after the first screen is answered, `IntroScreensUi` (on the same canvas) shows the screens in `IntroText` in order (who you are, the world and magic, how spells are cast, the case, the controls), with Next (Space, Enter; "Begin" on the last), Back (Backspace, Left arrow; not on the first) and "Skip the introduction" (Esc); the game's keys stay off until they end, and the log records "Introduction: read to the end" or "Introduction: skipped at 2 of 5 (The world and magic)". Like the first screen, they never show in the editor unless `ShowInEditor`, in batch mode or after "Start again"; the smoke test's `-smoketest-talk/-walk/-use` answer the first screen and skip them. **Credits** (owner, PR #37): `CreditsUi` (its own canvas, over everything) shows `GameCredits`, opened by the Credits button on the first screen and on the ending; the window underneath hides, and Back (Esc, Backspace) brings it back. `IntroScreensTests` (EditMode) checks the order, Next, Back and Skip, the log line, that every world term used in play is explained, that the intro uses the Close the case panel's own words (set to go off on its own, set it off, weakness, spell), that no player-facing text (intro, credits, HOW-TO-PLAY, Yarn lines, case data) says "working", that the controls are HOW-TO-PLAY's word for word, the credits, and that no screen names anything from the case (people, topics, endings, clue ids) or a banned word (rug, heart, chalk, brush, floor, how far, …). `PlaytestConsentTests` (PlayMode) drives them in the scene, and the credits from the first screen and the ending; `CaptureIntroScreensInPlayMode` writes `036-Intro-1.png` … `-5.png`.

## Visible traces, item models, hover labels, the "nothing left" hint (#8, M6)

Every thing a container lists (decoys too) has a model marked with `ItemModel` (its action's id), built by
`FirstCaseSceneBuilder.Items.cs` from KayKit models and primitives in flat colours (`Art/Placeholder/M_Item_*`); the
traces differ only in how they look: the back sill's herbs and the kitchen herbs use a copy of the KayKit atlas with
its greens turned brown (`T_Trace_*`), the inkstand and the bread tinted copies (`M_Trace_*`). The hover label is the
object's `DisplayName`, the same as its window's title, in the windows' colour and the one text size, kept on screen.
Once every clue and every skill finding is found (`CaseState.HasFoundEverything`), the event's "Journal updated"
notification gets a second line with the case's `EverythingFoundText`, the same line sits at the top of the journal's
notes, and the playtest log records "Journal: Nothing left to find: …" once.
`FirstCaseVisibleTracesTests` (PlayMode) checks that every listed thing has a visible model of a similar size, the
withered herbs look different from the healthy ones, the hover label equals the window title for every object (and the
name people talk as), the conversation window's title equals the hover label for every person, in the object window
title's place and style, and doesn't move when the conversation scrolls (#39), the label stays on screen, and the hint appears only with the last find and is logged once;
`EverythingFoundTests` (EditMode) that every clue can be found in one run, that with any one clue or a skill finding
missing it isn't everything, and that the text counts and names nothing. `ScreenshotCapture.CaptureTracesInPlayMode`
writes `008-Study.png`, `008-StudyRugLifted.png`, `008-Kitchen.png` and `008-Yard.png` (1920×1080, default camera).

## Rebuilding the FirstCase scene

`Assets/_Project/Scenes/FirstCase.unity` (and its NavMesh, placeholder materials and
`Data/PlayerMovement.asset` if missing) is generated by `Assets/_Project/Editor/FirstCaseSceneBuilder.cs`.
In the editor: **RpgGame → Rebuild FirstCase Scene**. From the command line:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe' -batchmode -nographics -projectPath . `
  -executeMethod RpgGame.Editor.FirstCaseSceneBuilder.BuildFromCommandLine -logFile TestResults\build-scene.log
```

(As above, `&` returns before Unity finishes — wait for the Unity process to exit before running tests.)

**After a pull that changes the scene, reopen it.** If the Unity editor is open on `FirstCase` when a pull changes `FirstCase.unity`, the editor imports the new file but keeps playing the scene it has in memory (after a script reload it is restored from `Temp/__Backupscenes`). New code then runs against the old scene. In PR #23 that showed only the dialogue's option buttons and no text. Fix: **File > Open Scene > Assets/_Project/Scenes/FirstCase.unity**, and choose **Don't Save** if asked (saving would write the old scene over the new one). **RpgGame > Rebuild FirstCase Scene** also works. `DialogueUi` logs an error naming this fix when its scene is out of date.

## Debug panel (development builds and the editor)

The **Debug (F4)** button under the Journal button (top right), or **F4**, opens and collapses the Debug panel, the way
the Journal button and J do. It starts collapsed. It has one labelled section per thing it debugs:

- **Skills**: Arcane Sense and Medicine, trained or untrained (both start trained since PR #34). Shortcuts **F1** and **F2**.
- **Ids**: the debug view of ids, **off by default**. Shortcut **F3**. When on, ids appear as a bracketed prefix at the
  same size as the text, in a dimmer green. The journal shows each topic's id before its title and each line's id
  before the line (a skill finding on an observation or statement is `<clue>.finding`); the topic id is also what a
  dragged entry presents (it has no Present button since PR #40). The Conversations tab and the dialogue history show each line's Yarn line
  id; choices have one too, and presenting shows `present:<topic>`. Each "noted" link shows the topic and lines it
  opens ("(noted in journal) → mira_night_before_last/mira_lost_time"). To start a scene with it on, tick **Show Ids** on
  `DebugSkillToggle` (JournalUI › Debug).

- **Version** (#31): the game's version (`VERSION`, plus `+<commit>` in a build; see [Releasing.md](Releasing.md)).

- **Case** (M5): collapsed by default; **Show case state** expands it. It shows what is picked on the Close the case
  panel (culprit and each part of the method) and the ending it leads to ("→ ending: right (Right)"), and
  **Open Close the case** opens the panel straight away.

The shortcuts work while the panel is collapsed. To start with the panel open, tick **Open At Start** on `DebugPanel`.
To add a section, call `DebugSection(body, "…")` in `FirstCaseSceneBuilder.BuildDebugPanel` and add its controls there.

## Closing the case (M5)

The gate's action **Close the case and give your account** opens the panel (`OpenCloseCaseOnAction`; `CloseCaseUi`, its own canvas above everything); the journal has no Close the case button (owner, PR #33). Its rows are
built at runtime from the case data (`Suspects`, `MethodQuestions` in `Data/Case/FirstCase.asset`); endings and the
ordered `EndingRules` that pick them are there too. `CaseEndingsTests` (EditMode) walks every combination; 
`FirstCaseCloseCaseTests.cs` (PlayMode) drives the panel from the gate (and checks that looking at the gate or leaving it ends nothing), the second question, the ending on screen and the restart.

**Gating:** the panel only exists in the editor and development builds (`Debug.isDebugBuild`). In a release build,
the whole panel, its button and its keys are switched off when the scene starts, and ids stay hidden.
## Play-mode screenshot

`ScreenshotCapture` is an `[Explicit]` PlayMode fixture: normal runs skip it. `CaptureFirstCaseInPlayMode`
walks the player into the study, clicks the kitchen, and writes `TestResults/Screenshots/FirstCase-play.png`;
`CaptureInteractInPlayMode` inspects the wall clock and hovers the desk, writing `M2-Interact.png` (the UI canvas
is switched to Screen Space – Camera for the shot, because overlay UI doesn't render into a RenderTexture);
`CaptureArtInPlayMode` zooms out with the player in the study so all three characters are in frame, writing `011-FirstCase-art.png`.
`CaptureJournalInPlayMode` finds a few clues, lifts the rug to reveal the chalk circle, inspects the clock and opens the journal (one entry per topic), writing `M3-Journal.png`.
`CaptureDialogueInPlayMode` finds the chalk circle and the heart drops, then talks to Hollen and asks two questions (history above, asked questions dimmed, the chalk-dust one new), writing `M4-Dialogue.png`, then opens the journal's Conversations tab on Hollen, writing `M4-Conversations.png`.
`CapturePresentInPlayMode` talks to Hollen with the journal open beside the dialogue and presents "Aldric's heart" with Mira's word in it (his denial, the side-by-side line noted, the topic marked "shown"), writing `024-Present.png` (1920×1080).
`CaptureTopicsInPlayMode` (#29) presents "The dust on Hollen's boots" to Hollen: his statement and the side-by-side line join that topic under one "Journal updated" notification, and the journal is open at it with the side-by-side line highlighted, writing `029-Topics.png` (1920×1080).
`CaptureRugInPlayMode` (#30) looks at the rug, then presents "The rug" to it with the journal open beside the menu ("Lift the rug" unlocked, the rug marked "shown"), writing `030-Rug.png` (1920×1080).
`CaptureDeskMenuInPlayMode` (PR #33) looks at the desk with Medicine trained, showing the object window (its history and the full list of actions), writing `033-DeskMenu.png` (1280×720).
`CaptureCloseCaseInPlayMode` opens the Close the case panel with the right answer picked, writing `M5-CloseCase.png`, then confirms it, writing `M5-Ending.png` (both 1920×1080).
`CapturePlaytestFirstScreenInPlayMode` (#31) shows the playtest build's first screen (version and disclaimer), writing `031-FirstScreen.png` (1920×1080).
Copy them to `Docs/screenshots/` (`FirstCase-play.png` is `M1-FirstCase.png` there). It needs a graphics
device, so run it without `-nographics`:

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

`PlaceholderArtPrefabTests` (EditMode) checks every prefab loads with no missing scripts or materials and renders
with a textured URP material; `CharacterAnimationTests` (PlayMode) checks a character runs while its agent moves and idles when it stops, and that the run clip plays at a rate matching the agent's speed (the builder measures the clip's ground speed from its planted feet, so the feet don't slide).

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
`DialogueScriptTests` (EditMode) checks the scripts against the case: every clue and fact they name exists, only bridge functions
are called, and no line types a fact (time, amount, label) or any digit by hand.
`PresentingTests` (EditMode) checks presenting (#24): every `presented() == "…"` pair in a `<Person>_Present` node names a topic (#29)
of the case and leads to that person's node, each person has fallbacks that end the talk, side-by-side entries quote only data
facts and conclude nothing, and no question is unlocked by a clue alone. `FirstCasePresentTests.cs` (PlayMode) drives it in the scene. Presenting is by dragging only (owner, PR #40): the whole journal entry (and, on the Conversations tab, the whole line that noted something) is the handle, a faint card while there is someone or something to present to; there is no Present button, so a click never presents. `ADragStartedAnywhereOnTheEntry_PresentsIt_AndAClickDoesNothing` checks that the title, the lines and the margins all land on the entry's handle, that a click changes nothing, and that a drag from the corner presents it.
`ObjectActionsTests` (EditMode) checks object actions and presenting to objects (#30): hidden actions unlock only through their topics, skill actions show only while trained, and a skill look replaces the plain look (`ASkillLook_ReplacesThePlainLook_AndShowsItFollowedByTheFinding`: in its place, its result the plain look's text and clues followed by the finding; the same in dialogue, where Hollen's look-over is "[Arcane Sense] (Look him over.)" while trained), the rug's circle is only reachable by "Lift the rug", surfaces with small things are containers with ordinary things too, at most four things each and never only clues (owner, PR #34: the desk has the ledger, the inkstand and quill (one thing) and the bottle; the bookshelf above it the books, letters and candle stub; the side table the hairbrush, handkerchief and prayer book; the kitchen shelf the bread, herbs, salt crock and jars; the sills their herbs with a water jug or a wooden bird); `FirstCaseClueTests` (PlayMode) drives it in the scene: opening an object looks at it, left or right click alike (`ClickToMoveInput.HandleMenuClick`), and its window has no "Look" option (owner, PR #34), the current Present target and walking away, every clue on a surface reachable from its menu, the drained objects nearer the circle than the untouched front windowsill and the front windowsill at least twice as far from it as the back windowsill (owner, PR #34: 4.3 m against 1.8 m), done actions dimmed and still usable, and "Step away" always last, closing the window and clearing the Present target.
`QuitGameTests` (PlayMode, PR #34): the Quit Game button next to the Journal button asks "Quit the game?", Cancel goes back, Quit records "Game closed" once and quits (tests replace `QuitGameUi.QuitAction`). The ending's **Exit** (owner, PR #40), after Credits and Start again in the same style, quits the same way without asking, since the case is over (`TheEndingsExit_QuitsTheGame_WithoutAsking`).
`FirstCaseFenceAndMenuTests` (PlayMode, PR #33): no NavMesh path out of the fenced yard, the closed gate's Look; the object window keeps its size and place between actions and keeps its history, and at 1280×720 and 800×600 it is on screen with every button inside it, none overlapping, every label fitting; and every UI text uses `UiStyle.FontSize` with every canvas scaled the same way.
`TopicJournalTests` (EditMode) checks the topic-based journal (#29): every clue is a line of exactly one topic, titles are neutral, lines retype no facts, and no single action adds lines to two topics (bar the far-window herbs joining with the first abnormal trace) or shows two notifications.
