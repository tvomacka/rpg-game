using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Localization;
using UnityEditor;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The topic-based journal (#29), without a scene: every former clue is a line of exactly one topic, titles stay
    /// neutral, lines retype no facts, no single action adds lines to two topics (unless they are genuinely different
    /// subjects), and one action is one "Journal updated" notification.
    /// </summary>
    public class TopicJournalTests
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string DialogueFolder = "Assets/_Project/Dialogue";

        /// <summary>The agreed grouping (listed in the PR): topic id → title and its lines (former clues).</summary>
        private static readonly (string Id, string Title, string[] Lines)[] Topics =
        {
            ("herbs_back_window", "The herbs on the back windowsill", new[] { "withered_herbs" }),
            ("herbs_front_window", "The herbs on the front windowsill", new[] { "healthy_herbs" }),
            ("inkstand", "The inkstand on the desk", new[] { "tarnished_inkstand" }),
            ("wall_clock", "The wall clock", new[] { "stopped_clock" }),
            ("rug", "The rug", new[] { "rug_askew", "mira_rug_beaten", "chalk_circle", "circle_two_layers" }),
            ("aldric_heart", "Aldric's heart", new[] { "heart_tonic", "drops_strength", "mira_heart_drops", "hollen_heart", "hollen_flush", "contradiction_heart" }),
            ("hairbrush", "Aldric's hairbrush", new[] { "picked_hairbrush" }),
            ("kitchen_shelf", "The kitchen shelf", new[] { "mouldy_shelf" }),
            ("mira_night_before_last", "Mira: the night before last", new[] { "mira_lost_time", "mira_aftertrace" }),
            ("mira_morning_found", "Mira: the morning he was found", new[] { "mira_found_him" }),
            ("hollen_evening", "Hollen's evening", new[] { "hollen_alibi" }),
            ("dust_boots", "The dust on Hollen's boots", new[] { "chalk_dust_boots", "hollen_tailors_chalk", "contradiction_chalk" }),
            ("brazier_papers", "The papers in the brazier", new[] { "brazier_papers" }),
        };

        /// <summary>Words that make a title a conclusion rather than a person, place or object.</summary>
        private static readonly Regex ConclusionWord = new(
            @"\b(lie|lies|lied|liar|false|true|truth|contradict\w*|inconsisten\w*|guilty|innocent|murder\w*|kill\w*|culprit|motive|alibi|weapon|proof|evidence|trace\w*|magic\w*|working|spell|ritual|scroll|chalk|poison\w*|wiped|erased|suspicious\w*|secret|hidden|debt|loan|draw|drained|centre|center|side by side)\b",
            RegexOptions.IgnoreCase);

        private CaseDefinition _case;

        [SetUp]
        public void SetUp()
        {
            _case = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            Assert.That(_case, Is.Not.Null);
        }

        // ---------- the grouping ----------

        [Test]
        public void TheTopics_AreTheAgreedGrouping()
        {
            Assert.That(_case.Topics.Select(t => t.Id), Is.EqualTo(Topics.Select(t => t.Id)));
            foreach ((string id, string title, string[] lines) in Topics)
            {
                JournalTopic t = _case.FindTopic(id);
                Assert.That(t.Title, Is.EqualTo(title), id);
                Assert.That(t.Lines, Is.EqualTo(lines), $"{id}'s lines");
            }
        }

        [Test]
        public void EveryFormerClue_IsALineOfExactlyOneTopic()
        {
            Assert.That(_case.Clues.Count, Is.EqualTo(24), "The former clue list, #30's rug and skill lines, and #69's Mira on how she found him");
            foreach (ClueDefinition clue in _case.Clues)
                Assert.That(_case.Topics.Count(t => t.Contains(clue)), Is.EqualTo(1), $"'{clue.Id}' must be in exactly one topic");
            Assert.That(_case.Topics.SelectMany(t => t.Lines), Is.EquivalentTo(_case.Clues.Select(c => c.Id)), "A topic lists something that isn't a clue of the case");
            Assert.That(CaseValidation.Validate(_case), Is.Empty);
        }

        /// <summary>Titles name a person, place or object (owner, #29), never what it means.</summary>
        [Test]
        public void TopicTitles_AreNeutral()
        {
            List<string> values = ClueFacts.AllValues(_case).Where(v => !string.IsNullOrWhiteSpace(v)).ToList();
            foreach (JournalTopic t in _case.Topics)
            {
                Match m = ConclusionWord.Match(t.Title);
                Assert.That(m.Success, Is.False, $"Topic '{t.Id}' title concludes ('{m.Value}'): \"{t.Title}\"");
                Assert.That(t.Title, Does.Not.Match(@"\d"), $"Topic '{t.Id}' title has a number");
                Assert.That(t.Title, Does.Not.Contain("{"), $"Topic '{t.Id}' title needs a fact; titles name things");
                foreach (string v in values)
                    Assert.That(t.Title.ToLowerInvariant(), Does.Not.Contain(v.ToLowerInvariant()), $"Topic '{t.Id}' title holds the fact \"{v}\"");
            }

            Assert.That(_case.Topics.Select(t => t.Title), Is.Unique);
        }

        /// <summary>
        /// Lines carry their facts as placeholders from the data (<see cref="ClueFacts"/>): with the placeholders taken
        /// out, no line's text or skill finding holds a digit or a value the data holds.
        /// </summary>
        [Test]
        public void Lines_RetypeNoFacts()
        {
            List<string> values = ClueFacts.AllValues(_case).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().ToList();
            foreach (ClueDefinition c in _case.Clues)
            foreach (string raw in new[] { c.Text, c.CheckText })
            {
                if (string.IsNullOrEmpty(raw)) continue;
                string literal = Regex.Replace(raw, @"\{[^}]*\}", " ");
                Assert.That(literal, Does.Not.Match(@"\d"), $"'{c.Id}' types a number: \"{raw}\"");
                foreach (string v in values)
                    Assert.That(Regex.IsMatch(literal, @"(?<![A-Za-z])" + Regex.Escape(v) + @"(?![A-Za-z])", RegexOptions.IgnoreCase), Is.False,
                        $"'{c.Id}' retypes the value \"{v}\": \"{raw}\"");
            }
        }

        /// <summary>The line kinds (#29): statements name who said them, findings are marked, contradictions conclude nothing.</summary>
        [Test]
        public void LineKinds_AreWhatTheIssueAsks()
        {
            var statements = new Dictionary<string, string>
            {
                ["mira_lost_time"] = "Mira", ["mira_heart_drops"] = "Mira", ["mira_rug_beaten"] = "Mira", ["mira_found_him"] = "Mira",
                ["hollen_alibi"] = "Hollen", ["hollen_heart"] = "Hollen", ["hollen_tailors_chalk"] = "Hollen",
            };
            foreach (ClueDefinition c in _case.Clues)
            {
                JournalLineKind expected = c.IsContradiction ? JournalLineKind.Contradiction
                    : c.Id is "circle_two_layers" or "drops_strength" or "hollen_flush" or "mira_aftertrace" ? JournalLineKind.SkillFinding
                    : statements.ContainsKey(c.Id) ? JournalLineKind.Statement
                    : JournalLineKind.Observation;
                Assert.That(c.Kind, Is.EqualTo(expected), c.Id);
                if (expected == JournalLineKind.Statement) Assert.That(c.Speaker, Is.EqualTo(statements[c.Id]), c.Id);
            }

            // A side-by-side line shows its two statements one per line, with no verdict.
            var line = new JournalLine("x", "x", JournalLineKind.Contradiction, "Hollen said one thing.\nThe dust is another.");
            Assert.That(ClueText.Display(line), Is.EqualTo(ClueText.SideBySideLabel + "\n   – Hollen said one thing.\n   – The dust is another."));
        }

        /// <summary>
        /// A topic's lines: in the order found, a skill finding as its own "[Skill]" line that stays when the skill goes,
        /// and the far-window herbs only once something abnormal is found (gradual build-up still applies).
        /// </summary>
        [Test]
        public void ATopicsLines_BuildUpAsTheyAreFound()
        {
            var state = new CaseState(_case);
            var skills = new PlayerSkills(arcaneSense: 1, medicine: 0);
            JournalTopic dust = _case.FindTopic("dust_boots");

            state.Notice(_case.FindClue("healthy_herbs"), skills);
            Assert.That(state.FoundTopics(), Is.Empty, "Healthy herbs alone are just plants");
            state.Notice(_case.FindClue("withered_herbs"), skills);
            Assert.That(state.FoundTopics().Select(t => t.Id), Is.EqualTo(new[] { "herbs_back_window", "herbs_front_window" }));

            state.Notice(_case.FindClue("chalk_dust_boots"), skills);
            List<JournalLine> lines = ClueText.Lines(dust, state);
            Assert.That(lines.Select(l => l.Id), Is.EqualTo(new[] { "chalk_dust_boots", "chalk_dust_boots" + ClueText.FindingLineSuffix }));
            Assert.That(lines.Select(l => l.Kind), Is.EqualTo(new[] { JournalLineKind.Observation, JournalLineKind.SkillFinding }));
            Assert.That(lines[1].Text, Does.StartWith(ClueText.SkillLine(Skill.ArcaneSense, "")));

            skills.SetRank(Skill.ArcaneSense, 0); // findings persist
            state.Notice(_case.FindClue("hollen_tailors_chalk"), skills);
            state.Notice(_case.FindClue("contradiction_chalk"), skills);
            lines = ClueText.Lines(dust, state);
            Assert.That(lines.Select(l => l.Kind), Is.EqualTo(new[]
                { JournalLineKind.Observation, JournalLineKind.SkillFinding, JournalLineKind.Statement, JournalLineKind.Contradiction }));
            Assert.That(state.FoundTopics().Count(t => t == dust), Is.EqualTo(1), "One entry per subject");

            state.Notice(_case.FindClue("circle_two_layers"), new PlayerSkills(arcaneSense: 1, medicine: 0));
            List<JournalLine> rug = ClueText.Lines(_case.FindTopic("rug"), state);
            Assert.That(rug.Select(l => (l.Id, l.Kind)), Is.EqualTo(new[] { ("circle_two_layers", JournalLineKind.SkillFinding) }),
                "A reading only the skill finds is a finding line under its own id");
        }

        // ---------- one action, one topic, one notification ----------

        /// <summary>
        /// The owner's bug: presenting the boot dust added Hollen's tailor's-chalk statement and the contradiction as two
        /// entries. Now both are lines of "The dust on Hollen's boots" and that is one notification, however the
        /// reaction's commands fall across frames, also when the dust itself is first noticed in the same reaction.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void PresentingTheBootDust_IsOneTopic_AndOneNotification(bool dustAlreadySeen)
        {
            var state = new CaseState(_case);
            var notes = new JournalNotifications(_case);
            state.OnClueFound += notes.Changed;
            state.OnClueUpdated += notes.Changed;
            var bridge = new DialogueBridge(state, new PlayerSkills());
            if (dustAlreadySeen)
            {
                bridge.AddClue("chalk_dust_boots");
                notes.Flush();
                notes.Expire();
            }

            int before = notes.Count;
            // Hollen_Present_Dust, a frame boundary between every command (the worst case)
            foreach (string id in new[] { "chalk_dust_boots", "hollen_tailors_chalk", "contradiction_chalk" })
            {
                bridge.AddClue(id);
                notes.Flush();
            }

            Assert.That(notes.Count - before, Is.EqualTo(1), "Presenting the dust showed more than one notification");
            Assert.That(notes.ShownTopics.Select(t => t.Id), Is.EqualTo(new[] { "dust_boots" }));
            Assert.That(notes.Text, Is.EqualTo(Notice("dust_boots")));
            Assert.That(state.FoundTopics().Select(t => t.Id), Is.EqualTo(new[] { "dust_boots" }), "Two entries for one subject");
        }

        /// <summary>
        /// Recording the far-window herbs with the first abnormal trace touches two topics in one action: they are
        /// genuinely different subjects (two windows), and it is still one notification naming both.
        /// </summary>
        [Test]
        public void TheFarWindowHerbs_JoinWithTheFirstAbnormalTrace_InOneNotification()
        {
            var state = new CaseState(_case);
            var notes = new JournalNotifications(_case);
            state.OnClueFound += notes.Changed;
            state.OnClueUpdated += notes.Changed;
            state.Notice(_case.FindClue("healthy_herbs"), null);
            Assert.That(notes.Flush(), Is.False, "Plain plants aren't news");

            state.Notice(_case.FindClue("withered_herbs"), null);
            Assert.That(notes.Flush(), Is.True);
            Assert.That(notes.Count, Is.EqualTo(1));
            Assert.That(notes.Text, Is.EqualTo(Notice("herbs_back_window", "herbs_front_window")));
        }

        /// <summary>
        /// Every inspection grants lines of one topic only (the circle: itself and its two-layer reading), so an
        /// inspection never opens two entries, and so does every other object action (#30: lifting the rug, [Medicine]
        /// on the drops). The far-window herbs joining is the one exception, tested above.
        /// </summary>
        [Test]
        public void EveryInspection_AddsLinesToOneTopic()
        {
            int checkedObjects = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:InteractableDefinition", new[] { "Assets/_Project/Data/Interactables" }))
            {
                var d = AssetDatabase.LoadAssetAtPath<InteractableDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (ObjectAction a in d.Actions)
                    if (a?.Clues is { Length: > 0 })
                        Assert.That(a.Clues.Select(c => _case.TopicOf(c)).Distinct().Count(), Is.EqualTo(1), $"{d.name}'s '{a.Id}' adds to several topics");
                if (d.Actions.Any(a => a?.Clues is { Length: > 0 })) checkedObjects++;
                if (d.Clues == null || d.Clues.Length == 0) continue;
                checkedObjects++;
                Assert.That(d.Clues.Select(c => _case.TopicOf(c)).Distinct().Count(), Is.EqualTo(1), $"Inspecting {d.name} adds to several topics");
            }

            Assert.That(checkedObjects, Is.GreaterThanOrEqualTo(10));
        }

        /// <summary>
        /// Every reaction in dialogue adds lines to one topic only: the lines a node adds, together with those of the
        /// nodes it jumps to before the next question menu, are all in one topic.
        /// </summary>
        [Test]
        public void EveryReaction_AddsLinesToOneTopic()
        {
            Dictionary<string, List<string>> nodes = Nodes();
            int reactions = 0;
            foreach (string node in nodes.Keys)
            foreach (HashSet<string> added in Paths(node, nodes, new HashSet<string>()))
            {
                if (added.Count == 0) continue;
                reactions++;
                var topics = added.Select(id => _case.TopicOf(id)?.Id ?? "(none: " + id + ")").Distinct().ToList();
                Assert.That(topics.Count, Is.EqualTo(1), $"A path from {node} adds lines to {string.Join(", ", topics)}");
            }

            Assert.That(reactions, Is.GreaterThanOrEqualTo(8), "Suspiciously few paths add lines; is the parsing still right?");
        }

        /// <summary>
        /// The lines added on each way through <paramref name="node"/>: everything the node adds itself (every branch
        /// counted, to be safe) with what one of the nodes it jumps to adds. A node with a question menu waits for the
        /// player, so a jump there ends the action.
        /// </summary>
        private static List<HashSet<string>> Paths(string node, Dictionary<string, List<string>> nodes, HashSet<string> visiting)
        {
            var own = new HashSet<string>();
            var targets = new List<string>();
            if (!nodes.TryGetValue(node, out List<string> body) || !visiting.Add(node)) return new List<HashSet<string>> { own };
            foreach (string line in body)
            {
                foreach (Match m in Regex.Matches(line, @"<<\s*add_clue\s+""([^""]+)""")) own.Add(m.Groups[1].Value);
                Match jump = Regex.Match(line, @"<<jump\s+(\w+)>>");
                if (jump.Success && nodes.TryGetValue(jump.Groups[1].Value, out List<string> next) && !next.Any(l => l.StartsWith("->")))
                    targets.Add(jump.Groups[1].Value);
            }

            var paths = new List<HashSet<string>>();
            foreach (string t in targets)
            foreach (HashSet<string> sub in Paths(t, nodes, visiting))
                paths.Add(new HashSet<string>(own.Concat(sub)));
            if (paths.Count == 0) paths.Add(own);
            visiting.Remove(node);
            return paths;
        }

        private static Dictionary<string, List<string>> Nodes()
        {
            var nodes = new Dictionary<string, List<string>>();
            foreach (string path in Directory.GetFiles(DialogueFolder, "*.yarn"))
            {
                List<string> body = null;
                foreach (string raw in File.ReadAllLines(path))
                {
                    string t = raw.Trim();
                    if (t.StartsWith("title:")) nodes[t.Substring(6).Trim()] = body = new List<string>();
                    else if (t == "===") body = null;
                    else if (body != null && t != "---" && t.Length > 0 && !t.StartsWith("//")) body.Add(t);
                }
            }

            return nodes;
        }

        /// <summary>A topic that gains another line while its notification still shows is kept up, not shown again.</summary>
        [Test]
        public void ANotification_IsKeptUp_NotRepeated_ForTheSameTopic()
        {
            var notes = new JournalNotifications(_case);
            notes.Changed(_case.FindClue("heart_tonic"));
            Assert.That(notes.Flush(), Is.True);
            notes.Changed(_case.FindClue("mira_heart_drops"));
            Assert.That(notes.Flush(), Is.True, "Kept up");
            Assert.That(notes.Count, Is.EqualTo(1));
            Assert.That(notes.Text, Is.EqualTo(Notice("aldric_heart")));

            notes.Changed(_case.FindClue("stopped_clock"));
            notes.Flush();
            Assert.That(notes.Count, Is.EqualTo(2), "Another subject is a new notification");
            Assert.That(notes.Text, Is.EqualTo(Notice("wall_clock")), "A new event replaces the last notification, not piles onto it");

            notes.Expire();
            notes.Changed(_case.FindClue("hollen_heart"));
            notes.Flush();
            Assert.That(notes.Count, Is.EqualTo(3), "A later event is a new notification");
        }

        /// <summary>
        /// Owner (PR #32): one action that touches three or more topics names the first two and counts the rest, so
        /// the pop-up never overflows. Two topics are both named.
        /// </summary>
        [Test]
        public void ANotificationForManyTopics_NamesTwo_AndCountsTheRest()
        {
            var notes = new JournalNotifications(_case);
            foreach (string id in new[] { "stopped_clock", "heart_tonic", "chalk_dust_boots", "brazier_papers" })
                notes.Changed(_case.FindClue(id));
            notes.Flush();
            Assert.That(notes.Count, Is.EqualTo(1), "One action, one notification");
            Assert.That(notes.Text, Is.EqualTo(Notice("wall_clock", "aldric_heart") + " and 2 more"));

            notes.Expire();
            foreach (string id in new[] { "stopped_clock", "heart_tonic", "chalk_dust_boots" }) notes.Changed(_case.FindClue(id));
            notes.Flush();
            Assert.That(notes.Text, Is.EqualTo(Notice("wall_clock", "aldric_heart") + " and 1 more"));

            notes.Expire();
            foreach (string id in new[] { "stopped_clock", "heart_tonic" }) notes.Changed(_case.FindClue(id));
            notes.Flush();
            Assert.That(notes.Text, Is.EqualTo(Notice("wall_clock", "aldric_heart")), "Two still fit by name");
        }

        /// <summary>
        /// The notification naming these topics, built from the same parts the game uses (rule T4): the label, each
        /// topic's title from the case data, the separator.
        /// </summary>
        private string Notice(params string[] topicIds) =>
            GameText.Get("journal.updated", string.Join(JournalNotifications.Separator, topicIds.Select(id => ClueText.Title(_case.FindTopic(id), _case))));

        /// <summary>The trace data stays on the lines (#29 keeps the model ready for the trace simulation).</summary>
        [Test]
        public void MagicalLines_StillCarryTheirTraceData()
        {
            foreach (string id in new[] { "withered_herbs", "tarnished_inkstand", "stopped_clock", "chalk_circle", "circle_two_layers", "mouldy_shelf" })
            {
                ClueDefinition c = _case.FindClue(id);
                Assert.That(c.IsMagical, Is.True, id);
                Assert.That(c.Trace.WorkingId, Is.Not.Empty, id);
                Assert.That(_case.TopicOf(c), Is.Not.Null, id);
            }
        }
    }
}
