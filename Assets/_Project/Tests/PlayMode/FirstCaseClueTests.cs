using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// The object window's wiring in the real FirstCase scene (M3, #30): clicking an object opens its window and looks at
    /// it, left or right click alike (decision: opening-looks, PR #34), the journal hears what was found, the current
    /// Present target ends when the player walks away or clicks something else, done actions are dimmed buttons that still
    /// work (decision: done-is-dimmed, PR #34), the "Step away" button closes the window (decision: step-away-last, PR #33),
    /// and lifting the rug folds it back off the circle. The window's rules are EditMode tests on
    /// <see cref="ObjectSession"/> (<c>ObjectSessionTests</c>, #49); where objects are and how they are reached is in
    /// <see cref="FirstCaseObjectPlacementTests"/>.
    /// </summary>
    public class FirstCaseClueTests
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
            Assert.That(_case.State.FoundClues, Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator InspectingTheClock_AddsItsClueToTheJournal()
        {
            yield return Inspect("Study_Clock");

            Assert.That(_case.State.HasClue("stopped_clock"), Is.True, "Inspecting the clock didn't grant its clue");
            Assert.That(_journal.IsNotificationVisible, Is.True, "No 'Journal updated' notification");
            Assert.That(_journal.NotificationText, Is.EqualTo(Notice("wall_clock")));
            Assert.That(_journal.NotificationCount, Is.EqualTo(1));

            _journal.Toggle(); // what the J key and the button do
            Assert.That(_journal.IsOpen, Is.True);
            Assert.That(_journal.Entries.Count, Is.EqualTo(1));
            Assert.That(_journal.Entries[0].Title, Is.EqualTo(ClueText.Title(_case.Definition.FindTopic("wall_clock"), _case.Definition)));
            Assert.That(_journal.Entries[0].TopicId, Is.EqualTo("wall_clock"));
            Assert.That(_journal.LineText("stopped_clock"), Does.StartWith(ClueText.BaseText(_case.Definition.FindClue("stopped_clock"), _case.Definition)));

            _journal.Toggle();
            Assert.That(_journal.IsOpen, Is.False);
        }

        // ---------- Opening an object looks at it; the current Present target ----------

        /// <summary>
        /// Owner (PR #34): opening an object's window looks at it, every time, left or right click alike, and there is no
        /// "Look" option (it would always be done). The window shows the object's look and lists what else it offers.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator OpeningAnObject_LooksAtIt_LeftOrRightClickAlike_AndOffersNoLookOption()
        {
            string clockLook = ClueFacts.Resolve(Find("Study_Clock").Definition.InspectText, _case.Definition, Find("Study_Clock").Definition.Clues);
            yield return Click("Study_Clock");
            Assert.That(_interactor.IsMenuShown, Is.True);
            Assert.That(_ui.ActionLabels, Is.EqualTo(Window("Study_Clock")), "The clock offers nothing but its look: only Step away");
            Assert.That(_ui.PopupBody, Does.StartWith(clockLook));
            Assert.That(_case.State.HasClue("stopped_clock"), Is.True, "Looked at, but nothing recorded");

            yield return Click("Study_Clock", rightClick: true);
            Assert.That(_ui.ActionLabels, Is.EqualTo(Window("Study_Clock")), "A right click is the same as a left click");
            Assert.That(_ui.PopupBody, Does.StartWith(clockLook), "Reopening shows the look again");

            yield return Click("Study_Rug", rightClick: true);
            Assert.That(_ui.ActionLabels, Has.None.EqualTo(ObjectActions.LookLabel));
            Assert.That(_journal.Present("rug"), Is.True);
            Assert.That(_ui.ActionLabels, Is.EqualTo(Window("Study_Rug", "lift")), "Unlocking didn't add its action");
            yield return Click("Study_Rug");
            Assert.That(_ui.ActionLabels, Is.EqualTo(Window("Study_Rug", "lift")));
            Assert.That(_ui.PopupBody, Does.StartWith(Look("Study_Rug")), "Opening the window didn't look at the rug");
        }
        /// <summary>
        /// The object used is the current Present target, shown in the journal; presenting from the journal reaches it.
        /// Walking away ends it.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator TheObjectUsed_IsTheCurrentPresentTarget_UntilThePlayerWalksAway()
        {
            yield return Inspect("Study_Clock");
            yield return Inspect("Study_Rug");
            yield return null;
            Assert.That(_journal.PresentTargetLabel, Is.EqualTo(JournalUi.PresentTargetPrefix + Find("Study_Rug").DisplayName));
            Assert.That(_journal.Present("wall_clock"), Is.True, "Presenting from the journal didn't reach the rug");
            Assert.That(_ui.PopupBody, Is.EqualTo(_interactor.Session.Settings.NothingComesOfIt));
            Assert.That(_journal.Present("rug"), Is.True);
            Assert.That(_interactor.Session.MenuIds, Does.Contain("lift"), "The rug didn't get what was presented");

            var mover = Object.FindAnyObjectByType<RpgGame.Movement.PlayerMover>();
            mover.MoveTo(FirstCaseMovementTests.YardPoint);
            yield return FirstCaseMovementTests.WalkUntilArrived(mover);
            yield return null;
            Assert.That(_interactor.CurrentObject, Is.Null, "Still the Present target after walking away");
            Assert.That(_journal.PresentTargetLabel, Is.Empty);
            Assert.That(_journal.Present("rug"), Is.False, "Presented to an object the player walked away from");
        }

        /// <summary>Clicking something else ends the current target too.</summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator ClickingSomethingElse_EndsTheCurrentTarget()
        {
            yield return Inspect("Study_Clock");
            Assert.That(_interactor.CurrentObject, Is.Not.Null);
            _interactor.CancelAndDismiss(); // what a click on the ground does
            Assert.That(_interactor.CurrentObject, Is.Null);
        }

        // ---------- Done actions and Step away (owner, PR #33: like the dialogue's options) ----------

        /// <summary>
        /// An action already done on an object is dimmed like an asked question, without "(asked)" (owner, PR #34: nothing was asked), stays clickable and keeps
        /// its place; per object and per action (the desk's ledger being done says nothing about the side table's book).
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator DoneActions_AreDimmedLikeAskedQuestions_AndStillWork()
        {
            Interactable desk = Find("Study_Desk");
            Assert.That(desk.DisplayName, Is.EqualTo(desk.Definition.DisplayName), "The scene's desk isn't named from its data");
            yield return Click("Study_Desk"); // looked at straight away: Look is done
            Assert.That(Do("ledger"), Is.True);
            yield return null;
            List<string> before = _ui.ActionLabels.ToList();
            int ledger = _interactor.Session.MenuIds.IndexOf("ledger"), quill = _interactor.Session.MenuIds.IndexOf("inkstand_quill");
            Assert.That(_ui.ActionAsked[ledger], Is.True, "Done actions aren't marked");
            Assert.That(_ui.ActionAsked[quill], Is.False, "An action not done yet is marked");
            Assert.That(_ui.ActionAsked[before.Count - 1], Is.False, "Step away is marked");

            UnityEngine.UI.Text done = _ui.ActionButtons[ledger].GetComponentInChildren<UnityEngine.UI.Text>();
            UnityEngine.UI.Text fresh = _ui.ActionButtons[quill].GetComponentInChildren<UnityEngine.UI.Text>();
            Assert.That(done.text, Does.Not.Contain(RpgGame.Dialogue.OptionStyle.AskedMark), "Object actions are done, not asked (owner, PR #34)");
            Assert.That(done.color, Is.EqualTo(RpgGame.Dialogue.OptionStyle.AskedColor), "Not the dialogue's asked style");
            Assert.That(done.color.grayscale, Is.LessThan(fresh.color.grayscale), "Done isn't dimmer than new");
            Assert.That(_ui.ActionButtons[ledger].interactable, Is.True, "A done action must stay clickable");

            _ui.ActionButtons[ledger].onClick.Invoke(); // again, from its button
            yield return null;
            Assert.That(_ui.PopupBody, Does.StartWith(ActionText("Study_Desk", "ledger")));
            Assert.That(_ui.ActionLabels, Is.EqualTo(before), "The options moved");

            yield return Click("Study_SideTable");
            yield return null; // looked at straight away; its things are listed now
            int book = _interactor.Session.MenuIds.IndexOf("book");
            Assert.That(_ui.ActionAsked[book], Is.False, "Done-ness leaked from the desk to the side table");
        }

        /// <summary>Every object window ends with "Step away", which closes it and ends the object being the Present target.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Leave_IsAlwaysLast_AndClosesTheWindow_AndClearsThePresentTarget()
        {
            yield return Click("Study_Clock"); // Look is all it offers: Step away is still there
            Assert.That(_ui.ActionLabels.Last(), Is.EqualTo(OptionStyle.CloseLabel));
            yield return Click("Study_Desk", rightClick: true);
            Assert.That(_ui.ActionLabels.Last(), Is.EqualTo(OptionStyle.CloseLabel));
            Assert.That(_interactor.ChooseAction(ObjectActions.LookLabel), Is.True);
            yield return null;
            Assert.That(_ui.ActionLabels.Last(), Is.EqualTo(OptionStyle.CloseLabel), "Step away isn't last once more actions appear");
            Assert.That(_ui.ActionLabels.Count(l => l == OptionStyle.CloseLabel), Is.EqualTo(1));
            Assert.That(_journal.PresentTargetLabel, Is.EqualTo(JournalUi.PresentTargetPrefix + Find("Study_Desk").DisplayName));

            _ui.ActionButtons.Last().onClick.Invoke(); // Step away
            yield return null;
            Assert.That(_ui.IsPopupOpen, Is.False, "Step away didn't close the window");
            Assert.That(_interactor.CurrentObject, Is.Null, "Still the Present target after Step away");
            Assert.That(_journal.PresentTargetLabel, Is.Empty);
            Assert.That(_journal.Present("wall_clock"), Is.False, "Presented to an object the player left");
        }

        /// <summary>
        /// Presenting "The rug" to the rug unlocks "Lift the rug", which folds it back and reveals the circle. What the rug's
        /// look says afterwards is in <c>ObjectSessionTests</c>.
        /// </summary>
        [UnityTest, Timeout(40000)]
        public IEnumerator PresentingTheRugToTheRug_UnlocksLiftTheRug_WhichRevealsTheChalkCircle()
        {
            Interactable circle = Find("Study_ChalkCircle", includeInactive: true);
            Assert.That(circle.gameObject.activeInHierarchy, Is.False, "The circle should be hidden under the rug");
            var reveal = Find("Study_Rug").GetComponent<RevealOnAction>();
            Assert.That(reveal, Is.Not.Null, "The rug has no RevealOnAction");
            Bounds rugBefore = RendererBounds(Find("Study_Rug"));

            yield return RevealCircle();

            Assert.That(circle.gameObject.activeInHierarchy, Is.True, "Lifting the rug didn't reveal the circle");
            Assert.That(_journal.Entry("rug").Lines.Select(l => l.Id), Is.EqualTo(new[] { "rug_askew", "chalk_circle" }),
                "The circle's lines join \"The rug\"");
            Assert.That(_case.State.HasClue("chalk_circle"), Is.True);
            Bounds rugAfter = RendererBounds(Find("Study_Rug"));
            Bounds circleBounds = RendererBounds(circle);
            Assert.That(rugBefore.Intersects(circleBounds), Is.True, "The circle wasn't under the rug to begin with");
            Assert.That(rugAfter.max.z, Is.LessThan(circleBounds.min.z), "The folded rug still covers the circle");

            // The circle is where its trace data says the diagram is.
            Vector3 diagram = _case.Definition.FindClue("chalk_circle").Trace.DiagramPosition;
            Assert.That(FirstCaseMovementTests.FlatDistance(circle.transform.position, diagram), Is.LessThan(0.05f));
        }

        /// <summary>
        /// Owner decision: separate, neutral clues. Far-window herbs seen first are remembered silently and added
        /// the moment the first abnormal trace is found, with "Journal updated". No clue states the gradient.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator FarWindowHerbsSeenFirst_AreAdded_WhenTheFirstAbnormalTraceIsFound()
        {
            ClueDefinition healthy = _case.Definition.FindClue("healthy_herbs");

            yield return LookAt("Study_FrontSill", "herbs");
            Assert.That(_ui.PopupBody, Is.EqualTo(Find("Study_FrontSill").Definition.FindAction("herbs").Text), "The popup still shows");
            Assert.That(_case.State.HasClue(healthy), Is.False, "Recorded before anything abnormal was found");
            Assert.That(_journal.Entries, Is.Empty);
            Assert.That(_journal.IsNotificationVisible, Is.False, "Remembered silently");

            yield return LookAt("Study_BackSill", "herbs");
            Assert.That(_case.State.HasClue("withered_herbs"), Is.True);
            Assert.That(_case.State.HasClue(healthy), Is.True, "Not added when the first abnormal trace was found");
            Assert.That(_journal.NotificationText,
                Is.EqualTo(Notice("herbs_back_window", "herbs_front_window")));
            Assert.That(_journal.LineText("healthy_herbs"), Is.EqualTo(healthy.Text));
            Assert.That(_journal.NotificationCount, Is.EqualTo(1), "Two windows, one inspection: one notification");
            Assert.That(_journal.Entries.Select(e => e.TopicId), Is.EqualTo(new[] { "herbs_back_window", "herbs_front_window" }));
            foreach (JournalEntryView e in _journal.Entries)
                Assert.That(e.Body, Does.Not.Contain("strongest").And.Not.Contain("fades"), "A clue states the gradient");
        }

        /// <summary>Abnormal trace first: looking at the front windowsill afterwards records the herbs as their own topic, in a notification of its own.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator FarWindowHerbsSeenAfterAnAbnormalTrace_AreANewClue()
        {
            yield return LookAt("Study_BackSill", "herbs");
            yield return LookAt("Study_FrontSill", "herbs");
            Assert.That(_case.State.HasClue("healthy_herbs"), Is.True);
            Assert.That(_journal.NotificationText, Does.Contain(ClueText.Title(_case.Definition.FindTopic("herbs_front_window"), _case.Definition)));
            Assert.That(_journal.NotificationCount, Is.EqualTo(2), "Two inspections, two notifications");
        }

        // ---------- helpers ----------

        /// <summary>Left-clicks the object: opening its window looks at it (owner, PR #34).</summary>
        private IEnumerator Inspect(string name)
        {
            yield return Click(name);
            Assert.That(_ui.PopupBody, Is.Not.Empty, $"Opening {name} didn't look at it");
            yield return null; // the journal's notification is shown at the end of the frame (#29: one per event)
        }

        /// <summary>A thing on a surface (owner, PR #33): look at the surface, then at the thing (its action id) from its menu.</summary>
        private IEnumerator LookAt(string container, string item)
        {
            yield return Inspect(container);
            Assert.That(Do(item), Is.True, $"{container} offers no \"{item}\": {string.Join(" | ", _interactor.Session.MenuIds)}");
            yield return null;
        }

        /// <summary>Left click: walks there and uses it (Look, or the menu when there's more).</summary>
        private IEnumerator Click(string name, bool rightClick = false)
        {
            Interactable target = Find(name);
            _interactor.CancelAndDismiss();
            Assert.That(_interactor.Interact(target, openMenu: rightClick), Is.True, $"Couldn't start walking to {name}");
            float deadline = Time.time + 15f;
            while (!_ui.IsPopupOpen && Time.time < deadline) yield return null;
            Assert.That(_ui.IsPopupOpen, Is.True, $"Clicking {name} never opened its popup");
            Assert.That(_ui.PopupTitle, Is.EqualTo(target.DisplayName));
            Assert.That(_interactor.CurrentObject, Is.SameAs(target), "The object used isn't the current Present target");
        }

        /// <summary>Look at the rug, present "The rug" to it, lift it.</summary>
        private IEnumerator RevealCircle()
        {
            yield return Inspect("Study_Rug");
            Assert.That(_journal.Present("rug"), Is.True, "Couldn't present the rug to itself");
            Assert.That(_interactor.Session.MenuIds, Does.Contain("lift"));
            Assert.That(Do("lift"), Is.True);
            yield return null;
        }

        // ---------- the game's own texts and ids (rule T4: no English typed in the tests) ----------

        /// <summary>Does the current object's action <paramref name="id"/> (its <see cref="ObjectAction.Id"/>), as its button does.</summary>
        private bool Do(string id) => _interactor.ChooseAction(_interactor.Session.MenuIds.IndexOf(id));

        /// <summary>The window's buttons for these actions of <paramref name="obj"/>, labelled from its data, then "Step away".</summary>
        private static string[] Window(string obj, params string[] actionIds) =>
            actionIds.Select(id => ObjectActions.Label(Find(obj).Definition.FindAction(id))).Append(OptionStyle.CloseLabel).ToArray();

        /// <summary>What looking at <paramref name="obj"/> shows first: its look text with its facts filled in.</summary>
        private string Look(string obj) =>
            ClueFacts.Resolve(Find(obj).Definition.InspectText, _case.Definition, Find(obj).Definition.Clues);

        /// <summary>What doing <paramref name="obj"/>'s action <paramref name="actionId"/> shows first.</summary>
        private string ActionText(string obj, string actionId)
        {
            ObjectAction a = Find(obj).Definition.FindAction(actionId);
            return ClueFacts.Resolve(a.Text, _case.Definition, a.Clues);
        }

        /// <summary>The "Journal updated" notification naming these topics, built as the game builds it.</summary>
        private string Notice(params string[] topicIds) =>
            JournalNotifications.Prefix + string.Join(JournalNotifications.Separator,
                topicIds.Select(id => ClueText.Title(_case.Definition.FindTopic(id), _case.Definition)));

        internal static Interactable Find(string name, bool includeInactive = false)
        {
            FindObjectsInactive inactive = includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(inactive, FindObjectsSortMode.None))
                if (it.name == name) return it;
            Assert.Fail($"No interactable named '{name}' in the scene");
            return null;
        }

        internal static Transform FindTransform(string name)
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
