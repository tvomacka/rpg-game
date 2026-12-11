using System;
using System.IO;
using NUnit.Framework;
using RpgGame.Editor;
using RpgGame.Investigation;
using RpgGame.Playtest;
using UnityEditor;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// Owner decisions that nothing else checked (#44, rule T3): the demo's starting skills, a fresh folder per build, and
    /// full screen on the first start of each version. The other decisions are checked where their feature is tested.
    /// </summary>
    public class DecisionTests
    {
        private const string PlayerSkillsPath = "Assets/_Project/Data/PlayerSkills.asset";
        private const string ScenePath = "Assets/_Project/Scenes/FirstCase.unity";

        /// <summary>Decision skills-start-trained (PR #34): the tests set skills themselves, so only this sees the asset.</summary>
        [Test]
        public void TheDemo_StartsWithBothSkillsTrained()
        {
            var skills = AssetDatabase.LoadAssetAtPath<PlayerSkillsDefinition>(PlayerSkillsPath);
            Assert.That(skills, Is.Not.Null, PlayerSkillsPath);
            Assert.That(skills.ArcaneSense, Is.GreaterThanOrEqualTo(PlayerSkills.TrainedRank), "Arcane Sense");
            Assert.That(skills.Medicine, Is.GreaterThanOrEqualTo(PlayerSkills.TrainedRank), "Medicine");

            string guid = AssetDatabase.AssetPathToGUID(PlayerSkillsPath);
            Assert.That(File.ReadAllText(ScenePath), Does.Contain($"_skills: {{fileID: 11400000, guid: {guid}"),
                "the scene's CaseRunner uses this asset");
        }

        /// <summary>Decision fresh-build-folder (PR #34): every build gets its own folder, named after the version inside.</summary>
        [Test]
        public void EachBuild_GoesToAFreshStagingFolder_NamedAfterTheVersion()
        {
            const string staging = @"C:\repo\Builds\staging";
            var time = new DateTime(2026, 12, 10, 17, 5, 9);

            string first = BuildScript.StagingPath(staging, "0.1.0", "abc1234", time);
            string later = BuildScript.StagingPath(staging, "0.1.0", "abc1234", time.AddSeconds(1));

            Assert.That(first, Is.EqualTo(Path.Combine(staging, "abc1234-20261210-170509", "rpg-game-0.1.0-win64")));
            Assert.That(later, Is.Not.EqualTo(first), "a build a second later never reuses the folder");
            Assert.That(Path.GetDirectoryName(Path.GetDirectoryName(later)), Is.EqualTo(staging));
            Assert.That(BuildScript.StagingPath(staging, "0.1.0", null, time), Does.Contain("local-20261210-170509"));
        }

        /// <summary>Decision fresh-build-folder (PR #34): a copy of the game someone is playing never blocks a build.</summary>
        [Test]
        public void EarlierStagingFolders_AreRemoved_ExceptOneInUse()
        {
            string staging = Path.Combine(Path.GetTempPath(), "rpg-game-staging-" + Guid.NewGuid().ToString("N"));
            string done = Directory.CreateDirectory(Path.Combine(staging, "old-build")).FullName;
            string playing = Directory.CreateDirectory(Path.Combine(staging, "being-played")).FullName;
            File.WriteAllText(Path.Combine(done, "rpg-game.exe"), "x");
            try
            {
                using (new FileStream(Path.Combine(playing, "rpg-game.exe"), FileMode.Create, FileAccess.Write, FileShare.None))
                    BuildScript.RemoveOldStagingFolders(staging);

                Assert.That(Directory.Exists(done), Is.False, "a folder nothing has open is removed");
                Assert.That(Directory.Exists(playing), Is.True, "a folder in use is kept");
                Assert.DoesNotThrow(() => BuildScript.RemoveOldStagingFolders(Path.Combine(staging, "missing")));
            }
            finally
            {
                Directory.Delete(staging, recursive: true);
            }
        }

        /// <summary>
        /// Decision full-screen-default (PR #34), at runtime: the first start of each version applies it; later starts of
        /// the same version keep the tester's choice; start arguments, the editor and batch mode are left alone.
        /// </summary>
        [Test]
        public void FullScreen_IsAppliedOnTheFirstStartOfEachVersion_Only()
        {
            string[] none = { "rpg-game.exe" };
            Assert.That(DisplayDefaults.ShouldApply(false, false, none, "", "0.1.0"), Is.True, "first start ever");
            Assert.That(DisplayDefaults.ShouldApply(false, false, none, "0.1.0", "0.1.0"), Is.False, "same version again");
            Assert.That(DisplayDefaults.ShouldApply(false, false, none, "0.1.0", "0.1.1"), Is.True, "a new version");

            Assert.That(DisplayDefaults.ShouldApply(false, false, new[] { "rpg-game.exe", "-screen-width", "800" }, "", "0.1.0"),
                Is.False, "start arguments win");
            Assert.That(DisplayDefaults.ShouldApply(false, false, new[] { "rpg-game.exe", "-popupwindow" }, "", "0.1.0"), Is.False);
            Assert.That(DisplayDefaults.ShouldApply(true, false, none, "", "0.1.0"), Is.False, "the editor");
            Assert.That(DisplayDefaults.ShouldApply(false, true, none, "", "0.1.0"), Is.False, "batch mode");
        }
    }
}
