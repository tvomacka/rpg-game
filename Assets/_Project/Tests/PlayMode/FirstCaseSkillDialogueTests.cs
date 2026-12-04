using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgGame.Investigation;
using UnityEngine.TestTools;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// #30 in dialogue: Mira on the rug, and the new [Skill] options (Medicine on Hollen when the heart comes up,
    /// Arcane Sense on Mira). Each skill option shows only while trained, records its finding once through the
    /// skill-finding path, and the finding stays when the skill goes.
    /// </summary>
    public partial class FirstCaseDialogueTests
    {
        /// <summary>Presenting "The rug" (only looked at) to Mira: she beat it and laid it straight. Noted under "The rug".</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator PresentingTheRugToMira_SheSaysSheBeatItAndLaidItStraight()
        {
            _case.Notice(_case.Definition.FindClue("rug_askew")); // as looking at the rug does
            string when = ClueFacts.Resolve("{rug_beaten}", _case.Definition);
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            yield return PresentEntry("rug");
            yield return UntilLine(() => _ui.Speaker == "Mira" && _ui.LineText.Contains(when));
            Assert.That(_ui.LineText, Does.Contain("laid it straight"));
            Assert.That(_ui.Transcript, Has.None.Contains("circle"), "She spoke of a circle nobody has found");
            yield return UntilOptions();
            Assert.That(_case.State.HasClue("mira_rug_beaten"), Is.True);
            Assert.That(_case.Definition.TopicOf("mira_rug_beaten").Id, Is.EqualTo("rug"));
            Assert.That(_journal.LineText("mira_rug_beaten"), Does.StartWith("Mira ").And.Contain(when));
            Assert.That(_journal.NotificationText, Is.EqualTo("Journal updated: The rug"));
        }

        /// <summary>
        /// [Medicine] with Hollen when the heart comes up: not offered untrained; trained, his pulse and colour as he
        /// answers, in "Aldric's heart", recorded once and kept.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator MedicineOnHollen_WhenTheHeartComesUp_OnlyWhenTrained_RecordedOnceAndKept()
        {
            ClueDefinition flush = _case.Definition.FindClue("hollen_flush");
            string finding = ClueText.Finding(flush, _case.Definition);
            Assert.That(finding, Does.StartWith("[Medicine] ").And.Contain("pulse").And.Contain("flush"));
            int recorded = 0;
            _case.State.OnClueFound += c => { if (c == flush) recorded++; };

            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            yield return Choose("Did you know about his heart");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.None.Contains("[Medicine]"), "Medicine offered while untrained");
            Assert.That(_ui.OptionTexts, Has.Some.Contains("Where were you"), "Back at his questions");

            _debugSkills.Toggle(Skill.Medicine);
            yield return Choose("Did you know about his heart");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.Some.StartsWith("[Medicine]"), "No [Medicine] option when the heart came up");
            yield return Choose("[Medicine]");
            yield return UntilLine(() => _ui.LineText == finding);
            Assert.That(_ui.Speaker, Is.Empty, "The finding is the investigator's");
            yield return UntilOptions();
            Assert.That(_journal.LineText("hollen_flush"), Is.EqualTo(finding));
            Assert.That(_case.Definition.TopicOf(flush).Id, Is.EqualTo("aldric_heart"));

            yield return Choose("Did you know about his heart");
            yield return UntilOptions();
            AssertAsked("[Medicine]");
            yield return Choose("[Medicine]");
            yield return UntilLine(() => _ui.LineText == finding);
            Assert.That(recorded, Is.EqualTo(1), "Recorded twice");

            _debugSkills.Toggle(Skill.Medicine);
            Assert.That(_journal.LineText("hollen_flush"), Is.EqualTo(finding), "Lost when the skill was toggled off");
        }

        /// <summary>[Arcane Sense] with Mira: an aftertrace about her, its age from the kitchen trace's data.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator ArcaneSenseOnMira_ShowsAnAftertrace_AgedFromTheKitchenTrace_OnlyWhenTrained()
        {
            ClueDefinition aftertrace = _case.Definition.FindClue("mira_aftertrace");
            string finding = ClueText.Finding(aftertrace, _case.Definition);
            string age = ClueFacts.RoughAge(_case.Definition.FindClue("mouldy_shelf").Trace.AgeHours);
            Assert.That(finding, Is.EqualTo($"[Arcane Sense] A faint aftertrace clings about Mira, {age} old."));

            _debugSkills.Toggle(Skill.ArcaneSense); // untrained
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.None.Contains("[Arcane Sense]"), "Arcane Sense offered while untrained");
            yield return Choose("That's all for now");
            yield return UntilEnded();

            _debugSkills.Toggle(Skill.ArcaneSense); // trained
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            yield return Choose("[Arcane Sense]");
            yield return UntilLine(() => _ui.LineText == finding);
            yield return UntilOptions();
            Assert.That(_journal.LineText("mira_aftertrace"), Is.EqualTo(finding));
            Assert.That(_case.Definition.TopicOf(aftertrace).Id, Is.EqualTo("mira_night_before_last"));
            AssertAsked("[Arcane Sense]");
            Assert.That(_case.State.FoundClues.Count(c => c == aftertrace), Is.EqualTo(1));

            _debugSkills.Toggle(Skill.ArcaneSense);
            Assert.That(_journal.LineText("mira_aftertrace"), Is.EqualTo(finding), "Lost when the skill was toggled off");
        }
    }
}
