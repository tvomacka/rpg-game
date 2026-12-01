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
    /// <summary>Talking to Mira and Hollen in the real FirstCase scene (M4).</summary>
    public class FirstCaseDialogueTests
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
            Assert.That(_case.Skills.Rank(Skill.Medicine), Is.EqualTo(0), "Medicine starts untrained (MVP plan, M3)");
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

        /// <summary>The plan: asking Hollen about chalk dust only appears once the chalk circle is found.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator HollensChalkDustQuestion_IsAbsentBeforeTheCircle_AndPresentAfter()
        {
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.None.Contains("chalk"), "Chalk named before the circle was found");
            yield return Choose("Look him over");
            yield return UntilOptions();
            Assert.That(_ui.Transcript, Has.None.Contains("chalk"), "Looking him over named chalk");
            Assert.That(_case.State.HasClue("chalk_dust_boots"), Is.True);
            Assert.That(ClueText.Title(_case.Definition.FindClue("chalk_dust_boots"), _case.Definition), Is.EqualTo("Pale dust on Hollen's boots"));
            Assert.That(_ui.OptionTexts, Has.None.Contains("chalk"), "Chalk named before the circle was found");
            Assert.That(_ui.OptionTexts, Has.Some.Contains("Where were you"));
            yield return Choose("That's all for now");
            yield return UntilEnded();

            _case.Notice(_case.Definition.FindClue("chalk_circle")); // as inspecting the rug does
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.Some.Contains("chalk dust on your boots"), "Chalk dust not offered after the circle was found");

            yield return Choose("chalk dust on your boots");
            yield return UntilLine(() => _ui.Speaker == "Hollen");
            Assert.That(_case.State.HasClue("chalk_dust_boots"), Is.True, "Seeing the dust should note it");
            Assert.That(_ui.LineText, Does.Contain("Tailor's chalk"));
        }

        /// <summary>
        /// Owner (PR #23): the excuse can be caught by observation. Before he says "tailor's chalk" the player has
        /// seen the powder on his boots; right after it he says what tailor's chalk is. Both go in the journal; the
        /// game never says they don't match.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator HollensTailorsChalk_TheFactsToCatchItAreRightThere()
        {
            string powder = ClueFacts.Resolve("{powder}", _case.Definition);
            _case.Notice(_case.Definition.FindClue("chalk_circle"));
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            yield return Choose("chalk dust on your boots");
            yield return UntilLine(() => _ui.LineText.Contains("Tailor's chalk"));
            Assert.That(_ui.Transcript, Has.Some.Contains(powder), "The powder was described before the excuse");
            yield return UntilLine(() => _ui.Speaker == "Hollen" && _ui.LineText.Contains("waxy"));
            Assert.That(_ui.LineText, Does.Contain(ClueFacts.Resolve("{tailors_chalk}", _case.Definition)));
            yield return UntilOptions();

            Assert.That(_journal.EntryText("chalk_dust_boots"), Does.Contain(powder));
            Assert.That(_journal.EntryText("chalk_circle"), Does.Contain(powder));
            Assert.That(_journal.EntryText("hollen_tailors_chalk"), Does.Contain("waxy").And.Contain("blue and yellow"));
            foreach (string line in _ui.Transcript)
                Assert.That(line, Does.Not.Match(@"\b(lie|lied|lying)\b"), "The game called it a lie");
        }

        /// <summary>
        /// Optional Arcane Sense on the dust, through the same path as every skill finding: shown as the journal has
        /// it (age from the data), recorded once, kept when the skill goes; untrained, nothing, until looked at again.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator ArcaneSenseOnTheDust_IsRecordedOnce_AndKept()
        {
            ClueDefinition boots = _case.Definition.FindClue("chalk_dust_boots");
            string finding = ClueText.Finding(boots, _case.Definition);
            Assert.That(finding, Does.StartWith("[Arcane Sense] ")
                .And.Contain(ClueFacts.RoughAge(_case.Definition.FindClue("circle_two_layers").Trace.AgeHours)));
            int found = 0, updated = 0;
            _case.State.OnClueFound += c => { if (c == boots) found++; };
            _case.State.OnClueUpdated += c => { if (c == boots) updated++; };

            _debugSkills.Toggle(Skill.ArcaneSense); // untrained: looking him over shows only what anyone sees
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            yield return Choose("Look him over");
            yield return UntilOptions();
            Assert.That(_ui.Transcript, Has.None.Contains("[Arcane Sense]"));
            Assert.That(_journal.EntryText("chalk_dust_boots"), Is.EqualTo(ClueText.BaseText(boots, _case.Definition)));
            Assert.That(_ui.OptionTexts, Has.None.Contains("[Arcane Sense]"));

            _debugSkills.Toggle(Skill.ArcaneSense); // trained: the option to look closer appears
            yield return Choose("That's all for now");
            yield return UntilEnded();
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.None.Contains("chalk"), "Chalk named before the circle was found");
            yield return Choose("[Arcane Sense]");
            yield return UntilLine(() => _ui.LineText == finding);
            string journal = _journal.EntryText("chalk_dust_boots");
            Assert.That(journal, Is.EqualTo(ClueText.BaseText(boots, _case.Definition) + "\n" + finding));
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.None.Contains("[Arcane Sense]"), "Once recorded, there's nothing more to look for");

            _debugSkills.Toggle(Skill.ArcaneSense);
            Assert.That(_journal.EntryText("chalk_dust_boots"), Is.EqualTo(journal), "Lost when the skill was toggled off");
            Assert.That((found, updated), Is.EqualTo((1, 1)), "Found once, then the finding added once");
        }

        /// <summary>Hollen's alibi is in the journal with the case's times, in words.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator HollensAlibi_IsRecordedWithTheCaseTimes()
        {
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            yield return Choose("Where were you");
            yield return UntilLine(() => _ui.LineText.Contains("didn't leave until"));
            string from = ClueFacts.Resolve("{time:hall_from}", _case.Definition), until = ClueFacts.Resolve("{time:hall_until}", _case.Definition);
            Assert.That(_ui.LineText, Does.Contain(from).And.Contain(until), "The times come from the case data");
            Assert.That(_ui.LineText, Does.Not.Match(@"\d"), "Times are spoken in words");
            yield return UntilOptions();
            Assert.That(_case.State.HasClue("hollen_alibi"), Is.True);
        }

        /// <summary>
        /// Owner rule: Medicine on Mira goes through the same path as M3's skill findings. It is shown in the dialogue
        /// with the skill's name and exactly the journal's text, recorded once, and kept when the skill is gone.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator MedicineOnMira_IsShownAsTheJournalHasIt_RecordedOnce_AndKept()
        {
            ClueDefinition clue = _case.Definition.FindClue("mira_lost_time");
            string finding = ClueText.Finding(clue, _case.Definition);
            Assert.That(finding, Does.StartWith("[Medicine] "));
            int found = 0, updated = 0;
            _case.State.OnClueFound += c => { if (c == clue) found++; };
            _case.State.OnClueUpdated += c => { if (c == clue) updated++; };
            _debugSkills.Toggle(Skill.Medicine); // trained

            yield return TellLostTime();
            Assert.That(_ui.LineText, Is.EqualTo(finding), "The finding line must be exactly the journal's");
            Assert.That(_ui.Speaker, Is.Empty, "The finding is the investigator's, not Mira's");
            Assert.That(_case.State.HasFinding(clue), Is.True);
            Assert.That(_journal.EntryText("mira_lost_time"), Is.EqualTo(ClueText.BaseText(clue, _case.Definition) + "\n" + finding));
            Assert.That((found, updated), Is.EqualTo((1, 0)), "One new clue with its finding, not 'new' then 'updated'");

            _debugSkills.Toggle(Skill.Medicine); // untrained again
            string journal = _journal.EntryText("mira_lost_time");
            yield return UntilOptions();
            yield return Choose("That's all for now");
            yield return UntilEnded();

            yield return TellLostTime(expectFinding: true); // what was learned is still shown
            Assert.That(_ui.LineText, Is.EqualTo(finding));
            Assert.That(_journal.EntryText("mira_lost_time"), Is.EqualTo(journal), "The journal changed");
            Assert.That(_case.State.FoundClues.Count(c => c == clue), Is.EqualTo(1));
            Assert.That((found, updated), Is.EqualTo((1, 0)), "Recorded again");
        }

        /// <summary>Without Medicine nothing extra is shown or written; trained later, looking her over reveals it.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutMedicine_NothingIsShown_AndLookingHerOverLaterRevealsIt()
        {
            ClueDefinition clue = _case.Definition.FindClue("mira_lost_time");
            yield return TellLostTime(expectFinding: false);
            Assert.That(_case.State.HasClue(clue), Is.True, "What she said is noted");
            Assert.That(_case.State.HasFinding(clue), Is.False);
            Assert.That(_ui.Transcript, Has.None.Contains("[Medicine]"));
            Assert.That(_journal.EntryText("mira_lost_time"), Is.EqualTo(ClueText.BaseText(clue, _case.Definition)));
            Assert.That(_ui.OptionTexts, Has.None.Contains("[Medicine]"), "Medicine offered while untrained");

            _debugSkills.Toggle(Skill.Medicine);
            yield return Choose("That's all for now");
            yield return UntilEnded();
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.Some.StartsWith("[Medicine]"), "The skill's option shows its name");
            yield return Choose("[Medicine]");
            string finding = ClueText.Finding(clue, _case.Definition);
            yield return UntilLine(() => _ui.LineText == finding);
            Assert.That(_journal.EntryText("mira_lost_time"), Is.EqualTo(ClueText.BaseText(clue, _case.Definition) + "\n" + finding));
            Assert.That(_journal.NotificationText, Does.Contain("Journal updated: " + ClueText.Title(clue, _case.Definition)));
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.None.StartsWith("[Medicine]"), "Once recorded, there's nothing more to look for");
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

        // ---------- helpers ----------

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
