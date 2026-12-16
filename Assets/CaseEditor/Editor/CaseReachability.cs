using System.Collections.Generic;
using System.Linq;

namespace CaseEditor
{
    /// <summary>
    /// Which clues a player with a given set of skills can find (#66). The rule, kept simple on purpose:
    /// <list type="number">
    /// <item>Start with nothing found. Repeat until nothing new is found:</item>
    /// <item>a clue is found when one of its sources has an open route (every skill of the route is in the set, and each
    /// clue group of the route has a found clue), and</item>
    /// <item>it passes its own gates: a clue found only by its check needs that skill; a side-by-side entry needs both its
    /// sides; a clue recorded only after others needs one of them.</item>
    /// </list>
    /// A clue whose check only adds a finding counts as found without the skill (the finding itself does not).
    /// Conditions a route can't express (a "not", an "or", a variable) count as passable, so the check never
    /// reports a hole that isn't there; it can miss one.
    /// </summary>
    public static class CaseReachability
    {
        public static HashSet<string> Findable(CaseModel c, ICollection<string> skills)
        {
            var found = new HashSet<string>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (ClueModel clue in c.Clues)
                {
                    if (found.Contains(clue.Id) || !PassesGates(clue, skills, found)) continue;
                    if (!c.SourcesOf(clue.Id).Any(s => s.Routes.Any(r => IsOpen(r, skills, found)))) continue;
                    found.Add(clue.Id);
                    changed = true;
                }
            }

            return found;
        }

        public static bool IsOpen(Route r, ICollection<string> skills, ISet<string> found) =>
            r.Skills.All(skills.Contains) && r.ClueGroups.All(g => g.Any(found.Contains));

        private static bool PassesGates(ClueModel clue, ICollection<string> skills, ISet<string> found)
        {
            if (clue.FoundOnlyIfCheckPasses && (clue.CheckSkill == null || !skills.Contains(clue.CheckSkill))) return false;
            if (!clue.SideBySide.All(found.Contains)) return false;
            return clue.RecordedOnlyAfterAnyOf.Count == 0 || clue.RecordedOnlyAfterAnyOf.Any(found.Contains);
        }

        /// <summary>Every combination of the case's skills, from none to all. A game with many skills would need fewer.</summary>
        public static List<List<string>> SkillSets(IReadOnlyList<string> skills)
        {
            var sets = new List<List<string>>();
            for (int mask = 0; mask < 1 << skills.Count; mask++)
                sets.Add(skills.Where((_, i) => (mask & (1 << i)) != 0).ToList());
            return sets;
        }

        /// <summary>"no skills", "Sight only", "all skills", or "Sight and Healing, without Stealth".</summary>
        public static string Describe(ICollection<string> set, IReadOnlyList<string> all)
        {
            if (set.Count == 0) return "no skills";
            if (set.Count == all.Count) return "all skills";
            var without = all.Where(s => !set.Contains(s)).ToList();
            return string.Join(" and ", set) + (set.Count == 1 && without.Count == 1 ? " only" : ", without " + string.Join(" and ", without));
        }
    }
}
