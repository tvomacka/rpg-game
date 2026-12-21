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
    /// Clues and the journal in the real FirstCase scene (M3), and the object window (#30): opening an object looks at it,
    /// left or right click alike (decision: opening-looks, PR #34), the current Present target and walking away, every clue
    /// on a surface reachable from its window, the drained objects nearer the circle than the front sill (decision:
    /// back-and-front-sills, PR #34), done actions dimmed and still usable (decision: done-is-dimmed, PR #34), and
    /// "Step away" always last (decision: step-away-last, PR #33).
    /// </summary>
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

        /// <summary>
        /// Owner rule (PR #20): what a skill reveals is shown in the popup, marked with the skill, with exactly the
        /// journal's text, and written for good: toggling the skill off later doesn't take it back.
        /// </summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator ArcaneSenseOnTheClock_IsShownAndWrittenTheSame_AndStaysWhenToggledOff()
        {
            yield return Inspect("Study_Clock"); // Arcane Sense is trained by default
            _journal.Open();
            ClueDefinition clock = _case.Definition.FindClue("stopped_clock");
            string finding = ClueText.Finding(clock, _case.Definition);
            Assert.That(finding, Is.EqualTo(ClueText.SkillLine(Skill.ArcaneSense, ClueText.FindingText(clock, _case.Definition)))
                .And.Not.Contain(ClueFacts.Resolve("{time:stopped_at}", _case.Definition)),
                "The finding adds only what the skill reveals; the stop time is in the base text");

            Assert.That(_ui.PopupBody, Does.EndWith("\n\n" + finding), "The popup must show the finding");
            string journal = _journal.LineText("stopped_clock");
            Assert.That(journal, Is.EqualTo(ClueText.BaseText(clock, _case.Definition) + "\n" + finding), "The journal must hold exactly what the popup showed");

            _debugSkills.Toggle(Skill.ArcaneSense);
            Assert.That(_journal.LineText("stopped_clock"), Is.EqualTo(journal), "Toggling the skill off took the finding back");
            yield return Inspect("Study_Clock");
            Assert.That(_journal.LineText("stopped_clock"), Is.EqualTo(journal), "Re-inspecting without the skill changed the journal");
            Assert.That(_ui.PopupBody, Does.EndWith(finding), "What was learned is still shown");
        }

        /// <summary>A failed check shows and records nothing; inspecting again with the skill reveals and records it.</summary>
        [UnityTest, Timeout(40000)]
        public IEnumerator AFailedClockCheck_RecordsNothing_AndReinspectingWithTheSkillRevealsIt()
        {
            ClueDefinition clock = _case.Definition.FindClue("stopped_clock");
            _debugSkills.Toggle(Skill.ArcaneSense); // untrained
            yield return Inspect("Study_Clock");
            Assert.That(_ui.PopupBody, Is.EqualTo(ClueFacts.Resolve(Find("Study_Clock").Definition.InspectText, _case.Definition, new[] { clock })), "Something extra was shown");
            Assert.That(_journal.LineText("stopped_clock"), Is.EqualTo(ClueText.BaseText(clock, _case.Definition)), "Something extra was recorded");

            _debugSkills.Toggle(Skill.ArcaneSense); // trained: nothing changes until the player looks again
            Assert.That(_journal.LineText("stopped_clock"), Is.EqualTo(ClueText.BaseText(clock, _case.Definition)));

            yield return Inspect("Study_Clock");
            string finding = ClueText.Finding(clock, _case.Definition);
            Assert.That(_ui.PopupBody, Does.EndWith("\n\n" + finding));
            Assert.That(_journal.LineText("stopped_clock"), Is.EqualTo(ClueText.BaseText(clock, _case.Definition) + "\n" + finding));
            Assert.That(_journal.NotificationText, Does.Contain(Notice("wall_clock")));
            Assert.That(_journal.Entries.Count, Is.EqualTo(1), "The finding is a line of the same topic, not a second entry");
            Assert.That(_journal.Entry("wall_clock").Lines.Select(l => l.Kind), Is.EqualTo(new[] { JournalLineKind.Observation, JournalLineKind.SkillFinding }));
        }

        /// <summary>
        /// #30: looking at the rug records "The rug" (askew, powder at its edge, the same powder wording as the circle)
        /// and reveals nothing. The circle stays hidden until "Lift the rug", which only presenting unlocks.
        /// </summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator LookingAtTheRug_RecordsTheRug_ButRevealsNothing()
        {
            Interactable circle = Find("Study_ChalkCircle", includeInactive: true);
            yield return Inspect("Study_Rug");

            Assert.That(circle.gameObject.activeInHierarchy, Is.False, "Looking at the rug revealed the circle");
            Assert.That(_case.State.HasClue("chalk_circle"), Is.False);
            Assert.That(_case.State.HasClue("rug_askew"), Is.True);
            Assert.That(_journal.NotificationText, Is.EqualTo(Notice("rug")));
            string powder = ClueFacts.Resolve("{powder}", _case.Definition);
            Assert.That(_ui.PopupBody, Does.StartWith(Look("Study_Rug")).And.Contain(powder));
            Assert.That(_journal.LineText("rug_askew"), Does.Contain(powder), "The rug's line uses the same powder fact");
            Assert.That(_interactor.Session.MenuLabels, Is.Empty, "Lift the rug is there before anything was presented");
        }

        /// <summary>Presenting something irrelevant to the rug: the neutral line, nothing unlocked, no cost.</summary>
        [UnityTest, Timeout(40000)]
        public IEnumerator PresentingSomethingIrrelevantToTheRug_GivesTheNeutralLine_AndUnlocksNothing()
        {
            yield return Inspect("Study_Clock");
            yield return Inspect("Study_Rug");
            int notifications = _journal.NotificationCount;

            Assert.That(_interactor.CanPresent, Is.True, "Nothing can be presented to an open object");
            Assert.That(_journal.Present("wall_clock"), Is.True);
            Assert.That(_ui.PopupBody, Is.EqualTo(_interactor.Session.Settings.NothingComesOfIt));
            Assert.That(_interactor.Session.MenuLabels, Is.Empty, "An irrelevant topic unlocked something");
            Assert.That(Do("lift"), Is.False);
            Assert.That(Find("Study_ChalkCircle", includeInactive: true).gameObject.activeInHierarchy, Is.False);
            yield return null;
            Assert.That(_journal.NotificationCount, Is.EqualTo(notifications), "Presenting to an object recorded something");
            Assert.That(_journal.Present("aldric_heart"), Is.False, "A topic not in the journal was presented");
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

        // ---------- Surfaces holding small things (owner, PR #33: no pixel-hunting) ----------

        /// <summary>
        /// The desk: its first Look lists what's on it and records nothing; then every thing on it is an action, the
        /// ordinary ones adding nothing to the journal, the bottle and the inkstand recording their lines. The next left
        /// click opens the window again, with the desk's look at the top (owner, PR #34).
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator TheDesk_ListsWhatsOnIt_AndEachThingIsAnAction()
        {
            Interactable desk = Find("Study_Desk");
            Assert.That(desk.DisplayName, Is.EqualTo(desk.Definition.DisplayName), "The scene's desk isn't named from its data");
            yield return Click("Study_Desk");
            Assert.That(_ui.PopupBody, Does.StartWith(Look("Study_Desk")), "Its look lists what's on it (checked on the data in ObjectActionsTests)");
            Assert.That(_case.State.FoundClues, Is.Empty, "The desk's Look recorded something");
            // Owner (PR #34): the inkstand and the quill are one thing; Medicine is trained from the start, so the skill look
            // at the bottle is offered in place of the plain one; no Look option (opening looks). Four options in all.
            Assert.That(_ui.ActionLabels, Is.EqualTo(Window("Study_Desk", "ledger", "inkstand_quill", "examine_bottle")));

            Assert.That(Do("ledger"), Is.True);
            yield return null;
            Assert.That(_case.State.FoundClues, Is.Empty, "The ledger added something to the journal");
            Assert.That(_ui.PopupBody, Is.Not.Empty);

            Assert.That(Do("examine_bottle"), Is.True);
            Assert.That(_case.State.HasClue("heart_tonic") && _case.State.HasClue("drops_strength"), Is.True, "The skill look records the plain look's line too");
            Assert.That(Do("inkstand_quill"), Is.True);
            Assert.That(_case.State.HasClue("tarnished_inkstand"), Is.True);
            Assert.That(_ui.PopupBody, Does.StartWith(ActionText("Study_Desk", "inkstand_quill")));

            yield return Click("Study_Desk");
            Assert.That(_interactor.IsMenuShown, Is.True, "Clicking the desk again should open its window");
            Assert.That(_ui.PopupBody, Does.StartWith(Look("Study_Desk")), "Reopening shows the desk's look again");
        }

        /// <summary>Every clue on a surface is reachable from its menu, after one Look.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator EverySmallClueItem_IsReachableFromItsContainersMenu()
        {
            _case.Skills.SetRank(Skill.Medicine, PlayerSkills.TrainedRank); // trained from the start since PR #34
            var expected = new (string Container, string Item, string Clue)[]
            {
                ("Study_Desk", "inkstand_quill", "tarnished_inkstand"),
                ("Study_Desk", "examine_bottle", "heart_tonic"), // the skill look includes the plain look
                ("Study_Desk", "examine_bottle", "drops_strength"),
                ("Study_SideTable", "hairbrush", "picked_hairbrush"),
                ("Study_BackSill", "herbs", "withered_herbs"),
                ("Study_FrontSill", "herbs", "healthy_herbs"),
                ("Kitchen_Shelf", "bread", "mouldy_shelf"),
            };
            foreach ((string container, string item, string clue) in expected)
            {
                yield return Inspect(container);
                Assert.That(Do(item), Is.True, $"{container} offers no \"{item}\": {string.Join(" | ", _interactor.Session.MenuIds)}");
                yield return null;
                Assert.That(_case.State.HasClue(clue), Is.True, $"{container}/{item} didn't record '{clue}'");
            }
        }

        /// <summary>
        /// The heart drops are a model on the desk, not an object of their own (owner, PR #33): clicking the bottle is
        /// clicking the desk, whose menu reaches it.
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

        /// <summary>Presenting "The dust on Hollen's boots" to the rug unlocks "Lift the rug" too (#30).</summary>
        [UnityTest, Timeout(40000)]
        public IEnumerator PresentingTheDustOnHollensBootsToTheRug_UnlocksLiftTheRug()
        {
            _case.Notice(_case.Definition.FindClue("chalk_dust_boots")); // as if Hollen had been looked over
            yield return OpenMenu("Study_Rug");
            Assert.That(_journal.Present("dust_boots"), Is.True);
            ObjectAction lift = Find("Study_Rug").Definition.FindAction("lift");
            Assert.That(_ui.PopupBody, Is.EqualTo(ClueFacts.Resolve(lift.UnlockText, _case.Definition, lift.Clues)), "Not the rug's unlock line");
            Assert.That(_interactor.Session.MenuIds, Is.EqualTo(new[] { "lift" }));
            Assert.That(_journal.Entry("dust_boots").IsMarkedPresented, Is.True, "Not marked (shown) for the rug");
            Assert.That(Do("lift"), Is.True);
            Assert.That(Find("Study_ChalkCircle", includeInactive: true).gameObject.activeInHierarchy, Is.True);
            Assert.That(_case.State.HasClue("chalk_circle"), Is.True);
        }

        /// <summary>
        /// Presenting to objects is taught once (#30), the first time it's possible (an object's menu opens with something
        /// in the journal), in the investigator's own words, never naming the rug.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator PresentingToObjects_IsTaughtOnce_TheFirstTimeItIsPossible()
        {
            yield return OpenMenu("Study_Clock");
            Assert.That(_ui.PopupHint, Is.Empty, "Taught while the journal was empty");
            _interactor.ChooseAction(ObjectActions.LookLabel);
            yield return OpenMenu("Study_Desk");
            Assert.That(_ui.PopupHint, Is.Not.Empty, "Not taught the first time it was possible");
            Assert.That(_ui.PopupHint, Does.Not.Contain("rug").IgnoreCase);
            yield return OpenMenu("Study_Clock");
            Assert.That(_ui.PopupHint, Is.Empty, "Taught twice");
        }

        /// <summary>
        /// [Medicine] on the heart drops (#30), from the desk's menu: only while Medicine is trained; its finding is a line
        /// of "Aldric's heart", recorded once, kept when the skill is toggled off.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator MedicineOnTheHeartDrops_IsAnActionOnlyWhenTrained_AndItsFindingIsKept()
        {
            const string action = "examine_bottle", plain = "bottle";
            _case.Skills.SetRank(Skill.Medicine, 0); // trained from the start since PR #34: start without it here
            yield return Inspect("Study_Desk");
            Assert.That(_interactor.Session.MenuIds, Has.None.EqualTo(action), "A [Medicine] action without the skill");
            Assert.That(_interactor.Session.MenuIds, Does.Contain(plain), "Untrained: the plain look");

            // Trained: the skill look replaces the plain look (owner, PR #34), in its place, and shows it followed by the finding.
            int place = _interactor.Session.MenuIds.IndexOf(plain);
            _debugSkills.Toggle(Skill.Medicine);
            yield return Click("Study_Desk");
            Assert.That(_interactor.Session.MenuIds, Does.Contain(action));
            Assert.That(_interactor.Session.MenuIds, Has.None.EqualTo(plain), "The plain look is offered next to the skill look");
            Assert.That(_interactor.Session.MenuIds.IndexOf(action), Is.EqualTo(place), "The skill look takes the plain look's place");
            Assert.That(_interactor.Session.MenuLabels[place], Is.EqualTo(ClueText.SkillLine(Skill.Medicine, Find("Study_Desk").Definition.FindAction(action).Label)),
                "The skill look isn't marked with its skill");
            Assert.That(Do(action), Is.True);
            yield return null;
            ClueDefinition strength = _case.Definition.FindClue("drops_strength");
            string finding = ClueText.Finding(strength, _case.Definition);
            string look = ClueFacts.Resolve(Find("Study_Desk").Definition.FindAction("bottle").Text, _case.Definition, new[] { _case.Definition.FindClue("heart_tonic") });
            Assert.That(finding, Does.StartWith(ClueText.SkillLine(Skill.Medicine, "")));
            Assert.That(_ui.PopupBody, Does.StartWith(look).And.EndWith(finding), "The plain look's text, then the finding");
            Assert.That(look, Does.Not.Contain(ClueText.FindingText(strength, _case.Definition)), "The finding repeats the look");
            Assert.That(_case.Definition.TopicOf(strength).Id, Is.EqualTo("aldric_heart"));
            Assert.That(_journal.LineText("drops_strength"), Is.EqualTo(finding));
            Assert.That(_journal.NotificationText, Is.EqualTo(Notice("aldric_heart")));
            int notes = _journal.NotificationCount;

            Assert.That(Do(action), Is.True, "Doing it again");
            yield return null;
            Assert.That(_journal.NotificationCount, Is.EqualTo(notes), "Recorded twice");

            _debugSkills.Toggle(Skill.Medicine);
            Assert.That(_journal.LineText("drops_strength"), Is.EqualTo(finding), "Lost when the skill was toggled off");
            yield return Click("Study_Desk");
            Assert.That(_interactor.Session.MenuIds, Has.None.EqualTo(action));
        }

        /// <summary>Presenting "The rug" to the rug unlocks "Lift the rug", which folds it back and reveals the circle.</summary>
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
            Assert.That(_interactor.Session.MenuLabels, Is.Empty, "The rug can be lifted only once");

            // Look follows the rug's state: folded back now, not askew (PR #33).
            Assert.That(_interactor.ChooseAction(ObjectActions.LookLabel), Is.True);
            ObjectAction lifted = Find("Study_Rug").Definition.FindAction("lift");
            Assert.That(_ui.PopupBody, Does.StartWith(ClueFacts.Resolve(lifted.LookTextAfter, _case.Definition, Find("Study_Rug").Definition.Clues))
                .And.Not.Contain(Look("Study_Rug")));
            Assert.That(_ui.PopupBody, Does.Contain(ClueFacts.Resolve("{powder}", _case.Definition)));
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

        [UnityTest, Timeout(40000)]
        public IEnumerator ArcaneSenseOnTheCircle_TheOlderLayer_FailsQuietly_ThenIsRevealedAndKept()
        {
            ClueDefinition layers = _case.Definition.FindClue("circle_two_layers");
            yield return RevealCircle();
            _debugSkills.Toggle(Skill.ArcaneSense); // untrained
            yield return Inspect("Study_ChalkCircle");
            Assert.That(_case.State.HasClue(layers), Is.False, "Found the older layer without Arcane Sense");
            Assert.That(_ui.PopupBody, Does.Not.Contain(ClueText.SkillLine(Skill.ArcaneSense, "")), "A failed check showed something");

            _debugSkills.Toggle(Skill.ArcaneSense); // trained again
            yield return Inspect("Study_ChalkCircle");
            string finding = ClueText.Finding(layers, _case.Definition);
            Assert.That(finding, Does.StartWith(ClueText.SkillLine(Skill.ArcaneSense, "")).And.Not.Contain("{"));
            Assert.That(_ui.PopupBody, Does.EndWith("\n\n" + finding));
            Assert.That(_journal.LineText("circle_two_layers"), Is.EqualTo(finding), "Journal differs from the popup");

            _debugSkills.Toggle(Skill.ArcaneSense);
            Assert.That(_journal.LineText("circle_two_layers"), Is.EqualTo(finding), "Lost when the skill was toggled off");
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
            Assert.That(FirstCaseMovementTests.FlatDistance(Find("Study_ChalkCircle", includeInactive: true).transform.position, centre),
                Is.LessThan(0.05f), "The traces' diagram position isn't the circle in the scene");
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

        /// <summary>Right click: the same as a left click since PR #34 (looked at, the window lists the rest).</summary>
        private IEnumerator OpenMenu(string name)
        {
            yield return Click(name, rightClick: true);
            Assert.That(_interactor.IsMenuShown, Is.True, $"Right-clicking {name} showed no window");
            Assert.That(_ui.ActionLabels, Has.None.EqualTo(ObjectActions.LookLabel), "There is no Look option");
            Assert.That(_ui.PopupBody, Is.Not.Empty, "Opening the window didn't look");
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
