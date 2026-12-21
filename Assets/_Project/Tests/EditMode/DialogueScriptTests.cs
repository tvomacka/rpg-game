using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Investigation;
using UnityEditor;
using Yarn.Unity;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The Yarn scripts (Assets/_Project/Dialogue) against the case data and the owner's rules for dialogue:
    /// every clue and fact they name exists, only the case bridge's functions are called, and no fact (a time, an amount,
    /// a label) or any digit is typed into a line by hand (decision: facts-live-once).
    /// </summary>
    public class DialogueScriptTests
    {
        private const string DialogueFolder = "Assets/_Project/Dialogue";
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string ProjectPath = "Assets/_Project/Dialogue/FirstCase.yarnproject";

        private static readonly Regex ClueCall = new(@"(?:<<\s*add_clue|\b(?:has_clue|has_finding|finding)\s*\()\s*""([^""]*)""");
        private static readonly Regex FactCall = new(@"\bfact(?:_time)?\s*\(\s*""([^""]*)""");
        private static readonly Regex AnyCall = new(@"\b(?!(?:and|or|not|if|elseif)\b)([a-z_]+)\s*\(");

        private CaseDefinition _case;
        private List<(string File, int Line, string Text)> _lines;

        [SetUp]
        public void SetUp()
        {
            _case = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            Assert.That(_case, Is.Not.Null);
            _lines = new List<(string, int, string)>();
            foreach (string path in Directory.GetFiles(DialogueFolder, "*.yarn"))
            {
                string[] all = File.ReadAllLines(path);
                for (int i = 0; i < all.Length; i++) _lines.Add((Path.GetFileName(path), i + 1, all[i]));
            }

            Assert.That(_lines.Select(l => l.File).Distinct(), Is.EquivalentTo(new[] { "Mira.yarn", "Hollen.yarn" }));
        }

        [Test]
        public void TheYarnProject_Compiles_WithANodeForEachPerson()
        {
            var project = AssetDatabase.LoadAssetAtPath<YarnProject>(ProjectPath);
            Assert.That(project, Is.Not.Null, $"No Yarn project at {ProjectPath}");
            Assert.That(project.Program, Is.Not.Null, "The Yarn project has no program: the scripts don't compile");
            Assert.That(project.NodeNames, Does.Contain("Mira").And.Contain("Hollen"));

            foreach (string npc in new[] { "NPC_Mira", "NPC_Hollen" })
            {
                var d = AssetDatabase.LoadAssetAtPath<RpgGame.Interaction.InteractableDefinition>($"Assets/_Project/Data/Interactables/{npc}.asset");
                Assert.That(project.NodeNames, Does.Contain(d.DialogueNode), $"{npc} starts a node that doesn't exist");
            }
        }

        /// <summary>Yarn types the bridge from CaseBridge.ysls.json; it must declare exactly what the bridge registers.</summary>
        [Test]
        public void TheDefinitionsFile_DeclaresExactlyTheBridge()
        {
            string json = File.ReadAllText(Path.Combine(DialogueFolder, "CaseBridge.ysls.json"));
            var declared = Regex.Matches(json, @"""yarnName""\s*:\s*""([^""]+)""").Select(m => m.Groups[1].Value).ToList();
            Assert.That(declared, Is.EquivalentTo(DialogueBridge.FunctionNames.Append(DialogueBridge.AddClueCommand)));
        }

        [Test]
        public void EveryClueTheScriptsName_IsInTheCase()
        {
            int count = 0;
            foreach ((string file, int line, string text) in Code())
            foreach (Match m in ClueCall.Matches(text))
            {
                count++;
                Assert.That(_case.FindClue(m.Groups[1].Value), Is.Not.Null, $"{file}:{line} names clue '{m.Groups[1].Value}', which isn't in the case");
            }

            Assert.That(count, Is.GreaterThan(10), "Found suspiciously few clue references; is the regex still right?");
        }

        [Test]
        public void EveryDialogueClue_IsAddedSomewhere()
        {
            var added = new HashSet<string>(Code().SelectMany(l => Regex.Matches(l.Text, @"<<\s*add_clue\s+""([^""]*)""").Select(m => m.Groups[1].Value)));
            Assert.That(added, Is.EquivalentTo(new[]
            {
                "mira_lost_time", "mira_heart_drops", "hollen_alibi", "chalk_dust_boots", "hollen_tailors_chalk",
                "hollen_heart", "contradiction_heart", "contradiction_chalk", // #24: presenting
                "mira_rug_beaten", "hollen_flush", "mira_aftertrace", // #30: Mira on the rug, the new [Skill] options
                "mira_found_him", // #69: how she found him
            }));
        }

        [Test]
        public void EveryFactTheScriptsName_Resolves_AndOnlyBridgeFunctionsAreCalled()
        {
            var bridge = new DialogueBridge(new CaseState(_case), new PlayerSkills());
            var known = new HashSet<string>(DialogueBridge.FunctionNames) { "visited", "visited_count" };
            foreach ((string file, int line, string text) in Code())
            {
                foreach (Match m in FactCall.Matches(text))
                {
                    string key = m.Groups[1].Value;
                    System.Func<string, string> resolve = m.Value.StartsWith("fact_time") ? bridge.FactTime : bridge.Fact;
                    Assert.DoesNotThrow(() => resolve(key), $"{file}:{line} names fact '{key}', which the case doesn't have");
                }

                // Calls only happen in <<…>> and {…}; the spoken text around them may well have "word (".
                foreach (Match code in Regex.Matches(StripStrings(text), @"<<.*?>>|\{[^}]*\}"))
                foreach (Match m in AnyCall.Matches(code.Value))
                    Assert.That(known, Does.Contain(m.Groups[1].Value), $"{file}:{line} calls '{m.Groups[1].Value}', which the bridge doesn't register");
            }
        }

        /// <summary>
        /// Owner rule: facts (times, amounts, labels, trace ages) come from the case data and are never typed again.
        /// No case value may appear as literal text in a line or an option, and no digits at all: numbers in
        /// dialogue come from the case.
        /// </summary>
        [Test]
        public void NoLineTypesAFact_ThatTheCaseDataHolds()
        {
            var values = ClueFacts.AllValues(_case).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().ToList();
            Assert.That(values, Does.Contain(ClueFacts.Resolve("{time:last_bell}", _case)).And.Contain(ClueFacts.Resolve("{label}", _case, new[] { _case.FindClue("heart_tonic") })),
                "The check needs the case's values");

            int checkedLines = 0;
            foreach ((string file, int line, string text) in Spoken())
            {
                checkedLines++;
                string literal = Regex.Replace(text, @"\{[^}]*\}", " "); // inline expressions are the case's values
                Assert.That(Regex.IsMatch(literal, @"\d"), Is.False, $"{file}:{line} types a number: \"{text.Trim()}\"");
                foreach (string v in values)
                    Assert.That(Regex.IsMatch(literal, @"(?<![A-Za-z])" + Regex.Escape(v) + @"(?![A-Za-z])", RegexOptions.IgnoreCase), Is.False,
                        $"{file}:{line} types the case value \"{v}\" by hand: \"{text.Trim()}\"");
            }

            Assert.That(checkedLines, Is.GreaterThan(40));
        }

        /// <summary>
        /// A colon in a spoken line marks a speaker in Yarn ("Mira: …"). Narration and the finding line must not have
        /// one, or part of the text would turn into a speaker's name. The finding text comes from the case, so check it too.
        /// </summary>
        [Test]
        public void NarrationAndFindings_HaveNoColon()
        {
            foreach ((string file, int line, string text) in Spoken())
            {
                string t = text.Trim();
                if (t.StartsWith("->")) t = t.Substring(2).Trim();
                Match speaker = Regex.Match(t, @"^(Mira|Hollen):\s");
                string rest = speaker.Success ? t.Substring(speaker.Length) : t;
                Assert.That(Regex.Replace(rest, @"\{[^}]*\}", "").Contains(":"), Is.False, $"{file}:{line} has a colon that isn't a speaker's: \"{t}\"");
            }

            Assert.That(ClueText.Finding(_case.FindClue("mira_lost_time"), _case), Does.Not.Contain(":"));
        }

        // ---------- helpers ----------

        /// <summary>Script lines that aren't comments or node headers.</summary>
        private IEnumerable<(string File, int Line, string Text)> Code() =>
            _lines.Where(l =>
            {
                string t = l.Text.Trim();
                return t.Length > 0 && !t.StartsWith("//") && t != "---" && t != "===" && !t.StartsWith("title:");
            });

        /// <summary>What the player reads: lines and options, without their conditions and tags (#last, #line:id).</summary>
        private IEnumerable<(string File, int Line, string Text)> Spoken() =>
            Code().Where(l => !l.Text.Trim().StartsWith("<<"))
                  .Select(l => (l.File, l.Line, Regex.Replace(Regex.Replace(l.Text, @"<<.*?>>", ""), @"\s#\S+", "")));

        private static string StripStrings(string s) => Regex.Replace(s, @"""[^""]*""", "\"\"");
    }
}
