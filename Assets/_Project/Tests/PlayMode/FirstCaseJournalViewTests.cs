using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// Owner findings on PR #25: one marker per recorded clue, the Conversations tab keeps its place, and the debug
    /// view of ids.
    /// </summary>
    public partial class FirstCaseDialogueTests
    {
        /// <summary>
        /// One recorded clue gives exactly one "noted" marker, in the dialogue window and on the journal's
        /// Conversations tab, also while talking, when the tab adds a Present button beside it (that button was a
        /// copy of the marker that kept the marker's label: two "noted" markers for one clue).
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator OneRecordedClue_GivesExactlyOneMarker_InBothHistories()
        {
            yield return TellLostTime(expectFinding: false);
            yield return UntilOptions();
            AssertOneMarkerPerClue(_ui.History, "the dialogue window");

            _journal.ShowPerson("Mira"); // while still talking: the tab adds Present buttons
            yield return Settle();
            ConversationHistoryView tab = _journal.ConversationHistory;
            AssertOneMarkerPerClue(tab, "the Conversations tab");
            ConversationEntryView marked = tab.Entries.Single(e => e.MarkerTopicIds.Count > 0);
            Assert.That(marked.PresentButtons.Count, Is.EqualTo(1));
            Assert.That(marked.LinkLabels(), Is.EqualTo(new[] { ConversationHistoryView.MarkerLabel, ConversationEntryView.PresentLabel }),
                "The marker and the Present button must read differently");
        }

        /// <summary>
        /// The Conversations tab stays where the player left it (per person): after following a link to a clue, after
        /// switching tabs, after closing the journal, and while new lines arrive. Only the live dialogue window follows
        /// the newest line.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator TheConversationsTab_KeepsItsPlace_WhenYouFollowALinkAndComeBack()
        {
            yield return TellLostTime(expectFinding: false);
            yield return FillMiraHistory(minLines: 60);
            yield return Choose("That's all for now");
            yield return UntilEnded();

            _journal.ShowPerson("Mira");
            yield return Settle();
            ConversationHistoryView tab = _journal.ConversationHistory;
            Assert.That(tab.IsLive, Is.False, "The journal's history must not be the live kind");
            Assert.That(tab.IsShowingNewest, Is.True, "First shown, it starts at the newest line");
            tab.Scroll.verticalNormalizedPosition = 0.5f; // the player scrolls to the middle
            yield return Settle();
            float middle = tab.ScrollOffset;
            Assert.That(middle, Is.GreaterThan(50f), "Not scrolled away from the top");
            Assert.That(tab.IsShowingNewest, Is.False);

            Assert.That(tab.Entries.First(e => e.MarkerTopicIds.Count > 0).ClickMarker("mira_night_before_last"), Is.True);
            yield return Settle();
            Assert.That(_journal.ActiveTab, Is.EqualTo(JournalUi.Tab.Notes), "The link should show the Notes tab");
            _journal.ShowTab(JournalUi.Tab.Conversations);
            yield return Settle();
            Assert.That(tab.ScrollOffset, Is.EqualTo(middle).Within(1f), "Coming back from a link lost the place");

            _journal.ShowTab(JournalUi.Tab.Notes);
            yield return Settle();
            _journal.ShowTab(JournalUi.Tab.Conversations);
            yield return Settle();
            Assert.That(tab.ScrollOffset, Is.EqualTo(middle).Within(1f), "Switching tabs lost the place");

            _journal.Close();
            yield return Settle();
            _journal.Open();
            yield return Settle();
            Assert.That(tab.ScrollOffset, Is.EqualTo(middle).Within(1f), "Closing the journal lost the place");

            // New lines with Mira while the tab is open: it stays put; the dialogue window follows them.
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            yield return Settle();
            Assert.That(_journal.IsOpen && _journal.ActiveTab == JournalUi.Tab.Conversations, Is.True);
            Assert.That(tab.ScrollOffset, Is.EqualTo(middle).Within(1f), "New lines moved the Conversations tab");
            Assert.That(_ui.History.IsShowingNewest, Is.True, "The live dialogue window should show the newest line");
        }

        /// <summary>
        /// Debug view (owner, PR #25): ids are hidden by default; toggled on (F3, or the debug panel), the journal, the
        /// Conversations tab and the dialogue history show the ids of entries and lines, and each link shows the id it
        /// leads to. Toggled off, they're gone again.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Ids_AreHiddenByDefault_AndShownWhenToggled()
        {
            Assert.That(DebugIds.Visible, Is.False, "Ids must be hidden by default");
            _case.Notice(_case.Definition.FindClue("brazier_papers"));
            yield return TellLostTime(expectFinding: false);
            yield return UntilOptions();
            _journal.ShowPerson("Mira");
            yield return Settle();

            AssertIds(shown: false);
            _debugSkills.ToggleIds();
            yield return Settle();
            Assert.That(DebugIds.Visible, Is.True);
            AssertIds(shown: true);
            _debugSkills.ToggleIds();
            yield return Settle();
            AssertIds(shown: false);
        }

        private void AssertIds(bool shown)
        {
            string state = shown ? "with the debug view on" : "with the debug view off";
            _journal.ShowTab(JournalUi.Tab.Notes);
            JournalEntryView papers = _journal.Entry("brazier_papers");
            Assert.That(papers.Title.Contains("[brazier_papers]"), Is.EqualTo(shown), $"Journal entry id {state}: \"{papers.Title}\"");
            Assert.That(papers.PresentLabelText.Contains("→ brazier_papers"), Is.EqualTo(shown), $"Present target {state}");
            // Owner (PR #25): ids at the size of the text around them, never shrunk.
            Assert.That(papers.Title, Does.Not.Contain("<size"), "The entry's id is drawn at another size than its title");
            if (shown) Assert.That(papers.Title, Does.Match(@"^<color=[^>]+>\[brazier_papers\]</color> The papers in the brazier$"), "The id is a bracketed prefix");
            // #29: each line shows its id too, the same way
            Assert.That(papers.Body.Contains("[brazier_papers]</color> "), Is.EqualTo(shown), $"Line id {state}: \"{papers.Body}\"");
            JournalEntryView lostMinutes = _journal.Entry("mira_night_before_last");
            Assert.That(lostMinutes.Title.Contains("[mira_night_before_last]") && lostMinutes.Body.Contains("[mira_lost_time]"), Is.EqualTo(shown),
                $"Topic and line ids {state}: \"{lostMinutes.Title}\" / \"{lostMinutes.Body}\"");
            Assert.That(papers.Body, Does.Not.Contain("<size"), "A line's id is drawn at another size than the line");

            _journal.ShowPerson("Mira");
            foreach ((ConversationHistoryView view, string where) in new[] { (_ui.History, "dialogue window"), (_journal.ConversationHistory, "Conversations tab") })
            {
                string[] texts = view.Entries.Select(e => e.Text).ToArray();
                Assert.That(texts.Any(t => t.Contains("[line:")), Is.EqualTo(shown), $"Line ids in the {where} {state}");
                Assert.That(texts.Any(t => t.Contains("You:") && t.Contains("[line:")), Is.EqualTo(shown), $"Choice ids in the {where} {state}");
                Assert.That(texts.Any(t => t.Contains("<size")), Is.False, $"A line's id is drawn at another size than the line in the {where}");
                ConversationEntryView marked = view.Entries.Single(e => e.MarkerTopicIds.Count > 0);
                string label = marked.LinkLabels().First();
                Assert.That(label, shown ? Is.EqualTo(ConversationHistoryView.MarkerLabel + " → mira_night_before_last/mira_lost_time") : Is.EqualTo(ConversationHistoryView.MarkerLabel),
                    $"The link's target in the {where} {state}");
                Assert.That(view.Lines.Any(l => l.Contains("[")), Is.False, "Plain lines must never carry ids");
            }
        }

        private static void AssertOneMarkerPerClue(ConversationHistoryView view, string where)
        {
            int markers = 0;
            foreach (ConversationEntryView e in view.Entries)
            {
                int noted = e.LinkLabels().Count(l => l.StartsWith(ConversationHistoryView.MarkerLabel));
                Assert.That(noted, Is.EqualTo(e.MarkerTopicIds.Count), $"{where}: {noted} \"noted\" markers for {e.MarkerTopicIds.Count} topic(s) on \"{e.Text}\"");
                Assert.That(e.MarkerTopicIds, Is.Unique, $"{where}: one topic marked twice on \"{e.Text}\"");
                markers += noted;
            }

            Assert.That(markers, Is.EqualTo(1), $"{where}: one clue was recorded, so one marker");
        }
    }
}
