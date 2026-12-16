using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace CaseEditor
{
    /// <summary>
    /// The case graph in the HTML export (#70): inline SVG drawn here from <see cref="CaseGraph"/>'s layout, and a small
    /// script for highlight, what if missed and the skill filter. It works offline.
    /// </summary>
    /// <remarks>
    /// The page can't call C#, so it re-runs reachability itself: over <see cref="CaseGraph.Conditions"/>, which
    /// <see cref="CaseReachability.Compile"/> wrote, with the same loop as <see cref="CaseReachability"/>. As a guard,
    /// the clues C# finds with every skill, and with each skill off, are written too; the page compares its own answer on
    /// load and shows a warning line if they differ.
    /// </remarks>
    public static class CaseGraphHtml
    {
        public const string Anchor = "graph";

        public const string Style =
            ".gbar{display:flex;flex-wrap:wrap;gap:8px 16px;align-items:center;margin:0 0 10px}.gbar label{display:flex;gap:5px;align-items:center;cursor:pointer}" +
            ".seg{display:inline-flex;border:1px solid #ccc;border-radius:6px;overflow:hidden}.seg button,button.reset{border:0;background:transparent;padding:4px 10px;font:inherit;cursor:pointer}" +
            ".seg button.on{background:#222;color:#fff}button.reset{border:1px solid #ccc;border-radius:6px}.hint{color:#737373}#guard{color:#b00020;font-weight:bold}" +
            "svg.graph{width:100%;height:auto;display:block;font-size:11.5px}.colh{font-size:11px;letter-spacing:.06em;text-transform:uppercase;fill:#737373}" +
            ".node rect{fill:#fff;stroke:#bbb}.node text{fill:#222;pointer-events:none}.node{cursor:pointer}.node.dim{opacity:.18}" +
            ".node.lost rect{fill:#f5f5f5;stroke-dasharray:3 3}.node.lost text{fill:#a3a3a3;text-decoration:line-through}" +
            ".node.sel rect{stroke:#2563eb;stroke-width:2.2}.node.orphan rect{stroke-dasharray:2 3}.node.herring rect{fill:#f5f5f5}" +
            ".badge{font-size:10.5px;font-weight:600}.node text.ok{fill:#16a34a}.node text.warn{fill:#d97706}.node text.err{fill:#dc2626}" +
            ".edge{fill:none;stroke:#8a8a8a;stroke-width:1.2;opacity:.75}.edge.skill{stroke-dasharray:5 3}.edge.herring{stroke-dasharray:2 3;opacity:.35}" +
            ".edge.hl{stroke:#2563eb;opacity:1;stroke-width:1.8}.edge.dim{opacity:.06}.edge.lost{opacity:.08}.lock{font-size:9.5px;font-weight:700;fill:#737373}" +
            ".gpanel{margin-top:10px;border:1px solid #ccc;border-radius:6px;padding:10px 14px;min-height:44px;white-space:pre-line}.gpanel h4{margin:0 0 4px}" +
            ".finding{display:block;margin:2px 0}.icon-Warning{color:#d97706}.icon-Error{color:#dc2626}.node text.icon{font-size:11px}.node text.icon-Warning{fill:#d97706}.node text.icon-Error{fill:#dc2626}" +
            ".glegend{display:flex;flex-wrap:wrap;gap:4px 18px;margin-top:8px;color:#737373;font-size:12px}";

        public static void Write(StringBuilder sb, CaseGraph g)
        {
            sb.AppendLine("<div class=\"gbar\"><span class=\"seg\" id=\"gmode\"><button data-m=\"hl\" class=\"on\">Highlight</button><button data-m=\"miss\">What if missed</button></span>");
            for (int i = 0; i < g.Skills.Count; i++)
                sb.AppendLine($"<label><input type=\"checkbox\" class=\"gskill\" data-i=\"{i}\" checked> {E(g.Skills[i])}</label>");
            sb.AppendLine("<button class=\"reset\" id=\"greset\">Reset</button><span class=\"hint\" id=\"ghint\"></span></div>");
            sb.AppendLine("<p id=\"guard\" hidden></p>");
            sb.AppendLine($"<svg class=\"graph\" id=\"g\" viewBox=\"0 0 {F(g.Width)} {F(g.Height)}\" role=\"img\" aria-label=\"Case graph\">");
            for (int i = 0; i < CaseGraph.ColumnTitles.Length; i++)
                sb.AppendLine($"<text class=\"colh\" x=\"{F(CaseGraph.ColumnX[i])}\" y=\"16\">{E(CaseGraph.ColumnTitles[i])}</text>");

            sb.AppendLine("<g>");
            for (int i = 0; i < g.Edges.Count; i++)
            {
                GraphEdge e = g.Edges[i];
                GraphNode a = g.Find(e.From), b = g.Find(e.To);
                float x1 = a.X + a.W, y1 = a.Y + a.H / 2, x2 = b.X, y2 = b.Y + b.H / 2, mx = (x1 + x2) / 2;
                string cls = "edge" + (e.Skills.Count > 0 ? " skill" : "") + (e.Herring ? " herring" : "");
                sb.AppendLine($"<path id=\"ge{i}\" class=\"{cls}\" d=\"M{F(x1)},{F(y1)} C{F(mx)},{F(y1)} {F(mx)},{F(y2)} {F(x2)},{F(y2)}\"/>");
                if (e.Skills.Count > 0)
                    sb.AppendLine($"<text class=\"lock\" text-anchor=\"end\" x=\"{F(x2 - 3)}\" y=\"{F(y2 - 3)}\">{E(string.Join("+", e.Skills.Select(CaseGraph.Mark)))}</text>");
            }

            sb.AppendLine("</g><g>");
            for (int i = 0; i < g.Nodes.Count; i++)
            {
                GraphNode n = g.Nodes[i];
                string cls = "node" + (n.Orphan ? " orphan" : "") + (n.Herring ? " herring" : "");
                sb.AppendLine($"<g id=\"gn{i}\" class=\"{cls}\" transform=\"translate({F(n.X)},{F(n.Y)})\"><title>{E(n.Detail)}</title>" +
                              $"<rect width=\"{F(n.W)}\" height=\"{F(n.H)}\" rx=\"5\"/><text x=\"7\" y=\"14.5\">{E(n.Label)}</text>" +
                              (n.Worst is { } worst ? $"<text class=\"icon icon-{worst}\" x=\"{F(n.W - CaseGraph.BadgeWidth(n.Column) - CaseGraph.IconWidth + 2)}\" y=\"14.5\">{Icon(worst)}</text>" : "") +
                              (n.Column >= GraphColumn.Conclusion ? $"<text class=\"badge\" text-anchor=\"end\" x=\"{F(n.W - 6)}\" y=\"14.5\"></text>" : "") + "</g>");
            }

            sb.AppendLine("</g></svg>");
            sb.AppendLine("<div class=\"glegend\"><span>- - - needs a skill (" +
                          E(string.Join(", ", g.Skills.Select(s => $"{CaseGraph.Mark(s)} = {s}"))) +
                          ")</span><span>· · · points to a wrong answer or ending</span><span>◆ side by side (needs both)</span>" +
                          "<span><b style=\"color:#16a34a\">✓3+</b> <b style=\"color:#d97706\">⚠ 1–2</b> <b style=\"color:#dc2626\">✕ 0</b> clues the player can still find</span>" +
                          "<span>dashed box: points to no answer</span><span><b class=\"icon-Warning\">⚠</b> / <b class=\"icon-Error\">⛔</b> on a node: check results, listed when you click it</span></div>");
            sb.AppendLine("<div class=\"gpanel\" id=\"gpanel\"></div>");
            sb.AppendLine("<script>");
            sb.AppendLine("const G=" + Data(g) + ";");
            sb.AppendLine(Script);
            sb.AppendLine("</script>");
        }

        private static string Data(CaseGraph g)
        {
            var j = new StringBuilder("{");
            j.Append("\"skills\":").Append(Arr(g.Skills));
            j.Append(",\"nodes\":[").Append(string.Join(",", g.Nodes.Select(n =>
                $"{{\"id\":{S(n.Id)},\"col\":{(int)n.Column},\"label\":{S(n.Label)},\"detail\":{S(n.Detail)},\"herring\":{B(n.Herring)},\"outcome\":{S(n.Outcome)}," +
                $"\"sup\":{Arr(n.SupportedBy)},\"findings\":[{string.Join(",", n.Findings.Select(f => $"{{\"sev\":{S(f.Severity.ToString())},\"icon\":{S(Icon(f.Severity))},\"msg\":{S(f.Message)}}}"))}],\"ways\":[{string.Join(",", n.Ways.Select(w => "[" + string.Join(",", w.Select(Arr)) + "]"))}]}}"))).Append(']');
            j.Append(",\"edges\":[").Append(string.Join(",", g.Edges.Select(e => $"{{\"a\":{S(e.From)},\"b\":{S(e.To)},\"sk\":{Arr(e.Skills)}}}"))).Append(']');
            j.Append(",\"conditions\":[").Append(string.Join(",", g.Conditions.Select(c =>
                $"{{\"clue\":{S(c.Clue)},\"ways\":[{string.Join(",", c.Ways.Select(w => $"{{\"p\":{S(w.Place)},\"s\":{Arr(w.Skills)},\"g\":[{string.Join(",", w.AnyOf.Select(Arr))}]}}"))}]}}"))).Append(']');
            // The guard: what C# finds with every skill, and with each one off.
            var sets = new List<List<string>> { g.Skills.ToList() };
            sets.AddRange(g.Skills.Select(off => g.Skills.Where(s => s != off).ToList()));
            j.Append(",\"expected\":[").Append(string.Join(",", sets.Select(set =>
                $"{{\"skills\":{Arr(set)},\"found\":{Arr(CaseReachability.Findable(g.Conditions, set).OrderBy(x => x))}}}"))).Append("]}");
            return j.ToString();
        }

        /// <summary>
        /// The page's script. <c>reach</c> is <see cref="CaseReachability.Findable(List{ClueConditions},ICollection{string},ICollection{string},ICollection{string})"/>'s
        /// loop over the compiled conditions; it decides nothing of its own. Keep the two the same: the guard checks it.
        /// </summary>
        private const string Script = @"(()=>{
