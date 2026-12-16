using System.Collections.Generic;
using System.Linq;

namespace CaseEditor
{
    /// <summary>One view of the report: a short explanation and a table. The window and the HTML export both draw these.</summary>
    public sealed class ReportSection
    {
        public string Title;
        public string Intro;
        public string[] Columns;
        public List<string[]> Rows = new();
    }

    /// <summary>
    /// The case report (#66): the whole case as views (clue map, where each clue is found, who claims what, facts,
    /// endings) and the checks. Read-only: it changes no data.
    /// </summary>
    public static class CaseReport
    {
        public const string ClueMap = "Clue map";
        public const string WhereFound = "Where each clue is found";
        public const string WhoClaims = "Who claims what";
        public const string Facts = "Facts";
        public const string Endings = "Endings";
        public const string Checks = "Checks";

        public static List<ReportSection> Build(CaseModel c, List<CaseFinding> findings) => new()
        {
            BuildChecks(c, findings),
            BuildClueMap(c),
            BuildWhereFound(c),
            BuildWhoClaims(c),
            BuildFacts(c),
            BuildEndings(c),
        };

        private static ReportSection BuildClueMap(CaseModel c)
        {
            var s = new ReportSection
            {
                Title = ClueMap,
                Intro = "Each conclusion the right ending needs, and the clues that point to it. Answers the right ending doesn't " +
                        "need are listed below them when clues point to them too (red herrings).",
                Columns = new[] { "Conclusion", "For the right ending", "Clues", "Clues pointing to it" },
            };
            foreach (ConclusionModel x in c.Conclusions.Where(x => x.NeededForRightEnding || x.SupportedBy.Count > 0)
                         .OrderByDescending(x => x.NeededForRightEnding))
                s.Rows.Add(new[]
                {
                    x.Name, x.NeededForRightEnding ? "needed" : "no", x.SupportedBy.Count.ToString(),
                    string.Join("\n", x.SupportedBy.Select(id => $"{id}: {c.FindClue(id)?.Text ?? "(not a clue of this case)"}")),
                });
            return s;
        }

        private static ReportSection BuildWhereFound(CaseModel c)
        {
            var s = new ReportSection
            {
                Title = WhereFound,
                Intro = "Every place that gives each clue, and what it takes to get there: [Skill] means that skill, a clue id " +
                        "means that clue found first, \"one of\" any of those.",
                Columns = new[] { "Clue", "Found at", "Skill check", "Recorded only after" },
            };
            foreach (ClueModel clue in c.Clues)
            {
                var where = c.SourcesOf(clue.Id).Select(src =>
                    $"{src.Where} ({(src.Routes.Count == 0 ? "never reached" : string.Join(" or ", src.Routes.Select(r => r.Describe())))})").ToList();
                if (clue.IsContradiction) where.Add("needs both: " + string.Join(", ", clue.SideBySide));
                string check = clue.CheckSkill == null ? ""
                    : $"[{clue.CheckSkill}]" + (clue.FoundOnlyIfCheckPasses ? ", found only if it passes" : ", adds a finding");
                s.Rows.Add(new[]
                {
                    Label(clue), where.Count == 0 ? "nowhere" : string.Join("\n", where), check,
                    clue.RecordedOnlyAfterAnyOf.Count == 0 ? "" : "one of " + string.Join(", ", clue.RecordedOnlyAfterAnyOf),
                });
            }

            return s;
        }

