using System.Collections.Generic;
using System.Text;

namespace RpgGame.Investigation
{
    /// <summary>
    /// What the player reads about a clue: built only from what <see cref="CaseState"/> has recorded, never from the
    /// skills the player has now. A skill finding is one line, <see cref="Finding"/>, and the inspect popup and the
    /// journal show exactly that line, so what you were shown is what you wrote down.
    /// </summary>
    public static class ClueText
    {
        /// <summary>"[Arcane Sense] …": marks text the player only gets from a skill.</summary>
        public static string SkillLine(Skill skill, string text) => $"[{SkillNames.Of(skill)}] {text}";

        /// <summary>
        /// The line a clue's skill check reveals: its check text, or for a clue only a skill can find, its text.
        /// Null if the clue has no skill finding.
        /// </summary>
        public static string Finding(ClueDefinition clue)
        {
            if (clue == null || !clue.Check.HasCheck) return null;
            string text = clue.FoundOnlyIfCheckPasses ? clue.Text : clue.CheckText;
            return string.IsNullOrEmpty(text) ? null : SkillLine(clue.Check.Skill, text);
        }

        /// <summary>
        /// The journal entry: the clue's text, one line per observation seen (in the order seen), and its skill
        /// finding if one was revealed. Skills toggled later don't change it.
        /// </summary>
        public static string Journal(ClueDefinition clue, CaseState state)
        {
            if (clue == null) return string.Empty;
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(clue.Text) && !clue.FoundOnlyIfCheckPasses) lines.Add(clue.Text); // else it's the finding
            if (state != null)
            {
                foreach (string id in state.SeenObservations(clue))
                    if (clue.FindObservation(id) is { } o && !string.IsNullOrEmpty(o.Text))
                        lines.Add(o.Text);
                if (state.HasFinding(clue) && Finding(clue) is { } finding) lines.Add(finding);
            }

            return string.Join("\n", lines);
        }

        /// <summary>
        /// The inspect popup: the object's own text, then every skill finding recorded for the clues on it, with the
        /// same text as in the journal. Plain observations belong in the object's text.
        /// </summary>
        public static string Inspect(string inspectText, IEnumerable<ClueDefinition> clues, CaseState state)
        {
            var sb = new StringBuilder(inspectText ?? string.Empty);
            if (clues == null || state == null) return sb.ToString();
            foreach (ClueDefinition clue in clues)
            {
                if (!state.HasFinding(clue) || Finding(clue) is not { } finding) continue;
                if (sb.Length > 0) sb.Append("\n\n");
                sb.Append(finding);
            }

            return sb.ToString();
        }
    }
}