const $=id=>document.getElementById(id),nodes=G.nodes,byId={};nodes.forEach((n,i)=>{n.el=$('gn'+i);n.badge=n.el.querySelector('.badge');byId[n.id]=n});
G.edges.forEach((e,i)=>e.el=$('ge'+i));
const boxes=[...document.querySelectorAll('.gskill')];
let mode='hl',sel=null;const missed=new Set();
function reach(skills,missedPlaces,missedClues){const f=new Set();let ch=true;
  while(ch){ch=false;for(const c of G.conditions){if(f.has(c.clue)||missedClues.has(c.clue))continue;
    if(c.ways.some(w=>!missedPlaces.has(w.p)&&w.s.every(s=>skills.has(s))&&w.g.every(g=>g.some(x=>f.has(x))))){f.add(c.clue);ch=true}}}
  return f}
const bad=G.expected.filter(x=>{const f=reach(new Set(x.skills),new Set(),new Set());return f.size!==x.found.length||x.found.some(id=>!f.has(id))});
if(bad.length){$('guard').hidden=false;$('guard').textContent='Warning: this page finds different clues than the case report does (skills: '+bad.map(x=>x.skills.join(', ')||'none').join('; ')+'). Its graph may be wrong; please report it.'}
function walk(start){const s=new Set([start]);for(const fwd of [true,false]){const q=[start];while(q.length){const at=q.pop();
  G.edges.forEach(e=>{const nx=fwd?(e.a===at?e.b:null):(e.b===at?e.a:null);if(nx&&!s.has(nx)){s.add(nx);q.push(nx)}})}}return s}
