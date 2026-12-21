using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CaseEditor;
using NUnit.Framework;
using RpgGame.Editor;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEditor;
using UnityEngine;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The case report (#66) on this game's data: the Yarn reader that finds where conversations give clues, the first
    /// case's report and its known findings, and the tool's separation from the game (it names nothing of it).
    /// The checks themselves are tested on small cases in <c>Assets/CaseEditor/Tests</c>.
    /// </summary>
    public class CaseReportTests
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string ToolFolder = "Assets/CaseEditor";

        /// <summary>
        /// What the checks find on the first case today, each allowed here until the case is fixed (a separate issue, #66).
        /// A new finding fails the test; so does a fixed one, so this list is updated with the fix.
        /// </summary>
        private static readonly Dictionary<string, string> KnownFirstCaseFindings = new()
        {
            ["few-clues:Which school of magic? Life"] = "Accepted by the owner (#69): two clues, the heart drops and Mira's account of how she found him (pale, not a mark on him), read with the sign of a Life spell the intro teaches. No reading names the school: Arcane Sense only tells that magic was there (decision: arcane-sense-is-smell).",
            ["few-clues:Who was it aimed at? Aldric himself"] = "Only the hairs in the circle and the picked-clean hairbrush point to it.",
        };

        private static CaseDefinition Case()
        {
            var c = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            Assert.That(c, Is.Not.Null, $"No case at {CasePath}");
            return c;
        }

        private static CaseModel FirstCase() => new CaseReportSource().Load(Case().Id);

        // ---------- the Yarn reader ----------

        private static readonly Dictionary<string, List<string>> Topics = new() { ["rug"] = new List<string> { "rug_askew", "chalk_circle" } };

        private static YarnClueScan.Result Scan(string yarn) =>
            YarnClueScan.Scan(new[] { ("Test.yarn", yarn) }, new Dictionary<string, string> { ["Start"] = "Ann" },
                t => Topics.TryGetValue(t, out List<string> l) ? l : new List<string>());

        private static Route OnlyRoute(YarnClueScan.Result r, string clue) => r.Sources.Single(s => s.ClueId == clue).Routes.Single();

        [Test]
        public void AnOptionsSkillAndClueConditions_AreWhatItsLineNeeds()
        {
            var r = Scan("title: Start\n---\n-> Ask <<if skill(\"Medicine\") and has_clue(\"x\")>>\n    <<add_clue \"y\">>\n-> Bye\n===\n");
            Route route = OnlyRoute(r, "y");
            Assert.That(route.Skills, Is.EqualTo(new[] { "Medicine" }));
            Assert.That(route.ClueGroups.Single(), Is.EqualTo(new[] { "x" }));
            Assert.That(r.Sources.Single().Where, Does.Contain("Ann").And.Contain("Test.yarn:4"));
        }

        [Test]
        public void NotAndOrTerms_CountAsPassable()
        {
            var r = Scan("title: Start\n---\n<<if not has_clue(\"y\") and (has_clue(\"a\") or $seen)>>\n    <<add_clue \"y\">>\n<<endif>>\n===\n");
            Assert.That(OnlyRoute(r, "y").IsOpen);
        }

        [Test]
        public void AJumpsConditions_CarryIntoItsNode_AndPresentingNeedsALineOfTheTopic()
        {
            var r = Scan("title: Start\n---\n<<if presented() == \"rug\">>\n    <<jump Rug>>\n<<elseif presented() == \"other\">>\n    <<jump Start>>\n<<endif>>\n===\n" +
                         "title: Rug\n---\n<<add_clue \"said\">>\n===\n");
            Assert.That(OnlyRoute(r, "said").ClueGroups.Single(), Is.EquivalentTo(new[] { "rug_askew", "chalk_circle" }));
        }

        [Test]
        public void AnElseBranch_DoesNotKeepTheIfsCondition()
        {
            var r = Scan("title: Start\n---\n<<if skill(\"Medicine\")>>\n    <<add_clue \"a\">>\n<<else>>\n    <<add_clue \"b\">>\n<<endif>>\n<<add_clue \"c\">>\n===\n");
            Assert.That(OnlyRoute(r, "a").Skills, Is.EqualTo(new[] { "Medicine" }));
            Assert.That(OnlyRoute(r, "b").IsOpen);
            Assert.That(OnlyRoute(r, "c").IsOpen);
        }

        [Test]
        public void ANodeNoPersonReaches_HasNoRoutes_AndFactCallsAreUses()
        {
            var r = Scan("title: Start\n---\nAnn: Hello.\n===\ntitle: Lost\n---\nAnn: At {fact_time(\"hour\")}.\n<<add_clue \"z\">>\n===\n");
            Assert.That(r.Sources.Single().Routes, Is.Empty);
            Assert.That(r.Texts.Single().FactKeys, Is.EqualTo(new[] { "hour" }));
        }

        // ---------- the first case ----------

        [Test]
        public void TheFirstCasesModel_HasEveryClue_EachWithAPlaceItIsFound()
        {
            CaseModel m = FirstCase();
            Assert.That(m.Title, Is.EqualTo(Case().Title));
            Assert.That(m.Clues.Select(c => c.Id), Is.EquivalentTo(Case().Clues.Select(c => c.Id)));
            foreach (ClueModel clue in m.Clues)
                Assert.That(m.SourcesOf(clue.Id), Is.Not.Empty, $"'{clue.Id}' has no place it is found");
            Assert.That(m.Sources.Count(s => s.Kind == SourceKind.Conversation), Is.GreaterThan(10), "The Yarn add_clue lines are read");
            Assert.That(m.Conclusions.Count(x => x.NeededForRightEnding), Is.EqualTo(5), "The culprit and the four method questions");
        }

        /// <summary>A few routes read from the data, by hand: lifting the rug, the [Medicine] look at Mira, the Arcane Sense look at the circle.</summary>
        [Test]
        public void TheFirstCasesRoutes_ComeFromTheObjectsAndTheConversations()
        {
            CaseModel m = FirstCase();
            string liftLabel = AssetDatabase.LoadAssetAtPath<RpgGame.Interaction.InteractableDefinition>("Assets/_Project/Data/Interactables/Study_Rug.asset")
                .FindAction("lift").Label;
            ClueSource lift = m.SourcesOf("chalk_circle").Single(s => s.Where.Contains(liftLabel));
            Assert.That(lift.Routes.Single().ClueGroups.Single(), Does.Contain("rug_askew").And.Contain("chalk_dust_boots"));

            Assert.That(m.SourcesOf("mira_lost_time").SelectMany(s => s.Routes).Any(r => r.IsOpen), "Asking Mira if she is well needs nothing");
            Assert.That(m.SourcesOf("mira_aftertrace").SelectMany(s => s.Routes).All(r => r.Skills.Contains(SkillNames.Of(Skill.ArcaneSense))));
            Assert.That(m.FindClue("circle_two_layers").FoundOnlyIfCheckPasses);
        }

        [Test]
        public void TheFirstCasesChecks_FindOnlyTheKnownFindings_AndTheReportIsExported()
        {
            CaseModel m = FirstCase();
            List<CaseFinding> findings = CaseChecks.Run(m);

            Directory.CreateDirectory("TestResults");
            string path = Path.Combine("TestResults", $"CaseReport-{m.Id}.html");
            File.WriteAllText(path, CaseReportHtml.Write(m, findings));
            Debug.Log($"[CaseReport] {m.Title}: {findings.Count} finding(s), written to {path}\n" + string.Join("\n", findings));

            Assert.That(findings.Select(f => f.Key), Is.EquivalentTo(KnownFirstCaseFindings.Keys),
                "The first case's findings changed:\n" + string.Join("\n", findings));
        }

        /// <summary>The graph of the first case (#70): every clue and ending on it, places by short name, and the right ending reachable.</summary>
        [Test]
        public void TheFirstCasesGraph_HasEveryClueAndEnding_AndTheRightEndingIsReachableWithEverySkill()
        {
            CaseModel m = FirstCase();
            CaseGraph g = CaseGraph.Build(m);
            foreach (ClueModel clue in m.Clues)
                Assert.That(g.Find((clue.IsContradiction ? "x:" : "c:") + clue.Id), Is.Not.Null, clue.Id);
            Assert.That(g.Nodes.Count(n => n.Column == GraphColumn.Ending), Is.EqualTo(m.Endings.Count));
            Assert.That(g.Nodes.Where(n => n.Column == GraphColumn.Place).Select(n => n.Label), Has.None.Contains("›").And.None.Contains("Conversation"),
                "Places are objects and people, not every action");
            Assert.That(m.Endings.Single(e => e.IsRight).Ways, Is.Not.Empty, "The ending rules are read as answers");
            Assert.That(g.Nodes.Select(n => n.Label), Has.None.Contains("{"), "Facts are filled in, as the player reads them");

            GraphState s = g.Evaluate(m.Skills, new string[0]);
            Assert.That(s.Reachable.Single(r => !g.Find(r.Key).Herring).Value, "The right ending with every skill");
            Assert.That(s.Found, Is.EquivalentTo(CaseReachability.Findable(m, m.Skills)));
        }

        /// <summary>The first case's known warnings (few clues) show on their answers' nodes in the graph, and nowhere else (#70).</summary>
        [Test]
        public void TheFirstCasesWarnings_LandOnTheirAnswersInTheGraph()
        {
            CaseModel m = FirstCase();
            List<CaseFinding> findings = CaseChecks.Run(m);
            CaseGraph g = CaseGraph.Build(m, findings);
            Assert.That(findings.Select(f => f.Key), Is.EquivalentTo(KnownFirstCaseFindings.Keys));
            foreach (CaseFinding f in findings.Where(f => f.Code == CaseChecks.FewClues))
                Assert.That(g.Find("k:" + f.Subject)?.Findings, Does.Contain(f), $"'{f.Subject}' shows its warning");
            Assert.That(g.Nodes.Where(n => n.Findings.Count > 0).Select(n => n.Id),
                Is.EquivalentTo(findings.Where(f => f.Code == CaseChecks.FewClues).Select(f => "k:" + f.Subject)));
        }

        [Test]
        public void EveryClueTheFirstCasesAnswersList_IsAClueOfTheCase()
        {
            Assert.That(CaseValidation.Validate(Case()).Where(e => e.Contains("pointing to it") || e.Contains("twice")), Is.Empty);

            var c = ScriptableObject.CreateInstance<CaseDefinition>();
            var stranger = ScriptableObject.CreateInstance<ClueDefinition>();
            c.Suspects.Add(new SuspectEntry { Id = "x", Name = "X", SupportedBy = { stranger } });
            Assert.That(CaseValidation.Validate(c), Has.Some.Contains("Suspect 'x': the clues pointing to it must be clues of this case"));
            Object.DestroyImmediate(stranger);
            Object.DestroyImmediate(c);
        }

        // ---------- the tool stays apart from the game ----------

        /// <summary>
        /// The case model and the tool live apart from this game's code (decision: case-tool-apart, #66). Nothing in the tool's folder names the game, its namespaces, a person
        /// or a clue of the case.
        /// </summary>
        [Test]
        public void TheToolsFolder_NamesNothingOfThisGame()
        {
            CaseDefinition c = Case();
            var names = new List<string> { "RpgGame", "Aldric", "Arcane", "Medicine", "yarn", "add_clue" };
            names.AddRange(c.Suspects.Where(s => s.Id != "nobody" && s.Id != "unmet").Select(s => s.Name)); // the people
            names.AddRange(c.Clues.Select(x => x.Id));
            names.AddRange(c.Topics.Select(t => t.Id).Where(id => id.Contains("_")));

            string[] files = Directory.GetFiles(ToolFolder, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".cs") || f.EndsWith(".asmdef")).ToArray();
            Assert.That(files.Length, Is.GreaterThan(5));
            foreach (string file in files)
            {
                string text = File.ReadAllText(file);
                foreach (string n in names.Distinct())
                    Assert.That(Regex.IsMatch(text, $@"\b{Regex.Escape(n)}\b", RegexOptions.IgnoreCase), Is.False, $"{file} names '{n}'");
            }
        }
    }
}
