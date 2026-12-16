using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CaseEditor;

namespace RpgGame.Editor
{
    /// <summary>
    /// Reads this game's Yarn scripts for the case report (#66): every <c>&lt;&lt;add_clue "x"&gt;&gt;</c> line becomes a
    /// <see cref="ClueSource"/>, with the routes that reach it, and every <c>fact("k")</c> / <c>fact_time("k")</c> a
    /// <see cref="TextUse"/>. A text reader, not Yarn's compiler, so it stays simple:
    /// <list type="bullet">
    /// <item>A line's conditions are the options and <c>&lt;&lt;if&gt;&gt;</c> branches it sits in, plus the conditions of
    /// the jumps into its node, followed back to the start node of a person (a Talk object's dialogue node).</item>
    /// <item>Only plain "and" terms are read: <c>skill("S")</c> needs the skill, <c>has_clue("x")</c> and
    /// <c>has_finding("x")</c> need that clue, <c>presented() == "t"</c> needs a line of topic t. Anything else ("not",
    /// "or", variables, an earlier branch not taken) counts as passable.</item>
    /// </list>
    /// </summary>
    public static class YarnClueScan
    {
        private static readonly Regex AddClue = new(@"<<\s*add_clue\s+""([^""]+)""\s*>>");
        private static readonly Regex Jump = new(@"<<\s*jump\s+([A-Za-z0-9_]+)\s*>>");
        private static readonly Regex FactCall = new(@"\bfact(?:_time)?\s*\(\s*""([^""]+)""");
        private static readonly Regex OptionIf = new(@"^->.*<<\s*if\s+(.*?)>>");
        private static readonly Regex If = new(@"^<<\s*(if|elseif)\s+(.*?)>>\s*$");

        public sealed class Result
        {
            public List<ClueSource> Sources = new();
            public List<TextUse> Texts = new();
        }

        private sealed class Site
        {
            public string Node, Target, Where;
            public Route Conditions;
        }

        /// <param name="scripts">Each script's file name and text.</param>
        /// <param name="people">Start node → the person it is a conversation with.</param>
        /// <param name="topicClues">A topic id → the ids of its clues; empty for an unknown topic.</param>
        public static Result Scan(IEnumerable<(string File, string Text)> scripts, IDictionary<string, string> people,
                                  Func<string, List<string>> topicClues)
        {
            var result = new Result();
            var jumps = new List<Site>();
            var adds = new List<Site>();
            foreach ((string file, string text) in scripts) ReadScript(file, text, topicClues, jumps, adds, result.Texts);

            // Entry routes of each node: from each person's start node, along jumps, keeping only the weakest routes.
            var entry = new Dictionary<string, List<Route>>();
            var whose = new Dictionary<string, HashSet<string>>();
            foreach (KeyValuePair<string, string> p in people)
            {
                AddRoute(entry, p.Key, Route.Open);
                Owner(whose, p.Key).Add(p.Value);
            }

            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (Site j in jumps.Where(j => entry.ContainsKey(j.Node)))
                {
                    foreach (Route r in entry[j.Node].ToList())
                        changed |= AddRoute(entry, j.Target, Merge(r, j.Conditions));
                    int before = Owner(whose, j.Target).Count;
                    Owner(whose, j.Target).UnionWith(whose[j.Node]);
                    changed |= whose[j.Target].Count != before;
                }
            }

            foreach (Site a in adds)
            {
                var routes = new Dictionary<string, List<Route>>();
                if (entry.TryGetValue(a.Node, out List<Route> into))
                    foreach (Route r in into) AddRoute(routes, a.Node, Merge(r, a.Conditions));
                string who = whose.TryGetValue(a.Node, out HashSet<string> w) ? string.Join(", ", w.OrderBy(x => x)) : "nobody (node not reached)";
                result.Sources.Add(new ClueSource
                {
                    ClueId = a.Target, Kind = SourceKind.Conversation, Where = $"Conversation with {who}: {a.Where}", Place = who,
                    Routes = routes.TryGetValue(a.Node, out List<Route> list) ? list : new List<Route>(),
                });
            }

            return result;
        }

        private static void ReadScript(string file, string text, Func<string, List<string>> topicClues,
                                       List<Site> jumps, List<Site> adds, List<TextUse> texts)
        {
            string[] lines = text.Replace("\r", "").Split('\n');
            string node = null;
            bool inBody = false;
            var options = new List<(int Indent, Route Cond)>();
            var ifs = new List<Route>();
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i], t = raw.Trim();
                if (t.Length == 0 || t.StartsWith("//")) continue;
                if (!inBody)
                {
                    if (t.StartsWith("title:")) node = t.Substring(6).Trim();
                    else if (t == "---") inBody = true;
                    continue;
                }

