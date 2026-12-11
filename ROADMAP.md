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

## Then: Case 2

Mostly the first case's mechanics with new content, to prove that a new case is new data, not new code. Candidates,
not chosen yet: [#26](https://github.com/tvomacka/rpg-game/issues/26) (the milkless cow) and
[#27](https://github.com/tvomacka/rpg-game/issues/27) (the flea-less dog).

## Later cases

Bigger new systems, each tied to the case that needs it: for example travel between regions
([#10](https://github.com/tvomacka/rpg-game/issues/10)) or magic traces worked out from the rules of magic
(DESIGN.md §3) instead of placed by hand. The systems still to come are listed in
DESIGN.md §9.

## Open decisions, and when they must be made

| Decision | Made by |
|---|---|
| Races, attributes and skills ([#9](https://github.com/tvomacka/rpg-game/issues/9)) | The first case that needs them |
| How the player travels between regions ([#10](https://github.com/tvomacka/rpg-game/issues/10)) | The first case that needs it |
| The game's title ([#35](https://github.com/tvomacka/rpg-game/issues/35)) | Before testing goes beyond friends |
| A Mac build for playtesters ([#59](https://github.com/tvomacka/rpg-game/issues/59)) | Not scheduled yet |
