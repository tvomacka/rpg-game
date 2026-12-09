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
                IntroText.WhoYouAreTitle, IntroText.WorldTitle, IntroText.CastingTitle, IntroText.CaseTitle, IntroText.ControlsTitle,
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
        public void Back_GoesToThePreviousScreen_AndDoesNothingOnTheFirst()
        {
            var seq = new IntroSequence(IntroText.Screens);
            Assert.That(seq.IsFirst, Is.True);
            seq.Back();
            Assert.That(seq.Index, Is.EqualTo(0), "Nothing before the first screen");
            seq.Next();
            seq.Next();
            seq.Back();
            Assert.That(seq.Current.Title, Is.EqualTo(IntroText.Screens[1].Title));
            Assert.That(seq.IsDone, Is.False);
            while (!seq.IsDone) seq.Next();
            Assert.That(seq.Outcome, Is.EqualTo("read to the end"), "Going back changes nothing in what the log records");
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
        [TestCase("spell")]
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

        /// <summary>
        /// The rules the Close the case panel asks about are taught in its own words (owner, PR #37): a spell set to go off
        /// on its own, whoever sets it off, a spell through a weakness. The panel's labels must keep using them too.
        /// </summary>
        [TestCase("firing", "set to go off on its own")]
        [TestCase("target", "set it off")]
        [TestCase("cause", "weakness")]
        [TestCase("cause", "spell")]
        public void TheIntro_UsesTheCloseTheCasePanelsWords(string question, string words)
        {
            var caseDef = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            MethodQuestion q = caseDef.MethodQuestions.Single(m => m.Id == question);
            Assert.That(q.Options.Any(o => o.Label.IndexOf(words, StringComparison.OrdinalIgnoreCase) >= 0), Is.True,
                $"The panel's '{question}' options no longer say '{words}'");
            string inIntro = words == "set it off" ? "sets it off" : words;
            Assert.That(AllText(), Does.Contain(inIntro).IgnoreCase, $"The intro doesn't teach '{words}'");
        }

        /// <summary>The player-facing word is "spell" (owner, PR #37): "working" appears in no text the player can see.</summary>
        [Test]
        public void NoPlayerFacingText_SaysWorking()
        {
            var word = new Regex(@"\bworkings?\b", RegexOptions.IgnoreCase);
            var found = new System.Collections.Generic.List<string>();
            void Check(string where, string text)
            {
                if (text != null && word.IsMatch(text)) found.Add($"{where}: {text}");
            }

            foreach (IntroScreen s in IntroText.Screens) Check("intro " + s.Title, s.Title + " " + s.Body);
            Check("credits", GameCredits.Body);
            Check("HOW-TO-PLAY", HowToPlay.Text("0.1.0", "c", "p"));
            string root = Path.Combine(UnityEngine.Application.dataPath, "_Project");
            foreach (string file in Directory.GetFiles(Path.Combine(root, "Dialogue"), "*.yarn"))
                foreach (string line in File.ReadAllLines(file))
                    if (!line.TrimStart().StartsWith("//")) Check(Path.GetFileName(file), line);
            foreach (string file in Directory.GetFiles(Path.Combine(root, "Data"), "*.asset", SearchOption.AllDirectories))
                foreach (string line in File.ReadAllLines(file))
                    Check(Path.GetFileName(file), line); // texts, titles, labels; field names like WorkingId don't match
            Assert.That(found, Is.Empty, "Say \"spell\", not \"working\":\n" + string.Join("\n", found));
        }

        [Test]
        public void TheControlsScreen_IsHowToPlaysControls_WordForWord()
        {
            string controls = IntroText.Screens.Single(s => s.Title == IntroText.ControlsTitle).Body;
            Assert.That(controls, Is.EqualTo(IntroText.ControlsList()));
            Assert.That(HowToPlay.Text("0.1.0", "c", "p").Replace("\r\n", "\n"), Does.Contain(controls));
        }

        [Test]
        public void TheCredits_NameEveryThirdPartyWork_AndAreNotPartOfTheIntro()
        {
            string credits = GameCredits.Body;
            Assert.That(IntroText.Screens.Any(s => s.Title == GameCredits.Title || s.Body.Contains("KayKit")), Is.False,
                "The credits open from the first screen and the ending, not in the intro (owner, PR #37)");
            foreach (string name in new[] { "KayKit", "Kay Lousberg", "CC0", "Noto Sans", "SIL Open Font License", "Yarn Spinner", "MIT" })
                Assert.That(credits, Does.Contain(name));
        }

        /// <summary>
        /// No spoilers and no hints (#36): nothing from the case beyond its premise (Aldric, his study, his sister, the
        /// healer's verdict), and none of the rules players discover for themselves (DESIGN.md §3.7). The general rules the
        /// owner chose (PR #37: set to go off, a target, a weakness, hair or blood) are allowed; this case's details aren't.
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
                "Hollen", "Mira", "maid", "partner", "rug", "heart", "drops", "tonic", "chalk", "circle", "grey", "brush",
                "clock", "herb", "windowsill", "sill", "inkstand", "desk", "kitchen", "shelf", "bread", "dust", "powder",
                "boot", "brazier", "ledger", "debt", "loan", "lender", "guild", "alibi", "bell", "floor", "under", "hidden",
                // the case's method, and rules the screens leave out
                "Mira's scroll", "memory scroll", "Mind scroll", "stepped", "strain", "poison", "layer", "on site",
                "night before", "tier", "fuel", "conduit",
                // the player-facing word is "spell" (owner, PR #37)
                "working",
                // discoverable rules (DESIGN.md §3.7): how far a draw reaches, how fast traces fade
                "how far", "metre", "radius", "spreads", "fade", "a week", "hours", "days",
            };
            foreach (string word in banned)
                Assert.That(Regex.IsMatch(text, @"\b" + Regex.Escape(word), RegexOptions.IgnoreCase), Is.False,
                    $"The intro mentions '{word}'");
        }
    }
}
