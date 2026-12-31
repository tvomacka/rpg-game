using System;
using System.Collections.Generic;
using System.IO;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Movement;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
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
        private const string MaterialsFolder = "Assets/_Project/Art/Placeholder";
        private const string InputActionsPath = "Assets/_Project/Input/GameControls.inputactions";
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string ChalkCircleMeshPath = MaterialsFolder + "/ChalkCircle.asset";

        /// <summary>The chalk circle mesh's outer radius; the circle's collider in the scene is this size too.</summary>
        private const float ChalkCircleRadius = 0.5f;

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
