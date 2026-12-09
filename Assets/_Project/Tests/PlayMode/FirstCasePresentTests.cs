using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// Presenting journal topics (#24, #29) to Mira and Hollen, in the real FirstCase scene: dragging an entry (the whole
    /// entry is the handle, owner PR #40) onto the dialogue window starts the person's reaction; contradictions are recorded once, as
    /// observations; irrelevant entries get fallbacks and, several in a row, end the talk (you can come back).
    /// </summary>
    public partial class FirstCaseDialogueTests
    {
        private const string HollenFallback1 = "And what has that to do with me?";
        private const string HollenFallback2 = "I don't see what you want me to say to that.";
        private const string ToldYouWhatIKnow = "I've told you what I know";

        [UnityTest, Timeout(60000)]
        public IEnumerator DraggingAnEntry_StartsTheReaction_AndMarksTheEntryAsShown()
        {
            _case.Notice(_case.Definition.FindClue("brazier_papers"));
            _journal.Open();
            yield return null;
            Assert.That(_journal.Entry("brazier_papers").HasPresentTarget, Is.False, "Presentable with nobody to present to");

            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            yield return null; // the journal follows the dialogue's state
            JournalEntryView entry = _journal.Entry("brazier_papers");
            Assert.That(entry.HasPresentTarget && entry.CanPresent, Is.True, "Not presentable while Hollen's questions are up");
            Assert.That(entry.DragSource.Background.color, Is.EqualTo(PresentDragSource.HandleColor), "The entry doesn't look draggable");
            Assert.That(entry.IsMarkedPresented, Is.False);
            Assert.That(entry.GetComponentsInChildren<UnityEngine.UI.Button>(true), Is.Empty, "A journal entry still has a button to click by mistake");

            Assert.That(DragOntoDialogue(entry.DragSource, Centre((RectTransform)entry.transform)), Is.True, "The drop didn't present the entry");
            yield return UntilReactionStarts();
            yield return UntilLine(() => _ui.Speaker == "Hollen" && _ui.LineText.Contains("going through the ashes"));
            Assert.That(_ui.History.Lines, Does.Contain("You: " + DialogueUi.PresentedPrefix + "The papers in the brazier"), "Presenting isn't in the history");
            yield return null;
            Assert.That(_journal.Entry("brazier_papers").CanPresent, Is.False, "Presentable while he is still talking");

            yield return UntilOptions();
            yield return null;
            entry = _journal.Entry("brazier_papers");
            Assert.That(entry.IsMarkedPresented, Is.True, "Not marked as shown to Hollen");
            Assert.That(entry.Title, Does.Contain(JournalEntryView.PresentedMark));
            Assert.That(entry.CanPresent, Is.True, "A shown entry can be shown again");

            yield return Choose("That's all for now");
            yield return UntilEnded();
            Assert.That(_journal.Entry("brazier_papers").HasPresentTarget, Is.False, "Still presentable after the talk");
            Assert.That(_journal.Entry("brazier_papers").DragSource.Background.color.a, Is.Zero, "Still looks draggable after the talk");
            Assert.That(_journal.Entry("brazier_papers").Title, Does.Not.Contain(JournalEntryView.PresentedMark), "(shown) with nobody to show to");

            // To someone else, it hasn't been shown.
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            yield return null;
            Assert.That(_journal.Entry("brazier_papers").IsMarkedPresented, Is.False, "Shown to Hollen counted for Mira");
        }

        /// <summary>A real drop: the pointer is released over the dialogue window, found by the UI raycast, with the journal open.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator DraggingAnEntry_OntoTheDialogueWindow_StartsTheReaction()
        {
            _case.Notice(_case.Definition.FindClue("picked_hairbrush"));
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            _journal.Open();
            yield return null;
            yield return null;

            PresentDragSource source = _journal.Entry("hairbrush").DragSource;
            Assert.That(source, Is.Not.Null, "Journal entries can't be dragged");
            Assert.That(DragOntoDialogue(source, RectTransformUtility.WorldToScreenPoint(null, source.transform.position)), Is.True,
                "The drop didn't present the entry");
            yield return UntilReactionStarts();

            yield return UntilLine(() => _ui.Speaker == "Mira" && _ui.LineText.StartsWith("His brush?"));
            Assert.That(_ui.History.Lines, Does.Contain("You: " + DialogueUi.PresentedPrefix + "Aldric's hairbrush"));
        }

        /// <summary>
        /// Owner (PR #40): the whole note is the handle. A pointer anywhere on the entry (its title, its lines, the margin
        /// around them) lands on the entry's drag handle, and a drag started there presents it; a click without a drag
        /// does nothing to the conversation.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator ADragStartedAnywhereOnTheEntry_PresentsIt_AndAClickDoesNothing()
        {
            _case.Notice(_case.Definition.FindClue("picked_hairbrush"));
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            _journal.Open();
            yield return null;
            yield return null;

            JournalEntryView entry = _journal.Entry("hairbrush");
            var row = (RectTransform)entry.transform;
            Vector3[] c = new Vector3[4];
            row.GetWorldCorners(c); // overlay canvas: world is screen
            var title = (RectTransform)entry.GetComponentsInChildren<UnityEngine.UI.Text>().First(t => t.name == "Title").transform;
            var body = (RectTransform)entry.GetComponentsInChildren<UnityEngine.UI.Text>().First(t => t.name == "Body").transform;
            var points = new Dictionary<string, Vector2>
            {
                ["the title"] = Centre(title),
                ["the lines"] = Centre(body),
                ["the left margin"] = new Vector2(c[0].x + 3f, (c[0].y + c[1].y) / 2f),
                ["the bottom right corner"] = new Vector2(c[2].x - 3f, c[0].y + 3f),
            };

            // Every point lands on the entry's handle: the UI raycast's first hit is the entry or inside it, and its drag
            // goes to the entry's PresentDragSource.
            foreach (KeyValuePair<string, Vector2> p in points)
            {
                var data = new PointerEventData(EventSystem.current) { position = p.Value };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(data, hits);
                if (hits.Count == 0)
                {
                    // Batch mode without graphics may have no screen to raycast against: then check what the raycast would
                    // find, the entry's own background covering its whole rect.
                    Assert.That(Screen.width * Screen.height, Is.LessThan(64 * 64), $"Nothing under {p.Key} on a {Screen.width}x{Screen.height} screen");
                    Assert.That(entry.DragSource.Background.raycastTarget && entry.DragSource.Background.rectTransform == row, Is.True,
                        "The entry has no background over its whole rect for the pointer to hit");
                    continue;
                }

                GameObject handler = ExecuteEvents.GetEventHandler<IBeginDragHandler>(hits[0].gameObject);
                Assert.That(handler, Is.SameAs(entry.DragSource.gameObject), $"A drag on {p.Key} ({hits[0].gameObject.name}) doesn't drag the entry");
            }

            // A click on the entry does nothing to the conversation.
            var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = points["the lines"] };
            ExecuteEvents.ExecuteHierarchy(entry.gameObject, click, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(entry.gameObject, click, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(entry.gameObject, click, ExecuteEvents.pointerClickHandler);
            yield return null;
            yield return null;
            Assert.That(_ui.IsWaitingOnOptions, Is.True, "A click on the entry changed the conversation");
            Assert.That(entry.IsMarkedPresented, Is.False, "A click on the entry presented it");

            // A drag from the bottom right corner, the farthest from the text, presents it.
            Assert.That(DragOntoDialogue(entry.DragSource, points["the bottom right corner"]), Is.True, "A drag from the entry's corner didn't present it");
            yield return UntilReactionStarts();
            yield return UntilLine(() => _ui.Speaker == "Mira" && _ui.LineText.StartsWith("His brush?"));
        }

        /// <summary>
        /// Drags <paramref name="source"/> from <paramref name="from"/> and drops it where the UI raycast finds the dialogue
        /// window; whether the drop presented it.
        /// </summary>
        private bool DragOntoDialogue(PresentDragSource source, Vector2 from)
        {
            var panel = (RectTransform)_ui.GetComponentInChildren<PresentDropTarget>(true).transform;
            Vector3[] corners = new Vector3[4];
            panel.GetWorldCorners(corners); // overlay canvas: world is screen
            Vector2 over = Vector2.Lerp(corners[1], corners[2], 0.75f) + new Vector2(0f, -(corners[1].y - corners[0].y) * 0.3f);

            var data = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left, position = from, pressPosition = from, pointerDrag = source.gameObject,
            };
            ExecuteEvents.Execute(source.gameObject, data, ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.Execute(source.gameObject, data, ExecuteEvents.beginDragHandler);
            Assert.That(source.IsPresenting, Is.True, "The drag didn't start presenting");
            data.position = over;
            ExecuteEvents.Execute(source.gameObject, data, ExecuteEvents.dragHandler);

            // Drop where the UI raycast says the pointer is. Batch mode without graphics may have no real screen to
            // raycast against; then drop on the history inside the window, which still bubbles up to it.
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            GameObject under;
            if (hits.Count > 0)
            {
                under = hits[0].gameObject;
                Assert.That(under.transform.IsChildOf(panel), Is.True, $"The dialogue window isn't what's under the pointer at {over}: {under.name}");
            }
            else
            {
                Assert.That(Screen.width * Screen.height, Is.LessThan(64 * 64), $"Nothing under {over} on a {Screen.width}x{Screen.height} screen");
                under = _ui.History.Entries.Last().gameObject;
            }

            ExecuteEvents.ExecuteHierarchy(under, data, ExecuteEvents.dropHandler);
            ExecuteEvents.Execute(source.gameObject, data, ExecuteEvents.endDragHandler);
            return _ui.GetComponentInChildren<PresentDropTarget>(true).LastDropPresented;
        }

        private static Vector2 Centre(RectTransform rect)
        {
            Vector3[] c = new Vector3[4];
            rect.GetWorldCorners(c); // overlay canvas: world is screen
            return (c[0] + c[2]) / 2f;
        }

        /// <summary>
        /// Mira's word to Hollen: he denies it, and the journal gets the two accounts side by side, once, with the facts
        /// from the data and no verdict. Presenting it again replays his reaction and records nothing new.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator AnAuthoredPair_RecordsTheContradictionOnce_AsAnObservation()
        {
            ClueDefinition contradiction = _case.Definition.FindClue("contradiction_heart");
            int found = 0;
            _case.State.OnClueFound += c => { if (c == contradiction) found++; };
            _case.Notice(_case.Definition.FindClue("mira_heart_drops"));
            string ox = ClueFacts.Resolve("{hollen_on_heart}", _case.Definition);
            string asked = ClueFacts.Resolve("{asked_after}", _case.Definition);

            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            yield return PresentEntry("aldric_heart");
            yield return UntilLine(() => _ui.Speaker == "Hollen" && _ui.LineText.Contains(ox));
            string denial = "Hollen: " + _ui.LineText;
            yield return UntilOptions();

            Assert.That(_case.State.HasClue("hollen_heart") && _case.State.HasClue(contradiction), Is.True);
            Assert.That(found, Is.EqualTo(1));
            string text = _journal.LineText("contradiction_heart");
            Assert.That(text, Does.Contain("Hollen said").And.Contain(ox).And.Contain("Mira said").And.Contain(asked));
            Assert.That(text, Does.Not.Match(@"(?i)\b(lie|lied|lying|liar|false|untrue|guilty)\b"), "The journal gave a verdict");
            ConversationEntryView marked = _ui.History.Entries.Last(e => e.MarkerTopicIds.Count > 0);
            Assert.That(_ui.History.Lines[_ui.History.Entries.ToList().IndexOf(marked)], Is.EqualTo(denial));
            Assert.That(marked.MarkerTopicIds, Is.EqualTo(new[] { "aldric_heart" }), "One marker on his denial, for the one topic (#29)");
            Assert.That(marked.Notes[0].LineIds, Is.EqualTo(new[] { "hollen_heart", "contradiction_heart" }), "...highlighting both lines");
            Assert.That(_journal.Entries.Count(e => e.TopicId == "aldric_heart"), Is.EqualTo(1), "One entry per subject");

            yield return PresentEntry("aldric_heart");
            yield return UntilOptions();
            Assert.That(found, Is.EqualTo(1), "The contradiction was recorded twice");
            Assert.That(_case.State.FoundClues.Count(c => c == contradiction), Is.EqualTo(1));
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator IrrelevantEntries_GetFallbacks_SeveralInARowEndTheTalk_AndYouCanComeBack()
        {
            _case.Notice(_case.Definition.FindClue("stopped_clock"));
            _case.Notice(_case.Definition.FindClue("brazier_papers"));
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            int clues = _case.State.FoundClues.Count;

            yield return PresentEntry("wall_clock");
            yield return UntilLine(() => _ui.Speaker == "Hollen");
            Assert.That(_ui.LineText, Is.EqualTo(HollenFallback1));
            yield return UntilOptions();
            yield return PresentEntry("wall_clock");
            yield return UntilLine(() => _ui.Speaker == "Hollen");
            Assert.That(_ui.LineText, Is.EqualTo(HollenFallback2));
            yield return UntilOptions();
            Assert.That(_dialogue.IsRunning, Is.True, "Two irrelevant entries ended the talk");

            yield return PresentEntry("wall_clock");
            yield return UntilLine(() => _ui.Speaker == "Hollen");
            Assert.That(_ui.LineText, Does.StartWith(ToldYouWhatIKnow));
            yield return UntilEnded();
            Assert.That(_ui.IsOpen, Is.False, "The talk didn't end after three irrelevant entries in a row");
            Assert.That(_case.State.FoundClues.Count, Is.EqualTo(clues), "A fallback recorded something");

            // Come back: he talks again, with his patience back.
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            yield return PresentEntry("wall_clock");
            yield return UntilLine(() => _ui.Speaker == "Hollen");
            Assert.That(_ui.LineText, Is.EqualTo(HollenFallback1), "Patience wasn't restored for the new conversation");
            yield return UntilOptions();

            // Something that concerns him resets it too.
            yield return PresentEntry("brazier_papers");
            yield return UntilOptions();
            yield return PresentEntry("wall_clock");
            yield return UntilLine(() => _ui.Speaker == "Hollen");
            Assert.That(_ui.LineText, Is.EqualTo(HollenFallback1), "A relevant entry should reset his patience");
        }

        /// <summary>#24: presenting replaces the questions clues used to unlock. With every clue found, none of them show.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator TheRemovedClueGatedQuestions_NoLongerAppear()
        {
            foreach (ClueDefinition c in _case.Definition.Clues) _case.State.TryGrant(c, _case.Skills);
            Assert.That(_case.State.HasClue("chalk_circle") && _case.State.HasClue("brazier_papers") && _case.State.HasClue("heart_tonic"), Is.True);

            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            foreach (string gone in new[] { "heart drops", "hairbrush", "chalk circle", "shelf", "Present an entry" })
                Assert.That(_ui.OptionTexts, Has.None.Contains(gone), $"Mira still offers \"{gone}\"");
            yield return Choose("That's all for now");
            yield return UntilEnded();

            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            foreach (string gone in new[] { "chalk dust", "loan note", "Present an entry" })
                Assert.That(_ui.OptionTexts, Has.None.Contains(gone), $"Hollen still offers \"{gone}\"");
            Assert.That(_ui.OptionTexts, Has.Some.Contains("Where were you"), "Ordinary questions stay");
        }

        /// <summary>
        /// Owner (PR #25): "Did you know about his heart?" is an ordinary question from the start. His answer isn't
        /// journaled; presenting Mira's word later records it and the contradiction.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator HollensHeartQuestion_IsOrdinary_AndItsAnswerIsNotJournaled()
        {
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            Assert.That(_case.State.FoundClues, Is.Empty);
            yield return Choose("Did you know about his heart?");
            string ox = ClueFacts.Resolve("{hollen_on_heart}", _case.Definition);
            yield return UntilLine(() => _ui.Speaker == "Hollen" && _ui.LineText.Contains(ox));
            yield return UntilOptions();
            Assert.That(_case.State.HasClue("hollen_heart"), Is.False, "His answer to an ordinary question was journaled");
            Assert.That(_ui.History.Entries.All(e => e.MarkerTopicIds.Count == 0), Is.True);

            _case.Notice(_case.Definition.FindClue("mira_heart_drops"));
            yield return PresentEntry("aldric_heart");
            yield return UntilOptions();
            Assert.That(_case.State.HasClue("hollen_heart") && _case.State.HasClue("contradiction_heart"), Is.True);
        }

        /// <summary>
        /// The visibility check (owner report on PR #23) for a reaction: presented from the journal, with the journal open
        /// beside the dialogue, the line said is fully on screen, unmasked, and not under the journal.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator AReaction_IsVisibleOnScreen_WithTheJournalOpen([Values(1280, 1920, 800)] int width)
        {
            int height = width * 9 / 16;
            Camera cam = Camera.main;
            RenderTexture rt = EmulateScreen(width, height);
            try
            {
                _case.Notice(_case.Definition.FindClue("brazier_papers"));
                yield return Talk("NPC_Hollen");
                yield return UntilOptions();
                _journal.Open();
                yield return null;
                Assert.That(_journal.Present("brazier_papers"), Is.True);
                yield return UntilReactionStarts();
                yield return UntilLine(() => _ui.Speaker == "Hollen" && _ui.LineText.Contains("going through the ashes"));
                yield return null; // layout settles
                yield return null;
                AssertLineVisible(cam, width, height);

                Rect line = _toScreen(_ui.History.Entries.Last().GetComponentInChildren<UnityEngine.UI.Text>().rectTransform);
                Rect panel = _journalToScreen(JournalPanel());
                Assert.That(panel.Overlaps(line), Is.False, $"The journal {panel} covers the line {line} at {width}x{height}");
            }
            finally
            {
                EndEmulation(rt);
            }
        }

        /// <summary>
        /// The owner's bug (#29): presenting the boot dust used to add Hollen's tailor's-chalk statement and the
        /// side-by-side entry as two entries at once. Now they are lines of "The dust on Hollen's boots": one entry,
        /// one "Journal updated" notification.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator PresentingTheBootDust_AddsLinesToOneTopic_WithOneNotification()
        {
            _case.Notice(_case.Definition.FindClue("chalk_dust_boots"));
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            yield return Until(() => !_journal.IsNotificationVisible, 8f, "The notification for the dust never went away");
            int notifications = _journal.NotificationCount;
            int entries = _case.State.FoundTopics().Count;

            yield return PresentEntry("dust_boots");
            yield return UntilLine(() => _ui.Speaker == "Hollen" && _ui.LineText.Contains("waxy"));
            yield return UntilOptions();
            yield return null; // the notification is shown at the end of the frame

            Assert.That(_case.State.HasClue("hollen_tailors_chalk") && _case.State.HasClue("contradiction_chalk"), Is.True);
            Assert.That(_journal.NotificationCount - notifications, Is.EqualTo(1), "Presenting the dust showed more than one notification");
            Assert.That(_journal.NotificationText, Is.EqualTo("Journal updated: The dust on Hollen's boots"));
            Assert.That(_case.State.FoundTopics().Count, Is.EqualTo(entries), "Presenting the dust opened another entry");
            _journal.Open();
            JournalEntryView dust = _journal.Entry("dust_boots");
            Assert.That(dust.Lines.Select(l => l.Kind), Is.EqualTo(new[]
                { JournalLineKind.Observation, JournalLineKind.SkillFinding, JournalLineKind.Statement, JournalLineKind.Contradiction }),
                "The dust (with its Arcane Sense reading), his statement, then both side by side");
            Assert.That(dust.Body, Does.Contain(ClueText.SideBySideLabel));
        }

        /// <summary>
        /// #29: a reaction may depend on which lines the presented topic has. "Aldric's heart" with only the drops in it
        /// gets Mira talking about the drops; once Hollen's word is a line of it, she answers him.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator PresentingATopic_TheReactionDependsOnItsLines()
        {
            _case.Notice(_case.Definition.FindClue("heart_tonic"));
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            yield return PresentEntry("aldric_heart");
            yield return UntilLine(() => _ui.Speaker == "Mira");
            Assert.That(_ui.LineText, Does.StartWith("His drops, yes."), "Only the drops: she should talk about the drops");
            yield return UntilOptions();
            yield return Choose("Who else knew about his heart?"); // her follow-up menu; this one has an answer
            yield return UntilOptions();

            _case.Notice(_case.Definition.FindClue("hollen_heart"));
            yield return PresentEntry("aldric_heart");
            yield return UntilLine(() => _ui.Speaker == "Mira");
            Assert.That(_ui.LineText, Does.StartWith("Master Hollen said that?"), "With Hollen's word in the topic, she should answer him");
            yield return UntilOptions();
            Assert.That(_case.State.HasClue("contradiction_heart"), Is.True);
        }

        // ---------- helpers ----------

        private RectTransform JournalPanel() =>
            (RectTransform)_journal.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "JournalPanel");

        /// <summary>Presents an entry the way a drop does, and waits for the reaction to start.</summary>
        private IEnumerator PresentEntry(string topicId)
        {
            Assert.That(_ui.CanPresent, Is.True, "Can't present now; options: " + string.Join(" | ", _ui.OptionTexts));
            Assert.That(_ui.Present(topicId), Is.True, $"Presenting '{topicId}' was refused");
            yield return UntilReactionStarts();
        }

        /// <summary>The menu closes once the presented entry was taken (the next frame).</summary>
        private IEnumerator UntilReactionStarts() =>
            Until(() => !_ui.IsWaitingOnOptions, 5f, "The reaction didn't start");
    }
}
