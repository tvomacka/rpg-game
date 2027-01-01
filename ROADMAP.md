# Roadmap

What comes next and why. What the game is and the owner's decisions are in [DESIGN.md](DESIGN.md); this page only
says in what order we build it.

## How the game grows

- **One milestone per case.**
- **A new mechanic comes in through a case that uses it**, never ahead of it. A case doesn't have to bring one.
- **Cases also broaden or deepen the mechanics we have**, and some bring only world building.
- **GitHub milestones hold only the next milestone or two.** This page holds the longer view. When a milestone is
  done, the next one moves from here to GitHub.

## Now: [MVP — The first case](https://github.com/tvomacka/rpg-game/milestone/1) (nearly done)

One playable crime scene. v0.1.0 is released and waits on the first playtest
([#8](https://github.com/tvomacka/rpg-game/issues/8)); the milestone closes when #8 does. Content and history in
[Docs/MVP-plan.md](Docs/MVP-plan.md).

## Next: [M2 — Solid ground](https://github.com/tvomacka/rpg-game/milestone/2)

No new gameplay. It makes the base ready for a second case.

- Fix what the first playtest found.
- Refactoring: [#48](https://github.com/tvomacka/rpg-game/issues/48), [#49](https://github.com/tvomacka/rpg-game/issues/49),
  [#50](https://github.com/tvomacka/rpg-game/issues/50), [#51](https://github.com/tvomacka/rpg-game/issues/51),
  [#52](https://github.com/tvomacka/rpg-game/issues/52).
- The release script: [#42](https://github.com/tvomacka/rpg-game/issues/42).
- Czech: [#43](https://github.com/tvomacka/rpg-game/issues/43), after #51 and #52, which make it cheaper.
- Ends with [Release v0.2](https://github.com/tvomacka/rpg-game/issues/60).
- Parked: the layer asmdefs, [#53](https://github.com/tvomacka/rpg-game/issues/53), until a second game system needs them.

## Then: Case 2, the milkless cow

The second case is the milkless cow, [#26](https://github.com/tvomacka/rpg-game/issues/26) (owner, 2027-01-01). Mostly
the first case's mechanics with new content, to prove that a new case is new data, not new code. Which of the new
systems it brings in is still open. The flea-less dog, [#27](https://github.com/tvomacka/rpg-game/issues/27), stays an
idea for later. Case 2 is also the test of the authoring
tools (below): the first case a person could author without writing code.

## Later cases

Bigger new systems, each tied to the case that needs it: for example travel between regions (below) or magic traces
worked out from the rules of magic (DESIGN.md §3) instead of placed by hand. The systems still to come are listed in
DESIGN.md §9.

Travel between regions (DESIGN.md §8, [#10](https://github.com/tvomacka/rpg-game/issues/10)) comes in steps. Each is
a candidate for a case that needs it:

1. **Roads only, between two or three places:** a case where the time spent travelling matters, because traces fade
   or people move while the investigator is on the way.
2. **Off-road and wilderness speed:** a case whose place lies off the roads, or where cutting across is worth it.
3. **Noticing odd things on the way, and hidden locations:** a case found through something seen on the road (a
   withered grove) or a rumour that points to a hidden place.
4. **Dangerous roads and encounters, once combat exists:** a case where the shorter, more dangerous road may prevent
   a crime.

## The main story

About six main cases, plus optional ones. The first case is the first of them. Their order and what each must set up
are in [Docs/MainPlot.md](Docs/MainPlot.md) (**spoilers**). The list is a starting point and will change as we go
([#79](https://github.com/tvomacka/rpg-game/issues/79)).

## Before the main story: authoring tools

The main story and the game's main features are designed by people: a story writer and a level designer, with agents
helping on the same files. Their tools ([#64](https://github.com/tvomacka/rpg-game/issues/64)) must be ready before
the main story arc is written. The outline exists already, because the early cases have to prepare the later ones. The first step is in M2: content in hand-editable files and scenes laid out in Unity
([#52](https://github.com/tvomacka/rpg-game/issues/52)).

## Open decisions, and when they must be made

| Decision | Made by |
|---|---|
| Attributes and skills ([#9](https://github.com/tvomacka/rpg-game/issues/9)) | The first case that needs them |
| The game's title ([#35](https://github.com/tvomacka/rpg-game/issues/35)) | Before testing goes beyond friends |
| A Mac build for playtesters ([#59](https://github.com/tvomacka/rpg-game/issues/59)) | Not scheduled yet |
