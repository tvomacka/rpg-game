using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>Clues and the journal in the real FirstCase scene (M3).</summary>
    public class FirstCaseClueTests
    {
        private PlayerInteractor _interactor;
        private InteractionUi _ui;
        private CaseRunner _case;
        private JournalUi _journal;
        private DebugSkillToggle _debugSkills;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return FirstCaseMovementTests.LoadScene();
            _interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            _ui = Object.FindAnyObjectByType<InteractionUi>(FindObjectsInactive.Include);
            _case = Object.FindAnyObjectByType<CaseRunner>();
            _journal = Object.FindAnyObjectByType<JournalUi>(FindObjectsInactive.Include);
            _debugSkills = Object.FindAnyObjectByType<DebugSkillToggle>(FindObjectsInactive.Include);
            Assert.That(_case, Is.Not.Null, "Scene has no CaseRunner");
            Assert.That(_case.Definition, Is.Not.Null, "CaseRunner has no case");
            Assert.That(_journal, Is.Not.Null, "Scene has no JournalUi");
            Assert.That(_debugSkills, Is.Not.Null, "Scene has no DebugSkillToggle");
            Assert.That(_case.State.FoundClues, Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator InspectingTheClock_AddsItsClueToTheJournal()
        {
            yield return Inspect("Study_Clock");

            Assert.That(_case.State.HasClue("stopped_clock"), Is.True, "Inspecting the clock didn't grant its clue");
            Assert.That(_journal.IsNotificationVisible, Is.True, "No 'new clue' notification");
            Assert.That(_journal.NotificationText, Is.EqualTo("New clue: Stopped clock"));

            _journal.Toggle(); // what the J key and the button do
            Assert.That(_journal.IsOpen, Is.True);
            Assert.That(_journal.Entries.Count, Is.EqualTo(1));
            Assert.That(_journal.Entries[0].Title, Is.EqualTo("Stopped clock"));
            Assert.That(_journal.EntryText("stopped_clock"), Does.StartWith(_case.Definition.FindClue("stopped_clock").Text));

            _journal.Toggle();
            Assert.That(_journal.IsOpen, Is.False);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator TogglingArcaneSense_ChangesWhatTheClockReveals()
        {
            yield return Inspect("Study_Clock");
            _journal.Open();

            // Arcane Sense is trained by default: the clock was seized by a draw.
            Assert.That(_ui.PopupBody, Does.Contain("[Arcane Sense]").And.Contain("seized by a draw, not broken"));
            string trained = _journal.EntryText("stopped_clock");
            Assert.That(trained, Does.Contain("seized by a draw, not broken").And.Contain("9:40"));

            _debugSkills.Toggle(Skill.ArcaneSense);
            string untrained = _journal.EntryText("stopped_clock");
            Assert.That(untrained, Does.Not.Contain("seized by a draw"), "Untrained Arcane Sense still reads the draw");
            Assert.That(untrained, Is.EqualTo(_case.Definition.FindClue("stopped_clock").Text));

            _debugSkills.Toggle(Skill.ArcaneSense);
            Assert.That(_journal.EntryText("stopped_clock"), Is.EqualTo(trained));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator InspectingTheRug_RevealsTheChalkCircle()
        {
            Interactable circle = Find("Study_ChalkCircle", includeInactive: true);
            Assert.That(circle.gameObject.activeInHierarchy, Is.False, "The circle should be hidden under the rug");
            var reveal = Find("Study_Rug").GetComponent<RevealOnInspect>();
            Assert.That(reveal, Is.Not.Null, "The rug has no RevealOnInspect");
            Bounds rugBefore = RendererBounds(Find("Study_Rug"));

            yield return Inspect("Study_Rug");

            Assert.That(circle.gameObject.activeInHierarchy, Is.True, "Inspecting the rug didn't reveal the circle");
            Assert.That(_case.State.HasClue("chalk_circle"), Is.True);
            Bounds rugAfter = RendererBounds(Find("Study_Rug"));
            Bounds circleBounds = RendererBounds(circle);
            Assert.That(rugBefore.Intersects(circleBounds), Is.True, "The circle wasn't under the rug to begin with");
            Assert.That(rugAfter.max.z, Is.LessThan(circleBounds.min.z), "The folded rug still covers the circle");

            // The circle is where its trace data says the diagram is.
            Vector3 diagram = _case.Definition.FindClue("chalk_circle").Trace.DiagramPosition;
            Assert.That(FirstCaseMovementTests.FlatDistance(circle.transform.position, diagram), Is.LessThan(0.05f));
        }

        [UnityTest, Timeout(40000)]
        public IEnumerator ArcaneSenseOnTheCircle_FindsTheOlderLayer_OnlyWhenTrained()
        {
            yield return Inspect("Study_Rug");
            _debugSkills.Toggle(Skill.ArcaneSense); // untrained
            yield return Inspect("Study_ChalkCircle");
            Assert.That(_case.State.HasClue("circle_two_layers"), Is.False, "Found the older layer without Arcane Sense");

            _debugSkills.Toggle(Skill.ArcaneSense); // trained again
            yield return Inspect("Study_ChalkCircle");
            Assert.That(_case.State.HasClue("circle_two_layers"), Is.True);
            Assert.That(_ui.PopupBody, Does.Contain("[Arcane Sense]").And.Contain("two layers"));
        }

        [Test]
        public void EveryCaseClue_CanBeFoundOnSomethingInTheScene()
        {
            var granted = new HashSet<string>();
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (it.Definition != null && it.Definition.Clues != null)
                    foreach (ClueDefinition c in it.Definition.Clues)
                        if (c != null) granted.Add(c.Id);

            foreach (ClueDefinition clue in _case.Definition.Clues)
                Assert.That(granted, Does.Contain(clue.Id), $"Nothing in the scene grants '{clue.Id}'");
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

        /// <summary>The draw is centred on the circle: what it affected is nearer than the untouched far sill.</summary>
        [Test]
        public void TheAffectedObjects_AreCloserToTheCircleThanTheFarSill()
        {
            Vector3 centre = _case.Definition.FindClue("desk_trace").Trace.DiagramPosition;
            float farSill = FirstCaseMovementTests.FlatDistance(Find("Study_FarSill").transform.position, centre);
            foreach (string id in new[] { "desk_trace", "stopped_clock" })
            foreach (string o in _case.Definition.FindClue(id).Trace.AffectedObjects)
            {
                GameObject go = GameObject.Find(o) ?? FindTransform(o).gameObject;
                Assert.That(FirstCaseMovementTests.FlatDistance(go.transform.position, centre), Is.LessThan(farSill),
                    $"'{o}' is affected but further from the circle than the untouched far sill");
            }
        }

        // ---------- helpers ----------

        private IEnumerator Inspect(string name)
        {
            Interactable target = Find(name);
            _interactor.CancelAndDismiss();
            Assert.That(_interactor.Interact(target), Is.True, $"Couldn't start walking to {name}");
            float deadline = Time.time + 15f;
            while (!_ui.IsPopupOpen && Time.time < deadline) yield return null;
            Assert.That(_ui.IsPopupOpen, Is.True, $"Inspecting {name} never opened its popup");
            Assert.That(_ui.PopupTitle, Is.EqualTo(target.DisplayName));
        }

        private static Interactable Find(string name, bool includeInactive = false)
        {
            FindObjectsInactive inactive = includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(inactive, FindObjectsSortMode.None))
                if (it.name == name) return it;
            Assert.Fail($"No interactable named '{name}' in the scene");
            return null;
        }

        private static Transform FindTransform(string name)
        {
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name) return t;
            Assert.Fail($"Nothing named '{name}' in the scene");
            return null;
        }

        private static Bounds RendererBounds(Component root)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
