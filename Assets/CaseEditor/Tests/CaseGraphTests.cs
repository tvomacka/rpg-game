using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace CaseEditor.Tests
{
    /// <summary>
    /// The case graph (#70) on a small case: the five columns and the layout, the line styles, highlight, "what if
    /// missed" and the skill filter, the window's view and the HTML export.
    /// </summary>
    public class CaseGraphTests
    {
        private const string Sense = "Keen Sense";
        private const string Who = "Who? Ann", How = "How? Poison", Wrong = "How? Fall";

        /// <summary>
        /// Three places: the hall gives a, b and a clue that points nowhere; the study gives c and, with Keen Sense only,
        /// d; Ann says s, which set side by side with a is a contradiction. Who: a, b and the contradiction. How (right):
        /// c and d, both only in the study. A wrong answer: b. Endings: right needs Who and How; wrong needs the wrong How.
        /// </summary>
        private static CaseModel Small()
        {
            var c = new CaseModel { Id = "small", Title = "Small", Skills = { Sense } };
            Clue(c, "a", "Hall", "Mud on the hall floor, still wet.");
            Clue(c, "b", "Hall", "A torn glove by the door.");
            Clue(c, "lonely", "Hall", "A painting of a ship.");
            Clue(c, "c", "Study", "An empty vial under the desk.");
            Clue(c, "d", "Study", "A bitter smell in the cup.").CheckSkill = Sense;
            c.FindClue("d").FoundOnlyIfCheckPasses = true;
            Clue(c, "s", "Ann", "Ann says she never left the study.").Speaker = "Ann";
            Clue(c, "clash", "Ann", "The mud says otherwise.").SideBySide.AddRange(new[] { "s", "a" });
            c.Conclusions.Add(new ConclusionModel { Question = "Who?", Answer = "Ann", NeededForRightEnding = true, SupportedBy = { "a", "b", "clash" } });
            c.Conclusions.Add(new ConclusionModel { Question = "How?", Answer = "Poison", NeededForRightEnding = true, SupportedBy = { "c", "d" } });
            c.Conclusions.Add(new ConclusionModel { Question = "How?", Answer = "Fall", SupportedBy = { "b" } });
            c.Conclusions.Add(new ConclusionModel { Question = "How?", Answer = "Nobody points here" });
            c.Endings.Add(new EndingModel { Id = "right", Title = "Solved", IsRight = true, Ways = { Way(new[] { Who }, new[] { How }) } });
            c.Endings.Add(new EndingModel { Id = "wrong", Title = "An accident", Outcome = "Wrong", Ways = { Way(new[] { Wrong }) } });
            return c;
        }

        private static ClueModel Clue(CaseModel c, string id, string place, string text)
        {
            var clue = new ClueModel { Id = id, Text = text };
            c.Clues.Add(clue);
            c.Sources.Add(new ClueSource { ClueId = id, Where = place + " › Look", Place = place, Routes = { Route.Open } });
            return clue;
        }

        private static EndingWay Way(params string[][] groups)
        {
            var w = new EndingWay();
            foreach (string[] g in groups) w.OneOfEach.Add(g.ToList());
            return w;
        }

        private static GraphState Evaluate(CaseGraph g, string[] skills, params string[] missed) => g.Evaluate(skills, missed);

        [Test]
        public void EveryNode_IsPlacedInItsColumn_WithoutOverlap_AndLinesRunLeftToRight()
        {
            CaseGraph g = CaseGraph.Build(Small());
            Assert.That(g.Nodes.GroupBy(n => n.Column).ToDictionary(x => x.Key, x => x.Count()), Is.EquivalentTo(new Dictionary<GraphColumn, int>
            {
                [GraphColumn.Place] = 3, [GraphColumn.Clue] = 6, [GraphColumn.Contradiction] = 1, [GraphColumn.Conclusion] = 3, [GraphColumn.Ending] = 2,
            }), "An answer nothing points to and the right ending doesn't need is left out");
            foreach (GraphNode n in g.Nodes)
            {
                Assert.That(n.X, Is.EqualTo(CaseGraph.ColumnX[(int)n.Column]), n.Id);
                Assert.That(n.Y + n.H, Is.LessThanOrEqualTo(g.Height), n.Id);
            }

            foreach (var column in g.Nodes.GroupBy(n => n.Column))
            {
                var ys = column.Select(n => n.Y).OrderBy(y => y).ToList();
                for (int i = 1; i < ys.Count; i++) Assert.That(ys[i] - ys[i - 1], Is.GreaterThanOrEqualTo(CaseGraph.NodeHeight), $"Overlap in {column.Key}");
            }

            foreach (GraphEdge e in g.Edges) Assert.That(g.Find(e.From).Column, Is.LessThan(g.Find(e.To).Column), $"{e.From} → {e.To}");
        }

        [Test]
        public void TheLines_CarryTheGates_SkillsAndWrongAnswers_AndAClueThatPointsNowhere_IsMarked()
        {
            CaseGraph g = CaseGraph.Build(Small());
            Assert.That(g.Edges.Single(e => e.To == "c:d").Skills, Is.EqualTo(new[] { Sense }));
            Assert.That(g.Edges.Where(e => e.To == "c:a").Single().Skills, Is.Empty);
            Assert.That(g.Edges.Single(e => e.From == "c:b" && e.To == "k:" + Wrong).Herring);
            Assert.That(g.Edges.Single(e => e.From == "c:b" && e.To == "k:" + Who).Herring, Is.False);
            Assert.That(g.Edges.Where(e => e.To == "x:clash").Select(e => e.From), Is.SupersetOf(new[] { "c:s", "c:a" }), "A contradiction needs both statements");
            Assert.That(g.Find("c:lonely").Orphan);
            Assert.That(g.Find("c:s").Orphan, Is.False, "A statement set side by side points somewhere");
            Assert.That(CaseGraph.Mark(Sense), Is.EqualTo("KS"));
        }

        [Test]
        public void TheNodes_ShowReadableNames_AndTheDetailKeepsTheClueId()
        {
            CaseGraph g = CaseGraph.Build(Small());
            Assert.That(g.Find("c:a").Label, Is.EqualTo("Mud on the hall floor, still wet."));
            Assert.That(g.Find("c:a").Detail, Does.Contain("Clue a").And.Contain("Points to: Who? Ann"));
            Assert.That(g.Find("p:Hall").Label, Is.EqualTo("Hall"));
            Assert.That(g.Find("k:" + How).Label, Is.EqualTo("Poison"));
            Assert.That(g.Find("e:right").Label, Is.EqualTo("Solved"));
            Assert.That(g.Find("c:lonely").Detail, Does.Contain("Points to no answer"));
        }

        [Test]
        public void AClueLabel_IsTheTextThePlayerReads_AndAnEndingThatIsntRight_ShowsItsOutcome()
        {
            CaseModel c = Small();
            c.FindClue("a").Text = "Mud on the floor, {age:x} old.";
            c.FindClue("a").ShownText = "Mud on the floor, a day old.";
            CaseGraph g = CaseGraph.Build(c);
            Assert.That(g.Find("c:a").Label, Is.EqualTo("Mud on the floor, a day old."));
            Assert.That(g.Find("c:a").Detail, Does.Not.Contain("{"));
            Assert.That(g.Find("e:wrong").Outcome, Is.EqualTo("wrong"));
            Assert.That(g.Find("e:right").Outcome, Is.Null);

            var view = new CaseGraphView();
            view.Show(g);
            Assert.That(view.Badge("e:wrong"), Is.EqualTo("wrong"), "Not reachable or blocked, which would read like a problem");
            Assert.That(view.Badge("e:right"), Is.EqualTo("reachable"));
            Assert.That(CaseReportHtml.Write(c, CaseChecks.Run(c)), Does.Contain("n.herring?n.outcome"));
        }

        /// <summary>
        /// Each kind of check result lands on the nodes it is about: few clues on the answer, an unfindable clue on the
        /// clue, an undefined fact on the clue whose text uses it, a skill-blocked right ending on the answer and the ending.
        /// </summary>
        [Test]
        public void CheckResults_LandOnTheNodesTheyAreAbout_AndTheWindowListsThem()
        {
            CaseModel c = Small();
            c.Clues.Add(new ClueModel { Id = "lost", Text = "Nobody finds this." });
            c.Texts.Add(new TextUse { Where = "Clue b", Text = "at {hour}", FactKeys = { "hour" }, ClueId = "b" });
            c.Conclusions[1].SupportedBy = new List<string> { "d" };
            List<CaseFinding> findings = CaseChecks.Run(c);
            CaseGraph g = CaseGraph.Build(c, findings);
            string[] Codes(string id) => g.Find(id).Findings.Select(f => f.Code).Distinct().ToArray();

            Assert.That(Codes("k:" + How), Is.EquivalentTo(new[] { CaseChecks.FewClues, CaseChecks.BlockedForSkills }), "Poison has one clue, d, which needs Keen Sense");
            Assert.That(Codes("e:right"), Is.EqualTo(new[] { CaseChecks.BlockedForSkills }));
            Assert.That(Codes("c:lost"), Is.EqualTo(new[] { CaseChecks.UnfindableClue }));
            Assert.That(Codes("c:b"), Is.EqualTo(new[] { CaseChecks.UndefinedFact }));
            Assert.That(g.Find("c:a").Findings, Is.Empty, "A node with no findings shows nothing extra");
            Assert.That(g.Find("k:" + How).Worst, Is.EqualTo(Severity.Error));
            Assert.That(g.Find("k:" + How).Label.Length, Is.LessThanOrEqualTo(g.Find("k:" + Who).Label.Length + 40));

            var view = new CaseGraphView();
            view.Show(g);
            view.ClickNode("c:lost");
            Assert.That(view.FindingLines, Is.EqualTo(g.Find("c:lost").Findings.Select(f => f.Message)), "The check's own message, as in the Checks tab");
            view.ClickNode("c:a");
            Assert.That(view.FindingLines, Is.Empty);

            string html = CaseReportHtml.Write(c, findings);
            Assert.That(html, Does.Contain("class=\"icon icon-Error\"").And.Contain("\"sev\":\"Warning\""));
        }

        [Test]
        public void TheLayout_KeepsClueNextToTheirPlace_WithBarycenterOrdering()
        {
            CaseGraph g = CaseGraph.Build(Small());
            float hall = g.Find("p:Hall").Y, study = g.Find("p:Study").Y;
            float a = g.Find("c:a").Y, c = g.Find("c:c").Y;
            Assert.That(hall < study == a < c, "The hall's clues and the study's clues are in the same order as the places");
        }

        [Test]
        public void WithNothingMissed_EveryAnswerKeepsItsClues_AndTheRightEndingIsReachable()
        {
            GraphState s = Evaluate(CaseGraph.Build(Small()), new[] { Sense });
            Assert.That(s.CluesLeft["k:" + Who], Is.EqualTo(3));
            Assert.That(s.CluesLeft["k:" + How], Is.EqualTo(2));
            Assert.That(s.Reachable["e:right"] && s.Reachable["e:wrong"]);
        }

        [Test]
        public void TakingAwayAPlace_BlocksTheAnswersItAloneSupports()
        {
            CaseGraph g = CaseGraph.Build(Small());
            GraphState s = Evaluate(g, new[] { Sense }, "p:Study");
            Assert.That(s.CluesLeft["k:" + How], Is.Zero, "Only the study gives c and d");
            Assert.That(s.CluesLeft["k:" + Who], Is.EqualTo(3), "The study gives nothing for Who");
            Assert.That(s.Reachable["e:right"], Is.False);
            Assert.That(s.Reachable["e:wrong"]);
            Assert.That(s.IsLost(g.Find("p:Study")) && s.IsLost(g.Find("c:c")));
            Assert.That(g.IsLost(g.Edges.First(e => e.From == "p:Study"), s));
        }

        [Test]
        public void TakingAwayAClue_LosesWhatNeedsIt()
        {
            CaseGraph g = CaseGraph.Build(Small());
            GraphState s = Evaluate(g, new[] { Sense }, "c:a");
            Assert.That(s.Found, Does.Not.Contain("a").And.Not.Contain("clash"), "The contradiction needs both sides");
            Assert.That(s.CluesLeft["k:" + Who], Is.EqualTo(1));
            Assert.That(Evaluate(g, new[] { Sense }, "c:a", "c:b").Reachable["e:right"], Is.False);
        }

        [Test]
        public void ASkillOff_LosesTheCluesOnlyItFinds_AndTheirLines()
        {
            CaseGraph g = CaseGraph.Build(Small());
            GraphState s = Evaluate(g, new string[0]);
            Assert.That(s.Found, Does.Not.Contain("d"));
            Assert.That(s.CluesLeft["k:" + How], Is.EqualTo(1));
            Assert.That(g.IsLost(g.Edges.Single(e => e.To == "c:d"), s));
            Assert.That(s.Found, Is.EquivalentTo(CaseReachability.Findable(Small(), new string[0])), "The same rule as the checks");
        }

        [Test]
        public void MissedPlacesAndClues_AreReachabilitysOwn_NotTheGraphs()
        {
            CaseModel c = Small();
            Assert.That(CaseReachability.Findable(c, c.Skills, missedPlaces: new[] { "Hall" }), Is.EquivalentTo(new[] { "c", "d", "s" }));
            Assert.That(CaseReachability.Findable(c, c.Skills, missedClues: new[] { "s" }), Does.Not.Contain("clash"));
        }

        [Test]
        public void ANodesHighlight_IsEverythingThatFeedsIt_AndEverythingItFeeds()
        {
            CaseGraph g = CaseGraph.Build(Small());
            Assert.That(g.Connected("x:clash"), Is.EquivalentTo(new[] { "x:clash", "c:s", "c:a", "p:Ann", "p:Hall", "k:" + Who, "e:right" }));
        }

        [Test]
        public void TheWindowsView_TakesAwayAPlaceInMissMode_AndFiltersSkills()
        {
            var view = new CaseGraphView();
            view.Show(CaseGraph.Build(Small()));
            view.ClickNode("c:a");
            Assert.That(view.Lit, Does.Contain("x:clash"), "Highlight mode selects and lights");
            view.SetMissMode(true);
            view.ClickNode("p:Study");
            Assert.That(view.State.Reachable["e:right"], Is.False);
            view.ClickNode("p:Study");
            Assert.That(view.State.Reachable["e:right"], Is.True, "A second click gives it back");
            view.SetSkill(Sense, false);
            Assert.That(view.State.Found, Does.Not.Contain("d"));
        }

        [Test]
        public void TheExport_DrawsEveryNodeWhereTheLayoutPutIt_AndCarriesTheRuleAndTheGuard()
        {
            CaseModel c = Small();
            c.Clues[0].Text = "</script><b>x</b>";
            CaseGraph g = CaseGraph.Build(c);
            string html = CaseReportHtml.Write(c, CaseChecks.Run(c));
            foreach (GraphNode n in g.Nodes)
                Assert.That(html, Does.Contain($"transform=\"translate({n.X.ToString("0.#", CultureInfo.InvariantCulture)},{n.Y.ToString("0.#", CultureInfo.InvariantCulture)})\""), n.Id);
            Assert.That(Regex.Matches(html, "<script>").Count, Is.EqualTo(1));
            Assert.That(html, Does.Not.Contain("</script><b>"), "Text can't end the script or add markup");
            Assert.That(html, Does.Contain("\"conditions\":[").And.Contain("\"expected\":["));
            Assert.That(html, Does.Contain("id=\"graph\""));
        }
    }
}
