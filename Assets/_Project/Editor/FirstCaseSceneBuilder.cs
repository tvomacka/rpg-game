using System;
using System.Collections.Generic;
using System.IO;
using RpgGame.CameraControl;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Movement;
using RpgGame.Occlusion;
using RpgGame.Playtest;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yarn.Unity;
using Object = UnityEngine.Object;

namespace RpgGame.Editor
{
    /// <summary>
    /// Generates the FirstCase scene from the KayKit placeholder prefabs (see <see cref="PlaceholderArtBuilder"/>):
    /// yard with fence, two-room house with cutaway walls, roof that hides when the player is inside, the player
    /// and two NPCs, the case's clue objects (M3), click marker, isometric Cinemachine camera, the journal UI and baked NavMesh.
    /// The scene is an output of this script — hand edits are lost on rebuild.
    /// Batch mode: Unity.exe -batchmode -projectPath . -executeMethod RpgGame.Editor.FirstCaseSceneBuilder.BuildFromCommandLine
    /// </summary>
    public static partial class FirstCaseSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/FirstCase.unity";
        private const string SceneDataFolder = "Assets/_Project/Scenes/FirstCase";
        private const string NavMeshPath = SceneDataFolder + "/NavMesh-Level.asset";
        private const string MaterialsFolder = "Assets/_Project/Art/Placeholder";
        private const string MovementSettingsPath = "Assets/_Project/Data/PlayerMovement.asset";
        private const string InputActionsPath = "Assets/_Project/Input/GameControls.inputactions";
        private const string InteractionSettingsPath = "Assets/_Project/Data/Interaction.asset";
        private const string InteractablesFolder = "Assets/_Project/Data/Interactables";
        private const string HoverCursorPath = MaterialsFolder + "/T_CursorInteract.png";
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string PlayerSkillsPath = "Assets/_Project/Data/PlayerSkills.asset";
        private const string ChalkCircleMeshPath = MaterialsFolder + "/ChalkCircle.asset";
        public const string YarnProjectPath = "Assets/_Project/Dialogue/FirstCase.yarnproject";

        /// <summary>Centre of the chalk circle under the rug. The circle clues' trace data uses the same point.</summary>
        // Owner (PR #34): the drained sill (back, by the desk) must be plainly nearer the circle than the untouched one (front,
        // east of the front door): the desk, the rug and the circle sit under the back window, about 1.8 m from its sill and
        // 4.3 m from the front sill, which lies across the screen from the default camera, so the gap shows. Moving them means moving the traces' DiagramPosition in the clue data too.
        public static readonly Vector3 ChalkCircleCentre = new(-1.5f, 0f, 1.25f);
        private static readonly Vector3 DeskPosition = new(-1.4f, 0f, 2.2f);
        private const float FrontSillX = -0.85f; // the study's front wall, between the front door and the partition
        private const float ChalkCircleRadius = 0.5f;
        /// <summary>The fact on the stopped-clock clue that the clock face shows ("9:40"); the clue texts insert the same value.</summary>
        private const string StoppedAtFact = "stopped_at";

        private const int IgnoreRaycastLayer = 2;
        private const int NotWalkableArea = 1; // built-in NavMesh area index

        // House footprint (metres), centred on the origin. Camera looks from the south-west (−x, −z).
        private const float HouseWidth = 10f;   // x
        private const float HouseDepth = 6f;    // z
        private const float WallThickness = 0.4f;
        private const float FullWallHeight = 3f; // a KayKit wall at KayKitScale
        private const float CutawayWallHeight = PlaceholderArtBuilder.LowWallHeight;
        private const float DoorWidth = 1.6f;
        private const float FrontDoorX = -2.5f; // front door in the study's south wall
        // The fenced yard (owner, PR #33): the fence runs round these lines and the house's back wall closes the north.
        private const float YardWest = -12f, YardEast = 7f, YardSouth = -11.5f;

        /// <summary>Inner face of the north wall: things hung on it or standing against it go here.</summary>
        private const float NorthInner = HouseDepth / 2f - WallThickness / 2f;
        private const float EastInner = HouseWidth / 2f - WallThickness / 2f;

        // KayKit house pieces at KayKitScale: 3 m long, 0.75 m thick (measured; checked in Build).
        private const float WallPieceLength = 3f;
        private const float WallPieceThickness = 0.75f;
        private const float FloorTileSize = 3f;
        /// <summary>Top of the wood floor tiles. Flat things on the floor (the chalk circle) go just above it.</summary>
        private const float FloorTop = 0.02f;

        private const float CameraPitch = IsometricView.DefaultPitch;
        private const float CameraYaw = IsometricView.DefaultYaw;
        private const float CameraDistance = 40f;
        private const float StartOrthoSize = 7f;

        private static readonly Vector3 PlayerStart = new(FrontDoorX, 0f, -7f);

        // Prefabs from PlaceholderArtBuilder.
        private const string Prefabs = PlaceholderArtBuilder.PrefabRoot;
        private const string PropPrefabs = PlaceholderArtBuilder.PropFolder;
        private const string WallPrefab = PropPrefabs + "/House_Wall.prefab";
        private const string LowWallPrefab = PropPrefabs + "/" + PlaceholderArtBuilder.LowWallPrefab + ".prefab";
        private const string WindowPrefab = PropPrefabs + "/House_WallWindow.prefab";
        private const string FloorPrefab = PropPrefabs + "/House_Floor.prefab";

