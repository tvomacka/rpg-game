using System.Collections.Generic;
using System.Linq;

namespace CaseEditor
{
    /// <summary>The five columns of the case graph, left to right: how evidence flows to an ending (#70).</summary>
    public enum GraphColumn
    {
        Place,
        Clue,
        Contradiction,
        Conclusion,
        Ending,
    }

    public sealed class GraphNode
    {
        /// <summary>Unique: "p:" place name, "c:" clue id, "x:" side-by-side clue id, "k:" answer name, "e:" ending id.</summary>
        public string Id;
        public GraphColumn Column;
        /// <summary>The short name on the node.</summary>
        public string Label;
        /// <summary>What the panel under the graph shows when the node is selected: its text, its gates, what it points to.</summary>
        public string Detail;
        /// <summary>A clue (or side-by-side entry) that points to no answer.</summary>
        public bool Orphan;
        /// <summary>A wrong answer, or an ending that isn't the right one.</summary>
        public bool Herring;
        /// <summary>
        /// For an ending that isn't the right one, its outcome ("partial", "wrong"): shown instead of reachable or blocked,
        /// since no clue leading there isn't a problem.
        /// </summary>
        public string Outcome;
        /// <summary>For an answer: the clues pointing to it.</summary>
        public List<string> SupportedBy = new();
        /// <summary>The check results about this node (#70): shown in the panel when it is selected, and as an icon on it.</summary>
        public List<CaseFinding> Findings = new();
        /// <summary>The worst of <see cref="Findings"/>; null when there are none.</summary>
        public Severity? Worst => Findings.Count == 0 ? null : Findings.Min(f => f.Severity);
        /// <summary>For an ending: its ways, each a list of groups of answer node ids, one of each group needed.</summary>
        public List<List<List<string>>> Ways = new();
        public float X, Y, W, H;
    }

    public sealed class GraphEdge
    {
        public string From, To;
        /// <summary>The skills this line needs (a skill check on the way to a clue); empty for most.</summary>
        public List<string> Skills = new();
        /// <summary>Into a wrong answer, or from an answer into an ending that isn't the right one.</summary>
        public bool Herring;
    }

    /// <summary>One "what if" of the graph: which clues are found, how many clues each answer keeps, which endings are reachable.</summary>
    public sealed class GraphState
    {
        public HashSet<string> Found;
        public HashSet<string> Skills;
        public HashSet<string> Missed;
        /// <summary>By answer node id: how many of its clues the player can still find.</summary>
        public Dictionary<string, int> CluesLeft = new();
        /// <summary>By ending node id.</summary>
        public Dictionary<string, bool> Reachable = new();

        /// <summary>A place taken away, or a clue the player can't find any more.</summary>
        public bool IsLost(GraphNode n) => n.Column switch
        {
            GraphColumn.Place => Missed.Contains(n.Id),
            GraphColumn.Clue or GraphColumn.Contradiction => !Found.Contains(n.Id.Substring(2)),
            _ => false,
        };
    }

    /// <summary>
    /// The case as a graph (#70): where clues are found → clues → side-by-side entries → answers → endings, in fixed
    /// columns ordered to reduce crossings. The layout is computed here once; the window draws it and the HTML export
    /// writes the positions into the page, so the two can't disagree. Reachability is <see cref="CaseReachability"/>'s.
    /// </summary>
    public sealed class CaseGraph
    {
        /// <summary>The tab in the window and the section in the HTML export.</summary>
        public const string Title = "Graph";

        public static readonly string[] ColumnTitles = { "Where", "Clue", "Side by side", "Answer", "Ending" };
        public static readonly float[] ColumnX = { 0, 185, 450, 655, 910 };
        public static readonly float[] ColumnW = { 150, 230, 170, 220, 190 };
        public const float Row = 27, Top = 34, NodeHeight = 21;