                if (t == "===")
                {
                    inBody = false;
                    options.Clear();
                    ifs.Clear();
                    continue;
                }

                int indent = raw.Length - raw.TrimStart().Length;
                options.RemoveAll(o => o.Indent >= indent);
                string where = $"{file}:{i + 1} ({node})";

                Match m;
                if (t.StartsWith("->"))
                {
                    m = OptionIf.Match(t);
                    options.Add((indent, m.Success ? Parse(m.Groups[1].Value, topicClues) : Route.Open));
                }
                else if ((m = If.Match(t)).Success)
                {
                    if (m.Groups[1].Value == "if") ifs.Add(Parse(m.Groups[2].Value, topicClues));
                    else if (ifs.Count > 0) ifs[^1] = Parse(m.Groups[2].Value, topicClues);
                }
                else if (Regex.IsMatch(t, @"^<<\s*else\s*>>$") && ifs.Count > 0) ifs[^1] = Route.Open;
                else if (Regex.IsMatch(t, @"^<<\s*endif\s*>>$") && ifs.Count > 0) ifs.RemoveAt(ifs.Count - 1);

                Route here = options.Select(o => o.Cond).Concat(ifs).Aggregate(Route.Open, Merge);
                foreach (Match j in Jump.Matches(t)) jumps.Add(new Site { Node = node, Target = j.Groups[1].Value, Conditions = here, Where = where });
                foreach (Match a in AddClue.Matches(t)) adds.Add(new Site { Node = node, Target = a.Groups[1].Value, Conditions = here, Where = where });
                var keys = FactCall.Matches(t).Select(f => f.Groups[1].Value.ToLowerInvariant()).ToList();
                if (keys.Count > 0) texts.Add(new TextUse { Where = "Yarn " + where, Text = t, FactKeys = keys });
            }
        }

        /// <summary>The plain "and" terms of a Yarn condition this reader understands, as a route.</summary>
        public static Route Parse(string condition, Func<string, List<string>> topicClues)
        {
            var r = new Route();
            foreach (string term in SplitAnd(condition))
            {
                Match m;
                if ((m = Regex.Match(term, @"^skill\(\s*""([^""]+)""\s*\)$")).Success) r.Skills.Add(m.Groups[1].Value);
                else if ((m = Regex.Match(term, @"^has_(?:clue|finding)\(\s*""([^""]+)""\s*\)$")).Success) r.ClueGroups.Add(new List<string> { m.Groups[1].Value });
                else if ((m = Regex.Match(term, @"^presented\(\s*\)\s*==\s*""([^""]+)""$")).Success) r.ClueGroups.Add(topicClues(m.Groups[1].Value) ?? new List<string>());
            }

            return r;
        }

        /// <summary>Splits at " and " outside brackets and quotes; each part trimmed.</summary>
        private static IEnumerable<string> SplitAnd(string condition)
        {
            int depth = 0, start = 0;
            bool quoted = false;
            for (int i = 0; i < condition.Length; i++)
            {
                char ch = condition[i];
                if (ch == '"') quoted = !quoted;
                else if (!quoted && ch == '(') depth++;
                else if (!quoted && ch == ')') depth--;
                else if (!quoted && depth == 0 && string.CompareOrdinal(condition, i, " and ", 0, 5) == 0)
                {
                    yield return condition.Substring(start, i - start).Trim();
                    start = i + 5;
                    i += 4;
                }
            }

            yield return condition.Substring(start).Trim();
        }

        public static Route Merge(Route a, Route b)
        {
            var r = new Route { Skills = a.Skills.Union(b.Skills).ToList(), ClueGroups = a.ClueGroups.Select(g => g.ToList()).ToList() };
            foreach (List<string> g in b.ClueGroups)
                if (!r.ClueGroups.Any(x => x.Count == g.Count && x.All(g.Contains))) r.ClueGroups.Add(g.ToList());
            return r;
        }

        /// <summary>Adds a route unless one already there asks for no more than it; drops those it makes unneeded.</summary>
        private static bool AddRoute(Dictionary<string, List<Route>> routes, string node, Route r)
        {
            if (!routes.TryGetValue(node, out List<Route> list)) routes[node] = list = new List<Route>();
            if (list.Any(r.Includes)) return false;
            list.RemoveAll(x => x.Includes(r));
            list.Add(r);
            return true;
        }

        private static HashSet<string> Owner(Dictionary<string, HashSet<string>> whose, string node) =>
            whose.TryGetValue(node, out HashSet<string> s) ? s : whose[node] = new HashSet<string>();
    }
}
