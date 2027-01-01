using System.Collections.Generic;
using System.Text;
using RpgGame.Localization;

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

        /// <summary>A finding line's id for a clue whose own text is an observation or statement: "&lt;clue&gt;.finding".</summary>
        public const string FindingLineSuffix = ".finding";

        /// <summary>"Side by side:": how a contradiction line starts. Its two statements follow, one per line.</summary>
        public static string SideBySideLabel => GameText.Get("journal.side_by_side");

        /// <summary>A topic's title as the journal shows it (facts filled in, though titles should need none).</summary>
        public static string Title(JournalTopic topic, CaseDefinition caseDef) =>
            topic == null ? string.Empty : ClueFacts.Resolve(topic.Title, caseDef) ?? string.Empty;

        /// <summary>
        /// A topic's lines as the journal shows them (#29): for each found clue in the order found, its text (an
        /// observation, a statement or a contradiction), then its skill finding as a line of its own if one was recorded.
        /// Built only from what the case has recorded.
        /// </summary>
        public static List<JournalLine> Lines(JournalTopic topic, CaseState state)
        {
            var lines = new List<JournalLine>();
            if (topic == null || state == null) return lines;
            CaseDefinition caseDef = state.Definition;
            foreach (ClueDefinition clue in state.FoundLines(topic))
            {
                string baseText = BaseText(clue, caseDef);
                if (!string.IsNullOrEmpty(baseText)) lines.Add(new JournalLine(clue.Id, clue.Id, clue.Kind, baseText));
                if (!state.HasFinding(clue) || Finding(clue, caseDef) is not { } finding) continue;
                string id = clue.FoundOnlyIfCheckPasses ? clue.Id : clue.Id + FindingLineSuffix;
                lines.Add(new JournalLine(id, clue.Id, JournalLineKind.SkillFinding, finding));
            }

            return lines;
        }

        /// <summary>
        /// A line as it reads in the journal: a contradiction is labelled "Side by side:" with its two statements under
        /// it, one per line; every other kind reads as its text (statements name who said it, findings carry "[Skill]").
        /// </summary>
        public static string Display(JournalLine line)
        {
            if (line.Kind != JournalLineKind.Contradiction) return line.Text;
            var sb = new StringBuilder(SideBySideLabel);
            foreach (string side in line.Text.Split('\n'))
                if (!string.IsNullOrWhiteSpace(side)) sb.Append("\n   – ").Append(side.Trim());
            return sb.ToString();
        }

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
        /// The journal entry: the clue's text, and its skill finding if one was revealed. Skills toggled later don't
        /// change it.
        /// </summary>
        public static string Journal(ClueDefinition clue, CaseState state)
        {
            if (clue == null) return string.Empty;
            CaseDefinition caseDef = state?.Definition;
            var lines = new List<string>();
            string baseText = BaseText(clue, caseDef);
            if (!string.IsNullOrEmpty(baseText)) lines.Add(baseText);
            if (state != null && state.HasFinding(clue) && Finding(clue, caseDef) is { } finding) lines.Add(finding);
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
