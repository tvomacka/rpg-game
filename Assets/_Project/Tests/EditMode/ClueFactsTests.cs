using System.Collections.Generic;
using NUnit.Framework;
using RpgGame.Investigation;
using UnityEngine;

namespace RpgGame.Tests.EditMode
{
    /// <summary>Facts live once in the clue data and are inserted into texts; findings don't repeat the base text.</summary>
    public class ClueFactsTests
    {
        private readonly List<Object> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private ClueDefinition Clue(string id, string text, params (string Key, string Value)[] facts)
        {
            var c = ScriptableObject.CreateInstance<ClueDefinition>();
            c.Id = id;
            c.Title = id;
            c.Text = text;
            foreach ((string k, string v) in facts) c.Facts.Add(new ClueFact { Key = k, Value = v });
            _created.Add(c);
            return c;
        }

        private ClueDefinition Layer(string id, string working, float age, Vector3 at)
        {
            ClueDefinition c = Clue(id, "x");
            c.IsMagical = true;
            c.Trace = new TraceData { WorkingId = working, AgeHours = age, Tier = 1, DiagramPosition = at, AffectedObjects = new[] { "o" } };
            return c;
        }

        private CaseDefinition Case(params ClueDefinition[] clues)
        {
            var c = ScriptableObject.CreateInstance<CaseDefinition>();
            c.Id = "test";
            c.Clues.AddRange(clues);
            _created.Add(c);
            return c;
        }

        [Test]
        public void AFact_IsInsertedEverywhere_FromOneValue()
        {
            ClueDefinition clock = Clue("clock", "It stopped at {stopped_at}.", ("stopped_at", "9:40"));
            CaseDefinition c = Case(clock);
            Assert.That(ClueText.BaseText(clock, c), Is.EqualTo("It stopped at 9:40."));
            Assert.That(ClueFacts.Resolve("Its hands show {stopped_at}.", c, new[] { clock }), Is.EqualTo("Its hands show 9:40."));

            clock.Facts[0].Value = "10:15"; // change it once ...
            Assert.That(ClueText.BaseText(clock, c), Is.EqualTo("It stopped at 10:15."), "... and every text follows");
            Assert.That(ClueFacts.Resolve("Its hands show {stopped_at}.", c, new[] { clock }), Is.EqualTo("Its hands show 10:15."));
        }

        [Test]
        public void ACapitalisedPlaceholder_CapitalisesTheValue() =>
            Assert.That(ClueFacts.Resolve("{Amount} of it is gone.", null, new[] { Clue("drops", "", ("amount", "half")) }),
                Is.EqualTo("Half of it is gone."));

        [Test]
        public void AnUnknownPlaceholder_IsLeftForValidationToFind()
        {
            ClueDefinition c = Clue("a", "Stopped at {nope}.");
            CaseDefinition caseDef = Case(c);
            Assert.That(ClueText.BaseText(c, caseDef), Is.EqualTo("Stopped at {nope}."));
            Assert.That(CaseValidation.Validate(caseDef), Has.Some.Contains("unknown placeholder {nope}"));
        }

        [Test]
        public void TraceAgesAndLayerCounts_ComeFromTheTraceData()
        {
            var circle = new Vector3(1f, 0f, 2f);
            ClueDefinition fired = Layer("fired", "w_fired", 12.5f, circle);
            ClueDefinition drawn = Layer("drawn", "w_drawn", 35f, circle);
            ClueDefinition elsewhere = Layer("elsewhere", "w_other", 3f, Vector3.zero);
            CaseDefinition c = Case(fired, drawn, elsewhere);

            Assert.That(ClueFacts.Resolve("{Layers:w_fired} layers: {age:w_fired} and {age:w_drawn} old.", c),
                Is.EqualTo("Two layers: about half a day and about a day and a half old."));
            Assert.That(ClueFacts.Resolve("{layers:w_other}", c), Is.EqualTo("one"));

            drawn.Trace.AgeHours = 60f; // the data changes, the text follows
            Assert.That(ClueFacts.Resolve("{age:w_drawn}", c), Is.EqualTo("about two days and a half"));
        }

        [TestCase(1f, "about an hour")]
        [TestCase(3f, "about three hours")]
        [TestCase(12.5f, "about half a day")]
        [TestCase(24f, "about a day")]
        [TestCase(35f, "about a day and a half")]
        [TestCase(48f, "about two days")]
        public void RoughAge_ReadsLikeArcaneSense(float hours, string expected) =>
            Assert.That(ClueFacts.RoughAge(hours), Is.EqualTo(expected));

        // ---------- A finding adds only what the skill reveals ----------

        [Test]
        public void TheOldClockFinding_IsCaughtRepeatingTheStopTime()
        {
            const string baseText = "The wall clock beside the desk stopped at 9:40. Its spring is seized solid.";
            List<string> repeats = CaseValidation.FindingRepeats(
                "The spring was seized by a draw, not broken. The hands stopped at 9:40.", baseText, new[] { "9:40" });
            Assert.That(repeats, Has.Some.Contains("9:40"));
        }

        [Test]
        public void ARepeatedSentence_IsCaught() =>
            Assert.That(CaseValidation.FindingRepeats("Its spring is seized solid. Also a draw.",
                "The clock stopped. Its spring is seized solid.", null), Has.Some.Contains("sentence"));

        [Test]
        public void AFindingThatOnlyAdds_IsClean() =>
            Assert.That(CaseValidation.FindingRepeats("The spring was seized by a draw, not broken.",
                "The wall clock beside the desk stopped at 9:40. Its spring is seized solid.", new[] { "9:40" }), Is.Empty);

        [Test]
        public void Validation_FlagsAFindingThatRepeatsItsBaseText()
        {
            ClueDefinition clock = Clue("clock", "Stopped at {stopped_at}.", ("stopped_at", "9:40"));
            clock.Check = new SkillCheck(Skill.ArcaneSense);
            clock.CheckText = "Seized by a draw at {stopped_at}.";
            Assert.That(CaseValidation.Validate(Case(clock)), Has.Some.Contains("repeats the value \"9:40\""));
        }
    }
}
