using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Investigation;
using UnityEngine;

namespace RpgGame.Tests.EditMode
{
    /// <summary>Clues, skill checks and the journal text, without a scene.</summary>
    public class CaseLogicTests
    {
        private readonly List<Object> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private ClueDefinition Clue(string id, SkillCheck check = default, string checkText = null, bool gated = false)
        {
            var c = ScriptableObject.CreateInstance<ClueDefinition>();
            c.Id = id;
            c.Text = id + " text";
            c.Check = check;
            c.CheckText = checkText;
            c.FoundOnlyIfCheckPasses = gated;
            _created.Add(c);
            return c;
        }

        // ---------- CaseState ----------

        [Test]
        public void AClue_IsGrantedOnce()
        {
            var state = new CaseState();
            var skills = new PlayerSkills();
            ClueDefinition clock = Clue("stopped_clock");

            Assert.That(state.TryGrant(clock, skills), Is.True);
            Assert.That(state.TryGrant(clock, skills), Is.False, "Second grant should be a no-op");
            Assert.That(state.FoundClues, Is.EqualTo(new[] { clock }));
            Assert.That(state.HasClue("stopped_clock"), Is.True);
        }

        [Test]
        public void TwoAssetsWithTheSameId_AreOneClue()
        {
            var state = new CaseState();
            Assert.That(state.TryGrant(Clue("withered_herbs"), null), Is.True);
            Assert.That(state.TryGrant(Clue("withered_herbs"), null), Is.False);
            Assert.That(state.FoundClues.Count, Is.EqualTo(1));
        }

        [Test]
        public void OnClueFound_FiresOnce_WithTheClue()
        {
            var state = new CaseState();
            var fired = new List<ClueDefinition>();
            state.OnClueFound += fired.Add;
            ClueDefinition brush = Clue("picked_hairbrush");

            state.TryGrant(brush, null);
            state.TryGrant(brush, null);
            Assert.That(fired, Is.EqualTo(new[] { brush }));
        }

        [Test]
        public void NullOrIdlessClues_AreNotGranted()
        {
            var state = new CaseState();
            Assert.That(state.TryGrant(null, null), Is.False);
            Assert.That(state.TryGrant(Clue(""), null), Is.False);
            Assert.That(state.FoundClues, Is.Empty);
        }

        [Test]
        public void ASkillGatedClue_IsFoundOnlyWhenTheCheckPasses()
        {
            ClueDefinition layers = Clue("circle_two_layers", new SkillCheck(Skill.ArcaneSense), gated: true);
            var untrained = new PlayerSkills(arcaneSense: 0, medicine: 0);
            var trained = new PlayerSkills(arcaneSense: 1, medicine: 0);

            var state = new CaseState();
            Assert.That(state.TryGrant(layers, untrained), Is.False, "Gate failed but the clue was found");
            Assert.That(state.HasClue(layers), Is.False);
            Assert.That(state.TryGrant(layers, trained), Is.True, "Gate passed but the clue wasn't found");
        }

        // ---------- PlayerSkills ----------

        [Test]
        public void SkillChecks_PassAtOrAboveTheirRank()
        {
            var skills = new PlayerSkills(arcaneSense: 1, medicine: 0);
            Assert.That(skills.Passes(new SkillCheck(Skill.ArcaneSense)), Is.True);
            Assert.That(skills.Passes(new SkillCheck(Skill.Medicine)), Is.False);
            Assert.That(skills.Passes(new SkillCheck(Skill.ArcaneSense, minRank: 2)), Is.False);
            Assert.That(skills.Passes(SkillCheck.None), Is.True, "No check always passes");
        }

