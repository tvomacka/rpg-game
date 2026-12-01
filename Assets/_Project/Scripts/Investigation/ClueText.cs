using System.Collections.Generic;
using System.Text;

namespace RpgGame.Investigation
{
    /// <summary>
    /// What the player reads about a clue, given their skills now. Toggling a skill changes it, so the journal is
    /// recomputed from this rather than storing text.
    /// </summary>
    public static class ClueText
    {
        public static bool CheckPasses(ClueDefinition clue, PlayerSkills skills) =>
            clue.Check.HasCheck && skills != null && skills.Passes(clue.Check);

        /// <summary>"[Arcane Sense] …": marks text the player only gets from a skill.</summary>
        public static string SkillLine(Skill skill, string text) => $"[{SkillNames.Of(skill)}] {text}";

        /// <summary>
        /// The journal entry: the clue's text, then one line per observation seen so far (in the order seen), plus
        /// its skill text while the check passes.
        /// </summary>
        public static string Journal(ClueDefinition clue, PlayerSkills skills, CaseState state = null)
        {
            if (clue == null) return string.Empty;
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(clue.Text)) lines.Add(clue.Text);
            if (state != null)
                foreach (string id in state.SeenObservations(clue))
                    if (clue.FindObservation(id) is { } o && !string.IsNullOrEmpty(o.Text))
                        lines.Add(o.Text);
            if (!string.IsNullOrEmpty(clue.CheckText) && CheckPasses(clue, skills))
                lines.Add(SkillLine(clue.Check.Skill, clue.CheckText));
            return string.Join("\n", lines);
        }

        /// <summary>
        /// The inspect popup: the object's own text, then what the player's skills notice on it. Plain observations
        /// belong in the object's text; only skill readings are added here, and only for clues the player has.
        /// </summary>
        public static string Inspect(string inspectText, IEnumerable<ClueDefinition> clues, CaseState state, PlayerSkills skills)
        {
            var sb = new StringBuilder(inspectText ?? string.Empty);
            if (clues == null) return sb.ToString();
            foreach (ClueDefinition clue in clues)
            {
                if (clue == null || !CheckPasses(clue, skills)) continue;
                if (state != null && !state.HasClue(clue)) continue;
                string reading = clue.FoundOnlyIfCheckPasses ? clue.Text : clue.CheckText;
                if (string.IsNullOrEmpty(reading)) continue;
                if (sb.Length > 0) sb.Append("\n\n");
                sb.Append(SkillLine(clue.Check.Skill, reading));
            }

            return sb.ToString();
        }
    }
}
