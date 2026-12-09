# Changelog

All notable changes to the playable builds. Versions follow [semantic versioning](https://semver.org/), pre-1.0:
the first playtest build is 0.1.0, fixes after it 0.1.1, the next feature release 0.2.0. The version's one source of
truth is the [`VERSION`](VERSION) file; how a release is made is in [Docs/Releasing.md](Docs/Releasing.md).

## [0.1.0] - 2026-12-09

The first playtest build of the MVP, "The first case" (#31). A Windows 64-bit zip; no Unity needed.

### For playtesters
Download `rpg-game-0.1.0-win64.zip`, unzip it anywhere (a new folder of its own) and run `rpg-game.exe`.
`HOW-TO-PLAY.txt` next to it has the controls and what the playtest log records. If you play with the log on, it is
written to a `Game Logs` folder next to `rpg-game.exe` (or, if that folder can't be written, for example under
Program Files, to `%USERPROFILE%\AppData\LocalLow\vomicz\rpg-game\playtest-logs`; the first screen names the folder
in use). Nothing is sent anywhere: sending the log back is up to you.

### Added
- One crime scene, a merchant's house and its fenced yard, to investigate in about 10 to 15 minutes: walk with
  left clicks, look at objects or use them (right click: everything an object offers), zoom with the mouse wheel.
- A topic-based journal (J) with Notes and Conversations.
- Two people to question, and presenting journal topics to people and to objects.
- Two investigation skills, Arcane Sense and Medicine, fixed for this build.
- Closing the case at the gate: name who is responsible and how it was done; right, partial and wrong endings, and
  "Start again".
- Starts as a borderless full-screen window at the display's native resolution (Alt+Enter: a window); the text
  scales with the screen, so it reads the same at 1080p, 1440p and 4K.
- A first screen with the version and the playtest log's disclaimer: the tester plays with the log on or off.
- A local playtest log (when on): whether the intro was read or skipped, the times of notes added to the journal, object actions, conversations and
  questions, presentations, the final answer and the ending. Nothing is sent anywhere.
- HOW-TO-PLAY.txt in the zip: how to start, the controls, and the same disclaimer. No spoilers.
- Visible traces and a model for every thing on a surface, ordinary ones included (#8): withered herbs on the back
  windowsill, healthy ones on the front, a dark inkstand, mouldy bread and dried herbs on one kitchen shelf; a water
  jug, a wooden bird, a quill, letters, a candle stub, a handkerchief, a prayer book, a salt crock and jars.
- Hover labels in the windows' colour that stay on screen; they are the window's title.
- Once everything in the case has been found, the journal says so, and that the case is closed at the gate.
- The playtest log is kept in a "Game Logs" folder next to rpg-game.exe (or, if that can't be written, in
  LocalLow\vomicz\rpg-game\playtest-logs); the first screen names the folder in use. The zip never contains one.
- Intro screens after the first screen (#36): who you are, the world and magic, how spells are cast, the case and the
  controls. Next and Back on each, or skip them all; the playtest log records which. Credits open from the first
  screen and from the ending. The game says "spell" throughout, never "working". The controls come in three
  sections, keys in [brackets] in their own colour, in two columns (#37).
- The conversation window has a title like an object's window: the person's name, the same as their hover label
  (#39).
- Presenting is by dragging a whole journal entry (or a whole line on the Conversations tab) onto the conversation
  or the object's window; there is no Present button, so a click never presents by mistake (#40).
- The ending has an Exit button next to Credits and Start again; it quits the game without asking (#40).
- The playtest log (when on) also records any error inside the game, each kind at most 20 times and then counted,
  and names Unity's own log of the run in case the game crashes; the first screen says so. Your user folder is
  never written in it (#40).
