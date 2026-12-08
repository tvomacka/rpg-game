using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgGame.Investigation;
using RpgGame.Playtest;
using UnityEditor;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The intro screens (#36): their order, Next and Skip, that the playtest log records how they ended, that they
    /// explain the world's terms used in play, and that they give nothing about the case away beyond its premise.
    /// </summary>
    public class IntroScreensTests
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            PlaytestSession.ResetForTests();
            _folder = Path.Combine(Path.GetTempPath(), "rpg-game-intro-tests-" + Guid.NewGuid().ToString("N"));
            PlaytestSession.FolderOverride = _folder;
        }

        [TearDown]
        public void TearDown()
        {
            PlaytestSession.ResetForTests();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }

        private static string AllText() =>
            string.Join("\n", IntroText.Screens.Select(s => s.Title + "\n" + s.Body));

        // ---------- order, Next and Skip ----------

        [Test]
        public void TheScreens_ComeInTheAgreedOrder()
        {
            Assert.That(IntroText.Screens.Select(s => s.Title), Is.EqualTo(new[]
            {
                IntroText.WhoYouAreTitle, IntroText.WorldTitle, IntroText.CaseTitle, IntroText.ControlsTitle, IntroText.CreditsTitle,
            }));
            foreach (IntroScreen s in IntroText.Screens)
                Assert.That(s.Body, Is.Not.Empty, $"'{s.Title}' has no text");
        }

        [Test]
        public void Next_GoesThroughEveryScreenInOrder_AndEndsOnTheLast()
        {
            var seq = new IntroSequence(IntroText.Screens);
            for (int i = 0; i < IntroText.Screens.Count; i++)
            {
                Assert.That(seq.IsDone, Is.False);
                Assert.That(seq.Current.Title, Is.EqualTo(IntroText.Screens[i].Title));
                Assert.That(seq.PageLabel, Is.EqualTo($"{i + 1} of {IntroText.Screens.Count}"));
                Assert.That(seq.IsLast, Is.EqualTo(i == IntroText.Screens.Count - 1));
                seq.Next();
            }

            Assert.That(seq.IsDone, Is.True);
            Assert.That(seq.Skipped, Is.False);
            Assert.That(seq.Outcome, Is.EqualTo("read to the end"));
        }

        [Test]
        public void Skip_EndsAtOnce_FromAnyScreen()
        {
            var seq = new IntroSequence(IntroText.Screens);
            seq.Next();
            seq.Skip();
            Assert.That(seq.IsDone, Is.True);
            Assert.That(seq.Skipped, Is.True);
            Assert.That(seq.Outcome, Is.EqualTo($"skipped at 2 of {IntroText.Screens.Count} ({IntroText.WorldTitle})"));
            seq.Next();
            seq.Skip();
            Assert.That(seq.Outcome, Does.StartWith("skipped at 2 of"), "Nothing changes once it has ended");
        }

        // ---------- the playtest log ----------

        [Test]
        public void TheLog_RecordsThatTheIntroWasSkipped_AndWhere()
        {
            PlaytestLog log = PlaytestSession.Begin("0.1.0+test");
            var seq = new IntroSequence(IntroText.Screens);
            seq.Skip();
            string[] lines = File.ReadAllLines(log.Path);
            Assert.That(lines.Count(l => l.Contains(IntroText.LogKind + ": ")), Is.EqualTo(1), "One line for the intro");
            Assert.That(lines, Has.Some.EndsWith($"Introduction: skipped at 1 of {IntroText.Screens.Count} ({IntroText.WhoYouAreTitle})"));
        }

        [Test]
        public void TheLog_RecordsThatTheIntroWasReadToTheEnd()
        {
            PlaytestLog log = PlaytestSession.Begin("0.1.0+test");
            var seq = new IntroSequence(IntroText.Screens);
            while (!seq.IsDone) seq.Next();
            string[] lines = File.ReadAllLines(log.Path);
            Assert.That(lines.Count(l => l.Contains(IntroText.LogKind + ": ")), Is.EqualTo(1), "One line for the intro");
            Assert.That(lines, Has.Some.EndsWith("Introduction: read to the end"));
        }

        [Test]
        public void TheDisclaimer_SaysTheLogRecordsTheIntroduction()
        {
            Assert.That(PlaytestConsent.Body("x"), Does.Contain("whether you read the introduction or skipped it"),
                "Everything the log records must be in the disclaimer");
        }

        // ---------- what they say ----------

        /// <summary>Every world term used in play (owner, #36 comment) is explained, in the game's own words.</summary>
        [TestCase("quintessence")]
        [TestCase("working")]
        [TestCase("diagram")]
        [TestCase("draw")]
        [TestCase("trace")]
        [TestCase("aftertrace")]
        [TestCase("school")]
        [TestCase("Life")]
        [TestCase("Mind")]
        [TestCase("Matter")]
        [TestCase("Sight")]
        [TestCase("scroll")]
        [TestCase("Arcane Sense")]
        [TestCase("Medicine")]
        public void TheIntro_ExplainsEveryWorldTermUsedInPlay(string term)
        {
            Assert.That(AllText(), Does.Contain(term));
        }

        [Test]
        public void TheSchools_AreTheOnesTheCloseTheCasePanelOffers()
        {
            var caseDef = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            MethodQuestion school = caseDef.MethodQuestions.Single(q => q.Id == "school");
            foreach (MethodOption o in school.Options.Where(o => o.Id != "none"))
                Assert.That(AllText(), Does.Contain(o.Label), $"The school '{o.Label}' isn't explained");
        }

        [Test]
        public void TheControlsScreen_IsHowToPlaysControls_WordForWord()
        {
            string controls = IntroText.Screens.Single(s => s.Title == IntroText.ControlsTitle).Body;
            Assert.That(controls, Is.EqualTo(IntroText.ControlsList()));
            Assert.That(HowToPlay.Text("0.1.0", "c", "p").Replace("\r\n", "\n"), Does.Contain(controls));
        }

        [Test]
        public void TheCredits_NameEveryThirdPartyWork()
        {
            string credits = IntroText.Screens.Single(s => s.Title == IntroText.CreditsTitle).Body;
            foreach (string name in new[] { "KayKit", "Kay Lousberg", "CC0", "Noto Sans", "SIL Open Font License", "Yarn Spinner", "MIT" })
                Assert.That(credits, Does.Contain(name));
        }

        /// <summary>
        /// No spoilers and no hints (#36): nothing from the case beyond its premise (Aldric, his study, his sister, the
        /// healer's verdict), and none of the rules players discover for themselves (DESIGN.md §3.7) or that this case
        /// turns on.
        /// </summary>
        [Test]
        public void NoScreen_StatesCaseFacts_OrHintsWhereToLook()
        {
            string text = AllText();
            var caseDef = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            Assert.That(caseDef, Is.Not.Null);
            foreach (SuspectEntry s in caseDef.Suspects)
                if (s.Name.Split(' ').Length == 1 && s.Name != "Nobody")
                    Assert.That(text, Does.Not.Contain(s.Name), $"The intro names {s.Name}");
            foreach (JournalTopic t in caseDef.Topics)
                Assert.That(text, Does.Not.Contain(ClueText.Title(t, caseDef)).IgnoreCase, $"The intro names a journal topic: {t.Title}");
            foreach (EndingEntry e in caseDef.Endings)
                Assert.That(text, Does.Not.Contain(CaseEndings.Title(e, caseDef)).IgnoreCase, $"The intro names an ending: {e.Title}");
            foreach (ClueDefinition c in caseDef.Clues)
                Assert.That(text, Does.Not.Contain(c.Id), $"The intro names a clue: {c.Id}");

            string[] banned =
            {
                // people, places and things in the case
                "Hollen", "Mira", "maid", "partner", "rug", "heart", "drops", "tonic", "chalk", "circle", "hair", "brush",
                "clock", "herb", "windowsill", "sill", "inkstand", "desk", "kitchen", "shelf", "bread", "dust", "powder",
                "boot", "brazier", "ledger", "debt", "loan", "lender", "guild", "alibi", "bell",
                // the case's method, and rules it turns on that the screens leave out
                "Mira's scroll", "memory scroll", "Mind scroll", "trigger", "set to go off", "set it off", "target",
                "weak", "poison", "layer", "on site", "night before", "tier", "fuel", "conduit",
                // discoverable rules (DESIGN.md §3.7): how far a draw reaches, how fast traces fade
                "how far", "metre", "radius", "spreads", "fade", "a week", "hours", "days",
            };
            foreach (string word in banned)
                Assert.That(Regex.IsMatch(text, @"\b" + Regex.Escape(word), RegexOptions.IgnoreCase), Is.False,
                    $"The intro mentions '{word}'");
        }
    }
}
