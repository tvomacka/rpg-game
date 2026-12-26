using System;
using System.Collections.Generic;
using System.IO;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Movement;
using RpgGame.Playtest;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yarn.Unity;
using Object = UnityEngine.Object;

namespace RpgGame.Editor
{
    /// <summary>
    /// Updates the generated parts of the saved FirstCase scene (decision: scene-owns-layout, #52). The scene itself holds
    /// the layout, placed by hand in Unity's scene editor: the house, the yard and fence, the objects and their art, the
    /// people, interaction points, the player's start and the camera. A rebuild never touches those. It replaces the
    /// <see cref="GeneratedRoots"/> (each screen's UI, the debug panel, the case and dialogue runners, the playtest
    /// recorder), connects the Player to them, redraws the clock face from the case data, rebakes the NavMesh and
    /// regenerates the art assets in Art/Placeholder (FirstCaseSceneBuilder.Art.cs). How to edit the layout: Docs/LevelDesign.md.
    /// Batch mode: Unity.exe -batchmode -projectPath . -executeMethod RpgGame.Editor.FirstCaseSceneBuilder.BuildFromCommandLine
    /// </summary>
    public static partial class FirstCaseSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/FirstCase.unity";
        private const string NavMeshFile = "NavMesh-Level.asset";
        private const string MaterialsFolder = "Assets/_Project/Art/Placeholder";
        private const string InputActionsPath = "Assets/_Project/Input/GameControls.inputactions";
        private const string InteractionSettingsPath = "Assets/_Project/Data/Interaction.asset";
        private const string HoverCursorPath = MaterialsFolder + "/T_CursorInteract.png";
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string PlayerSkillsPath = "Assets/_Project/Data/PlayerSkills.asset";
        private const string ChalkCircleMeshPath = MaterialsFolder + "/ChalkCircle.asset";
        public const string YarnProjectPath = "Assets/_Project/Dialogue/FirstCase.yarnproject";

        /// <summary>The chalk circle mesh's outer radius; the circle's collider in the scene is this size too.</summary>
        private const float ChalkCircleRadius = 0.5f;
        /// <summary>The fact on the stopped-clock clue that the clock face shows ("9:40"); the clue texts insert the same value.</summary>
        private const string StoppedAtFact = "stopped_at";

        private const string PropPrefabs = PlaceholderArtBuilder.PropFolder;

        /// <summary>
        /// The scene's roots this builder makes and replaces on every rebuild, in the order it makes them. Every other root,
        /// and everything under it, is the scene's own (the layout, placed by hand) and is never touched (#52).
        /// </summary>
        public static readonly string[] GeneratedRoots =
        {
            "EventSystem", "InteractionUI", "Case", "DialogueUI", "Dialogue", "JournalUI", "QuitGameUI", "CreditsUI",
            "CloseCaseUI", "PlaytestConsentUI", "PlaytestRecorder",
        };

        [MenuItem("RpgGame/Rebuild FirstCase Scene")]
        public static void Rebuild()
        {
            if (!SaveUnsavedScenesOrCancel()) return;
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
            GenerateArt();
            UpdateScene(ScenePath);
        }

