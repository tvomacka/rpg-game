using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgGame.Investigation;
using UnityEditor;
using UnityEngine;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// Closing the case (M5): every answer the panel allows leads to exactly one ending, the endings match the plan, the
    /// choices never depend on what was found and don't give the answer away, and the ending texts quote facts from the
    /// data instead of retyping them.
    /// </summary>
    public class CaseEndingsTests
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private CaseDefinition _case;

        [SetUp]
        public void SetUp()
        {
            _case = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            Assert.That(_case, Is.Not.Null, $"No case at {CasePath}");
        }

        private EndingEntry EndingOf(string culprit, string firing, string school, string target, string cause)
        {
            var a = new CaseAnswer(_case);
            a.SetCulprit(culprit);
            a.Choose("firing", firing);
            a.Choose("school", school);
            a.Choose("target", target);
            a.Choose("cause", cause);
            Assert.That(a.IsComplete, Is.True);
            return a.Ending;
        }

        private IEnumerable<CaseAnswer> Answers(System.Func<CaseAnswer, bool> where) => CaseEndings.AllAnswers(_case).Where(where);

        [Test]
        public void EveryCombinationOfCulpritAndMethod_MapsToExactlyOneEnding()
        {
            int expected = _case.Suspects.Count * _case.MethodQuestions.Aggregate(1, (n, q) => n * q.Options.Count);
            List<CaseAnswer> all = CaseEndings.AllAnswers(_case).ToList();
            Assert.That(all.Count, Is.EqualTo(expected), "Not every combination was walked");
            Assert.That(expected, Is.EqualTo(4 * 3 * 5 * 3 * 3));

            var seen = new HashSet<string>();
            foreach (CaseAnswer a in all)
            {
                Assert.That(seen.Add(string.Join("|", a.Describe())), Is.True, "The same answer twice");
                EndingRule rule = CaseEndings.Match(_case, a.Culprit, a.Choices);
                Assert.That(rule, Is.Not.Null, $"No ending for {string.Join(", ", a.Describe())}");
                EndingEntry e = a.Ending;
                Assert.That(e, Is.Not.Null, $"Rule names a missing ending for {string.Join(", ", a.Describe())}");
                Assert.That(_case.Endings.Count(x => x.Id == e.Id), Is.EqualTo(1), $"Ending id '{e.Id}' isn't unique");
                Assert.That(CaseEndings.Resolve(_case, a.Culprit, a.Choices), Is.SameAs(e), "The lookup isn't stable");
            }

            Assert.That(CaseEndings.Validate(_case), Is.Empty);
        }

        [Test]
        public void TheRightAnswer_MapsToRight_AndNothingElseDoes()
        {
            EndingEntry right = EndingOf("hollen", "triggered", "life", "aldric", "weakness");
            Assert.That(right.Id, Is.EqualTo("right"));
            Assert.That(right.Outcome, Is.EqualTo(EndingOutcome.Right));
            Assert.That(Answers(a => a.Ending.Outcome == EndingOutcome.Right).Count(), Is.EqualTo(1),
                "Only the one right answer may reach the right ending");
        }

        /// <summary>The plan's endings, each distinct: partial (two kinds) and wrong (four kinds).</summary>
        [Test]
        public void TheOtherAnswers_ReachTheirOwnEndings()
        {
            // Partial: a method that needed Hollen present (his alibi breaks it in court).
            foreach (CaseAnswer a in Answers(a => a.Culprit == "hollen" && a.Choice("firing") == "present"))
                Assert.That(a.Ending.Id, Is.EqualTo("partial_alibi"), string.Join(", ", a.Describe()));
            // Partial: the right firing, but the wrong school, target or cause.
            foreach (CaseAnswer a in Answers(a => a.Culprit == "hollen" && a.Choice("firing") == "triggered" && a.Ending.Id != "right"))
                Assert.That(a.Ending.Id, Is.EqualTo("partial_method"), string.Join(", ", a.Describe()));
            Assert.That(EndingOf("hollen", "triggered", "mind", "aldric", "weakness").Id, Is.EqualTo("partial_method"), "Wrong school");
            Assert.That(EndingOf("hollen", "triggered", "life", "whoever", "weakness").Id, Is.EqualTo("partial_method"), "Wrong target");

            // Wrong: Mira (she was used), natural death, someone never met, Hollen with no magic.
            foreach (CaseAnswer a in Answers(a => a.Culprit == "mira"))
                Assert.That(a.Ending.Id, Is.EqualTo("wrong_mira"));
            foreach (CaseAnswer a in Answers(a => a.Culprit == "nobody"))
                Assert.That(a.Ending.Id, Is.EqualTo("wrong_natural"));
            foreach (CaseAnswer a in Answers(a => a.Culprit == "unmet"))
                Assert.That(a.Ending.Id, Is.EqualTo("wrong_unmet"));
            foreach (CaseAnswer a in Answers(a => a.Choice("firing") == "no_magic"))
                Assert.That(a.Ending.Outcome, Is.EqualTo(EndingOutcome.Wrong), $"'No magic' must be wrong: {string.Join(", ", a.Describe())}");
            Assert.That(EndingOf("hollen", "no_magic", "none", "no_one", "natural").Id, Is.EqualTo("wrong_no_magic"));

            var reached = CaseEndings.AllAnswers(_case).Select(a => a.Ending.Id).Distinct().ToList();
            Assert.That(reached, Is.EquivalentTo(new[]
                { "right", "partial_alibi", "partial_method", "wrong_mira", "wrong_natural", "wrong_unmet", "wrong_no_magic" }));
            Assert.That(_case.Endings.Select(e => e.Text).Distinct().Count(), Is.EqualTo(_case.Endings.Count), "Endings must be distinct");
        }

        /// <summary>
        /// Owner rule: the panel must not give the answer away. Its lists come from the case definition alone; finding
        /// every clue changes nothing, and every option can be picked from the very start.
        /// </summary>
        [Test]
        public void TheChoices_NeverDependOnCaseProgress()
        {
            List<string> Lists(CaseState state)
            {
                var answer = new CaseAnswer(state.Definition);
                var lines = new List<string> { answer.Definition.CulpritPrompt };
                lines.AddRange(answer.Definition.Suspects.Select(s => s.Id + ":" + s.Name));
                foreach (MethodQuestion q in answer.Definition.MethodQuestions)
                    lines.AddRange(q.Options.Select(o => q.Id + "/" + o.Id + ":" + o.Label));
                return lines;
            }

            var fresh = new CaseState(_case);
            List<string> atStart = Lists(fresh);
            var skills = new PlayerSkills();
            skills.Toggle(Skill.ArcaneSense);
            skills.Toggle(Skill.Medicine);
            var solved = new CaseState(_case);
            for (int pass = 0; pass < 3; pass++) // contradictions need both sides first
                foreach (ClueDefinition c in _case.Clues) solved.Notice(c, skills);
            Assert.That(solved.FoundClues.Count, Is.EqualTo(_case.Clues.Count), "Setup: every clue should be found");
            Assert.That(Lists(solved), Is.EqualTo(atStart), "The lists changed with case progress");

            // Every option is there from the start: a fresh case accepts every one.
            var answer = new CaseAnswer(fresh.Definition);
            foreach (SuspectEntry s in _case.Suspects) Assert.DoesNotThrow(() => answer.SetCulprit(s.Id));
            foreach (MethodQuestion q in _case.MethodQuestions)
                foreach (MethodOption o in q.Options)
                    Assert.DoesNotThrow(() => answer.Choose(q.Id, o.Id));

            Assert.That(_case.Suspects.Select(s => s.Name), Is.EqualTo(new[] { "Hollen", "Mira", "Nobody", "Someone I haven't met" }));
        }

        /// <summary>
        /// The method is built from independent parts, each with every option the plan names, so no whole method can be
        /// recognised: no label is an account of its own, and no part is a near-copy of the right answer.
        /// </summary>
        [Test]
        public void TheMethod_IsBuiltFromIndependentParts_ThatDontGiveItAway()
        {
            string[] Options(string q) => _case.FindQuestion(q).Options.Select(o => o.Id).ToArray();
            Assert.That(Options("firing"), Is.EquivalentTo(new[] { "present", "triggered", "no_magic" }));
            Assert.That(Options("school"), Is.EquivalentTo(new[] { "life", "mind", "matter", "sight", "none" }));
            Assert.That(Options("target"), Is.EquivalentTo(new[] { "aldric", "whoever", "no_one" }));
            Assert.That(Options("cause"), Is.EquivalentTo(new[] { "working_alone", "weakness", "natural" }));

            foreach (MethodQuestion q in _case.MethodQuestions)
                foreach (MethodOption o in q.Options)
                {
                    Assert.That(o.Label.Split(' ').Length, Is.LessThanOrEqualTo(10), $"'{o.Label}' is too much of an account on its own");
                    Assert.That(o.Label, Does.Not.Contain("circle").IgnoreCase.And.Not.Contain("heart").IgnoreCase.And.Not.Contain("rug").IgnoreCase,
                        $"'{o.Label}' names something from the case");
                }
        }

        /// <summary>Facts from the data: ending texts insert names' facts, times and amounts as placeholders; times come out in words.</summary>
        [Test]
        public void EndingTexts_ContainNoRetypedFacts()
        {
            var values = ClueFacts.AllValues(_case).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().ToList();
            Assert.That(values, Is.Not.Empty);
            foreach (EndingEntry e in _case.Endings)
            {
                foreach (string raw in new[] { e.Title, e.Text })
                {
                    string literal = Regex.Replace(raw, @"\{[^}]*\}", " ");
                    Assert.That(literal, Does.Not.Match(@"\d"), $"'{e.Id}' types a number or a time");
                    foreach (string v in values)
                        Assert.That(Regex.IsMatch(literal, @"(?<![A-Za-z])" + Regex.Escape(v) + @"(?![A-Za-z])", RegexOptions.IgnoreCase), Is.False,
                            $"'{e.Id}' retypes the value \"{v}\" instead of quoting it");
                }

                string text = CaseEndings.Text(e, _case);
                Assert.That(CaseValidation.Unresolved(text), Is.Null, $"'{e.Id}' leaves a placeholder");
                Assert.That(text, Does.Not.Match(@"\d"), $"'{e.Id}' shows a number: times are in words");
                int sentences = Regex.Matches(text, @"[.!?](\s|$)").Count;
                Assert.That(sentences, Is.InRange(3, 6), $"'{e.Id}' should be a short scene of 3–6 sentences, has {sentences}");
            }

            Assert.That(CaseEndings.Text(_case.FindEnding("right"), _case), Does.Contain(ClueFacts.Resolve("{time:stopped_at}", _case)));
            Assert.That(CaseEndings.Text(_case.FindEnding("right"), _case), Does.Contain("mage").And.Contain("lender"),
                "The right ending says the mage and the lender are still out there");
        }

        [Test]
        public void AnIncompleteAnswer_HasNoEnding_AndUnknownIdsThrow()
        {
            var a = new CaseAnswer(_case);
            Assert.That(a.IsComplete, Is.False);
            Assert.That(a.Ending, Is.Null);
            a.SetCulprit("hollen");
            a.Choose("firing", "triggered");
            Assert.That(a.Ending, Is.Null, "Half an answer leads nowhere yet");
            Assert.Throws<System.ArgumentException>(() => a.SetCulprit("aldric"));
            Assert.Throws<System.ArgumentException>(() => a.Choose("firing", "scroll"));
            Assert.Throws<System.ArgumentException>(() => a.Choose("weather", "rain"));
            a.Choose("firing", null);
            Assert.That(a.Choice("firing"), Is.Null);
            Assert.That(DebugCaseSection.Describe(a), Does.Contain("not every part picked"));

            a.Clear();
            foreach ((string q, string o) in new[] { ("firing", "triggered"), ("school", "life"), ("target", "aldric"), ("cause", "weakness") })
                a.Choose(q, o);
            a.SetCulprit("hollen");
            Assert.That(DebugCaseSection.Describe(a), Does.Contain("Hollen").And.Contain("→ ending: right (Right)"));
        }

        [Test]
        public void Validation_CatchesAnAnswerWithNoEnding_AndUnknownIds()
        {
            CaseDefinition copy = Object.Instantiate(_case);
            try
            {
                copy.EndingRules.RemoveAt(copy.EndingRules.Count - 1); // Hollen + triggered, not right: now uncovered
                Assert.That(CaseEndings.Validate(copy), Has.Some.Contains("no rule covers"));
                Assert.That(CaseEndings.Validate(copy), Has.Some.Contains("partial_method"), "An ending nothing reaches");

                copy.EndingRules.Add(new EndingRule { Ending = "nowhere", Culprits = { "ghost" },
                    Conditions = { new RuleCondition { Question = "firing", AnyOf = { "scroll" } } } });
                List<string> errors = CaseEndings.Validate(copy);
                Assert.That(errors, Has.Some.Contains("unknown ending 'nowhere'"));
                Assert.That(errors, Has.Some.Contains("unknown culprit 'ghost'"));
                Assert.That(errors, Has.Some.Contains("'scroll' isn't an option of 'firing'"));
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }
    }
}
