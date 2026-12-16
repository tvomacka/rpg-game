using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CaseEditor;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEditor;

namespace RpgGame.Editor
{
    /// <summary>
    /// This game's cases for the case report (#66, Tools › Case Report): reads a <see cref="CaseDefinition"/>, the
    /// <see cref="InteractableDefinition"/>s that give its clues and the Yarn scripts' <c>&lt;&lt;add_clue&gt;&gt;</c> lines
    /// into the tool's <see cref="CaseModel"/>. Reads only; the game uses its data as before.
    /// </summary>
    public sealed class CaseReportSource : ICaseSource
    {
        private static readonly Regex Placeholder = new(@"\{([A-Za-z_]+)(?::([A-Za-z0-9_]+))?\}");

        public IEnumerable<(string Id, string Title)> Cases() =>
            Assets<CaseDefinition>().Select(c => (c.Id, c.Title));

        public CaseModel Load(string id)
        {
            CaseDefinition c = Assets<CaseDefinition>().FirstOrDefault(x => x.Id == id)
                               ?? throw new ArgumentException($"No case with id '{id}'.");
            List<InteractableDefinition> objects = Assets<InteractableDefinition>().ToList();
            var scripts = Directory.GetFiles("Assets", "*.yarn", SearchOption.AllDirectories)
                .Select(p => (Path.GetFileName(p), File.ReadAllText(p)));
            return Build(c, objects, scripts);
        }

        /// <summary>The model of <paramref name="c"/>, given every object and Yarn script there is (those about other cases add nothing).</summary>
        public static CaseModel Build(CaseDefinition c, IEnumerable<InteractableDefinition> objects, IEnumerable<(string File, string Text)> scripts)
        {
            var m = new CaseModel
            {
                Id = c.Id, Title = c.Title,
                Skills = Enum.GetValues(typeof(Skill)).Cast<Skill>().Select(SkillNames.Of).ToList(),
            };
            var clues = c.Clues.Where(x => x != null).ToList();
            foreach (ClueDefinition clue in clues)
            {
                m.Clues.Add(new ClueModel
                {
                    Id = clue.Id, Text = clue.Text, ShownText = ClueFacts.Resolve(clue.Text, c, new[] { clue }), Speaker = clue.Speaker, Topic = c.TopicOf(clue)?.Id, Optional = clue.Optional,
                    CheckSkill = clue.Check.HasCheck ? SkillNames.Of(clue.Check.Skill) : null,
                    FoundOnlyIfCheckPasses = clue.FoundOnlyIfCheckPasses,
                    RecordedOnlyAfterAnyOf = Ids(clue.RecordedOnlyAfterAnyOf),
                    SideBySide = Ids(clue.SideBySide),
                });
                if (clue.Facts != null)
                    foreach (ClueFact f in clue.Facts.Where(f => f != null))
                        m.Facts.Add(new FactModel { Key = f.Key?.ToLowerInvariant(), Value = f.Value, DefinedBy = clue.Id });
                AddText(m, $"Clue {clue.Id}", clue.Text, clue.Id);
                AddText(m, $"Clue {clue.Id} (finding)", clue.CheckText, clue.Id);
            }

            foreach (JournalTopic t in c.Topics.Where(t => t != null)) AddText(m, $"Topic {t.Id}", t.Title);
            AddObjects(m, c, objects);
            AddConversations(m, c, objects, scripts);
            AddAnswers(m, c);
            return m;
        }

        private static void AddObjects(CaseModel m, CaseDefinition c, IEnumerable<InteractableDefinition> objects)
        {
            foreach (InteractableDefinition o in objects.Where(o => o != null && o.Action == InteractionKind.Inspect))
            {
                string name = $"{o.DisplayName} ({o.name})";
                bool ours = (o.Clues ?? Array.Empty<ClueDefinition>()).Concat((o.Actions ?? new List<ObjectAction>()).SelectMany(a => a?.Clues ?? Array.Empty<ClueDefinition>()))
                    .Any(x => x != null && c.Clues.Contains(x));
                if (!ours) continue;

                foreach (ClueDefinition clue in (o.Clues ?? Array.Empty<ClueDefinition>()).Where(c.Clues.Contains))
                    m.Sources.Add(new ClueSource { ClueId = clue.Id, Kind = SourceKind.Object, Where = $"{name} › Look", Place = o.DisplayName, Routes = { Route.Open } });
                AddText(m, $"{name} › Look", o.InspectText);

                foreach (ObjectAction a in (o.Actions ?? new List<ObjectAction>()).Where(a => a != null))
                {
                    var route = new Route();
                    if (a.Skill.HasCheck) route.Skills.Add(SkillNames.Of(a.Skill.Skill));
                    if (a.IsHidden) route.ClueGroups.Add(a.UnlockedBy.SelectMany(t => TopicClues(c, t)).Distinct().ToList());
                    foreach (ClueDefinition clue in (a.Clues ?? Array.Empty<ClueDefinition>()).Where(c.Clues.Contains))
                        m.Sources.Add(new ClueSource { ClueId = clue.Id, Kind = SourceKind.Object, Where = $"{name} › {a.Label}", Place = o.DisplayName, Routes = { route } });
                    AddText(m, $"{name} › {a.Label}", a.Text);
                    AddText(m, $"{name} › {a.Label} (unlocked)", a.UnlockText);
                    AddText(m, $"{name} › {a.Label} (look after)", a.LookTextAfter);
                }
            }
        }

