# Coding rules

The project-wide rules for code, tests and project structure (#44). Every agent and person reads this before changing
code. Each rule says **why** it exists, so you can tell whether a case is an exception or the rule needs changing, and
**how it's checked**: by a test, by review, or *not yet*. A rule nothing checks slowly stops being followed, so
*not yet* marks a candidate for an automatic check.

How the rules change is at the end. A rule may be wrong: say so in the PR instead of working around it.

## Writing code

**C1. Game rules live in plain C# classes; MonoBehaviours only connect them to Unity** (input, scene, display).
- Why: a plain class is tested in EditMode in milliseconds without loading a scene. `CaseState` is the model to
  copy: plain C#, events for changes, owned in the scene by `CaseRunner`.
- Checked by: review.

**C2. Dependencies point one way (S1); lower layers announce changes through events.**
- Why: when A uses B and B uses A, neither can change alone, and every feature touches everything. Events let the
  journal or the playtest log listen to the game model without it knowing about them.
- Checked by: review. Later: one assembly definition (asmdef) per layer, so Unity refuses a reference in the wrong
  direction (S1).

**C3. Content is data; code knows no particular case, person or place.**
- Why: a second case or a new place should be new data and dialogue, not new code. It also keeps all wording in one
  place for the translation (#43).
- Checked by: tests check the case data and the Yarn scripts against each other. Later: a test that fails on a
  content id written in runtime code.

**C4. Player-facing text never appears as a literal in code.**
- Why: a sentence in code is one the translation misses and the banned-words tests can't see.
- Not player-facing, so exempt: the playtest log, the debug panel, case validation and other developer messages.
  They're for the owner, and logs stay comparable when they aren't translated.
- UI labels are in `Resources/Localization/en.txt`, read by key with `GameText`; other texts are in the data assets and
  the Yarn scripts. How each is translated is in [Localization.md](Localization.md).
- Spoken times and numbers ("twenty to ten") are built in code for English only (`EnglishWords`). Grammar differs per
  language, so a translation writes out the ones the case uses.
- Checked by: `TranslationTests` (#43). The files it lets through are listed there with the reason.

**C5. One source for each fact.**
- Why: a fact written twice goes out of sync. Where a copy can't be avoided, a test checks they match (as for the
  controls list in the intro and HOW-TO-PLAY).
- Examples: `UiStyle` for fonts and sizes, `VERSION` for the version.
- Checked by: review, and tests for each copy.

**C6. A file aims to stay under 400 lines, and a class does one job.**
- Why: a short file can be read whole before it's changed; a long one gets conflicting edits.
- This is a soft limit. A file a little over is fine. A file far over (say 600 lines or more) is split the next
  time it's changed anyway, not in a refactoring of its own.
- Checked by: not yet. Later: a report listing files over 400 lines that warns and never fails.

**C7. Comments explain why the code is as it is; owner decisions live in DESIGN.md.**
- Why: a decision retold in comments, tests and docs drifts apart. Each decision has a short name in DESIGN.md's
  decision list. A comment or test points to it by that name and keeps the PR it came from:
  `(decision: opening-looks, PR #34)`.
- Checked by: review.

## Testing

**T1. Every change in behaviour comes with a test whose name says the behaviour** (`AClue_IsGrantedOnce`).
- Why: the test name is the spec in miniature, and it fails when the behaviour breaks.
- Checked by: review.

**T2. Test rules in EditMode; use PlayMode only to check the wiring in the real scene.**
- Why: EditMode tests take milliseconds. PlayMode tests take seconds and fail for unrelated reasons (timing, NavMesh,
  frame rate). With rules in plain classes (C1), most checks can be EditMode.
- Checked by: review.

**T3. Every owner decision that could be undone by mistake has a test.**
- Why: a decision only written in prose is undone the first time an agent doesn't read it.
- Checked by: review.

**T4. Tests check meaning, not exact English wording, unless the wording is the point.**
- Why: a test that expects an English sentence breaks when the game is translated (#43). Check ids, counts and
  states, or compare to the same text source the game uses.
- Checked by: review.

**T5. All tests pass before a merge.**
- Why: a red test on main hides whether the next change broke something.
- Checked by: the author runs `.\run-unity.ps1 -RunEditModeTests -RunPlayModeTests` and reports the counts in the PR.
  CI on GitHub is not set up yet.

**T6. A test describes itself; docs only say how to run tests.**
- Why: a description of a test in a separate doc goes out of date the day the test changes.
- `Docs/Testing.md` holds commands, smoke test flags and setup, and how to test by hand: the debug panel, the smoke
  test flags and screenshots.
- Checked by: review.

## Project structure

**S1. The code is in four layers, and each uses only the layers below it.**

```mermaid
flowchart TB
    Tools["Tools: scene builders, playtest log, playtest first screen, debug panel, smoke test"] --> Screens
    Screens["Screens: journal, conversation and object windows, Close the case, intro, credits, UiStyle"] --> Systems
    Systems["Play systems: movement, interaction, dialogue runner and Yarn bridge, camera, characters, roof hiding"] --> Model
    Model["Game model: the world's rules - investigation (case state, clues, endings), skills, later magic and more"]
    Content[("Content data: cases, clues, people")] -.read by.-> Model
    Yarn[("Yarn scripts: dialogue")] -.read by.-> Systems
```

- Arrows mean "uses". Changes travel up as events (C2).
- `Scripts/Localization` (the game's texts in the current language, #43) is under all four: every layer may use it, and
  it uses none of them.
- The game model is the whole game's rules; investigation is one part of it. A new kind of play becomes a new part
  of that layer. New content (a case, a place) changes only data.
- Where things go: the debug panel and the playtest first screen are Tools (they exist for testing). The bridge
  between Yarn and the game model is Play systems, and the Yarn scripts are read by the dialogue runner there. An
  interface used by two layers (like `IPresentTarget`) lives in the lower one.
- Why: a new feature lands in one layer instead of rippling through all of them.
- Checked by: review. One asmdef per layer, so Unity checks it, waits until a second game system is built (#53).

**S2. One folder is one namespace: `Scripts/<Area>` is `RpgGame.<Area>`.**
- Why: you find a class from its namespace, and the reverse.
- Exception: `Scripts/Camera` is `RpgGame.CameraControl`, so it doesn't hide `UnityEngine.Camera`.
- Folders stay `Scripts/<Area>` while the layer asmdefs wait (S1).
- Checked by: not yet.

**S3. Generated files are outputs; never edit them by hand.**
- Why: the prefabs are rebuilt by `PlaceholderArtBuilder`, and the scene's generated parts (its UI, the case and
  dialogue runners, the clock face, the NavMesh, the placeholder materials) by `FirstCaseSceneBuilder`, so a hand edit
  there is lost. Their sources are the builders and the data assets in `Data/`, which are edited by hand.
- The scene's layout is not generated: it is placed by hand and saved in the scene, its only copy (decision
  `scene-owns-layout`, #52). A builder has no code that places it, and a rebuild never touches it. What may be edited
  where is in [LevelDesign.md](LevelDesign.md).
- Content facts (the clock's time, what an object says and grants) belong in the content data, not in the builder or
  the scene (C3). A builder never seeds content either: it only reads data. Text it writes "the first time" is a second
  copy nobody reads.
- Checked by: the builders, and `DialogueUi`'s warning when the scene is out of date. `SceneBuilderContentTests` fails
  when an object's text (from `Data/Interactables`) is written in `FirstCaseSceneBuilder` (#52). `SceneLayoutTests`
  fails when a rebuild would change the layout, and when the scene's clock face or NavMesh no longer match the data
  and the layout.

**S4. Every kind of document has one home.**
- DESIGN.md: what the game is, and the owner's decisions, each with a short name.
- ROADMAP.md: the order we build in, past the next milestone; GitHub milestones hold only the next one or two.
- `Docs/CodingRules.md`: this file.
- `Docs/Testing.md`: how to run tests, builds and the smoke test.
- `Docs/MVP-plan.md`: the first case's content draft and milestone history, no decisions.
- `Docs/Releasing.md`: how a playtest build is made, versioned and published.
- `Docs/Localization.md`: how texts are translated, and how a language is added or switched on.
- `Docs/LevelDesign.md`: how a level designer moves or adds things in a scene, and what not to edit by hand.
- `Docs/CzechGlossary.md`: the fixed Czech words the translation uses, settled by the owner (#43).
- CHANGELOG.md: what changed for players, per version.
- README.md: what the project is and how to open it, linking to DESIGN.md.
- CREDITS.md: third-party assets and their licences.
- A GitHub issue: the spec for one piece of work, from the template in `.github/ISSUE_TEMPLATE/feature.md`.
- AGENTS.md: how agents work here, linking to all of the above.
- Why: an agent can only follow what it finds.
- Checked by: review.

**S5. Third-party assets stay in `Assets/ThirdParty` and are never changed.**
- Why: an update then replaces them cleanly. Our changes go into copies or generated files under `_Project`.
  Licences are in CREDITS.md.
- Allowed: the import settings (`.meta`) that `PlaceholderArtBuilder` writes for the models it uses.
- Checked by: review.

## How the rules change

- A rule is added when a review finds the same mistake twice, or a new kind of work starts.
- A rule is changed when following it makes the code worse.
- A rule moves from review to a test when it matters and can be checked mechanically.
- Every change to this file goes through a PR the owner approves.
