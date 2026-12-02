using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;

namespace RpgGame.Tests.EditMode
{
    /// <summary>Dialogue history, asked questions and stable menu order (owner, PR #23), without a scene.</summary>
    public class ConversationLogTests
    {
        private static List<string> Shown(ConversationLog log, string person, string[] ids, string last = "bye")
        {
            List<int> order = log.MenuOrder(person, ids, ids.Select(i => i == last).ToList());
            return order.Select(i => ids[i]).ToList();
        }

        [Test]
        public void TheClosingOption_IsAlwaysLast()
        {
            var log = new ConversationLog();
            Assert.That(Shown(log, "Mira", new[] { "bye", "a", "b" }), Is.EqualTo(new[] { "a", "b", "bye" }));
        }

        [Test]
        public void ANewlyUnlockedQuestion_IsAddedAfterTheOthers_NeverInBetween()
        {
            var log = new ConversationLog();
            Assert.That(Shown(log, "Mira", new[] { "a", "c", "bye" }), Is.EqualTo(new[] { "a", "c", "bye" }));
            // "b" sits between a and c in the script, but it's new: the menu the player knows doesn't move.
            Assert.That(Shown(log, "Mira", new[] { "a", "b", "c", "bye" }), Is.EqualTo(new[] { "a", "c", "b", "bye" }));
            Assert.That(Shown(log, "Mira", new[] { "a", "b", "c", "bye" }), Is.EqualTo(new[] { "a", "c", "b", "bye" }), "Stable next time too");
        }

        [Test]
        public void AQuestionThatDisappears_LeavesTheRestInOrder()
        {
            var log = new ConversationLog();
            Shown(log, "Hollen", new[] { "a", "b", "c", "bye" });
            Assert.That(Shown(log, "Hollen", new[] { "a", "c", "bye" }), Is.EqualTo(new[] { "a", "c", "bye" }));
        }

        [Test]
        public void Asked_IsPerPerson_AndStays()
        {
            var log = new ConversationLog();
            log.MarkAsked("Mira", "line:1");
            Assert.That(log.IsAsked("Mira", "line:1"), Is.True);
            Assert.That(log.IsAsked("Hollen", "line:1"), Is.False);
            Assert.That(log.IsAsked("Mira", "line:2"), Is.False);
            log.MarkAsked("Mira", "line:1");
            Assert.That(log.IsAsked("Mira", "line:1"), Is.True);
        }

        [Test]
        public void History_KeepsEverythingSaid_WithABreakBetweenConversations()
        {
            var log = new ConversationLog();
            log.BeginConversation("Mira");
            log.AddLine("Mira", "Mira", "Hello.");
            log.AddChoice("Mira", "Are you well?");
            log.BeginConversation("Mira");
            log.AddLine("Mira", "Mira", "Back again?");
            log.BeginConversation("Hollen");

            Assert.That(log.History("Mira").Select(e => ConversationHistoryView.Render(e, rich: false)),
                Is.EqualTo(new[] { "Mira: Hello.", "You: Are you well?", "· · ·", "Mira: Back again?" }));
            Assert.That(log.History("Hollen"), Is.Empty, "Starting a talk adds nothing by itself");
            Assert.That(log.People, Is.EqualTo(new[] { "Mira", "Hollen" }));
        }

        [Test]
        public void AClue_IsMarkedOnTheLineJustSaid_Once()
        {
            var log = new ConversationLog();
            log.AddLine("Mira", "Mira", "It's foolish.");
            log.AddLine("Mira", "Mira", "I don't remember anything in between.");
            log.MarkClue("Mira", "mira_lost_time");
            log.MarkClue("Mira", "mira_lost_time");

            IReadOnlyList<ConversationEntry> h = log.History("Mira");
            Assert.That(h[0].ClueIds, Is.Empty);
            Assert.That(h[1].ClueIds, Is.EqualTo(new[] { "mira_lost_time" }));
        }

        [Test]
        public void AClue_RightAfterABreak_MarksNothingFromTheLastConversation()
        {
            var log = new ConversationLog();
            log.AddLine("Mira", "Mira", "Hello.");
            log.BeginConversation("Mira");
            log.MarkClue("Mira", "x");
            Assert.That(log.History("Mira")[0].ClueIds, Is.Empty);
        }
    }
}
