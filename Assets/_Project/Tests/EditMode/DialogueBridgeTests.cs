using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Investigation;
using UnityEngine;
using Yarn.Unity;
using Object = UnityEngine.Object;

namespace RpgGame.Tests.EditMode
{
    /// <summary>The Yarn bridge (<see cref="DialogueBridge"/>) on a small hand-made case, without a scene.</summary>
    public class DialogueBridgeTests
    {
        private readonly List<Object> _created = new();
        private CaseDefinition _case;
        private CaseState _state;
        private PlayerSkills _skills;
        private DialogueBridge _bridge;

        [SetUp]
        public void SetUp()
        {
            _case = ScriptableObject.CreateInstance<CaseDefinition>();
            _case.Id = "test_case";
            _created.Add(_case);

            ClueDefinition lostTime = Clue("lost_time", "Lost minutes", "The bell rang {time:last_bell}.");
            lostTime.Facts.Add(new ClueFact { Key = "last_bell", Value = "23:00" });
            lostTime.Check = new SkillCheck(Skill.Medicine);
            lostTime.CheckText = "Signs of a [Mind] working.";
            ClueDefinition tonic = Clue("tonic", "Tonic", "A bottle, {amount} used.");
            tonic.Facts.Add(new ClueFact { Key = "amount", Value = "half" });
            Clue("circle", "Circle", "A chalk circle.");

            _state = new CaseState(_case);
            _skills = new PlayerSkills(arcaneSense: 1, medicine: 0);
            _bridge = new DialogueBridge(_state, _skills);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private ClueDefinition Clue(string id, string title, string text)
        {
            var c = ScriptableObject.CreateInstance<ClueDefinition>();
            c.Id = id;
            c.Text = text;
            _created.Add(c);
            _case.Clues.Add(c);
            _case.Topics.Add(new JournalTopic { Id = id, Title = title, Lines = { c.Id } }); // #29: the title is the topic's
            return c;
        }

        [Test]
        public void AddClue_GrantsTheClueOnce_AndHasClueSeesIt()
        {
            var found = new List<string>();
            _state.OnClueFound += c => found.Add(c.Id);

            Assert.That(_bridge.HasClue("circle"), Is.False);
            _bridge.AddClue("circle");
            _bridge.AddClue("circle");

            Assert.That(_bridge.HasClue("circle"), Is.True);
            Assert.That(found, Is.EqualTo(new[] { "circle" }), "Granted more than once");
        }

        [Test]
        public void UnknownIds_SkillsAndFacts_Throw()
        {
            Assert.Throws<ArgumentException>(() => _bridge.AddClue("no_such_clue"));
            Assert.Throws<ArgumentException>(() => _bridge.HasClue("no_such_clue"));
            Assert.Throws<ArgumentException>(() => _bridge.HasFinding("no_such_clue"));
            Assert.Throws<ArgumentException>(() => _bridge.Finding("no_such_clue"));
            Assert.Throws<ArgumentException>(() => _bridge.Skill("Lockpicking"));
            Assert.Throws<ArgumentException>(() => _bridge.Fact("no_such_fact"));
            Assert.Throws<ArgumentException>(() => _bridge.FactTime("no_such_fact"));
            Assert.Throws<ArgumentException>(() => _bridge.FactTime("amount"), "'half' isn't a time");
        }

        [Test]
        public void Skill_ReadsTheCurrentRank_ByEitherName()
        {
            Assert.That(_bridge.Skill("Arcane Sense"), Is.True);
            Assert.That(_bridge.Skill("ArcaneSense"), Is.True);
            Assert.That(_bridge.Skill("Medicine"), Is.False);
            _skills.Toggle(Skill.Medicine);
            Assert.That(_bridge.Skill("medicine"), Is.True);
        }

        [Test]
        public void Facts_ComeFromTheCaseData_TimesInWords()
        {
            Assert.That(_bridge.Fact("amount"), Is.EqualTo("half"));
            Assert.That(_bridge.Fact("last_bell"), Is.EqualTo("23:00"));
            Assert.That(_bridge.FactTime("last_bell"), Is.EqualTo("eleven o'clock"));
        }

        /// <summary>Owner rule: a failed check shows and records nothing; a later attempt with the skill reveals it.</summary>
        [Test]
        public void AddClue_WithoutTheSkill_RecordsNoFinding_AndFindingIsEmpty()
        {
            Assert.That(_bridge.AddClue("lost_time"), Is.False);
            Assert.That(_bridge.HasClue("lost_time"), Is.True);
            Assert.That(_bridge.HasFinding("lost_time"), Is.False);
            Assert.That(_bridge.Finding("lost_time"), Is.Empty);

            _skills.Toggle(Skill.Medicine);
            Assert.That(_bridge.HasFinding("lost_time"), Is.False, "Training the skill alone mustn't record anything");
            Assert.That(_bridge.AddClue("lost_time"), Is.True, "Meeting the clue again with the skill reveals it");
            Assert.That(_bridge.HasFinding("lost_time"), Is.True);
        }

        /// <summary>The same path as inspection: with the skill, the first meeting is one new clue with its finding.</summary>
        [Test]
        public void AddClue_WithTheSkill_IsOneNewClueWithItsFinding_KeptWhenTheSkillGoes()
        {
            var found = new List<string>();
            var updated = new List<string>();
            _state.OnClueFound += c => found.Add(c.Id);
            _state.OnClueUpdated += c => updated.Add(c.Id);
            _skills.Toggle(Skill.Medicine);

            Assert.That(_bridge.AddClue("lost_time"), Is.True);
            Assert.That(found, Is.EqualTo(new[] { "lost_time" }));
            Assert.That(updated, Is.Empty, "Not 'new' then 'updated'");

            _skills.Toggle(Skill.Medicine);
            _bridge.AddClue("lost_time");
            Assert.That(_bridge.HasFinding("lost_time"), Is.True, "A recorded finding stays");
            Assert.That(found.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// What dialogue shows is exactly the journal's finding line. Yarn parses markup after inserting values, so the
        /// bridge escapes brackets; parsing its output must give back the journal text unchanged.
        /// </summary>
        [Test]
        public void Finding_ParsesBackToExactlyTheJournalLine()
        {
            _skills.Toggle(Skill.Medicine);
            _bridge.AddClue("lost_time");
            ClueDefinition clue = _case.FindClue("lost_time");
            string journalLine = ClueText.Finding(clue, _case);
            Assert.That(journalLine, Is.EqualTo("[Medicine] Signs of a [Mind] working."));

            string shown = ParseYarnLine("{0}", _bridge.Finding("lost_time"));
            Assert.That(shown, Is.EqualTo(journalLine));
            Assert.That(ClueText.Journal(clue, _state), Does.EndWith("\n" + shown));
        }

        [Test]
        public void EscapeMarkup_SurvivesYarnParsing()
        {
            const string text = "[a] b, c [/d] [Medicine] e";
            Assert.That(ParseYarnLine("{0}", DialogueBridge.EscapeMarkup(text)), Is.EqualTo(text));
        }

        [Test]
        public void Register_AddsTheCommandAndEveryFunction()
        {
            var registry = new RecordingRegistration();
            _bridge.Register(registry);

            Assert.That(registry.Commands.Keys, Is.EquivalentTo(new[] { DialogueBridge.AddClueCommand }));
            Assert.That(registry.Functions.Keys, Is.EquivalentTo(DialogueBridge.FunctionNames));

            // The registered delegates are the bridge's own behaviour.
            registry.Commands["add_clue"].DynamicInvoke("circle");
            Assert.That(registry.Functions["has_clue"].DynamicInvoke("circle"), Is.True);
            Assert.That(registry.Functions["fact_time"].DynamicInvoke("last_bell"), Is.EqualTo("eleven o'clock"));
            Assert.That(registry.Functions["skill"].DynamicInvoke("Medicine"), Is.False);
        }

        private static string ParseYarnLine(string template, params string[] substitutions) =>
            new Yarn.Markup.LineParser().ParseString(Yarn.Markup.LineParser.ExpandSubstitutions(template, substitutions), "en").Text;

        private sealed class RecordingRegistration : IActionRegistration
        {
            public readonly Dictionary<string, Delegate> Commands = new();
            public readonly Dictionary<string, Delegate> Functions = new();
            public void AddCommandHandler(string commandName, Delegate handler) => Commands[commandName] = handler;
            public void AddCommandHandler(string commandName, MethodInfo methodInfo) => throw new NotSupportedException();
            public void RemoveCommandHandler(string commandName) => Commands.Remove(commandName);
            public void AddFunction(string name, Delegate implementation) => Functions[name] = implementation;
            public void RemoveFunction(string name) => Functions.Remove(name);
        }
    }
}