        [Test]
        public void Toggle_FlipsPassAndFail_AndRaisesChanged()
        {
            var skills = new PlayerSkills(arcaneSense: 1, medicine: 0);
            var changed = new List<Skill>();
            skills.Changed += changed.Add;

            skills.Toggle(Skill.ArcaneSense);
            skills.Toggle(Skill.Medicine);
            Assert.That(skills.Passes(new SkillCheck(Skill.ArcaneSense)), Is.False);
            Assert.That(skills.Passes(new SkillCheck(Skill.Medicine)), Is.True);
            Assert.That(changed, Is.EqualTo(new[] { Skill.ArcaneSense, Skill.Medicine }));

            skills.SetRank(Skill.Medicine, 1);
            Assert.That(changed.Count, Is.EqualTo(2), "Setting the same rank shouldn't raise Changed");
        }

        [Test]
        public void DefaultSkills_BothMvpSkillsAreTrained() // owner, PR #34: a tester can't switch them on
        {
            var def = ScriptableObject.CreateInstance<PlayerSkillsDefinition>();
            _created.Add(def);
            PlayerSkills skills = def.CreateRuntime();
            Assert.That(skills.Passes(new SkillCheck(Skill.ArcaneSense)), Is.True, "Arcane Sense should pass by default");
            Assert.That(skills.Passes(new SkillCheck(Skill.Medicine)), Is.True, "Medicine should pass by default (owner, PR #34)");
        }

        // ---------- Skill findings: one path, shown once, written for good ----------

        private static readonly Skill[] BothSkills = { Skill.ArcaneSense, Skill.Medicine };

        /// <summary>A clue whose check adds a line (the clock), on either skill.</summary>
        private ClueDefinition Reading(Skill skill) =>
            Clue("reading_" + skill, new SkillCheck(skill), skill + " reading");

        [Test, TestCaseSource(nameof(BothSkills))]
        public void APassedCheck_ShowsTheSameLineInThePopupAndTheJournal(Skill skill)
        {
            ClueDefinition clue = Reading(skill);
            var state = new CaseState();
            var skills = new PlayerSkills(1, 1);

            Assert.That(state.Notice(clue, skills), Is.True);
            string finding = ClueText.Finding(clue);
            Assert.That(finding, Is.EqualTo($"[{SkillNames.Of(skill)}] {skill} reading"));
            Assert.That(ClueText.Inspect("Looked at.", new[] { clue }, state), Is.EqualTo("Looked at.\n\n" + finding));
            Assert.That(ClueText.Journal(clue, state), Is.EqualTo(clue.Text + "\n" + finding));
        }

        [Test, TestCaseSource(nameof(BothSkills))]
        public void AFinding_StaysAfterTheSkillIsToggledOff(Skill skill)
        {
            ClueDefinition clue = Reading(skill);
            var state = new CaseState();
            var skills = new PlayerSkills(1, 1);
            state.Notice(clue, skills);
            string journal = ClueText.Journal(clue, state);

            skills.Toggle(skill);
            Assert.That(ClueText.Journal(clue, state), Is.EqualTo(journal), "The journal changed when the skill went away");
            Assert.That(state.Notice(clue, skills), Is.False, "Inspecting again without the skill changes nothing");
            Assert.That(ClueText.Journal(clue, state), Is.EqualTo(journal));
            Assert.That(ClueText.Inspect("Looked at.", new[] { clue }, state), Does.EndWith(ClueText.Finding(clue)),
                "What was learned is still shown");
        }

        [Test, TestCaseSource(nameof(BothSkills))]
        public void AFailedCheck_RecordsNothing_AndALaterPassRevealsIt(Skill skill)
        {
            ClueDefinition clue = Reading(skill);
            var state = new CaseState();
            var skills = new PlayerSkills(0, 0);
            var updated = new List<ClueDefinition>();
            state.OnClueUpdated += updated.Add;

            Assert.That(state.Notice(clue, skills), Is.False);
            Assert.That(state.HasClue(clue), Is.True, "The plain clue is still found");
            Assert.That(state.HasFinding(clue), Is.False);
            Assert.That(ClueText.Inspect("Looked at.", new[] { clue }, state), Is.EqualTo("Looked at."), "Nothing extra shown");
            Assert.That(ClueText.Journal(clue, state), Is.EqualTo(clue.Text), "Nothing extra recorded");

            skills.Toggle(skill);
            Assert.That(state.Notice(clue, skills), Is.True, "Re-inspecting with the skill should reveal it");
            Assert.That(ClueText.Journal(clue, state), Does.EndWith(ClueText.Finding(clue)));
            Assert.That(updated, Is.EqualTo(new[] { clue }), "The found clue gained a line");
            Assert.That(state.Notice(clue, skills), Is.False, "Revealed once");
        }

