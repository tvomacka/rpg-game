using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.TestTools;
using static RpgGame.Tests.PlayMode.FirstCaseClueTests;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// Where the FirstCase scene's objects are and how they are reached (split from <see cref="FirstCaseClueTests"/> in #49):
    /// nothing is used through a wall except the front windowsill through its window (owner, PR #20), the bottle is part
    /// of the desk (owner, PR #33), every clue can be found on something in the scene, and the drained objects are nearer
    /// the circle than the front sill (decision: back-and-front-sills, PR #34).
    /// </summary>
    public class FirstCaseObjectPlacementTests
    {
        private PlayerInteractor _interactor;
        private InteractionUi _ui;
        private CaseRunner _case;
        private JournalUi _journal;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return FirstCaseMovementTests.LoadScene();
            _interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            _ui = Object.FindAnyObjectByType<InteractionUi>(FindObjectsInactive.Include);
            _case = Object.FindAnyObjectByType<CaseRunner>();
            _journal = Object.FindAnyObjectByType<JournalUi>(FindObjectsInactive.Include);
            Assert.That(_case, Is.Not.Null, "Scene has no CaseRunner");
            Assert.That(_case.Definition, Is.Not.Null, "CaseRunner has no case");
            Assert.That(_journal, Is.Not.Null, "Scene has no JournalUi");
        }

        /// <summary>
        /// The heart drops are a model on the desk, not an object of their own (owner, PR #33): clicking the bottle is
        /// clicking the desk, whose window reaches it.
        /// </summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator TheBottle_IsPartOfTheDesk()
        {
            yield return null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Assert.That(it.name, Is.Not.EqualTo("Study_HeartDrops"), "The bottle is still an object of its own");
            Transform bottle = FindTransform("HeartDrops");
            Bounds b = bottle.GetComponentInChildren<Renderer>().bounds;
            Ray ray = Camera.main.ScreenPointToRay(Camera.main.WorldToScreenPoint(b.center));
            Assert.That(Physics.Raycast(ray, out RaycastHit hit, 200f), Is.True);
            Assert.That(hit.collider.GetComponentInParent<Interactable>(), Is.SameAs(Find("Study_Desk")), $"A click on the bottle hits {hit.collider.name}");
        }

        /// <summary>
        /// Owner (PR #20): the front windowsill can be looked at from the yard, through the window. Clicked from the yard, the
        /// player uses the explicit outside point, never enters, and sees the same healthy herbs, which on their own
        /// still make no journal entry.
        /// </summary>
        [UnityTest, Timeout(40000)]
        public IEnumerator ClickingTheFrontSillFromTheYard_InspectsItThroughTheWindow_WithoutEntering()
        {
            var input = Object.FindAnyObjectByType<RpgGame.Movement.ClickToMoveInput>();
            var mover = Object.FindAnyObjectByType<RpgGame.Movement.PlayerMover>();
            Interactable sill = Find("Study_FrontSill");
            Transform outside = OutsidePoint(sill);
            ClueDefinition healthy = _case.Definition.FindClue("healthy_herbs");
            Assert.That(RoomOf(mover.transform.position), Is.EqualTo(Room.Yard), "The player should start in the yard");

            Vector3 screen = Camera.main.WorldToScreenPoint(sill.GetComponentInChildren<Collider>().bounds.center);
            Assert.That(input.HandleClick(screen).Rejection, Is.EqualTo(RpgGame.Movement.ClickRejection.HandledByInteractable),
                "The click didn't reach the front windowsill");
            Assert.That(FirstCaseMovementTests.FlatDistance(_interactor.PendingDestination, outside.position), Is.LessThan(0.5f),
                "From the yard the player should use the point under the window");

            float deadline = Time.time + 25f;
            while (!_ui.IsPopupOpen && Time.time < deadline)
            {
                Assert.That(RoomOf(mover.transform.position), Is.EqualTo(Room.Yard), "Went into the house");
                yield return null;
            }

            Assert.That(_ui.IsPopupOpen, Is.True, "The front windowsill was never inspected");
            Assert.That(RoomOf(mover.transform.position), Is.EqualTo(Room.Yard));
            Assert.That(FirstCaseMovementTests.FlatDistance(mover.transform.position, outside.position), Is.LessThan(0.6f));
            Assert.That(_interactor.ChooseAction(ObjectActions.LookLabel), Is.True, "#30: Look, from the action menu");
            Assert.That(_ui.PopupBody, Is.EqualTo(sill.Definition.InspectText));
            Assert.That(_case.State.HasClue(healthy), Is.False, "Healthy plants alone shouldn't make a journal entry");
            _journal.Open();
            Assert.That(_journal.Entries, Is.Empty);
        }

        /// <summary>From inside the study the inside point is the shorter walk, so that one is used.</summary>
        [UnityTest, Timeout(40000)]
        public IEnumerator InspectingTheFrontSillFromTheStudy_UsesTheInsidePoint()
        {
            var mover = Object.FindAnyObjectByType<RpgGame.Movement.PlayerMover>();
            Interactable sill = Find("Study_FrontSill");
            Assert.That(mover.Agent.Warp(FirstCaseMovementTests.StudyPoint), Is.True);
            yield return null;

            Assert.That(_interactor.Interact(sill), Is.True);
            Assert.That(FirstCaseMovementTests.FlatDistance(_interactor.PendingDestination, sill.InteractionPoint.position), Is.LessThan(0.5f),
                "From the study the player should use the inside point");
            float deadline = Time.time + 15f;
            while (!_ui.IsPopupOpen && Time.time < deadline)
            {
                Assert.That(RoomOf(mover.transform.position), Is.EqualTo(Room.Study), "Left the study");
                yield return null;
            }

            Assert.That(_ui.IsPopupOpen, Is.True);
            Assert.That(RoomOf(mover.transform.position), Is.EqualTo(Room.Study));
        }

        /// <summary>
        /// Nothing is used through a wall: every explicit point is on the NavMesh where it was placed, and in the object's
        /// own room. The only exception is the front windowsill's point under its window, which the owner asked for.
        /// </summary>
        [Test]
        public void EveryInteractionPoint_ResolvesToItself_InAnAllowedRoom()
        {
            var resolver = new InteractionPointResolver(new RpgGame.Movement.UnityNavMeshSampler(), 0.5f, 2.5f);
            Vector3 start = Object.FindAnyObjectByType<RpgGame.Movement.PlayerMover>().transform.position;
            var throughAWindow = new Dictionary<string, Room> { ["Study_FrontSill"] = Room.Yard };
            var seenExceptions = new HashSet<string>();

            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Assert.That(it.InteractionPoint, Is.Not.Null, $"{it.name} has no main interaction point");
                Assert.That(RoomOf(it.InteractionPoint.position), Is.EqualTo(ExpectedRoom(it.name)),
                    $"{it.name}'s main point isn't in its own room");
                foreach (Transform point in it.InteractionPoints)
                {
                    Assert.That(resolver.TryResolve(point.position, it.transform.position, out Vector3 dest), Is.True,
                        $"{it.name}/{point.name} is off the NavMesh");
                    Assert.That(FirstCaseMovementTests.FlatDistance(dest, point.position), Is.LessThan(0.5f),
                        $"{it.name}/{point.name} resolves away from where it was placed");

                    Room room = RoomOf(dest);
                    if (room != ExpectedRoom(it.name))
                    {
                        Assert.That(throughAWindow.TryGetValue(it.name, out Room allowed) && allowed == room, Is.True,
                            $"{it.name}/{point.name} is used from the {room}, through a wall");
                        seenExceptions.Add(it.name);
                    }

                    var path = new UnityEngine.AI.NavMeshPath();
                    UnityEngine.AI.NavMesh.CalculatePath(start, dest, UnityEngine.AI.NavMesh.AllAreas, path);
                    Assert.That(path.status, Is.EqualTo(UnityEngine.AI.NavMeshPathStatus.PathComplete), $"Can't walk to {it.name}/{point.name}");
                }
            }

            Assert.That(seenExceptions, Is.EquivalentTo(throughAWindow.Keys), "The front windowsill should have its window point");
        }

        [Test]
        public void EveryCaseClue_CanBeFoundOnSomethingInTheScene()
        {
            var granted = new HashSet<string>();
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (it.Definition == null) continue;
                if (it.Definition.Clues != null)
                    foreach (ClueDefinition c in it.Definition.Clues)
                        if (c != null) granted.Add(c.Id);
                foreach (ObjectAction a in it.Definition.Actions) // #30: Lift the rug, [Medicine] on the drops
                    if (a?.Clues != null)
                        foreach (ClueDefinition c in a.Clues)
                            if (c != null) granted.Add(c.Id);
            }

            // What people say and show is granted by their dialogue (M4).
            foreach (string yarn in System.IO.Directory.GetFiles(Application.dataPath + "/_Project/Dialogue", "*.yarn"))
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                         System.IO.File.ReadAllText(yarn), @"<<\s*add_clue\s+""([^""]+)"""))
                granted.Add(m.Groups[1].Value);

            foreach (ClueDefinition clue in _case.Definition.Clues)
                Assert.That(granted, Does.Contain(clue.Id), $"Nothing in the scene or its dialogue grants '{clue.Id}'");
        }

        [Test]
        public void EveryTracesAffectedObject_IsInTheScene()
        {
            var names = new HashSet<string>();
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                names.Add(t.name);

            foreach (ClueDefinition clue in _case.Definition.Clues)
            {
                if (!clue.IsMagical) continue;
                foreach (string o in clue.Trace.AffectedObjects)
                    Assert.That(names, Does.Contain(o), $"'{clue.Id}' affects '{o}', which isn't in the scene");
            }
        }

        /// <summary>The draw is centred on the circle: what it affected is nearer than the untouched front windowsill.</summary>
        [Test]
        public void TheAffectedObjects_AreCloserToTheCircleThanTheFrontSill()
        {
            Vector3 centre = _case.Definition.FindClue("withered_herbs").Trace.DiagramPosition;
            float frontSill = FirstCaseMovementTests.FlatDistance(Find("Study_FrontSill").transform.position, centre);
            float backSill = FirstCaseMovementTests.FlatDistance(Find("Study_BackSill").transform.position, centre);
            // The circle's place is in the scene (decision: scene-owns-layout, #52); each clue of its draw repeats it.
            Vector3 circle = Find("Study_ChalkCircle", includeInactive: true).transform.position;
            foreach (string id in new[] { "chalk_circle", "circle_two_layers", "withered_herbs", "tarnished_inkstand", "stopped_clock" })
                Assert.That(FirstCaseMovementTests.FlatDistance(circle, _case.Definition.FindClue(id).Trace.DiagramPosition),
                    Is.LessThan(0.05f), $"'{id}''s diagram position isn't the chalk circle in the scene");
            // Owner (PR #34): the drained back sill plainly within the draw, the untouched front sill plainly outside it.
            Assert.That(frontSill, Is.GreaterThanOrEqualTo(2f * backSill), $"Front sill {frontSill:0.00} m, back sill {backSill:0.00} m from the circle");
            foreach (string id in new[] { "withered_herbs", "tarnished_inkstand", "stopped_clock" })
            foreach (string o in _case.Definition.FindClue(id).Trace.AffectedObjects)
            {
                GameObject go = GameObject.Find(o) ?? FindTransform(o).gameObject;
                Assert.That(FirstCaseMovementTests.FlatDistance(go.transform.position, centre), Is.LessThan(frontSill),
                    $"'{o}' is affected but further from the circle than the untouched front windowsill");
            }
        }

        // ---------- helpers ----------

        private static Transform OutsidePoint(Interactable it)
        {
            foreach (Transform p in it.InteractionPoints)
                if (p != it.InteractionPoint) return p;
            Assert.Fail($"{it.name} has no second interaction point");
            return null;
        }

        private enum Room { Study, Kitchen, Yard }

        /// <summary>The house is x ∈ [−5, 5], z ∈ [−3, 3]; the partition at x = 0 splits study (west) from kitchen.</summary>
        private static Room RoomOf(Vector3 p)
        {
            if (p.z <= -3f || p.z >= 3f || p.x <= -5f || p.x >= 5f) return Room.Yard;
            return p.x < 0f ? Room.Study : Room.Kitchen;
        }

        private static Room ExpectedRoom(string interactable) =>
            interactable.StartsWith("Study_") ? Room.Study
            : interactable.StartsWith("Kitchen_") || interactable == "NPC_Mira" ? Room.Kitchen
            : Room.Yard;
    }
}
