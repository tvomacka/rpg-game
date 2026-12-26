# rpg-game

An isometric open-world RPG in a medieval world where magic is everywhere — and so is magical crime.
You play an investigator who learns to read the traces magic leaves behind: on victims, on witnesses,
on plants, animals and stone. The world is free to explore; the investigations are what pull you through it.

The full design — pillars, scope, systems and the MVP — lives in **[DESIGN.md](DESIGN.md)**.
The MVP is built in milestones following **[Docs/MVP-plan.md](Docs/MVP-plan.md)**.

## Trying it

Open `Assets/_Project/Scenes/FirstCase.unity` and press Play. Left-click the ground to walk there;
scroll the mouse wheel to zoom. The roof hides while you are inside the house.

The scene's layout (house, yard, objects, people, player, camera) is placed by hand and saved in the scene. Its UI and
baked NavMesh are generated: **RpgGame → Rebuild FirstCase Scene** (`Assets/_Project/Editor/FirstCaseSceneBuilder.cs`)
updates them and leaves the layout as it is. How to edit it: [Docs/LevelDesign.md](Docs/LevelDesign.md).

Playtesters don't need Unity: `.\run-unity.ps1 -Build` makes a Windows zip (`Builds\rpg-game-<version>-win64.zip`)
with HOW-TO-PLAY.txt inside. Versions and releases: [CHANGELOG.md](CHANGELOG.md), [Docs/Releasing.md](Docs/Releasing.md).

## Opening the project

Open the repository root in **Unity 6.3 LTS (6000.3.5f2)**, the version in
`ProjectSettings/ProjectVersion.txt`, via Unity Hub. Project code and content live under `Assets/_Project/`;
the MVP scene is `Assets/_Project/Scenes/FirstCase.unity`.

## Running tests

Use the PowerShell helper at the repository root:

```powershell
.\run-unity.ps1                                        # compile only
.\run-unity.ps1 -RunEditModeTests                      # EditMode tests
.\run-unity.ps1 -RunEditModeTests -RunPlayModeTests    # both
.\run-unity.ps1 -Build                                 # playtest build: release build, smoke test, zip
```

Results and the Unity log go to `TestResults/`. See [Docs/Testing.md](Docs/Testing.md) for details.
