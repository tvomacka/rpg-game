using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// Talking to Mira and Hollen in the real FirstCase scene (M4): the wiring between the scene, the dialogue window and
    /// the journal. Presenting entries (#24) is in FirstCasePresentTests.cs, the window on screen in
    /// FirstCaseDialogueLayoutTests.cs. What the dialogue says and records is tested without the scene in the EditMode
    /// FirstCaseDialogueRuleTests and FirstCasePresentRuleTests (#50).
    /// </summary>
    public partial class FirstCaseDialogueTests
    {
        private PlayerInteractor _interactor;
        private CaseRunner _case;
        private CaseDialogue _dialogue;
        private DialogueUi _ui;
        private JournalUi _journal;
        private DebugSkillToggle _debugSkills;
        private InteractionUi _interactionUi;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return FirstCaseMovementTests.LoadScene();
            FindSceneObjects();
        }

        /// <summary>The scene's objects the tests drive; again after a restart reloads the scene (M5).</summary>
        private void FindSceneObjects()
        {
            _interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            _case = Object.FindAnyObjectByType<CaseRunner>();
            _dialogue = Object.FindAnyObjectByType<CaseDialogue>();
            _ui = Object.FindAnyObjectByType<DialogueUi>(FindObjectsInactive.Include);
            _journal = Object.FindAnyObjectByType<JournalUi>(FindObjectsInactive.Include);
            _debugSkills = Object.FindAnyObjectByType<DebugSkillToggle>(FindObjectsInactive.Include);
            _interactionUi = Object.FindAnyObjectByType<InteractionUi>(FindObjectsInactive.Include);
            Assert.That(_dialogue, Is.Not.Null, "Scene has no CaseDialogue");
            Assert.That(_ui, Is.Not.Null, "Scene has no DialogueUi");
            Assert.That(_ui.IsOpen, Is.False, "The dialogue panel should start hidden");
            // Owner (PR #34): both skills start trained in the game. These tests were written from an untrained Medicine
            // and train it where they need it, so they start from there explicitly.
            Assert.That(_case.Skills.Rank(Skill.Medicine), Is.EqualTo(PlayerSkills.TrainedRank), "Medicine starts trained (owner, PR #34)");
            Assert.That(_case.Skills.Rank(Skill.ArcaneSense), Is.EqualTo(PlayerSkills.TrainedRank), "Arcane Sense starts trained");
            _case.Skills.SetRank(Skill.Medicine, 0);
        }

        [UnityTest, Timeout(45000)]
        public IEnumerator TalkingToMira_StartsHerDialogue_AndSheTurnsToThePlayerAndBack()
        {
            Interactable mira = Find("NPC_Mira");
            var facing = mira.GetComponent<NpcFacing>();
            yield return Talk("NPC_Mira");

            Assert.That(_dialogue.CurrentNode, Is.EqualTo("Mira"));
            Assert.That(_ui.IsOpen, Is.True);
            Assert.That(_ui.Speaker, Is.EqualTo("Mira"));
            Assert.That(_ui.LineText, Does.Not.Contain("has nothing to say"), "The placeholder line came up instead");
            Assert.That(_interactionUi.IsPopupOpen, Is.False, "Talking must not open the inspect popup");
            Assert.That(facing.IsFacingSomeone, Is.True, "Mira should turn to face the player");

            // Ordinary questions first: nothing is handed over in the opening, and nothing goes in the journal.
            yield return UntilOptions();
            Assert.That(_case.State.FoundClues, Is.Empty, "The greeting added a clue");
            Assert.That(_ui.OptionTexts, Has.None.Contains("heart drops"), "Asking about the drops needs the drops found first");

            yield return Choose("That's all for now");
            yield return UntilEnded();
            Assert.That(_ui.IsOpen, Is.False);
            Assert.That(facing.IsFacingSomeone, Is.False, "Mira should turn back when the talk ends");
        }

        [UnityTest, Timeout(45000)]
        public IEnumerator WhileTalking_ClicksInTheWorldDoNothing_AndEscEndsIt()
        {
            var input = Object.FindAnyObjectByType<RpgGame.Movement.ClickToMoveInput>();
            var mover = Object.FindAnyObjectByType<RpgGame.Movement.PlayerMover>();
            yield return Talk("NPC_Hollen");
            Vector3 before = mover.transform.position;
            RpgGame.Movement.ClickResolution click = input.HandleClick(new Vector2(Screen.width * 0.2f, Screen.height * 0.6f));
            Assert.That(click.Rejection, Is.EqualTo(RpgGame.Movement.ClickRejection.InConversation));
            Assert.That(_dialogue.IsRunning, Is.True, "A world click ended the conversation");
            yield return null;
            Assert.That(FirstCaseMovementTests.FlatDistance(mover.transform.position, before), Is.LessThan(0.05f));

            _interactor.CancelAndDismiss(); // what Esc and a new interaction do
            yield return UntilEnded();
            Assert.That(_ui.IsOpen, Is.False);
        }

        /// <summary>
        /// Owner (PR #23): an asked question is dimmed with an "asked" mark, still works, and stays where it was, in
        /// this conversation and the next.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator AnAskedQuestion_IsDimmed_StillWorks_AndKeepsItsPosition()
        {
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            var menu = _ui.OptionTexts.ToList();
            Assert.That(_ui.OptionAsked, Has.All.False, "Nothing asked yet");
            Assert.That(menu.Last(), Is.EqualTo("That's all for now."), "The closing option is last");
            int where = menu.FindIndex(o => o.Contains("Where were you"));

            yield return Choose("Where were you");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Is.EqualTo(menu), "The menu moved");
            AssertAsked("Where were you");
            Assert.That(_ui.OptionAsked.Count(a => a), Is.EqualTo(1), "Only the question asked is dimmed");

            yield return Choose("Where were you"); // still clickable, still answered
            yield return UntilLine(() => _ui.LineText.Contains("guild hall"));
            yield return UntilOptions();
            yield return Choose("That's all for now");
            yield return UntilEnded();

            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Is.EqualTo(menu), "The menu moved between conversations");
            Assert.That(_ui.OptionAsked[where], Is.True, "Forgotten between conversations");
        }

        /// <summary>
        /// A newly unlocked option is added after the others, never by re-lighting one. Since #24 only a skill together
        /// with a clue unlocks one: Medicine with Mira once she has spoken of her lost minutes (her [Arcane Sense] option is
        /// there from the start, and the new one goes after it).
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator ANewlyUnlockedQuestion_AppearsAsANewOption_BeforeTheClosingOne()
        {
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            var before = _ui.OptionTexts.ToList();
            var askedBefore = _ui.OptionAsked.ToList();
            yield return Choose("That's all for now");
            yield return UntilEnded();

            // Noted without its skill finding (Medicine is untrained in these tests), then Medicine: looking her over is offered.
            _case.State.TryGrant(_case.Definition.FindClue("mira_lost_time"), _case.Skills);
            _case.Skills.SetRank(Skill.Medicine, PlayerSkills.TrainedRank);
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            var after = _ui.OptionTexts.ToList();
            Assert.That(after.Count, Is.EqualTo(before.Count + 1));
            Assert.That(after.Take(before.Count - 1), Is.EqualTo(before.Take(before.Count - 1)), "Known options moved");
            Assert.That(after[before.Count - 1], Does.StartWith("[Medicine]"), "The new option goes after the others");
            Assert.That(after.Last(), Is.EqualTo("That's all for now."));
            Assert.That(_ui.OptionAsked[before.Count - 1], Is.False, "A new question isn't asked");
            Assert.That(_ui.OptionAsked.Take(before.Count - 1), Is.EqualTo(askedBefore.Take(before.Count - 1)), "An asked one was re-lit");
        }

        /// <summary>
        /// Owner (PR #23): everything said with a person stays readable, rendered as shown (facts filled in, times in
        /// words), in the dialogue window across conversations and on the journal's Conversations tab. Only lines that
        /// recorded a clue carry the neutral marker, and it opens that clue in the journal.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator History_PersistsAcrossConversations_InBothPlaces_WithMarkersOnlyOnClueLines()
        {
            string bell = ClueFacts.Resolve("{time:last_bell}", _case.Definition);
            yield return TellLostTime(expectFinding: false);
            const string clueLine = "Mira: I don't remember anything in between. Not a thing.";
            yield return Choose("That's all for now");
            yield return UntilEnded();

            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            ConversationHistoryView window = _ui.History;
            Assert.That(window.Lines, Does.Contain(clueLine), "The last conversation isn't in the dialogue window");
            Assert.That(window.Lines, Has.Some.Contains(bell), "History shows the rendered time");
            Assert.That(window.Lines.Any(l => l.Contains("{") || System.Text.RegularExpressions.Regex.IsMatch(l, @"\d")), Is.False, "A template or digits in history");
            Assert.That(window.Lines, Does.Contain("· · ·"), "No break between conversations");
            Assert.That(window.Lines.Last(), Is.EqualTo("Mira: " + _ui.LineText), "The newest line isn't at the bottom");
            Assert.That(window.Lines, Does.Contain("You: You look pale. Are you well?"), "The player's questions are in the history");
            yield return null; // layout settles
            yield return null;
            Assert.That(window.Scroll.content.rect.height, Is.GreaterThan(window.Scroll.viewport.rect.height), "Too little history to check scrolling");
            Assert.That(window.IsShowingNewest, Is.True, "The newest line isn't scrolled into view");
            AssertMarkers(window, clueLine, "mira_lost_time");

            yield return Choose("That's all for now");
            yield return UntilEnded();
            _journal.ShowPerson("Mira");
            Assert.That(_journal.IsOpen, Is.True);
            Assert.That(_journal.ActiveTab, Is.EqualTo(JournalUi.Tab.Conversations));
            Assert.That(_journal.ConversationPeople, Does.Contain("Mira"));
            ConversationHistoryView tab = _journal.ConversationHistory;
            Assert.That(tab.Lines, Is.EqualTo(_dialogue.Log.History("Mira").Select(e => ConversationHistoryView.Render(e, false))));
            Assert.That(tab.Lines, Does.Contain(clueLine));
            AssertMarkers(tab, clueLine, "mira_lost_time");

            ConversationEntryView marked = tab.Entries.First(e => e.MarkerTopicIds.Count > 0);
            Assert.That(marked.ClickMarker("mira_night_before_last"), Is.True);
            Assert.That(_journal.ActiveTab, Is.EqualTo(JournalUi.Tab.Notes), "The marker should open the topic");
            Assert.That(_journal.HighlightedTopicId, Is.EqualTo("mira_night_before_last"));
            Assert.That(_journal.HighlightedLineIds, Is.EqualTo(new[] { "mira_lost_time" }), "...with the line highlighted");
            JournalEntryView topic = _journal.Entry("mira_night_before_last");
            Assert.That(topic.IsHighlighted, Is.True);
            Assert.That(topic.HighlightedLineIds, Does.Contain("mira_lost_time"));
            Assert.That(topic.Body, Does.Contain(JournalEntryView.HighlightColour), "The highlighted line isn't marked on screen");
        }

        // ---------- helpers ----------

        private void AssertAsked(string option)
        {
            int i = _ui.OptionTexts.ToList().FindIndex(o => o.Contains(option));
            Assert.That(i, Is.GreaterThanOrEqualTo(0), $"\"{option}\" isn't on the menu; options: {string.Join(" | ", _ui.OptionTexts)}");
            Assert.That(_ui.OptionAsked[i], Is.True, $"\"{option}\" isn't marked as asked");
            Assert.That(_ui.OptionButtons[i].interactable, Is.True, "An asked option must stay clickable");
            UnityEngine.UI.Text label = _ui.OptionButtons[i].GetComponentInChildren<UnityEngine.UI.Text>();
            Assert.That(label.text, Does.Contain(DialogueUi.AskedMark));
            UnityEngine.UI.Text fresh = _ui.OptionButtons.Select((b, n) => (b, n)).Where(x => !_ui.OptionAsked[x.n])
                .Select(x => x.b.GetComponentInChildren<UnityEngine.UI.Text>()).FirstOrDefault();
            if (fresh != null) Assert.That(label.color.grayscale, Is.LessThan(fresh.color.grayscale), "Asked isn't dimmer than new");
        }

        /// <summary>Exactly one entry has a marker: the line that recorded <paramref name="clueId"/>, linking to its topic and that line (#29).</summary>
        private void AssertMarkers(ConversationHistoryView view, string line, string clueId)
        {
            var marked = view.Entries.Select((e, i) => (e, i)).Where(x => x.e.MarkerTopicIds.Count > 0).ToList();
            Assert.That(marked.Count, Is.EqualTo(1), "Markers on lines that recorded nothing: " + string.Join(" | ", marked.Select(x => view.Lines[x.i])));
            Assert.That(view.Lines[marked[0].i], Is.EqualTo(line));
            Assert.That(marked[0].e.MarkerTopicIds, Is.EqualTo(new[] { _case.Definition.TopicOf(clueId).Id }));
            Assert.That(marked[0].e.Notes[0].LineIds, Is.EqualTo(new[] { clueId }));
        }

        /// <summary>Asks Mira how she is and why, up to the line after her account (the finding, if there is one).</summary>
        private IEnumerator TellLostTime(bool expectFinding = true)
        {
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            yield return Choose("Are you well");
            yield return UntilOptions();
            yield return Choose("Did something happen");
            yield return UntilLine(() => _ui.LineText.StartsWith("I don't remember"));
            Assert.That(_ui.Transcript, Has.Some.Contains(ClueFacts.Resolve("{time:last_bell}", _case.Definition)), "Her times come from the case");
            _ui.Advance();
            if (expectFinding) yield return UntilLine(() => _ui.LineText.StartsWith("[Medicine]"));
            else yield return UntilOptions();
        }

        private IEnumerator Talk(string npc)
        {
            Interactable target = Find(npc);
            _interactor.CancelAndDismiss();
            yield return Until(() => !_dialogue.IsRunning, 5f, "The last conversation didn't end");
            Assert.That(_interactor.Interact(target), Is.True, $"Couldn't start walking to {npc}");
            yield return Until(() => _dialogue.IsRunning && (_ui.IsWaitingOnLine || _ui.IsWaitingOnOptions), 25f, $"Talking to {npc} never started dialogue");
        }

        /// <summary>Continues through lines until options come up.</summary>
        private IEnumerator UntilOptions()
        {
            float deadline = Time.time + 10f;
            while (!_ui.IsWaitingOnOptions)
            {
                Assert.That(Time.time, Is.LessThan(deadline), $"No options came up; last line: \"{_ui.LineText}\"");
                Assert.That(_dialogue.IsRunning, Is.True, "The conversation ended before any options");
                if (_ui.IsWaitingOnLine) _ui.Advance();
                yield return null;
            }
        }

        /// <summary>Continues through lines until one matches. Fails if options come up first.</summary>
        private IEnumerator UntilLine(Func<bool> match)
        {
            float deadline = Time.time + 10f;
            while (!(_ui.IsWaitingOnLine && match()))
            {
                Assert.That(Time.time, Is.LessThan(deadline), $"The line never came; last line: \"{_ui.LineText}\"");
                Assert.That(_ui.IsWaitingOnOptions, Is.False, $"Reached options first; transcript:\n{string.Join("\n", _ui.Transcript)}");
                if (_ui.IsWaitingOnLine) _ui.Advance();
                yield return null;
            }
        }

        private IEnumerator Choose(string text)
        {
            Assert.That(_ui.Choose(text), Is.True, $"No option with \"{text}\"; options: {string.Join(" | ", _ui.OptionTexts)}");
            yield return Until(() => !_ui.IsWaitingOnOptions, 5f, "The choice wasn't taken");
        }

        private IEnumerator UntilEnded()
        {
            float deadline = Time.time + 10f;
            while (_dialogue.IsRunning)
            {
                Assert.That(Time.time, Is.LessThan(deadline), "The conversation didn't end");
                if (_ui.IsWaitingOnLine) _ui.Advance();
                yield return null;
            }

            yield return new WaitForSeconds(1f); // let the person turn back
        }

        private static IEnumerator Until(Func<bool> condition, float seconds, string message)
        {
            float deadline = Time.time + seconds;
            while (!condition() && Time.time < deadline) yield return null;
            Assert.That(condition(), Is.True, message);
        }

        private static Interactable Find(string name)
        {
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == name) return it;
            Assert.Fail($"No interactable named '{name}' in the scene");
            return null;
        }
    }
}
