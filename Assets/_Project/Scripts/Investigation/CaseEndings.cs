using System;
using System.Collections.Generic;

namespace RpgGame.Investigation
{
    /// <summary>
    /// What the player names when closing the case (M5): a culprit and one option of every method question. Built only
    /// from the case definition, never from what was found, so the choices can't give the answer away (owner rule).
    /// </summary>
    public sealed class CaseAnswer
    {
        private readonly Dictionary<string, string> _choices = new();

        public CaseAnswer(CaseDefinition definition) =>
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));

        public CaseDefinition Definition { get; }

        /// <summary>The suspect id named; null until one is picked.</summary>
        public string Culprit { get; private set; }

        public IReadOnlyDictionary<string, string> Choices => _choices;

        /// <summary>Something was picked or cleared.</summary>
        public event Action Changed;

        /// <summary>The option picked for a question; null if none yet.</summary>
        public string Choice(string questionId) =>
            questionId != null && _choices.TryGetValue(questionId, out string o) ? o : null;

        public void SetCulprit(string suspectId)
        {
            if (suspectId != null && Definition.FindSuspect(suspectId) == null)
                throw new ArgumentException($"'{suspectId}' isn't a suspect of case '{Definition.Id}'.");
            Culprit = suspectId;
            Changed?.Invoke();
        }

        public void Choose(string questionId, string optionId)
        {
            MethodQuestion q = Definition.FindQuestion(questionId) ??
                               throw new ArgumentException($"'{questionId}' isn't a method question of case '{Definition.Id}'.");
            if (optionId == null) _choices.Remove(questionId);
            else if (q.Options.Exists(o => o.Id == optionId)) _choices[questionId] = optionId;
            else throw new ArgumentException($"'{optionId}' isn't an option of '{questionId}'.");
            Changed?.Invoke();
        }

        public void Clear()
        {
            Culprit = null;
            _choices.Clear();
            Changed?.Invoke();
        }

        /// <summary>A culprit and an option for every question.</summary>
        public bool IsComplete
        {
            get
            {
                if (Culprit == null) return false;
                foreach (MethodQuestion q in Definition.MethodQuestions)
                    if (Choice(q.Id) == null) return false;
                return true;
            }
        }

        /// <summary>The ending this answer leads to; null while it isn't complete.</summary>
        public EndingEntry Ending => IsComplete ? CaseEndings.Resolve(Definition, Culprit, _choices) : null;

        /// <summary>The answer in the panel's words, one line per part ("Who: Hollen"); "—" for what isn't picked.</summary>
        public List<string> Describe()
        {
            var lines = new List<string> { $"{Definition.CulpritPrompt} {Definition.FindSuspect(Culprit)?.Name ?? "—"}" };
            foreach (MethodQuestion q in Definition.MethodQuestions)
                lines.Add($"{q.Prompt} {q.Options.Find(o => o.Id == Choice(q.Id))?.Label ?? "—"}");
            return lines;
        }
    }

    /// <summary>
    /// The ending lookup (M5): the case's <see cref="EndingRule"/>s, read in order, first match wins. Plain C# so every
    /// answer can be checked in EditMode.
    /// </summary>
    public static class CaseEndings
    {
        /// <summary>The first rule the answer matches; null if none does (a data mistake, see <see cref="Validate"/>).</summary>
        public static EndingRule Match(CaseDefinition c, string culprit, IReadOnlyDictionary<string, string> choices)
        {
            if (c == null) return null;
            foreach (EndingRule rule in c.EndingRules)
                if (rule != null && Matches(rule, culprit, choices)) return rule;
            return null;
        }

        public static bool Matches(EndingRule rule, string culprit, IReadOnlyDictionary<string, string> choices)
        {
            if (rule.Culprits != null && rule.Culprits.Count > 0 && !rule.Culprits.Contains(culprit)) return false;
            if (rule.Conditions == null) return true;
            foreach (RuleCondition cond in rule.Conditions)
            {
                if (cond == null || cond.AnyOf == null || cond.AnyOf.Count == 0) continue;
                if (choices == null || !choices.TryGetValue(cond.Question, out string picked) || !cond.AnyOf.Contains(picked))
                    return false;
            }
            return true;
        }

        public static EndingEntry Resolve(CaseDefinition c, string culprit, IReadOnlyDictionary<string, string> choices) =>
            Match(c, culprit, choices) is { } rule ? c.FindEnding(rule.Ending) : null;

        /// <summary>The ending's title and text with their facts filled in from the case data.</summary>
        public static string Title(EndingEntry e, CaseDefinition c) => e == null ? string.Empty : ClueFacts.Resolve(e.Title, c) ?? string.Empty;
        public static string Text(EndingEntry e, CaseDefinition c) => e == null ? string.Empty : ClueFacts.Resolve(e.Text, c) ?? string.Empty;

        /// <summary>Every complete answer the panel allows: each culprit with each combination of options.</summary>
        public static IEnumerable<CaseAnswer> AllAnswers(CaseDefinition c)
        {
            if (c == null) yield break;
            foreach (SuspectEntry s in c.Suspects)
                foreach (Dictionary<string, string> combo in Combinations(c.MethodQuestions, 0))
                {
                    var a = new CaseAnswer(c);
                    a.SetCulprit(s.Id);
                    foreach (KeyValuePair<string, string> kv in combo) a.Choose(kv.Key, kv.Value);
                    yield return a;
                }
        }

        private static IEnumerable<Dictionary<string, string>> Combinations(List<MethodQuestion> qs, int i)
        {
            if (i >= qs.Count)
            {
                yield return new Dictionary<string, string>();
                yield break;
            }

            foreach (MethodOption o in qs[i].Options)
                foreach (Dictionary<string, string> rest in Combinations(qs, i + 1))
                {
                    rest[qs[i].Id] = o.Id;
                    yield return rest;
                }
        }

        /// <summary>Mistakes in the closing data: unknown ids in rules, an answer no rule covers, an ending no answer reaches.</summary>
        public static List<string> Validate(CaseDefinition c)
        {
            var errors = new List<string>();
            if (c == null) return errors;
            if (c.Suspects.Count == 0 && c.MethodQuestions.Count == 0 && c.EndingRules.Count == 0) return errors; // no closing data yet
            if (c.Suspects.Count < 2) errors.Add("Closing: fewer than two culprits to choose from.");
            foreach (MethodQuestion q in c.MethodQuestions)
            {
                if (q == null) { errors.Add("Closing: an empty method question."); continue; }
                if (string.IsNullOrWhiteSpace(q.Prompt)) errors.Add($"Closing: question '{q.Id}' has no prompt.");
                if (q.Options.Count < 2) errors.Add($"Closing: question '{q.Id}' has fewer than two options.");
                var ids = new HashSet<string>();
                foreach (MethodOption o in q.Options)
                {
                    if (o == null || string.IsNullOrWhiteSpace(o.Id)) errors.Add($"Closing: question '{q.Id}' has an option without an id.");
                    else if (!ids.Add(o.Id)) errors.Add($"Closing: question '{q.Id}' has option '{o.Id}' twice.");
                    if (o != null && string.IsNullOrWhiteSpace(o.Label)) errors.Add($"Closing: option '{q.Id}/{o.Id}' has no label.");
                }
            }

            foreach (SuspectEntry s in c.Suspects)
                if (s != null && string.IsNullOrWhiteSpace(s.Name)) errors.Add($"Closing: culprit '{s.Id}' has no name.");

            for (int i = 0; i < c.EndingRules.Count; i++)
            {
                EndingRule r = c.EndingRules[i];
                string who = $"Closing: rule {i}";
                if (r == null) { errors.Add($"{who} is empty."); continue; }
                if (c.FindEnding(r.Ending) == null) errors.Add($"{who} leads to unknown ending '{r.Ending}'.");
                foreach (string s in r.Culprits)
                    if (c.FindSuspect(s) == null) errors.Add($"{who} names unknown culprit '{s}'.");
                foreach (RuleCondition cond in r.Conditions)
                {
                    MethodQuestion q = c.FindQuestion(cond?.Question);
                    if (q == null) { errors.Add($"{who} asks about unknown question '{cond?.Question}'."); continue; }
                    foreach (string o in cond.AnyOf)
                        if (!q.Options.Exists(x => x.Id == o)) errors.Add($"{who}: '{o}' isn't an option of '{q.Id}'.");
                }
            }

            if (errors.Count > 0) return errors; // the walk below needs sound ids

            var reached = new HashSet<string>();
            int unmatched = 0;
            foreach (CaseAnswer a in AllAnswers(c))
            {
                if (a.Ending is { } e) reached.Add(e.Id);
                else if (unmatched++ == 0) errors.Add($"Closing: no rule covers {string.Join(", ", a.Describe())}.");
            }
            if (unmatched > 1) errors.Add($"Closing: {unmatched} answers in all have no ending.");
            foreach (EndingEntry e in c.Endings)
                if (e != null && !reached.Contains(e.Id)) errors.Add($"Closing: no answer leads to ending '{e.Id}'.");
            return errors;
        }
    }
}
