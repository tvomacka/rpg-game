using System.Collections.Generic;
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
            c.Title = id + " title";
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
            Assert.That(state.TryGrant(Clue("desk_trace"), null), Is.True);
            Assert.That(state.TryGrant(Clue("desk_trace"), null), Is.False);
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
        public void DefaultSkills_OneMvpCheckPasses_AndOneFails()
        {
            var def = ScriptableObject.CreateInstance<PlayerSkillsDefinition>();
            _created.Add(def);
            PlayerSkills skills = def.CreateRuntime();
            Assert.That(skills.Passes(new SkillCheck(Skill.ArcaneSense)), Is.True, "Arcane Sense should pass by default");
            Assert.That(skills.Passes(new SkillCheck(Skill.Medicine)), Is.False, "Medicine should fail by default");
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

        // ---------- Clues that build up from observations ----------

        /// <summary>Like the trace around the desk: an ordinary sight, two unusual ones and a comparison of the sills.</summary>
        private ClueDefinition Trace()
        {
            ClueDefinition c = Clue("desk_trace");
            c.Text = "";
            c.Observations.Add(new ClueObservation { Id = "far_sill", Text = "far: green" });
            c.Observations.Add(new ClueObservation { Id = "desk_sill", Text = "desk: withered", RevealsClue = true });
            c.Observations.Add(new ClueObservation { Id = "inkstand", Text = "inkstand: tarnished", RevealsClue = true });
            c.Observations.Add(new ClueObservation { Id = "comparison", Text = "fades", Requires = new[] { "desk_sill", "far_sill" } });
            return c;
        }

        [Test]
        public void AnOrdinarySightAlone_MakesNoJournalEntry()
        {
            var state = new CaseState();
            ClueDefinition trace = Trace();
            var found = new List<ClueDefinition>();
            state.OnClueFound += found.Add;

            Assert.That(state.Observe(trace, "far_sill"), Is.True, "The sight is still remembered");
            Assert.That(state.HasClue(trace), Is.False, "Healthy plants alone shouldn't make an entry");
            Assert.That(found, Is.Empty);
            Assert.That(state.Observe(trace, "far_sill"), Is.False, "Seeing the same thing twice adds nothing");
        }

        [Test]
        public void TheFirstUnusualSight_FindsTheClueOnce_LaterOnesUpdateIt()
        {
            var state = new CaseState();
            ClueDefinition trace = Trace();
            var found = new List<ClueDefinition>();
            var updated = new List<ClueDefinition>();
            state.OnClueFound += found.Add;
            state.OnClueUpdated += updated.Add;

            state.Observe(trace, "inkstand");
            Assert.That(found, Is.EqualTo(new[] { trace }));
            state.Observe(trace, "desk_sill");
            state.Observe(trace, "far_sill");
            Assert.That(found, Is.EqualTo(new[] { trace }), "Found once, however many lines it gains");
            Assert.That(updated.Count, Is.EqualTo(2));
            Assert.That(state.FoundClues.Count, Is.EqualTo(1));
        }

        [Test]
        public void UnknownOrDerivedObservations_CantBeSeenDirectly()
        {
            var state = new CaseState();
            ClueDefinition trace = Trace();
            Assert.That(state.Observe(trace, "nonsense"), Is.False);
            Assert.That(state.Observe(trace, "comparison"), Is.False, "The comparison follows from the sills");
            Assert.That(state.SeenObservations(trace), Is.Empty);
        }

        private static IEnumerable<TestCaseData> SightOrders()
        {
            string[][] orders =
            {
                new[] { "far_sill", "desk_sill", "inkstand" }, new[] { "far_sill", "inkstand", "desk_sill" },
                new[] { "desk_sill", "far_sill", "inkstand" }, new[] { "desk_sill", "inkstand", "far_sill" },
                new[] { "inkstand", "far_sill", "desk_sill" }, new[] { "inkstand", "desk_sill", "far_sill" },
            };
            foreach (string[] order in orders)
                yield return new TestCaseData((object)order).SetName("LinesAddUp_" + string.Join("_then_", order));
        }

        [Test, TestCaseSource(nameof(SightOrders))]
        public void LinesAddUpInAnyOrder_AndTheComparisonComesOnlyAfterBothSills(string[] order)
        {
            var state = new CaseState();
            var skills = new PlayerSkills();
            ClueDefinition trace = Trace();
            var seenSoFar = new HashSet<string>();

            foreach (string sight in order)
            {
                state.Observe(trace, sight);
                seenSoFar.Add(sight);
                bool bothSills = seenSoFar.Contains("desk_sill") && seenSoFar.Contains("far_sill");
                bool unusual = seenSoFar.Contains("desk_sill") || seenSoFar.Contains("inkstand");

                Assert.That(state.HasClue(trace), Is.EqualTo(unusual), $"After {string.Join(", ", seenSoFar)}: found?");
                Assert.That(state.HasSeen(trace, "comparison"), Is.EqualTo(bothSills), $"After {string.Join(", ", seenSoFar)}: comparison?");
                string text = ClueText.Journal(trace, state);
                foreach (string s in seenSoFar)
                    Assert.That(text, Does.Contain(trace.FindObservation(s).Text), $"Line for {s} missing");
                Assert.That(text.Contains("fades"), Is.EqualTo(bothSills));
            }

            // Lines in the order seen, the comparison right after the second sill.
            var expected = new List<string>();
            foreach (string sight in order)
            {
                expected.Add(sight);
                if (expected.Contains("desk_sill") && expected.Contains("far_sill") && !expected.Contains("comparison"))
                    expected.Add("comparison");
            }

            Assert.That(state.SeenObservations(trace), Is.EqualTo(expected));
        }

        [Test]
        public void Validation_FlagsBadObservations()
        {
            ClueDefinition neverFound = Trace();
            foreach (ClueObservation o in neverFound.Observations) o.RevealsClue = false;
            Assert.That(CaseValidation.Validate(Case(neverFound)), Has.Some.Contains("can never be found"));

            ClueDefinition badRequire = Trace();
            badRequire.Observations[3].Requires = new[] { "desk_sill", "nope" };
            Assert.That(CaseValidation.Validate(Case(badRequire)), Has.Some.Contains("requires unknown 'nope'"));

            Assert.That(CaseValidation.Validate(Case(Trace())), Is.Empty, "A text-less clue made of observations is fine");
        }

        // ---------- Validation (catches broken case data) ----------

        private CaseDefinition Case(params ClueDefinition[] clues)
        {
            var c = ScriptableObject.CreateInstance<CaseDefinition>();
            c.Id = "test";
            c.Clues.AddRange(clues);
            _created.Add(c);
            return c;
        }

        private ClueDefinition Magical(string id, string working, int tier = 3, float age = 12f, Vector3 pos = default)
        {
            ClueDefinition c = Clue(id);
            c.IsMagical = true;
            c.Trace = new TraceData { WorkingId = working, Tier = tier, AgeHours = age, DiagramPosition = pos, AffectedObjects = new[] { "X" } };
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
        public void Validation_FlagsOneWorkingDescribedTwoWays() =>
            Assert.That(CaseValidation.Validate(Case(Magical("a", "w", tier: 3), Magical("b", "w", tier: 4))),
                Has.Some.Contains("describe it differently"));

        [Test]
        public void Validation_FlagsAGateWithoutACheck() =>
            Assert.That(CaseValidation.Validate(Case(Clue("a", gated: true))), Has.Some.Contains("gated by a check"));
    }
}
