using System;
using System.IO;
using NUnit.Framework;
using RpgGame.Investigation;
using RpgGame.Playtest;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The playtest build (#31): the version's one source of truth, the playtest log's format and opt-out, and the
    /// disclaimer, the same on screen and in HOW-TO-PLAY.txt, which gives nothing about the case away. Also where the log
    /// goes (decision: logs-next-to-game, PR #38): the folder choice and its fallback, that choosing makes no folder, that
    /// the first screen names the folder actually used and that no Game Logs folder is made with the log off; and the error
    /// entries (decision: errors-in-log-capped, PR #40): their format, the cap and the counts, the user folder written as
    /// %USERPROFILE%.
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

        /// <summary>Owner, PR #34: the fallback log folder is LocalLow\vomicz\rpg-game\playtest-logs.</summary>
        [Test]
        public void TheFallbackLogFolder_IsUnderVomiczRpgGame()
        {
            Assert.That(PlayerSettings.companyName, Is.EqualTo("vomicz"));
            Assert.That(PlayerSettings.productName, Is.EqualTo("rpg-game"));
            Assert.That(PlaytestConsent.FallbackForReadme(PlayerSettings.companyName, PlayerSettings.productName),
                Is.EqualTo(@"%USERPROFILE%\AppData\LocalLow\vomicz\rpg-game\playtest-logs"));
            Assert.That(PlaytestSession.FallbackFolder, Does.EndWith(Path.Combine("rpg-game", "playtest-logs")));
        }

        // ---------- the Game Logs folder (owner, #8) ----------

        /// <summary>The logs go in "Game Logs" in the game's own folder: next to rpg-game.exe, the parent of its Data folder.</summary>
        [Test]
        public void TheLogFolder_IsGameLogs_NextToTheGame()
        {
            string gameFolder = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Assert.That(PlaytestSession.GameFolder, Is.EqualTo(gameFolder));
            Assert.That(PlaytestSession.GameLogsFolder, Is.EqualTo(Path.Combine(gameFolder, "Game Logs")));
        }

        [Test]
        public void TheFolderChoice_IsGameLogsWhenItCanBeWritten_ElseTheFallbackWithAWarning()
        {
            Assert.That(PlaytestSession.ChooseFolder(@"C:\game\Game Logs", @"C:\fallback", _ => true), Is.EqualTo(@"C:\game\Game Logs"));

            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Can't write the playtest log next to the game"));
            Assert.That(PlaytestSession.ChooseFolder(@"C:\game\Game Logs", @"C:\fallback", _ => false), Is.EqualTo(@"C:\fallback"));
        }

        /// <summary>The check makes nothing: no Game Logs folder until a log is written, and no file left behind.</summary>
        [Test]
        public void CheckingWhetherTheFolderCanBeWritten_LeavesNothingBehind()
        {
            Directory.CreateDirectory(_folder); // the "game folder"
            string gameLogs = Path.Combine(_folder, "Game Logs");
            Assert.That(PlaytestSession.CanWriteTo(gameLogs), Is.True, "A temporary folder can be written");
            Assert.That(Directory.Exists(gameLogs), Is.False, "The check made the folder");
            Assert.That(Directory.GetFileSystemEntries(_folder), Is.Empty, "The check left a file behind");

            Directory.CreateDirectory(gameLogs); // it exists already: checked inside it
            Assert.That(PlaytestSession.CanWriteTo(gameLogs), Is.True);
            Assert.That(Directory.GetFileSystemEntries(gameLogs), Is.Empty, "The check left a file behind");
        }

        [Test]
        public void AFolderThatCantBeMade_CantBeWritten()
        {
            Assert.That(PlaytestSession.CanWriteTo(Path.Combine(_folder, "missing", "Game Logs")), Is.False, "Its parent doesn't exist");
            Directory.CreateDirectory(_folder);
            string file = Path.Combine(_folder, "a-file");
            File.WriteAllText(file, "x");
            Assert.That(PlaytestSession.CanWriteTo(Path.Combine(file, "Game Logs")), Is.False, "Its parent is a file");
        }

        /// <summary>
        /// The first screen names the folder actually used: "the Game Logs folder next to the game" when it is that one, the
        /// full path when it is the fallback (or any other folder).
        /// </summary>
        [Test]
        public void TheFirstScreen_NamesTheFolderActuallyUsed()
        {
            string gameLogs = @"C:\Games\rpg-game-0.1.0-win64\Game Logs";
            Assert.That(PlaytestConsent.WhereItIs(gameLogs, gameLogs), Is.EqualTo("the Game Logs folder next to the game"));
            Assert.That(PlaytestConsent.WhereItIs(gameLogs + @"\", gameLogs), Is.EqualTo(PlaytestConsent.GameLogsDescription));
            const string fallback = @"C:\Users\someone\AppData\LocalLow\vomicz\rpg-game\playtest-logs";
            Assert.That(PlaytestConsent.WhereItIs(fallback, gameLogs), Is.EqualTo(fallback));
            Assert.That(PlaytestConsent.Body(PlaytestConsent.WhereItIs(fallback, gameLogs)), Does.Contain("Where it is: " + fallback));

            // In this run (no test folder): whichever folder was chosen, the text names it.
            PlaytestSession.FolderOverride = null;
            string expected = PlaytestSession.UsesFallback ? PlaytestSession.Folder : PlaytestConsent.GameLogsDescription;
            Assert.That(PlaytestSession.FolderForDisclaimer, Is.EqualTo(expected));
            Assert.That(PlaytestSession.Folder, Is.EqualTo(PlaytestSession.UsesFallback ? PlaytestSession.FallbackFolder : PlaytestSession.GameLogsFolder));
            Assert.That(Directory.Exists(PlaytestSession.GameLogsFolder) && Directory.GetFiles(PlaytestSession.GameLogsFolder).Length > 0,
                Is.False, "Choosing the folder must not write a log");
        }

        /// <summary>With the log off, the Game Logs folder is never made.</summary>
        [Test]
        public void WithTheLogOff_NoGameLogsFolderIsMade()
        {
            PlaytestSession.FolderOverride = Path.Combine(_folder, "Game Logs");
            PlaytestSession.Decline();
            PlaytestSession.Record("Noted", "after 'off'");
            Assert.That(Directory.Exists(PlaytestSession.FolderOverride), Is.False);

            PlaytestSession.ResetForTests();
            PlaytestSession.FolderOverride = Path.Combine(_folder, "Game Logs");
            PlaytestLog log = PlaytestSession.Begin("0.1.0+test");
            Assert.That(log, Is.Not.Null);
            Assert.That(Directory.Exists(PlaytestSession.FolderOverride), Is.True, "Made with the first log");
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
            var log = new PlaytestLog(path, "0.1.0+abc1234", start, language: "cs, female forms");
            log.Record("Noted", "The rug (rug_askew)", start.AddMinutes(5).AddSeconds(10));
            log.Record("Asked", "Mira: a question\nthat wraps", start.AddHours(1).AddMinutes(2).AddSeconds(3));

            string[] lines = File.ReadAllLines(path);
            Assert.That(Path.GetFileName(path), Is.EqualTo("playtest-log-2026-12-06_14-00-00.txt"));
            Assert.That(lines[0], Does.Contain("version 0.1.0+abc1234"), "The version is at the top");
            Assert.That(lines, Has.Some.EqualTo("Language: cs, female forms"), "#43: the language is in the header");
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

        // ---------- errors (owner, PR #40) ----------

        [Test]
        public void AnError_IsItsOwnEntry_WithItsStackTrace_SceneTime_AndVersion_AndTheHeaderNamesUnitysLog()
        {
            PlaytestLog log = PlaytestSession.Begin("0.1.0+test");
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("InvalidOperationException: boom"));
            try
            {
                throw new InvalidOperationException("boom");
            }
            catch (InvalidOperationException e)
            {
                Debug.LogException(e); // what Unity does with an exception nothing caught
            }

            string text = File.ReadAllText(log.Path);
            Assert.That(text, Does.Contain("If the game crashed, Unity's own log of this run is "), "The header names Unity's own log");
            string[] lines = File.ReadAllLines(log.Path);
            int at = Array.FindIndex(lines, l => l.Contains("  Exception: in "));
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "No entry for the exception:\n" + text);
            Assert.That(lines[at], Does.Match(@"^\d\d:\d\d:\d\d  \+\d\d:\d\d:\d\d  Exception: in .* at \d+\.\d s after it loaded, version 0\.1\.0\+test$"),
                "Its first line is timed like any event, with the scene time and the version");
            Assert.That(lines[at + 1], Is.EqualTo("    InvalidOperationException: boom"), "The message, under it");
            Assert.That(lines[at + 2], Does.StartWith("      ").And.Contain(nameof(AnError_IsItsOwnEntry_WithItsStackTrace_SceneTime_AndVersion_AndTheHeaderNamesUnitysLog)),
                "The stack trace, under the message");
        }

        [Test]
        public void ARepeatedError_IsWrittenAtMostTwentyTimes_ThenCounted()
        {
            PlaytestLog log = PlaytestSession.Begin("0.1.0+test");
            DateTime now = DateTime.Now;
            for (int i = 0; i < ErrorRepeats.MaxPerError + 7; i++)
                PlaytestSession.RecordError("Error", "Every frame", "Thing.Update ()", now);
            PlaytestSession.RecordError("Error", "Once", "Other.Start ()", now);
            PlaytestSession.RecordGameClosed();

            string text = File.ReadAllText(log.Path);
            Assert.That(Count(text, "    Every frame"), Is.EqualTo(ErrorRepeats.MaxPerError), "Written more (or less) than the cap");
            Assert.That(Count(text, "is not written again in this run"), Is.EqualTo(1), "The last written one says the rest are counted");
            Assert.That(text, Does.Contain("Error repeated: 7 more times, not written: Every frame"), "The repeats are counted");
            Assert.That(Count(text, "    Once"), Is.EqualTo(1), "Another error is still written");
            Assert.That(text.IndexOf("Error repeated", StringComparison.Ordinal), Is.LessThan(text.IndexOf("Game closed", StringComparison.Ordinal)));
        }

        [Test]
        public void ErrorRepeats_CountInThousands_AndStopAtTheEntryCap()
        {
            var repeats = new ErrorRepeats();
            int written = 0, summaries = 0;
            for (int i = 0; i < ErrorRepeats.MaxPerError + 2 * ErrorRepeats.SummaryEvery; i++)
            {
                ErrorRepeats.Verdict v = repeats.Next("same", "same", out int unwritten);
                if (v is ErrorRepeats.Verdict.Write or ErrorRepeats.Verdict.WriteLast) written++;
                if (v == ErrorRepeats.Verdict.CountAndSummarise)
                {
                    summaries++;
                    Assert.That(unwritten, Is.EqualTo(ErrorRepeats.SummaryEvery));
                }
            }
            Assert.That(written, Is.EqualTo(ErrorRepeats.MaxPerError));
            Assert.That(summaries, Is.EqualTo(2), "A count every thousand repeats, so a long run shows the error went on");
            Assert.That(repeats.TakeUnwrittenCounts(), Is.Empty, "Nothing left to count");

            // However many different errors, no more than MaxEntries entries.
            var many = new ErrorRepeats();
            int entries = 0;
            for (int i = 0; i < ErrorRepeats.MaxEntries * 3; i++)
                if (many.Next("error " + i, "error " + i, out _) is ErrorRepeats.Verdict.Write or ErrorRepeats.Verdict.WriteLast) entries++;
            Assert.That(entries, Is.EqualTo(ErrorRepeats.MaxEntries));
            Assert.That(many.TakeUnwrittenCounts().Count, Is.EqualTo(ErrorRepeats.MaxEntries * 2), "The rest are counted");
        }

        [Test]
        public void TheUserFolder_IsNeverWritten_InPathsOrErrors()
        {
            const string user = @"C:\Users\Tester";
            Assert.That(PlaytestLog.HideUserFolder(@"C:\Users\Tester\AppData\LocalLow\x\Player.log", user),
                Is.EqualTo(@"%USERPROFILE%\AppData\LocalLow\x\Player.log"));
            Assert.That(PlaytestLog.HideUserFolder("Could not open c:/users/tester/a.txt", user), Is.EqualTo("Could not open %USERPROFILE%/a.txt"));
            Assert.That(PlaytestLog.HideUserFolder("nothing here", user), Is.EqualTo("nothing here"));
        }

        private static int Count(string text, string part) => text.Split(new[] { part }, StringSplitOptions.None).Length - 1;

        // ---------- the disclaimer and HOW-TO-PLAY.txt ----------

        [Test]
        public void TheDisclaimer_SaysWhatIsLogged_WhereItIs_ThatNothingIsSent_AndThatSendingItIsUpToTheTester()
        {
            string body = PlaytestConsent.Body(@"C:\some\folder");
            Assert.That(body, Does.Contain(@"C:\some\folder"), "Where the file is");
            foreach (string logged in new[] { "journal", "objects", "talk to", "questions", "present", "final answer", "ending", "error" })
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
            // #8: the usual folder, named as the first screen names it, and where the log goes when that can't be written.
            Assert.That(text, Does.Contain(PlaytestConsent.Body(PlaytestConsent.GameLogsDescription)),
                "The same disclaimer as on the first screen");
            Assert.That(text, Does.Contain("Where it is: the Game Logs folder next to the game"));
            Assert.That(text, Does.Contain(PlaytestConsent.FallbackNote("SomeCompany", "rpg-game")));
            Assert.That(text, Does.Contain(@"%USERPROFILE%\AppData\LocalLow\SomeCompany\rpg-game\playtest-logs"));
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