        [Test]
        public void ASkillOnlyClue_IsWrittenWithItsSkillMark_ExactlyAsShown()
        {
            ClueDefinition layers = Clue("circle_two_layers", new SkillCheck(Skill.ArcaneSense), gated: true);
            var state = new CaseState();

            Assert.That(state.Notice(layers, new PlayerSkills(0, 0)), Is.False);
            Assert.That(state.HasClue(layers), Is.False, "A failed check finds nothing");

            var skills = new PlayerSkills(1, 0);
            var found = new List<ClueDefinition>();
            state.OnClueFound += found.Add;
            Assert.That(state.Notice(layers, skills), Is.True);
            Assert.That(found, Is.EqualTo(new[] { layers }), "Found once");
            string finding = ClueText.Finding(layers);
            Assert.That(finding, Is.EqualTo("[Arcane Sense] circle_two_layers text"));
            Assert.That(ClueText.Journal(layers, state), Is.EqualTo(finding), "Journal = what the popup showed");
            Assert.That(ClueText.Inspect("A chalk circle.", new[] { layers }, state), Is.EqualTo("A chalk circle.\n\n" + finding));

            skills.Toggle(Skill.ArcaneSense);
            Assert.That(ClueText.Journal(layers, state), Is.EqualTo(finding), "Stays after the skill is gone");
        }

        [Test]
        public void AFirstMeetingWithTheSkill_IsOneNewClue_NotAnUpdate()
        {
            ClueDefinition clock = Reading(Skill.ArcaneSense);
            var state = new CaseState();
            var found = new List<ClueDefinition>();
            var updated = new List<ClueDefinition>();
            state.OnClueFound += found.Add;
            state.OnClueUpdated += updated.Add;

            state.Notice(clock, new PlayerSkills(1, 0));
            Assert.That(found, Is.EqualTo(new[] { clock }));
            Assert.That(updated, Is.Empty);
        }

        // ---------- An ordinary sight is recorded only after something abnormal ----------

        /// <summary>Like the far-window herbs: recorded only once withered herbs, the inkstand or the clock is found.</summary>
        private (ClueDefinition Healthy, ClueDefinition[] Abnormal) FarWindow()
        {
            ClueDefinition[] abnormal = { Clue("withered_herbs"), Clue("tarnished_inkstand"), Clue("stopped_clock") };
            ClueDefinition healthy = Clue("healthy_herbs");
            healthy.RecordedOnlyAfterAnyOf.AddRange(abnormal.Select(c => c.Id));
            return (healthy, abnormal);
        }

        [Test]
        public void HealthyHerbs_AreNotRecorded_BeforeAnAbnormalTrace()
        {
            (ClueDefinition healthy, _) = FarWindow();
            var state = new CaseState();
            var found = new List<ClueDefinition>();
            state.OnClueFound += found.Add;

            Assert.That(state.Notice(healthy, new PlayerSkills()), Is.False);
            Assert.That(state.HasClue(healthy), Is.False, "Healthy plants alone are just plants");
            Assert.That(found, Is.Empty);
        }