        public List<GraphNode> Nodes = new();
        public List<GraphEdge> Edges = new();
        public List<string> Skills = new();
        /// <summary>The reachability rule compiled for this case; the HTML export writes it into the page.</summary>
        public List<ClueConditions> Conditions;
        public float Width => ColumnX[4] + ColumnW[4];
        public float Height;

        public GraphNode Find(string id) => Nodes.Find(n => n.Id == id);

        /// <summary>The graph of <paramref name="c"/>, with each of <paramref name="findings"/> on the nodes it is about.</summary>
        public static CaseGraph Build(CaseModel c, IEnumerable<CaseFinding> findings = null)
        {
            var g = new CaseGraph { Skills = c.Skills.ToList(), Conditions = CaseReachability.Compile(c) };
            var shown = c.Conclusions.Where(x => x.NeededForRightEnding || x.SupportedBy.Count > 0).ToList();
            string ClueNode(string id) => c.FindClue(id) is { } clue ? (clue.IsContradiction ? "x:" : "c:") + id : null;
            foreach (CaseFinding f in findings ?? Enumerable.Empty<CaseFinding>())
            foreach (string id in f.Clues.Select(ClueNode).Concat(f.Answers.Select(a => "k:" + a)).Concat(f.Endings.Select(e => "e:" + e)).Where(id => id != null))
            {
                if (!g._findings.TryGetValue(id, out List<CaseFinding> list)) g._findings[id] = list = new List<CaseFinding>();
                if (!list.Contains(f)) list.Add(f);
            }

            foreach (ClueConditions cc in g.Conditions)
            foreach (ClueWay w in cc.Ways)
            {
                string place = "p:" + w.Place;
                if (g.Find(place) == null) g.Add(place, GraphColumn.Place, w.Place, PlaceDetail(c, w.Place));
                if (!g.Edges.Any(e => e.From == place && e.To == ClueNode(cc.Clue) && e.Skills.SequenceEqual(w.Skills)))
                    g.Edges.Add(new GraphEdge { From = place, To = ClueNode(cc.Clue), Skills = w.Skills.ToList() });
            }

            foreach (ClueModel clue in c.Clues)
            {
                var to = shown.Where(x => x.SupportedBy.Contains(clue.Id)).ToList();
                bool side = c.Clues.Any(x => x.SideBySide.Contains(clue.Id));
                GraphNode n = g.Add(ClueNode(clue.Id), clue.IsContradiction ? GraphColumn.Contradiction : GraphColumn.Clue,
                    (clue.IsContradiction ? "◆ " : "") + Short(clue.Readable, clue.Id), ClueDetail(c, clue, to));
                n.Orphan = to.Count == 0 && !side;
                foreach (string s in clue.SideBySide.Where(s => c.FindClue(s) != null))
                    g.Edges.Add(new GraphEdge { From = ClueNode(s), To = n.Id });
            }

            foreach (ConclusionModel x in shown)
            {
                GraphNode n = g.Add("k:" + x.Name, GraphColumn.Conclusion, x.Answer,
                    $"{x.Question} {x.Answer}\n{(x.NeededForRightEnding ? "The right ending needs this answer." : "A wrong answer: the right ending doesn't need it.")}");
                n.Herring = !x.NeededForRightEnding;
                n.SupportedBy = x.SupportedBy.Where(id => c.FindClue(id) != null).ToList();
                foreach (string id in n.SupportedBy) g.Edges.Add(new GraphEdge { From = ClueNode(id), To = n.Id, Herring = n.Herring });
            }

            foreach (EndingModel e in c.Endings)
            {
                GraphNode n = g.Add("e:" + e.Id, GraphColumn.Ending, string.IsNullOrWhiteSpace(e.Title) ? e.Id : e.Title,
                    $"{e.Title} ({e.Outcome})\n{(e.Needs.Count == 0 ? "No answer leads here." : string.Join("\n", e.Needs))}");
                n.Herring = !e.IsRight;
                if (n.Herring) n.Outcome = (e.Outcome ?? "not right").ToLowerInvariant();
                n.Ways = e.Ways.Select(w => w.OneOfEach.Select(grp => grp.Select(a => "k:" + a).ToList()).ToList()).ToList();
                foreach (string k in n.Ways.SelectMany(w => w).SelectMany(grp => grp).Distinct().Where(k => g.Find(k) != null))
                    g.Edges.Add(new GraphEdge { From = k, To = n.Id, Herring = n.Herring });
            }

            g.Layout();
            return g;
        }

        private readonly Dictionary<string, List<CaseFinding>> _findings = new();

        private GraphNode Add(string id, GraphColumn column, string label, string detail)
        {
            List<CaseFinding> about = _findings.TryGetValue(id, out List<CaseFinding> f) ? f : new List<CaseFinding>();
            var n = new GraphNode
            {
                Id = id, Column = column, Detail = detail, Findings = about,
                Label = Fit(label, ColumnW[(int)column] - BadgeWidth(column) - (about.Count > 0 ? IconWidth : 0)),
            };
            Nodes.Add(n);
            return n;
        }

        /// <summary>Fixed columns; within a column, a few rounds of barycenter ordering (each node moves toward its neighbours' average row).</summary>
        private void Layout()
        {
            var columns = Enumerable.Range(0, 5).Select(i => Nodes.Where(n => (int)n.Column == i).ToList()).ToList();
            var row = new Dictionary<GraphNode, float>();
            foreach (var col in columns)
                for (int i = 0; i < col.Count; i++) row[col[i]] = i;

            void Order(int ci, bool fromLeft)
            {
                var bary = columns[ci].ToDictionary(n => n, n =>
                {
                    var near = Edges.Where(e => fromLeft ? e.To == n.Id : e.From == n.Id).Select(e => Find(fromLeft ? e.From : e.To)).ToList();
                    return near.Count > 0 ? near.Average(m => row[m]) : row[n];
                });
                columns[ci] = columns[ci].OrderBy(n => n.Herring).ThenBy(n => n.Orphan).ThenBy(n => bary[n]).ToList();
                for (int i = 0; i < columns[ci].Count; i++) row[columns[ci][i]] = i;
            }

            for (int round = 0; round < 6; round++)
            {
                for (int ci = 1; ci < 5; ci++) Order(ci, true);
                for (int ci = 3; ci >= 0; ci--) Order(ci, false);
            }

            int most = columns.Max(col => col.Count);
            Height = Top + most * Row + 10;
            for (int ci = 0; ci < 5; ci++)
            {
                float offset = (most - columns[ci].Count) * Row / 2;
                foreach (GraphNode n in columns[ci])
                {
                    n.X = ColumnX[ci];
                    n.W = ColumnW[ci];
                    n.Y = Top + offset + row[n] * Row;
                    n.H = NodeHeight;
                }
            }

            Nodes = columns.SelectMany(col => col).ToList();
        }

        /// <summary>The graph with these skills, and these places and clues (node ids) taken away.</summary>
        public GraphState Evaluate(ICollection<string> skills, ICollection<string> missed)
        {
            var s = new GraphState { Skills = new HashSet<string>(skills), Missed = new HashSet<string>(missed) };
            s.Found = CaseReachability.Findable(Conditions, s.Skills,
                missed.Where(id => id.StartsWith("p:")).Select(id => id.Substring(2)).ToList(),
                missed.Where(id => id.StartsWith("c:") || id.StartsWith("x:")).Select(id => id.Substring(2)).ToList());
            foreach (GraphNode n in Nodes.Where(n => n.Column == GraphColumn.Conclusion)) s.CluesLeft[n.Id] = n.SupportedBy.Count(s.Found.Contains);
            foreach (GraphNode n in Nodes.Where(n => n.Column == GraphColumn.Ending))
                s.Reachable[n.Id] = n.Ways.Any(w => w.All(grp => grp.Any(k => s.CluesLeft.TryGetValue(k, out int left) && left > 0)));
            return s;
        }

        /// <summary>A line is lost when either end is, or it needs a skill that is off.</summary>
        public bool IsLost(GraphEdge e, GraphState s) =>
            s.IsLost(Find(e.From)) || s.IsLost(Find(e.To)) || !e.Skills.All(s.Skills.Contains);

        /// <summary>The node, everything that feeds it and everything it feeds: what a click highlights.</summary>
        public HashSet<string> Connected(string id)
        {
            var all = new HashSet<string> { id };
            foreach (bool forward in new[] { true, false })
            {
                var queue = new Queue<string>(new[] { id });
                while (queue.Count > 0)
                {
                    string at = queue.Dequeue();
                    foreach (GraphEdge e in Edges.Where(e => (forward ? e.From : e.To) == at))
                        if (all.Add(forward ? e.To : e.From)) queue.Enqueue(forward ? e.To : e.From);
                }
            }

            return all;
        }

        /// <summary>The room a node with check results keeps for their icon, left of its badge.</summary>
        public const float IconWidth = 16;

        /// <summary>The room a node keeps at its right for its badge ("✓3", "reachable").</summary>
        public static float BadgeWidth(GraphColumn column) => column switch
        {
            GraphColumn.Conclusion => 28,
            GraphColumn.Ending => 62,
            _ => 0,
        };

        /// <summary>"Keen Sense" → "KS": the mark on a line that needs the skill.</summary>
        public static string Mark(string skill) => string.Concat(skill.Split(' ').Where(w => w.Length > 0).Select(w => char.ToUpperInvariant(w[0])));

        private static string Short(string text, string fallback) => string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();

        /// <summary>Cut a label to what fits its column (about 5.6 px a character at 11.5 px), at a word where it can.</summary>
        private static string Fit(string label, float width)
        {
            int max = (int)(width / 5.6f) - 2;
            label ??= string.Empty;
            if (label.Length <= max) return label;
            string cut = label.Substring(0, max - 1);
            int space = cut.LastIndexOf(' ');
            return (space > max / 2 ? cut.Substring(0, space) : cut).TrimEnd(',', ';', ':', '.', ' ') + "…";
        }

        private static string PlaceDetail(CaseModel c, string place) =>
            $"{place}\nGives: " + string.Join(", ", c.Sources.Where(s => s.PlaceName == place).Select(s => s.ClueId).Distinct());

        private static string ClueDetail(CaseModel c, ClueModel clue, List<ConclusionModel> to)
        {
            var lines = new List<string>
            {
                (clue.IsStatement ? clue.Speaker + ": " : "") + clue.Readable,
                $"Clue {clue.Id}" + (string.IsNullOrEmpty(clue.Topic) ? "" : $", journal topic {clue.Topic}") + (clue.Optional ? ", optional" : ""),
            };
            foreach (ClueSource s in c.SourcesOf(clue.Id))
                lines.Add($"Found at {s.Where}: " + (s.Routes.Count == 0 ? "never reached" : string.Join(" or ", s.Routes.Select(r => r.Describe()))));
            if (clue.CheckSkill != null) lines.Add($"[{clue.CheckSkill}] check: " + (clue.FoundOnlyIfCheckPasses ? "found only if it passes" : "adds a finding"));
            if (clue.IsContradiction) lines.Add("Needs both: " + string.Join(" + ", clue.SideBySide));
            if (clue.RecordedOnlyAfterAnyOf.Count > 0) lines.Add("Recorded only after one of: " + string.Join(", ", clue.RecordedOnlyAfterAnyOf));
            lines.Add(to.Count > 0 ? "Points to: " + string.Join("; ", to.Select(x => x.Name)) : "Points to no answer.");
            return string.Join("\n", lines);
        }
    }
}
