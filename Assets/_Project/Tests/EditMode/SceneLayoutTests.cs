using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Editor;
using RpgGame.Interaction;
using RpgGame.Investigation;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools.Utils;
using Object = UnityEngine.Object;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The saved FirstCase scene holds the layout, placed by hand (decision: scene-owns-layout, #52). A rebuild replaces
    /// only the builder's generated roots, never a moved or added object, and never discards unsaved work. What the scene
    /// holds and the case data must agree: the clock face shows the stopped clock's time, and the baked NavMesh is the
    /// one the layout gives. (Item models against action ids, the traces' objects and the diagram position are checked in
    /// the scene by the PlayMode tests FirstCaseVisibleTracesTests and FirstCaseObjectPlacementTests.)
    /// </summary>
    public class SceneLayoutTests
    {
        private const string TempFolder = "Assets/_SceneLayoutTest";
        private const string TempScene = TempFolder + "/FirstCase.unity";
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.DeleteAsset(TempFolder);
        }

        [Test]
        public void Rebuild_KeepsHandMovedAndHandAddedObjects_AndReplacesOnlyTheGeneratedRoots()
        {
            Scene scene = OpenCopy();
            Transform table = Find("Study_SideTable");
            Vector3 moved = table.position + new Vector3(0.3f, 0f, 0.2f);
            table.position = moved;
            new GameObject("HandAddedRoot");
            new GameObject("HandAddedProp").transform.SetParent(Find("Level"), false);
            var hover = Object.FindAnyObjectByType<InteractionHover>();
            var hoverSo = new SerializedObject(hover);
            hoverSo.FindProperty("_maxRayDistance").floatValue = 123f; // a value set by hand on a Player component
            hoverSo.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(EditorSceneManager.SaveScene(scene), Is.True);
            Dictionary<string, string> layout = Layout(scene);
            List<string> layoutRoots = RootNames(scene).Where(n => !FirstCaseSceneBuilder.GeneratedRoots.Contains(n)).ToList();

            FirstCaseSceneBuilder.UpdateScene(TempScene);
            scene = EditorSceneManager.OpenScene(TempScene, OpenSceneMode.Single);

            Assert.That(Find("Study_SideTable").position, Is.EqualTo(moved).Using(Vector3EqualityComparer.Instance), "The hand-moved table went back");
            Assert.That(Find("HandAddedProp").parent, Is.SameAs(Find("Level")), "A hand-added object under the layout was removed");
            Assert.That(Object.FindAnyObjectByType<InteractionHover>().GetComponent<PlayerInteractor>(), Is.Not.Null);
            Assert.That(new SerializedObject(Object.FindAnyObjectByType<InteractionHover>()).FindProperty("_maxRayDistance").floatValue,
                Is.EqualTo(123f), "A value set by hand on the Player's InteractionHover was reset: its component was replaced");
            var changed = Layout(scene).Where(kv => !layout.TryGetValue(kv.Key, out string was) || was != kv.Value).Select(kv => kv.Key)
                .Concat(layout.Keys.Except(Layout(scene).Keys)).Distinct().ToList();
            Assert.That(changed, Is.Empty, "The rebuild changed the layout:\n" + string.Join("\n", changed.Take(20)));
            Assert.That(RootNames(scene), Is.EqualTo(layoutRoots.Concat(FirstCaseSceneBuilder.GeneratedRoots).ToList()),
                "The scene's roots after a rebuild: the layout's as they were (the hand-added one too), then each generated root once");
        }

        [Test]
        public void Rebuild_WithUnsavedChanges_StopsAndKeepsThem()
        {
            Scene scene = OpenCopy();
            Transform table = Find("Study_SideTable");
            Vector3 moved = table.position + Vector3.right;
            table.position = moved;
            EditorSceneManager.MarkSceneDirty(scene);

            var e = Assert.Throws<InvalidOperationException>(() => FirstCaseSceneBuilder.UpdateScene(TempScene));
            Assert.That(e.Message, Does.Contain("unsaved changes"));
            Assert.That(scene.isDirty, Is.True);
            Assert.That(Find("Study_SideTable").position, Is.EqualTo(moved).Using(Vector3EqualityComparer.Instance), "The unsaved move was discarded");
        }

        [Test]
        public void Rebuild_WithoutTheSavedScene_StopsSayingToRestoreIt()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var e = Assert.Throws<InvalidOperationException>(() => FirstCaseSceneBuilder.UpdateScene(TempFolder + "/Missing.unity"));
            Assert.That(e.Message, Does.Contain("restore it from git"));
        }

        [Test]
        public void TheClockFace_ShowsTheStoppedClocksTime()
        {
            EditorSceneManager.OpenScene(FirstCaseSceneBuilder.ScenePath, OpenSceneMode.Single);
            ClueDefinition clue = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath).FindClue(FirstCaseSceneBuilder.StoppedClockClue);
            Transform clock = FirstCaseSceneBuilder.ClockOf(clue);
            Assert.That(clock, Is.Not.Null, $"Nothing in the scene grants '{clue.Id}'");
            (float hour, float minute) = FirstCaseSceneBuilder.HandAngles(clue);
            AssertHand(clock, FirstCaseSceneBuilder.HourHand, hour);
            AssertHand(clock, FirstCaseSceneBuilder.MinuteHand, minute);
        }

        /// <summary>
        /// Baked again from the scene as it is, the NavMesh comes out as the saved one. Fails after a hand edit that moves
        /// something solid until the builder has rebaked it.
        /// </summary>
        [Test]
        public void TheSavedNavMesh_IsTheOneTheLayoutBakes()
        {
            EditorSceneManager.OpenScene(FirstCaseSceneBuilder.ScenePath, OpenSceneMode.Single);
            var surface = Object.FindAnyObjectByType<NavMeshSurface>();
            Assert.That(surface.navMeshData, Is.Not.Null, "The scene has no baked NavMesh");
            Vector3[] saved = NavMesh.CalculateTriangulation().vertices;

            surface.BuildNavMesh(); // in memory only; the scene is thrown away in TearDown
            Vector3[] fresh = NavMesh.CalculateTriangulation().vertices;

            List<Vector3> missing = Unmatched(fresh, saved), extra = Unmatched(saved, fresh);
            Assert.That(missing.Count + extra.Count, Is.Zero,
                $"The saved NavMesh is out of date with the layout: run RpgGame > Rebuild FirstCase Scene. {missing.Count} vertices " +
                $"of a fresh bake aren't in the saved one (first: {string.Join(", ", missing.Take(3))}), {extra.Count} saved ones aren't in the fresh bake.");
        }

        // ---------- helpers ----------

        private static Scene OpenCopy()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.CreateFolder("Assets", TempFolder.Substring("Assets/".Length));
            Assert.That(AssetDatabase.CopyAsset(FirstCaseSceneBuilder.ScenePath, TempScene), Is.True);
            return EditorSceneManager.OpenScene(TempScene, OpenSceneMode.Single);
        }

        private static Transform Find(string name)
        {
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name) return t;
            Assert.Fail($"No '{name}' in the scene");
            return null;
        }

        private static List<string> RootNames(Scene scene) => scene.GetRootGameObjects().Select(g => g.name).ToList();

        /// <summary>Every object outside the generated roots, by path, with where it is and whether it's on.</summary>
        private static Dictionary<string, string> Layout(Scene scene)
        {
            var result = new Dictionary<string, string>();
            void Walk(Transform t, string path)
            {
                result[path] = $"{t.localPosition:F4} {t.localEulerAngles:F3} {t.localScale:F4} {t.gameObject.activeSelf}";
                for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), $"{path}/{t.GetChild(i).name}[{i}]");
            }
            foreach (GameObject root in scene.GetRootGameObjects()) // roots by name: generated ones are re-added after them
                if (!FirstCaseSceneBuilder.GeneratedRoots.Contains(root.name))
                    Walk(root.transform, root.name);
            return result;
        }

        private static void AssertHand(Transform clock, string name, float degreesClockwise)
        {
            Transform hand = clock.Find(name);
            Assert.That(hand, Is.Not.Null, $"{clock.name} has no {name}");
            float off = Mathf.Abs(Mathf.DeltaAngle(hand.localEulerAngles.z, -degreesClockwise));
            Assert.That(off, Is.LessThan(0.5f),
                $"{clock.name}'s {name} doesn't show the '{FirstCaseSceneBuilder.StoppedClockClue}' clue's time: run RpgGame > Rebuild FirstCase Scene.");
        }

        /// <summary>The points in <paramref name="a"/> with none in <paramref name="b"/> within 5 cm.</summary>
        private static List<Vector3> Unmatched(Vector3[] a, Vector3[] b) =>
            a.Where(p => !b.Any(q => (p - q).sqrMagnitude < 0.05f * 0.05f)).ToList();
    }
}
