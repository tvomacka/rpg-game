using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;

namespace CaseEditor
{
    /// <summary>The case report as one self-contained HTML page, for someone without Unity (#66), with the case graph (#70).</summary>
    public static class CaseReportHtml
    {
        public static string Write(CaseModel c, List<CaseFinding> findings)
        {
            List<ReportSection> sections = CaseReport.Build(c, findings);
            int errors = findings.Count(f => f.Severity == Severity.Error), warnings = findings.Count - errors;
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\">");
            sb.AppendLine($"<title>Case report: {E(c.Title)}</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("body{font-family:system-ui,sans-serif;margin:2em;max-width:110em;color:#222}");
            sb.AppendLine("table{border-collapse:collapse;width:100%;margin-bottom:2em}");
            sb.AppendLine("th,td{border:1px solid #ccc;padding:.35em .5em;vertical-align:top;text-align:left;white-space:pre-line}");
            sb.AppendLine("th{background:#eee}.intro{white-space:pre-line;color:#555}");
            sb.AppendLine("tr.Error td:first-child{color:#b00020;font-weight:bold}tr.Warning td:first-child{color:#8a5a00;font-weight:bold}");
            sb.AppendLine(CaseGraphHtml.Style);
            sb.AppendLine("</style></head><body>");
            sb.AppendLine($"<h1>{E(c.Title)} <small>({E(c.Id)})</small></h1>");
            sb.AppendLine($"<p>{c.Clues.Count} clues, {c.Facts.Count} facts, {c.Endings.Count} endings. Checks: {errors} error(s), {warnings} warning(s).</p>");
            sb.AppendLine("<nav><ul>");
            foreach (ReportSection s in sections)
            {
                sb.AppendLine($"<li><a href=\"#{Anchor(s.Title)}\">{E(s.Title)}</a></li>");
                if (s.Title == CaseReport.Checks) sb.AppendLine($"<li><a href=\"#{CaseGraphHtml.Anchor}\">{E(CaseGraph.Title)}</a></li>");
            }

            sb.AppendLine("</ul></nav>");

            foreach (ReportSection s in sections)
            {
                sb.AppendLine($"<h2 id=\"{Anchor(s.Title)}\">{E(s.Title)}</h2>");
                sb.AppendLine($"<p class=\"intro\">{E(s.Intro)}</p>");
                sb.AppendLine("<table><tr>" + string.Concat(s.Columns.Select(h => $"<th>{E(h)}</th>")) + "</tr>");
                foreach (string[] row in s.Rows)
                {
                    string cls = s.Title == CaseReport.Checks ? $" class=\"{E(row[0])}\"" : "";
                    sb.AppendLine($"<tr{cls}>" + string.Concat(row.Select(cell => $"<td>{E(cell)}</td>")) + "</tr>");
                }

                sb.AppendLine("</table>");
                if (s.Title != CaseReport.Checks) continue;
                sb.AppendLine($"<h2 id=\"{CaseGraphHtml.Anchor}\">{E(CaseGraph.Title)}</h2>");
                CaseGraphHtml.Write(sb, CaseGraph.Build(c, findings));
            }

            sb.AppendLine("</body></html>");
            return sb.ToString();
        }

        private static string E(string s) => WebUtility.HtmlEncode(s ?? string.Empty);

        private static string Anchor(string title) => new string(title.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray());
    }
}