        /// <summary>
        /// Opens the saved scene at <paramref name="scenePath"/>, replaces only its <see cref="GeneratedRoots"/>, connects
        /// the Player's components to them, redraws the clock face from the case data and rebakes the NavMesh, then saves.
        /// Never discards unsaved changes: with an open scene modified, it stops (#52).
        /// </summary>
        public static void UpdateScene(string scenePath)
        {
            foreach (Scene open in OpenScenes())
                if (open.isDirty)
                    throw new InvalidOperationException(
                        $"'{(open.path.Length > 0 ? open.path : open.name)}' has unsaved changes. Save or discard them, then rebuild.");
            if (!File.Exists(scenePath))
                throw new InvalidOperationException(
                    $"{scenePath} is missing. The scene holds the layout and is edited by hand: restore it from git (#52).");

            // Open the scene FIRST: opening one unloads unused assets, which would kill any asset loaded before it.
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
                if (Array.IndexOf(GeneratedRoots, root.name) >= 0)
                    Object.DestroyImmediate(root);

            // Its baked NavMesh lives in a folder named after the scene, beside it.
            string dataFolder = $"{Path.GetDirectoryName(scenePath).Replace('\\', '/')}/{Path.GetFileNameWithoutExtension(scenePath)}";
            EnsureFolder(dataFolder);
            var mats = new Materials();
            InteractionSettings interaction = GetOrCreateInteractionSettings();
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath)
                          ?? throw new InvalidOperationException($"Missing input actions at {InputActionsPath}");
            var caseDef = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath)
                          ?? throw new InvalidOperationException($"Missing case data at {CasePath}");

            // The layout's own objects the generated ones connect to.
            GameObject player = Object.FindAnyObjectByType<PlayerMover>()?.gameObject
                                ?? throw new InvalidOperationException($"{scenePath} has no Player (PlayerMover).");
            ClickMarker marker = Object.FindAnyObjectByType<ClickMarker>()
                                 ?? throw new InvalidOperationException($"{scenePath} has no ClickMarker.");
            Camera main = Camera.main ?? throw new InvalidOperationException($"{scenePath} has no Main Camera.");
            NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>()
                                     ?? throw new InvalidOperationException($"{scenePath} has no NavMeshSurface (on Level).");

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            InteractionUi ui = BuildInteractionUi();
            CaseRunner runner = BuildCase(caseDef);
            CaseDialogue dialogue = BuildDialogue(runner);
            ConnectPlayer(player, actions, interaction, ui, marker, main, runner, dialogue);
            BuildJournalUi(actions, runner, dialogue);
            BuildPlaytestRecorder(runner, dialogue, player.GetComponent<PlayerInteractor>());
            RedrawClockFace(caseDef, mats);

            BakeNavMesh(surface, $"{dataFolder}/{NavMeshFile}");

            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new InvalidOperationException($"Failed to save {scenePath}");
            AssetDatabase.SaveAssets();
        }

        private static IEnumerable<Scene> OpenScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) yield return SceneManager.GetSceneAt(i);
        }

        /// <summary>
        /// In the editor, an open scene with unsaved changes is saved or the rebuild is cancelled; nothing is discarded.
        /// (Batch mode never asks: <see cref="UpdateScene"/> stops instead.)
        /// </summary>
        private static bool SaveUnsavedScenesOrCancel()
        {
            if (Application.isBatchMode) return true;
            var dirty = new List<Scene>();
            foreach (Scene s in OpenScenes())
                if (s.isDirty) dirty.Add(s);
            if (dirty.Count == 0) return true;
            if (!EditorUtility.DisplayDialog("Rebuild FirstCase Scene",
                    "An open scene has unsaved changes. Save them before rebuilding?", "Save and rebuild", "Cancel"))
                return false;
            return EditorSceneManager.SaveScenes(dirty.ToArray());
        }

        // ---------- Clock face ----------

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
            (float hourAngle, float minuteAngle) = HandAngles(time);
            ClockPiece(HourHand, clock, centre, hourAngle, radius * 0.27f, radius * 0.54f, 0.04f, mats.ClockHand);
            ClockPiece(MinuteHand, clock, centre, minuteAngle, radius * 0.37f, radius * 0.74f, 0.025f, mats.ClockHand);
        }

        public const string HourHand = "HourHand", MinuteHand = "MinuteHand";
        /// <summary>The clue whose stop time the clock face shows; the face is drawn on the object that grants it.</summary>
        public const string StoppedClockClue = "stopped_clock";
        private const string ClockModel = "Prop_WallClock";

        /// <summary>Degrees clockwise from 12 for the hour and minute hands at the clue's stop time.</summary>
        public static (float Hour, float Minute) HandAngles(ClueDefinition stoppedClock) => HandAngles(StoppedAt(stoppedClock));

        private static (float Hour, float Minute) HandAngles((int Hour, int Minute) time) =>
            ((time.Hour % 12 + time.Minute / 60f) * 30f, time.Minute * 6f);

        /// <summary>
        /// The clock face is derived from the case data, so it is generated even though the clock itself is the scene's:
        /// the marks and hands on the object that grants the stopped-clock clue are replaced, wherever it hangs.
        /// </summary>
        private static void RedrawClockFace(CaseDefinition caseDef, Materials mats)
        {
            ClueDefinition clue = caseDef.FindClue(StoppedClockClue)
                                  ?? throw new InvalidOperationException($"{CasePath} has no clue '{StoppedClockClue}'.");
            Transform clock = ClockOf(clue)
                              ?? throw new InvalidOperationException($"No object in the scene grants '{StoppedClockClue}'.");
            Transform model = clock.Find(ClockModel)
                              ?? throw new InvalidOperationException($"{clock.name} has no {ClockModel} model to draw the face on.");
            for (int i = clock.childCount - 1; i >= 0; i--)
            {
                Transform piece = clock.GetChild(i);
                if (piece.name.StartsWith("Mark_") || piece.name == HourHand || piece.name == MinuteHand)
                    Object.DestroyImmediate(piece.gameObject);
            }
            BuildClockFace(clock, PlaceholderArtBuilder.RendererBounds(model.gameObject), mats, StoppedAt(clue));
        }

        /// <summary>The object in the open scene whose definition grants <paramref name="clue"/>.</summary>
        public static Transform ClockOf(ClueDefinition clue)
        {
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (it.Definition != null && it.Definition.Clues != null && Array.IndexOf(it.Definition.Clues, clue) >= 0)
                    return it.transform;
            return null;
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


        // ---------- Interaction: player components and UI ----------

        /// <summary>
        /// The Player is the scene's own; its interaction components are kept (values set on them by hand stay) and only
        /// their references to the rebuilt objects are set again. A component missing from the Player is added.
        /// </summary>
        private static void ConnectPlayer(GameObject player, InputActionAsset actions, InteractionSettings settings,
                                          InteractionUi ui, ClickMarker marker, Camera cam, CaseRunner runner,
                                          CaseDialogue dialogue)
        {
            var interactor = Ensure<PlayerInteractor>(player);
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

            var hover = Ensure<InteractionHover>(player);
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
            (Button arcane, Text arcaneLabel) = UiButton(nameof(Skill.ArcaneSense), skills, SkillNames.Of(Skill.ArcaneSense), font);
            (Button medicine, Text medicineLabel) = UiButton(nameof(Skill.Medicine), skills, SkillNames.Of(Skill.Medicine), font);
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

        private static void BakeNavMesh(NavMeshSurface surface, string path)
        {
            surface.BuildNavMesh();
            if (surface.navMeshData == null) throw new InvalidOperationException("NavMesh bake produced no data.");

            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            EditorUtility.SetDirty(surface);
        }

        // ---------- Assets ----------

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

        private static T Ensure<T>(GameObject go) where T : Component
        {
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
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