function hint(){$('ghint').textContent=mode==='hl'?'Click a node to see what feeds it and what it feeds.':'Click places or clues to take them away, as if the player missed them.'}
document.querySelectorAll('#gmode button').forEach(b=>b.onclick=()=>{mode=b.dataset.m;document.querySelectorAll('#gmode button').forEach(x=>x.classList.toggle('on',x===b));sel=null;hint();update()});
boxes.forEach(b=>b.onchange=update);
$('greset').onclick=()=>{missed.clear();sel=null;boxes.forEach(b=>b.checked=true);update()};
nodes.forEach(n=>n.el.addEventListener('click',()=>{if(mode==='miss'&&n.col<=2){missed.has(n.id)?missed.delete(n.id):missed.add(n.id);sel=n}else sel=sel===n?null:n;update()}));
function update(){const skills=new Set(G.skills.filter((_,i)=>boxes[i].checked));
  const f=reach(skills,new Set([...missed].filter(m=>m[0]==='p').map(m=>m.slice(2))),new Set([...missed].filter(m=>m[0]!=='p').map(m=>m.slice(2))));
  const lost=n=>n.col===0?missed.has(n.id):n.col<=2?!f.has(n.id.slice(2)):false;
  const left={};nodes.filter(n=>n.col===3).forEach(n=>left[n.id]=n.sup.filter(c=>f.has(c)).length);
  const ok=n=>n.ways.some(w=>w.every(g=>g.some(k=>left[k]>0)));
  const hl=sel&&mode==='hl'?walk(sel.id):null;
  nodes.forEach(n=>{n.el.classList.toggle('lost',lost(n));n.el.classList.toggle('sel',sel===n);n.el.classList.toggle('dim',!!hl&&!hl.has(n.id));
    if(n.col===3){const c=left[n.id];n.badge.textContent=(c>=3?'✓':c>0?'⚠':'✕')+c;n.badge.setAttribute('class','badge '+(n.herring?'':c>=3?'ok':c>0?'warn':'err'))}
    if(n.col===4){const r=ok(n);n.badge.textContent=n.herring?n.outcome:r?'reachable':'blocked';n.badge.setAttribute('class','badge '+(n.herring?'':r?'ok':'err'))}});
  G.edges.forEach(e=>{const l=lost(byId[e.a])||lost(byId[e.b])||!e.sk.every(s=>skills.has(s));const on=!!hl&&hl.has(e.a)&&hl.has(e.b);
    e.el.classList.toggle('lost',l);e.el.classList.toggle('hl',on&&!l);e.el.classList.toggle('dim',!!hl&&!on)});
  const right=nodes.filter(n=>n.col===4&&!n.herring),p=$('gpanel');p.textContent='';
  if(sel){const h=document.createElement('h4');h.textContent=sel.label;p.appendChild(h);p.appendChild(document.createTextNode(sel.detail+'\n'));
    if(sel.col===3)p.appendChild(document.createTextNode(sel.sup.length+' clue(s) point here; the player can still find '+left[sel.id]+'.\n'));
    sel.findings.forEach(f=>{const d=document.createElement('span');d.className='finding';const i=document.createElement('b');i.className='icon-'+f.sev;i.textContent=f.icon+' ';d.appendChild(i);d.appendChild(document.createTextNode(f.msg));p.appendChild(d)});}
  const s=document.createElement('span');s.className='hint';
  const off=G.skills.filter(k=>!skills.has(k));
  s.textContent=(missed.size?'Missed: '+[...missed].map(m=>byId[m].label).join(', ')+'. ':'')+(off.length?'Skills off: '+off.join(', ')+'. ':'')+
    'Right ending: '+(right.length&&right.every(ok)?'reachable':'blocked')+'.';p.appendChild(s)}
hint();update()})();";

        /// <summary>The icon a check result starts with: a warning sign or a stop sign.</summary>
        public static string Icon(Severity s) => s == Severity.Error ? "⛔" : "⚠";

        private static string E(string s) => WebUtility.HtmlEncode(s ?? string.Empty);
        private static string F(float f) => f.ToString("0.#", CultureInfo.InvariantCulture);
        private static string B(bool b) => b ? "true" : "false";
        private static string Arr(IEnumerable<string> items) => "[" + string.Join(",", items.Select(S)) + "]";

        /// <summary>A JSON string, safe inside a script element.</summary>
        private static string S(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char ch in s ?? string.Empty)
                sb.Append(ch switch
                {
                    '"' => "\\\"", '\\' => "\\\\", '\n' => "\\n", '\r' => "\\r", '\t' => "\\t", '<' => "\\u003c", '>' => "\\u003e", '&' => "\\u0026",
                    _ when ch < ' ' => $"\\u{(int)ch:x4}",
                    _ => ch.ToString(),
                });
            return sb.Append('"').ToString();
        }
    }
}
