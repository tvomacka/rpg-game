using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Investigation;
using UnityEditor;

namespace RpgGame.Tests.EditMode
{
    /// <summary>The first case's data (Data/Case/FirstCase.asset) against the case table in Docs/MVP-plan.md.</summary>
    public class FirstCaseDataTests
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";

        /// <summary>
        /// Every clue in the plan's case table: the inspectable ones, then what Mira and Hollen say and show (M4), then
        /// what presenting entries exposes (#24): Hollen on the heart, and the two side-by-side entries.
        /// </summary>
        private static readonly string[] PlanClues =
        {
            "withered_herbs", "tarnished_inkstand", "healthy_herbs", "stopped_clock", "chalk_circle", "circle_two_layers",
            "heart_tonic", "picked_hairbrush", "mouldy_shelf", "brazier_papers",
            "mira_lost_time", "mira_heart_drops", "hollen_alibi", "chalk_dust_boots", "hollen_tailors_chalk",
            "hollen_heart", "contradiction_heart", "contradiction_chalk",
            // #30: the rug looked at and Mira on it; the new skill findings
            "rug_askew", "mira_rug_beaten", "drops_strength", "hollen_flush", "mira_aftertrace",
            // #69: Mira on how she found him, the second clue for Life
            "mira_found_him",
        };

        private CaseDefinition _case;

        [SetUp]
        public void SetUp()
        {
            _case = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            Assert.That(_case, Is.Not.Null, $"No case at {CasePath}");
        }

        [Test]
        public void TheCaseData_IsValid() => Assert.That(CaseValidation.Validate(_case), Is.Empty);

        [Test]
        public void EveryClueInThePlansTable_Exists()
        {
            foreach (string id in PlanClues)
                Assert.That(_case.FindClue(id), Is.Not.Null, $"Clue '{id}' is missing");
            Assert.That(_case.Clues.Select(c => c.Id), Is.EquivalentTo(PlanClues), "Unexpected extra clues");
        }

        /// <summary>
        /// Every clue points to at least one answer, a needed one or a red herring (#69): a clue that points nowhere is
        /// either a gap in the case or flavour nobody decided on. The traces point to how the spell fired.
        /// </summary>
        [Test]
        public void EveryClue_PointsToAnAnswer()
        {
            var pointing = new HashSet<ClueDefinition>(_case.Suspects.SelectMany(s => s.SupportedBy)
                .Concat(_case.MethodQuestions.SelectMany(q => q.Options).SelectMany(o => o.SupportedBy)));
            Assert.That(_case.Clues.Where(c => !pointing.Contains(c)).Select(c => c.Id), Is.Empty);
        }

        [Test]
        public void ClueIds_AreUnique() =>
            Assert.That(_case.Clues.Select(c => c.Id), Is.Unique);

        [Test]
        public void OnlyTheExtraSkillReadings_AreOptional() =>
            Assert.That(_case.Clues.Where(c => c.Optional).Select(c => c.Id),
                Is.EquivalentTo(new[] { "circle_two_layers", "drops_strength", "hollen_flush", "mira_aftertrace" }));

        [Test]
        public void TheArcaneSenseChecks_AreOnTheClockAndTheCircle()
        {
            ClueDefinition clock = _case.FindClue("stopped_clock");
            Assert.That(clock.Check.HasCheck && clock.Check.Skill == Skill.ArcaneSense, Is.True);
            Assert.That(clock.CheckText, Does.Contain("seized by a draw, not broken"));
            string stoppedAt = ClueFacts.Resolve("{time:stopped_at}", _case);
            Assert.That(ClueText.BaseText(clock, _case), Does.Contain(stoppedAt), "The stop time is in the base text, in words");
            Assert.That(ClueText.FindingText(clock, _case), Does.Not.Contain(stoppedAt).And.Not.Contain("21:40").And.Not.Contain("9:40"),
                "...and not repeated by the finding");

            ClueDefinition layers = _case.FindClue("circle_two_layers");
            Assert.That(layers.Check.HasCheck && layers.Check.Skill == Skill.ArcaneSense, Is.True);
            Assert.That(layers.FoundOnlyIfCheckPasses, Is.True, "The older layer is only found with Arcane Sense");
        }

