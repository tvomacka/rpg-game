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
    /// <remarks>
    /// The rule is written once, in <see cref="Compile"/>: it turns the case into <see cref="ClueConditions"/>, and
    /// <see cref="Findable(List{ClueConditions},ICollection{string},ICollection{string},ICollection{string})"/> only
    /// evaluates those. The HTML graph writes the same conditions into the page and runs the same small loop over them
    /// (#70), so the page never decides which gate counts.
    /// </remarks>
    public static class CaseReachability
    {
        public static HashSet<string> Findable(CaseModel c, ICollection<string> skills,
                                               ICollection<string> missedPlaces = null, ICollection<string> missedClues = null) =>
            Findable(Compile(c), skills, missedPlaces, missedClues);

        /// <summary>
        /// The clues found with <paramref name="skills"/>, when the player never goes to <paramref name="missedPlaces"/>
        /// (by <see cref="ClueSource.PlaceName"/>) and never finds <paramref name="missedClues"/> ("what if missed", #70).
        /// </summary>
        public static HashSet<string> Findable(List<ClueConditions> conditions, ICollection<string> skills,
                                               ICollection<string> missedPlaces = null, ICollection<string> missedClues = null)
        {
            missedPlaces ??= new string[0];
            missedClues ??= new string[0];
            var found = new HashSet<string>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (ClueConditions clue in conditions)
                {
                    if (found.Contains(clue.Clue) || missedClues.Contains(clue.Clue)) continue;
                    if (!clue.Ways.Any(w => !missedPlaces.Contains(w.Place) && w.Skills.All(skills.Contains) && w.AnyOf.All(g => g.Any(found.Contains))))
                        continue;
                    found.Add(clue.Clue);
                    changed = true;
                }
            }

            return found;
        }

        /// <summary>
        /// Every way to each clue: one per route of each of its sources, with the clue's own gates added to it (its
        /// check's skill when it is found only by the check; each side it puts side by side; one of the clues it is
        /// recorded after). A clue with no ways can't be found.
        /// </summary>
        public static List<ClueConditions> Compile(CaseModel c) =>
            c.Clues.Select(clue => new ClueConditions { Clue = clue.Id, Ways = WaysTo(c, clue) }).ToList();

        private static List<ClueWay> WaysTo(CaseModel c, ClueModel clue)
        {
            var ways = new List<ClueWay>();
            if (clue.FoundOnlyIfCheckPasses && clue.CheckSkill == null) return ways;
            foreach (ClueSource source in c.SourcesOf(clue.Id))
            foreach (Route r in source.Routes)
            {
                var way = new ClueWay { Place = source.PlaceName, Skills = r.Skills.ToList() };
                if (clue.FoundOnlyIfCheckPasses && !way.Skills.Contains(clue.CheckSkill)) way.Skills.Add(clue.CheckSkill);
                way.AnyOf.AddRange(r.ClueGroups.Select(g => g.ToList()));
                way.AnyOf.AddRange(clue.SideBySide.Select(id => new List<string> { id }));
                if (clue.RecordedOnlyAfterAnyOf.Count > 0) way.AnyOf.Add(clue.RecordedOnlyAfterAnyOf.ToList());
                ways.Add(way);
            }

            return ways;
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

    /// <summary>The ways to one clue, as <see cref="CaseReachability.Compile"/> writes them.</summary>
    public sealed class ClueConditions
    {
        public string Clue;
        public List<ClueWay> Ways = new();
    }

    /// <summary>One way to a clue: at this place, with every skill listed, and a found clue from each group.</summary>
    public sealed class ClueWay
    {
        public string Place;
        public List<string> Skills = new();
        public List<List<string>> AnyOf = new();
    }
}
