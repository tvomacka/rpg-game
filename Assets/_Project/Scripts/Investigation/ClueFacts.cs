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
    /// <item><c>{time:key}</c>: the fact <c>key</c>, an "H:MM" time, spoken period style ("twenty to ten").</item>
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
                string value = arg == null ? Fact(name, caseDef, local)
                    : name.Equals("time", StringComparison.OrdinalIgnoreCase) ? SpokenTime(Fact(arg, caseDef, local))
                    : Derived(name.ToLowerInvariant(), arg, caseDef);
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
                        if (!string.IsNullOrEmpty(f?.Value))
                        {
                            yield return f.Value;
                            if (SpokenTime(f.Value) is { } spoken) yield return spoken;
                        }
                if (c.IsMagical && c.Trace != null && !string.IsNullOrEmpty(c.Trace.WorkingId)) workings.Add(c.Trace.WorkingId);
            }

            foreach (string w in workings)
            {
                yield return Derived("age", w, caseDef);
                yield return Derived("layers", w, caseDef) + " layers";
            }
        }

        /// <summary>An "H:MM" (24-hour) time spoken period style; null if it isn't one.</summary>
        public static string SpokenTime(string hhmm)
        {
            string[] parts = hhmm?.Split(':');
            if (parts == null || parts.Length != 2 || !int.TryParse(parts[0], out int h) || !int.TryParse(parts[1], out int m) ||
                h < 0 || h > 23 || m < 0 || m > 59)
                return null;
            return SpokenTime(h, m);
        }

        /// <summary>
        /// Period style, from a 24-hour time: "nine o'clock", "a quarter past nine", "half past nine", "twenty to ten",
        /// "seven minutes past nine". Midnight and noon by name: "midnight", "a quarter to noon", "ten past midnight".
        /// </summary>
        public static string SpokenTime(int hour, int minute)
        {
            if (minute == 0) return hour == 0 ? "midnight" : hour == 12 ? "noon" : $"{HourWord(hour)} o'clock";
            bool past = minute <= 30;
            int minutes = past ? minute : 60 - minute;
            string hourWord = HourWord(past ? hour : (hour + 1) % 24);
            string amount = minutes switch
            {
                15 => "a quarter",
                30 => "half",
                1 => "one minute",
                _ => minutes % 5 == 0 ? NumberWord(minutes) : $"{NumberWord(minutes)} minutes",
            };
            return $"{amount} {(past ? "past" : "to")} {hourWord}";
        }

        private static string HourWord(int hour) => hour switch
        {
            0 => "midnight",
            12 => "noon",
            _ => NumberWord(hour % 12),
        };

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
            11 => "eleven", 12 => "twelve", 13 => "thirteen", 14 => "fourteen", 15 => "fifteen",
            16 => "sixteen", 17 => "seventeen", 18 => "eighteen", 19 => "nineteen", 20 => "twenty",
            > 20 and < 30 => "twenty-" + NumberWord(n - 20),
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