        /// <summary>
        /// The plan (M4): Medicine recognises a Mind spell in Mira. Her clue is what she says, found by anyone; the
        /// Medicine finding adds only the reading, not her times again.
        /// </summary>
        [Test]
        public void TheMedicineCheck_IsOnMirasLostTime()
        {
            ClueDefinition mira = _case.FindClue("mira_lost_time");
            Assert.That(mira.Check.HasCheck && mira.Check.Skill == Skill.Medicine, Is.True);
            Assert.That(mira.FoundOnlyIfCheckPasses, Is.False, "What she says is heard without Medicine");
            Assert.That(ClueText.FindingText(mira, _case), Does.Contain("Mind spell"));
            string lastBell = ClueFacts.Resolve("{time:last_bell}", _case), nextBell = ClueFacts.Resolve("{time:next_bell}", _case);
            Assert.That(ClueText.BaseText(mira, _case), Does.Contain(lastBell).And.Contain(nextBell));
            Assert.That(ClueText.FindingText(mira, _case), Does.Not.Contain(lastBell).And.Not.Contain(nextBell));
            foreach (string id in new[] { "mira_heart_drops", "hollen_alibi", "hollen_tailors_chalk", "hollen_heart" })
                Assert.That(_case.FindClue(id).Check.HasCheck, Is.False, $"{id} needs no skill");
        }

        /// <summary>
        /// Hollen can be looked over before the circle is found, so his boots' clue says what is seen (pale dust),
        /// not what it is: naming chalk is the player's step (owner, PR #23).
        /// </summary>
        [Test]
        public void HollensBoots_AreDescribed_NotIdentified()
        {
            ClueDefinition boots = _case.FindClue("chalk_dust_boots");
            Assert.That(_case.TopicOf(boots).Title, Is.EqualTo("The dust on Hollen's boots"));
            string seen = ClueText.Title(_case.TopicOf(boots), _case) + " " + ClueText.BaseText(boots, _case) + " " + ClueText.FindingText(boots, _case);
            Assert.That(seen, Does.Not.Contain("chalk").IgnoreCase);
        }

        /// <summary>
        /// Owner (PR #23): Hollen's "tailor's chalk" can be caught by observation, never by the game saying so. The
        /// dust on his boots and the circle's lines are the same described powder (one fact, so they can't drift
        /// apart), and what tailor's chalk is (waxy, coloured) comes in his own words, recorded with them.
        /// </summary>
        [Test]
        public void TheTailorsChalkExcuse_CanBeCaughtByObservation()
        {
            string powder = ClueFacts.Resolve("{powder}", _case);
            Assert.That(powder, Does.Contain("white powder").And.Contain("smears"));
            Assert.That(ClueText.BaseText(_case.FindClue("chalk_dust_boots"), _case), Does.Contain(powder));
            Assert.That(ClueText.BaseText(_case.FindClue("chalk_circle"), _case), Does.Contain(powder));
            var circle = UnityEditor.AssetDatabase.LoadAssetAtPath<RpgGame.Interaction.InteractableDefinition>("Assets/_Project/Data/Interactables/Study_ChalkCircle.asset");
            Assert.That(ClueFacts.Resolve(circle.InspectText, _case, circle.Clues), Does.Contain(powder), "Inspecting the circle shows the powder too");

            string excuse = ClueText.BaseText(_case.FindClue("hollen_tailors_chalk"), _case);
            Assert.That(excuse, Does.Contain("tailor's chalk").And.Contain("waxy").And.Contain("blue and yellow"));
            Assert.That(excuse, Does.Not.Contain("white").And.Not.Contain("powder"), "The excuse's clue must not do the comparison");
            foreach (string t in new[] { excuse, ClueText.BaseText(_case.FindClue("chalk_dust_boots"), _case) })
                Assert.That(t, Does.Not.Match(@"\b(lie|lied|lying|false|untrue)\b"), "Never say he lied");
        }

