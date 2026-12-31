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

## Add an object

- **A plain prop:** drag its prefab from `Assets/_Project/Prefabs/Props` into `Level/Props`. Everything under `Props`
  bakes as not walkable, so the player walks round it.
- **A case object** (something the player can look at):
  1. Create its content: **Create > RpgGame > Interactable** in `Assets/_Project/Data/Interactables`, named like the
     object (`Kitchen_Hearth`), and fill in its name, Look text, actions and clues there.
  2. In the scene, add an empty object under `Level/Interactables` (or under `WalkableInteractables` if the floor under it
     must stay walkable, like the rug), with the same name. Start the name with the room: `Study_`, `Kitchen_` or `Yard_`
     (the tests check that the object is used from its own room).
  3. Add an **Interactable** component and set **Definition** to the asset from step 1.
  4. Add a child `InteractionPoint` on open floor in front of it, and drag it into the Interactable's **Interaction Point**.
  5. Put its models under it as children.
  6. A thing on it that its window lists (like the bottle on the desk) is a child model with an **ItemModel** component
     whose id is the id of the action that looks at it, and a **NavMeshModifier** with *Ignore From Build* ticked. Every
     such action needs its model, and every model its action (rule `art-never-leaks`; `FirstCaseVisibleTracesTests`).

## Where the scene and the case data must agree

Some facts are in both, and a test fails when they don't match:

- **The chalk circle's position** is also the **Diagram Position** of the five clues of its draw: `chalk_circle`,
  `circle_two_layers`, `withered_herbs`, `tarnished_inkstand` and `stopped_clock` (in `Assets/_Project/Data/Case/Clues`).
  Move the circle, and change all five. The objects the draw affected must also stay nearer the circle than the front
  windowsill (decision `back-and-front-sills`).
- **Names the clue data uses:** a clue's **Affected Objects** names objects in the scene (`Inkstand`, `Bread`, `Herbs`,
  `Study_BackSill`, `Study_Clock`, `Study_ChalkCircle`). Don't rename these, or rename them in the clue too.
- **The clock's time** is the `stopped_at` fact on the `stopped_clock` clue. Don't turn the hands by hand: change the fact
  and rebuild, and the face is redrawn on whichever object grants that clue.
- **The NavMesh** is baked from the layout. After moving anything solid it is out of date until you rebuild.

## After any edit

1. Save the scene.
2. **RpgGame > Rebuild FirstCase Scene.** It rebakes the NavMesh and updates the generated parts; your layout stays as
   it is. If a scene has unsaved changes it asks to save them first (or cancel); it never throws them away.
3. Run the tests: `.\run-unity.ps1 -RunEditModeTests -RunPlayModeTests` (see [Testing.md](Testing.md)). They catch an
   interaction point off the NavMesh or in the wrong room, a missing content asset, a trace or diagram that no longer
   matches the scene, an out-of-date NavMesh or clock face.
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
