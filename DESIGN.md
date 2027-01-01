# rpg-game — Design

> Single source of truth for the game. Replaces README gameplay sections, Docs/ideas.md and InternalDocs/*.
> Status: draft 4 (2026-11-28). Sections marked **OPEN** need a decision.

## 1. Pitch

An isometric open-world RPG in a medieval world where magic is everywhere — and so is magical crime.
You play an investigator who learns to read the traces magic leaves behind: on victims, on witnesses,
on plants, animals and stone. The world is free to explore; the investigations are what pull you through it.

## 2. Pillars

What every feature is measured against. If a feature serves none of these, it waits.

1. **Magic leaves traces.** Spells have physical and mental side-effects that a trained eye can spot
   (memory tampering → nausea, confusion; strong magic → withered plants, deformed wildlife,
   prematurely aged materials). This is the game's signature mechanic, not just flavour.
   What magic can and can't do, and exactly which traces it leaves, is fixed in §3 Rules of magic.
   It is presented as *magic leaves evidence*, never as *magic has a cost*: the intro, store text and trailers lead
   with the forensics.
2. **Many ways through.** Every case, quest or obstacle has more than one solution — talk, sneak, fight,
   use magic, or find evidence. Not every route is open to every character, but there is never only one.
3. **A world worth wandering.** No pressure to follow the main case. Side cases, hidden ruins and
   dungeons are found by paying attention — a rumour, a clue, an odd detail — not by map markers.
4. **Character is skills, not class.** Who you are is your attributes, skills and where you come from.

## Design principles

> The owner's standing rules (2026-12-06). Every feature and every line of content follows them. Unnumbered, so the section numbers others refer to stay as they are.

- **Consistency:** if two parts of the game work in a similar way, they look and behave the same as far as possible (the object window is the dialogue window, both titled with the name on the hover label; one text size everywhere; done options dimmed in both).
- **Observations only:** the game never states conclusions; only the ending says what happened.
- **Neutral titles:** journal topics and objects are named by person, place or thing, never by what they mean.
- **Gradual build-up:** nothing important is handed over at the first touch; ordinary things add nothing to the journal on their own.
- **Facts live once:** facts live once in data and are filled into texts; times are written in words.
- **Skill findings add only what the skill reveals,** never a repeat of what anyone can see.
- **A skill look replaces the plain look:** where there is a plain look at something and a skill way of looking at it, only one option shows: the skill one while trained, otherwise the plain one. It shows the plain look followed by the finding (objects and people alike); actions that do something else stay separate.
- **No pixel-hunting:** surfaces holding small things list them, with ordinary things among them.
- **No fake exits or doors:** anything that looks usable either works or says in character why not.
- **One window at a time:** a window opened from another (the gate's window, Close the case, "Are you sure?", the ending) hides the one underneath, or closes it when there is no way back; cancelling brings it back. Every window has the same fully opaque background, so nothing in the world or the HUD shows through text, and clicks never reach the world behind it.
- **The interface never leaks information:** asked options are dimmed, never removed or re-lit.

## Decisions

> The owner's decisions, each with a short name (#44). Code comments, tests and docs point to one by its name, like `(decision: opening-looks, PR #34)`, instead of retelling it. Where a principle above already says it, the line points there. The decision log (§13) keeps when and why; this list says what holds now. A new decision gets its line here in the PR that makes it. A decision about one case goes under that case's heading below, not in Docs/MVP-plan.md.

| Name | The decision | From |
|---|---|---|
| `spell-not-working` | Players only ever read "spell", never "working"; this document and the code may say "working". | Log 2026-12-08, PR #37 |
| `observations-only` | See the principle *Observations only*. | Principles |
| `neutral-titles` | See the principle *Neutral titles*. | Principles; log 2026-12-01 |
| `facts-live-once` | See the principle *Facts live once*. | Principles |
| `findings-add-only` | See the principle *Skill findings add only what the skill reveals*. | Principles |
| `skill-look-replaces-plain-look` | See the principle *A skill look replaces the plain look*. | Principles; log 2026-12-07, PR #34 |
| `ordinary-after-abnormal` | An ordinary sight (healthy herbs) is recorded only after an abnormal trace it waits for has been found (part of *Gradual build-up*). | PR #20 |
| `no-pixel-hunting` | See the principle *No pixel-hunting*: a surface holding small things lists them, and each is looked at on its own. | Principles; PR #33 |
| `four-per-container` | A container lists at most four things, and one that holds a clue always lists an ordinary thing too. | PR #34 |
| `art-never-leaks` | Every thing a container lists, ordinary ones included, has a model of similar size and detail; traces differ only in how they look, never in whether they are modelled. | PR #38 (#8) |
| `opening-looks` | Opening an object's window looks at it, every time; left and right click do the same; there is no "Look" option. | PR #34 |
| `object-window-is-dialogue-window` | The object window is the dialogue window, built by the same code: titled with the name on the hover label, with a scrolling history of what was shown and the options below. | Principles (*Consistency*); PR #33; log 2026-12-09 |
| `step-away-last` | An object window's last option is always "Step away", in the slot of the dialogue's "That's all for now"; it closes the window and ends presenting to that object. | PR #33 |
| `done-is-dimmed` | Asked questions and done actions are dimmed, stay clickable and keep their place, never removed; only questions add "(asked)". | Principles; PR #33, PR #34 |
| `one-window-at-a-time` | See the principle *One window at a time*. | Principles |
| `one-text-size` | All UI text uses one font (Noto Sans) and one size (20 at 1920×1080), set once in `UiStyle`. | Principles (*Consistency*); PR #33, PR #34 |
| `no-fake-exits` | See the principle *No fake exits or doors*. | Principles; PR #15 |
| `close-at-the-gate` | A case closes where the investigator leaves: in the MVP at the gate, never from the journal. | Log 2026-12-06 |
| `panel-never-gives-answer` | The Close the case panel builds the method from parts, every option there from the start; only the ending says what happened. | Log 2026-12-03 (#7) |
| `ending-exit` | The ending's Exit quits at once, with no question. | Log 2026-12-09, PR #40 |
| `present-by-drag` | Presenting is by dragging the whole journal entry or Conversations line; there is no Present button. | Log 2026-12-09, PR #40 |
| `two-named-then-counted` | A "Journal updated" notification names at most two topics, then "and N more". | PR #32 |
| `conversations-keep-place` | The journal's Conversations tab stays where the player left it, for each person; only the live dialogue window follows the newest line. | PR #25 |
| `quit-asks-once` | A Quit Game button beside the Journal button, in the same style, asks "Quit the game?" once (Quit or Cancel). | PR #34 |
| `skills-start-trained` | The demo starts with Arcane Sense and Medicine trained, since a tester can't switch skills on in a release build. | PR #34 |
| `intro-teaches-known-rules` | The intro teaches only the chosen known rules, in the Close the case panel's words, and names nothing from the case beyond its premise. | Log 2026-12-08, PR #37 |
| `credits-from-first-screen-and-ending` | The credits open from the first screen and the ending, not from the intro. | Log 2026-12-08, PR #37 |
| `playtest-log-consent` | The tester turns the playtest log on or off on the first screen; it is never sent anywhere. | Log 2026-12-04 (#31) |
| `logs-next-to-game` | Playtest logs go to a "Game Logs" folder next to rpg-game.exe, made only with the log on; if that can't be written, to the game's LocalLow folder. | PR #38 (#8) |
| `languages-are-data` | Another language is added with data only, no code. Until it is complete, normal builds don't offer it and never start in it, also on a computer in that language. | Owner, #43 |
| `errors-in-log-capped` | With the log on, errors in the game are logged, each distinct one at most 20 times, then counted. | Log 2026-12-09, PR #40 |
| `full-screen-default` | The first start of each version opens borderless full screen at the display's native resolution; Alt+Enter switches to a window, later starts keep the tester's choice, and start arguments win. | PR #34 |
| `fresh-build-folder` | Each build goes to a fresh folder under `Builds/staging`, so a copy of the game someone is playing never blocks a build. | PR #34 |
| `debug-panel` | A Debug panel under the Journal button (the button or F4), collapsed by default, only in the editor and development builds; its id view (F3) is off by default and shows ids at full text size. | PR #25 |
| `run-not-walk` | Characters move at 3.5 m/s, which is a run, so they use the run clip. | PR #15 (#11) |
| `travel-world-map` | See §8, *Travel between regions*, 1 and 2. | Log 2026-12-14 (#10) |
| `roads-discovered` | See §8, *Travel between regions*, 3. | Log 2026-12-14 (#10) |
| `off-road-slower` | See §8, *Travel between regions*, 4. | Log 2026-12-14 (#10) |
| `travel-time-matters` | See §8, *Travel between regions*, 5. | Log 2026-12-14 (#10) |
| `danger-waits-for-combat` | See §8, *Travel between regions*, 6. | Log 2026-12-14 (#10) |
| `hidden-need-discovery` | See §8, *Travel between regions*, 7. | Log 2026-12-14 (#10) |
| `parchment-world-map` | See §8, *Travel between regions*, 8. | Log 2026-12-14 (#10) |
| `trip-time-shown` | See §8, *Travel between regions*, 9. | Log 2026-12-14 (#10) |
| `travel-in-steps` | See §8, *Travel between regions*, 10. | Log 2026-12-14 (#10) |
| `case-editor-in-unity` | The case editor is a Unity editor window (Tools › Case Report), since its main user for now is the owner, who knows Unity: a read-only report with checks first, editing after. | Owner, 2026-12-16 (#66) |
| `arcane-sense-is-smell` | Reading traces tells only whether something was touched by magic, how strongly and how freshly. In the first case this is the skill Arcane Sense; later it is part of Arcane Investigation, which also reads diagrams (`arcane-investigation`, §3.14). | Owner, 2026-12-16 (#69), changed 2027-01-01 (#9) |
| `case-tool-apart` | The case model and the case editor stay apart from this game's code: their own folder (`Assets/CaseEditor`) and namespace, no game-specific names, the game giving its cases through `ICaseSource`. So they could be extracted later; nothing is built for the asset store now. | Owner, 2026-12-16 (#66) |
| `lead-with-forensics` | See §2, pillar 1: the magic is presented as leaving evidence, never as having a cost. | Owner, 2026-12-16 (#72) |
| `withering-found-after` | See §3, 15, 1. | Owner, 2026-12-16 (#72) |
| `sense-is-text` | See §3, 15, 2. | Owner, 2026-12-16 (#72) |
| `no-carried-detector` | See §3, 15, 3. | Owner, 2026-12-16 (#72) |
| `iron-is-folk-belief` | See §3, 15, 4. | Owner, 2026-12-16 (#72) |
| `our-own-words` | See §3, 15, 5. | Owner, 2026-12-16 (#72) |
| `mage-is-wick` | A mage is a "wick", never a "conduit" (§3, 5). | Owner, 2026-12-16 (#72) |
| `scene-owns-layout` | A case's layout is placed by hand in Unity's scene editor and saved in its scene, which is its only copy: a hand-moved object stays where it was put. The scene builder only replaces the scene's generated parts (UI, case and dialogue runners, the clock face, the NavMesh) and has no code that places the layout. | Owner, 2026-12-14 (#52) |
| `clues-by-id` | Object, clue and case content stays in Unity asset files, and these name a clue by its readable id, never by GUID, so a person can read and hand-edit them. Only the case's own list of clues refers to the clue files. A test over the real data names the file and the id of any mistake. | Owner, 2026-12 (#52) |
| `only-humans-playable` | The player character is always human; there are no other playable races. | Owner, 2026-12-31 (#9) |
| `creatures-show-the-land` | Magical creatures stand for the state of a place: where they live, and where they are missing, tells the investigator about the land (§4). | Owner, 2026-12-31 (#9) |
| `creatures-cant-cast` | No creature can cast magic (§3, 13). | Owner, 2026-12-31 (#9) |
| `creatures-born-not-made` | Magical creatures are born, never made: magic doesn't create life (§3, 13). | Owner, 2027-01-01 (#109) |
| `arcane-sense-ignores-creatures` | Arcane Sense, and Arcane Investigation after it, detects the use of magic, so it doesn't react to magical creatures (§3, 14). | Owner, 2027-01-01 (#109) |
| `baseline-attributes` | Six familiar attributes, 1 to 5 points each: Strength, Dexterity, Constitution, Intelligence, Perception, Charisma. They matter in investigation as much as in combat (§7). | Owner, 2027-01-01 (#9) |
| `nine-skills` | Nine skills: Arcane Investigation, Medicine, Lore, Deduction, Insight, Persuasion, Stealth, Melee, Archery, each untrained, trained or expert (§7). | Owner, 2027-01-01 (#9) |
| `no-skill-for-everyone` | No skill is given to every character: a skill everybody has is no choice. | Owner, 2027-01-01 (#9) |
| `anyone-can-try` | A check compares an attribute with a difficulty, without dice. Without the skill it is 2 harder, for an expert 2 easier (§7). | Owner, 2027-01-01 (#9) |
| `solvable-without-any-skill` | Every case can be solved without any particular skill, Arcane Investigation included. | Owner, 2027-01-01 (#9) |
| `arcane-investigation` | Arcane Investigation is the skill of reading what magic left behind, traces and diagrams. Arcane Sense is an inborn gift, not taught or learned; it isn't available for now. | Owner, 2027-01-01 (#9) |
| `deduction-only-compares` | Deduction points out which two things are worth comparing. It never says why, or what follows. | Owner, 2027-01-01 (#9) |
| `one-perk-from-the-mother` | Each character has one perk, and it comes from the mother. No other perks are picked or earned for now (§7). | Owner, 2027-01-01 (#93) |
| `perks-equally-useful` | The perks are about equally useful over the whole game. A case doesn't need something for each of them, because a perk can also pay off outside the cases. | Owner, 2027-01-01 (#93) |
| `mother-is-the-background` | The background the player picks is who their mother is, by her own trade. She gives a skill, an attribute point and a perk, no two the same, and she is alive (§7). | Owner, 2027-01-01 (#93) |
| `academy-skill` | The player also picks the skill they studied at the academy, any of the nine. Picking the mother's skill again makes them an expert in it. | Owner, 2027-01-01 (#93) |
| `starting-attributes` | Every attribute starts at 2, the mother adds 1, and the player places 4 more points. No attribute starts above 4 (§7). | Owner, 2027-01-01 (#93) |
| `combat-turn-based` | Combat is an integral part of the game, and it is turn-based (§9). | Owner, 2027-01-01 (#108) |
| `one-companion` | The main character travels with at most one companion at a time (§7). | Owner, 2027-01-01 (#108) |
| `fights-have-a-way-out` | Every fight has at least one other way out, such as talking, sneaking or fleeing, so no character needs combat skills to finish a case. | Owner, 2027-01-01 (#108) |
| `wasteland-takes-years` | Land stays dead only after being drained again and again for years; one working never does it (§3, 4). | Owner, 2026-12-31 (#9) |
| `case-graph-drawn` | The case report's Graph tab is the evidence flow (where → clue → side by side → answer → ending) in fixed columns, with highlight, "what if missed" and a skill filter, drawn by the tool itself (UI Toolkit in the window, inline SVG in the export), not Unity's GraphView or Mermaid. Its reachability is the report checks' own (`CaseReachability`). | Owner, 2026-12-16 (#70) |

### First case

| Name | The decision | From |
|---|---|---|
| `fenced-yard` | The yard is fenced on every side, so the player can't walk off; the gate is how the investigator came in and where the case is closed. | PR #33 |
| `back-and-front-sills` | The study's sills are "back" and "front", never "far" or "near"; the circle is about 1.8 m from the back sill and 4.3 m from the front one. | Log 2026-12-07, PR #34 |
| `life-sign-taught` | The intro teaches the signs of all four schools evenly, without the word "heart"; Mira's account of how she found Aldric is the second clue for Life, with no skill finding. The healer has no way to tell a Life death from a natural one. Life keeps two clues plus the taught sign. | Owner, 2026-12-16 (#69) |
| `heart-question-ordinary` | Hollen's "Did you know about his heart?" is an ordinary question from the start, and his answer isn't journaled; presenting Mira's word records it, side by side. | PR #25 |

## 3. Rules of magic

> Agreed with the owner 2026-11-27. Every case must be solvable using only these rules, and no case may rely on magic that breaks them. If a story needs a new rule, add it here first.

### 1. Quintessence
> **Player-facing term (owner, PR #37):** players only ever read "spell". "Working" below is the design's word for the same thing and never appears in the game.

All magic runs on one resource, **quintessence**, present in everything. Nobody can create it; magic only moves it. The stronger the effect, the more quintessence is drawn and the wider the area it is drawn from.

### 2. Traces are centred on the diagram
Every working has a **diagram**: a circle drawn on a surface, or the one on a scroll. Quintessence is drawn from around the diagram at the moment it fires, so the damage is centred **on the diagram, not on the target**. With a scroll, that is where its user stood.

### 3. Cost tiers
Workings are measured in rough tiers. Each tier needs about ten times the quintessence of the one below. Players reason in tiers, never exact numbers.

| Tier | Example working | Typical trace in an ordinary room |
|---|---|---|
| 1 | light, warmth, a small push on a mind | one wilted houseplant |
| 2 | erase a few minutes of memory, open a lock | a shelf of bread goes mouldy |
| 3 | erase an evening, heal a serious wound | a room's plants wither, metal tarnishes |
| 4 | kill a healthy person (targeted), a strong illusion | a room dies, clocks stop, the next room is affected |
| 5 | an effect on a whole building | a garden or street goes dead |

**Exploiting a weakness.** A working that exploits an existing weakness (a weak heart, old wounds, poison already in the body) can kill at a lower tier. The weakness has to be known to whoever commissions the working, so knowing about it is evidence.

### 4. Richness and how the draw spreads
- What holds quintessence, from most to least: **living people and animals → plants → recently dead organic matter → worked objects (forged metal, wound springs, carved wood) → raw stone and soil.**
- The draw starts at the diagram and spreads outward until the working is paid for. **It takes from plants, dead matter and objects first. It only reaches living creatures when those run out, or when a diagram is deliberately made to draw from them.**
- **So the size of a trace depends on both the working's strength and how rich the surroundings were.** The same tier-3 working leaves a small trace in a greenhouse and a huge one in a stone cellar.
- What a working takes from its own target is lost, never recovered, so magic is never a free source of energy.
- Drained places recover only as new life grows back: weeks, not hours.
- **Land drained again and again for years stops recovering** and stays dead. A single working never makes such a wasteland.

### 5. The wick: mages, scrolls and danger
- **Mage training is learning to be a wick:** letting the drawn quintessence flow through you into the working without it being taken from you.
- If the surroundings can't pay for a working, the wick itself burns. **A mage who runs short is drained, often fatally.** A trained mage feels the flow running dry and **can stop the working** before that happens.
- A **scroll** has a crude wick built into its diagram by the mage who made it. That shields an untrained user at first, but **a scroll cannot be stopped**: if the surroundings run dry, the rest is taken from the person using it.
- A **triggered circle** has nobody at its centre. If its surroundings can't pay, it takes from whoever set it off.
- **Any working strong enough can kill:** by design (a diagram made to draw from people: murder), or by carelessness (casting where there is too little else to draw from: manslaughter).

### 6. Fuel
Mages carry **fuel**, meaning living matter brought along to be drained: bundles of moss, potted herbs, and in darker trades caged birds. The law requires enough fuel for the strength of any working cast near people. A drained person shows greyed hair, sudden aging and exhaustion, which Medicine tells apart from the heart-failure death of a Life working's target.

### 7. Known and discoverable rules
- **Known rules** are what any trained investigator knows: taught in the opening, and allowed to be required by main cases.
- **Discoverable rules** are learned through the player's own experiments (practice scrolls, test materials, a pocket watch, the notebook). Examples: exact richness of materials, how far a draw spreads, how fast traces fade, how hiding magic leaves its own trace, and clocks as detectors. **They are never required for a main case.** They reward the player with shortcuts, extra dialogue options, more precise Arcane Sense readings and optional cases.
- **Folk beliefs** are things the world gets wrong ("the trace forms around the caster", "iron blocks magic"). The town watch and the healer believe them; a player who experiments knows better.

### 8. How materials react to the draw
| Material | Reaction |
|---|---|
| Living plants and animals | wither, sicken, die at the centre |
| Dead organic matter (bread, herbs, leather, wood) | dries out, moulds, rots |
| Metal | rusts, tarnishes |
| Mechanisms (springs, clocks, locks) | seize and stop |
| Stone and plaster | crumbles at the edges |

A **stopped clock** within the radius shows when a working fired. From tier 3 up, mechanisms close to the centre seize and stop; weaker workings leave them running.

### 9. Traces fade on a known schedule
Fresh for a few hours, readable for one to two days, gone within a week. Withered plants don't recover; trained senses can tell a fresh trace from an old one.

### 10. Diagrams, scrolls and triggers
- **Only trained mages can make a working diagram.** Drawing one puts a starting charge into it. Copying the lines without that charge produces nothing.
- **Scrolls** are portable diagrams. **Anyone** can use a scroll by following it; the scroll is consumed first, so each scroll works once. Making a scroll draws its starting charge at the mage's workshop, which leaves a lasting trace there. Places where scrolls are made are always surrounded by dead gardens.
- **Chalk circles** can be drawn on a floor or wall and given a **trigger** (for example, someone stepping on it). The working fires when the trigger is met, with nobody present.
- **A diagram drawn on site leaves two layers.** It takes its starting charge where it is drawn, so besides the strong trace from when it fires there is an older, fainter layer from when it was drawn. A scroll takes its charge at the workshop and leaves only one layer where it is used.
- **Targeting:** a working meant for one specific person needs a piece of their body (hair, nail, a few drops of blood) worked into the diagram. Without it, the working hits whoever sets it off.
- **Cost:** triggered and targeted workings are far more expensive than plain scrolls. Who could pay is a question in every case.

### 11. Schools and what they leave on the target
| School | What it does | Signs on the target |
|---|---|---|
| Life | drains or restores vitality | drained death looks like heart failure; pallor; cold skin |
| Mind | alters memory and feelings | nausea, lost time, confusion, memories that feel "borrowed" |
| Matter | changes or binds objects | warped, fused or unnaturally clean materials |
| Sight | illusions | a faint shimmer; witnesses repeat the same detail word for word |

### 12. Hiding magic is magic
A working that hides traces draws quintessence too and leaves its own fainter trace. A place that is suspiciously free of ordinary decay (no dust, no wilting) is itself a clue.

### 13. What magic cannot do
- No raising the dead, and no reading a dead person's memories.
- No seeing into the past.
- No reliable lie detection.
- **No creature can cast.** Every working comes from a diagram, and a person is behind every diagram. "A fairy did it" is never the answer to a case.
- **No creating life.** Magical creatures are born, never made by a spell.
- **No spell reveals who cast or commissioned a working.** Magic shows *what*, *where*, *when* and *how strongly*. *Who* is always found by investigation.

### 14. The investigator's senses
**Arcane Investigation** reads what magic left behind: traces and diagrams. In the first case, built before this skill was decided, reading traces is called **Arcane Sense**.

**Reading traces** works like a sense of smell: it tells whether something was touched by magic, how strong the trace is and how fresh. Comparing how strong the traces are is how the player works out where a draw was centred; no reading says so. It never names a person. It detects the use of magic, so it doesn't react to magical creatures.

**Reading a diagram** tells its school, its target and its trigger. It is a harder check than reading a trace, and it isn't in the MVP.

**Medicine** reads the signs on a body or a witness.

### 15. Our own magic
> Owner, 2026-12-16 (#72). These keep the magic and the investigation the game's own.

1. **Withering is evidence, not a show.** Drained plants and objects are found afterwards: uneven, measurable,
   pointing back to where the draw was. The player never watches living things wither as a working fires.
2. **Arcane Sense is text and reasoning,** never a highlight overlay: no glowing traces, no colour-filtered sense view,
   no footprints to follow.
3. **No carried magic detector.** No amulet, ring or medallion reacts to magic. Detectors are public and mundane:
   clocks and tickers (§4). A clock may be carried (the pocket watch in 7): mundane clockwork that only stops is not
   a magic detector.
4. **Iron stays a folk belief** (7). Nothing in the world truly blocks magic the way a special metal would.
5. **Our own words:** quintessence, working, draw, trace, diagram, scroll, wick (players read "spell", see
   `spell-not-working`). Never Chaos, Source, conduit, Places of Power, or a sorceress academy.

## 4. The world

- **Technology: late medieval.** Spring clocks, printing, mills, glass. No gunpowder.
- **Magic doesn't replace technology.** It damages its surroundings and is expensive, so everyday life runs on craft. Magic is used for what craft can't do: minds, healing, and crime.
- **Clocks are magic detectors.** A draw stops mechanisms, so cheap clockwork "tickers" guard bank vaults, courtrooms and bedrooms. Clockmakers matter, and a stopped clock is everyday evidence.
- **Printing can't copy magic.** Mages remain craftsmen with a guild monopoly; black-market scrolls are valuable and traceable.
- **Mages live apart.** Casting needs fuel and is dangerous near people, and people fear them, so mages live in secluded places: solitary towers, abandoned castles, the edge of the forest. Their surroundings show it: dead gardens and bare trees.
- **Law:** casting near people without enough fuel is a crime, and drawing from a person is murder. Scroll trade is licensed; there is a black market.
- **Land is a resource.** Forests, farms and noble gardens hold quintessence. Drain rights, ruined harvests and dead zones are sources of conflict.
- **Healing has a price.** Healing a person costs a garden's worth of life, so hospitals keep greenhouses, and a healer working in a crowded room endangers everyone around.
- **Creatures show the state of the land.** Magical creatures live only where the land suits them: fairies where a forest is untouched and clean, wraiths and will-o'-the-wisps in bogs, where they lure people to drown, genies in the deepest deserts. Where the quintessence is totally drained, they disappear. A missing creature is a clue.
- **The people of the drained lands.** People who live where the land is totally drained may be horribly disfigured and mutated. It happens slowly, over years, and is worse for children born there. It shows as something missing, never something grown: stunted, hairless, blind, old at thirty, but no extra limbs. The rest of society hates them. They form small outcast tribes and live off the scraps they find there.

## 5. Not in this game (for now)

Explicit, so they stop creeping back in:

- Procedural terrain or procedural world generation — the world is hand-built.
- Character classes.
- Free / third-person camera.
- Multiplayer.
- Seasons and weather — **deferred**, not rejected; revisit after the first playable region.
- Crafting and trading — deferred until the investigation loop is fun.

## 6. Core loop

**Investigation loop (one case):**
1. *Hook* — a case reaches you (a commission, a rumour, a body).
2. *Examine* — inspect places, objects and people; your skills decide what you notice.
3. *Interview* — dialogue with witnesses and suspects; clues and reputation unlock options.
4. *Deduce* — the player connects clues into conclusions themselves (e.g. names the culprit and
   presents evidence). Skills decide what you *notice*, never what you *conclude*.
5. *Resolve* — act on it: arrest, confront, bargain, cover up, or get it wrong. A case can be solved
   wrongly or failed; the game goes on and the consequences stick.

**Exploration loop (between cases):** travel → notice something → follow it → find a location,
side case or reward → it feeds back into skills, reputation or future cases.

## 7. Player character

- **Human only.** There are no other playable races (`only-humans-playable`).
- **Attributes** (`baseline-attributes`), 1 to 5 points each: Strength, Dexterity, Constitution, Intelligence,
  Perception, Charisma.
- **Skills** (`nine-skills`), each untrained, trained or expert:

  | Skill | What it's for |
  |---|---|
  | Arcane Investigation | Reading what magic left behind: traces and diagrams (§3.14) |
  | Medicine | Bodies, wounds, poisons, illness |
  | Lore | Law, history, customs, creatures |
  | Deduction | Pointing out which two things are worth comparing, never why or what follows |
  | Insight | Noticing how people behave, never whether they lie |
  | Persuasion | Convincing, bargaining, lying |
  | Stealth | Sneaking, locks, taking things unseen |
  | Melee | Close fighting |
  | Archery | Fighting from a distance |

- **Checks** (`anyone-can-try`): a check names an attribute, a skill and a difficulty, and any attribute can go with any
  skill. It passes when the attribute reaches the difficulty. Without the skill the difficulty is 2 higher, for an
  expert 2 lower. There are no dice. Example: that magic seized the stopped clock's spring is Perception + Arcane
  Investigation, difficulty 3, so an untrained character needs Perception 5, a trained one 3 and an expert 1.
- **A failed check shows the plain fact** anyone can see (the clock has stopped), never something false.
- **Nobody needs a particular skill** to solve a case (`solvable-without-any-skill`), and no skill is given to everyone
  (`no-skill-for-everyone`).
- **The first case is older than these rules:** it has two skills, Arcane Sense and Medicine, both trained
  (`skills-start-trained`), and no attributes.
- **Character creation** (#93): the player picks a name, a gender, a ready-made portrait, their mother and the skill they
  studied at the academy.
- **The mother** (`mother-is-the-background`) gives one trained skill, one attribute point and one perk:

  | Mother | Skill | +1 to | Perk | What it opens |
  |---|---|---|---|---|
  | Milkmaid on the baron's estate | Lore | Constitution | Raised on the Land | Sick animals, spoiled food, dying soil |
  | Wealthy merchant | Persuasion | Charisma | Head for Figures | Prices, contracts, debts |
  | Midwife | Medicine | Intelligence | Behind Closed Doors | What families hide about births, illness and deaths |
  | Smuggler | Stealth | Dexterity | False Bottoms | Hiding places and smuggled goods |
  | Huntress | Archery | Perception | Tracker | Tracks, and what doesn't belong there |

- **The academy** (`academy-skill`) teaches every skill. The player picks one: a second trained skill, or the mother's
  skill again to start as an expert in it.
- **Starting attributes** (`starting-attributes`): every attribute starts at 2, the mother adds 1, and the player places 4
  more points, with none above 4. So a new character is good at two or three things and can still grow to 5. Someone
  average without the skill passes no check; that is fine, because the plain facts are free and no case needs a skill.

  | At the start | Hardest check it passes |
  |---|---|
  | Attribute 2, untrained | None |
  | Attribute 2, trained | 2 |
  | Attribute 4, untrained | 2 |
  | Attribute 4, trained | 4 |
  | Attribute 4, expert | 6 |

- **Perks** have no difficulty: a perk adds a line or an observation nobody else gets, and no case needs one. They also
  work outside the cases, so that all five are about equally useful over the whole game (`perks-equally-useful`):
  - Raised on the Land calms animals and creatures, and reads the state of the land on the road.
  - Head for Figures may lower prices in shops, once the game has them.
  - Behind Closed Doors makes ordinary people trust the character sooner.
  - False Bottoms knows the black market and who sells there.
  - Tracker may help to find hidden places.
- No classes.
- **One companion at a time** at most, never a party (`one-companion`).

## 8. World map and exploration

- Medieval setting, high magic. Wilderness with creatures, camps, settlements, dungeons, ruins.
- Not all areas are safe for a weak character; not everything is visible — some locations exist
  only once you have the information that points to them.
- **Hand-built terrain** using Unity's terrain tools (heightmaps painted or imported, not generated).
- Isometric constraint: you can't see landmarks on the horizon, so discovery comes from
  information (rumours, maps, clues), local detail, and fog-of-war — not from vistas.
- World is a set of **connected regions** (each its own scene), joined by the world map (below) and
  loaded as needed. Lets each region be hand-built and tested on its own.
- Day/night cycle: in scope after MVP (NPC schedules make it matter for investigations).

### Travel between regions

> Owner, 2026-12-14 (#10), inspired by the Fallout 2 world map. Not in the MVP.

1. **Leaving a region opens the world map.** Within a region the player walks. Walking to its edge opens the world
   map, and travel between regions happens there. It can also open from a dialogue (hiring a guide or a cart) or from
   an exit point in the region, as an option in that exit's window: the first case's gate could one day offer it
   beside "Close the case and give your account". The MVP gate stays as it is.
2. **Roads join places.** The map is a network of places (towns, crossroads) joined by roads, each with a length.
   Clicking a destination makes the character follow the quickest route along the roads the player knows.
3. **Roads are discovered.** Only known roads are on the map. The player learns a road by walking it, from people,
   or from a map they buy or find.
4. **Off-road is slower.** The player can leave the road (click a spot in the wilderness, or head straight for a
   place), but wilderness is slower per distance than road. So roads are the way between towns; off-road pays only
   where the road winds, or to reach a place no road leads to.
5. **Travel time is a stake.** Every trip costs time, and the world goes on meanwhile: traces fade (§3, 9), people
   move, crimes happen. The main story uses this for hard choices (§12).
6. **Danger waits for combat.** Dangerous roads and encounters come once combat exists, and there is no filler
   danger before. Then comes the choice of a shorter, more dangerous road to prevent a crime.
7. **Hidden places need discovery.** A hidden location gets onto the map only through information (a rumour, a
   clue, a map) or something odd the player notices on the way, where skills decide what they see (a withered grove
   is a magic trace). Walking near one doesn't reveal it, except in rare deliberate cases.
8. **A parchment map.** The world map is a parchment that fills in as the player learns the land: medieval, or in
   the style of baroque two-hemisphere world maps (the style only, not the whole world).
9. **The trip time is shown first.** The world map shows how long a trip will take before the player sets off, so
   a choice that costs time is made knowingly.
10. **It comes in steps,** each through a case that uses it. The steps are in ROADMAP.md, *Later cases*.

## 9. Systems

| System | Role | When |
|---|---|---|
| Movement & camera | Click-to-move (NavMesh pathfinding); isometric orthographic camera, smooth follow | MVP |
| Interaction | Hover highlights interactables; click to walk there and use/inspect/talk | MVP |
| Clue inspection | Examine objects/people; skill checks reveal traces | MVP |
| Dialogue | Branching; gated by clues, reputation, skills; changes game state | MVP |
| Case journal | One topic per subject (a person, place or object), gaining lines as the investigation goes on | MVP (minimal) |
| Combat | Turn-based: the main character and at most one companion; every fight has another way out (`fights-have-a-way-out`) | After MVP |
| Stealth | Avoid detection as an alternative route | After MVP |
| Magic (player) | Spells, including investigative ones | After MVP |
| Reputation | Affects dialogue and outcomes | After MVP |
| Inventory | Items, evidence | After MVP (evidence first) |
| Day/night | NPC schedules, lighting | After MVP |
| Travel | World map between regions: known roads, travel time (§8) | After MVP, in steps |
| Seasons/weather, crafting, trading | — | Deferred |

## 10. MVP — "The first case"

One small, playable crime scene, with placeholder art. It proves the investigation loop, not the engine.

- One small hand-built area (a house and its yard, or a village corner).
- Click-to-move player with the isometric camera.
- About 10 inspectable clues plus what the NPCs say, at least one magical trace (e.g. withered plants near the window).
- 2 NPCs to interview; skill checks reveal extra options, and at least one contradiction is caught by presenting a journal entry.
- A minimal journal listing found clues.
- An ending that differs depending on what you found (at least a right and a wrong conclusion).

Done when a stranger can play it in 10–15 minutes and reach a conclusion without help.

The case content, milestones and verification steps are in **[Docs/MVP-plan.md](Docs/MVP-plan.md)**.

## 11. Tech stack

- Unity 6.3 LTS, URP, new Input System, Cinemachine (orthographic follow), AI Navigation (NavMesh) for click-to-move.
- Yarn Spinner for dialogue (variables and commands drive clues and game state).
- Base data in ScriptableObjects (clues, NPCs, character stats). Keep it simple until a second use appears.
- Tests: unit tests for deterministic logic (clue/journal state, dialogue conditions);
  play-mode tests only where they pay for themselves.
- PC (Windows) first.

## 12. Open questions

1. ~~**Final lists** of attributes and skills.~~ Decided: six attributes and nine skills (§7).
2. ~~**Deduction UI:** how the player states a conclusion~~ Decided: the "Close the case" panel (Docs/MVP-plan.md, M5), opened at the gate in the MVP.
3. ~~**Region travel:** walk to the edge, or a travel map between known places?~~ Decided: both. Walking to a
   region's edge (or a dialogue, or an exit point) opens a world map of the roads and places the player knows (§8,
   *Travel between regions*).
4. **Main story:** outlined in [Docs/MainPlot.md](Docs/MainPlot.md) (spoilers), not written yet. Owner's note (2026-12-14): it should use travel time (§8, *Travel between
   regions*, 5) for hard choices, e.g. saving a loved one from certain death or losing a clue needed to find the main
   villain.

## 13. Decision log

| Date | Decision |
|---|---|
| 2026-01-26 | Unity LTS, URP, Input System, Cinemachine, Yarn Spinner; PC first. |
| 2026-01-26 | Orthographic isometric camera. |
| 2026-11-25 | Genre is open-world RPG; investigation is the plot and core loop. |
| 2026-11-25 | Camera stays isometric. |
| 2026-11-25 | No procedural terrain; the world is hand-built. |
| 2026-11-25 | Investigation is a core mechanic (traces, clue inspection, clue-gated dialogue), not only plot. |
| 2026-11-25 | Click-to-move replaces WASD (and the E-to-interact key). |
| 2026-11-25 | The player deduces; skills only reveal clues. |
| 2026-11-25 | Cases can be failed or solved wrongly; the game continues. |
| 2026-11-25 | World is connected hand-built regions, one scene each. |
| 2026-11-25 | MVP replaced: one playable crime scene instead of movement/terrain/lever tech demo. |
| 2026-11-25 | Existing Unity project to be discarded and recreated. |
| 2026-11-27 | All magic runs on quintessence, present in everything; magic only moves it, never creates it. |
| 2026-11-27 | Traces are centred on the diagram (the circle or scroll), not on the target. |
| 2026-11-27 | Only trained mages can make diagrams and scrolls; anyone can use a scroll, once. |
| 2026-11-27 | Chalk circles can be triggered (fire with nobody present) and targeted (needs a piece of the target's body); both cost far more than a plain scroll. |
| 2026-11-27 | First case reworked around a triggered, targeted chalk circle drawn by a mage Hollen hired. |
| 2026-11-28 | Cost tiers, each about ten times the one below; richness order; living creatures are drained last unless a diagram is made to draw from them. |
| 2026-11-28 | Mage training means being a wick and being able to stop a working; scrolls can't be stopped; running short is fatal. |
| 2026-11-28 | Mages carry fuel, required by law near people; mages live apart. |
| 2026-11-28 | Late medieval technology, no gunpowder. |
| 2026-11-28 | Discoverable rules are a reward only, never required for main cases. |
| 2026-11-28 | Traces will be simulated after the MVP; until then clues are placed by hand but stored as data. |
| 2026-11-28 | A diagram drawn on site takes its starting charge there, leaving an older, fainter layer under the trace from when it fires. |
| 2026-11-28 | From tier 3 up, mechanisms close to the centre of the draw seize. |
| 2026-11-28 | First case uses a tier-3 working that exploits Aldric's weak heart. |
| 2026-11-28 | A working that exploits a known weakness can kill at a lower tier; knowing about the weakness is evidence. Tier 4 is killing a healthy person. |
| 2026-11-28 | MVP case: about 8–9 inspectable clues; the traces around the desk are one clue. |
| 2026-12-01 | The traces near the desk are separate clues with neutral titles (about 10 inspectable clues). The player works out where the draw was centred; no clue says it. |
| 2026-12-03 | Confronting is presenting a journal entry in conversation (#24); it replaces clue-gated confrontation options. Contradictions are recorded side by side as observations, never as conclusions. |
| 2026-12-03 | Closing a case (#7): the player names a culprit and builds the method from independent parts (how it fired, school, target, what killed him). Every option is there from the start and none is unlocked by clues, so the panel never gives the answer away. Only the ending states what happened. |
| 2026-12-03 | The journal is topic-based (#29): one entry per subject with a neutral title (a person, place or object), gaining lines as the investigation goes on: observations, statements (who said it), skill findings and contradictions (two statements side by side, no verdict). One notification per event. Presenting presents a topic, and a reaction may depend on which lines it has. |
| 2026-12-04 | Playtest builds (#31): a Windows zip, no Unity needed; semantic versioning pre-1.0 (0.1.0 first) from a `VERSION` file; a local playtest log the tester turns on or off on the first screen, never sent anywhere. |
| 2026-12-07 | The study's two windowsills are named by where they are, "back" and "front" (front = the gate's side), never "far" or "near"; the desk, rug and circle sit under the back window so the drained back sill is plainly nearer the circle (about 1.8 m) than the untouched front sill (about 4.3 m) (owner, PR #34). |
| 2026-12-07 | Design principle added (owner, PR #34): a skill look replaces the plain look (the desk's bottle with Medicine, Hollen's look-over with Arcane Sense). |
| 2026-12-06 | "Design principles" section added after the pillars: the owner's standing rules (consistency, observations only, neutral titles, gradual build-up, facts live once, skill findings add only what the skill reveals, no pixel-hunting, no fake exits, the interface never leaks information). |
| 2026-12-08 | Intro screens (#36), after the playtest first screen: who you are, the world and magic, how spells are cast, the case, the controls; Next and Back on each, skip all, the playtest log records read or skipped. They teach only these known rules, in general terms and in the Close the case panel's words: what quintessence is; a mage draws a diagram and the spell draws from what is around it, people and animals last (not how far the draw reaches); only mages make diagrams and scrolls, and a scroll works once for anyone; a diagram can be set to go off on its own; a spell meant for one person needs something from their body; a spell can exploit a weakness its target already has (owner, PR #37). They explain every world term used in play and name nothing from the case beyond its premise. The credits open from the first screen and the ending, not in the intro (owner, PR #37). |
| 2026-12-08 | The player-facing word is **spell**, never "working" (owner, PR #37): the intro, dialogue, findings and endings say "a Mind spell", "the spell was cast", "no spell". This document and the code may still say "working" for the same thing. |
| 2026-12-09 | The conversation window has a title, the same as an object window (owner, PR #38; #39): the person's name, identical to their hover label, in the same place and style, fixed above the scrolling conversation. |
| 2026-12-09 | Owner, PR #40: the ending has an **Exit** button (after Credits and Start again) that quits at once, with no question, since the case is over. Presenting is by **dragging the whole journal entry** (or the whole Conversations line); the Present button is gone, because it was easy to click by mistake and a click never presents. With the log on, the playtest log also records **errors** inside the game (each distinct one at most 20 times, then counted), and names Unity's own log for a crash; the first screen says so. |
| 2026-12-06 | Cases close where the investigator leaves: in the MVP at the gate ("Close the case and give your account" opens the Close the case panel; the journal has no such button). In the open world, by reporting to someone. |
| 2026-12-10 | "Decisions" list added after the principles (#44): every owner decision has a short name there, and code, tests and docs point to it by that name instead of retelling it. |
| 2026-12-14 | Travel between regions (owner, #10), inspired by the Fallout 2 world map: walking to a region's edge, a dialogue or an exit point opens a parchment world map; the character follows known roads, which are discovered; off-road is slower; every trip costs time while the world goes on, and the map shows that time before setting off; danger waits for combat; hidden places need discovery; it comes in steps, each through a case. The rules are in §8; the main story's use of travel time is noted in §12. |
| 2026-12-16 | Arcane Sense is like a sense of smell (owner, #69): it tells whether something was touched by magic, how strongly and how freshly, never a diagram's school, target or trigger; that is a later skill, Diagram lore (working name). The intro teaches the signs each school leaves; the first case gets Mira's account of how Aldric looked when she found him, and its traces now point to how the spell fired. |
| 2026-12-16 | Case editor (owner, #66): a Unity editor window, report first and editing after; the tool and its case model are kept apart from the game's code so they could be extracted. |
| 2026-12-16 | Our own magic (owner, #72): the magic is presented as leaving evidence, not as having a cost; withering is found afterwards, never watched; Arcane Sense is text, never a highlight overlay; no carried magic detector, though a carried clock is fine; iron stays a folk belief; the game uses its own words, so the mage of §3, 5 is now a "wick" (it was "conduit"). Why: players shouldn't read the magic and investigation as a copy of the Witcher (the books, the Netflix series, The Witcher 3's witcher senses) or of Arcanum. The rules are in §2 (pillar 1) and §3, 15. |
| 2026-12-16 | Case graph (owner, #70, after trying a mockup): the case report gets a Graph tab, the evidence-flow graph with highlight, "what if missed" and a skill filter, drawn by the tool itself (decision `case-graph-drawn`). |
| 2026-12-31 | Humans and creatures (owner, #9): only humans are playable. Other beings aren't races to pick but signs of the land's condition (fairies, wraiths, will-o'-the-wisps, genies), and none of them can cast magic. Totally drained land loses its magical life, and the people living there are disfigured outcasts. Land stays dead only when it is drained again and again for years; living there slowly takes something from people and never adds anything. |
| 2027-01-01 | Magical creatures (owner, #109, from the idea of a hut that walks on a chicken leg): they are born, not made, because magic doesn't create life. Arcane Sense doesn't react to them: it detects the use of magic, now or from the traces it left, and a creature is neither. |
| 2027-01-01 | Combat (owner, #108): an integral part of the game, as in Fallout 1 & 2 and Baldur's Gate 1 & 2, without hurting the story. It is turn-based (it was "real-time"), and the main character has at most one companion at a time. Every fight has another way out. |
| 2027-01-01 | Attributes and skills (owner, #9): six baseline attributes that matter in investigation as much as in combat; nine skills with three levels; checks compare an attribute with a difficulty and the skill changes that difficulty, so anyone can try. No skill is given to everyone, and every case can be solved without any particular one. Arcane Investigation replaces Arcane Sense and Diagram lore as the skill for reading traces and diagrams; Arcane Sense is an inborn gift that waits with the perks, which are left out for now. Reasoning is a skill (Deduction), limited so that it never solves the case. |
| 2027-01-01 | Character creation (owner, #93): the background is the mother, described by her own trade (milkmaid, wealthy merchant, midwife, smuggler, huntress), each with her own skill, attribute point and perk. The academy gives a second skill, any of the nine; the same skill again means expert. Perks come back in this small form only. They needn't appear in every case, but must be about equally useful over the whole game, also outside the cases. |
| 2027-01-01 | Starting attributes (owner, #93): 2 in each, 1 more from the mother and 4 placed by the player, none above 4. A new character is good at two or three things and has room to grow. |

## 14. Influences

Elder Scrolls (freedom, rich world), Fallout 1 & 2 (isometric, many solutions), Planescape: Torment
(dialogue as gameplay), VtM Bloodlines (abilities that open dialogue).
