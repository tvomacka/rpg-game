using System;
using System.Collections.Generic;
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
                else if (!ids.Add(clue.Id)) errors.Add($"Duplicate clue id '{clue.Id}'.");
                if (string.IsNullOrWhiteSpace(clue.Title)) errors.Add($"{who} has no title.");
                if (string.IsNullOrWhiteSpace(clue.Text) && !clue.HasObservations) errors.Add($"{who} has no text.");
                if (clue.HasObservations) ValidateObservations(clue, who, errors);

                if (clue.Check.HasCheck && clue.Check.MinRank < 1) errors.Add($"{who}: a check needs rank 1 or more.");
                if (!clue.Check.HasCheck && !string.IsNullOrEmpty(clue.CheckText)) errors.Add($"{who} has check text but no check.");
                if (clue.FoundOnlyIfCheckPasses && !clue.Check.HasCheck) errors.Add($"{who} is gated by a check it doesn't have.");

                if (clue.IsMagical) ValidateTrace(clue, who, workings, errors);
            }

            // Facts: every placeholder resolves, and a skill finding adds only what the skill reveals.
            var values = new List<string>(ClueFacts.AllValues(c));
            foreach (ClueDefinition clue in c.Clues)
            {
                if (clue == null) continue;
                string who = $"Clue '{clue.Id}'";
                var texts = new List<string> { clue.Title, clue.Text, clue.CheckText };
                foreach (ClueObservation o in clue.Observations) texts.Add(o?.Text);
                foreach (string t in texts)
                    if (Unresolved(ClueFacts.Resolve(t, c, new[] { clue })) is { } p) errors.Add($"{who}: unknown placeholder {p}.");

                foreach (string r in FindingRepeats(ClueText.FindingText(clue, c), ClueText.BaseText(clue, c), values))
                    errors.Add($"{who}: its skill finding repeats {r} from its base text.");
            }

            ValidateIds(c.Suspects, s => s.Id, "suspect", errors);
            ValidateIds(c.Methods, m => m.Id, "method", errors);
            ValidateIds(c.Endings, e => e.Id, "ending", errors);
            return errors;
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

        private static void ValidateObservations(ClueDefinition clue, string who, List<string> errors)
        {
            var ids = new HashSet<string>();
            bool reveals = false;
            foreach (ClueObservation o in clue.Observations)
            {
                if (o == null || string.IsNullOrWhiteSpace(o.Id))
                {
                    errors.Add($"{who}: an observation has no id.");
                    continue;
                }

                if (!ids.Add(o.Id)) errors.Add($"{who}: duplicate observation '{o.Id}'.");
                if (string.IsNullOrWhiteSpace(o.Text)) errors.Add($"{who}: observation '{o.Id}' has no text.");
                if (o.IsDerived && o.RevealsClue) errors.Add($"{who}: derived observation '{o.Id}' can't reveal the clue.");
                reveals |= o.RevealsClue;
            }

            if (!reveals) errors.Add($"{who}: no observation reveals the clue, so it can never be found.");
            foreach (ClueObservation o in clue.Observations)
                if (o is { IsDerived: true })
                    foreach (string r in o.Requires)
                        if (!ids.Contains(r) || r == o.Id) errors.Add($"{who}: observation '{o.Id}' requires unknown '{r}'.");
        }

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
