using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>Checks a case's data for mistakes the game can't recover from. Returns one message per problem.</summary>
    public static class CaseValidation
    {
        public static List<string> Validate(CaseDefinition c)
        {
            var errors = new List<string>();
            if (c == null)
            {
                errors.Add("No case.");
                return errors;
            }

            if (string.IsNullOrWhiteSpace(c.Id)) errors.Add("Case has no id.");
            var ids = new HashSet<string>();
            var workings = new Dictionary<string, ClueDefinition>();
            for (int i = 0; i < c.Clues.Count; i++)
            {
                ClueDefinition clue = c.Clues[i];
                if (clue == null)
                {
                    errors.Add($"Clue slot {i} is empty.");
                    continue;
                }

                string who = $"Clue '{clue.Id}' ({clue.name})";
                if (string.IsNullOrWhiteSpace(clue.Id)) errors.Add($"{clue.name} has no id.");
                else if (!ids.Add(clue.Id)) errors.Add($"Duplicate clue id '{clue.Id}': {c.FindClue(clue.Id).name}.asset and {clue.name}.asset.");
                if (string.IsNullOrWhiteSpace(clue.Text)) errors.Add($"{who} has no text.");
                if (clue.Kind == JournalLineKind.Statement && !clue.Text.TrimStart().StartsWith(clue.Speaker.Trim(), StringComparison.Ordinal))
                    errors.Add($"{who} is a statement by {clue.Speaker}, but its text doesn't start with who said it.");
                if (!string.IsNullOrWhiteSpace(clue.Speaker) && (clue.IsContradiction || clue.FoundOnlyIfCheckPasses))
                    errors.Add($"{who}: only a statement has a speaker.");
                ValidateClueIds(c, clue.RecordedOnlyAfterAnyOf, $"{clue.name}.asset: {nameof(clue.RecordedOnlyAfterAnyOf)}", errors);
                if (clue.RecordedOnlyAfterAnyOf != null && clue.RecordedOnlyAfterAnyOf.Contains(clue.Id))
                    errors.Add($"{who}: 'recorded only after' must name other clues.");

                if (clue.Check.HasCheck && clue.Check.MinRank < 1) errors.Add($"{who}: a check needs rank 1 or more.");
                if (!clue.Check.HasCheck && !string.IsNullOrEmpty(clue.CheckText)) errors.Add($"{who} has check text but no check.");
                if (clue.FoundOnlyIfCheckPasses && !clue.Check.HasCheck) errors.Add($"{who} is gated by a check it doesn't have.");

                if (clue.IsMagical) ValidateTrace(clue, who, workings, errors);
                if (clue.IsContradiction) ValidateSideBySide(c, clue, who, errors);
            }

            // Facts: every placeholder resolves, and a skill finding adds only what the skill reveals.
            var values = new List<string>(ClueFacts.AllValues(c));
            foreach (ClueDefinition clue in c.Clues)
            {
                if (clue == null) continue;
                string who = $"Clue '{clue.Id}'";
                var texts = new List<string> { clue.Text, clue.CheckText };
                foreach (string t in texts)
                    if (Unresolved(ClueFacts.Resolve(t, c, new[] { clue })) is { } p) errors.Add($"{who}: unknown placeholder {p}.");

                foreach (string r in FindingRepeats(ClueText.FindingText(clue, c), ClueText.BaseText(clue, c), values))
                    errors.Add($"{who}: its skill finding repeats {r} from its base text.");
            }

            ValidateTopics(c, errors);
            ValidateIds(c.Suspects, s => s.Id, "suspect", errors);
            ValidateIds(c.MethodQuestions, q => q.Id, "method question", errors);
            ValidateIds(c.Endings, e => e.Id, "ending", errors);
            foreach (EndingEntry e in c.Endings)
            {
                if (e == null) continue;
                if (string.IsNullOrWhiteSpace(e.Title) || string.IsNullOrWhiteSpace(e.Text)) errors.Add($"Ending '{e.Id}' has no title or text.");
                foreach (string t in new[] { e.Title, e.Text })
                    if (Unresolved(ClueFacts.Resolve(t, c)) is { } p) errors.Add($"Ending '{e.Id}': unknown placeholder {p}.");
            }

            foreach (SuspectEntry s in c.Suspects)
                if (s != null) ValidateClueIds(c, s.SupportedBy, $"{c.name}.asset: suspect '{s.Id}', {nameof(s.SupportedBy)}", errors);
            foreach (MethodQuestion q in c.MethodQuestions)
                if (q?.Options != null)
                    foreach (MethodOption o in q.Options)
                        if (o != null) ValidateClueIds(c, o.SupportedBy, $"{c.name}.asset: answer '{q.Id}={o.Id}', {nameof(o.SupportedBy)}", errors);

            errors.AddRange(CaseEndings.Validate(c));
            return errors;
        }

        /// <summary>
        /// Data names clues by id (#52), which nothing but this checks: each id is a clue of the case, named once.
        /// <paramref name="where"/> is the file and the field, so the message leads to the line to correct.
        /// </summary>
        public static void ValidateClueIds(CaseDefinition c, IEnumerable<string> clueIds, string where, List<string> errors)
        {
            if (clueIds == null) return;
            var seen = new HashSet<string>();
            foreach (string id in clueIds)
                if (string.IsNullOrWhiteSpace(id)) errors.Add($"{where} has an empty clue id.");
                else if (c.FindClue(id) == null) errors.Add($"{where}: no clue of case '{c.Id}' has the id '{id}' (a new clue's file must be in the case's Clues).");
                else if (!seen.Add(id)) errors.Add($"{where} names clue '{id}' twice.");
        }

        private static readonly System.Text.RegularExpressions.Regex PlaceholderLeft = new(@"\{[A-Za-z_]+(:[A-Za-z0-9_]+)?\}");
        private static readonly System.Text.RegularExpressions.Regex NumberOrTime = new(@"\d+(?::\d\d)?");

        /// <summary>A placeholder still in a resolved text, or null.</summary>
        public static string Unresolved(string resolved)
        {
            if (string.IsNullOrEmpty(resolved)) return null;
            System.Text.RegularExpressions.Match m = PlaceholderLeft.Match(resolved);
            return m.Success ? m.Value : null;
        }

        /// <summary>
        /// What a skill finding repeats from the base text the player already reads (owner rule, PR #20): a whole
        /// sentence, a data value (a fact, a trace age, a layer count) or a number/time. A finding adds only what the
        /// skill reveals. Returns a description of each repeat; empty if none.
        /// </summary>
        public static List<string> FindingRepeats(string finding, string baseText, IEnumerable<string> dataValues)
        {
            var repeats = new List<string>();
            if (string.IsNullOrWhiteSpace(finding) || string.IsNullOrWhiteSpace(baseText)) return repeats;
            string f = Normalise(finding), b = Normalise(baseText);

            foreach (string sentence in finding.Split('.', '!', '?', ':', ';'))
            {
                string s = Normalise(sentence);
                if (s.Length > 3 && b.Contains(s)) repeats.Add($"the sentence \"{sentence.Trim()}\"");
            }

            if (dataValues != null)
                foreach (string v in dataValues)
                {
                    string n = Normalise(v);
                    if (n.Length > 0 && f.Contains(n) && b.Contains(n)) repeats.Add($"the value \"{v}\"");
                }

            foreach (System.Text.RegularExpressions.Match m in NumberOrTime.Matches(finding))
                if (NumberOrTime.Matches(baseText) is { } inBase)
                    foreach (System.Text.RegularExpressions.Match x in inBase)
                        if (x.Value == m.Value) repeats.Add($"the number \"{m.Value}\"");
            return repeats;
        }

        private static string Normalise(string s) =>
            System.Text.RegularExpressions.Regex.Replace(
                System.Text.RegularExpressions.Regex.Replace((s ?? string.Empty).ToLowerInvariant(), @"[^a-z0-9:]", " "),
                @"\s+", " ").Trim();

        private static void ValidateTrace(ClueDefinition clue, string who, Dictionary<string, ClueDefinition> workings, List<string> errors)
        {
            TraceData t = clue.Trace;
            if (t == null)
            {
                errors.Add($"{who} is magical but has no trace.");
                return;
            }

            if (string.IsNullOrWhiteSpace(t.WorkingId)) errors.Add($"{who}: trace has no working id.");
            if (t.Tier < TraceData.MinTier || t.Tier > TraceData.MaxTier)
                errors.Add($"{who}: tier {t.Tier} is outside {TraceData.MinTier}–{TraceData.MaxTier}.");
            if (!(t.AgeHours >= 0f && t.AgeHours <= TraceData.MaxAgeHours)) // also catches NaN
                errors.Add($"{who}: age {t.AgeHours} h is outside 0–{TraceData.MaxAgeHours} h.");
            if (!IsFinite(t.DiagramPosition)) errors.Add($"{who}: diagram position isn't a number.");
            if (t.AffectedObjects == null || t.AffectedObjects.Length == 0) errors.Add($"{who}: trace affects no objects.");
            else
                foreach (string o in t.AffectedObjects)
                    if (string.IsNullOrWhiteSpace(o)) errors.Add($"{who}: empty affected-object name.");

            if (string.IsNullOrWhiteSpace(t.WorkingId)) return;
            if (!workings.TryGetValue(t.WorkingId, out ClueDefinition first))
            {
                workings[t.WorkingId] = clue;
                return;
            }

            // One working, one trace: every clue it left must describe it the same way.
            TraceData f = first.Trace;
            if (Vector3.Distance(f.DiagramPosition, t.DiagramPosition) > 0.01f || f.Tier != t.Tier ||
                Mathf.Abs(f.AgeHours - t.AgeHours) > 0.01f || f.School != t.School)
                errors.Add($"{who} and '{first.Id}' both come from working '{t.WorkingId}' but describe it differently.");
        }

        /// <summary>
        /// A contradiction entry (#24) puts exactly two other, ordinary entries of the case side by side, and every
        /// fact it shows ({key}) is one those entries show (one of their facts, or a placeholder in their text), so the
        /// two statements are quoted from the data, never retyped.
        /// </summary>
        private static void ValidateSideBySide(CaseDefinition c, ClueDefinition clue, string who, List<string> errors)
        {
            if (clue.SideBySide.Count != 2) errors.Add($"{who} must put exactly two entries side by side.");
            ValidateClueIds(c, clue.SideBySide, $"{clue.name}.asset: {nameof(clue.SideBySide)}", errors);
            List<ClueDefinition> sides = clue.SideBySide.Select(c.FindClue).Where(side => side != null).ToList();
            if (sides.Exists(side => side == clue || side.IsContradiction))
                errors.Add($"{who}: side-by-side entries must be other, ordinary clues.");
            if (clue.Check.HasCheck || clue.IsMagical) errors.Add($"{who}: a contradiction is an observation, not a skill finding or a trace.");
            if (clue.Facts != null && clue.Facts.Count > 0) errors.Add($"{who}: a contradiction quotes its two entries' facts and has none of its own.");
            if ((clue.Text ?? string.Empty).Split('\n').Count(s => !string.IsNullOrWhiteSpace(s)) != 2)
                errors.Add($"{who}: its text must be its two statements, one per line, side by side.");

            foreach (string key in PlaceholderKeys(clue.Text))
            {
                bool theirs = false;
                foreach (ClueDefinition side in sides)
                    if (ShowsFact(side, key)) theirs = true;
                if (!theirs) errors.Add($"{who}: {{{key}}} isn't a fact either entry it puts side by side shows.");
            }
        }

        /// <summary>
        /// The journal's topics (#29): each has an id, a title and at least one line; every clue of the case is a line of
        /// exactly one topic; a side-by-side line sits in the same topic as the two lines it puts side by side.
        /// </summary>
        private static void ValidateTopics(CaseDefinition c, List<string> errors)
        {
            ValidateIds(c.Topics, t => t.Id, "topic", errors);
            var seen = new Dictionary<string, JournalTopic>();
            foreach (JournalTopic t in c.Topics)
            {
                if (t == null) continue;
                if (string.IsNullOrWhiteSpace(t.Title)) errors.Add($"Topic '{t.Id}' has no title.");
                else if (Unresolved(ClueFacts.Resolve(t.Title, c)) is { } p) errors.Add($"Topic '{t.Id}': unknown placeholder {p}.");
                if (t.Lines == null || t.Lines.Count == 0)
                {
                    errors.Add($"Topic '{t.Id}' has no lines.");
                    continue;
                }

                ValidateClueIds(c, t.Lines, $"{c.name}.asset: topic '{t.Id}', {nameof(t.Lines)}", errors);
                foreach (string line in t.Lines.Where(id => c.FindClue(id) != null).Distinct())
                    if (!seen.TryAdd(line, t))
                        errors.Add($"Clue '{line}' is a line of both topic '{seen[line].Id}' and topic '{t.Id}'.");
            }

            foreach (ClueDefinition clue in c.Clues)
            {
                if (clue == null) continue;
                if (clue.Id == null || !seen.TryGetValue(clue.Id, out JournalTopic topic))
                {
                    errors.Add($"Clue '{clue.Id}' is a line of no topic.");
                    continue;
                }

                if (clue.IsContradiction)
                    foreach (string side in clue.SideBySide)
                        if (c.FindClue(side) != null && !topic.Lines.Contains(side))
                            errors.Add($"Clue '{clue.Id}' puts '{side}' side by side, which is in another topic.");
            }
        }

        /// <summary>The entry shows the fact <paramref name="key"/>: it is one of its facts, or its text has the placeholder.</summary>
        public static bool ShowsFact(ClueDefinition clue, string key)
        {
            if (clue.Facts != null && clue.Facts.Exists(f => string.Equals(f?.Key, key, StringComparison.OrdinalIgnoreCase)))
                return true;
            return PlaceholderKeys(clue.Text).Exists(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The keys of the plain <c>{key}</c> placeholders in a text (not <c>{age:…}</c> and the like).</summary>
        public static List<string> PlaceholderKeys(string text)
        {
            var keys = new List<string>();
            if (string.IsNullOrEmpty(text)) return keys;
            foreach (System.Text.RegularExpressions.Match m in PlaceholderLeft.Matches(text))
                if (!m.Groups[1].Success) keys.Add(m.Value.Trim('{', '}'));
            return keys;
        }

        private static void ValidateIds<T>(List<T> list, Func<T, string> id, string what, List<string> errors)
        {
            var seen = new HashSet<string>();
            foreach (T item in list)
            {
                string i = item == null ? null : id(item);
                if (string.IsNullOrWhiteSpace(i)) errors.Add($"A {what} has no id.");
                else if (!seen.Add(i)) errors.Add($"Duplicate {what} id '{i}'.");
            }
        }

        private static bool IsFinite(Vector3 v) =>
            float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
