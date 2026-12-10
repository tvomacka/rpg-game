using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgGame.Investigation;
using UnityEditor;
using UnityEngine;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The cheap automatic checks of Docs/CodingRules.md (#44): C6 lists the files over 400 lines (a report that never
    /// fails), S2 checks that a folder is a namespace, and C3 checks that runtime code names no clue, topic or person of
    /// the case. Each exception is listed here with its reason, so a new one is a visible change.
    /// </summary>
    public class CodingRuleChecksTests
    {
        private const string ProjectFolder = "Assets/_Project";
        private const string ScriptsFolder = ProjectFolder + "/Scripts";
        private const string CasePath = ProjectFolder + "/Data/Case/FirstCase.asset";
        private const int SoftLineLimit = 400;

        /// <summary>S2: folders whose namespace isn't <c>RpgGame.&lt;Folder&gt;</c>, and why.</summary>
        private static readonly Dictionary<string, string> FolderNamespaces = new()
        {
            // RpgGame.Camera would hide UnityEngine.Camera in every file under RpgGame.
            ["Camera"] = "RpgGame.CameraControl",
        };

        /// <summary>S2: single files whose namespace isn't their folder's, and why.</summary>
        private static readonly Dictionary<string, string> FileNamespaces = new()
        {
            // Screen-wide style; moves to the Screens folder with the layers (S1).
            ["Interaction/UiStyle.cs"] = "RpgGame",
        };

        /// <summary>C3: runtime files allowed to name case content, and why.</summary>
        private static readonly HashSet<string> ContentAllowList = new()
        {
            // The intro's case premise; it moves into data with the translation (#43).
            "Playtest/IntroText.cs",
        };

        [Test]
        public void C6_FilesOverTheSoftLimit_AreReported_AndNeverFail()
        {
            var over = Directory.GetFiles(ProjectFolder, "*.cs", SearchOption.AllDirectories)
                .Select(f => (Path: Relative(f, ProjectFolder), Lines: File.ReadAllLines(f).Length))
                .Where(f => f.Lines > SoftLineLimit)
                .OrderByDescending(f => f.Lines)
                .ToList();

            var report = new StringBuilder($"C6: {over.Count} .cs files over {SoftLineLimit} lines (a soft limit; split a far-over file the next time it's changed):");
            foreach ((string path, int lines) in over) report.Append($"\n  {lines,5}  {path}");
            TestContext.WriteLine(report.ToString());
            Debug.Log(report.ToString());
        }

        [Test]
        public void S2_EachScriptsFolder_IsItsNamespace()
        {
            var wrong = new List<string>();
            foreach (string file in Directory.GetFiles(ScriptsFolder, "*.cs", SearchOption.AllDirectories))
            {
                string relative = Relative(file, ScriptsFolder);
                string folder = relative.Contains('/') ? relative.Substring(0, relative.IndexOf('/')) : "";
                string expected = FileNamespaces.TryGetValue(relative, out string fileNs) ? fileNs
                    : FolderNamespaces.TryGetValue(folder, out string folderNs) ? folderNs
                    : folder.Length == 0 ? "RpgGame" : "RpgGame." + folder.Replace('/', '.');

                string[] found = Regex.Matches(File.ReadAllText(file), @"^\s*namespace\s+([\w.]+)", RegexOptions.Multiline)
                    .Select(m => m.Groups[1].Value).ToArray();
                if (found.Length == 0) wrong.Add($"{relative}: no namespace (expected {expected})");
                foreach (string ns in found)
                    if (ns != expected) wrong.Add($"{relative}: {ns} (expected {expected})");
            }

            Assert.That(wrong, Is.Empty, "S2: Scripts/<Area> is RpgGame.<Area>; exceptions are listed in this test.\n" + string.Join("\n", wrong));
        }

        [Test]
        public void C3_RuntimeCode_NamesNoClueTopicOrPersonOfTheCase()
        {
            var caseDef = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            Assert.That(caseDef, Is.Not.Null, CasePath);

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var people = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ClueDefinition clue in caseDef.Clues.Where(c => c != null))
            {
                AddIfAny(ids, clue.Id);
                AddIfAny(people, clue.Speaker);
            }
            foreach (JournalTopic topic in caseDef.Topics.Where(t => t != null)) AddIfAny(ids, topic.Id);
            foreach (var suspect in caseDef.Suspects.Where(s => s != null))
            {
                AddIfAny(ids, suspect.Id);
                AddIfAny(people, suspect.Name);
            }
            Assert.That(ids, Is.Not.Empty, "the case has ids to look for");
            Assert.That(people, Is.Not.Empty, "the case has people to look for");

            var personWord = new Regex(@"\b(" + string.Join("|", people.Select(Regex.Escape)) + @")\b", RegexOptions.IgnoreCase);
            var found = new List<string>();
            foreach (string file in Directory.GetFiles(ScriptsFolder, "*.cs", SearchOption.AllDirectories))
            {
                string relative = Relative(file, ScriptsFolder);
                if (ContentAllowList.Contains(relative)) continue;
                foreach (string literal in StringLiterals(File.ReadAllText(file)))
                {
                    if (ids.Contains(literal)) found.Add($"{relative}: \"{literal}\" is an id of the case");
                    else if (personWord.Match(literal) is { Success: true } m) found.Add($"{relative}: \"{literal}\" names {m.Value}");
                }
            }

            Assert.That(found, Is.Empty, "C3: content is data; runtime code knows no particular case, person or place.\n" + string.Join("\n", found));
        }

        /// <summary>The C3 check sees string literals only, never comments or tooltips.</summary>
        [Test]
        public void StringLiterals_SkipsCommentsAndTooltips_AndReadsEscapesAndVerbatimStrings()
        {
            const string code = "// \"in a comment\"\n/* \"also\" */ var a = \"one \\\"two\\\"\"; var b = @\"c:\\x \"\"y\"\"\"; var c = '\"'; var d = $\"{x}e\";" +
                                "\n[Tooltip(\"help (\\\"x\\\")\" +\n \"more\")] [SerializeField] string f = \"after\";";
            Assert.That(StringLiterals(code), Is.EqualTo(new[] { "one \"two\"", "c:\\x \"y\"", "{x}e", "after" }));
        }

        private static void AddIfAny(HashSet<string> set, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) set.Add(value.Trim());
        }

        private static string Relative(string path, string root) =>
            path.Replace('\\', '/').Substring(root.Length).TrimStart('/');

        /// <summary>
        /// The contents of every string literal in C# source. Comments, char literals and <c>[Tooltip(...)]</c> arguments are
        /// skipped: a tooltip is inspector help for developers (exempt like other developer text, C4), and may name an
        /// example.
        /// </summary>
        internal static List<string> StringLiterals(string code)
        {
            const string tooltip = "[Tooltip(";
            var literals = new List<string>();
            int tooltipDepth = 0;
            int i = 0;
            while (i < code.Length)
            {
                char c = code[i];
                if (string.CompareOrdinal(code, i, tooltip, 0, tooltip.Length) == 0)
                {
                    tooltipDepth = 1;
                    i += tooltip.Length;
                }
                else if (tooltipDepth > 0 && (c == '(' || c == ')'))
                {
                    tooltipDepth += c == '(' ? 1 : -1;
                    i++;
                }
                else if (c == '/' && i + 1 < code.Length && code[i + 1] == '/')
                {
                    while (i < code.Length && code[i] != '\n') i++;
                }
                else if (c == '/' && i + 1 < code.Length && code[i + 1] == '*')
                {
                    int end = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = end < 0 ? code.Length : end + 2;
                }
                else if (c == '\'')
                {
                    i++;
                    while (i < code.Length && code[i] != '\'') i += code[i] == '\\' ? 2 : 1;
                    i++;
                }
                else if (c == '"')
                {
                    bool verbatim = i > 0 && (code[i - 1] == '@' || (i > 1 && code[i - 1] == '$' && code[i - 2] == '@'));
                    var text = new StringBuilder();
                    i++;
                    while (i < code.Length)
                    {
                        if (verbatim && code[i] == '"' && i + 1 < code.Length && code[i + 1] == '"') { text.Append('"'); i += 2; }
                        else if (code[i] == '"') { i++; break; }
                        else if (!verbatim && code[i] == '\\' && i + 1 < code.Length) { text.Append(code[i + 1] == 'n' ? '\n' : code[i + 1]); i += 2; }
                        else text.Append(code[i++]);
                    }
                    if (tooltipDepth == 0) literals.Add(text.ToString());
                }
                else i++;
            }
            return literals;
        }
    }
}
