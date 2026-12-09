# MVP implementation plan — "The first case"

> Agreed 2026-11-26. Implements DESIGN.md §10. Once agreed, this goes into the repo as `Docs/MVP-plan.md`.

## Goal

A stranger plays one small crime scene for 10–15 minutes: walks around, inspects clues, questions two
people, names a culprit and a method, and gets an ending that depends on what they found.
Placeholder art throughout. **No save/load, no character creation, no combat, no inventory.**

## The case (content draft)

*Working title: "The Stopped Clock".* Reworked 2026-11-27 to follow the rules of magic (DESIGN.md §3); fitted to the cost tiers 2026-11-28.

A cloth merchant, **Aldric**, is found dead in his study one morning. The town healer called it heart failure. His sister doesn't believe it and hires you.

**What really happened:** Aldric's business partner **Hollen** owed Aldric a large debt he couldn't repay. Aldric had a weak heart, and Hollen, his partner of many years, knew it. He borrowed from a shady lender to hire a mage, who drew a **triggered chalk circle targeted at Aldric** (using hair from Aldric's hairbrush) under the rug by the desk: a **tier-3 Life working**, a sudden strain on the heart that a healthy man would survive and a weak heart would not. Being triggered and targeted, it was still expensive. To get the mage in at night, Hollen had the maid **Mira** open the yard gate and the front door, then wiped her memory of it with a cheap **Mind scroll** in the kitchen. The next evening Aldric stepped on the rug and the circle fired. Hollen was at the guild hall, a solid alibi.

The study is richly furnished (plants, books, a wooden desk, a rug), so the circle's draw was paid for inside the study and never reached the kitchen; the kitchen trace comes only from the memory-wipe scroll. The healer's "heart failure" is half true, which makes "natural death" a strong red herring.

| Clue | Where | How you find it | What it means (by the rules) |
|---|---|---|---|
| **Withered herbs (back windowsill):** the potted herbs on the back windowsill, above the desk, are withered | Study | Inspect | A trace. Together with the inkstand, the clock and the front windowsill, the player works out that the draw was centred near the desk |
| **Tarnished inkstand:** the brass inkstand on the desk has tarnished | Study (desk) | Inspect | Metal close to the centre of the draw tarnishes |
| **Healthy herbs (front windowsill):** the herbs on the front windowsill (the gate's side, in the study's front wall between the front door and the kitchen) are green and untouched | Study (or the yard, through the window) | Inspect. Recorded in the journal only once an abnormal trace (the withered herbs, the inkstand or the clock) has been found. Seen before that, they are remembered silently and added ("Journal updated") the moment the first abnormal trace is found | The comparison: the damage fades away from the desk. No clue says so; the player draws the gradient |
| Wall clock beside the desk stopped at 9:40 pm, spring seized | Study | Inspect; **Arcane Sense** shows "seized by a draw, not broken" | Time the working fired = time of death |
| The rug lies slightly askew, with a trace of fine white powder at its edge (the same powder fact as the boots and the circle) | Study | Look at the rug: open its window (#30) | Someone has had it up since it was laid straight |
| Mira: she beat the rug last week and laid it straight | Kitchen, dialogue | Present "The rug" to her (#30) | So it was moved after she laid it straight |
| Faint chalk circle under the rug; a few grey hairs in its lines | Study | **"Lift the rug"**, the only way: unlocked by presenting "The rug" or "The dust on Hollen's boots" to the rug (#30) | Triggered, targeted ritual. Nobody was present when it fired, and someone needed Aldric's hair |
| *Optional:* the circle carries two layers, a strong fresh trace and a faint one about a day old | Study (the circle) | **Arcane Sense** on the circle | The circle was drawn on site the night before the death, the same night Mira lost a few minutes. Not needed for the right ending |
| Aldric's heart tonic (a bottle of drops) on his desk | Study (desk) | Inspect | Aldric had a weak heart; the healer was half right |
| *Optional:* the drops are the right strength, and what's gone matches the nightly dose | Study (desk) | **[Medicine] Examine the bottle**, the desk's skill look at the bottle: offered instead of "Look at the bottle" while trained, it shows that look and then the finding (#30, PR #34) | He wasn't poisoned with his own medicine; the player rules it out |
| Aldric's hairbrush on the study side table, picked clean of hair | Study (side table) | Inspect | Where the hair came from; who has access? (Mira cleans there) |
| Mira: nauseous, has a gap of a few minutes the night before last | Kitchen, dialogue | Talk; **Medicine** recognises a Mind working | Someone wiped her memory; she's a witness, not the culprit |
| *Optional:* a faint aftertrace about Mira, its age from the kitchen trace's data | Kitchen, dialogue | **[Arcane Sense]** option with her (#30) | It is as old as the kitchen trace: the same night |
| Mira: "The master took drops for his heart. Master Hollen always asked after it." | Kitchen, dialogue | Talk (ask about Aldric's health), or present the tonic or Hollen's words to her (M4b) | Hollen knew about the weak heart; whoever commissions a working that exploits a weakness must know it (DESIGN.md rule 3) |
| Mouldy bread and dried herbs only on one kitchen shelf | Kitchen | Inspect | A second, small working fired here (the memory wipe) |
| Hollen: "I was at the guild hall all evening" (true) | Yard, dialogue | Talk | A real alibi that only clears him if the death needed someone present |
| Pale dust on Hollen's boots, and his "tailor's chalk" | Yard, dialogue/inspect | Look him over; present the circle or the dust to him for his explanation (M4b) | He was in the study when the circle was drawn; tailor's chalk is waxy and coloured, the dust is fine white powder |
| Hollen: Aldric was "as strong as an ox" and never spoke of his heart | Yard, dialogue | Ask him (not journaled), or present the tonic or Mira's word to him, which journals it (M4b) | Set against Mira's account, it shows he hid that he knew |
| *Optional:* as Hollen speaks of the heart, his pulse jumps at the neck and his face flushes | Yard, dialogue | **[Medicine]** option right after he answers about the heart (#30) | An observation only; the player weighs it |
| *Side by side* (M4b): Hollen's and Mira's accounts of the heart; Hollen's "tailor's chalk" and the dust on his boots | Journal | Recorded when a presented entry exposes it | Observations only; the player draws the conclusion |
| Half-burnt papers in the yard brazier: torn ledger page (Hollen's debt) and a loan note from a lender | Yard | Inspect; present them to Hollen (M4b) | Motive, plus the money for an expensive triggered, targeted working |

**Conclusion panel:** culprit = Hollen; method = triggered, targeted Life working exploiting a weak heart.
- **Right:** Hollen + triggered, targeted Life working exploiting a weak heart.
- **Partial:** Hollen + a method that needed him present (his alibi makes the case collapse in court).
- **Wrong:** Mira (she was used); "natural death" (the weak heart makes it tempting); anyone + "scroll".

**Left for later cases:** the mage who drew the circle, and the lender.

Clue titles are neutral and describe what and where, never what it means (owner decision 2026-12-01).

This stays at **two NPCs** and about ten clues to inspect (nine plus one optional), plus four things the NPCs say and two side-by-side entries (M4b). #30 adds the rug's own line, Mira's word on the rug and three optional skill readings (Medicine on the drops and on Hollen, Arcane Sense on Mira). It teaches the core rules through play: centre of the draw, cost tiers, stopped clock, triggers, targeting, Mind symptoms, and money.

## Decided: how the player concludes (DESIGN.md open question 2)

**A "Close the case" panel** (decided 2026-11-26; opened at the gate since PR #33, see M5). The player picks a culprit (from the people
they met) and a method (from the traces they found), then confirms. It works for every future case,
keeps deduction in the player's head, and the endings are a simple lookup.
Rejected: accusing in dialogue (every case would need custom branching; easy to brute-force).

## Milestones

Each milestone is one PR, playable in the editor when merged.

**M1 — Walk around the scene**
- Grey-box house (study, kitchen) and yard in `FirstCase`. Baked NavMesh.
- Click-to-move: left click raycasts to the NavMesh, NavMeshAgent walks there; click marker.
- Cinemachine orthographic camera at a fixed isometric angle, damped follow, scroll-wheel zoom within limits. No rotation.
- **Isometric occlusion:** roof hides when the player is inside (trigger volume); walls facing the camera are low cutaway walls. Without this you can't see anything indoors.
- Tests: PlayMode — the agent reaches a clicked point.

**M2 — Interact with things**
- One `Interactable` component: hover highlight + cursor change; click → walk to its interaction point → run its action (Inspect / Talk).
- Inspect shows a short text popup. Interacting with a person faces them.
- Tests: EditMode for the interaction-point / range logic.

**M3 — Clues and the journal**
- ScriptableObjects: `ClueDefinition` (id, title, text, optional skill check), `CaseDefinition` (clues, suspects, methods, endings).
- Runtime `CaseState`: found clues, fires `OnClueFound`. Fixed `PlayerSkills` (Arcane Sense, Medicine) + debug toggle.
  The two checks show pillar 1 without a full skill system; the toggle flips them. Since PR #34 both skills start trained
  (owner): a tester can't switch them on in a release build, so the demo shows every skill finding.
- Inspecting an object can grant a clue; skill-gated clues show extra text only when the check passes
  (Arcane Sense on the stopped clock: "seized by a draw, not broken"; optional: Arcane Sense on the circle reads its two layers).
- Inspectable clues in the house and yard: the withered herbs on the back windowsill, the tarnished inkstand and the healthy herbs on the front windowsill (separate clues; the healthy herbs only once an abnormal trace is found),
  stopped clock (9:40 pm), chalk circle with hairs under the rug (optional two-layer trace), Aldric's heart tonic on the desk, picked-clean hairbrush, mouldy kitchen shelf, brazier papers (ledger page + loan note).
- Scene props the reworked case needs in `FirstCase` (placeholder art is fine): a second study windowsill with healthy
  plants (the comparison), a brass inkstand and a bottle of heart drops on the desk, a side table with Aldric's hairbrush,
  a kitchen shelf with bread and herbs (the second trace), and a wall clock close to the desk with a readable stopped time.
- Journal UI (J key + button): list of found clues with text; "new clue" notification. *(Since #29: topics, see M4c.)*
- Tests: EditMode — clue granted once, skill gate pass/fail, event fires.

**M4 — Dialogue**
- Yarn Spinner DialogueRunner + line/option presenters (placeholder UI).
- Yarn commands/functions bridging to the case: `<<add_clue "id">>`, `has_clue("id")`, `skill("Medicine")`.
- Write Mira's and Hollen's dialogue (still two NPCs), including options that only appear after finding clues:
  **Medicine** on Mira recognises a Mind working; Mira says the master took drops for his heart and Master Hollen always
  asked after it; Hollen gives his true guild-hall alibi; his chalk-dusted boots can be
  inspected, or raised once the chalk circle is found. *(Since M4b, raised by presenting the circle or the dust.)*
- Tests: EditMode for the bridge functions.

**M4b — Confront by presenting journal entries ([#24](https://github.com/tvomacka/rpg-game/issues/24))**
- While talking, every journal entry has a **Present** button and can be dragged onto the dialogue window (lines on
  the Conversations tab that recorded an entry too). The person reacts to it. The journal opens beside the
  dialogue (the dialogue sits right of centre so both fit), and the dialogue has a "Present something from the journal (J)" button.
- Presenting works while the person's questions are up (not mid-line, not in a follow-up menu). It goes in the
  history as "You: (Presents) …", and an entry already shown to that person is marked "(shown)", still presentable.
- **Authored reactions** (Yarn, `<Person>_Present`) only for pairs that matter: Hollen ← Mira's word on the heart,
  the heart tonic, the dust on his boots, the chalk circle, the half-burnt papers (loan note); Mira ← the heart tonic,
  Hollen's word on the heart, the hairbrush, the chalk circle, the mouldy shelf. Both ← the side-by-side entries
  that concern them.
- **Fallbacks:** two generic in-character lines per person for anything else. The third irrelevant entry in a row
  ends the conversation ("I've told you what I know"); talk to them again and their patience is back. A relevant
  entry resets it. Never a hard fail.
- **Contradictions as observations:** when a reaction exposes one, the journal gets a side-by-side entry quoting both
  statements from the case data ("Hollen said …; Mira said …"), never a conclusion. Recorded once, only when both
  sides are in the journal. Two in the case: Aldric's heart (Hollen vs Mira) and the dust on Hollen's boots (his
  "tailor's chalk" vs the dust).
- **Replaced:** the clue-gated questions (Mira: the drops, the hairbrush, the circle, the shelf; Hollen: the loan note,
  the chalk dust). Hollen's "Did you know about his heart?" stays as an ordinary question from the start; his answer isn't journaled (owner, PR #25). Ordinary questions stay; an option may still need a clue together with a skill
  (Medicine on Mira, Arcane Sense on the dust). *(Since PR #34 Arcane Sense on the dust is no separate option: "[Arcane Sense] (Look him over.)" replaces "(Look him over.)" while trained and adds the finding to the look.)*
- Tests: EditMode — every authored pair names an entry and a person that exist, fallbacks per person, side-by-side
  entries quote data facts only and conclude nothing, no question unlocked by a clue alone. PlayMode — the Present
  button and a drop both start a reaction, a pair records its contradiction once, fallbacks and patience, the removed
  questions are gone, the reaction line is visible on screen with the journal open.

**M4c — Topic-based journal ([#29](https://github.com/tvomacka/rpg-game/issues/29))**
- The journal lists **topics**, one per subject, each gaining **lines** as the investigation goes on. Every clue above is
  a line of exactly one topic (`CaseDefinition.Topics`); clues keep their facts, skill checks and trace data, so the
  later trace simulation still produces clues.
- Topics (neutral titles: a person, place or object): The herbs on the back windowsill (withered herbs) · The herbs on the
  front windowsill (healthy herbs) · The inkstand on the desk · The wall clock (+ Arcane Sense) · The rug (askew with powder at
  its edge, Mira's word on it, chalk circle, optional two-layer reading) · Aldric's heart (heart tonic + [Medicine] on the
  drops, Mira's word, Hollen's word + [Medicine] on him, side by side) · Aldric's hairbrush · The
  kitchen shelf · Mira: the night before last (+ Medicine, + [Arcane Sense] aftertrace) · Hollen's evening (alibi) · The dust on Hollen's boots (the dust
  + Arcane Sense, his "tailor's chalk", side by side) · The papers in the brazier.
- Line kinds: observation; statement (names who said it); skill finding ("[Skill] …", its own line, kept once recorded);
  contradiction ("Side by side:" and the two statements, one per line, no verdict).
- **One "Journal updated: <topic>" notification per event**, however many lines it adds; a topic that gains another line
  while its notification shows keeps it up; a new event replaces the notification instead of piling onto it. It names at most two topics, then "and N more" (owner, PR #32), so it never overflows. The journal's tabs are **Notes** and **Conversations**. Gradual build-up still applies (the far-window herbs join with the first
  abnormal trace: two topics, one notification).
- Presenting presents a topic; a reaction may depend on which lines it has ("Aldric's heart" with Mira's word in it gets
  Hollen's answer to her; with only the drops, his answer to the drops). The Conversations tab's "noted" markers open
  the topic and highlight the lines they noted. F3 shows topic ids and line ids (a finding line is `<clue>.finding`).
- Tests: EditMode `TopicJournalTests` (grouping, neutral titles, no retyped facts, one topic and one notification per
  action, the boot-dust presentation); PlayMode the boot-dust presentation, line-dependent reactions, markers.
**#30 — Object actions, presenting to objects, more skill use ([#30](https://github.com/tvomacka/rpg-game/issues/30))**
- Objects have **actions** (`InteractableDefinition.Actions`). **Opening an object's window looks at it**, every time,
  left or right click alike (owner, PR #34; until then a left click looked only when Look was all there was, and a right
  click showed a menu with "Look" first). The window shows the object's current look (with any skill finding, and its
  changed text after an action such as lifting the rug), then lists what else it offers (an unlocked action, a skill
  look, the things on a surface) and "Step away". There is no "Look" option: it would always be done already. Talking
  to people is unchanged.
- The object used is the **current Present target**, like the person talked to; the journal shows it ("Presenting to:
  Rug"). It stops being current when the player walks away or clicks something else.
- **No pixel-hunting** (owner, PR #33): a surface holding small things is a container. Its Look describes it neutrally
  and lists what's on it (recording nothing); each thing is then an action of its own ("Look at the bottle"), ordinary
  things included so the list doesn't single out the clue, and they record nothing. Containers (at most four things each, and one holding a clue always lists an ordinary thing too; owner, PR #34): the desk (ledger,
  inkstand and quill as one thing, bottle), the bookshelf above it (books, letters, candle stub), the side table (hairbrush, handkerchief, prayer book), the kitchen
  shelf (bread, herbs, salt crock, jars), the back windowsill (herbs, water jug) and the front windowsill (herbs,
  wooden bird). The heart drops are a model on the desk, reached only through it ("Look at the bottle", "[Medicine]
  Examine the bottle"); a small thing gets a generous click area of its own only if no container reaches it.
- The ordinary things on the desk and on the bookshelf above it, close to the circle, show the draw (rule 8, dead organic
  matter): the ledger's pages dry and stiff, the quill brittle, the books' spines cracked, the candle's wax cracked, the
  letters' edges brittle. Observations only, recorded
  nowhere. Ordinary things away from the circle (the side table, the front windowsill) are normal.
- **Using an object works like talking** (owner, PR #33). The object window is the dialogue window, built by the same
  code: fixed in size and place, with the object's name, a scrollable history of everything shown about it ("You: Look
  at the ledger" and its description; newest at the bottom, the dialogue's scroll rules), the actions as the options
  below, and the Present line. The one-time hint is a line in that history.
  Its options are styled by the dialogue's code (`OptionStyle`): numbered, and an action already done on that object is
  dimmed, stays clickable and keeps its place; unlike an asked question it has no "(asked)", because nothing was asked
  (owner, PR #34). The last option is always **"Step away"** (the slot of the
  dialogue's "That's all for now"): it closes the window and ends the object being the Present target. Esc still works.
- **One font size for all UI text** (owner, PR #33): the dialogue's size, set once in `UiStyle` (with the canvases'
  shared scaling), and read by the scene builder and the few texts made at runtime.
- **The yard is fenced on every side** (owner, PR #33): the NavMesh ends at the fence (walkable ground only inside it,
  invisible blockers behind every run, no gaps), so the player can't walk off. The gate the investigator came in by is
  closed, and it is where the case is closed: "Close the case and give your account" (M5).
- **Presenting to objects:** while an object's menu is open, a journal topic can be presented to it, with the same
  Present button and drag and drop as with people (`IPresentTarget`). An authored pair unlocks a hidden action for good;
  anything else shows "Nothing comes of it.", with no cost and nothing recorded. The journal's "(shown)" marks follow the
  open object.
- **The rug:** looking at it (opening its window) records "The rug" (askew, powder at its edge). Presenting "The rug" or "The dust on Hollen's boots"
  unlocks **"Lift the rug"**, the only way to the chalk circle, whose lines join "The rug". Mira answers "The rug" (she
  beat it and laid it straight); with the circle in it she answers the circle as before.
- Presenting to objects is taught once, the first time an object's popup opens with something in the journal: one line in
  the investigator's own voice that names no object (`InteractionSettings.PresentHint`).
- **More skill use**, each a `[Skill]` option only while trained, recorded through the skill-finding path as a line of
  its topic: [Medicine] on the heart drops (an object action), [Medicine] with Hollen right after he answers about the
  heart, [Arcane Sense] with Mira.
- Tests: EditMode `ObjectActionsTests` (unlocking, skill and once-only actions, the hint, the rug and drops data);
  PlayMode the menu instead of an automatic inspection, the neutral line, both unlocking topics, lifting, the hint once,
  each skill option only when trained and its finding kept.

**M5 — Conclusion and endings**
- "Close the case" panel: pick culprit + method, confirm. Confirming asks once more ("Are you sure? The case will be closed.").
  **Opened at the gate** (owner, PR #33), not from the journal, which has no such button: the gate's window offers
  "Close the case and give your account", which opens the panel. Looking at the gate ("The lane back to town. When I've seen
  enough, this is where I leave and give my account."), walking near it or choosing "Step away" never ends anything. The
  debug panel's Case section can still open the panel directly.
- **The panel must not give the answer away** (owner, #7). No list of whole methods: the method is built from four
  independent parts, each with all its options from the start, never unlocked by clues:
  *how it fired* (someone was there and cast it / set to go off on its own / no magic), *school* (Life, Mind, Matter,
  Sight, none), *who it was aimed at* (Aldric / whoever set it off / no one), *what killed him* (the spell alone /
  the spell, through a weakness he had / natural causes; plain words since PR #34, owner). Culprits: Hollen, Mira, nobody, someone I haven't met. Neither
  list changes as the case goes on.
- Ending lookup: ordered rules in the case data (`EndingRules`), first match wins → ending text screen → restart (reloads the scene).
  - **Right:** Hollen + triggered + Life + aimed at Aldric + through a weakness.
  - **Partial:** Hollen + someone was there and cast it (his alibi breaks it in court); Hollen + triggered with any other part wrong.
  - **Wrong:** nobody (natural death); Mira (she was used); someone I haven't met; Hollen + no magic. Culprit first: Mira
    or someone never met with "no magic" get their own culprit's ending.
- Ending texts are short scenes that insert facts from the data (`{time:stopped_at}` and the like), never retyped.
- Debug panel: a "Case" section (collapsed) with the current picks, the ending they lead to, and a button to the panel.
- Tests: EditMode — every combination maps to exactly one ending, the right one to "right", the lists never depend on
  progress, ending texts retype no facts. PlayMode — the panel from the journal, the second question, the ending on
  screen, restart with a fresh case state.

**M6 — Make it readable, then playtest**
- Visual traces: the withered herbs on the back windowsill, the tarnished inkstand and the healthy herbs on the front windowsill, stopped wall clock
  beside the desk, faint chalk circle under the rug, heart tonic on the desk, hairbrush on the side table, mouldy shelf in the kitchen — placeholder but distinct.
- Intro text (the sister's request; she is a text intro, not an NPC): done as the intro screens (#36, `IntroText`). Clear hover labels, journal hint when nothing is left.
- Done in the M6 PR (#8): the traces above are visible (withered against healthy herbs, the dark inkstand, the stopped
  clock, the faint circle under the rug, the bottle, the brush, the mouldy bread and dried herbs), and every thing a
  container lists, decoys included, has a model of the same detail (owner: the art never leaks which item matters).
  The hover label is the window's title. Once everything is found the journal says plainly that there is nothing more
  to find and the case is closed at the gate; never earlier, never a count; logged once. Playtest logs moved to a
  `Game Logs` folder next to the exe (LocalLow as the fallback), never packaged in the zip.
- Playtest with someone who hasn't seen it; fix what confuses them. This is the MVP "done" check.

**#31 — Playable build and playtest log ([#31](https://github.com/tvomacka/rpg-game/issues/31))**
- The playtester must not need Unity (owner, 2026-12-04): `run-unity.ps1 -Build` makes a Windows 64-bit **release** build
  of FirstCase (no debug panel, no F1–F4), smoke-tests it (the exe starts in batch mode, loads FirstCase, quits cleanly)
  and zips it with HOW-TO-PLAY.txt (how to start, controls, no spoilers). Published as a GitHub Release once the owner
  has played the zip (`publish-release.ps1`, [Releasing.md](Releasing.md)).
- **Versioning:** semantic, pre-1.0; the first playtest build is 0.1.0. One source of truth, the `VERSION` file; the
  build adds the short commit (`0.1.0+abc1234`). Shown on the first screen and in the debug panel, at the top of the
  playtest log, in the zip's name; each release gets a tag `v0.1.0`, a GitHub Release and a `CHANGELOG.md` entry.
- **First screen** (data disclaimer, owner): before play, it says plainly what the playtest log records, where the file
  is, that nothing is sent anywhere and that sending it back is the tester's choice. **Play with the log on** or
  **off**; the same text is in HOW-TO-PLAY.txt. Built games only, once per run.
- **Playtest log:** a local text file per run with the time of each note added to the journal, object action,
  conversation and question, presentation, the final answer and the ending. No network; nothing at all with the log off.
- **Owner feedback on the zip (PR #34):** full screen at native resolution; one bundled font (Noto Sans, real bold and
  italic); a **Quit Game** button next to the Journal button ("Quit the game?" → Quit / Cancel; records "Game closed");
  **Medicine trained from the start**, like Arcane Sense; done object actions dimmed without "(asked)"; **at most four
  things per container**: the desk keeps the ledger, the inkstand and quill (one thing to look at) and the bottle, and the letters and candle stub moved
  to the bookshelf above it (with a row of books). No clue moved: every clue in the table above is where it was. **A skill look replaces the plain look** (DESIGN.md principles): with Medicine the desk offers "[Medicine] Examine the bottle" instead of "Look at the bottle" (the look's text, then the finding), and with Arcane Sense Hollen's "(Look him over.)" becomes "[Arcane Sense] (Look him over.)" (his separate "look closer at the dust" option is gone). The desk's menu is Look, Look at the ledger, Look at the inkstand and quill, [Medicine] Examine the bottle, Step away. Mira's [Medicine] look now comes after her [Arcane Sense] option, so it never moves an option that was there first.
- Tests: EditMode `PlaytestBuildTests` (version file, log format and opt-out, disclaimer, HOW-TO-PLAY without spoilers);
  PlayMode `PlaytestConsentTests` (hidden in the editor; version, disclaimer and paused keys when shown; off writes
  nothing, on records notes, the final answer and the ending); the smoke test on every build.

## Technical choices (for the workers)

- Code lives in `Assets/_Project/Scripts`, one runtime assembly (split later only if it hurts).
- Plain C# for logic (`CaseState`, ending lookup, skill checks) so it's EditMode-testable; MonoBehaviours stay thin.
- UI: uGUI for everything in the MVP — Yarn Spinner's presenters are uGUI, so one UI system.
- Input: one Input Actions asset (Click, Point, Zoom, Journal).
- Data: case content in ScriptableObjects + `.yarn` files; no hard-coded clue text in scripts.

## Verification

`.\run-unity.ps1 -RunEditModeTests -RunPlayModeTests` works in batch mode (licence fixed 2026-11-26).
Every PR must compile and pass both test suites before it's called ready.

## Process

One worker per milestone, in order. Each opens a PR, compiles and runs tests, and owns it until it's
ready. You play it in the editor and merge. I review each PR against this plan before you do.