        /// <summary>Optional Arcane Sense on the dust: its age is the circle's older layer, from the trace data, in words.</summary>
        [Test]
        public void ArcaneSenseOnTheDust_ReadsTheDrawnLayersAge_FromTheData()
        {
            ClueDefinition boots = _case.FindClue("chalk_dust_boots");
            Assert.That(boots.Check.HasCheck && boots.Check.Skill == Skill.ArcaneSense, Is.True);
            Assert.That(boots.FoundOnlyIfCheckPasses, Is.False, "The dust is seen without the skill");
            Assert.That(boots.CheckText, Does.Contain("{age:circle_drawn}"), "The age is taken from the data, not typed");
            string age = ClueFacts.RoughAge(_case.FindClue("circle_two_layers").Trace.AgeHours);
            Assert.That(ClueText.FindingText(boots, _case), Does.Contain(age).And.Not.Match(@"\d"));
        }

        /// <summary>
        /// Mira: the night before last are the night the kitchen scroll was used (its trace age), and Hollen's true alibi covers
        /// the time the clock stopped. Hours count from the midnight that starts the day Aldric died.
        /// </summary>
        [Test]
        public void TheDialogueTimes_FitTheTraces()
        {
            static float Hours(string hhmm) => int.Parse(hhmm.Split(':')[0]) + int.Parse(hhmm.Split(':')[1]) / 60f;
            static string FactOf(ClueDefinition c, string key) => c.Facts.First(f => f.Key == key).Value;

            Assert.That(FactOf(_case.FindClue("stopped_clock"), "stopped_at"), Is.EqualTo("21:40"), "Times are stored 24-hour (owner, PR #33)");
            float stopped = Hours(FactOf(_case.FindClue("stopped_clock"), "stopped_at")); // 21:40, the evening
            float arrival = stopped + _case.FindClue("stopped_clock").Trace.AgeHours;           // the next morning
            float wipe = arrival - _case.FindClue("mouldy_shelf").Trace.AgeHours + 24f;         // as a time of day, the night before
            ClueDefinition mira = _case.FindClue("mira_lost_time");
            Assert.That(wipe, Is.InRange(Hours(FactOf(mira, "last_bell")), Hours(FactOf(mira, "next_bell"))),
                "The kitchen scroll fired outside Mira: the night before last");
            Assert.That(_case.FindClue("circle_two_layers").Trace.AgeHours, Is.EqualTo(_case.FindClue("mouldy_shelf").Trace.AgeHours).Within(1f),
                "The circle was drawn while Mira's minutes were lost");

            ClueDefinition alibi = _case.FindClue("hollen_alibi");
            Assert.That(stopped, Is.InRange(Hours(FactOf(alibi, "hall_from")), Hours(FactOf(alibi, "hall_until"))),
                "Hollen's true alibi must cover the moment the circle fired");
        }

        /// <summary>DESIGN.md §3 and the plan: what each working was, as the trace data must say it.</summary>
        [Test]
        public void TheTraces_FollowTheRulesOfMagic()
        {
            TraceData fired = _case.FindClue("stopped_clock").Trace;
            Assert.That(fired.Tier, Is.EqualTo(3), "The circle is a tier-3 working on a weak heart");
            Assert.That(fired.School, Is.EqualTo(MagicSchool.Life));
            Assert.That(fired.Tier, Is.GreaterThanOrEqualTo(3), "Clocks only seize from tier 3 up (rule 8)");

            TraceData drawn = _case.FindClue("circle_two_layers").Trace;
            Assert.That(drawn.WorkingId, Is.Not.EqualTo(fired.WorkingId), "Drawing and firing are two layers");
            Assert.That(drawn.DiagramPosition, Is.EqualTo(fired.DiagramPosition), "Both layers are on the circle");
            Assert.That(drawn.Tier, Is.LessThan(fired.Tier), "The drawing layer is fainter");
            Assert.That(drawn.AgeHours - fired.AgeHours, Is.InRange(18f, 30f), "Drawn about a day before it fired");

            TraceData kitchen = _case.FindClue("mouldy_shelf").Trace;
            Assert.That(kitchen.School, Is.EqualTo(MagicSchool.Mind), "The kitchen trace is the memory wipe");
            Assert.That(kitchen.Tier, Is.EqualTo(2), "Erasing a few minutes is tier 2");
            Assert.That(kitchen.AgeHours, Is.EqualTo(drawn.AgeHours).Within(1f), "Same night the circle was drawn");

            foreach (string id in new[] { "withered_herbs", "tarnished_inkstand", "chalk_circle" })
                Assert.That(_case.FindClue(id).Trace.WorkingId, Is.EqualTo(fired.WorkingId), $"{id} is the circle's trace");
            foreach (string id in new[] { "heart_tonic", "picked_hairbrush", "brazier_papers" })
                Assert.That(_case.FindClue(id).IsMagical, Is.False, $"{id} isn't a trace");
        }

