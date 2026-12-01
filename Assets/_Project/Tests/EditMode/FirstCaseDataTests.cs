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

        /// <summary>Every inspectable clue in the plan's case table. Dialogue clues arrive with M4.</summary>
        private static readonly string[] PlanClues =
        {
            "desk_trace", "stopped_clock", "chalk_circle", "circle_two_layers",
            "heart_tonic", "picked_hairbrush", "mouldy_shelf", "brazier_papers",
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

        [Test]
        public void ClueIds_AreUnique() =>
            Assert.That(_case.Clues.Select(c => c.Id), Is.Unique);

        [Test]
        public void OnlyTheTwoLayerReading_IsOptional() =>
            Assert.That(_case.Clues.Where(c => c.Optional).Select(c => c.Id), Is.EqualTo(new[] { "circle_two_layers" }));

        [Test]
        public void TheArcaneSenseChecks_AreOnTheClockAndTheCircle()
        {
            ClueDefinition clock = _case.FindClue("stopped_clock");
            Assert.That(clock.Check.HasCheck && clock.Check.Skill == Skill.ArcaneSense, Is.True);
            Assert.That(clock.CheckText, Does.Contain("seized by a draw, not broken"));
            Assert.That(ClueText.BaseText(clock, _case), Does.Contain("9:40"), "The stop time is in the base text");
            Assert.That(ClueText.FindingText(clock, _case), Does.Not.Contain("9:40"), "...and not repeated by the finding");

            ClueDefinition layers = _case.FindClue("circle_two_layers");
            Assert.That(layers.Check.HasCheck && layers.Check.Skill == Skill.ArcaneSense, Is.True);
            Assert.That(layers.FoundOnlyIfCheckPasses, Is.True, "The older layer is only found with Arcane Sense");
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

            foreach (string id in new[] { "desk_trace", "chalk_circle" })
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
                foreach (ClueObservation o in c.Observations)
                    texts.Add(($"clue '{c.Id}' observation '{o.Id}'", o.Text));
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
        /// Owner's pacing point (PR #20): the trace around the desk builds up one observation per object; healthy
        /// plants alone make no entry; the comparison follows only from both sills.
        /// </summary>
        [Test]
        public void TheTraceAroundTheDesk_BuildsUpFromObservations()
        {
            ClueDefinition trace = _case.FindClue("desk_trace");
            Assert.That(trace.Text, Is.Empty, "The whole picture mustn't come at the first touch");
            Assert.That(trace.Observations.Select(o => o.Id), Is.EqualTo(new[] { "far_sill", "desk_sill", "inkstand", "comparison" }));
            Assert.That(trace.FindObservation("far_sill").RevealsClue, Is.False, "Healthy plants on their own are just plants");
            Assert.That(trace.FindObservation("desk_sill").RevealsClue, Is.True);
            Assert.That(trace.FindObservation("inkstand").RevealsClue, Is.True);
            Assert.That(trace.FindObservation("comparison").Requires, Is.EquivalentTo(new[] { "desk_sill", "far_sill" }));

            var observers = new System.Collections.Generic.Dictionary<string, string>
            {
                ["Study_FarSill"] = "far_sill", ["Study_Plants"] = "desk_sill", ["Study_Desk"] = "inkstand",
            };
            foreach (var (file, observation) in observers.Select(kv => (kv.Key, kv.Value)))
            {
                var d = AssetDatabase.LoadAssetAtPath<RpgGame.Interaction.InteractableDefinition>($"Assets/_Project/Data/Interactables/{file}.asset");
                Assert.That(d.Clues, Has.None.EqualTo(trace), $"{file} must not grant the whole trace clue");
                Assert.That(d.Observations.Length, Is.EqualTo(1), $"{file} should add one observation");
                Assert.That(d.Observations[0].Clue, Is.SameAs(trace));
                Assert.That(d.Observations[0].Observation, Is.EqualTo(observation));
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
                foreach (ObservationRef o in d.Observations) onIt.Add(o.Clue);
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

            Assert.That(checkedFindings, Is.EqualTo(2), "The clock and the circle's layers have skill findings");
        }

        [Test]
        public void TheCase_HasItsSuspectsMethodsAndEndings()
        {
            Assert.That(_case.Suspects.Select(s => s.Id), Is.EquivalentTo(new[] { "hollen", "mira" }));
            Assert.That(_case.Methods.Select(m => m.Id), Does.Contain("triggered_targeted_life"));
            Assert.That(_case.Endings.Select(e => e.Outcome).Distinct(),
                Is.EquivalentTo(new[] { EndingOutcome.Right, EndingOutcome.Partial, EndingOutcome.Wrong }));
        }
    }
}
