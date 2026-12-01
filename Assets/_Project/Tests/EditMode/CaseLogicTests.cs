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

        // ---------- Text ----------

        [Test]
        public void ArcaneSenseText_ShowsOnlyWhenTheCheckPasses()
        {
            ClueDefinition clock = Clue("stopped_clock", new SkillCheck(Skill.ArcaneSense), "seized by a draw, not broken");
            var skills = new PlayerSkills(arcaneSense: 1, medicine: 0);

            string pass = ClueText.Journal(clock, skills);
            Assert.That(pass, Does.StartWith(clock.Text));
            Assert.That(pass, Does.Contain("[Arcane Sense] seized by a draw, not broken"));

            skills.Toggle(Skill.ArcaneSense);
            Assert.That(ClueText.Journal(clock, skills), Is.EqualTo(clock.Text));
        }

        [Test]
        public void MedicineText_ShowsOnlyWhenTheCheckPasses()
        {
            ClueDefinition mira = Clue("mira_mind_working", new SkillCheck(Skill.Medicine), "a Mind working, not illness");
            var skills = new PlayerSkills(arcaneSense: 1, medicine: 0);
            Assert.That(ClueText.Journal(mira, skills), Does.Not.Contain("Mind working"));
            skills.Toggle(Skill.Medicine);
            Assert.That(ClueText.Journal(mira, skills), Does.Contain("[Medicine] a Mind working, not illness"));
        }

        [Test]
        public void InspectText_AddsSkillReadings_ForFoundCluesOnly()
        {
            ClueDefinition circle = Clue("chalk_circle");
            ClueDefinition layers = Clue("circle_two_layers", new SkillCheck(Skill.ArcaneSense), gated: true);
            ClueDefinition[] clues = { circle, layers };

            var untrained = new PlayerSkills(0, 0);
            var state = new CaseState();
            foreach (ClueDefinition c in clues) state.TryGrant(c, untrained);
            Assert.That(ClueText.Inspect("A chalk circle.", clues, state, untrained), Is.EqualTo("A chalk circle."));

            var trained = new PlayerSkills(1, 0);
            foreach (ClueDefinition c in clues) state.TryGrant(c, trained);
            Assert.That(ClueText.Inspect("A chalk circle.", clues, state, trained),
                Is.EqualTo("A chalk circle.\n\n[Arcane Sense] circle_two_layers text"));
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
                string text = ClueText.Journal(trace, skills, state);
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