        /// <summary>Seen first: remembered silently, then added the moment the first abnormal trace is found.</summary>
        [Test]
        public void HealthyHerbsSeenFirst_AreAdded_WhenTheFirstAbnormalTraceIsFound([Values(0, 1, 2)] int which)
        {
            (ClueDefinition healthy, ClueDefinition[] abnormal) = FarWindow();
            var state = new CaseState();
            var found = new List<ClueDefinition>();
            var updated = new List<ClueDefinition>();
            state.OnClueFound += found.Add;
            state.OnClueUpdated += updated.Add;

            state.Notice(healthy, null);
            Assert.That(state.HasClue(healthy), Is.False, "Not in the journal yet");
            Assert.That(state.IsPending(healthy), Is.True, "Remembered silently");
            Assert.That(found, Is.Empty);

            state.Notice(abnormal[which], null);
            Assert.That(state.HasClue(healthy), Is.True, $"Not added when {abnormal[which].Id} was found");
            Assert.That(state.IsPending(healthy), Is.False);
            Assert.That(found, Is.EqualTo(new[] { abnormal[which] }), "Only the abnormal trace is a new clue");
            Assert.That(updated, Is.EqualTo(new[] { healthy }), "The herbs come in as a journal update");
            Assert.That(state.FoundClues, Is.EqualTo(new[] { abnormal[which], healthy }));

            state.Notice(abnormal[(which + 1) % 3], null);
            Assert.That(updated, Is.EqualTo(new[] { healthy }), "Added once");
        }

        /// <summary>Abnormal trace first: looking at the herbs afterwards records them as an ordinary new clue.</summary>
        [Test]
        public void HealthyHerbsSeenAfterAnAbnormalTrace_AreANewClue()
        {
            (ClueDefinition healthy, ClueDefinition[] abnormal) = FarWindow();
            var state = new CaseState();
            var found = new List<ClueDefinition>();
            var updated = new List<ClueDefinition>();
            state.OnClueFound += found.Add;
            state.OnClueUpdated += updated.Add;

            state.Notice(abnormal[2], null);
            state.Notice(healthy, null);
            Assert.That(found, Is.EqualTo(new[] { abnormal[2], healthy }));
            Assert.That(updated, Is.Empty);
        }

        [Test]
        public void Validation_FlagsARecordedAfterClueOutsideTheCase()
        {
            (ClueDefinition healthy, ClueDefinition[] abnormal) = FarWindow();
            Assert.That(CaseValidation.Validate(Case(healthy, abnormal[0], abnormal[1], abnormal[2])), Is.Empty);
            Assert.That(CaseValidation.Validate(Case(healthy, abnormal[0])), Has.Some.Contains("RecordedOnlyAfterAnyOf: no clue").And.Some.Contains("'stopped_clock'"));
        }

        // ---------- Validation (catches broken case data) ----------

        private CaseDefinition Case(params ClueDefinition[] clues)
        {
            var c = ScriptableObject.CreateInstance<CaseDefinition>();
            c.Id = "test";
            c.Clues.AddRange(clues);
            foreach (ClueDefinition clue in clues) // #29: every clue is a line of one topic; here, one topic each
                if (clue != null && c.TopicOf(clue) == null)
                    c.Topics.Add(new JournalTopic { Id = "topic_" + clue.Id + c.Topics.Count, Title = "The " + clue.Id, Lines = { clue.Id } });
            _created.Add(c);
            return c;
        }

        private ClueDefinition Magical(string id, string working, int tier = 3, float age = 12f, string centre = "Circle")
        {
            ClueDefinition c = Clue(id);
            c.IsMagical = true;
            c.Trace = new TraceData { WorkingId = working, Tier = tier, AgeHours = age, DrawCentre = centre, AffectedObjects = new[] { "X" } };
            return c;
        }

        [Test]
        public void Validation_AcceptsAGoodCase() =>
            Assert.That(CaseValidation.Validate(Case(Clue("a"), Magical("b", "w"), Magical("c", "w"))), Is.Empty);

        [Test]
        public void Validation_FlagsDuplicateIds() =>
            Assert.That(CaseValidation.Validate(Case(Clue("a"), Clue("a"))), Has.Some.Contains("Duplicate clue id 'a'"));