        private static void AddConversations(CaseModel m, CaseDefinition c, IEnumerable<InteractableDefinition> objects,
                                             IEnumerable<(string File, string Text)> scripts)
        {
            var people = new Dictionary<string, string>();
            foreach (InteractableDefinition o in objects.Where(o => o != null && o.Action == InteractionKind.Talk && !string.IsNullOrEmpty(o.DialogueNode)))
                people[o.DialogueNode] = o.DisplayName;
            YarnClueScan.Result yarn = YarnClueScan.Scan(scripts, people, t => TopicClues(c, t));
            m.Sources.AddRange(yarn.Sources.Where(s => c.FindClue(s.ClueId) != null));
            m.Texts.AddRange(yarn.Texts);
        }

        private static void AddAnswers(CaseModel m, CaseDefinition c)
        {
            var right = c.EndingRules.Where(r => r != null && c.FindEnding(r.Ending)?.Outcome == EndingOutcome.Right).ToList();
            foreach (SuspectEntry s in c.Suspects.Where(s => s != null))
                m.Conclusions.Add(new ConclusionModel
                {
                    Question = c.CulpritPrompt, Answer = s.Name, SupportedBy = Ids(s.SupportedBy),
                    NeededForRightEnding = right.Any(r => r.Culprits.Contains(s.Id)),
                });
            foreach (MethodQuestion q in c.MethodQuestions.Where(q => q?.Options != null))
            foreach (MethodOption o in q.Options.Where(o => o != null))
                m.Conclusions.Add(new ConclusionModel
                {
                    Question = q.Prompt, Answer = o.Label, SupportedBy = Ids(o.SupportedBy),
                    NeededForRightEnding = right.Any(r => r.Conditions.Any(k => k.Question == q.Id && k.AnyOf.Contains(o.Id))),
                });

            foreach (EndingEntry e in c.Endings.Where(e => e != null))
            {
                var ending = new EndingModel { Id = e.Id, Title = e.Title, Outcome = e.Outcome.ToString(), IsRight = e.Outcome == EndingOutcome.Right };
                for (int i = 0; i < c.EndingRules.Count; i++)
                    if (c.EndingRules[i]?.Ending == e.Id)
                    {
                        ending.Needs.Add($"rule {i + 1}: {Describe(c, c.EndingRules[i])}");
                        ending.Ways.Add(Way(c, c.EndingRules[i]));
                    }
                m.Endings.Add(ending);
                AddText(m, $"Ending {e.Id}", e.Title);
                AddText(m, $"Ending {e.Id}", e.Text);
            }
        }

        /// <summary>The rule as answers: the culprits as one group (none: anyone), and one group per method question.</summary>
        private static EndingWay Way(CaseDefinition c, EndingRule r)
        {
            var way = new EndingWay();
            if (r.Culprits.Count > 0)
                way.OneOfEach.Add(r.Culprits.Select(id => ConclusionModel.NameOf(c.CulpritPrompt, c.FindSuspect(id)?.Name ?? id)).ToList());
            foreach (RuleCondition k in r.Conditions)
            {
                MethodQuestion q = c.FindQuestion(k.Question);
                way.OneOfEach.Add(k.AnyOf.Select(id => ConclusionModel.NameOf(q?.Prompt ?? k.Question, q?.Options.Find(o => o.Id == id)?.Label ?? id)).ToList());
            }

            return way;
        }

        private static string Describe(CaseDefinition c, EndingRule r)
        {
            var parts = new List<string>
            {
                $"{c.CulpritPrompt} " + (r.Culprits.Count == 0 ? "anyone" : string.Join(" or ", r.Culprits.Select(id => c.FindSuspect(id)?.Name ?? id))),
            };
            foreach (RuleCondition k in r.Conditions)
            {
                MethodQuestion q = c.FindQuestion(k.Question);
                parts.Add($"{q?.Prompt ?? k.Question} " + string.Join(" or ", k.AnyOf.Select(id => q?.Options.Find(o => o.Id == id)?.Label ?? id)));
            }

            return string.Join("; ", parts);
        }

        /// <summary>The fact keys a text inserts: <c>{key}</c>, <c>{Key}</c>, <c>{time:key}</c>; not the derived <c>{age:…}</c>, <c>{layers:…}</c>.</summary>
        private static void AddText(CaseModel m, string where, string text, string clueId = null)
        {
            if (string.IsNullOrEmpty(text)) return;
            var keys = Placeholder.Matches(text)
                .Select(x => !x.Groups[2].Success ? x.Groups[1].Value
                    : x.Groups[1].Value.Equals("time", StringComparison.OrdinalIgnoreCase) ? x.Groups[2].Value : null)
                .Where(k => k != null).Select(k => k.ToLowerInvariant()).ToList();
            if (keys.Count > 0) m.Texts.Add(new TextUse { Where = where, Text = text, FactKeys = keys, ClueId = clueId });
        }

        private static List<string> TopicClues(CaseDefinition c, string topicId) =>
            c.FindTopic(topicId)?.Lines?.Where(x => x != null).Select(x => x.Id).ToList() ?? new List<string>();

        private static List<string> Ids(IEnumerable<ClueDefinition> clues) =>
            clues?.Where(x => x != null).Select(x => x.Id).ToList() ?? new List<string>();

        private static IEnumerable<T> Assets<T>() where T : UnityEngine.Object =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}")
                .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a => a != null);
    }
}
