using System.Collections.Generic;
using System.Text;

namespace RpgGame.Investigation
{
    /// <summary>
    /// What the player reads about a clue: built only from what <see cref="CaseState"/> has recorded, never from the
    /// skills the player has now. A skill finding is one line, <see cref="Finding"/>, and the inspect popup and the
    /// journal show exactly that line, so what you were shown is what you wrote down. Facts (times, ages, counts,
    /// quoted labels) are inserted from the case data by <see cref="ClueFacts"/>, never typed twice.
    /// </summary>
    public static class ClueText
    {
        /// <summary>"[Arcane Sense] …": marks text the player only gets from a skill.</summary>
        public static string SkillLine(Skill skill, string text) => $"[{SkillNames.Of(skill)}] {text}";

        public static string Title(ClueDefinition clue, CaseDefinition caseDef) =>
            clue == null ? string.Empty : ClueFacts.Resolve(clue.Title, caseDef, new[] { clue });

        /// <summary>What anyone sees: the clue's text with its facts filled in (empty for a clue only a skill finds).</summary>
        public static string BaseText(ClueDefinition clue, CaseDefinition caseDef) =>
            clue == null || clue.FoundOnlyIfCheckPasses ? string.Empty : ClueFacts.Resolve(clue.Text, caseDef, new[] { clue }) ?? string.Empty;

        /// <summary>
        /// What only the skill reveals, without the "[Skill]" mark: its check text, or for a clue only a skill can find,
        /// its text. Null if the clue has no skill finding.
        /// </summary>
        public static string FindingText(ClueDefinition clue, CaseDefinition caseDef)
        {
            if (clue == null || !clue.Check.HasCheck) return null;
            string text = clue.FoundOnlyIfCheckPasses ? clue.Text : clue.CheckText;
            return string.IsNullOrEmpty(text) ? null : ClueFacts.Resolve(text, caseDef, new[] { clue });
        }

        /// <summary>The finding line as shown and written: "[Arcane Sense] …". Null if the clue has no skill finding.</summary>
        public static string Finding(ClueDefinition clue, CaseDefinition caseDef = null) =>
            FindingText(clue, caseDef) is { } text ? SkillLine(clue.Check.Skill, text) : null;

        /// <summary>
        /// The journal entry: the clue's text, one line per observation seen (in the order seen), and its skill
        /// finding if one was revealed. Skills toggled later don't change it.
        /// </summary>
        public static string Journal(ClueDefinition clue, CaseState state)
        {
            if (clue == null) return string.Empty;
            CaseDefinition caseDef = state?.Definition;
            var lines = new List<string>();
            string baseText = BaseText(clue, caseDef);
            if (!string.IsNullOrEmpty(baseText)) lines.Add(baseText);
            if (state != null)
            {
                foreach (string id in state.SeenObservations(clue))
                    if (clue.FindObservation(id) is { } o && !string.IsNullOrEmpty(o.Text))
                        lines.Add(ClueFacts.Resolve(o.Text, caseDef, new[] { clue }));
                if (state.HasFinding(clue) && Finding(clue, caseDef) is { } finding) lines.Add(finding);
            }

            return string.Join("\n", lines);
        }

        /// <summary>
        /// The inspect popup: the object's own text (facts filled in from its clues), then every skill finding
        /// recorded for the clues on it, with the same text as in the journal.
        /// </summary>
        public static string Inspect(string inspectText, IEnumerable<ClueDefinition> clues, CaseState state)
        {
            CaseDefinition caseDef = state?.Definition;
            var sb = new StringBuilder(ClueFacts.Resolve(inspectText, caseDef, clues) ?? string.Empty);
            if (clues == null || state == null) return sb.ToString();
            foreach (ClueDefinition clue in clues)
            {
                if (!state.HasFinding(clue) || Finding(clue, caseDef) is not { } finding) continue;
                if (sb.Length > 0) sb.Append("\n\n");
                sb.Append(finding);
            }

            return sb.ToString();
        }
    }
}