        [MenuItem("RpgGame/Rebuild FirstCase Scene")]
        public static void Rebuild()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            Debug.Log($"[FirstCaseSceneBuilder] Rebuilt {ScenePath}");
        }

        public static void BuildFromCommandLine()
        {
            try
            {
                Build();
                Debug.Log($"[FirstCaseSceneBuilder] Rebuilt {ScenePath}");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void Build()
        {
            // New scene FIRST: NewScene(Single) unloads unused assets, which would kill any asset loaded before it.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            EnsureFolder(SceneDataFolder);
            EnsureFolder(InteractablesFolder);
            CheckPieceSize(WallPrefab, WallPieceLength, FullWallHeight, WallPieceThickness);
            CheckPieceSize(FloorPrefab, FloorTileSize, float.NaN, FloorTileSize);
            var mats = new Materials();
            MovementSettings movement = GetOrCreateMovementSettings();
            InteractionSettings interaction = GetOrCreateInteractionSettings();
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath)
                          ?? throw new InvalidOperationException($"Missing input actions at {InputActionsPath}");
            var caseDef = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath)
                          ?? throw new InvalidOperationException($"Missing case data at {CasePath}");

            GameObject level = BuildLevel(mats);
            BuildInteractables(level.transform, interaction, caseDef, mats);
            BuildRoof(mats);
            ClickMarker marker = BuildClickMarker(mats);
            GameObject player = BuildPlayer(movement, actions, marker);
            SetRef(marker, "_mover", player.GetComponent<PlayerMover>());
            Camera main = BuildCamera(player.transform, actions, player.GetComponent<ClickToMoveInput>());
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            InteractionUi ui = BuildInteractionUi();
            CaseRunner runner = BuildCase(caseDef);
            CaseDialogue dialogue = BuildDialogue(runner);
            AddPlayerInteraction(player, actions, interaction, ui, marker, main, runner, dialogue);
            BuildJournalUi(actions, runner, dialogue);
            BuildPlaytestRecorder(runner, dialogue, player.GetComponent<PlayerInteractor>());

            BakeNavMesh(level.GetComponent<NavMeshSurface>());

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException($"Failed to save {ScenePath}");
            AssetDatabase.SaveAssets();
        }

        // ---------- Geometry ----------

        private static GameObject BuildLevel(Materials mats)
        {
            var level = new GameObject("Level");
            var surface = level.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            // Physics colliders, not render meshes: the invisible full-height wall blockers must be baked.
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            // Big enough that the ground's edge stays off-screen even at maximum zoom-out. Only seen, never walked: the
            // walkable ground is the fenced yard (owner, PR #33), so the NavMesh ends at the fence.
            GameObject grass = Box("Yard", level.transform, new Vector3(0f, -0.1f, 0f), new Vector3(80f, 0.2f, 80f), mats.Grass);
            Object.DestroyImmediate(grass.GetComponent<Collider>());
            GameObject ground = Box("YardGround", level.transform,
                new Vector3((YardWest + YardEast) / 2f, -0.1f, (YardSouth + HouseDepth / 2f) / 2f),
                new Vector3(YardEast - YardWest, 0.2f, HouseDepth / 2f - YardSouth), null);
            Object.DestroyImmediate(ground.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(ground.GetComponent<MeshFilter>());

            var house = new GameObject("House").transform;
            house.SetParent(level.transform, false);
            BuildFloor(house);
            Transform walls = new GameObject("Walls").transform; // visual only: no colliders
            walls.SetParent(house, false);
            Transform blockers = NotWalkableGroup("WallBlockers", house);

            float hw = HouseWidth / 2f, hd = HouseDepth / 2f, t = WallThickness;

            // Back walls (camera looks at their inner face): full height. The study's window is in the north wall.
            // No back door: the only openings are the front door and the study/kitchen doorway. A door that never
            // opens teaches players that objects lie (owner decision, PR #15).
            Wall("Wall_North", walls, blockers, -hw - t / 2f, hw + t / 2f, hd, alongX: true,
                WallPrefab, WindowPrefab, WallPrefab, WallPrefab);
            Wall("Wall_East", walls, blockers, -hd, hd, hw, alongX: false, WallPrefab, WallPrefab);

            // Camera-facing walls: low cutaways so the interior stays visible.
            float doorL = FrontDoorX - DoorWidth / 2f, doorR = FrontDoorX + DoorWidth / 2f;
            LowWall("Wall_South_A", walls, blockers, -hw - t / 2f, doorL, -hd, alongX: true);
            LowWall("Wall_South_B", walls, blockers, doorR, hw + t / 2f, -hd, alongX: true);
            LowWall("Wall_West", walls, blockers, -hd, hd, -hw, alongX: false);

            // Study | kitchen partition with a doorway. Its study-side face points at the camera, so it is low too.
            LowWall("Partition_A", walls, blockers, -hd, -DoorWidth / 2f, 0f, alongX: false);
            LowWall("Partition_B", walls, blockers, DoorWidth / 2f, hd, 0f, alongX: false);

            // Plain props. The case's objects (desk, brazier, …) are interactables, built in BuildInteractables.
            Transform props = NotWalkableGroup("Props", level.transform);

            // Study (x ∈ [-5, 0], z ∈ [-3, 3]).
            Place("Prop_Chair", props, new Vector3(DeskPosition.x - 1.35f, 0f, 2.05f), yaw: 90f); // at the desk's west end
            // The wall shelf above the desk is an interactable since PR #34 ("Bookshelf"): see BuildInteractables.

            // Kitchen (x ∈ [0, 5], z ∈ [-3, 3]).
            // Keep aisles ≥ 0.5 m (after the agent's 0.5 m clearance) between furniture and walls: the bake drops
            // small walkable pockets that are cut off, so a stool too close to the partition loses the whole corner.
            Place("Prop_KitchenTable", props, new Vector3(3f, 0f, -0.4f)).transform.localScale = new Vector3(0.85f, 1f, 0.85f);
            Place("Prop_Stool", props, new Vector3(1.95f, 0f, -0.4f));
            Place("Prop_Stool", props, new Vector3(4.05f, 0f, -0.4f), yaw: 30f);
            // The wall shelves (bread and herbs) are an interactable: see BuildInteractables.
            Place("Prop_Hearth", props, new Vector3(EastInner - 0.2f, 0f, 1.85f), yaw: 90f); // faces the room (−x)
            Place("Prop_Keg", props, new Vector3(3f, 0f, 2.3f), yaw: 90f);
            Place("Prop_Barrel", props, new Vector3(4.3f, 0f, -2.3f));
            Place("Prop_Crates", props, new Vector3(3.3f, 0f, -2.35f));

            BuildFence(NotWalkableGroup("Fence", level.transform));
            return level;
        }

        /// <summary>Wood floor tiles (visual) over one flat collider, which is what clicks and the NavMesh use.</summary>
        private static void BuildFloor(Transform house)
        {
            GameObject floor = Box("Floor", house, Vector3.zero, new Vector3(HouseWidth, 0.04f, HouseDepth), null);
            Object.DestroyImmediate(floor.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(floor.GetComponent<MeshFilter>());

            int nx = Mathf.Max(1, Mathf.RoundToInt(HouseWidth / FloorTileSize));
            int nz = Mathf.Max(1, Mathf.RoundToInt(HouseDepth / FloorTileSize));
            float sx = HouseWidth / nx, sz = HouseDepth / nz;
            var tiles = new GameObject("FloorTiles").transform;
            tiles.SetParent(house, false);
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                var pos = new Vector3(-HouseWidth / 2f + sx * (x + 0.5f), 0f, -HouseDepth / 2f + sz * (z + 0.5f));
                GameObject tile = Instantiate(FloorPrefab, tiles, pos);
                tile.transform.localScale = new Vector3(sx / FloorTileSize, 1f, sz / FloorTileSize);
                SitOn(tile, FloorTop, top: true);
            }
        }

        /// <summary>
        /// A full-height wall segment from <paramref name="from"/> to <paramref name="to"/> along one axis, at a fixed
        /// coordinate on the other, made of the given KayKit pieces stretched to share the length equally.
        /// </summary>
        private static void Wall(string name, Transform parent, Transform blockerParent, float from, float to, float at,
                                 bool alongX, params string[] pieces)
        {
            Transform segment = Segment(name, parent, from, to, at, alongX);
            float length = to - from, pieceLength = length / pieces.Length;
            for (int i = 0; i < pieces.Length; i++)
            {
                GameObject piece = Instantiate(pieces[i], segment, new Vector3(-length / 2f + pieceLength * (i + 0.5f), 0f, 0f));
                piece.name = $"{name}_{i}_{Path.GetFileNameWithoutExtension(pieces[i])}";
                piece.transform.localScale = new Vector3(pieceLength / WallPieceLength, 1f, WallThickness / WallPieceThickness);
                foreach (Collider c in piece.GetComponentsInChildren<Collider>()) c.enabled = false; // the blocker blocks
            }

            Blocker(name, blockerParent, from, to, at, alongX);
        }

        /// <summary>
        /// A cutaway (low) wall: the generated low KayKit wall, plus an invisible full-height blocker, otherwise the
        /// agent's step height (0.75 m for Humanoid) lets the NavMesh bake straight over it.
        /// </summary>
        private static void LowWall(string name, Transform parent, Transform blockerParent, float from, float to, float at, bool alongX)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt((to - from) / WallPieceLength));
            var pieces = new string[count];
            for (int i = 0; i < count; i++) pieces[i] = LowWallPrefab;
            Wall(name, parent, blockerParent, from, to, at, alongX, pieces);
        }

        /// <summary>Empty parent for one wall segment: centred on it, its local +x running along the wall.</summary>
        private static Transform Segment(string name, Transform parent, float from, float to, float at, bool alongX)
        {
            var segment = new GameObject(name).transform;
            segment.SetParent(parent, false);
            Vector3 centre = WallCenter(from, to, at, alongX, 0f);
            segment.localPosition = new Vector3(centre.x, 0f, centre.z);
            segment.localRotation = Quaternion.Euler(0f, alongX ? 0f : -90f, 0f); // −90: local +x → world +z
            return segment;
        }

        /// <summary>Invisible full-height collider the NavMesh bakes as solid. On Ignore Raycast so clicks go through.</summary>
        private static void Blocker(string name, Transform parent, float from, float to, float at, bool alongX)
        {
            var blocker = new GameObject(name + "_Blocker") { layer = IgnoreRaycastLayer };
            blocker.transform.SetParent(parent, false);
            blocker.transform.localPosition = WallCenter(from, to, at, alongX, FullWallHeight);
            blocker.AddComponent<BoxCollider>().size = WallSize(from, to, alongX, FullWallHeight);
        }

        private static Vector3 WallCenter(float from, float to, float at, bool alongX, float height)
        {
            float mid = (from + to) / 2f;
            return alongX ? new Vector3(mid, height / 2f, at) : new Vector3(at, height / 2f, mid);
        }

        private static Vector3 WallSize(float from, float to, bool alongX, float height) =>
            alongX ? new Vector3(to - from, height, WallThickness) : new Vector3(WallThickness, height, to - from);

        /// <summary>
        /// The yard is fenced on every side (owner, PR #33): the case is solved here and the player can't walk off. The
        /// fence runs from the house's back corners round the yard; behind each run is an invisible full-height blocker,
        /// so the NavMesh ends at the fence with no gaps, and the walkable ground stops there too (see BuildLevel). The
        /// gate, in line with the front door, is how the investigator came in, and where the case is closed (owner, PR #33):
        /// "Close the case and give your account" opens the Close the case panel; Look and Step away never end anything.
        /// </summary>
        private static void BuildFence(Transform parent)
        {
            float hw = HouseWidth / 2f, back = HouseDepth / 2f;
            GameObject gate = FenceRun("Fence_South", parent, YardWest, YardEast, YardSouth, alongX: true, gateNear: FrontDoorX);
            FenceRun("Fence_West", parent, YardSouth, back, YardWest, alongX: false, gateNear: float.NaN);
            FenceRun("Fence_East", parent, YardSouth, back, YardEast, alongX: false, gateNear: float.NaN);
            FenceRun("Fence_NorthWest", parent, YardWest, -hw, back, alongX: true, gateNear: float.NaN); // to the house's corner
            FenceRun("Fence_NorthEast", parent, hw, YardEast, back, alongX: true, gateNear: float.NaN);

            gate.name = "Yard_Gate";
            AddInteractable(gate, WithActions(Definition("Yard_Gate", "Gate", InteractionKind.Inspect,
                    "The lane back to town. When I've seen enough, this is where I leave and give my account."),
                    new ObjectAction
                    {
                        Id = "account", Label = "Close the case and give your account",
                        Text = "You take a last look back at the house and gather your thoughts.",
                    }),
                interactionPoint: new Vector3(gate.transform.position.x, 0f, YardSouth + 1.4f));
            gate.AddComponent<OpenCloseCaseOnAction>(); // the action opens the Close the case panel
        }

        /// <summary>One straight run of fence pieces with a blocker behind it. Returns the gate piece, if it has one.</summary>
        private static GameObject FenceRun(string name, Transform parent, float from, float to, float at, bool alongX, float gateNear)
        {
            const float pieceLength = 1.848f; // Prop_Fence at its prefab scale
            int count = Mathf.Max(1, Mathf.RoundToInt((to - from) / pieceLength));
            float length = (to - from) / count;
            int gate = float.IsNaN(gateNear) ? -1 : Mathf.Clamp(Mathf.RoundToInt((gateNear - from) / length - 0.5f), 0, count - 1);
            GameObject gatePiece = null;
            for (int i = 0; i < count; i++)
            {
                float along = from + length * (i + 0.5f);
                Vector3 pos = alongX ? new Vector3(along, 0f, at) : new Vector3(at, 0f, along);
                GameObject piece = Place(i == gate ? "Prop_FenceGate" : "Prop_Fence", parent, pos, yaw: alongX ? 0f : 90f);
                piece.name = $"{name}_{i}";
                piece.transform.localScale = new Vector3(length / pieceLength, 1f, 1f);
                if (i == gate) gatePiece = piece;
            }

            // Past both ends by a little, so runs and the house's walls overlap at the corners: no gap to slip through.
            Blocker(name, parent, from - 0.2f, to + 0.2f, at, alongX);
            return gatePiece;
        }

        // ---------- Interactables ----------

        /// <summary>
        /// The case's objects and people. Each gets an <see cref="InteractableDefinition"/> asset (created once,
        /// then left alone so edits survive rebuilds) and an InteractionPoint child on open floor. The clues each
        /// object grants come from the case data (<see cref="CaseDefinition"/>).
        /// Solid things sit under Not Walkable groups in Level so the NavMesh bakes round them; the rug and the chalk
        /// circle are outside Level so the floor under them stays walkable.
        /// </summary>
        private static void BuildInteractables(Transform level, InteractionSettings settings, CaseDefinition caseDef, Materials mats)
        {
            Transform props = NotWalkableGroup("Interactables", level);
            ClueDefinition Clue(string id) => caseDef.FindClue(id)
                                              ?? throw new InvalidOperationException($"{CasePath} has no clue '{id}'.");

            // Study (x ∈ [-5, 0], z ∈ [-3, 3]). The north wall is full height, so wall-mounted things go there.
            // The circle under the rug is the centre of the draw: the window plants and the inkstand near it are
            // withered and tarnished; the plants on the far sill (on the south wall) are untouched.
            // Owner (PR #33): no pixel-hunting. A surface holding small things is a container: its Look describes it
            // neutrally and lists what's on it, and each thing is an action of its own after that, ordinary things
            // included so the list doesn't single out the clue (ordinary ones add nothing to the journal).
            Interactable desk = MakeInteractable("Study_Desk", props, DeskPosition,
                WithActions(Definition("Study_Desk", "Desk", InteractionKind.Inspect,
                    "Aldric's writing desk. On it lie a heavy ledger, a small brown bottle, and a brass inkstand with a quill."),
                    Item("ledger", "Look at the ledger", "A heavy ledger, open at the last page of accounts, written in a small, neat hand. Its pages are dry and stiff at the corners."),
                    // Owner (PR #34): the inkstand and the quill are one thing to look at, so the desk offers fewer options.
                    Item("inkstand_quill", "Look at the inkstand and quill",
                        "The brass inkstand has gone dark with tarnish. Beside it lies a goose quill, its nib worn and stained with ink; " +
                        "the feather is brittle and sheds at a touch.", Clue("tarnished_inkstand")),
                    Item("bottle", "Look at the bottle",
                        "A small brown bottle with a healer's label: \"{label}\" {Amount} of it is gone.", Clue("heart_tonic")),
                    // A skill look replaces the plain look (owner, PR #34): with Medicine it is offered instead of "Look at the
                    // bottle", and shows that look followed by the finding.
                    new ObjectAction
                    {
                        Id = "examine_bottle", Label = "Examine the bottle", AfterLook = true, LooksAt = "bottle",
                        Skill = new SkillCheck(RpgGame.Investigation.Skill.Medicine),
                        Clues = new[] { Clue("drops_strength") },
                    }),
                interactionPoint: DeskPosition + new Vector3(0f, 0f, -1.25f));

            // Owner (PR #34): at most four things per container. The letters and the candle stub moved from the desk to the
            // wall shelf beside it (the back window is above the desk), close to the circle too, so they still show the draw.
            Interactable bookshelf = MakeInteractable("Study_Bookshelf", props, new Vector3(-4.1f, 1.3f, NorthInner - 0.375f),
                WithActions(Definition("Study_Bookshelf", "Bookshelf", InteractionKind.Inspect,
                    "A wall shelf beside the desk. On it stand a row of books, a stack of letters and a candle stub."),
                    Item("books", "Look at the books", "Account books and a few volumes on cloth and dyes. Their leather spines are dry and cracked."),
                    Item("letters", "Look at the letters", "A small stack of business letters about orders and deliveries of cloth. Their edges are dry and brittle."),
                    Item("candle", "Look at the candle stub", "A tallow candle burnt down to a stub in a clay holder. The wax has cracked across the top.")),
                interactionPoint: new Vector3(-3.9f, 0f, 1.0f));
            var items = new ItemMaterials(); // #8: every thing a container lists has a model (FirstCaseSceneBuilder.Items.cs)
            // Wall-mounted beside the desk: a board with its books, letters and candle stub, all in view (#8).
            BuildBookshelf(bookshelf.transform, NorthInner, items);
            GameObject deskModel = Place("Prop_Desk", desk.transform, Vector3.zero);
            deskModel.transform.localScale = new Vector3(0.8f, 1f, 0.8f); // the kit's long table is 2.25 m: too big for the study
            float deskTop = PlaceholderArtBuilder.RendererBounds(deskModel).max.y;
            GameObject ledger = Place("Prop_Ledger", desk.transform, new Vector3(0.35f, 0f, -0.05f));
            ledger.transform.localRotation = Quaternion.Euler(0f, 20f, 90f); // lying flat on the desk
            ledger.transform.localScale = Vector3.one * 1.4f;
            SitOn(ledger, deskTop, top: false);
            MarkItem(ledger, "ledger");
            GameObject inkstand = Place("Prop_Inkstand", desk.transform, new Vector3(-0.45f, 0f, 0.2f));
            inkstand.name = "Inkstand"; // named in the inkstand clue's affected objects
            SitOn(inkstand, deskTop, top: false);
            Paint(inkstand, Tinted(inkstand, "Trace_TarnishedInkstand", new Color(0.42f, 0.38f, 0.24f))); // brass gone dark
            MarkItem(inkstand, "inkstand_quill");
            Quill(desk.transform, new Vector3(-0.2f, 0f, 0.15f), items);
            RestOn(desk.transform.Find("Quill"), deskTop);

            // The heart drops: a model on the desk, reached through the desk's menu ("Look at the bottle"), not an
            // interactable of their own (owner, PR #33). Clicking the bottle clicks the desk.
            GameObject bottle = Place("Prop_HeartDrops", desk.transform, Vector3.zero);
            bottle.name = "HeartDrops";
            bottle.transform.position = new Vector3(DeskPosition.x + 0.65f, deskTop, DeskPosition.z - 0.3f);
            MarkItem(bottle, "bottle");

            Interactable clock = MakeInteractable("Study_Clock", props, new Vector3(-2.95f, 0f, NorthInner), // between the shelf and the window
                Definition("Study_Clock", "Wall clock", InteractionKind.Inspect,
                    "A plain wall clock in a brass case, hung beside the desk. Its hands have stopped at {time:stopped_at}.",
                    Clue("stopped_clock")),
                interactionPoint: new Vector3(-3.0f, 0f, 1.0f));
            GameObject clockModel = Place("Prop_WallClock", clock.transform, Vector3.zero); // hangs 1.8 m up, face toward −z
            BuildClockFace(clock.transform, PlaceholderArtBuilder.RendererBounds(clockModel), mats, StoppedAt(Clue("stopped_clock")));

            // The window is the second of four pieces in the north wall: centred at x = −5.2 + 1.5 × 2.6.
            float windowX = -HouseWidth / 2f - WallThickness / 2f + 1.5f * (HouseWidth + WallThickness) / 4f;
            Interactable plants = MakeInteractable("Study_BackSill", props, new Vector3(windowX, WindowSillHeight(), HouseDepth / 2f),
                WithActions(Definition("Study_BackSill", "Back windowsill", InteractionKind.Inspect,
                    "The windowsill in the back wall of the study. On it stand a row of potted herbs and a clay water jug."),
                    Item("herbs", "Look at the herbs",
                        "The potted herbs are withered and brown, and their leaves crumble at a touch.", Clue("withered_herbs")),
                    Item("jug", "Look at the water jug", "A clay jug, half full of water for the plants.")),
                interactionPoint: new Vector3(windowX + 0.3f, 0f, 1.0f)); // the desk stands under the window
            // The back sill's herbs are withered: the same pots as the front sill's, their greens turned a dry brown.
            Material withered = Withered(LoadPrefab($"{PropPrefabs}/Prop_PlantPot_Small.prefab"), "Trace_WitheredHerbs");
            SillRow(plants.transform, withered, sill => WaterJug(sill, items));

            // The front sill (the gate's side), on top of the low south wall between the front door and the kitchen: the
            // player compares. Named by where it is in the house, never by what it means (owner, PR #34).
            Interactable frontSill = MakeInteractable("Study_FrontSill", props,
                new Vector3(FrontSillX, PlaceholderArtBuilder.LowWallHeight, -HouseDepth / 2f),
                WithActions(Definition("Study_FrontSill", "Front windowsill", InteractionKind.Inspect,
                    "The windowsill in the front wall of the study, looking out on the yard. On it stand a row of potted herbs and a small carved wooden bird."),
                    Item("herbs", "Look at the herbs", "The potted herbs are green and healthy.", Clue("healthy_herbs")),
                    Item("bird", "Look at the wooden bird", "A small bird carved from pale wood, worn smooth by handling.")),
                interactionPoint: new Vector3(FrontSillX, 0f, -2.1f));
            SillRow(frontSill.transform, null, sill => WoodenBird(sill, items));
            // Owner (PR #20): it can also be looked at from the yard, through the window. An explicit second point, not a
            // fallback: the player uses whichever of the two is the shorter walk.
            AddExtraInteractionPoint(frontSill, "InteractionPoint_Outside", new Vector3(FrontSillX, 0f, -3.9f));

            Interactable sideTable = MakeInteractable("Study_SideTable", props, new Vector3(-4.35f, 0f, -0.6f),
                WithActions(Definition("Study_SideTable", "Side table", InteractionKind.Inspect,
                    "A small side table by the wall. On it lie a hairbrush, a folded handkerchief and a prayer book."),
                    Item("hairbrush", "Look at the hairbrush",
                        "Aldric's hairbrush. Its bristles are completely clean: not a single hair in them.", Clue("picked_hairbrush")),
                    Item("handkerchief", "Look at the handkerchief", "A linen handkerchief, folded and pressed."),
                    Item("book", "Look at the prayer book", "A small prayer book, its pages soft and thumbed from use.")),
                interactionPoint: new Vector3(-3.4f, 0f, -0.6f));
            GameObject table = Place("Prop_SideTable", sideTable.transform, Vector3.zero);
            GameObject brush = Hairbrush(sideTable.transform, items); // #8: the size of the things beside it (was the kit's cutting board)
            table.transform.localScale = new Vector3(1.3f, 1f, 1.2f); // room for three things side by side (#8)
            Bounds tableBounds = PlaceholderArtBuilder.RendererBounds(table);
            float tableTop = tableBounds.max.y;
            // #8: the three things side by side along the table's long side, none hiding another from the camera.
            bool alongZ = tableBounds.size.z >= tableBounds.size.x;
            Vector3 Slot(float f) => alongZ
                ? new Vector3(tableBounds.center.x, 0f, tableBounds.center.z + f * tableBounds.extents.z)
                : new Vector3(tableBounds.center.x + f * tableBounds.extents.x, 0f, tableBounds.center.z);
            void CentreOn(GameObject go, Vector3 slot)
            {
                Bounds b = PlaceholderArtBuilder.RendererBounds(go);
                go.transform.position += new Vector3(slot.x - b.center.x, 0f, slot.z - b.center.z);
                SitOn(go, tableTop, top: false);
            }

            CentreOn(brush, Slot(0f));
            Handkerchief(sideTable.transform, Vector3.zero, items);
            CentreOn(sideTable.transform.Find("Item_handkerchief").gameObject, Slot(0.62f));
            GameObject prayerBook = Place("Prop_Ledger", sideTable.transform, Vector3.zero);
            prayerBook.name = "PrayerBook";
            prayerBook.transform.localRotation = Quaternion.Euler(0f, -10f, 90f); // lying flat, like the ledger
            prayerBook.transform.localScale = Vector3.one * 0.65f; // small: a prayer book, not a ledger
            Paint(prayerBook, Tinted(prayerBook, "Item_PrayerBook", new Color(0.5f, 0.22f, 0.2f))); // a dark cover, not the ledger's
            CentreOn(prayerBook, Slot(-0.62f));
            MarkItem(prayerBook, "book");

            // The rug lies over the circle (#30). Looking at it shows it askew, with powder at its edge. Presenting "The rug"
            // or "The dust on Hollen's boots" to it unlocks "Lift the rug", which folds it back (towards the door) and
            // reveals the circle: the only way to find it.
            var walkableProps = new GameObject("WalkableInteractables").transform; // outside Level: not baked
            Interactable rug = MakeInteractable("Study_Rug", walkableProps, ChalkCircleCentre + new Vector3(-0.1f, 0f, -0.05f), // over the circle, slightly askew
                WithActions(Definition("Study_Rug", "Rug", InteractionKind.Inspect,
                    "A thick woven rug in front of the desk. It lies slightly askew, and at its edge there is a trace of {powder}.",
                    Clue("rug_askew")),
                    new ObjectAction
                    {
                        Id = "lift", Label = "Lift the rug", Once = true,
                        UnlockedBy = new List<string> { "rug", "dust_boots" },
                        UnlockText = "You crouch at the rug's edge and look again. One corner lifts easily from the boards.",
                        Text = "You fold back the rug. There is chalk on the floorboards underneath.",
                        LookTextAfter = "The rug lies folded back from the desk. On the floorboards where it lay is a faint " +
                                        "chalk circle in {powder}.",
                        Clues = new[] { Clue("chalk_circle") },
                    }),
                interactionPoint: ChalkCircleCentre + new Vector3(0f, 0f, -1.6f));
            GameObject rugModel = Place("Prop_Rug", rug.transform, new Vector3(0f, 0.01f, 0f));
            rugModel.transform.localScale = new Vector3(0.8f, 1f, 0.8f);

            Interactable circle = MakeInteractable("Study_ChalkCircle", walkableProps, ChalkCircleCentre,
                Definition("Study_ChalkCircle", "Chalk circle", InteractionKind.Inspect,
                    "A circle of careful chalk lines on the floorboards, with signs drawn between its two rings. " +
                    "A few grey hairs are pressed into the chalk.",
                    Clue("chalk_circle"), Clue("circle_two_layers")),
                interactionPoint: ChalkCircleCentre + new Vector3(0f, 0f, -1.0f));
            BuildChalkCircle(circle.transform, mats);
            circle.gameObject.SetActive(false);

            float rugDepth = PlaceholderArtBuilder.RendererBounds(rugModel).size.z;
            const float foldedScale = 0.45f;
            float circleSouth = ChalkCircleCentre.z - ChalkCircleRadius - 0.05f;
            var reveal = rug.gameObject.AddComponent<RevealOnAction>();
            var so = new SerializedObject(reveal);
            SerializedProperty list = so.FindProperty("_reveal");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = circle.gameObject;
            so.FindProperty("_move").objectReferenceValue = rugModel.transform;
            // Folded rug: its north edge just south of the circle, a bit thicker.
            float foldedCentreZ = circleSouth - rugDepth * foldedScale / 2f - rug.transform.position.z;
            so.FindProperty("_movedLocalPosition").vector3Value = new Vector3(0f, 0.02f, foldedCentreZ);
            so.FindProperty("_movedLocalScale").vector3Value = new Vector3(0.8f, 2f, 0.8f * foldedScale);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Kitchen: the wall shelves, with the one shelf of bread and herbs the memory-wipe scroll drew on.
            Interactable shelf = MakeInteractable("Kitchen_Shelf", props, new Vector3(1.4f, 0f, NorthInner - 0.5625f),
                WithActions(Definition("Kitchen_Shelf", "Kitchen shelf", InteractionKind.Inspect,
                    "Wall shelves in the kitchen. On them are a loaf of bread, bundles of dried herbs, a salt crock and a row of clay jars."),
                    Item("bread", "Look at the bread", "The bread is furred with mould.", Clue("mouldy_shelf")),
                    Item("herbs", "Look at the herbs", "The herbs have dried to dust.", Clue("mouldy_shelf")),
                    Item("salt", "Look at the salt crock", "A lidded clay crock of coarse salt."),
                    Item("jars", "Look at the jars", "Clay jars of preserved plums and pickled onions, sealed with wax.")),
                interactionPoint: new Vector3(1.4f, 0f, 1.3f));
            GameObject shelves = Place("Prop_KitchenShelves", shelf.transform, Vector3.zero); // wall-mounted
            Vector3 shelfLine = shelf.transform.position + new Vector3(0f, 0f, 0.375f);
            float shelfY = ClosestSurface(shelves, shelfLine, 1.1f);
            GameObject bread = Place("Prop_Bread", shelf.transform, new Vector3(-0.4f, 0f, 0.375f));
            bread.name = "Bread";
            FitOnShelf(bread, shelves, shelfY);
            Paint(bread, Tinted(bread, "Trace_MouldyBread", new Color(0.62f, 0.74f, 0.56f))); // furred grey-green
            MouldOn(bread, items);
            MarkItem(bread, "bread");
            GameObject herbs = Place("Prop_Herbs", shelf.transform, new Vector3(0.3f, 0f, 0.375f), yaw: 60f);
            herbs.name = "Herbs";
            FitOnShelf(herbs, shelves, shelfY);
            Paint(herbs, Withered(herbs, "Trace_DriedHerbs")); // dried to dust
            MarkItem(herbs, "herbs");
            // The salt crock and the jars stand on the other board: the draw took from the one shelf of bread and herbs.
            float upperY = ClosestSurface(shelves, shelfLine, shelfY + 0.6f);
            if (Mathf.Abs(upperY - shelfY) < 0.2f)
                throw new InvalidOperationException($"Prop_KitchenShelves has no second board above {shelfY:0.00}.");
            SaltCrock(shelf.transform, new Vector3(-0.35f, 0f, 0.375f), items);
            FitOnShelf(shelf.transform.Find("Item_salt").gameObject, shelves, upperY);
            Jars(shelf.transform, new Vector3(0.25f, 0f, 0.375f), items);
            FitOnShelf(shelf.transform.Find("Item_jars").gameObject, shelves, upperY);

            // Yard.
            Interactable brazier = MakeInteractable("Yard_Brazier", props, new Vector3(-7f, 0f, -5f),
                Definition("Yard_Brazier", "Brazier", InteractionKind.Inspect,
                    "An iron brazier full of grey ash. Some of the papers in it didn't burn all the way.",
                    Clue("brazier_papers")),
                interactionPoint: new Vector3(-6f, 0f, -5.6f));
            Place("Prop_Brazier", brazier.transform, Vector3.zero);
            // Half-burnt sheets sticking out of the pot, above the flames.
            Place("Prop_Papers", brazier.transform, new Vector3(0.08f, 0.62f, -0.02f)).transform.localRotation = Quaternion.Euler(-35f, 20f, 10f);
            Place("Prop_Papers", brazier.transform, new Vector3(-0.1f, 0.6f, 0.06f)).transform.localRotation = Quaternion.Euler(40f, 110f, -15f);

            // People, facing into the space they stand in.
            Transform npcs = NotWalkableGroup("NPCs", level);
            Npc("NPC_Mira", npcs, new Vector3(3.9f, 0f, 0.6f), yaw: 250f, settings,
                WithDialogue(Definition("NPC_Mira", "Mira", InteractionKind.Talk, null), "Mira"),
                interactionPoint: new Vector3(2.7f, 0f, 1f));
            Npc("NPC_Hollen", npcs, new Vector3(-8f, 0f, -7.5f), yaw: 120f, settings, // watching the path from the gate
                WithDialogue(Definition("NPC_Hollen", "Hollen", InteractionKind.Talk, null), "Hollen"),
                interactionPoint: new Vector3(-6.9f, 0f, -6.9f));
        }

        /// <summary>
        /// Puts <paramref name="item"/> on a shelf of <paramref name="shelves"/> at height <paramref name="shelfY"/>,
        /// scaled down to the shelf's depth if needed and kept behind its front edge. Nothing may hang over the front:
        /// it would carve the NavMesh in front of the shelf (PR #22's doorway test walks right past it).
        /// </summary>
        private static void FitOnShelf(GameObject item, GameObject shelves, float shelfY)
        {
            Bounds shelf = PlaceholderArtBuilder.RendererBounds(shelves);
            Bounds b = SolidBounds(item);
            float depth = shelf.size.z * 0.9f;
            if (b.size.z > depth) item.transform.localScale *= depth / b.size.z;
            b = SolidBounds(item);
            item.transform.position += Vector3.forward * (shelf.center.z - b.center.z); // centred in depth
            SitOn(item, shelfY, top: false);
        }
        /// <summary>Renderers and colliders together: a rotated box collider reaches further than its mesh, and the bake uses colliders.</summary>
        private static Bounds SolidBounds(GameObject go)
        {
            Bounds b = PlaceholderArtBuilder.RendererBounds(go);
            Physics.SyncTransforms();
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) b.Encapsulate(c.bounds);
            return b;
        }

        /// <summary>The clock's stop time, read from the clue's fact ("H:MM") so the face and the texts share one value.</summary>
        private static (int Hour, int Minute) StoppedAt(ClueDefinition clock)
        {
            string value = null;
            foreach (ClueFact f in clock.Facts)
                if (f.Key == StoppedAtFact) value = f.Value;
            string[] parts = value?.Split(':');
            if (parts == null || parts.Length != 2 || !int.TryParse(parts[0], out int h) || !int.TryParse(parts[1], out int m) ||
                h < 0 || h > 23 || m < 0 || m > 59)
                throw new InvalidOperationException($"Clue '{clock.Id}' needs a '{StoppedAtFact}' fact like \"21:40\", has \"{value}\".");
            return (h, m);
        }

        /// <summary>
        /// Hands and quarter marks on the plate the clock is made of, so the stopped time reads from the camera.
        /// The face looks toward −z; seen from the room, 12 is up (+y) and 3 is to the right (+x).
        /// </summary>
        private static void BuildClockFace(Transform clock, Bounds face, Materials mats, (int Hour, int Minute) time)
        {
            Vector3 centre = clock.InverseTransformPoint(face.center);
            centre.z = clock.InverseTransformPoint(face.min).z - 0.006f; // just in front of the plate
            float radius = face.extents.x;

            for (int h = 0; h < 12; h += 3)
                ClockPiece($"Mark_{(h == 0 ? 12 : h)}", clock, centre, h * 30f, radius * 0.78f, radius * 0.14f, 0.03f, mats.ClockHand);
            float minuteAngle = time.Minute * 6f;
            float hourAngle = (time.Hour % 12 + time.Minute / 60f) * 30f;
            ClockPiece("HourHand", clock, centre, hourAngle, radius * 0.27f, radius * 0.54f, 0.04f, mats.ClockHand);
            ClockPiece("MinuteHand", clock, centre, minuteAngle, radius * 0.37f, radius * 0.74f, 0.025f, mats.ClockHand);
        }

        /// <summary>A thin bar on the clock face, <paramref name="angle"/> degrees clockwise from 12, centred <paramref name="distance"/> out.</summary>
        private static void ClockPiece(string name, Transform clock, Vector3 centre, float angle, float distance, float length,
                                       float width, Material mat)
        {
            float rad = angle * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f);
            GameObject bar = Box(name, clock, centre + dir * distance, new Vector3(width, length, 0.008f), mat);
            bar.transform.localRotation = Quaternion.Euler(0f, 0f, -angle);
            Object.DestroyImmediate(bar.GetComponent<Collider>()); // the plate's collider is what gets clicked
        }

        /// <summary>The circle's flat chalk lines and a thin collider to click it by. Starts hidden under the rug.</summary>
        private static void BuildChalkCircle(Transform root, Materials mats)
        {
            var chalk = new GameObject("Chalk");
            chalk.transform.SetParent(root, false);
            chalk.transform.localPosition = new Vector3(0f, FloorTop + 0.006f, 0f); // just above the floorboards
            chalk.AddComponent<MeshFilter>().sharedMesh = GetOrCreateChalkCircleMesh();
            var r = chalk.AddComponent<MeshRenderer>();
            r.sharedMaterial = mats.Chalk;
            r.shadowCastingMode = ShadowCastingMode.Off;

            var box = chalk.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(ChalkCircleRadius * 2f, 0.02f, ChalkCircleRadius * 2f);
        }

        /// <summary>
        /// Two rings with a five-pointed star inside and ticks between them: reads as a drawn diagram from the
        /// isometric camera. Flat, facing up. Regenerated on every build (same asset, so its GUID stays).
        /// </summary>
        private static Mesh GetOrCreateChalkCircleMesh()
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            const float line = 0.04f;

            void Strip(Vector3 a, Vector3 b)
            {
                Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * (line / 2f);
                int start = verts.Count;
                verts.Add(a - side);
                verts.Add(a + side);
                verts.Add(b + side);
                verts.Add(b - side);
                // Both windings, so it shows whichever way the cross product turned out.
                tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }

            Vector3 OnCircle(float angle, float radius) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

            void Ring(float radius, int segments)
            {
                for (int i = 0; i < segments; i++)
                    Strip(OnCircle(i * Mathf.PI * 2f / segments, radius), OnCircle((i + 1) * Mathf.PI * 2f / segments, radius));
            }

            float outer = ChalkCircleRadius - line, inner = ChalkCircleRadius * 0.78f;
            Ring(outer, 48);
            Ring(inner, 40);
            for (int i = 0; i < 5; i++) // star: join every second of five points on the inner ring
                Strip(OnCircle(Mathf.PI / 2f + i * Mathf.PI * 0.4f, inner), OnCircle(Mathf.PI / 2f + (i + 2) * Mathf.PI * 0.4f, inner));
            for (int i = 0; i < 12; i++) // ticks between the rings
                Strip(OnCircle(i * Mathf.PI / 6f, inner + line), OnCircle(i * Mathf.PI / 6f, outer - line));

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ChalkCircleMeshPath);
            bool created = mesh == null;
            if (created) mesh = new Mesh { name = "ChalkCircle" };
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            if (created) AssetDatabase.CreateAsset(mesh, ChalkCircleMeshPath);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// Heights of the upward faces under a vertical line at <paramref name="worldXZ"/> through <paramref name="go"/>'s
        /// meshes; returns the one closest to <paramref name="preferredY"/>. For putting things on a shelf.
        /// </summary>
        private static float ClosestSurface(GameObject go, Vector3 worldXZ, float preferredY)
        {
            var added = new System.Collections.Generic.List<MeshCollider>();
            try
            {
                foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>())
                {
                    var c = f.gameObject.AddComponent<MeshCollider>();
                    c.sharedMesh = f.sharedMesh;
                    added.Add(c);
                }

                Physics.SyncTransforms();
                float best = float.NaN;
                foreach (MeshCollider c in added)
                {
                    var ray = new Ray(new Vector3(worldXZ.x, FullWallHeight + 1f, worldXZ.z), Vector3.down);
                    for (int i = 0; i < 32 && c.Raycast(ray, out RaycastHit hit, 10f); i++)
                    {
                        if (hit.normal.y > 0.7f && (float.IsNaN(best) || Mathf.Abs(hit.point.y - preferredY) < Mathf.Abs(best - preferredY)))
                            best = hit.point.y;
                        ray.origin = hit.point + Vector3.down * 0.005f;
                    }
                }

                if (float.IsNaN(best)) throw new InvalidOperationException($"No surface found in '{go.name}' at {worldXZ}.");
                return best;
            }
            finally
            {
                foreach (MeshCollider c in added) Object.DestroyImmediate(c);
            }
        }

        /// <summary>An NPC from its character prefab. Its capsule collider is what the pointer hits and the NavMesh bakes round.</summary>
        private static void Npc(string name, Transform parent, Vector3 position, float yaw, InteractionSettings settings,
                                InteractableDefinition definition, Vector3 interactionPoint)
        {
            GameObject npc = Instantiate($"{Prefabs}/{name}.prefab", parent, position);
            npc.name = name;
            npc.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            // They stand still in the MVP. An enabled agent would sit in the hole its own collider carves in the NavMesh.
            npc.GetComponent<NavMeshAgent>().enabled = false;
            AddInteractable(npc, definition, interactionPoint);
            SetRef(npc.AddComponent<NpcFacing>(), "_settings", settings); // turns to the player while talking
        }

        /// <summary>Unscaled root with the <see cref="Interactable"/>; models go in children.</summary>
        private static Interactable MakeInteractable(string name, Transform parent, Vector3 position,
                                                     InteractableDefinition definition, Vector3 interactionPoint)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            return AddInteractable(root, definition, interactionPoint);
        }

        private static Interactable AddInteractable(GameObject root, InteractableDefinition definition, Vector3 interactionPoint)
        {
            var interactable = root.AddComponent<Interactable>();
            var point = new GameObject("InteractionPoint").transform;
            point.SetParent(root.transform, false);
            point.position = interactionPoint;

            SetRef(interactable, "_definition", definition);
            SetRef(interactable, "_interactionPoint", point);
            return interactable;
        }

        /// <summary>Another explicit place the object can be used from (e.g. outside under a window).</summary>
        private static void AddExtraInteractionPoint(Interactable interactable, string name, Vector3 position)
        {
            var point = new GameObject(name).transform;
            point.SetParent(interactable.transform, false);
            point.position = position;
            var so = new SerializedObject(interactable);
            SerializedProperty list = so.FindProperty("_extraInteractionPoints");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = point;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// The definition asset for one object; created with placeholder content only if it doesn't exist yet. Its clues
        /// are filled in from the case data when it has none, so wiring a new clue doesn't overwrite edited text.
        /// </summary>
        private static InteractableDefinition Definition(string file, string displayName, InteractionKind action, string inspectText,
                                                         params ClueDefinition[] clues)
        {
            string path = $"{InteractablesFolder}/{file}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<InteractableDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<InteractableDefinition>();
                definition.DisplayName = displayName;
                definition.Action = action;
                definition.InspectText = inspectText;
                AssetDatabase.CreateAsset(definition, path);
            }

            if (clues is { Length: > 0 } && (definition.Clues == null || definition.Clues.Length == 0))
            {
                definition.Clues = clues;
                EditorUtility.SetDirty(definition);
            }

            return definition;
        }

        /// <summary>A thing on a surface (owner, PR #33): an action shown once the surface has been looked at.</summary>
        private static ObjectAction Item(string id, string label, string text, params ClueDefinition[] clues) =>
            new() { Id = id, Label = label, Text = text, AfterLook = true, Clues = clues };

        /// <summary>An object's actions besides "Look" (#30), set only if the definition has none yet (edited values are kept).</summary>
        private static InteractableDefinition WithActions(InteractableDefinition definition, params ObjectAction[] actions)
        {
            if (definition.Actions == null || definition.Actions.Count == 0)
            {
                definition.Actions = new List<ObjectAction>(actions);
                EditorUtility.SetDirty(definition);
            }

            return definition;
        }

        /// <summary>A person's Yarn node, set only if the definition has none yet (edited values are kept).</summary>
        private static InteractableDefinition WithDialogue(InteractableDefinition definition, string node)
        {
            if (string.IsNullOrEmpty(definition.DialogueNode))
            {
                definition.DialogueNode = node;
                EditorUtility.SetDirty(definition);
            }

            return definition;
        }

        /// <summary>
        /// Height of the window's sill, read from the mesh: drop a ray down the middle of a window piece and take
        /// the lowest upward face above knee height (lower ones are the stones at the wall's foot).
        /// </summary>
        private static float WindowSillHeight()
        {
            var probe = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab(WindowPrefab));
            try
            {
                MeshFilter filter = probe.GetComponentInChildren<MeshFilter>();
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                Physics.SyncTransforms();

                float sill = float.NaN;
                var ray = new Ray(new Vector3(0f, FullWallHeight + 1f, 0f), Vector3.down);
                for (int i = 0; i < 32 && collider.Raycast(ray, out RaycastHit hit, 10f); i++)
                {
                    if (hit.point.y > 0.4f) sill = hit.point.y;
                    ray.origin = hit.point + Vector3.down * 0.005f;
                }

                if (float.IsNaN(sill)) throw new InvalidOperationException("Couldn't find the window sill in House_WallWindow.");
                return sill;
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }
        }

        /// <summary>Group whose whole hierarchy bakes as Not Walkable, so nothing can be stood on or stepped over.</summary>
        private static Transform NotWalkableGroup(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var modifier = go.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = NotWalkableArea;
            modifier.applyToChildren = true;
            return go.transform;
        }

        // ---------- Prefab placement ----------

        private static GameObject LoadPrefab(string path) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(path)
            ?? throw new InvalidOperationException($"Missing prefab {path}. Run RpgGame → Rebuild Placeholder Art Prefabs.");

        private static GameObject Instantiate(string path, Transform parent, Vector3 localPosition)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab(path), parent);
            go.transform.localPosition = localPosition;
            return go;
        }

        /// <summary>A prop prefab from Prefabs/Props by name.</summary>
        private static GameObject Place(string prop, Transform parent, Vector3 localPosition, float yaw = 0f)
        {
            GameObject go = Instantiate($"{PropPrefabs}/{prop}.prefab", parent, localPosition);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        /// <summary>Moves <paramref name="go"/> vertically so its visible bottom (or top) is at world height <paramref name="y"/>.</summary>
        private static void SitOn(GameObject go, float y, bool top)
        {
            Bounds b = PlaceholderArtBuilder.RendererBounds(go);
            go.transform.position += Vector3.up * (y - (top ? b.max.y : b.min.y));
        }

        /// <summary>The scene's layout assumes these piece sizes; fail loudly if the kit or its import scale changes.</summary>
        private static void CheckPieceSize(string path, float x, float y, float z)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab(path));
            try
            {
                Vector3 size = PlaceholderArtBuilder.RendererBounds(go).size;
                bool ok = Mathf.Abs(size.x - x) < 0.05f && Mathf.Abs(size.z - z) < 0.05f && (float.IsNaN(y) || Mathf.Abs(size.y - y) < 0.05f);
                if (!ok) throw new InvalidOperationException($"{path} is {size}, the layout expects ({x}, {y}, {z}).");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void BuildRoof(Materials mats)
        {
            // Outside "Level" so it is not baked into the NavMesh.
            var interior = new GameObject("House_Interior");
            interior.layer = IgnoreRaycastLayer;
            var trigger = interior.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.2f, 0f);
            trigger.size = new Vector3(HouseWidth - WallThickness, 2.4f, HouseDepth - WallThickness);

            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "Roof";
            Object.DestroyImmediate(roof.GetComponent<Collider>()); // never block click raycasts
            roof.transform.SetParent(interior.transform, false);
            roof.transform.localPosition = new Vector3(0f, FullWallHeight + 0.1f, 0f);
            roof.transform.localScale = new Vector3(HouseWidth + 0.6f, 0.2f, HouseDepth + 0.6f);
            var roofRenderer = roof.GetComponent<Renderer>();
            roofRenderer.sharedMaterial = mats.Roof;

            var hider = interior.AddComponent<RoofHider>();
            var so = new SerializedObject(hider);
            SerializedProperty list = so.FindProperty("_roofRenderers");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = roofRenderer;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Player, marker, camera ----------

        private static ClickMarker BuildClickMarker(Materials mats)
        {
            var root = new GameObject("ClickMarker");
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Visual";
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.layer = IgnoreRaycastLayer;
            disc.transform.SetParent(root.transform, false);
            disc.transform.localScale = new Vector3(0.5f, 0.01f, 0.5f);
            var r = disc.GetComponent<Renderer>();
            r.sharedMaterial = mats.Marker;
            r.shadowCastingMode = ShadowCastingMode.Off;

            var marker = root.AddComponent<ClickMarker>();
            SetRef(marker, "_visual", r);
            return marker;
        }

        /// <summary>
        /// The Player prefab (model, NavMeshAgent, run/idle animation, kinematic body, Ignore Raycast layer)
        /// plus the scene-specific movement components.
        /// </summary>
        private static GameObject BuildPlayer(MovementSettings movement, InputActionAsset actions, ClickMarker marker)
        {
            GameObject player = Instantiate($"{Prefabs}/Player.prefab", null, PlayerStart);
            player.name = "Player";

            var mover = player.AddComponent<PlayerMover>();
            SetRef(mover, "_settings", movement);

            var input = player.AddComponent<ClickToMoveInput>();
            SetRef(input, "_actions", actions);
            SetRef(input, "_mover", mover);
            SetRef(input, "_marker", marker);
            return player;
        }

        private static Camera BuildCamera(Transform target, InputActionAsset actions, ClickToMoveInput input)
        {
            Camera main = Camera.main ?? throw new InvalidOperationException("Default scene has no Main Camera.");
            main.orthographic = true;
            main.orthographicSize = StartOrthoSize;
            main.gameObject.AddComponent<CinemachineBrain>();
            SetRef(input, "_camera", main);

            Quaternion rotation = IsometricView.Rotation(CameraPitch, CameraYaw);
            Vector3 offset = IsometricView.FollowOffset(CameraPitch, CameraYaw, CameraDistance);

            var go = new GameObject("IsoCamera");
            go.transform.SetPositionAndRotation(target.position + offset, rotation);

            var cam = go.AddComponent<CinemachineCamera>();
            LensSettings lens = LensSettings.Default;
            lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
            lens.OrthographicSize = StartOrthoSize;
            lens.NearClipPlane = 0.1f;
            lens.FarClipPlane = 200f;
            cam.Lens = lens;
            cam.Follow = target;

            // No rotation-control component: the camera keeps its fixed isometric rotation.
            var follow = go.AddComponent<CinemachineFollow>();
            follow.FollowOffset = offset;
            TrackerSettings tracker = TrackerSettings.Default;
            tracker.BindingMode = BindingMode.WorldSpace;
            tracker.PositionDamping = new Vector3(0.6f, 0.6f, 0.6f);
            follow.TrackerSettings = tracker;

            var zoom = go.AddComponent<CameraZoom>();
            SetRef(zoom, "_actions", actions);

            main.transform.SetPositionAndRotation(go.transform.position, rotation);
            return main;
        }

        // ---------- Interaction: player components and UI ----------

        private static void AddPlayerInteraction(GameObject player, InputActionAsset actions, InteractionSettings settings,
                                                 InteractionUi ui, ClickMarker marker, Camera cam, CaseRunner runner,
                                                 CaseDialogue dialogue)
        {
            var interactor = player.AddComponent<PlayerInteractor>();
            SetRef(interactor, "_actions", actions);
            SetRef(interactor, "_mover", player.GetComponent<PlayerMover>());
            SetRef(interactor, "_settings", settings);
            SetRef(interactor, "_ui", ui);
            SetRef(interactor, "_marker", marker);
            SetRef(interactor, "_case", runner);
            SetRef(interactor, "_dialogue", dialogue);
            SetRef(player.GetComponent<ClickToMoveInput>(), "_interactor", interactor);
            // Presenting to objects (#30): a journal entry dropped on the action menu goes to the open object.
            SetRef(ui.GetComponentInChildren<PresentDropTarget>(true), "_ui", interactor);

            var hover = player.AddComponent<InteractionHover>();
            SetRef(hover, "_actions", actions);
            SetRef(hover, "_camera", cam);
            SetRef(hover, "_settings", settings);
            SetRef(hover, "_ui", ui);
        }

        // ---------- Case: clues, skills and the journal ----------

        private static CaseRunner BuildCase(CaseDefinition caseDef)
        {
            var runner = new GameObject("Case").AddComponent<CaseRunner>();
            SetRef(runner, "_case", caseDef);
            SetRef(runner, "_skills", GetOrCreatePlayerSkills());
            return runner;
        }

        // ---------- Dialogue (M4) ----------

        /// <summary>
        /// The DialogueRunner with the case's Yarn project, the bridge to the case (<see cref="CaseDialogue"/>) and the
        /// placeholder dialogue UI: its own canvas, a panel at the bottom centre with the speaker, the line, the
        /// options and a Continue button. The presenter sits on the always-active canvas (the runner skips inactive
        /// presenters); only the panel is shown and hidden.
        /// </summary>
        private static CaseDialogue BuildDialogue(CaseRunner caseRunner)
        {
            var project = AssetDatabase.LoadAssetAtPath<YarnProject>(YarnProjectPath)
                          ?? throw new InvalidOperationException($"Missing Yarn project at {YarnProjectPath}");
            if (project.Program == null)
                throw new InvalidOperationException($"{YarnProjectPath} has no compiled program; fix the Yarn errors first.");

            Font font = UiFont();
            var canvasGo = new GameObject("DialogueUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5; // over the interaction popup, under the journal
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());
            var gold = new Color(1f, 0.85f, 0.45f);
            var paper = new Color(0.92f, 0.9f, 0.86f);

            // The window (shared with the object window, owner PR #33): history, options, Continue, Present line.
            ConversationWindow w = BuildConversationWindow(canvasGo.transform, font, withContinue: true);
            RectTransform panel = w.Panel;
            ConversationHistoryView history = w.History;
            RectTransform options = w.Options;
            Button optionButton = w.OptionTemplate;
            Button continueButton = w.Continue;
            Button journalButton = w.PresentButton;

            var presenter = canvasGo.AddComponent<DialogueUi>();
            SetRef(presenter, "_panel", panel.gameObject);
            SetRef(presenter, "_title", w.Title);
            SetRef(presenter, "_history", history);
            SetRef(presenter, "_continueButton", continueButton);
            SetRef(presenter, "_optionParent", options);
            SetRef(presenter, "_optionTemplate", optionButton);
            SetRef(presenter, "_journalButton", journalButton);
            var drop = panel.gameObject.AddComponent<PresentDropTarget>();
            SetRef(drop, "_ui", presenter);
            panel.gameObject.SetActive(false);

            var go = new GameObject("Dialogue");
            var storage = go.AddComponent<InMemoryVariableStorage>();
            var runner = go.AddComponent<DialogueRunner>();
            var so = new SerializedObject(runner);
            (so.FindProperty("yarnProject") ?? throw new InvalidOperationException("DialogueRunner has no 'yarnProject'.")).objectReferenceValue = project;
            (so.FindProperty("variableStorage") ?? throw new InvalidOperationException("DialogueRunner has no 'variableStorage'.")).objectReferenceValue = storage;
            SerializedProperty presenters = so.FindProperty("dialoguePresenters") ?? throw new InvalidOperationException("DialogueRunner has no 'dialoguePresenters'.");
            presenters.arraySize = 1;
            presenters.GetArrayElementAtIndex(0).objectReferenceValue = presenter;
            so.ApplyModifiedPropertiesWithoutUndo();
            runner.autoStart = false;

            var dialogue = go.AddComponent<CaseDialogue>();
            SetRef(dialogue, "_runner", runner);
            SetRef(dialogue, "_case", caseRunner);
            SetRef(presenter, "_dialogue", dialogue);
            return dialogue;
        }

        /// <summary>
        /// Its own canvas (above the interaction UI): the Journal button and panel (left), the "New clue" notification
        /// (top centre) and the debug skill toggles (top right, under the button).
        /// </summary>
        private static void BuildJournalUi(InputActionAsset actions, CaseRunner runner, CaseDialogue dialogue)
        {
            Font font = UiFont();
            var canvasGo = new GameObject("JournalUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());
            var gold = new Color(1f, 0.85f, 0.45f);
            var paper = new Color(0.92f, 0.9f, 0.86f);

            // Journal button, top right.
            (Button openButton, _) = UiButton("JournalButton", canvasGo.transform, "Journal (J)", font);
            var openRect = (RectTransform)openButton.transform;
            openRect.anchorMin = openRect.anchorMax = openRect.pivot = Vector2.one;
            openRect.anchoredPosition = new Vector2(-32f, -32f);
            openRect.sizeDelta = new Vector2(220f, UiStyle.Px(56f));

            // Quit Game (owner, PR #34): left of the Journal button, the same style.
            (Button quitButton, _) = UiButton("QuitGameButton", canvasGo.transform, QuitGameUi.ButtonLabel, font);
            var quitRect = (RectTransform)quitButton.transform;
            quitRect.anchorMin = quitRect.anchorMax = quitRect.pivot = Vector2.one;
            quitRect.anchoredPosition = new Vector2(-32f - 220f - 16f, -32f);
            quitRect.sizeDelta = new Vector2(220f, UiStyle.Px(56f));
            BuildQuitGameUi(font, quitButton);

            // The Debug panel under it (owner, PR #25): a button (and F4) opens and collapses it, one section per thing it debugs.
            (RectTransform debug, Transform skills, Transform idsSection, Transform caseSection) = BuildDebugPanel(canvasGo.transform, font);
            (Button arcane, Text arcaneLabel) = UiButton("ArcaneSense", skills, "Arcane Sense", font);
            (Button medicine, Text medicineLabel) = UiButton("Medicine", skills, "Medicine", font);
            arcane.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            medicine.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            (Button ids, Text idsLabel) = UiButton("Ids", idsSection, "Ids: hidden (F3)", font);
            ids.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            var toggle = debug.gameObject.AddComponent<DebugSkillToggle>(); // on the always-active root: F1–F3 work while collapsed
            SetRef(toggle, "_idsButton", ids);
            SetRef(toggle, "_idsLabel", idsLabel);
            SetRef(toggle, "_case", runner);
            SetRef(toggle, "_arcaneSenseButton", arcane);
            SetRef(toggle, "_arcaneSenseLabel", arcaneLabel);
            SetRef(toggle, "_medicineButton", medicine);
            SetRef(toggle, "_medicineLabel", medicineLabel);

            // "New clue" notification, top centre. Never blocks clicks.
            RectTransform toast = UiPanel("Notification", canvasGo.transform, new Color(0.12f, 0.1f, 0.05f, 1f), raycastTarget: false);
            toast.anchorMin = toast.anchorMax = toast.pivot = new Vector2(0.5f, 1f);
            toast.anchoredPosition = new Vector2(0f, -32f);
            var toastLayout = toast.gameObject.AddComponent<HorizontalLayoutGroup>();
            toastLayout.padding = UiStyle.Pad(24, 24, 12, 12);
            toastLayout.childControlWidth = toastLayout.childControlHeight = true;
            toastLayout.childForceExpandWidth = toastLayout.childForceExpandHeight = false;
            FitToContent(toast.gameObject, horizontal: true);
            Text toastText = UiText("Text", toast, font, FontStyle.Bold, gold);
            toastText.horizontalOverflow = HorizontalWrapMode.Overflow;

            // The journal: left side, full height. Narrow enough to clear the inspect popup at the bottom centre.
            RectTransform panel = UiPanel("JournalPanel", canvasGo.transform, UiStyle.PanelColor, raycastTarget: true);
            panel.anchorMin = new Vector2(0f, 0f);
            panel.anchorMax = new Vector2(0f, 1f);
            panel.pivot = new Vector2(0f, 0.5f);
            panel.anchoredPosition = new Vector2(32f, 0f);
            panel.sizeDelta = new Vector2(520f, -64f);
            var panelLayout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            panelLayout.padding = UiStyle.Pad(24, 24, 18, 18);
            panelLayout.spacing = UiStyle.Px(12f);
            panelLayout.childControlWidth = panelLayout.childControlHeight = true;
            panelLayout.childForceExpandWidth = true;
            panelLayout.childForceExpandHeight = false;

            var header = new GameObject("Header", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            header.transform.SetParent(panel, false);
            var headerLayout = header.GetComponent<HorizontalLayoutGroup>();
            headerLayout.childControlWidth = headerLayout.childControlHeight = true;
            headerLayout.childForceExpandWidth = false;
            headerLayout.childForceExpandHeight = false;
            headerLayout.childAlignment = TextAnchor.MiddleLeft;
            Text heading = UiText("Title", header.transform, font, FontStyle.Bold, gold);
            heading.text = "Journal";
            heading.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            (Button closeButton, _) = UiButton("Close", header.transform, "×", font);
            var closeSize = closeButton.gameObject.AddComponent<LayoutElement>();
            closeSize.preferredWidth = closeSize.preferredHeight = UiStyle.Px(44f);

            // Tabs: Notes | Conversations (M4; "Notes" since #29).
            var tabs = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabs.transform.SetParent(panel, false);
            var tabsLayout = tabs.GetComponent<HorizontalLayoutGroup>();
            tabsLayout.spacing = UiStyle.Px(8f);
            tabsLayout.childControlWidth = tabsLayout.childControlHeight = true;
            tabsLayout.childForceExpandWidth = true;
            tabsLayout.childForceExpandHeight = false;
            (Button notesTab, _) = UiButton("NotesTab", tabs.transform, "Notes", font);
            (Button conversationsTab, _) = UiButton("ConversationsTab", tabs.transform, "Conversations", font);
            notesTab.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(42f);
            conversationsTab.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(42f);

            // Who or what a dragged entry is presented to right now (owner, PR #33): the person talked to or the object used.
            Text presentTarget = UiText("PresentTarget", panel, font, FontStyle.Italic, gold);
            presentTarget.gameObject.SetActive(false);

            // Conversations: one button per person talked to, then that person's whole history.
            var conversations = new GameObject("Conversations", typeof(RectTransform), typeof(VerticalLayoutGroup));
            conversations.transform.SetParent(panel, false);
            var conversationsLayout = conversations.GetComponent<VerticalLayoutGroup>();
            conversationsLayout.spacing = UiStyle.Px(10f);
            conversationsLayout.childControlWidth = conversationsLayout.childControlHeight = true;
            conversationsLayout.childForceExpandWidth = true;
            conversationsLayout.childForceExpandHeight = false;
            conversations.AddComponent<LayoutElement>().flexibleHeight = 1f;
            var people = new GameObject("People", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            people.SetParent(conversations.transform, false);
            var peopleLayout = people.GetComponent<HorizontalLayoutGroup>();
            peopleLayout.spacing = UiStyle.Px(8f);
            peopleLayout.childControlWidth = peopleLayout.childControlHeight = true;
            peopleLayout.childForceExpandWidth = false;
            peopleLayout.childForceExpandHeight = false;
            (Button personTemplate, _) = UiButton("PersonTemplate", people, "Person", font);
            var personSize = personTemplate.gameObject.AddComponent<LayoutElement>();
            personSize.preferredWidth = 140f;
            personSize.preferredHeight = UiStyle.Px(38f);
            Text noConversations = UiText("NoConversations", conversations.transform, font, FontStyle.Italic, new Color(0.7f, 0.68f, 0.64f));
            noConversations.text = "You haven't talked to anyone yet.";
            ConversationHistoryView journalHistory = BuildHistoryView(conversations.transform, font);

            // Scrolling list of entries.
            (ScrollRect scroll, RectTransform view, RectTransform content) =
                ScrollView("Entries", panel, new Color(0f, 0f, 0f, 0.2f), UiStyle.Pad(12, 12, 12, 12), 20f);
            view.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            Text empty = UiText("EmptyHint", content, font, FontStyle.Italic, new Color(0.7f, 0.68f, 0.64f));
            empty.text = "Nothing noted yet. Inspect things and talk to people.";
            // #8: once everything in the case has been found, a plain line at the top of the notes says so.
            Text everythingFound = UiText("EverythingFound", content, font, FontStyle.Italic, gold);
            everythingFound.gameObject.SetActive(false);

            // Close the case (M5): at the bottom of the journal, whichever tab is shown.

            var entry = new GameObject("EntryTemplate", typeof(RectTransform), typeof(VerticalLayoutGroup));
            entry.transform.SetParent(content, false);
            var entryLayout = entry.GetComponent<VerticalLayoutGroup>();
            entryLayout.spacing = UiStyle.Px(6f);
            entryLayout.padding = UiStyle.Pad(8, 8, 6, 6); // room for the card it shows while it can be presented
            entryLayout.childControlWidth = entryLayout.childControlHeight = true;
            entryLayout.childForceExpandWidth = true;
            entryLayout.childForceExpandHeight = false;
            Text entryTitle = UiText("Title", entry.transform, font, FontStyle.Bold, gold);
            Text entryBody = UiText("Body", entry.transform, font, FontStyle.Normal, paper);
            // Present (#24): the whole entry is dragged onto the dialogue or object window (owner, PR #40: no Present
            // button; a click never presents). Its background, over the whole entry, is what the pointer hits.
            var entryBackground = entry.AddComponent<Image>();
            entryBackground.color = Color.clear;
            entryBackground.raycastTarget = true;
            var drag = entry.AddComponent<PresentDragSource>();
            var entryView = entry.AddComponent<JournalEntryView>();
            SetRef(entryView, "_title", entryTitle);
            SetRef(entryView, "_body", entryBody);
            SetRef(entryView, "_drag", drag);
            entry.SetActive(false);

            var journal = canvasGo.AddComponent<JournalUi>();
            SetRef(journal, "_actions", actions);
            SetRef(journal, "_case", runner);
            SetRef(journal, "_panel", panel.gameObject);
            SetRef(journal, "_entryParent", content);
            SetRef(journal, "_entryTemplate", entryView);
            SetRef(journal, "_emptyHint", empty.gameObject);
            SetRef(journal, "_everythingFoundText", everythingFound);
            SetRef(journal, "_openButton", openButton);
            SetRef(journal, "_closeButton", closeButton);
            SetRef(journal, "_notification", toast.gameObject);
            SetRef(journal, "_notificationText", toastText);
            SetRef(journal, "_notesTab", notesTab);
            SetRef(journal, "_conversationsTab", conversationsTab);
            SetRef(journal, "_notesView", view.gameObject);
            SetRef(journal, "_notesScroll", scroll);
            SetRef(journal, "_conversationsView", conversations);
            SetRef(journal, "_dialogue", dialogue);
            SetRef(journal, "_history", journalHistory);
            SetRef(journal, "_personParent", people);
            SetRef(journal, "_personTemplate", personTemplate);
            SetRef(journal, "_noConversationsHint", noConversations.gameObject);
            SetRef(journal, "_dialogueUi", Object.FindAnyObjectByType<DialogueUi>(FindObjectsInactive.Include));
            SetRef(journal, "_objectMenu", Object.FindAnyObjectByType<PlayerInteractor>(FindObjectsInactive.Include));
            SetRef(journal, "_presentTargetText", presentTarget);
            personTemplate.gameObject.SetActive(false);
            conversations.SetActive(false);
            panel.gameObject.SetActive(false);
            toast.gameObject.SetActive(false);

            CreditsUi credits = BuildCreditsUi(font); // from the first screen and the ending (owner, PR #37)
            CloseCaseUi close = BuildCloseCaseUi(font, runner, journal, dialogue, credits); // opened at the gate (owner, PR #33)
            BuildDebugCaseSection(caseSection, font, close);
            BuildPlaytestConsentUi(font, actions, credits);
        }

        /// <summary>
        /// "Quit the game?" with Quit and Cancel (owner, PR #34), on its own canvas over the journal, the dialogue and the
        /// Close the case panel: the same dimmed backdrop and box as the case's "Are you sure?".
        /// </summary>
        private static void BuildQuitGameUi(Font font, Button openButton)
        {
            var canvasGo = new GameObject("QuitGameUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25; // over the Close the case panel (20), under the playtest first screen (30)
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());

            RectTransform confirm = FullScreen("Confirm", canvasGo.transform, UiStyle.ScreenColor); // covers every window: one at a time
            RectTransform box = CentredWindow("Box", confirm, 760f, UiStyle.Pad(36, 36, 28, 28), 20f);
            box.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            Text question = UiText("Question", box, font, FontStyle.Bold, new Color(1f, 0.85f, 0.45f));
            question.alignment = TextAnchor.MiddleCenter;
            question.text = QuitGameUi.Question;
            var answers = new GameObject("Answers", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            answers.transform.SetParent(box, false);
            var answersLayout = answers.GetComponent<HorizontalLayoutGroup>();
            answersLayout.spacing = UiStyle.Px(16f);
            answersLayout.childControlWidth = answersLayout.childControlHeight = true;
            answersLayout.childForceExpandWidth = true;
            answersLayout.childForceExpandHeight = false;
            (Button cancel, _) = UiButton("Cancel", answers.transform, QuitGameUi.CancelLabel, font);
            (Button quit, _) = UiButton("Quit", answers.transform, QuitGameUi.QuitLabel, font);
            quit.GetComponent<Image>().color = new Color(0.45f, 0.14f, 0.08f, 1f);
            cancel.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(54f);
            quit.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(54f);
            confirm.gameObject.SetActive(false);

            var ui = canvasGo.AddComponent<QuitGameUi>();
            SetRef(ui, "_openButton", openButton);
            SetRef(ui, "_confirm", confirm.gameObject);
            SetRef(ui, "_quitButton", quit);
            SetRef(ui, "_cancelButton", cancel);
        }

        // ---------- Playtest build (#31) ----------

        /// <summary>The playtest log's listener (#48): it hears the game's events and writes the log's lines.</summary>
        private static void BuildPlaytestRecorder(CaseRunner runner, CaseDialogue dialogue, PlayerInteractor interactor)
        {
            var recorder = new GameObject("PlaytestRecorder").AddComponent<PlaytestRecorder>();
            SetRef(recorder, "_case", runner);
            SetRef(recorder, "_dialogue", dialogue);
            SetRef(recorder, "_dialogueUi", Object.FindAnyObjectByType<DialogueUi>(FindObjectsInactive.Include));
            SetRef(recorder, "_interactor", interactor);
            SetRef(recorder, "_journal", Object.FindAnyObjectByType<JournalUi>(FindObjectsInactive.Include));
            SetRef(recorder, "_closeCase", Object.FindAnyObjectByType<CloseCaseUi>(FindObjectsInactive.Include));
            SetRef(recorder, "_quit", Object.FindAnyObjectByType<QuitGameUi>(FindObjectsInactive.Include));
        }

        /// <summary>
        /// The first screen of a playtest build, over everything: the version and the playtest log's disclaimer, then
        /// "Play with the log on" / "off". The texts are filled in at runtime from <see cref="PlaytestConsent"/>; it only
        /// shows in a built game (<see cref="PlaytestConsentUi"/>).
        /// </summary>
        private static void BuildPlaytestConsentUi(Font font, InputActionAsset actions, CreditsUi credits)
        {
            var canvasGo = new GameObject("PlaytestConsentUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30; // over the Close the case panel and everything else
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());
            var gold = new Color(1f, 0.85f, 0.45f);
            var paper = new Color(0.92f, 0.9f, 0.86f);
            var dim = new Color(0.7f, 0.68f, 0.64f);

            // Like the ending: the whole screen, the window in the middle.
            RectTransform screen = FullScreen("ConsentScreen", canvasGo.transform, UiStyle.ScreenColor);
            RectTransform window = CentredWindow("Window", screen, 1200f, UiStyle.Pad(40, 40, 30, 30), 18f);
            Text title = UiText("Title", window, font, FontStyle.Bold, gold);
            title.text = PlaytestConsent.Title;
            Text version = UiText("Version", window, font, FontStyle.Italic, dim);
            Text body = UiText("Body", window, font, FontStyle.Normal, paper);
            body.lineSpacing = 1.1f;
            var answers = new GameObject("Answers", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            answers.transform.SetParent(window, false);
            var answersLayout = answers.GetComponent<HorizontalLayoutGroup>();
            answersLayout.spacing = UiStyle.Px(16f);
            answersLayout.childControlWidth = answersLayout.childControlHeight = true;
            answersLayout.childForceExpandWidth = true;
            answersLayout.childForceExpandHeight = false;
            (Button creditsButton, _) = UiButton("Credits", answers.transform, GameCredits.OpenLabel, font);
            creditsButton.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(58f);
            (Button off, _) = UiButton("LogOff", answers.transform, PlaytestConsent.LogOffLabel, font);
            (Button on, _) = UiButton("LogOn", answers.transform, PlaytestConsent.LogOnLabel, font);
            off.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(58f);
            on.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(58f);

            var ui = canvasGo.AddComponent<PlaytestConsentUi>();
            SetRef(ui, "_screen", screen.gameObject);
            SetRef(ui, "_title", title);
            SetRef(ui, "_version", version);
            SetRef(ui, "_body", body);
            SetRef(ui, "_logOnButton", on);
            SetRef(ui, "_logOffButton", off);
            SetRef(ui, "_actions", actions);
            SetRef(ui, "_intro", BuildIntroScreens(canvasGo, font, gold, paper, dim));
            SetRef(ui, "_creditsButton", creditsButton);
            SetRef(ui, "_credits", credits);
            screen.gameObject.SetActive(false);
        }

        /// <summary>
        /// The credits (owner, PR #37): their own canvas (the window that opens them hides), the same full-screen
        /// backdrop and window as the first screen, the text from <see cref="GameCredits"/>, and Back.
        /// </summary>
        private static CreditsUi BuildCreditsUi(Font font)
        {
            var canvasGo = new GameObject("CreditsUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 22; // over the ending (20), under Quit Game (25); the first screen (30) hides while it shows
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());
            RectTransform screen = FullScreen("CreditsScreen", canvasGo.transform, UiStyle.ScreenColor);
            RectTransform window = CentredWindow("Window", screen, 1200f, UiStyle.Pad(40, 40, 30, 30), 18f);
            Text title = UiText("Title", window, font, FontStyle.Bold, new Color(1f, 0.85f, 0.45f));
            Text body = UiText("Body", window, font, FontStyle.Normal, new Color(0.92f, 0.9f, 0.86f));
            body.lineSpacing = 1.1f;
            var row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(window, false);
            var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            (Button back, _) = UiButton("Back", row.transform, GameCredits.BackLabel, font);
            var backSize = back.gameObject.AddComponent<LayoutElement>();
            backSize.preferredWidth = UiStyle.Px(240f);
            backSize.preferredHeight = UiStyle.Px(58f);

            var ui = canvasGo.AddComponent<CreditsUi>();
            SetRef(ui, "_screen", screen.gameObject);
            SetRef(ui, "_title", title);
            SetRef(ui, "_body", body);
            SetRef(ui, "_backButton", back);
            screen.gameObject.SetActive(false);
            return ui;
        }

        /// <summary>
        /// The intro screens (#36), on the first screen's canvas and shown after it: the same full-screen backdrop and
        /// window, a title, "1 of 5", the text, then Back, "Skip the introduction" and Next. The texts are filled in at runtime
        /// from <see cref="IntroText"/>. The text keeps a minimum height so the window and its buttons stay put between
        /// screens.
        /// </summary>
        private static IntroScreensUi BuildIntroScreens(GameObject canvasGo, Font font, Color gold, Color paper, Color dim)
        {
            RectTransform screen = FullScreen("IntroScreen", canvasGo.transform, UiStyle.ScreenColor);
            RectTransform window = CentredWindow("Window", screen, 1200f, UiStyle.Pad(40, 40, 30, 30), 18f);
            Text title = UiText("Title", window, font, FontStyle.Bold, gold);
            Text page = UiText("Page", window, font, FontStyle.Italic, dim);
            Text body = UiText("Body", window, font, FontStyle.Normal, paper);
            body.lineSpacing = 1.1f;
            body.supportRichText = false; // "[Arcane Sense]" and the like are shown as written
            body.gameObject.AddComponent<LayoutElement>().minHeight = UiStyle.Px(460f);

            // The controls screen (owner, PR #37): headed sections of two-column rows (key or click, then what it does),
            // built at runtime from IntroText.ControlSections; shown in place of the body text on that screen.
            var controls = new GameObject("Controls", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            controls.SetParent(window, false);
            var controlsLayout = controls.GetComponent<VerticalLayoutGroup>();
            controlsLayout.spacing = UiStyle.Px(4f);
            controlsLayout.childControlWidth = controlsLayout.childControlHeight = true;
            controlsLayout.childForceExpandWidth = true;
            controlsLayout.childForceExpandHeight = false;
            controls.gameObject.AddComponent<LayoutElement>().minHeight = UiStyle.Px(460f);
            Text headingTemplate = UiText("HeadingTemplate", controls, font, FontStyle.Bold, gold);
            headingTemplate.gameObject.AddComponent<LayoutElement>().minHeight = UiStyle.Px(40f); // a little air above each heading
            headingTemplate.alignment = TextAnchor.LowerLeft;
            var rowTemplate = new GameObject("RowTemplate", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowTemplate.transform.SetParent(controls, false);
            var rowLayout = rowTemplate.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = UiStyle.Px(16f);
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;
            Text keyText = UiText("Key", rowTemplate.transform, font, FontStyle.Bold, paper);
            keyText.supportRichText = false;
            var keySize = keyText.gameObject.AddComponent<LayoutElement>();
            keySize.minWidth = keySize.preferredWidth = UiStyle.Px(330f); // the key column
            Text doesText = UiText("Does", rowTemplate.transform, font, FontStyle.Normal, paper);
            doesText.supportRichText = false;
            doesText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            headingTemplate.gameObject.SetActive(false);
            rowTemplate.SetActive(false);
            controls.gameObject.SetActive(false);

            var buttons = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            buttons.transform.SetParent(window, false);
            var buttonsLayout = buttons.GetComponent<HorizontalLayoutGroup>();
            buttonsLayout.spacing = UiStyle.Px(16f);
            buttonsLayout.childControlWidth = buttonsLayout.childControlHeight = true;
            buttonsLayout.childForceExpandWidth = false;
            buttonsLayout.childForceExpandHeight = false;
            // Back on the left; Skip and Next on the right. Fixed widths and a spacer, so no button moves when Back (first
            // screen) or Skip (last screen) hides.
            (Button back, _) = UiButton("Back", buttons.transform, IntroText.BackLabel, font);
            var spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(buttons.transform, false);
            spacer.GetComponent<LayoutElement>().flexibleWidth = 1f;
            (Button skip, _) = UiButton("Skip", buttons.transform, IntroText.SkipLabel, font);
            (Button next, Text nextLabel) = UiButton("Next", buttons.transform, IntroText.NextLabel, font);
            foreach ((Button b, float width) in new[] { (back, 240f), (skip, 340f), (next, 240f) })
            {
                var size = b.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = UiStyle.Px(width);
                size.preferredHeight = UiStyle.Px(58f);
            }

            var ui = canvasGo.AddComponent<IntroScreensUi>();
            SetRef(ui, "_screen", screen.gameObject);
            SetRef(ui, "_title", title);
            SetRef(ui, "_page", page);
            SetRef(ui, "_body", body);
            SetRef(ui, "_nextButton", next);
            SetRef(ui, "_nextLabel", nextLabel);
            SetRef(ui, "_skipButton", skip);
            SetRef(ui, "_backButton", back);
            SetRef(ui, "_controls", controls);
            SetRef(ui, "_headingTemplate", headingTemplate);
            SetRef(ui, "_rowTemplate", rowTemplate);
            screen.gameObject.SetActive(false);
            return ui;
        }

        // ---------- Close the case (M5) ----------

        /// <summary>
        /// Its own canvas, above everything: the Close the case panel (a dimmed backdrop that blocks the world, a window
        /// with one row per question, built at runtime from the case data), the "Are you sure?" box over it, and the
        /// full-screen ending.
        /// </summary>
        private static CloseCaseUi BuildCloseCaseUi(Font font, CaseRunner runner, JournalUi journal, CaseDialogue dialogue, CreditsUi credits)
        {
            var canvasGo = new GameObject("CloseCaseUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20; // over the journal and the dialogue
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());
            var gold = new Color(1f, 0.85f, 0.45f);
            var paper = new Color(0.92f, 0.9f, 0.86f);
            var dim = new Color(0.7f, 0.68f, 0.64f);

            // The panel: a backdrop over the whole screen (blocks clicks on the world), a window in the middle.
            RectTransform backdrop = FullScreen("CloseCasePanel", canvasGo.transform, new Color(0f, 0f, 0f, 0.6f));
            RectTransform window = CentredWindow("Window", backdrop, 1200f, UiStyle.Pad(36, 36, 26, 28), 14f);
            UiText("Title", window, font, FontStyle.Bold, gold).text = "Close the case";
            UiText("Hint", window, font, FontStyle.Italic, dim).text =
                "Name who is responsible and how it was done: one answer in each row. Once you close the case, it stays closed.";

            var rows = new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            rows.SetParent(window, false);
            var rowsLayout = rows.GetComponent<VerticalLayoutGroup>();
            rowsLayout.spacing = UiStyle.Px(14f);
            rowsLayout.childControlWidth = rowsLayout.childControlHeight = true;
            rowsLayout.childForceExpandWidth = true;
            rowsLayout.childForceExpandHeight = false;

            // Row template: the question, then its options side by side (cloned per option at runtime).
            var row = new GameObject("RowTemplate", typeof(RectTransform), typeof(VerticalLayoutGroup));
            row.transform.SetParent(rows, false);
            var rowLayout = row.GetComponent<VerticalLayoutGroup>();
            rowLayout.spacing = UiStyle.Px(6f);
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = true;
            rowLayout.childForceExpandHeight = false;
            UiText("Prompt", row.transform, font, FontStyle.Bold, gold);
            var options = new GameObject("Options", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            options.transform.SetParent(row.transform, false);
            var optionsLayout = options.GetComponent<HorizontalLayoutGroup>();
            optionsLayout.spacing = UiStyle.Px(8f);
            optionsLayout.childControlWidth = optionsLayout.childControlHeight = true;
            optionsLayout.childForceExpandWidth = true;
            optionsLayout.childForceExpandHeight = true;
            (Button option, Text optionLabel) = UiButton("OptionTemplate", options.transform, "Option", font);
            optionLabel.fontStyle = FontStyle.Normal;
            var optionSize = option.gameObject.AddComponent<LayoutElement>();
            optionSize.preferredHeight = UiStyle.Px(54f);
            optionSize.flexibleWidth = 1f;
            option.gameObject.SetActive(false);
            row.SetActive(false);

            var actions = new GameObject("Actions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actions.transform.SetParent(window, false);
            var actionsLayout = actions.GetComponent<HorizontalLayoutGroup>();
            actionsLayout.spacing = UiStyle.Px(16f);
            actionsLayout.childControlWidth = actionsLayout.childControlHeight = true;
            actionsLayout.childForceExpandWidth = actionsLayout.childForceExpandHeight = false;
            actionsLayout.childAlignment = TextAnchor.MiddleRight;
            (Button cancel, _) = UiButton("Cancel", actions.transform, "Not yet", font);
            (Button closeCase, _) = UiButton("CloseTheCase", actions.transform, "Close the case", font);
            closeCase.GetComponent<Image>().color = new Color(0.45f, 0.14f, 0.08f, 1f);
            foreach (Button b in new[] { cancel, closeCase })
            {
                var size = b.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = 260f;
                size.preferredHeight = UiStyle.Px(54f);
            }

            // "Are you sure?": over the panel, which stays visible behind it.
            RectTransform confirm = FullScreen("Confirm", backdrop, new Color(0f, 0f, 0f, 0.55f));
            RectTransform box = CentredWindow("Box", confirm, 760f, UiStyle.Pad(36, 36, 28, 28), 20f);
            box.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            Text question = UiText("Question", box, font, FontStyle.Bold, gold);
            question.alignment = TextAnchor.MiddleCenter;
            question.text = CloseCaseUi.ConfirmQuestion;
            var answers = new GameObject("Answers", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            answers.transform.SetParent(box, false);
            var answersLayout = answers.GetComponent<HorizontalLayoutGroup>();
            answersLayout.spacing = UiStyle.Px(16f);
            answersLayout.childControlWidth = answersLayout.childControlHeight = true;
            answersLayout.childForceExpandWidth = true;
            answersLayout.childForceExpandHeight = false;
            (Button no, _) = UiButton("No", answers.transform, "No, go back", font);
            (Button yes, _) = UiButton("Yes", answers.transform, "Yes, close it", font);
            yes.GetComponent<Image>().color = new Color(0.45f, 0.14f, 0.08f, 1f);
            no.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(54f);
            yes.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(54f);
            confirm.gameObject.SetActive(false);

            // The ending: the whole screen, the scene's last word, then a restart.
            RectTransform ending = FullScreen("Ending", canvasGo.transform, UiStyle.ScreenColor);
            RectTransform endingWindow = CentredWindow("Window", ending, 1100f, UiStyle.Pad(40, 40, 30, 30), 24f);
            // The ending's window: the same opaque panel as every window (owner, PR #34).
            Text endingTitle = UiText("Title", endingWindow, font, FontStyle.Bold, gold);
            endingTitle.alignment = TextAnchor.MiddleCenter;
            Text endingText = UiText("Text", endingWindow, font, FontStyle.Normal, paper);
            endingText.lineSpacing = 1.15f;
            var restartRow = new GameObject("RestartRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            restartRow.transform.SetParent(endingWindow, false);
            var restartLayout = restartRow.GetComponent<HorizontalLayoutGroup>();
            restartLayout.childControlWidth = restartLayout.childControlHeight = true;
            restartLayout.childForceExpandWidth = restartLayout.childForceExpandHeight = false;
            restartLayout.childAlignment = TextAnchor.MiddleCenter;
            restartLayout.spacing = UiStyle.Px(16f);
            (Button endingCredits, _) = UiButton("Credits", restartRow.transform, GameCredits.OpenLabel, font);
            var endingCreditsSize = endingCredits.gameObject.AddComponent<LayoutElement>();
            endingCreditsSize.preferredWidth = 280f;
            endingCreditsSize.preferredHeight = UiStyle.Px(58f);
            (Button restart, _) = UiButton("Restart", restartRow.transform, "Start again", font);
            var restartSize = restart.gameObject.AddComponent<LayoutElement>();
            restartSize.preferredWidth = 280f;
            restartSize.preferredHeight = UiStyle.Px(58f);
            // Exit (owner, PR #40): quits the game, with no question first, since the case is over.
            (Button exit, _) = UiButton("Exit", restartRow.transform, CloseCaseUi.ExitLabel, font);
            var exitSize = exit.gameObject.AddComponent<LayoutElement>();
            exitSize.preferredWidth = 280f;
            exitSize.preferredHeight = UiStyle.Px(58f);
            ending.gameObject.SetActive(false);

            var ui = canvasGo.AddComponent<CloseCaseUi>();
            SetRef(ui, "_case", runner);
            SetRef(ui, "_journal", journal);
            SetRef(ui, "_dialogue", dialogue);
            SetRef(ui, "_panel", backdrop.gameObject);
            SetRef(ui, "_rows", rows);
            SetRef(ui, "_window", window.gameObject); // hidden while "Are you sure?" shows
            SetRef(ui, "_rowTemplate", row);
            SetRef(ui, "_closeCaseButton", closeCase);
            SetRef(ui, "_cancelButton", cancel);
            SetRef(ui, "_confirm", confirm.gameObject);
            SetRef(ui, "_confirmText", question);
            SetRef(ui, "_yesButton", yes);
            SetRef(ui, "_noButton", no);
            SetRef(ui, "_ending", ending.gameObject);
            SetRef(ui, "_endingTitle", endingTitle);
            SetRef(ui, "_endingText", endingText);
            SetRef(ui, "_restartButton", restart);
            SetRef(ui, "_creditsButton", endingCredits);
            SetRef(ui, "_exitButton", exit);
            SetRef(ui, "_credits", credits);
            backdrop.gameObject.SetActive(false);
            return ui;
        }

        /// <summary>The Debug panel's "Case" section: a toggle, then (collapsed by default) the picks, their ending and a button to the panel.</summary>
        private static void BuildDebugCaseSection(Transform section, Font font, CloseCaseUi close)
        {
            (Button toggle, Text toggleLabel) = UiButton("Toggle", section, "Show case state", font);
            toggle.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            content.transform.SetParent(section, false);
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = UiStyle.Px(6f);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            Text status = UiText("Status", content.transform, font, FontStyle.Normal, new Color(0.92f, 0.9f, 0.86f));
            (Button open, _) = UiButton("OpenCloseCase", content.transform, "Open Close the case", font);
            open.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            content.SetActive(false);

            var debugCase = section.gameObject.AddComponent<DebugCaseSection>();
            SetRef(debugCase, "_closeCase", close);
            SetRef(debugCase, "_toggleButton", toggle);
            SetRef(debugCase, "_toggleLabel", toggleLabel);
            SetRef(debugCase, "_content", content);
            SetRef(debugCase, "_status", status);
            SetRef(debugCase, "_openPanelButton", open);
        }

        private static RectTransform FullScreen(string name, Transform parent, Color color)
        {
            RectTransform r = UiPanel(name, parent, color, raycastTarget: true);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        /// <summary>A window in the middle of its parent: fixed width, as tall as its content, children stacked.</summary>
        private static RectTransform CentredWindow(string name, Transform parent, float width, RectOffset padding, float spacing)
        {
            RectTransform w = UiPanel(name, parent, UiStyle.PanelColor, raycastTarget: true);
            w.anchorMin = w.anchorMax = w.pivot = new Vector2(0.5f, 0.5f);
            w.sizeDelta = new Vector2(width, 0f);
            var layout = w.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = padding;
            layout.spacing = UiStyle.Px(spacing);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            FitToContent(w.gameObject, horizontal: false);
            return w;
        }

        /// <summary>
        /// The Debug panel, top right under the Journal button: an always-active root with the open/collapse button and
        /// <see cref="DebugPanel"/>, and a collapsible body of labelled sections. Returns the root and the "Skills" and
        /// "Ids" sections. To add a section, call <see cref="DebugSection"/> on the body here.
        /// </summary>
        private static (RectTransform Root, Transform Skills, Transform Ids, Transform Case) BuildDebugPanel(Transform canvas, Font font)
        {
            var root = new GameObject("Debug", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            root.SetParent(canvas, false);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.one;
            root.anchoredPosition = new Vector2(-32f, -32f - UiStyle.Px(56f) - 12f); // under the Journal button
            root.sizeDelta = new Vector2(380f, 0f);
            var rootLayout = root.GetComponent<VerticalLayoutGroup>();
            rootLayout.spacing = UiStyle.Px(4f);
            rootLayout.childControlWidth = rootLayout.childControlHeight = true;
            rootLayout.childForceExpandWidth = true;
            rootLayout.childForceExpandHeight = false;
            FitToContent(root.gameObject, horizontal: false);

            (Button open, Text openLabel) = UiButton("DebugButton", root, "Debug (F4)", font);
            open.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            open.GetComponent<Image>().color = new Color(0.3f, 0.1f, 0.08f, 1f);

            RectTransform body = UiPanel("Body", root, new Color(0.15f, 0.05f, 0.05f, 1f), raycastTarget: true);
            var bodyLayout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyLayout.padding = UiStyle.Pad(10, 10, 8, 10);
            bodyLayout.spacing = UiStyle.Px(10f);
            bodyLayout.childControlWidth = bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;
            Transform skills = DebugSection(body, "Skills", font);
            Transform ids = DebugSection(body, "Ids", font);
            Transform caseSection = DebugSection(body, "Case", font);
            Transform versionSection = DebugSection(body, "Version", font); // #31: filled in at runtime
            Text version = UiText("Text", versionSection, font, FontStyle.Normal, new Color(0.92f, 0.9f, 0.86f));
            body.gameObject.SetActive(false); // collapsed by default

            var panel = root.gameObject.AddComponent<DebugPanel>();
            SetRef(panel, "_versionText", version);
            SetRef(panel, "_body", body.gameObject);
            SetRef(panel, "_openButton", open);
            SetRef(panel, "_openLabel", openLabel);
            return (root, skills, ids, caseSection);
        }

        /// <summary>A labelled section of the Debug panel; its controls go in the returned transform, under the label.</summary>
        private static Transform DebugSection(Transform body, string title, Font font)
        {
            var section = new GameObject(DebugPanel.SectionPrefix + title, typeof(RectTransform), typeof(VerticalLayoutGroup));
            section.transform.SetParent(body, false);
            var layout = section.GetComponent<VerticalLayoutGroup>();
            layout.spacing = UiStyle.Px(6f);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            UiText("Heading", section.transform, font, FontStyle.Bold, new Color(1f, 0.7f, 0.6f)).text = title;
            return section.transform;
        }

        public const float ScrollbarWidth = 16f;

        /// <summary>
        /// A vertical scroll view: the ScrollRect on <paramref name="name"/> (background, takes wheel and drag), a
        /// masked Viewport, a Content that grows with its children, and a draggable vertical Scrollbar on the right that
        /// hides (and gives its width back to the viewport) while everything fits. <see cref="ScrollUserInput"/> on the
        /// ScrollRect and the scrollbar reports when the player scrolls.
        /// </summary>
        private static (ScrollRect, RectTransform, RectTransform) ScrollView(string name, Transform parent, Color background,
                                                                            RectOffset padding, float spacing)
        {
            RectTransform root = UiPanel(name, parent, background, raycastTarget: true);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(root, false);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.pivot = new Vector2(0f, 1f);
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-ScrollbarWidth, 0f); // the ScrollRect widens it while the bar is hidden

            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var contentLayout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            contentLayout.padding = padding;
            contentLayout.spacing = UiStyle.Px(spacing);
            contentLayout.childControlWidth = contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;
            FitToContent(content.gameObject, horizontal: false);

            // Scrollbar: a track on the right, a handle that's dragged.
            RectTransform bar = UiPanel("Scrollbar", root, new Color(0f, 0f, 0f, 0.35f), raycastTarget: true);
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = Vector2.one;
            bar.pivot = new Vector2(1f, 0.5f);
            bar.sizeDelta = new Vector2(ScrollbarWidth, 0f);
            bar.anchoredPosition = Vector2.zero;
            var area = new GameObject("Sliding Area", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(bar, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(2f, 2f);
            area.offsetMax = new Vector2(-2f, -2f);
            RectTransform handle = UiPanel("Handle", area, new Color(0.75f, 0.62f, 0.38f, 0.95f), raycastTarget: true);
            handle.offsetMin = handle.offsetMax = Vector2.zero;
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            var colors = scrollbar.colors;
            colors.highlightedColor = new Color(1.25f, 1.2f, 1.1f);
            colors.pressedColor = new Color(1.4f, 1.3f, 1.1f);
            scrollbar.colors = colors;

            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scroll.verticalScrollbarSpacing = 0f;
            root.gameObject.AddComponent<ScrollUserInput>();
            bar.gameObject.AddComponent<ScrollUserInput>();
            return (scroll, root, content);
        }

        /// <summary>
        /// The parts of a conversation-style window (see <see cref="BuildConversationWindow"/>).
        private struct ConversationWindow
        {
            public RectTransform Panel;
            public Text Title;
            public ConversationHistoryView History;
            public RectTransform Options;
            public Button OptionTemplate, Continue, PresentButton;
        }

        /// <summary>
        /// The window used for talking to people and for using objects (owner, PR #33: interacting with objects behaves
        /// like talking): a fixed-size panel right of centre (clear of the journal on the left, which ends at 552 of 1920,
        /// so entries can be dragged onto it), a title (the person's or object's name, #39), a scrollable history (newest at the
        /// bottom), the options below it, optionally a Continue button, and the Present line. It never resizes: the
        /// history takes whatever room is left and scrolls.
        /// </summary>
        private static ConversationWindow BuildConversationWindow(Transform canvas, Font font, bool withContinue)
        {
            var w = new ConversationWindow();
            RectTransform panel = UiPanel("Panel", canvas, UiStyle.PanelColor, raycastTarget: true);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(140f, 40f);
            panel.sizeDelta = new Vector2(1000f, 640f); // fixed: the history scrolls inside it
            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = UiStyle.Pad(32, 32, 22, 22);
            layout.spacing = UiStyle.Px(12f);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            w.Panel = panel;

            // The name of who or what the window is about, the same as its hover label (#8, #39); outside the history, so it never scrolls.
            w.Title = UiText("Title", panel, font, FontStyle.Bold, new Color(1f, 0.85f, 0.45f));

            // Everything shown so far, earlier visits included; newest at the bottom.
            w.History = BuildHistoryView(panel, font);

            var options = new GameObject("Options", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            options.SetParent(panel, false);
            var optionsLayout = options.GetComponent<VerticalLayoutGroup>();
            optionsLayout.spacing = UiStyle.Px(6f);
            optionsLayout.childControlWidth = optionsLayout.childControlHeight = true;
            optionsLayout.childForceExpandWidth = true;
            optionsLayout.childForceExpandHeight = false;
            w.Options = options;

            // Option template: a full-width button whose label wraps and sets its height.
            RectTransform option = UiPanel("OptionTemplate", options, new Color(0.2f, 0.16f, 0.1f, 1f), raycastTarget: true);
            var optionButton = option.gameObject.AddComponent<Button>();
            optionButton.targetGraphic = option.GetComponent<Image>();
            var optionColors = optionButton.colors;
            optionColors.highlightedColor = new Color(1.4f, 1.3f, 1f);
            optionButton.colors = optionColors;
            var optionLayout = option.gameObject.AddComponent<HorizontalLayoutGroup>();
            optionLayout.padding = UiStyle.Pad(16, 16, 5, 5);
            optionLayout.childControlWidth = optionLayout.childControlHeight = true;
            optionLayout.childForceExpandWidth = true;
            optionLayout.childForceExpandHeight = false;
            UiText("Label", option, font, FontStyle.Normal, new Color(1f, 0.92f, 0.7f));
            option.gameObject.SetActive(false);
            w.OptionTemplate = optionButton;

            if (withContinue)
            {
                (Button continueButton, _) = UiButton("Continue", panel, "Continue (Space)", font);
                continueButton.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(44f);
                w.Continue = continueButton;
            }

            // Presenting (#24): a way to the journal; the whole window takes dropped entries.
            (Button journalButton, _) = UiButton("PresentFromJournal", panel, "Present something from the journal (J)", font);
            journalButton.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(38f);
            journalButton.GetComponent<Image>().color = new Color(0.16f, 0.13f, 0.09f, 1f);
            w.PresentButton = journalButton;
            return w;
        }

        /// <summary>
        /// A conversation history: a masked scroll view whose content grows with its lines, and an inactive line
        /// template (wrapping text, then a small "noted" marker button per clue the line recorded).
        /// </summary>
        private static ConversationHistoryView BuildHistoryView(Transform parent, Font font)
        {
            (ScrollRect scroll, RectTransform view, RectTransform content) =
                ScrollView("History", parent, new Color(0f, 0f, 0f, 0.25f), UiStyle.Pad(14, 14, 10, 10), 8f);
            var element = view.gameObject.AddComponent<LayoutElement>();
            element.flexibleHeight = 1f;
            element.minHeight = 80f; // it scrolls: the options below get their full height first

            var entry = new GameObject("LineTemplate", typeof(RectTransform), typeof(VerticalLayoutGroup));
            entry.transform.SetParent(content, false);
            var entryLayout = entry.GetComponent<VerticalLayoutGroup>();
            entryLayout.spacing = UiStyle.Px(2f);
            entryLayout.childControlWidth = entryLayout.childControlHeight = true;
            entryLayout.childForceExpandWidth = false;
            entryLayout.childForceExpandHeight = false;
            Text text = UiText("Text", entry.transform, font, FontStyle.Normal, new Color(0.92f, 0.9f, 0.86f));
            text.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            RectTransform marker = UiPanel("Marker", entry.transform, new Color(0.3f, 0.25f, 0.12f, 1f), raycastTarget: true);
            var markerButton = marker.gameObject.AddComponent<Button>();
            markerButton.targetGraphic = marker.GetComponent<Image>();
            var markerSize = marker.gameObject.AddComponent<LayoutElement>();
            markerSize.preferredWidth = 260f;
            markerSize.preferredHeight = UiStyle.Px(32f);
            Text markerLabel = UiText("Label", marker, font, FontStyle.Italic, new Color(1f, 0.85f, 0.45f));
            markerLabel.text = ConversationHistoryView.MarkerLabel;
            markerLabel.alignment = TextAnchor.MiddleCenter;
            var labelRect = (RectTransform)markerLabel.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            marker.gameObject.SetActive(false);
            var entryView = entry.AddComponent<ConversationEntryView>();
            SetRef(entryView, "_text", text);
            SetRef(entryView, "_marker", markerButton);
            entry.SetActive(false);

            var history = view.gameObject.AddComponent<ConversationHistoryView>();
            SetRef(history, "_scroll", scroll);
            SetRef(history, "_content", content);
            SetRef(history, "_template", entryView);
            return history;
        }

        private static (Button, Text) UiButton(string name, Transform parent, string label, Font font)
        {
            RectTransform rect = UiPanel(name, parent, new Color(0.25f, 0.2f, 0.12f, 1f), raycastTarget: true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            Text text = UiText("Label", rect, font, FontStyle.Bold, new Color(1f, 0.92f, 0.7f));
            text.text = label;
            text.alignment = TextAnchor.MiddleCenter;
            var t = (RectTransform)text.transform;
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = t.offsetMax = Vector2.zero;
            return (button, text);
        }

        /// <summary>Screen-space canvas with the hover label and the inspect/talk popup (placeholder look).</summary>
        private static InteractionUi BuildInteractionUi()
        {
            Font font = UiFont();

            var canvasGo = new GameObject("InteractionUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>()); // scales with the screen, like every UI canvas

            // Hover label: sized to its text, pivot at the bottom so it sits above the object. Never blocks clicks.
            RectTransform label = UiPanel("HoverLabel", canvasGo.transform, UiStyle.PanelColor, raycastTarget: false); // the windows' colour (#8)
            label.pivot = new Vector2(0.5f, 0f);
            label.anchorMin = label.anchorMax = Vector2.zero;
            var labelLayout = label.gameObject.AddComponent<HorizontalLayoutGroup>();
            labelLayout.padding = UiStyle.Pad(12, 12, 6, 6);
            labelLayout.childControlWidth = labelLayout.childControlHeight = true;
            labelLayout.childForceExpandWidth = labelLayout.childForceExpandHeight = false;
            FitToContent(label.gameObject, horizontal: true);
            Text labelText = UiText("Text", label, font, FontStyle.Normal, new Color(1f, 0.92f, 0.7f));
            labelText.horizontalOverflow = HorizontalWrapMode.Overflow;

            // The object window (owner, PR #33): the same window as the dialogue's, with the object's name on top.
            ConversationWindow w = BuildConversationWindow(canvasGo.transform, font, withContinue: false);
            RectTransform popup = w.Panel;
            popup.name = "Popup";
            popup.gameObject.AddComponent<PresentDropTarget>(); // its target (the PlayerInteractor) is set with the player

            var ui = canvasGo.AddComponent<InteractionUi>();
            SetRef(ui, "_hoverLabel", label);
            SetRef(ui, "_hoverText", labelText);
            SetRef(ui, "_popup", popup.gameObject);
            SetRef(ui, "_popupTitle", w.Title);
            SetRef(ui, "_history", w.History);
            SetRef(ui, "_actionParent", w.Options);
            SetRef(ui, "_actionTemplate", w.OptionTemplate);
            SetRef(ui, "_journalButton", w.PresentButton);
            label.gameObject.SetActive(false);
            popup.gameObject.SetActive(false);
            return ui;
        }

        private static RectTransform UiPanel(string name, Transform parent, Color color, bool raycastTarget)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycastTarget;
            return (RectTransform)go.transform;
        }

        /// <summary>The UI font (owner, PR #34): Noto Sans with its real bold and italic faces, never Unity's built-in font.</summary>
        private static Font UiFont() =>
            AssetDatabase.LoadAssetAtPath<Font>(UiStyle.FontAssetPath)
            ?? throw new InvalidOperationException($"The UI font is missing: {UiStyle.FontAssetPath}");

        private static Text UiText(string name, Transform parent, Font font, FontStyle style, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = UiStyle.FontSize; // one size for every UI text (owner, PR #33)
            text.fontStyle = style;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void FitToContent(GameObject go, bool horizontal)
        {
            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = horizontal ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        // ---------- NavMesh ----------

        private static void BakeNavMesh(NavMeshSurface surface)
        {
            surface.BuildNavMesh();
            if (surface.navMeshData == null) throw new InvalidOperationException("NavMesh bake produced no data.");

            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath) != null) AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
            EditorUtility.SetDirty(surface);
        }

        // ---------- Assets ----------

        private static MovementSettings GetOrCreateMovementSettings()
        {
            var existing = AssetDatabase.LoadAssetAtPath<MovementSettings>(MovementSettingsPath);
            if (existing != null) return existing; // keep designer-tuned values
            var created = ScriptableObject.CreateInstance<MovementSettings>();
            AssetDatabase.CreateAsset(created, MovementSettingsPath);
            return created;
        }

        private static PlayerSkillsDefinition GetOrCreatePlayerSkills()
        {
            var existing = AssetDatabase.LoadAssetAtPath<PlayerSkillsDefinition>(PlayerSkillsPath);
            if (existing != null) return existing; // keep designer-tuned values
            var created = ScriptableObject.CreateInstance<PlayerSkillsDefinition>(); // Arcane Sense trained, Medicine not
            AssetDatabase.CreateAsset(created, PlayerSkillsPath);
            return created;
        }

        private static InteractionSettings GetOrCreateInteractionSettings()
        {
            var existing = AssetDatabase.LoadAssetAtPath<InteractionSettings>(InteractionSettingsPath);
            if (existing != null) return existing; // keep designer-tuned values
            var created = ScriptableObject.CreateInstance<InteractionSettings>();
            created.TalkPlaceholderFormat = "{0} has nothing to say yet.";
            created.HoverCursor = GetOrCreateHoverCursor();
            created.HoverCursorHotspot = new Vector2(16f, 16f);
            AssetDatabase.CreateAsset(created, InteractionSettingsPath);
            return created;
        }

        /// <summary>Placeholder 32×32 hover cursor: a gold ring with a dot, dark outline. Replace the PNG freely.</summary>
        private static Texture2D GetOrCreateHoverCursor()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(HoverCursorPath);
            if (existing != null) return existing;

            const int size = 32;
            var gold = new Color(1f, 0.85f, 0.3f, 1f);
            var dark = new Color(0.1f, 0.08f, 0.05f, 1f);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var centre = new Vector2(size / 2f, size / 2f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), centre);
                Color c = Color.clear;
                if (d >= 9f && d <= 13.5f) c = d >= 10f && d <= 12.5f ? gold : dark;
                else if (d <= 3f) c = d <= 2f ? gold : dark;
                tex.SetPixel(x, y, c);
            }

            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", HoverCursorPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(HoverCursorPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(HoverCursorPath);
            importer.textureType = TextureImporterType.Cursor;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(HoverCursorPath);
        }

        private sealed class Materials
        {
            // Everything else is KayKit art; these have no kit equivalent.
            public readonly Material Grass = Get("Grass", new Color(0.36f, 0.52f, 0.30f));
            public readonly Material Roof = Get("Roof", new Color(0.55f, 0.25f, 0.20f));
            public readonly Material Marker = Get("Marker", new Color(1.00f, 0.85f, 0.20f));
            public readonly Material Chalk = Get("Chalk", new Color(0.90f, 0.90f, 0.86f));
            public readonly Material ClockHand = Get("ClockHand", new Color(0.12f, 0.10f, 0.08f));

            private static Material Get(string name, Color color)
            {
                string path = $"{MaterialsFolder}/M_{name}.mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing != null) return existing;

                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                                ?? throw new InvalidOperationException("URP Lit shader not found.");
                var mat = new Material(shader) { name = $"M_{name}" };
                mat.SetColor("_BaseColor", color);
                AssetDatabase.CreateAsset(mat, path);
                return mat;
            }
        }

        // ---------- Helpers ----------

        private static void SetRef(Object component, string property, Object value)
        {
            if (value == null) // also catches destroyed ("fake null") Unity objects
                throw new InvalidOperationException($"Refusing to assign a missing object to {component.GetType().Name}.{property}.");
            var so = new SerializedObject(component);
            SerializedProperty p = so.FindProperty(property)
                                   ?? throw new InvalidOperationException($"{component.GetType().Name} has no '{property}'.");
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
