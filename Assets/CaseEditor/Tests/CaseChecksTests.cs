using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace CaseEditor.Tests
{
    /// <summary>
    /// The case report's checks (#66) on small cases built for each rule: a case where everything is reachable, a clue
    /// nobody can find, a fact nobody defines, a conclusion with a single clue, and a right ending blocked without a skill.
    /// </summary>
    public class CaseChecksTests
    {
        private const string Sense = "Sense", Healing = "Healing";

        /// <summary>
        /// A small case that passes every check: two skills; three clues for each of the two conclusions, each findable
        /// without skills, and one optional reading per skill.
        /// </summary>
        private static CaseModel Reachable()
        {
            var c = new CaseModel { Id = "test", Title = "Test", Skills = { Sense, Healing } };
            foreach (string id in new[] { "a", "b", "c", "d", "e", "f" }) AddClue(c, id);
            AddClue(c, "sensed", Route.Open, skill: Sense, onlyIfCheck: true);
            AddClue(c, "healed", Route.Open, skill: Healing, onlyIfCheck: true);
            c.Facts.Add(new FactModel { Key = "time", Value = "21:40", DefinedBy = "a" });
            c.Texts.Add(new TextUse { Where = "Clue a", Text = "at {time}", FactKeys = { "time" } });
            c.Conclusions.Add(new ConclusionModel { Question = "Who?", Answer = "X", NeededForRightEnding = true, SupportedBy = { "a", "b", "c" } });
            c.Conclusions.Add(new ConclusionModel { Question = "How?", Answer = "Y", NeededForRightEnding = true, SupportedBy = { "d", "e", "f", "sensed" } });
            c.Conclusions.Add(new ConclusionModel { Question = "How?", Answer = "Z", SupportedBy = { "healed" } });
            c.Endings.Add(new EndingModel { Id = "right", IsRight = true, Needs = { "Who? X; How? Y" } });
            return c;
        }

        private static ClueModel AddClue(CaseModel c, string id, Route route = null, string skill = null, bool onlyIfCheck = false)
        {
            var clue = new ClueModel { Id = id, Text = id, CheckSkill = skill, FoundOnlyIfCheckPasses = onlyIfCheck };
            c.Clues.Add(clue);
            c.Sources.Add(new ClueSource { ClueId = id, Where = "here", Routes = { route ?? Route.Open } });
            return clue;
        }

        private static Route Needs(string skill = null, params string[] anyOf)
        {
            var r = new Route();
            if (skill != null) r.Skills.Add(skill);
            if (anyOf.Length > 0) r.ClueGroups.Add(anyOf.ToList());
            return r;
        }

        private static List<string> Keys(CaseModel c) => CaseChecks.Run(c).Select(f => f.Key).ToList();

        [Test]
        public void AReachableCase_HasNoFindings()
        {
            Assert.That(CaseChecks.Run(Reachable()), Is.Empty);
        }

        [Test]
        public void AClueNoObjectOrConversationGives_IsUnfindable()
        {
            CaseModel c = Reachable();
            c.Clues.Add(new ClueModel { Id = "lost" });
            Assert.That(Keys(c), Is.EqualTo(new[] { "unfindable-clue:lost" }));
        }

        [Test]
        public void AClueBehindAClueNobodyCanFind_IsUnfindableToo()
        {
            CaseModel c = Reachable();
            AddClue(c, "locked", Needs(anyOf: "key"));
            AddClue(c, "key", Needs(anyOf: "locked")); // each waits for the other
            Assert.That(Keys(c), Is.EquivalentTo(new[] { "unfindable-clue:locked", "unfindable-clue:key" }));
        }

        [Test]
        public void AConversationNobodyReaches_GivesNothing()
        {
            CaseModel c = Reachable();
            c.Clues.Add(new ClueModel { Id = "said" });
            c.Sources.Add(new ClueSource { ClueId = "said", Kind = SourceKind.Conversation, Where = "unreached node" });
            Assert.That(Keys(c), Is.EqualTo(new[] { "unfindable-clue:said" }));
        }

        [Test]
        public void TheClueGates_AreFollowed_SideBySideRecordedAfterAndFoundOnlyByCheck()
        {
            CaseModel c = Reachable();
            AddClue(c, "both").SideBySide.AddRange(new[] { "a", "sensed" });
            AddClue(c, "after").RecordedOnlyAfterAnyOf.Add("sensed");
            Assert.That(CaseReachability.Findable(c, new[] { Sense }), Does.Contain("both").And.Contain("after"));
            Assert.That(CaseReachability.Findable(c, new string[0]), Does.Not.Contain("both").And.Not.Contain("after").And.Not.Contain("sensed"),
                "Without Sense, 'sensed' is never found, so nothing that waits for it is either");
        }

        /// <summary>A clue whose check only adds a finding is found without the skill; the route's skill is what gates it.</summary>
        [Test]
        public void ACheckThatOnlyAddsAFinding_DoesNotHideTheClue_ButARouteSkillDoes()
        {
            CaseModel c = Reachable();
            AddClue(c, "finding", skill: Healing);
            AddClue(c, "action", Needs(Healing));
            HashSet<string> none = CaseReachability.Findable(c, new string[0]);
            Assert.That(none, Does.Contain("finding"));
            Assert.That(none, Does.Not.Contain("action"));
        }

        [Test]
        public void AFactUsedButNotDefined_IsAnError()
        {
            CaseModel c = Reachable();
            c.Texts.Add(new TextUse { Where = "Ending right", Text = "at {hour}", FactKeys = { "hour" } });
            List<CaseFinding> f = CaseChecks.Run(c);
            Assert.That(f.Select(x => x.Key), Is.EqualTo(new[] { "undefined-fact:hour" }));
            Assert.That(f[0].Severity, Is.EqualTo(Severity.Error));
            Assert.That(f[0].Message, Does.Contain("Ending right"), "It says where the key is used");
        }

        [Test]
        public void ANeededConclusionWithASingleClue_IsAWarning_AndAWrongAnswerIsNotCounted()
        {
            CaseModel c = Reachable();
            c.Conclusions[0].SupportedBy.RemoveRange(1, 2);
            List<CaseFinding> f = CaseChecks.Run(c);
            Assert.That(f.Select(x => x.Key), Is.EqualTo(new[] { "few-clues:Who? X" }), "'How? Z' has one clue too, but the right ending doesn't need it");
            Assert.That(f[0].Severity, Is.EqualTo(Severity.Warning));
        }

        [Test]
        public void TheRightEnding_IsBlocked_ForEachSkillSetWithoutTheSkillItsOnlyClueNeeds()
        {
            CaseModel c = Reachable();
            c.Conclusions[1].SupportedBy = new List<string> { "sensed" };
            List<string> blocked = CaseChecks.Run(c).Where(x => x.Code == CaseChecks.BlockedForSkills).Select(x => x.Subject).ToList();
            Assert.That(blocked, Is.EquivalentTo(new[] { "no skills: How? Y", "Healing only: How? Y" }));
        }

        [Test]
        public void ABlockedSkillSet_IsNotReported_WhenAnotherClueCoversTheConclusion()
        {
            CaseModel c = Reachable();
            Assert.That(c.Conclusions[1].SupportedBy, Does.Contain("sensed"));
            Assert.That(Keys(c).Where(k => k.StartsWith(CaseChecks.BlockedForSkills)), Is.Empty);
        }

        [Test]
        public void TheSkillSets_AreEveryCombination()
        {
            var sets = CaseReachability.SkillSets(new[] { Sense, Healing });
            Assert.That(sets.Select(s => CaseReachability.Describe(s, new[] { Sense, Healing })),
                Is.EquivalentTo(new[] { "no skills", "Sense only", "Healing only", "all skills" }));
        }

        [Test]
        public void TheFindings_ListErrorsBeforeWarnings()
        {
            CaseModel c = Reachable();
            c.Conclusions[0].SupportedBy.RemoveAt(0);
            c.Clues.Add(new ClueModel { Id = "lost" });
            Assert.That(CaseChecks.Run(c).Select(f => f.Severity), Is.EqualTo(new[] { Severity.Error, Severity.Warning }));
        }

        [Test]
        public void TheReport_HasEveryView_AndTheHtmlEscapesText()
        {
            CaseModel c = Reachable();
            c.Clues[0].Text = "<b>bold</b> & more";
            List<ReportSection> sections = CaseReport.Build(c, CaseChecks.Run(c));
            Assert.That(sections.Select(s => s.Title), Is.EquivalentTo(new[]
                { CaseReport.ClueMap, CaseReport.WhereFound, CaseReport.WhoClaims, CaseReport.Facts, CaseReport.Endings, CaseReport.Checks }));
            Assert.That(sections.All(s => s.Rows.All(r => r.Length == s.Columns.Length)), "Every row fills its table's columns");

            string html = CaseReportHtml.Write(c, CaseChecks.Run(c));
            foreach (ReportSection s in sections) Assert.That(html, Does.Contain($">{s.Title}</h2>"));
            Assert.That(html, Does.Contain("&lt;b&gt;bold&lt;/b&gt; &amp; more"));
            Assert.That(html, Does.Not.Contain("<b>bold"));
        }

        [Test]
        public void WhoClaimsWhat_ListsAStatementWithTheEntryThatSetsItAgainstAnother()
        {
            CaseModel c = Reachable();
            c.Clues[0].Speaker = "Ann";
            AddClue(c, "clash").SideBySide.AddRange(new[] { "a", "b" });
            ReportSection who = CaseReport.Build(c, CaseChecks.Run(c)).Single(s => s.Title == CaseReport.WhoClaims);
            Assert.That(who.Rows.Single(r => r[0] == "Ann")[2], Is.EqualTo("clash"));
            Assert.That(who.Rows.Single(r => r[0] == "Ann")[3], Does.StartWith("b:"));
        }
    }
}