        private static ReportSection BuildWhoClaims(CaseModel c)
        {
            var s = new ReportSection
            {
                Title = WhoClaims,
                Intro = "Each speaker's statements, and the side-by-side entries that set one against another clue.",
                Columns = new[] { "Speaker", "Statement", "Set side by side in", "Against" },
            };
            foreach (ClueModel st in c.Clues.Where(x => x.IsStatement).OrderBy(x => x.Speaker))
            {
                var against = c.Clues.Where(x => x.SideBySide.Contains(st.Id)).ToList();
                s.Rows.Add(new[]
                {
                    st.Speaker, Label(st), string.Join("\n", against.Select(x => x.Id)),
                    string.Join("\n", against.SelectMany(x => x.SideBySide.Where(id => id != st.Id)).Select(id => Label(c.FindClue(id), id))),
                });
            }

            foreach (ClueModel x in c.Clues.Where(x => x.IsContradiction && !x.SideBySide.Any(id => c.FindClue(id)?.IsStatement == true)))
                s.Rows.Add(new[] { "", "(no statement)", x.Id, string.Join("\n", x.SideBySide) });
            return s;
        }

        private static ReportSection BuildFacts(CaseModel c)
        {
            var s = new ReportSection
            {
                Title = Facts,
                Intro = "Each fact, written once, and every text that inserts it. A key used but never defined is a check error.",
                Columns = new[] { "Fact", "Value", "Defined by", "Used in" },
            };
            foreach (FactModel f in c.Facts.OrderBy(f => f.Key))
                s.Rows.Add(new[] { f.Key, f.Value, f.DefinedBy, UsesOf(c, f.Key) });
            foreach (string key in c.Texts.SelectMany(t => t.FactKeys).Distinct()
                         .Where(k => !c.Facts.Any(f => string.Equals(f.Key, k, System.StringComparison.OrdinalIgnoreCase))))
                s.Rows.Add(new[] { key, "(not defined)", "", UsesOf(c, key) });
            return s;
        }

        private static string UsesOf(CaseModel c, string key) =>
            string.Join("\n", c.Texts.Where(t => t.FactKeys.Any(k => string.Equals(k, key, System.StringComparison.OrdinalIgnoreCase)))
                .Select(t => t.Where).Distinct());

        private static ReportSection BuildEndings(CaseModel c)
        {
            var s = new ReportSection
            {
                Title = Endings,
                Intro = "Each ending and the answers that lead to it. Rules are read in order and the first that matches wins.",
                Columns = new[] { "Ending", "Outcome", "Needs" },
            };
            foreach (EndingModel e in c.Endings)
                s.Rows.Add(new[] { $"{e.Id}: {e.Title}", e.Outcome, e.Needs.Count == 0 ? "(no answer leads here)" : string.Join("\n", e.Needs) });
            return s;
        }

        private static ReportSection BuildChecks(CaseModel c, List<CaseFinding> findings)
        {
            var s = new ReportSection
            {
                Title = Checks,
                Intro = "The rules: " + string.Join(" ", CaseChecks.Rules.Select(r => $"{r.Severity} ({r.Code}): {r.Rule}")) +
                        "\nHow a clue is found, for these checks: " + ReachabilityRule +
                        $"\nSkill sets tried: {string.Join("; ", CaseReachability.SkillSets(c.Skills).Select(set => CaseReachability.Describe(set, c.Skills)))}.",
                Columns = new[] { "Severity", "Check", "Subject", "What it found" },
            };
            foreach (CaseFinding f in findings) s.Rows.Add(new[] { f.Severity.ToString(), f.Code, f.Subject, f.Message });
            if (findings.Count == 0) s.Rows.Add(new[] { "", "", "", "Nothing found." });
            return s;
        }

        /// <summary>The rule of <see cref="CaseReachability"/>, in words for the report.</summary>
        public const string ReachabilityRule =
            "starting from nothing, a clue counts as found once one of its places can be reached (it has every skill that place " +
            "asks for, and a clue it waits for is found) and the clue's own gates pass (a clue found only by its check needs " +
            "that skill; a side-by-side entry needs both sides; a clue recorded only after others needs one of them). This " +
            "repeats until nothing new is found. A clue whose check only adds a finding counts as found without the skill. " +
            "Conditions the report can't read (\"not\", \"or\", variables) count as passable, so it may miss a hole but " +
            "never reports one that isn't there.";

        private static string Label(ClueModel clue, string fallback = "") =>
            clue == null ? fallback : $"{clue.Id}: {clue.Text}";
    }
}
