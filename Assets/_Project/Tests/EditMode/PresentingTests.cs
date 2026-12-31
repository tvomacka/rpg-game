using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEditor;
using UnityEngine;
using Yarn.Unity;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// Presenting journal entries to people (#24), checked without a scene: the authored reactions in the Yarn scripts
    /// against the case, the fallbacks, the side-by-side (contradiction) entries, and the small rules in plain C#.
    /// </summary>
    public class PresentingTests
    {
        private const string DialogueFolder = "Assets/_Project/Dialogue";
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string ProjectPath = "Assets/_Project/Dialogue/FirstCase.yarnproject";
        private static readonly string[] Npcs = { "NPC_Mira", "NPC_Hollen" };

        /// <summary>The pairs #24 asks for at least, as topics since #29: (person, any of these topics).</summary>
        private static readonly (string Person, string[] AnyOf)[] RequiredPairs =
        {
            ("Hollen", new[] { "aldric_heart" }),        // Mira: Hollen always asked after the heart
            ("Hollen", new[] { "dust_boots", "rug" }),   // the powder on his boots, or the circle
            ("Mira", new[] { "hairbrush" }),
            ("Hollen", new[] { "brazier_papers" }),      // the loan note
        };

        /// <summary>
        /// Reactions that depend on which lines the presented topic has (#29): (node, the line it checks, where it goes
        /// with that line, where it goes without).
        /// </summary>
        private static readonly (string Node, string Line, string With, string Without)[] LineDependent =
        {
            ("Hollen_Present_Heart", "mira_heart_drops", "Hollen_Present_MirasWord", "Hollen_Present_Drops"),
            ("Mira_Present_Heart", "hollen_heart", "Mira_Present_HollensWord", "Mira_Present_Drops"),
            // #30: "The rug" only looked at, or with the circle found under it
            ("Mira_Present_Rug", "chalk_circle", "Mira_Present_Circle", "Mira_Present_RugItself"),
            ("Hollen_Present_Rug", "chalk_circle", "Hollen_Present_Circle", "Hollen_Present_RugItself"),
        };

        /// <summary>Words that would turn an observation into a verdict. Side-by-side entries must never use them.</summary>
        private static readonly Regex Conclusion = new(
            @"\b(lie|lies|lied|lying|liar|false|falsely|untrue|truth|true|contradict\w*|inconsisten\w*|guilty|innocent|murder\w*|kill\w*|culprit|proves?|therefore|thus|hence|because|means?|meaning|so (he|she|it|they)|must have|clearly|obviously|but|however|yet|suspicious\w*)\b",
            RegexOptions.IgnoreCase);

        private CaseDefinition _case;
        private Dictionary<string, List<string>> _nodes; // node title -> its body lines

        [SetUp]
        public void SetUp()
        {
            _case = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            Assert.That(_case, Is.Not.Null);
            _nodes = new Dictionary<string, List<string>>();
            foreach (string path in Directory.GetFiles(DialogueFolder, "*.yarn"))
            {
                List<string> body = null;
                foreach (string raw in File.ReadAllLines(path))
                {
                    string t = raw.Trim();
                    if (t.StartsWith("title:")) _nodes[t.Substring(6).Trim()] = body = new List<string>();
                    else if (t == "===") body = null;
                    else if (body != null && t != "---" && t.Length > 0 && !t.StartsWith("//")) body.Add(t);
                }
            }
        }

        private static IEnumerable<string> People() =>
            Npcs.Select(n => AssetDatabase.LoadAssetAtPath<InteractableDefinition>($"Assets/_Project/Data/Interactables/{n}.asset").DialogueNode);

        /// <summary>The entries a person's *_Present node has a reaction for, and where each branch goes.</summary>
        private List<(string Entry, string Destination)> Pairs(string person)
        {
            Assert.That(_nodes.ContainsKey(person + "_Present"), Is.True, $"{person} has no {person}_Present node");
            var pairs = new List<(string, string)>();
            List<string> lines = _nodes[person + "_Present"];
            for (int i = 0; i < lines.Count; i++)
            {
                MatchCollection ids = Regex.Matches(lines[i], @"presented\(\)\s*==\s*""([^""]+)""");
                if (ids.Count == 0) continue;
                string jump = lines.Skip(i + 1).Select(l => Regex.Match(l, @"<<jump\s+(\w+)>>")).First(m => m.Success).Groups[1].Value;
                foreach (Match m in ids) pairs.Add((m.Groups[1].Value, jump));
            }

            return pairs;
        }

        [Test]
        public void EveryAuthoredPair_NamesAnEntryOfTheCase_AndAPersonWhoExists_AndLeadsToANode()
        {
            var project = AssetDatabase.LoadAssetAtPath<YarnProject>(ProjectPath);
            Assert.That(project.Program, Is.Not.Null, "The Yarn project doesn't compile");
            int count = 0;
            foreach (string person in People())
            {
                Assert.That(project.NodeNames, Does.Contain(person), $"No dialogue for {person}");
                foreach ((string entry, string destination) in Pairs(person))
                {
                    count++;
                    Assert.That(_case.FindTopic(entry), Is.Not.Null, $"{person} reacts to '{entry}', which isn't a journal topic of the case");
                    Assert.That(project.NodeNames, Does.Contain(destination), $"{person}'s reaction to '{entry}' jumps to a missing node");
                    Assert.That(destination, Does.StartWith(person + "_"), $"{person}'s reaction to '{entry}' is someone else's node");
                }
            }

            Assert.That(count, Is.GreaterThanOrEqualTo(8), "Suspiciously few authored pairs; is the parsing still right?");
        }

        /// <summary>
        /// #29: presenting "Aldric's heart" gets a different reaction depending on its lines. Hollen answers Mira's word
        /// once it is in the topic, otherwise the drops; Mira answers Hollen's word once it is there, otherwise the drops.
        /// #30: "The rug" likewise, by whether the circle is in it. The line checked must be a line of the topic presented.
        /// </summary>
        [Test]
        public void ReactionsToATopic_DependOnWhichLinesItHas()
        {
            foreach ((string node, string line, string with, string without) in LineDependent)
            {
                Assert.That(_nodes.ContainsKey(node), Is.True, $"No {node}");
                List<string> body = _nodes[node];
                Assert.That(body[0], Is.EqualTo($"<<if has_clue(\"{line}\")>>"), $"{node} must branch on the line '{line}'");
                Assert.That(body[1], Is.EqualTo($"<<jump {with}>>"));
                Assert.That(body[2], Is.EqualTo("<<else>>"));
                Assert.That(body[3], Is.EqualTo($"<<jump {without}>>"));
                string topic = node.EndsWith("_Rug") ? "rug" : "aldric_heart";
                Assert.That(_case.FindTopic(topic).Contains(_case.FindClue(line)), Is.True, $"'{line}' isn't a line of '{topic}'");
            }

            Assert.That(Pairs("Hollen").Single(p => p.Entry == "aldric_heart").Destination, Is.EqualTo("Hollen_Present_Heart"));
            Assert.That(Pairs("Mira").Single(p => p.Entry == "aldric_heart").Destination, Is.EqualTo("Mira_Present_Heart"));
        }

        [Test]
        public void ThePairsTheIssueAsksFor_AreAuthored()
        {
            foreach ((string person, string[] anyOf) in RequiredPairs)
                Assert.That(Pairs(person).Select(p => p.Entry).Intersect(anyOf), Is.Not.Empty,
                    $"{person} has no reaction to {string.Join(" or ", anyOf)}");
        }

        /// <summary>
        /// Everyone has the hidden way in (one #present option on their question menu) and a fallback node with 2–3
        /// generic lines, the last of which ends the conversation (light patience cost, never a hard fail).
        /// </summary>
        [Test]
        public void EveryPerson_HasTheWayIn_AndFallbacks_ThatEndTheTalkAfterSeveral()
        {
            foreach (string person in People())
            {
                List<string> menu = _nodes[person + "_Ask"];
                int at = menu.FindIndex(l => l.StartsWith("->") && l.Contains("#" + DialogueUi.PresentOptionTag));
                Assert.That(at, Is.GreaterThanOrEqualTo(0), $"{person}'s menu has no #present option");
                Assert.That(menu.Count(l => l.Contains("#" + DialogueUi.PresentOptionTag)), Is.EqualTo(1));
                Assert.That(menu[at], Does.Not.Contain("<<if"), "The way in must always be available");
                Assert.That(menu[at + 1], Is.EqualTo($"<<jump {person}_Present>>"));

                Assert.That(_nodes.ContainsKey(person + "_Present_Other"), Is.True, $"{person} has no fallback node");
                List<string> other = _nodes[person + "_Present_Other"];
                var said = other.Where(l => l.StartsWith(person + ":")).ToList();
                Assert.That(said.Distinct().Count(), Is.InRange(3, 4), $"{person}: 2–3 fallback lines plus the one that ends the talk");
                Assert.That(other, Does.Contain("<<stop>>"), $"{person}'s patience never runs out");
                int stop = other.IndexOf("<<stop>>");
                Assert.That(other[stop - 1], Does.Contain("told you what I know"), "The talk ends with \"I've told you what I know\"");
                Assert.That(_nodes[person + "_Present"].Last(l => l.StartsWith("<<jump")), Is.EqualTo($"<<jump {person}_Present_Other>>"),
                    "Anything without a reaction falls back");
            }
        }

        /// <summary>
        /// #24: presenting replaces clue-gated confronting questions ("There's chalk dust on your boots.", "I found a
        /// loan note…"). An option may still need a clue only together with a skill (looking closer with Medicine or
        /// Arcane Sense): that is the skill showing what you notice, not the game choosing what matters.
        /// </summary>
        [Test]
        public void NoQuestionIsUnlockedByAClueAlone()
        {
            foreach (KeyValuePair<string, List<string>> node in _nodes)
            foreach (string line in node.Value.Where(l => l.StartsWith("->") && l.Contains("has_clue(")))
                Assert.That(line, Does.Contain("skill("), $"{node.Key}: a clue unlocks a question: \"{line}\"");

            string all = string.Join("\n", _nodes.Values.SelectMany(v => v));
            foreach (string gone in new[] { "There's chalk dust on your boots.", "I found a loan note", "I found heart drops", "His hairbrush is picked clean." })
                Assert.That(all, Does.Not.Contain(gone), $"\"{gone}\" should be presenting now");
        }

        /// <summary>
        /// Contradictions are recorded as observations: two entries side by side, each quoted from the case data
        /// (placeholders, never retyped values or digits), and no conclusion.
        /// </summary>
        [Test]
        public void SideBySideEntries_QuoteTheData_AndConcludeNothing()
        {
            var values = ClueFacts.AllValues(_case).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().ToList();
            List<ClueDefinition> contradictions = _case.Clues.Where(c => c.IsContradiction).ToList();
            Assert.That(contradictions.Select(c => c.Id), Is.EquivalentTo(new[] { "contradiction_heart", "contradiction_chalk" }));
            Assert.That(CaseValidation.Validate(_case), Is.Empty);

            foreach (ClueDefinition c in contradictions)
            {
                Assert.That(c.SideBySide.Count, Is.EqualTo(2), c.Id);
                foreach (ClueDefinition side in c.SideBySide.Select(_case.FindClue))
                {
                    Assert.That(side, Is.Not.Null, $"{c.Id} names an entry outside the case");
                    Assert.That(CaseValidation.PlaceholderKeys(c.Text).Any(k => CaseValidation.ShowsFact(side, k)), Is.True,
                        $"{c.Id} doesn't quote anything '{side.Id}' says from the data");
                }

                Assert.That(c.Facts, Is.Empty, $"{c.Id} has facts of its own; it should only quote its two entries");
                string literal = Regex.Replace(c.Text, @"\{[^}]*\}", " ");
                Assert.That(literal, Does.Not.Match(@"\d"), $"{c.Id} types a number");
                foreach (string v in values)
                    Assert.That(Regex.IsMatch(literal, @"(?<![A-Za-z])" + Regex.Escape(v) + @"(?![A-Za-z])", RegexOptions.IgnoreCase), Is.False,
                        $"{c.Id} retypes the value \"{v}\" instead of quoting it");

                string resolved = ClueText.Title(_case.TopicOf(c), _case) + " " + ClueText.BaseText(c, _case);
                Assert.That(CaseValidation.Unresolved(resolved), Is.Null, $"{c.Id} leaves a placeholder");
                Match verdict = Conclusion.Match(resolved);
                Assert.That(verdict.Success, Is.False, $"{c.Id} concludes ('{verdict.Value}'): \"{resolved}\"");
                Assert.That(ClueText.BaseText(c, _case), Does.StartWith("Hollen said"), "Put what Hollen said first, then what's set beside it");
            }
        }

        // ---------- plain C# rules ----------

        [Test]
        public void ASideBySideEntry_IsOnlyRecordedOnceBothSidesAreInTheJournal_AndOnlyOnce()
        {
            var created = new List<Object>();
            ClueDefinition Make(string id, string text)
            {
                var c = ScriptableObject.CreateInstance<ClueDefinition>();
                c.Id = id;
                c.Text = text;
                created.Add(c);
                return c;
            }

            try
            {
                ClueDefinition said = Make("said", "He said it."), seen = Make("seen", "It was seen.");
                ClueDefinition both = Make("both", "He said; it was seen.");
                both.SideBySide.Add(said.Id);
                both.SideBySide.Add(seen.Id);
                var caseDef = ScriptableObject.CreateInstance<CaseDefinition>();
                created.Add(caseDef);
                caseDef.Clues.AddRange(new[] { said, seen, both });
                var state = new CaseState(caseDef);
                var skills = new PlayerSkills();
                int found = 0;
                state.OnClueFound += c => { if (c == both) found++; };

                Assert.That(state.TryGrant(both, skills), Is.False, "Recorded with nothing to put side by side");
                state.TryGrant(said, skills);
                Assert.That(state.TryGrant(both, skills), Is.False, "Recorded with one side missing");
                Assert.That(state.IsPending(both), Is.False, "It must not be added later on its own");
                state.TryGrant(seen, skills);
                Assert.That(state.HasClue(both), Is.False, "Recorded by itself once both were found; only a reaction records it");
                Assert.That(state.Notice(both, skills), Is.False);
                Assert.That(state.HasClue(both), Is.True);
                state.Notice(both, skills);
                Assert.That(found, Is.EqualTo(1));
            }
            finally
            {
                foreach (Object o in created) Object.DestroyImmediate(o);
            }
        }

        [Test]
        public void TheLog_RemembersWhatWasPresentedToWhom()
        {
            var log = new ConversationLog();
            Assert.That(log.IsPresented("Hollen", "brazier_papers"), Is.False);
            log.MarkPresented("Hollen", "brazier_papers");
            Assert.That(log.IsPresented("Hollen", "brazier_papers"), Is.True);
            Assert.That(log.IsPresented("Mira", "brazier_papers"), Is.False, "Presented to one person isn't presented to another");
            Assert.That(log.IsPresented(null, "brazier_papers"), Is.False);
        }

        [Test]
        public void TheBridge_TellsYarnWhatWasPresented_AndNeverThrowsForAnUnknownEntry()
        {
            var bridge = new DialogueBridge(new CaseState(_case), new PlayerSkills());
            Assert.That(bridge.Presented, Is.Empty);
            Assert.That(bridge.IsInJournal("no_such_entry"), Is.False);
            Assert.That(bridge.IsInJournal("brazier_papers"), Is.False, "Not found yet");
            Assert.That(bridge.Title("brazier_papers"), Is.EqualTo(ClueText.Title(_case.FindTopic("brazier_papers"), _case)));
            bridge.AddClue("brazier_papers");
            Assert.That(bridge.IsInJournal("brazier_papers"), Is.True);
            Assert.That(bridge.IsInJournal("aldric_heart"), Is.False);
            bridge.AddClue("heart_tonic");
            Assert.That(bridge.IsInJournal("aldric_heart"), Is.True, "A topic is in the journal once any of its lines is");
            Assert.That(bridge.IsInJournal("heart_tonic"), Is.False, "Presenting presents topics, not single lines");
            Assert.That(DialogueBridge.FunctionNames, Does.Contain(DialogueBridge.PresentedFunction));
        }
    }
}