        /// <summary>
        /// DESIGN.md §6: skills decide what you notice, never what you conclude. Clue and inspect texts say what is
        /// seen, measured or read; the meaning is the player's. A crude word guard, not a proof.
        /// </summary>
        [Test]
        public void ClueAndInspectTexts_ObserveButDontConclude()
        {
            var texts = new System.Collections.Generic.List<(string Where, string Text)>();
            foreach (ClueDefinition c in _case.Clues)
            {
                texts.Add(($"clue '{c.Id}' text", c.Text));
                texts.Add(($"clue '{c.Id}' check text", c.CheckText));
            }

            foreach (string guid in AssetDatabase.FindAssets("t:InteractableDefinition", new[] { "Assets/_Project/Data/Interactables" }))
            {
                var d = AssetDatabase.LoadAssetAtPath<RpgGame.Interaction.InteractableDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                texts.Add(($"inspect text of '{d.name}'", d.InspectText));
            }

            var conclusion = new System.Text.RegularExpressions.Regex(
                @"\b(means?|meaning|therefore|thus|hence|because|proves?|must have|clearly|obviously|which shows|from when|someone|so (it|he|she|they|the))\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach ((string where, string text) in texts)
            {
                if (string.IsNullOrEmpty(text)) continue;
                System.Text.RegularExpressions.Match m = conclusion.Match(text);
                Assert.That(m.Success, Is.False, $"The {where} draws a conclusion ('{m.Value}'): \"{text}\"");
            }
        }

        /// <summary>
        /// Owner decision (2026-12-01): the traces near the desk are separate clues with neutral titles; the player
        /// draws the gradient. The healthy far-window herbs are recorded only after an abnormal trace.
        /// </summary>
        [Test]
        public void TheTracesNearTheDesk_AreSeparateNeutralClues()
        {
            Assert.That(_case.FindClue("desk_trace"), Is.Null, "The merged clue is gone");
            // #29: each is its own topic, titled by the place or object
            Assert.That(_case.TopicOf(_case.FindClue("withered_herbs")).Title, Is.EqualTo("The herbs on the back windowsill"));
            Assert.That(_case.TopicOf(_case.FindClue("tarnished_inkstand")).Title, Is.EqualTo("The inkstand on the desk"));
            Assert.That(_case.TopicOf(_case.FindClue("healthy_herbs")).Title, Is.EqualTo("The herbs on the front windowsill"));
            Assert.That(new[] { "withered_herbs", "tarnished_inkstand", "healthy_herbs" }.Select(id => _case.TopicOf(id)), Is.Unique);
            foreach (JournalTopic t in _case.Topics)
                Assert.That(t.Title, Does.Not.Contain("around").And.Not.Contain("trace"), $"'{t.Id}' title interprets");
            foreach (ClueDefinition c in _case.Clues)
                Assert.That(c.Text, Does.Not.Contain("strongest").And.Not.Contain("fades"), $"'{c.Id}' draws the gradient");

            ClueDefinition healthy = _case.FindClue("healthy_herbs");
            Assert.That(healthy.IsMagical, Is.False, "Untouched herbs are not a trace");
            Assert.That(healthy.RecordedOnlyAfterAnyOf.Select(c => c.Id),
                Is.EquivalentTo(new[] { "withered_herbs", "tarnished_inkstand", "stopped_clock" }));

            var owners = new System.Collections.Generic.Dictionary<string, string>
            {
                ["Study_BackSill"] = "withered_herbs", ["Study_Desk"] = "tarnished_inkstand", ["Study_FrontSill"] = "healthy_herbs",
            };
            foreach (var kv in owners)
            {
                var d = AssetDatabase.LoadAssetAtPath<RpgGame.Interaction.InteractableDefinition>($"Assets/_Project/Data/Interactables/{kv.Key}.asset");
                // Owner (PR #33): these are containers now; each trace is one thing on them, found from their menu.
                var found = d.Clues.Concat(d.Actions.SelectMany(x => x.Clues)).Select(c => c.Id).Distinct();
                Assert.That(found, Does.Contain(kv.Value), kv.Key);
                Assert.That(found.Where(id => owners.ContainsValue(id)), Is.EqualTo(new[] { kv.Value }), $"{kv.Key} holds another of the traces");
            }
        }

        /// <summary>
        /// Owner rule (PR #20): a skill finding adds only what the skill reveals. Checked against everything the player
        /// already reads with it: the clue's base text and the inspect text of every object that carries the clue.
        /// Also: no text (clue or inspect) leaves a placeholder unfilled.
        /// </summary>
        [Test]
        public void SkillFindings_AddOnlyWhatTheSkillReveals_AndEveryFactResolves()
        {
            var values = new System.Collections.Generic.List<string>(ClueFacts.AllValues(_case));
            var definitions = new System.Collections.Generic.List<RpgGame.Interaction.InteractableDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:InteractableDefinition", new[] { "Assets/_Project/Data/Interactables" }))
                definitions.Add(AssetDatabase.LoadAssetAtPath<RpgGame.Interaction.InteractableDefinition>(AssetDatabase.GUIDToAssetPath(guid)));

            foreach (RpgGame.Interaction.InteractableDefinition d in definitions)
            {
                var onIt = new System.Collections.Generic.List<ClueDefinition>(d.Clues);
                Assert.That(CaseValidation.Unresolved(ClueFacts.Resolve(d.InspectText, _case, onIt)), Is.Null,
                    $"{d.name}'s inspect text has a placeholder its clues don't fill");
            }

            int checkedFindings = 0;
            foreach (ClueDefinition clue in _case.Clues)
            {
                string finding = ClueText.FindingText(clue, _case);
                if (finding == null) continue;
                checkedFindings++;
                var seen = new System.Text.StringBuilder(ClueText.BaseText(clue, _case));
                foreach (RpgGame.Interaction.InteractableDefinition d in definitions)
                    if (System.Array.IndexOf(d.Clues, clue) >= 0)
                        seen.Append(' ').Append(ClueFacts.Resolve(d.InspectText, _case, d.Clues));
                Assert.That(CaseValidation.FindingRepeats(finding, seen.ToString(), values), Is.Empty,
                    $"'{clue.Id}' finding \"{finding}\" repeats what the player already reads");
            }

            Assert.That(checkedFindings, Is.EqualTo(7), "The clock, the circle's layers, Mira and the dust on Hollen's boots have skill " +
                "findings; #30 adds Medicine on the drops and on Hollen, and Arcane Sense on Mira");
        }

        [Test]
        public void TheCase_HasItsSuspectsMethodsAndEndings()
        {
            Assert.That(_case.Suspects.Select(s => s.Id), Is.EqualTo(new[] { "hollen", "mira", "nobody", "unmet" }));
            Assert.That(_case.MethodQuestions.Select(q => q.Id), Is.EqualTo(new[] { "firing", "school", "target", "cause" }));
            Assert.That(_case.Endings.Select(e => e.Outcome).Distinct(),
                Is.EquivalentTo(new[] { EndingOutcome.Right, EndingOutcome.Partial, EndingOutcome.Wrong }));
        }
    }
}
