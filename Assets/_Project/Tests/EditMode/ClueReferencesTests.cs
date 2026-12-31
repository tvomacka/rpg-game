using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The data names clues by id, as plain text (#52), so a typo compiles and loads. These tests are what catches it: over
    /// the game's real data, every id is a clue of the case, and a wrong one is reported with its file, field and id.
    /// </summary>
    public class ClueReferencesTests
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string ObjectsFolder = "Assets/_Project/Data/Interactables";

        private readonly List<Object> _copies = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _copies) Object.DestroyImmediate(o);
            _copies.Clear();
        }

        [Test]
        public void EveryClueIdInTheGamesData_IsAClueOfTheCase()
        {
            List<InteractableDefinition> objects = Objects();
            Assert.That(objects.Sum(o => o.Clues.Length + o.Actions.Sum(a => a.Clues.Length)), Is.GreaterThan(0), "No object names a clue: nothing was checked");
            List<string> problems = Problems(TheCase(), objects);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        /// <summary>Each field that names clues, with a wrong id put into a copy of the real data.</summary>
        [TestCase("Study_Rug.asset: Clues")]
        [TestCase("Study_Rug.asset: action 'lift', Clues")]
        [TestCase("Clue_HealthyHerbs.asset: RecordedOnlyAfterAnyOf")]
        [TestCase("Clue_ContradictionChalk.asset: SideBySide")]
        [TestCase("FirstCase.asset: topic 'rug', Lines")]
        [TestCase("FirstCase.asset: suspect 'hollen', SupportedBy")]
        [TestCase("FirstCase.asset: answer 'school=life', SupportedBy")]
        public void AWrongClueId_IsReportedWithItsFileAndField(string where)
        {
            CaseDefinition c = CopyOfTheCase();
            InteractableDefinition rug = Copy(Objects().Single(o => o.name == "Study_Rug"));
            IList<string> field = where switch
            {
                "Study_Rug.asset: Clues" => rug.Clues,
                "Study_Rug.asset: action 'lift', Clues" => rug.FindAction("lift").Clues,
                "Clue_HealthyHerbs.asset: RecordedOnlyAfterAnyOf" => c.FindClue("healthy_herbs").RecordedOnlyAfterAnyOf,
                "Clue_ContradictionChalk.asset: SideBySide" => c.FindClue("contradiction_chalk").SideBySide,
                "FirstCase.asset: topic 'rug', Lines" => c.FindTopic("rug").Lines,
                "FirstCase.asset: suspect 'hollen', SupportedBy" => c.FindSuspect("hollen").SupportedBy,
                _ => c.FindQuestion("school").Options.Single(o => o.Id == "life").SupportedBy,
            };
            Assert.That(Problems(c, new[] { rug }), Is.Empty, "Setup: the copy starts correct");
            string right = field[0];

            foreach (string wrong in new[] { "no_such_clue", right + "s", right.ToUpperInvariant(), right + " " })
            {
                field[0] = wrong;
                Assert.That(Problems(c, new[] { rug }), Has.Some.StartsWith(where).And.Some.Contains($"'{wrong}'"));
            }

            field[0] = "";
            Assert.That(Problems(c, new[] { rug }), Has.Some.EqualTo($"{where} has an empty clue id."));
        }

        [Test]
        public void AClueNamedTwiceInOneList_IsReported()
        {
            CaseDefinition c = CopyOfTheCase();
            InteractableDefinition rug = Copy(Objects().Single(o => o.name == "Study_Rug"));
            rug.Clues = new[] { "rug_askew", "rug_askew" };
            Assert.That(Problems(c, new[] { rug }), Is.EqualTo(new[] { "Study_Rug.asset: Clues names clue 'rug_askew' twice." }));
        }

        [Test]
        public void TwoClueFilesWithTheSameId_AreReportedWithBothFiles()
        {
            CaseDefinition c = CopyOfTheCase();
            c.FindClue("rug_askew").Id = "stopped_clock";
            Assert.That(Problems(c, new InteractableDefinition[0]),
                Has.Some.Contains("'stopped_clock'").And.Some.Contains("Clue_StoppedClock.asset and Clue_RugAskew.asset"));
        }

        [Test]
        public void InTheRunningGame_AWrongClueId_IsLoggedAsAnError_AndTheOthersStillCount()
        {
            CaseDefinition c = TheCase();
            LogAssert.Expect(LogType.Error, $"No clue of case '{c.Id}' has the id 'rug_askw'.");
            Assert.That(c.FindClues(new[] { "rug_askw", "chalk_circle" }).Select(x => x.Id), Is.EqualTo(new[] { "chalk_circle" }));
        }

        // ---------- helpers ----------

        /// <summary>The case's own lists are part of its validation; the objects' lists are checked the same way here.</summary>
        private static List<string> Problems(CaseDefinition c, IEnumerable<InteractableDefinition> objects)
        {
            List<string> errors = CaseValidation.Validate(c);
            foreach (InteractableDefinition o in objects)
            {
                CaseValidation.ValidateClueIds(c, o.Clues, $"{o.name}.asset: {nameof(o.Clues)}", errors);
                foreach (ObjectAction a in o.Actions)
                    CaseValidation.ValidateClueIds(c, a.Clues, $"{o.name}.asset: action '{a.Id}', {nameof(a.Clues)}", errors);
            }

            return errors;
        }

        private static CaseDefinition TheCase() => AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);

        private static List<InteractableDefinition> Objects() =>
            AssetDatabase.FindAssets($"t:{nameof(InteractableDefinition)}", new[] { ObjectsFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<InteractableDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToList();

        /// <summary>The case with copies of its clues, so a test can break it without touching the assets.</summary>
        private CaseDefinition CopyOfTheCase()
        {
            CaseDefinition c = Copy(TheCase());
            c.Clues = c.Clues.Select(Copy).ToList();
            return c;
        }

        private T Copy<T>(T asset) where T : Object
        {
            T copy = Object.Instantiate(asset);
            copy.name = asset.name;
            _copies.Add(copy);
            return copy;
        }
    }
}
