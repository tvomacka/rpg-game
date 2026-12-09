using System;
using System.IO;
using NUnit.Framework;
using RpgGame.Investigation;
using RpgGame.Playtest;
using UnityEditor;
using UnityEngine;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The playtest build (#31): the version's one source of truth, the playtest log's format and opt-out, and the
    /// disclaimer, the same on screen and in HOW-TO-PLAY.txt, which gives nothing about the case away.
    /// </summary>
    public class PlaytestBuildTests
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            PlaytestSession.ResetForTests();
            _folder = Path.Combine(Path.GetTempPath(), "rpg-game-playtest-tests-" + Guid.NewGuid().ToString("N"));
            PlaytestSession.FolderOverride = _folder;
        }

        [TearDown]
        public void TearDown()
        {
            PlaytestSession.ResetForTests();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }

        // ---------- version ----------

        private static string VersionFile() => File.ReadAllText(Path.Combine(Application.dataPath, "..", "VERSION")).Trim();

        [Test]
        public void TheVersionFile_HoldsAPlainSemanticVersion_AndProjectSettingsMatchIt()
        {
            string version = VersionFile();
            Assert.That(GameVersion.IsValid(version), Is.True, $"VERSION '{version}' is not major.minor.patch");
            Assert.That(version, Does.Not.Contain("+"), "VERSION holds the plain number; the build adds +commit");
            Assert.That(PlayerSettings.bundleVersion, Is.EqualTo(version),
                "ProjectSettings' bundleVersion must equal VERSION (the build sets it back to VERSION after building)");
        }

        [Test]
        public void TheBuildVersion_IsTheVersionPlusTheShortCommit()
        {
            Assert.That(GameVersion.WithBuild("0.1.0", "abc1234"), Is.EqualTo("0.1.0+abc1234"));
            Assert.That(GameVersion.WithBuild("0.1.0", null), Is.EqualTo("0.1.0"));
            Assert.That(GameVersion.IsValid("0.1.0+abc1234"), Is.True);
            Assert.That(GameVersion.IsValid("0.1.0+abc1234.dirty"), Is.True);
            Assert.That(GameVersion.IsValid("0.1"), Is.False);
            Assert.That(GameVersion.IsValid("v0.1.0"), Is.False);
        }

        /// <summary>Owner, PR #34: the log folder is LocalLow\vomicz\rpg-game\playtest-logs.</summary>
        [Test]
        public void TheLogFolder_IsUnderVomiczRpgGame()
        {
            Assert.That(PlayerSettings.companyName, Is.EqualTo("vomicz"));
            Assert.That(PlayerSettings.productName, Is.EqualTo("rpg-game"));
            Assert.That(PlaytestConsent.FolderForReadme(PlayerSettings.companyName, PlayerSettings.productName),
                Is.EqualTo(@"%USERPROFILE%\AppData\LocalLow\vomicz\rpg-game\playtest-logs"));
        }

        /// <summary>Owner, PR #34: the build starts as a borderless full-screen window at native resolution; Alt+Enter gives a window.</summary>
        [Test]
        public void TheBuild_StartsFullScreenAtNativeResolution()
        {
            Assert.That(PlayerSettings.fullScreenMode, Is.EqualTo(FullScreenMode.FullScreenWindow));
            Assert.That(PlayerSettings.defaultIsNativeResolution, Is.True);
            Assert.That(PlayerSettings.allowFullscreenSwitch, Is.True, "Alt+Enter must still switch to a window");
            Assert.That(PlayerSettings.resizableWindow, Is.True, "The window (after Alt+Enter) can be resized");
        }

        /// <summary>
        /// Text reads the same at any resolution: every canvas scales with the screen from one reference resolution
        /// (checked per canvas in the PlayMode test EveryUiText_UsesTheSharedSize), so the one text size takes the same share
        /// of a 1080p, 1440p or 4K screen.
        /// </summary>
        [TestCase(1920, 1080, 1f)]
        [TestCase(2560, 1440, 1440f / 1080f)]
        [TestCase(3840, 2160, 2f)]
        public void TheSharedTextSize_ScalesWithTheScreen(int width, int height, float expected)
        {
            Vector2 r = UiStyle.ReferenceResolution;
            float m = UiStyle.MatchWidthOrHeight; // CanvasScaler's Scale With Screen Size, "match" in log space
            float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(width / r.x, 2f), Mathf.Log(height / r.y, 2f), m));
            Assert.That(scale, Is.EqualTo(expected).Within(0.001f));
            Assert.That(UiStyle.FontSize * scale / height, Is.EqualTo((float)UiStyle.FontSize / r.y).Within(0.0001f),
                "The text's share of the screen height is the same at every resolution");
        }

        /// <summary>The disclaimer says nothing is sent anywhere: no Unity cloud service may be on.</summary>
        [Test]
        public void NoUnityCloudServiceIsOn()
        {
            string path = Path.Combine(Application.dataPath, "..", "ProjectSettings", "UnityConnectSettings.asset");
            foreach (string line in File.ReadAllLines(path))
            {
                string t = line.Trim();
                foreach (string flag in new[] { "m_Enabled:", "m_EngineDiagnosticsEnabled:", "m_EnableCloudDiagnosticsReporting:" })
                    if (t.StartsWith(flag))
                        Assert.That(t, Is.EqualTo(flag + " 0"), $"UnityConnectSettings: '{t}' must be off (the playtest build sends nothing anywhere)");
            }
        }

        // ---------- the log ----------

        [Test]
        public void TheLog_StartsWithTheVersion_AndTimesEveryLine()
        {
            var start = new DateTime(2026, 12, 6, 14, 0, 0);
            string path = Path.Combine(_folder, PlaytestLog.FileName(start));
            var log = new PlaytestLog(path, "0.1.0+abc1234", start);
            log.Record("Noted", "The rug (rug_askew)", start.AddMinutes(5).AddSeconds(10));
            log.Record("Asked", "Mira: a question\nthat wraps", start.AddHours(1).AddMinutes(2).AddSeconds(3));

            string[] lines = File.ReadAllLines(path);
            Assert.That(Path.GetFileName(path), Is.EqualTo("playtest-log-2026-12-06_14-00-00.txt"));
            Assert.That(lines[0], Does.Contain("version 0.1.0+abc1234"), "The version is at the top");
            Assert.That(lines, Has.Some.EqualTo("14:05:10  +00:05:10  Noted: The rug (rug_askew)"));
            Assert.That(lines, Has.Some.EqualTo("15:02:03  +01:02:03  Asked: Mira: a question that wraps"), "One event, one line");
        }

        [Test]
        public void NothingIsLogged_BeforeTheTesterAnswers_OrWithTheLogOff()
        {
            PlaytestSession.Record("Noted", "before the answer");
            Assert.That(PlaytestSession.Current, Is.Null);
            Assert.That(Directory.Exists(_folder), Is.False, "No file before the tester answers");

            PlaytestSession.Decline();
            PlaytestSession.Record("Noted", "after 'off'");
            Assert.That(PlaytestSession.ConsentAnswered, Is.True);
            Assert.That(PlaytestSession.Current, Is.Null);
            Assert.That(Directory.Exists(_folder), Is.False, "With the log off, no file is made");
        }

        [Test]
        public void WithTheLogOn_EventsGoToANewFileInTheLogFolder()
        {
            PlaytestLog log = PlaytestSession.Begin("0.1.0+test");
            PlaytestSession.Record("Noted", "The rug (rug_askew)");

            Assert.That(log, Is.Not.Null);
            Assert.That(Path.GetDirectoryName(log.Path), Is.EqualTo(_folder));
            string text = File.ReadAllText(log.Path);
            Assert.That(text, Does.StartWith("rpg-game playtest log, version 0.1.0+test"));
            Assert.That(text, Does.Contain("Log started"));
            Assert.That(text, Does.Contain("Noted: The rug (rug_askew)"));
        }

        // ---------- the disclaimer and HOW-TO-PLAY.txt ----------

        [Test]
        public void TheDisclaimer_SaysWhatIsLogged_WhereItIs_ThatNothingIsSent_AndThatSendingItIsUpToTheTester()
        {
            string body = PlaytestConsent.Body(@"C:\some\folder");
            Assert.That(body, Does.Contain(@"C:\some\folder"), "Where the file is");
            foreach (string logged in new[] { "journal", "objects", "talk to", "questions", "present", "final answer", "ending" })
                Assert.That(body, Does.Contain(logged), $"The disclaimer should say it logs: {logged}");
            Assert.That(body, Does.Contain("Nothing is sent anywhere"));
            Assert.That(body, Does.Contain("up to you"));
            Assert.That(body, Does.Contain("on or off"));
        }

        [Test]
        public void HowToPlay_HasTheControls_AndTheDisclaimerWordForWord()
        {
            string text = HowToPlay.Text("0.1.0+abc1234", "SomeCompany", "rpg-game").Replace("\r\n", "\n");
            Assert.That(text, Does.Contain("version 0.1.0+abc1234"));
            foreach (string control in new[] { "Left click", "Click an object", "Mouse wheel", "[J]", "Present", "[Esc]", "[Alt+Enter]", "Quit Game" })
                Assert.That(text, Does.Contain(control), $"HOW-TO-PLAY should explain: {control}");
            string folder = PlaytestConsent.FolderForReadme("SomeCompany", "rpg-game");
            Assert.That(folder, Is.EqualTo(@"%USERPROFILE%\AppData\LocalLow\SomeCompany\rpg-game\playtest-logs"));
            Assert.That(text, Does.Contain(PlaytestConsent.Body(folder)), "The same disclaimer as on the first screen");
        }

        [Test]
        public void HowToPlay_GivesNothingAboutTheCaseAway()
        {
            var caseDef = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            Assert.That(caseDef, Is.Not.Null);
            string text = HowToPlay.Text("0.1.0", "SomeCompany", "rpg-game");
            foreach (SuspectEntry s in caseDef.Suspects)
                if (s.Name.Split(' ').Length == 1) // "Hollen", "Mira"; not "Nobody"-style phrases checked below
                    Assert.That(text, Does.Not.Contain(s.Name), $"HOW-TO-PLAY names {s.Name}");
            foreach (JournalTopic t in caseDef.Topics)
                Assert.That(text, Does.Not.Contain(ClueText.Title(t, caseDef)), $"HOW-TO-PLAY names a journal topic: {t.Title}");
            foreach (EndingEntry e in caseDef.Endings)
                Assert.That(text, Does.Not.Contain(CaseEndings.Title(e, caseDef)), $"HOW-TO-PLAY names an ending: {e.Title}");
            foreach (ClueDefinition c in caseDef.Clues)
                Assert.That(text, Does.Not.Contain(c.Id), $"HOW-TO-PLAY names a clue: {c.Id}");
            foreach (string word in new[] { "Aldric", "chalk", "circle", "Life", "heart", "scroll", "culprit" })
                Assert.That(text, Does.Not.Contain(word), $"HOW-TO-PLAY mentions '{word}'");
        }
    }
}
