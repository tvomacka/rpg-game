# Level design: editing a scene by hand

A case's layout lives in its scene, placed by hand in Unity's scene editor (decision `scene-owns-layout`, #52). For the
first case that is `Assets/_Project/Scenes/FirstCase.unity`. What an object *is* (its name, texts, actions, clues) is
not in the scene but in its asset in `Assets/_Project/Data/Interactables`.

## What is yours, and what is generated

**Yours (the scene keeps it):** everything under `Level` (house, walls, floor, fence, props, the case's objects and
their art, the NPCs), `WalkableInteractables` (the rug and the chalk circle), `House_Interior` (the roof), `ClickMarker`,
`Player` (where the player starts), `IsoCamera`, `Main Camera` and `Directional Light`. A rebuild never touches these, and
anything you add under them or as a new root stays.

**Generated (a rebuild replaces it):** the roots `EventSystem`, `InteractionUI`, `Case`, `DialogueUI`, `Dialogue`,
`JournalUI`, `QuitGameUI`, `CreditsUI`, `CloseCaseUI`, `PlaytestConsentUI` and `PlaytestRecorder`, the clock's face (the
`Mark_*`, `HourHand` and `MinuteHand` pieces on `Study_Clock`), the baked NavMesh, and the materials in
`Assets/_Project/Art/Placeholder`.

## Move an object

1. Select the object's root, the one with the **Interactable** component (for example `Level/Interactables/Study_SideTable`),
   and move it. Its models and its `InteractionPoint` move with it.
2. Check that each interaction point (the child `InteractionPoint`, and `InteractionPoint_Outside` on the front sill)
   still stands on open floor in the object's own room, where the player can walk to it. Move the point on its own if not.
3. Save the scene (Ctrl+S) and run what is in [After any edit](#after-any-edit).

A plain prop (a stool, a barrel) is moved the same way, under `Level/Props`.

**The chalk circle** (`WalkableInteractables/Study_ChalkCircle`, hidden until the rug is lifted, so switched off in the
scene) is moved the same way, and **no clue needs editing**: the clues of its draw name the object, and the scene alone
says where it is. Keep it under the rug, clear of the rug once folded back, and at least twice as far from the front
windowsill as from the back one (decision `back-and-front-sills`): the tests check all three.

## Add an object

- **A plain prop:** drag its prefab from `Assets/_Project/Prefabs/Props` into `Level/Props`. Everything under `Props`
  bakes as not walkable, so the player walks round it.
- **A case object** (something the player can look at):
  1. Create its content: **Create > RpgGame > Interactable** in `Assets/_Project/Data/Interactables`, named like the
     object (`Kitchen_Hearth`), and fill in its name, Look text, actions and clues there.
     A clue is named by its id, typed as text (see [Naming a clue](#naming-a-clue)).
  2. In the scene, add an empty object under `Level/Interactables` (or under `WalkableInteractables` if the floor under it
     must stay walkable, like the rug), with the same name. Start the name with the room: `Study_`, `Kitchen_` or `Yard_`
     (the tests check that the object is used from its own room).
  3. Add an **Interactable** component and set **Definition** to the asset from step 1.
  4. Add a child `InteractionPoint` on open floor in front of it, and drag it into the Interactable's **Interaction Point**.
  5. Put its models under it as children.
  6. A thing on it that its window lists (like the bottle on the desk) is a child model with an **ItemModel** component
     whose id is the id of the action that looks at it, and a **NavMeshModifier** with *Ignore From Build* ticked. Every
     such action needs its model, and every model its action (rule `art-never-leaks`; `FirstCaseVisibleTracesTests`).

## Naming a clue

Every clue has a readable **Id** in its own asset in `Assets/_Project/Data/Case/Clues` (`rug_askew`). Objects, their
actions, topics, answers and other clues name it by that id, in the Inspector or in the asset file with a text editor:

```yaml
  Clues:
  - rug_askew
```

- **A new clue** is also added once to the **Clues** list of the case (`Data/Case/FirstCase.asset`): drag its file in. That
  list is the only place that refers to a clue's file; everything else uses the id.
- **A typo isn't caught while you type.** The tests catch it and say where, for example `Study_Rug.asset: Clues: no clue
  of case 'stopped_clock' has the id 'rug_askw'` (`ClueReferencesTests`). In the running game it is an error in the Console.
- **Renaming an id** means renaming it everywhere, in the dialogue (`.yarn`) too. The tests list what you missed.

## Where the scene and the case data must agree

Some facts are in both, and a test fails when they don't match:

- **Names the clue data uses:** a magical clue names scene objects: the ones its trace shows on (**Affected Objects**:
  `Inkstand`, `Bread`, `Herbs`, `Study_BackSill`, `Study_Clock`, `Study_ChalkCircle`) and the one its draw is centred on
  (**Draw Centre**: `Study_ChalkCircle`, or `Kitchen_ScrollUsed`, an empty object under `Level` that marks where the
  scroll's user stood). Move them freely, but don't rename them, or rename them in the clue too.
- **What a draw reached:** the objects the circle's draw affected must stay nearer the circle than the front windowsill
  (decision `back-and-front-sills`).
- **The clock's time** is the `stopped_at` fact on the `stopped_clock` clue. Don't turn the hands by hand: change the fact
  and rebuild, and the face is redrawn on whichever object grants that clue.
- **The NavMesh** is baked from the layout. After moving anything solid it is out of date until you rebuild.

## After any edit

1. Save the scene.
2. **RpgGame > Rebuild FirstCase Scene.** It rebakes the NavMesh and updates the generated parts; your layout stays as
   it is. If a scene has unsaved changes it asks to save them first (or cancel); it never throws them away.
3. Run the tests: `.\run-unity.ps1 -RunEditModeTests -RunPlayModeTests` (see [Testing.md](Testing.md)). They catch an
   interaction point off the NavMesh or in the wrong room, a missing content asset, a trace that names something not in
   the scene, an out-of-date NavMesh or clock face.
4. Commit the scene together with `FirstCase/NavMesh-Level.asset` and its `.meta`: a rebuild makes a new NavMesh file,
   and the scene points at it.

## Don't edit by hand

- **Anything under a generated root** (listed above). A rebuild deletes and remakes those roots, so whatever you put
  there is lost. Their look and contents come from the builder, one file per screen or other part:
  `Assets/_Project/Editor/FirstCaseSceneBuilder.<Part>.cs`.
- **The clock's face pieces**, `NavMesh-Level.asset`, and the materials in `Assets/_Project/Art/Placeholder`: they are
  regenerated (their colours are in `FirstCaseSceneBuilder.Art.cs`).
- **The prefabs in `Assets/_Project/Prefabs`**, made by `PlaceholderArtBuilder`; and nothing in `Assets/ThirdParty` (rule S5).
- **An object's texts in the scene:** they are in its asset in `Data/Interactables`.

## When two branches both changed the scene

A rebuild gives the generated objects new internal ids, so the scene file changes in many lines even when nothing you
see changed. When merging two branches that both changed `FirstCase.unity`:

- **Neither changed the layout** (only rebuilt): take either side's scene, then rebuild.
- **One changed the layout:** take that side's scene, then rebuild.
- **Both changed the layout:** the layout parts must really be merged. Take one side, redo the other side's layout edits
  by hand in the scene editor, then rebuild. Don't "take theirs" blindly: it silently drops the other side's moves.

Then run the tests as above.
