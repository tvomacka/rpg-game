using System.Linq;
using NUnit.Framework;
using RpgGame.Investigation;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// Presenting journal topics to Mira and Hollen (#24, #29, #30) in the first case's real Yarn scripts, without the
    /// scene (#50): who reacts to what, what is recorded (once, as observations), and the fallbacks that end the talk.
    /// Dragging an entry, the history's markers and the journal's notification are checked in the PlayMode
    /// <c>FirstCaseDialogueTests</c>.
    /// </summary>
    public class FirstCasePresentRuleTests
    {
        private HeadlessDialogue _talk;

        [SetUp]
        public void SetUp()
        {
            _talk = new HeadlessDialogue();
            _talk.Skills.SetRank(Skill.Medicine, 0); // as FirstCaseDialogueRuleTests
        }

        [TearDown]
        public void TearDown() => _talk.Dispose();

        private CaseDefinition Case => _talk.Case;
        private CaseState State => _talk.State;
        private string Journal(string clueId) => ClueText.Journal(Case.FindClue(clueId), State);
        private string Fact(string placeholder) => ClueFacts.Resolve(placeholder, Case);
        private void Notice(string clueId) => State.Notice(Case.FindClue(clueId), _talk.Skills); // as inspecting does

        /// <summary>
        /// Looking Hollen over notes the dust and doesn't raise his excuse. Finding the circle no longer adds a question
        /// about the dust (#24): the player presents the circle or the dust, and that is what raises it.
        /// </summary>
        [Test]
        public void HollensChalkDust_IsRaisedByPresenting_NotByAQuestionTheCircleUnlocks()
        {
            _talk.Talk("Hollen");
            var menu = _talk.Options.Select(o => o.Id).ToList();
            _talk.Choose("hollen_ask_look_sensed");
            Assert.That(State.HasClue("chalk_dust_boots"), Is.True);
            Assert.That(Case.TopicOf("chalk_dust_boots").Id, Is.EqualTo("dust_boots"));
            Assert.That(_talk.Said("hollen_tailors_chalk") || State.HasClue("hollen_tailors_chalk"), Is.False, "Looking him over raised his excuse");
            Assert.That(_talk.IsOffered("hollen_ask_alibi"), Is.True);
            _talk.Leave();

            Notice("chalk_circle");
            _talk.Talk("Hollen");
            Assert.That(_talk.Options.Select(o => o.Id), Is.EqualTo(menu), "The circle unlocked a question again");

            _talk.Present("rug");
            Assert.That(_talk.Line("hollen_tailors_chalk").Speaker, Is.EqualTo("Hollen"));
        }

        /// <summary>
        /// Owner (PR #23): the excuse can be caught by observation. Before he says "tailor's chalk" the player has
        /// seen the powder on his boots; right after it he says what tailor's chalk is. Both go in the journal; the
        /// game never says they don't match.
        /// </summary>
        [Test]
        public void HollensTailorsChalk_TheFactsToCatchItAreRightThere()
        {
            string powder = Fact("{powder}"), tailorsChalk = Fact("{tailors_chalk}");
            Notice("chalk_circle");
            _talk.Talk("Hollen");
            _talk.Present("rug");
            var said = _talk.Conversation.ToList();
            int excuse = said.FindIndex(l => l.Id == "line:hollen_tailors_chalk");
            Assert.That(excuse, Is.GreaterThanOrEqualTo(0), "He never gave his excuse");
            Assert.That(said.Take(excuse).Any(l => l.Text.Contains(powder)), Is.True, "The powder was described before the excuse");
            Assert.That(said[excuse + 1].Id, Is.EqualTo("line:hollen_chalk_waxy"), "What tailor's chalk is, right after");
            Assert.That(said[excuse + 1].Text, Does.Contain(tailorsChalk));
            Assert.That(State.HasClue("chalk_dust_boots"), Is.True, "Seeing the dust should note it");

            Assert.That(Journal("chalk_dust_boots"), Does.Contain(powder));
            Assert.That(Journal("chalk_circle"), Does.Contain(powder));
            Assert.That(Journal("hollen_tailors_chalk"), Does.Contain(tailorsChalk));
            foreach (HeadlessDialogue.SaidLine line in said)
                Assert.That(line.Text, Does.Not.Match(@"\b(lie|lied|lying)\b"), "The game called it a lie");
            Assert.That(Journal("contradiction_chalk"), Does.Contain(powder).And.Contain(tailorsChalk), "His words and the dust, side by side");
        }

        /// <summary>
        /// Mira's word to Hollen: he denies it, and the journal gets the two accounts side by side, once, with the facts
        /// from the data and no verdict. Presenting it again replays his reaction and records nothing new.
        /// </summary>
        [Test]
        public void AnAuthoredPair_RecordsTheContradictionOnce_AsAnObservation()
        {
            ClueDefinition contradiction = Case.FindClue("contradiction_heart");
            int found = 0;
            State.OnClueFound += c => { if (c == contradiction) found++; };
            Notice("mira_heart_drops");
            string ox = Fact("{hollen_on_heart}");

            _talk.Talk("Hollen");
            _talk.Present("aldric_heart");
            Assert.That(_talk.Line("hollen_heart_denial").Text, Does.Contain(ox));
            Assert.That(State.HasClue("hollen_heart") && State.HasClue(contradiction), Is.True);
            Assert.That(found, Is.EqualTo(1));
            string text = Journal("contradiction_heart");
            Assert.That(text, Does.Contain(ox).And.Contain(Fact("{asked_after}")));
            Assert.That(text, Does.Not.Match(@"(?i)\b(lie|lied|lying|liar|false|untrue|guilty)\b"), "The journal gave a verdict");
            Assert.That(State.FoundTopics().Count(t => t.Id == "aldric_heart"), Is.EqualTo(1), "One entry per subject");

            _talk.Present("aldric_heart");
            Assert.That(_talk.IsWaitingOnOptions, Is.True);
            Assert.That(found, Is.EqualTo(1), "The contradiction was recorded twice");
            Assert.That(State.FoundClues.Count(c => c == contradiction), Is.EqualTo(1));
        }

        [Test]
        public void IrrelevantEntries_GetFallbacks_SeveralInARowEndTheTalk_AndYouCanComeBack()
        {
            Notice("stopped_clock");
            Notice("brazier_papers");
            _talk.Talk("Hollen");
            int clues = State.FoundClues.Count;

            _talk.Present("wall_clock");
            Assert.That(_talk.Conversation.Last().Id, Is.EqualTo("line:hollen_fallback_1"));
            _talk.Present("wall_clock");
            Assert.That(_talk.Conversation.Last().Id, Is.EqualTo("line:hollen_fallback_2"));
            Assert.That(_talk.IsRunning, Is.True, "Two irrelevant entries ended the talk");

            _talk.Present("wall_clock");
            Assert.That(_talk.Conversation.Last().Id, Is.EqualTo("line:hollen_fallback_end"));
            Assert.That(_talk.IsRunning, Is.False, "The talk didn't end after three irrelevant entries in a row");
            Assert.That(State.FoundClues.Count, Is.EqualTo(clues), "A fallback recorded something");

            // Come back: he talks again, with his patience back.
            _talk.Talk("Hollen");
            _talk.Present("wall_clock");
            Assert.That(_talk.Conversation.Last().Id, Is.EqualTo("line:hollen_fallback_1"), "Patience wasn't restored for the new conversation");

            // Something that concerns him resets it too.
            _talk.Present("brazier_papers");
            _talk.Present("wall_clock");
            Assert.That(_talk.Conversation.Last().Id, Is.EqualTo("line:hollen_fallback_1"), "A relevant entry should reset his patience");
        }

        /// <summary>
        /// #24: presenting replaces the questions clues used to unlock. With every clue found, the menus are the same as
        /// with none. (Untrained, as a skill together with a clue may still unlock an option: Medicine on Mira.)
        /// </summary>
        [Test]
        public void TheRemovedClueGatedQuestions_NoLongerAppear()
        {
            _talk.Skills.SetRank(Skill.ArcaneSense, 0);
            var before = new[] { "Mira", "Hollen" }.ToDictionary(n => n, Menu);

            foreach (ClueDefinition c in Case.Clues) State.TryGrant(c, _talk.Skills);
            Assert.That(State.HasClue("chalk_circle") && State.HasClue("brazier_papers") && State.HasClue("heart_tonic"), Is.True);
            foreach (string person in before.Keys)
                Assert.That(Menu(person), Is.EqualTo(before[person]), $"A clue unlocked an option with {person}");
            Assert.That(before["Hollen"], Does.Contain("line:hollen_ask_alibi"), "Ordinary questions stay");

            string[] Menu(string person)
            {
                _talk.Talk(person);
                string[] ids = _talk.Options.Select(o => o.Id).ToArray();
                _talk.Leave();
                return ids;
            }
        }

        /// <summary>
        /// Owner (PR #25): "Did you know about his heart?" is an ordinary question from the start. His answer isn't
        /// journaled; presenting Mira's word later records it and the contradiction.
        /// </summary>
        [Test]
        public void HollensHeartQuestion_IsOrdinary_AndItsAnswerIsNotJournaled()
        {
            _talk.Talk("Hollen");
            Assert.That(State.FoundClues, Is.Empty);
            _talk.Choose("hollen_ask_heart");
            Assert.That(_talk.Line("hollen_heart_answer").Text, Does.Contain(Fact("{hollen_on_heart}")));
            Assert.That(State.FoundClues, Is.Empty, "His answer to an ordinary question was journaled");

            Notice("mira_heart_drops");
            _talk.Present("aldric_heart");
            Assert.That(State.HasClue("hollen_heart") && State.HasClue("contradiction_heart"), Is.True);
        }

        /// <summary>
        /// #29: a reaction may depend on which lines the presented topic has. "Aldric's heart" with only the drops in it
        /// gets Mira talking about the drops; once Hollen's word is a line of it, she answers him.
        /// </summary>
        [Test]
        public void PresentingATopic_TheReactionDependsOnItsLines()
        {
            Notice("heart_tonic");
            _talk.Talk("Mira");
            _talk.Present("aldric_heart");
            Assert.That(_talk.Said("mira_present_drops"), Is.True, "Only the drops: she should talk about the drops");
            _talk.Choose("mira_ask_who_else_knew"); // her follow-up menu; this one has an answer

            Notice("hollen_heart");
            _talk.Present("aldric_heart");
            Assert.That(_talk.Said("mira_present_hollens_word"), Is.True, "With Hollen's word in the topic, she should answer him");
            Assert.That(State.HasClue("contradiction_heart"), Is.True);
        }

        /// <summary>Presenting "The rug" (only looked at) to Mira: she beat it and laid it straight. Noted under "The rug".</summary>
        [Test]
        public void PresentingTheRugToMira_SheSaysSheBeatItAndLaidItStraight()
        {
            Notice("rug_askew"); // as looking at the rug does
            string when = Fact("{rug_beaten}");
            _talk.Talk("Mira");
            _talk.Present("rug");
            Assert.That(_talk.Line("mira_present_rug").Text, Does.Contain(when));
            Assert.That(_talk.Said("mira_present_circle"), Is.False, "She spoke of a circle nobody has found");
            Assert.That(State.HasClue("mira_rug_beaten"), Is.True);
            Assert.That(Case.TopicOf("mira_rug_beaten").Id, Is.EqualTo("rug"));
            Assert.That(Journal("mira_rug_beaten"), Does.Contain(when));
        }
    }
}
