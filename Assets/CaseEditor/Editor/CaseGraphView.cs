using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CaseEditor
{
    /// <summary>
    /// The Graph tab of the case report window (#70), in UI Toolkit: <see cref="CaseGraph"/>'s layout drawn with
    /// <see cref="Painter2D"/>, a bar for highlight, what if missed and the skill filter, and a panel for the selected
    /// node. Every state comes from <see cref="CaseGraph.Evaluate"/>, so it is the same rule as the report's checks.
    /// </summary>
    public sealed class CaseGraphView : VisualElement
    {
        private static readonly Color Ink = new(0.85f, 0.85f, 0.85f), Muted = new(0.55f, 0.55f, 0.55f), Box = new(0.22f, 0.22f, 0.22f),
            BoxHerring = new(0.18f, 0.18f, 0.18f), Ring = new(0.25f, 0.5f, 1f), Ok = new(0.2f, 0.75f, 0.35f), Warn = new(0.9f, 0.6f, 0.1f), Err = new(0.9f, 0.25f, 0.25f);

        private readonly VisualElement _bar = new(), _canvas = new();
        private readonly Label _hint = new(), _panel = new(), _status = new();
        private readonly VisualElement _panelBox = new(), _findingRows = new();
        private readonly Dictionary<string, Image> _icons = new();
        private readonly ScrollView _scroll = new(ScrollViewMode.VerticalAndHorizontal);
        private readonly Dictionary<string, (Label Name, Label Badge)> _labels = new();
        private readonly HashSet<string> _missed = new();
        private readonly HashSet<string> _skills = new();
        private CaseGraph _graph;
        private GraphState _state;
        private HashSet<string> _lit;
        private string _selected;
        private bool _missMode;

        public CaseGraphView()
        {
            style.flexGrow = 1;
            _bar.style.flexDirection = FlexDirection.Row;
            _bar.style.flexWrap = Wrap.Wrap;
            _bar.style.alignItems = Align.Center;
            _bar.style.paddingLeft = _bar.style.paddingTop = 4;
            Add(_bar);
            _scroll.style.flexGrow = 1;
            _scroll.Add(_canvas);
            Add(_scroll);
            _panelBox.style.minHeight = 60;
            _panelBox.style.flexShrink = 0;
            _panelBox.style.paddingLeft = _panelBox.style.paddingRight = _panelBox.style.paddingTop = _panelBox.style.paddingBottom = 6;
            _panelBox.style.borderTopWidth = 1;
            _panelBox.style.borderTopColor = Muted;
            foreach (Label l in new[] { _panel, _status })
            {
                l.style.whiteSpace = WhiteSpace.Normal;
                l.selection.isSelectable = true;
            }

            _panelBox.Add(_panel);
            _panelBox.Add(_findingRows);
            _panelBox.Add(_status);
            Add(_panelBox);
            _canvas.generateVisualContent += Draw;
            _canvas.RegisterCallback<PointerDownEvent>(e => Click(e.localPosition));
        }

        /// <summary>The node ids lit by the last click (null: none), for tests.</summary>
        public IReadOnlyCollection<string> Lit => _lit;
        public GraphState State => _state;
        public CaseGraph Graph => _graph;
        /// <summary>The check results the panel lists for the selected node, for tests.</summary>
        public IEnumerable<string> FindingLines => _findingRows.Query<Label>().ToList().Select(l => l.text);
        /// <summary>The badge a node shows now, for tests.</summary>
        public string Badge(string id) => _labels[id].Badge?.text;

        public void Show(CaseGraph graph)
        {
            _graph = graph;
            _missed.Clear();
            _skills.Clear();
            _skills.UnionWith(graph.Skills);
            _selected = null;
            BuildBar();
            BuildCanvas();
            Refresh();
        }

        private void BuildBar()
        {
            _bar.Clear();
            var mode = new ModeSwitch("Highlight", "What if missed", m =>
            {
                _missMode = m;
                _selected = null;
                Refresh();
            });
            _bar.Add(mode);
            foreach (string skill in _graph.Skills)
            {
                var t = new Toggle(skill) { value = true };
                t.style.marginLeft = 12;
                t.labelElement.style.minWidth = 0;
                t.RegisterValueChangedCallback(e =>
                {
                    if (e.newValue) _skills.Add(skill);
                    else _skills.Remove(skill);
                    Refresh();
                });
                _bar.Add(t);
            }

            _bar.Add(new Button(() =>
            {
                _missed.Clear();
                _selected = null;
                foreach (Toggle t in _bar.Query<Toggle>().ToList()) t.SetValueWithoutNotify(true);
                _skills.UnionWith(_graph.Skills);
                Refresh();
            }) { text = "Reset" });
            _hint.style.color = Muted;
            _hint.style.marginLeft = 8;
            _bar.Add(_hint);
        }

        private void BuildCanvas()
        {
            _canvas.Clear();
            _labels.Clear();
            _icons.Clear();
            _canvas.style.width = _graph.Width + 10;
            _canvas.style.height = _graph.Height;
            for (int i = 0; i < CaseGraph.ColumnTitles.Length; i++)
                _canvas.Add(Text(CaseGraph.ColumnTitles[i].ToUpperInvariant(), CaseGraph.ColumnX[i], 2, 200, Muted, 10));
            foreach (GraphNode n in _graph.Nodes)
            {
                Label name = Text(n.Label, n.X + 6, n.Y + 3, n.W - 12 - CaseGraph.BadgeWidth(n.Column), Ink, 11);
                Label badge = n.Column >= GraphColumn.Conclusion ? Text("", n.X, n.Y + 3, n.W - 6, Muted, 10) : null;
                if (badge != null)
                {
                    badge.style.unityTextAlign = TextAnchor.UpperRight;
                    badge.style.unityFontStyleAndWeight = FontStyle.Bold;
                }

                _labels[n.Id] = (name, badge);
                if (n.Worst is not { } worst) continue;
                var icon = new Image { image = IconOf(worst), pickingMode = PickingMode.Ignore };
                icon.style.position = Position.Absolute;
                icon.style.left = n.X + n.W - CaseGraph.BadgeWidth(n.Column) - CaseGraph.IconWidth;
                icon.style.top = n.Y + 3;
                icon.style.width = icon.style.height = 14;
                _canvas.Add(icon);
                _icons[n.Id] = icon;
            }

            // The skill a line needs, marked at its end ("KS"), as in the export.
            foreach (GraphEdge e in _graph.Edges.Where(e => e.Skills.Count > 0))
            {
                GraphNode b = _graph.Find(e.To);
                Label mark = Text(string.Join("+", e.Skills.Select(CaseGraph.Mark)), b.X - 33, b.Y + b.H / 2 - 13, 30, Muted, 9);
                mark.style.unityTextAlign = TextAnchor.LowerRight;
                mark.style.unityFontStyleAndWeight = FontStyle.Bold;
            }
        }

        private Label Text(string text, float x, float y, float w, Color color, int size)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.position = Position.Absolute;
            l.style.left = x;
            l.style.top = y;
            l.style.width = w;
            l.style.color = color;
            l.style.fontSize = size;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            _canvas.Add(l);
            return l;
        }

        private void Click(Vector2 at)
        {
            GraphNode n = _graph?.Nodes.Find(x => new Rect(x.X, x.Y, x.W, x.H).Contains(at));
            if (n == null) return;
            ClickNode(n.Id);
        }

        /// <summary>What a click on a node does: in "what if missed", a place or clue is taken away or given back; otherwise it is selected.</summary>
        public void ClickNode(string id)
        {
            GraphNode n = _graph.Find(id);
            if (_missMode && n.Column <= GraphColumn.Contradiction)
            {
                if (!_missed.Remove(id)) _missed.Add(id);
                _selected = id;
            }
            else _selected = _selected == id ? null : id;

            Refresh();
        }

        public void SetMissMode(bool on)
        {
            _missMode = on;
            _bar.Q<ModeSwitch>()?.Set(on);
            _selected = null;
            Refresh();
        }

        public void SetSkill(string skill, bool on)
        {
            if (on) _skills.Add(skill);
            else _skills.Remove(skill);
            _bar.Query<Toggle>().Where(t => t.label == skill).ForEach(t => t.SetValueWithoutNotify(on));
            Refresh();
        }

        private void Refresh()
        {
            if (_graph == null) return;
            _state = _graph.Evaluate(_skills, _missed);
            _lit = _selected != null && !_missMode ? _graph.Connected(_selected) : null;
            _hint.text = _missMode ? "Click places or clues to take them away, as if the player missed them." : "Click a node to see what feeds it and what it feeds.";
            foreach (GraphNode n in _graph.Nodes)
            {
                (Label name, Label badge) = _labels[n.Id];
                bool lost = _state.IsLost(n), dim = _lit != null && !_lit.Contains(n.Id);
                name.style.color = lost ? Muted : Ink;
                name.style.opacity = dim ? 0.25f : 1;
                if (_icons.TryGetValue(n.Id, out Image icon)) icon.style.opacity = dim ? 0.25f : 1;
                if (badge == null) continue;
                badge.style.opacity = dim ? 0.25f : 1;
                if (n.Column == GraphColumn.Conclusion)
                {
                    int left = _state.CluesLeft[n.Id];
                    badge.text = (left >= 3 ? "✓" : left > 0 ? "⚠" : "✕") + left;
                    badge.style.color = n.Herring ? Muted : left >= 3 ? Ok : left > 0 ? Warn : Err;
                }
                else
                {
                    bool ok = _state.Reachable[n.Id];
                    badge.text = n.Herring ? n.Outcome : ok ? "reachable" : "blocked";
                    badge.style.color = n.Herring ? Muted : ok ? Ok : Err;
                }
            }

            ShowPanel();
            _canvas.MarkDirtyRepaint();
        }

        /// <summary>The selected node's detail, then each check result about it (icon and message), then the status line.</summary>
        private void ShowPanel()
        {
            var lines = new List<string>();
            _findingRows.Clear();
            if (_selected != null)
            {
                GraphNode n = _graph.Find(_selected);
                lines.Add(n.Detail);
                if (n.Column == GraphColumn.Conclusion) lines.Add($"{n.SupportedBy.Count} clue(s) point here; the player can still find {_state.CluesLeft[n.Id]}.");
                foreach (CaseFinding f in n.Findings)
                {
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexStart, marginTop = 2 } };
                    row.Add(new Image { image = IconOf(f.Severity), style = { width = 16, height = 16, flexShrink = 0, marginRight = 4 } });
                    var text = new Label(f.Message) { style = { whiteSpace = WhiteSpace.Normal, flexShrink = 1 } };
                    text.selection.isSelectable = true;
                    row.Add(text);
                    _findingRows.Add(row);
                }
            }

            _panel.text = string.Join("\n", lines);
            _panel.style.display = lines.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            var status = new List<string>();
            if (_missed.Count > 0) status.Add("Missed: " + string.Join(", ", _missed.Select(id => _graph.Find(id).Label)) + ".");
            var off = _graph.Skills.Where(s => !_skills.Contains(s)).ToList();
            if (off.Count > 0) status.Add("Skills off: " + string.Join(", ", off) + ".");
            var right = _graph.Nodes.Where(n => n.Column == GraphColumn.Ending && !n.Herring).ToList();
            status.Add("Right ending: " + (right.Count > 0 && right.All(n => _state.Reachable[n.Id]) ? "reachable." : "blocked."));
            _status.text = string.Join(" ", status);
        }

        /// <summary>Unity's own console icons, as in its warnings and errors.</summary>
        private static Texture IconOf(Severity s) =>
            EditorGUIUtility.IconContent(s == Severity.Error ? "console.erroricon.sml" : "console.warnicon.sml").image;

        private void Draw(MeshGenerationContext ctx)
        {
            if (_graph == null || _state == null) return;
            Painter2D p = ctx.painter2D;
            foreach (GraphEdge e in _graph.Edges)
            {
                GraphNode a = _graph.Find(e.From), b = _graph.Find(e.To);
                bool lost = _graph.IsLost(e, _state), on = _lit != null && _lit.Contains(e.From) && _lit.Contains(e.To);
                float alpha = lost ? 0.08f : _lit != null && !on ? 0.06f : e.Herring ? 0.35f : 0.75f;
                p.strokeColor = on && !lost ? Ring : new Color(Muted.r, Muted.g, Muted.b, alpha);
                p.lineWidth = on && !lost ? 1.8f : 1.2f;
                var from = new Vector2(a.X + a.W, a.Y + a.H / 2);
                var to = new Vector2(b.X, b.Y + b.H / 2);
                Curve(p, from, to, e.Skills.Count > 0 ? 5 : e.Herring ? 2 : 0, 3);
            }

            foreach (GraphNode n in _graph.Nodes)
            {
                bool lost = _state.IsLost(n), dim = _lit != null && !_lit.Contains(n.Id), sel = n.Id == _selected;
                float alpha = dim ? 0.2f : 1;
                var r = new Rect(n.X, n.Y, n.W, n.H);
                p.fillColor = Fade(n.Herring || lost ? BoxHerring : Box, alpha);
                p.BeginPath();
                p.MoveTo(r.min);
                p.LineTo(new Vector2(r.xMax, r.yMin));
                p.LineTo(r.max);
                p.LineTo(new Vector2(r.xMin, r.yMax));
                p.ClosePath();
                p.Fill();
                p.strokeColor = Fade(sel ? Ring : Muted, alpha);
                p.lineWidth = sel ? 2.2f : 1;
                Outline(p, r, lost ? 3 : n.Orphan ? 2 : 0);
            }
        }

        private static Color Fade(Color c, float a) => new(c.r, c.g, c.b, c.a * a);

        /// <summary>A box's border, solid or dashed (dash length <paramref name="dash"/>, 0: solid).</summary>
        private static void Outline(Painter2D p, Rect r, float dash)
        {
            Polyline(p, new[] { r.min, new Vector2(r.xMax, r.yMin), r.max, new Vector2(r.xMin, r.yMax), r.min }, dash, 3);
        }

        /// <summary>The same S-curve as the HTML export's, solid or dashed.</summary>
        private static void Curve(Painter2D p, Vector2 a, Vector2 b, float dash, float gap)
        {
            float mx = (a.x + b.x) / 2;
            var c1 = new Vector2(mx, a.y);
            var c2 = new Vector2(mx, b.y);
            var points = new Vector2[25];
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / (points.Length - 1f), u = 1 - t;
                points[i] = u * u * u * a + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t * t * t * b;
            }

            Polyline(p, points, dash, gap);
        }

        private static void Polyline(Painter2D p, Vector2[] points, float dash, float gap)
        {
            p.BeginPath();
            if (dash <= 0)
            {
                p.MoveTo(points[0]);
                for (int i = 1; i < points.Length; i++) p.LineTo(points[i]);
                p.Stroke();
                return;
            }

            float period = dash + gap, along = 0;
            for (int i = 1; i < points.Length; i++)
            {
                Vector2 from = points[i - 1], to = points[i];
                float length = Vector2.Distance(from, to), at = 0;
                while (at < length)
                {
                    float phase = along % period, step = Mathf.Min(length - at, phase < dash ? dash - phase : period - phase);
                    if (phase < dash)
                    {
                        p.MoveTo(Vector2.Lerp(from, to, at / length));
                        p.LineTo(Vector2.Lerp(from, to, (at + step) / length));
                    }

                    at += step;
                    along += step;
                }
            }

            p.Stroke();
        }

        /// <summary>Two buttons, one of them on: the mode switch.</summary>
        private sealed class ModeSwitch : VisualElement
        {
            private readonly Button _a, _b;
            private readonly System.Action<bool> _changed;

            public ModeSwitch(string a, string b, System.Action<bool> changed)
            {
                _changed = changed;
                style.flexDirection = FlexDirection.Row;
                _a = new Button(() => Pick(false)) { text = a };
                _b = new Button(() => Pick(true)) { text = b };
                Add(_a);
                Add(_b);
                Set(false);
            }

            private void Pick(bool second)
            {
                Set(second);
                _changed(second);
            }

            public void Set(bool second)
            {
                _a.style.unityFontStyleAndWeight = second ? FontStyle.Normal : FontStyle.Bold;
                _b.style.unityFontStyleAndWeight = second ? FontStyle.Bold : FontStyle.Normal;
                _a.style.backgroundColor = second ? StyleKeyword.Null : new StyleColor(new Color(0.25f, 0.5f, 1f, 0.5f));
                _b.style.backgroundColor = second ? new StyleColor(new Color(0.25f, 0.5f, 1f, 0.5f)) : StyleKeyword.Null;
            }
        }
    }
}