        [Test]
        public void Validation_FlagsTraceDataOutOfRange()
        {
            Assert.That(CaseValidation.Validate(Case(Magical("a", "w", tier: 6))), Has.Some.Contains("tier 6"));
            Assert.That(CaseValidation.Validate(Case(Magical("a", "w", tier: 0))), Has.Some.Contains("tier 0"));
            Assert.That(CaseValidation.Validate(Case(Magical("a", "w", age: -1f))), Has.Some.Contains("age"));
            Assert.That(CaseValidation.Validate(Case(Magical("a", "w", age: 24f * 8f))), Has.Some.Contains("age"));
            ClueDefinition noObjects = Magical("b", "w");
            noObjects.Trace.AffectedObjects = new string[0];
            Assert.That(CaseValidation.Validate(Case(noObjects)), Has.Some.Contains("affects no objects"));
        }

        [Test]
        public void Validation_FlagsOneWorkingDescribedTwoWays()
        {
            Assert.That(CaseValidation.Validate(Case(Magical("a", "w", tier: 3), Magical("b", "w", tier: 4))),
                Has.Some.Contains("describe it differently"));
            Assert.That(CaseValidation.Validate(Case(Magical("a", "w"), Magical("b", "w", centre: "Elsewhere"))),
                Has.Some.Contains("describe it differently"));
        }

        [Test]
        public void Validation_FlagsATraceWithNoDrawCentre() =>
            Assert.That(CaseValidation.Validate(Case(Magical("a", "w", centre: ""))), Has.Some.Contains("no draw centre"));

        /// <summary>#29: every clue is a line of exactly one topic, and a side-by-side line shares its sides' topic.</summary>
        [Test]
        public void Validation_FlagsClueTopicMistakes()
        {
            CaseDefinition c = Case(Clue("a"), Clue("b"));
            c.Topics.RemoveAt(1);
            Assert.That(CaseValidation.Validate(c), Has.Some.Contains("'b' is a line of no topic"));

            c = Case(Clue("a"));
            c.Topics.Add(new JournalTopic { Id = "again", Title = "Again", Lines = { c.Clues[0].Id } });
            Assert.That(CaseValidation.Validate(c), Has.Some.Contains("line of both topic"));

            c = Case(Clue("a"));
            c.Topics.Add(new JournalTopic { Id = "empty", Title = "Empty" });
            Assert.That(CaseValidation.Validate(c), Has.Some.Contains("'empty' has no lines"));

            ClueDefinition said = Clue("said"), seen = Clue("seen"), both = Clue("both");
            said.Speaker = "Hollen";
            said.Text = "Hollen says it.";
            both.Text = "Hollen said it.\nIt was seen.";
            both.SideBySide.Add(said.Id);
            both.SideBySide.Add(seen.Id);
            c = Case(said, seen, both);
            Assert.That(CaseValidation.Validate(c), Has.Some.Contains("which is in another topic"));
            c.Topics.Clear();
            c.Topics.Add(new JournalTopic { Id = "one", Title = "One", Lines = { said.Id, seen.Id, both.Id } });
            Assert.That(CaseValidation.Validate(c), Is.Empty);

            both.Text = "Hollen said it; it was seen.";
            Assert.That(CaseValidation.Validate(c), Has.Some.Contains("one per line"));
        }

        [Test]
        public void Validation_FlagsAStatementThatDoesntNameItsSpeaker()
        {
            ClueDefinition said = Clue("said");
            said.Speaker = "Mira";
            said.Text = "The master took drops.";
            Assert.That(said.Kind, Is.EqualTo(JournalLineKind.Statement));
            Assert.That(CaseValidation.Validate(Case(said)), Has.Some.Contains("doesn't start with who said it"));
        }

        [Test]
        public void Validation_FlagsAGateWithoutACheck() =>
            Assert.That(CaseValidation.Validate(Case(Clue("a", gated: true))), Has.Some.Contains("gated by a check"));
    }
}
