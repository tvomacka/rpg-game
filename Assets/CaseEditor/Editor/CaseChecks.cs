using System;
using System.Collections.Generic;
using System.Linq;

namespace CaseEditor
{
    public enum Severity
    {
        Error,
        Warning,
    }

    /// <summary>
    /// One thing the checks found. <see cref="Key"/> is stable across runs ("few-clues:Which school? Life"), so a case can
    /// allow a finding it has on purpose, and a test can tell a new finding from a known one.
    /// </summary>
    public sealed class CaseFinding
    {
        public Severity Severity;
        public string Code;
        public string Subject;
        public string Message;
        /// <summary>What it is about, so the graph can show it on those nodes (#70): clue ids, answers by name, ending ids.</summary>
        public List<string> Clues = new(), Answers = new(), Endings = new();

        public string Key => $"{Code}:{Subject}";
        public override string ToString() => $"{Severity} {Key}: {Message}";
    }

    /// <summary>
    /// The design checks of the case report (#66): holes a player would fall into, found before a player does.
    /// Errors first, then warnings. Each check's rule is in <see cref="Rules"/>, which the report shows.
    /// </summary>
    public static class CaseChecks
    {
        public const string UnfindableClue = "unfindable-clue";
        public const string UndefinedFact = "undefined-fact";
        public const string FewClues = "few-clues";
        public const string BlockedForSkills = "blocked-for-skills";

        /// <summary>The three-clue rule: every conclusion the solution needs has at least this many clues pointing to it.</summary>
        public const int CluesPerConclusion = 3;

        public static readonly (string Code, Severity Severity, string Rule)[] Rules =
        {
            (UnfindableClue, Severity.Error, "A clue nobody can find: no object or conversation gives it, or none can be reached even with every skill."),
            (UndefinedFact, Severity.Error, "A text uses {fact} that no clue defines."),
            (BlockedForSkills, Severity.Error, "The right ending is blocked for a skill set: a conclusion it needs has clues, but none a player with only those skills can find (pillar 2: many ways through)."),
            (FewClues, Severity.Warning, $"A conclusion the right ending needs has fewer than {CluesPerConclusion} clues pointing to it (the three-clue rule)."),
        };

        public static List<CaseFinding> Run(CaseModel c)
        {
            var findings = new List<CaseFinding>();
            HashSet<string> withAll = CaseReachability.Findable(c, c.Skills);
            CheckClues(c, withAll, findings);
            CheckFacts(c, findings);
            CheckSkillSets(c, withAll, findings);
            CheckThreeClues(c, findings);
            return findings.OrderBy(f => f.Severity).ToList();
        }

        private static void CheckClues(CaseModel c, ISet<string> withAll, List<CaseFinding> findings)
        {
            foreach (ClueModel clue in c.Clues.Where(x => !withAll.Contains(x.Id)))
            {
                bool hasSource = c.SourcesOf(clue.Id).Any();
                findings.Add(new CaseFinding
                {
                    Severity = Severity.Error, Code = UnfindableClue, Subject = clue.Id, Clues = { clue.Id },
                    Message = hasSource
                        ? $"Clue '{clue.Id}' can't be found even with every skill: {WhyClosed(c, clue, withAll)}."
                        : $"Clue '{clue.Id}' is given by no object and no conversation.",
                });
            }
        }

        private static string WhyClosed(CaseModel c, ClueModel clue, ISet<string> found)
        {
            if (!clue.SideBySide.All(found.Contains)) return "a side it puts side by side can't be found";
            if (clue.RecordedOnlyAfterAnyOf.Count > 0 && !clue.RecordedOnlyAfterAnyOf.Any(found.Contains))
                return "none of the clues it is recorded after can be found";
            if (clue.FoundOnlyIfCheckPasses && clue.CheckSkill == null) return "it is found only by a check it doesn't have";
            var routes = c.SourcesOf(clue.Id).SelectMany(s => s.Routes).ToList();
            return routes.Count == 0
                ? "no conversation that gives it can be reached"
                : "every way to it needs something that can't be found (" + string.Join("; ", routes.Select(r => r.Describe())) + ")";
        }

        private static void CheckFacts(CaseModel c, List<CaseFinding> findings)
        {
            var defined = new HashSet<string>(c.Facts.Select(f => f.Key), StringComparer.OrdinalIgnoreCase);
            foreach (IGrouping<string, TextUse> missing in c.Texts
                         .SelectMany(t => t.FactKeys.Select(k => (Key: k, Text: t)))
                         .Where(u => !defined.Contains(u.Key))
                         .GroupBy(u => u.Key, u => u.Text, StringComparer.OrdinalIgnoreCase))
                findings.Add(new CaseFinding
                {
                    Severity = Severity.Error, Code = UndefinedFact, Subject = missing.Key,
                    Clues = missing.Select(t => t.ClueId).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList(),
                    Message = $"{{{missing.Key}}} is used but no clue defines it: {string.Join("; ", missing.Select(t => t.Where).Distinct())}.",
                });
        }

        private static void CheckSkillSets(CaseModel c, ISet<string> withAll, List<CaseFinding> findings)
        {
            List<ConclusionModel> needed = c.Conclusions.Where(x => x.NeededForRightEnding && x.SupportedBy.Any(withAll.Contains)).ToList();
            foreach (List<string> set in CaseReachability.SkillSets(c.Skills))
            {
                HashSet<string> found = CaseReachability.Findable(c, set);
                foreach (ConclusionModel conclusion in needed.Where(x => !x.SupportedBy.Any(found.Contains)))
                {
                    string who = CaseReachability.Describe(set, c.Skills);
                    findings.Add(new CaseFinding
                    {
                        Severity = Severity.Error, Code = BlockedForSkills, Subject = $"{who}: {conclusion.Name}",
                        Answers = { conclusion.Name }, Endings = c.Endings.Where(e => e.IsRight).Select(e => e.Id).ToList(),
                        Message = $"With {who}, no clue for '{conclusion.Name}' can be found, so the right ending is blocked.",
                    });
                }
            }
        }

        private static void CheckThreeClues(CaseModel c, List<CaseFinding> findings)
        {
            foreach (ConclusionModel conclusion in c.Conclusions.Where(x => x.NeededForRightEnding && x.SupportedBy.Count < CluesPerConclusion))
                findings.Add(new CaseFinding
                {
                    Severity = Severity.Warning, Code = FewClues, Subject = conclusion.Name, Answers = { conclusion.Name },
                    Message = $"'{conclusion.Name}' has {conclusion.SupportedBy.Count} clue(s) pointing to it" +
                              (conclusion.SupportedBy.Count > 0 ? $" ({string.Join(", ", conclusion.SupportedBy)})" : "") +
                              $"; the three-clue rule asks for {CluesPerConclusion}.",
                });
        }
    }
}
