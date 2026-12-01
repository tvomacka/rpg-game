using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>A value a clue's texts refer to, written once: <c>{stopped_at}</c> in any text becomes its value.</summary>
    [Serializable]
    public sealed class ClueFact
    {
        public string Key;
        public string Value;
    }

    /// <summary>
    /// Fills placeholders in clue texts, titles, skill findings and inspect texts, so each fact lives in one place
    /// (owner rule, PR #20: changing the stop time or a trace's age means changing one value).
    /// <list type="bullet">
    /// <item><c>{key}</c>: a <see cref="ClueFact"/> of the given clues, else of any clue in the case. <c>{Key}</c> capitalises it.</item>
    /// <item><c>{age:working}</c>: how old that working's trace is, from its <see cref="TraceData.AgeHours"/> ("about half a day").</item>
    /// <item><c>{layers:working}</c>: how many workings left a trace at that working's diagram ("two").</item>
    /// </list>
    /// Unknown placeholders are left as they are, so validation can find them.
    /// </summary>
    public static class ClueFacts
    {
        private static readonly Regex Placeholder = new(@"\{([A-Za-z_]+)(?::([A-Za-z0-9_]+))?\}");

        public static string Resolve(string text, CaseDefinition caseDef, IEnumerable<ClueDefinition> local = null)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            return Placeholder.Replace(text, m =>
            {
                string name = m.Groups[1].Value, arg = m.Groups[2].Success ? m.Groups[2].Value : null;
                string value = arg == null ? Fact(name, caseDef, local) : Derived(name.ToLowerInvariant(), arg, caseDef);
                if (value == null) return m.Value;
                return char.IsUpper(name[0]) ? Capitalise(value) : value;
            });
        }

        /// <summary>Every value a case's texts can contain: facts, trace ages and layer counts. For duplication checks.</summary>
        public static IEnumerable<string> AllValues(CaseDefinition caseDef)
        {
            if (caseDef == null) yield break;
            var workings = new HashSet<string>();
            foreach (ClueDefinition c in caseDef.Clues)
            {
                if (c == null) continue;
                if (c.Facts != null)
                    foreach (ClueFact f in c.Facts)
                        if (!string.IsNullOrEmpty(f?.Value)) yield return f.Value;
                if (c.IsMagical && c.Trace != null && !string.IsNullOrEmpty(c.Trace.WorkingId)) workings.Add(c.Trace.WorkingId);
            }

            foreach (string w in workings)
            {
                yield return Derived("age", w, caseDef);
                yield return Derived("layers", w, caseDef) + " layers";
            }
        }

        /// <summary>Rough, as Arcane Sense reads it: hours, then half days.</summary>
        public static string RoughAge(float hours)
        {
            if (hours < 1.5f) return "about an hour";
            if (hours < 6f) return $"about {NumberWord(Mathf.RoundToInt(hours))} hours";
            int halfDays = Mathf.Max(1, Mathf.RoundToInt(hours / 12f));
            int days = halfDays / 2;
            bool half = halfDays % 2 == 1;
            if (days == 0) return "about half a day";
            string whole = days == 1 ? "a day" : $"{NumberWord(days)} days";
            return half ? $"about {whole} and a half" : $"about {whole}";
        }

        public static string NumberWord(int n) => n switch
        {
            0 => "no", 1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five",
            6 => "six", 7 => "seven", 8 => "eight", 9 => "nine", 10 => "ten",
            _ => n.ToString(CultureInfo.InvariantCulture),
        };

        private static string Fact(string key, CaseDefinition caseDef, IEnumerable<ClueDefinition> local)
        {
            if (local != null)
                foreach (ClueDefinition c in local)
                    if (FactOf(c, key) is { } v) return v;
            if (caseDef != null)
                foreach (ClueDefinition c in caseDef.Clues)
                    if (FactOf(c, key) is { } v) return v;
            return null;
        }

        private static string FactOf(ClueDefinition clue, string key)
        {
            if (clue?.Facts == null) return null;
            foreach (ClueFact f in clue.Facts)
                if (f != null && string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase)) return f.Value;
            return null;
        }

        private static string Derived(string kind, string working, CaseDefinition caseDef)
        {
            TraceData trace = TraceOf(working, caseDef);
            if (trace == null) return null;
            switch (kind)
            {
                case "age":
                    return RoughAge(trace.AgeHours);
                case "layers":
                    var here = new HashSet<string>();
                    foreach (ClueDefinition c in caseDef.Clues)
                        if (c != null && c.IsMagical && c.Trace != null &&
                            Vector3.Distance(c.Trace.DiagramPosition, trace.DiagramPosition) < 0.01f)
                            here.Add(c.Trace.WorkingId);
                    return NumberWord(here.Count);
                default:
                    return null;
            }
        }

        private static TraceData TraceOf(string working, CaseDefinition caseDef)
        {
            if (caseDef == null) return null;
            foreach (ClueDefinition c in caseDef.Clues)
                if (c != null && c.IsMagical && c.Trace != null && c.Trace.WorkingId == working)
                    return c.Trace;
            return null;
        }

        private static string Capitalise(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
