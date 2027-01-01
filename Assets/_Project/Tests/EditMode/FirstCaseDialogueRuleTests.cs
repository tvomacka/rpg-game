using System.Linq;
using NUnit.Framework;
using RpgGame.Investigation;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// Talking to Mira and Hollen in the first case's real Yarn scripts, without the scene (#50): what each question
    /// records, and the [Skill] options (M4, #30). Options are picked by their <c>#line:</c> id. The window, the asked
    /// marks and the history are checked in the PlayMode <c>FirstCaseDialogueTests</c>.
    /// </summary>
    public class FirstCaseDialogueRuleTests
    {
        private HeadlessDialogue _talk;

        [SetUp]
        public void SetUp()
        {
            _talk = new HeadlessDialogue();
            // Owner (PR #34): both skills start trained. These tests were written from an untrained Medicine and train it
            // where they need it.
            _talk.Skills.SetRank(Skill.Medicine, 0);
        }

        [TearDown]
        public void TearDown() => _talk.Dispose();

        private CaseDefinition Case => _talk.Case;
        private CaseState State => _talk.State;
        private string Journal(string clueId) => ClueText.Journal(Case.FindClue(clueId), State);
        private string Fact(string placeholder) => ClueFacts.Resolve(placeholder, Case);

        /// <summary>Hollen's alibi is in the journal with the case's times, in words.</summary>
        [Test]
        public void HollensAlibi_IsRecordedWithTheCaseTimes()
        {
            _talk.Talk("Hollen");
            _talk.Choose("hollen_ask_alibi");
            string line = _talk.Line("hollen_alibi_times").Text;
            Assert.That(line, Does.Contain(Fact("{time:hall_from}")).And.Contain(Fact("{time:hall_until}")), "The times come from the case data");
            Assert.That(line, Does.Not.Match(@"\d"), "Times are spoken in words");
            Assert.That(State.HasClue("hollen_alibi"), Is.True);
        }

        /// <summary>
        /// Anyone can learn that the study clock still ran that evening, so its stop time counts without Arcane Sense
        /// (decision: solvable-without-any-skill, #114).
        /// </summary>
        [Test]
        public void MiraSaysTheClockWasRunning_WithoutAnySkill()
        {
            _talk.Skills.SetRank(Skill.ArcaneSense, 0);
            _talk.Talk("Mira");
            _talk.Choose("mira_ask_evening");
            Assert.That(_talk.Conversation.Select(l => l.Id), Is.SupersetOf(new[] { "line:mira_evening_tea", "line:mira_evening_clock" }));
        }

        /// <summary>
        /// Optional Arcane Sense on the dust, through the same path as every skill finding: shown as the journal has
        /// it (age from the data), recorded once, kept when the skill goes; untrained, nothing, until looked at again.
        /// A skill look replaces the plain look (owner, PR #34).
        /// </summary>
        [Test]
        public void ArcaneSenseOnTheDust_IsRecordedOnce_AndKept()
        {
            ClueDefinition boots = Case.FindClue("chalk_dust_boots");
            string finding = ClueText.Finding(boots, Case);
            Assert.That(finding, Does.StartWith(ClueText.SkillLine(Skill.ArcaneSense, ""))
                .And.Contain(ClueFacts.RoughAge(Case.FindClue("circle_two_layers").Trace.AgeHours)));
            int found = 0, updated = 0;
            State.OnClueFound += c => { if (c == boots) found++; };
            State.OnClueUpdated += c => { if (c == boots) updated++; };

            _talk.Skills.SetRank(Skill.ArcaneSense, 0); // untrained: the plain look, showing only what anyone sees
            _talk.Talk("Hollen");
            Assert.That(_talk.IsOffered("hollen_ask_look") && !_talk.IsOffered("hollen_ask_look_sensed"), Is.True, "Untrained: only the plain look");
            _talk.Choose("hollen_ask_look");
            Assert.That(_talk.Conversation.Select(l => l.Text), Has.None.EqualTo(finding));
            Assert.That(Journal("chalk_dust_boots"), Is.EqualTo(ClueText.BaseText(boots, Case)));
            _talk.Leave();

            // Trained: one look, the skill one, showing what anyone sees followed by the finding.
            _talk.Skills.SetRank(Skill.ArcaneSense, PlayerSkills.TrainedRank);
            _talk.Talk("Hollen");
            Assert.That(_talk.IsOffered("hollen_ask_look"), Is.False, "The plain look is offered next to the skill look");
            _talk.Choose("hollen_ask_look_sensed");
            var said = _talk.Conversation.ToList();
            Assert.That(said.FindLastIndex(l => l.Id == "line:hollen_look_over"), Is.LessThan(said.FindLastIndex(l => l.Text == finding)),
                "The look's text, then the finding");
            string journal = Journal("chalk_dust_boots");
            Assert.That(journal, Is.EqualTo(ClueText.BaseText(boots, Case) + "\n" + finding));
            Assert.That(_talk.IsOffered("hollen_ask_look_sensed"), Is.True, "Used, it stays on the menu");

            _talk.Skills.SetRank(Skill.ArcaneSense, 0);
            Assert.That(Journal("chalk_dust_boots"), Is.EqualTo(journal), "Lost when the skill was toggled off");
            Assert.That((found, updated), Is.EqualTo((1, 1)), "Found once, then the finding added once");
        }

        /// <summary>
        /// Owner rule: Medicine on Mira goes through the same path as M3's skill findings. It is shown in the dialogue
        /// with the skill's name and exactly the journal's text, recorded once, and kept when the skill is gone.
        /// </summary>
        [Test]
        public void MedicineOnMira_IsShownAsTheJournalHasIt_RecordedOnce_AndKept()
        {
            ClueDefinition clue = Case.FindClue("mira_lost_time");
            string finding = ClueText.Finding(clue, Case);
            Assert.That(finding, Does.StartWith(ClueText.SkillLine(Skill.Medicine, "")));
            int found = 0, updated = 0;
            State.OnClueFound += c => { if (c == clue) found++; };
            State.OnClueUpdated += c => { if (c == clue) updated++; };
            _talk.Skills.SetRank(Skill.Medicine, PlayerSkills.TrainedRank);

            HeadlessDialogue.SaidLine shown = TellLostTime();
            Assert.That(shown.Text, Is.EqualTo(finding), "The finding line must be exactly the journal's");
            Assert.That(shown.Speaker, Is.Empty, "The finding is the investigator's, not Mira's");
            Assert.That(State.HasFinding(clue), Is.True);
            Assert.That(Journal("mira_lost_time"), Is.EqualTo(ClueText.BaseText(clue, Case) + "\n" + finding));
            Assert.That((found, updated), Is.EqualTo((1, 0)), "One new clue with its finding, not 'new' then 'updated'");

            _talk.Skills.SetRank(Skill.Medicine, 0); // untrained again
            string journal = Journal("mira_lost_time");
            _talk.Leave();

            Assert.That(TellLostTime().Text, Is.EqualTo(finding), "What was learned is still shown");
            Assert.That(Journal("mira_lost_time"), Is.EqualTo(journal), "The journal changed");
            Assert.That(State.FoundClues.Count(c => c == clue), Is.EqualTo(1));
            Assert.That((found, updated), Is.EqualTo((1, 0)), "Recorded again");
        }

        /// <summary>Without Medicine nothing extra is shown or written; trained later, looking her over reveals it.</summary>
        [Test]
        public void WithoutMedicine_NothingIsShown_AndLookingHerOverLaterRevealsIt()
        {
            ClueDefinition clue = Case.FindClue("mira_lost_time");
            string finding = ClueText.Finding(clue, Case);
            HeadlessDialogue.SaidLine after = TellLostTime();
            Assert.That(after, Is.Null, "Something was said after her account");
            Assert.That(State.HasClue(clue), Is.True, "What she said is noted");
            Assert.That(State.HasFinding(clue), Is.False);
            Assert.That(_talk.Conversation.Select(l => l.Text), Has.None.EqualTo(finding));
            Assert.That(Journal("mira_lost_time"), Is.EqualTo(ClueText.BaseText(clue, Case)));
            Assert.That(_talk.IsOffered("mira_ask_examine"), Is.False, "Medicine offered while untrained");

            _talk.Skills.SetRank(Skill.Medicine, PlayerSkills.TrainedRank);
            _talk.Leave();
            _talk.Talk("Mira");
            _talk.Choose("mira_ask_examine");
            Assert.That(_talk.Conversation.Last().Text, Is.EqualTo(finding));
            Assert.That(Journal("mira_lost_time"), Is.EqualTo(ClueText.BaseText(clue, Case) + "\n" + finding));
            Assert.That(_talk.IsOffered("mira_ask_examine"), Is.True, "Used, it stays on the menu");
        }

        /// <summary>
        /// [Medicine] with Hollen when the heart comes up: not offered untrained; trained, his pulse and colour as he
        /// answers, in "Aldric's heart", recorded once and kept.
        /// </summary>
        [Test]
        public void MedicineOnHollen_WhenTheHeartComesUp_OnlyWhenTrained_RecordedOnceAndKept()
        {
            ClueDefinition flush = Case.FindClue("hollen_flush");
            string finding = ClueText.Finding(flush, Case);
            Assert.That(finding, Does.StartWith(ClueText.SkillLine(Skill.Medicine, "")));
            int recorded = 0;
            State.OnClueFound += c => { if (c == flush) recorded++; };

            _talk.Talk("Hollen");
            _talk.Choose("hollen_ask_heart");
            Assert.That(_talk.IsOffered("hollen_heart_watch"), Is.False, "Medicine offered while untrained");
            Assert.That(_talk.IsOffered("hollen_ask_alibi"), Is.True, "Back at his questions");

            _talk.Skills.SetRank(Skill.Medicine, PlayerSkills.TrainedRank);
            _talk.Choose("hollen_ask_heart");
            _talk.Choose("hollen_heart_watch");
            HeadlessDialogue.SaidLine shown = _talk.Conversation.Last();
            Assert.That(shown.Text, Is.EqualTo(finding));
            Assert.That(shown.Speaker, Is.Empty, "The finding is the investigator's");
            Assert.That(Journal("hollen_flush"), Is.EqualTo(finding));
            Assert.That(Case.TopicOf(flush).Id, Is.EqualTo("aldric_heart"));

            _talk.Choose("hollen_ask_heart");
            Assert.That(_talk.IsOffered("hollen_heart_watch"), Is.True, "Used, it stays on the menu");
            _talk.Choose("hollen_heart_watch");
            Assert.That(_talk.Conversation.Last().Text, Is.EqualTo(finding));
            Assert.That(recorded, Is.EqualTo(1), "Recorded twice");

            _talk.Skills.SetRank(Skill.Medicine, 0);
            Assert.That(Journal("hollen_flush"), Is.EqualTo(finding), "Lost when the skill was toggled off");
        }

        /// <summary>[Arcane Sense] with Mira: an aftertrace about her, its age from the kitchen trace's data.</summary>
        [Test]
        public void ArcaneSenseOnMira_ShowsAnAftertrace_AgedFromTheKitchenTrace_OnlyWhenTrained()
        {
            ClueDefinition aftertrace = Case.FindClue("mira_aftertrace");
            string finding = ClueText.Finding(aftertrace, Case);
            string age = ClueFacts.RoughAge(Case.FindClue("mouldy_shelf").Trace.AgeHours);
            Assert.That(finding, Does.StartWith(ClueText.SkillLine(Skill.ArcaneSense, "")).And.Contain(age));

            _talk.Skills.SetRank(Skill.ArcaneSense, 0);
            _talk.Talk("Mira");
            Assert.That(_talk.IsOffered("mira_ask_sense"), Is.False, "Arcane Sense offered while untrained");
            _talk.Leave();

            _talk.Skills.SetRank(Skill.ArcaneSense, PlayerSkills.TrainedRank);
            _talk.Talk("Mira");
            _talk.Choose("mira_ask_sense");
            Assert.That(_talk.Conversation.Last().Text, Is.EqualTo(finding));
            Assert.That(Journal("mira_aftertrace"), Is.EqualTo(finding));
            Assert.That(Case.TopicOf(aftertrace).Id, Is.EqualTo("mira_night_before_last"));
            Assert.That(_talk.IsOffered("mira_ask_sense"), Is.True, "Used, it stays on the menu");
            Assert.That(State.FoundClues.Count(c => c == aftertrace), Is.EqualTo(1));

            _talk.Skills.SetRank(Skill.ArcaneSense, 0);
            Assert.That(Journal("mira_aftertrace"), Is.EqualTo(finding), "Lost when the skill was toggled off");
        }

        /// <summary>
        /// Asks Mira how she is and why, up to her options. Her times come from the case. Returns what was said after her
        /// account (the finding, if there is one), or null.
        /// </summary>
        private HeadlessDialogue.SaidLine TellLostTime()
        {
            _talk.Talk("Mira");
            _talk.Choose("mira_ask_unwell");
            _talk.Choose("mira_unwell_what_happened");
            Assert.That(_talk.Line("mira_lost_time_bell").Text, Does.Contain(Fact("{time:last_bell}")), "Her times come from the case");
            var said = _talk.Conversation.ToList();
            int account = said.FindLastIndex(l => l.Id == "line:mira_lost_time_nothing");
            Assert.That(account, Is.GreaterThanOrEqualTo(0), "She never told of the lost minutes");
            return account + 1 < said.Count ? said[account + 1] : null;
        }
    }
}
