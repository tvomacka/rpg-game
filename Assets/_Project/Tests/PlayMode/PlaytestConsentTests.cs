using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgGame.Investigation;
using RpgGame.Localization;
using RpgGame.Playtest;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// The playtest build's first screen (#31): not in the editor unless asked for; when shown, it has the version and
    /// the disclaimer with the real folder, keeps the game's keys off until answered, and its two answers either start a
    /// log that records what happens or record nothing at all. Also the intro screens in the scene, and the credits from the
    /// first screen and the ending (decision: credits-from-first-screen-and-ending, PR #37).
    /// </summary>
    public class PlaytestConsentTests
    {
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
            PlaytestConsentUi.ShowInEditor = false;
            PlaytestSession.ResetForTests();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }

        private static PlaytestConsentUi Consent()
        {
            var ui = UnityEngine.Object.FindAnyObjectByType<PlaytestConsentUi>(FindObjectsInactive.Include);
            Assert.That(ui, Is.Not.Null, "The scene has no playtest first screen");
            return ui;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator InTheEditor_TheFirstScreenStaysHidden_AndNothingIsLogged()
        {
            yield return FirstCaseMovementTests.LoadScene();
            Assert.That(Consent().IsShown, Is.False, "The first screen is for built games; editor play goes straight in");
            Assert.That(PlaytestSession.Current, Is.Null);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator TheFirstScreen_ShowsTheVersionAndTheDisclaimer_AndKeepsTheGameKeysOff()
        {
            PlaytestConsentUi.ShowInEditor = true;
            yield return FirstCaseMovementTests.LoadScene();
            yield return null; // Start
            PlaytestConsentUi ui = Consent();
            Assert.That(ui.IsShown, Is.True);
            Assert.That(ui.VersionText, Is.EqualTo(GameVersion.Label));
            Assert.That(ui.BodyText, Is.EqualTo(PlaytestConsent.Body(_folder)), "The disclaimer, with the real folder");
            Assert.That(ui.LogOnButton.GetComponentInChildren<Text>().text, Is.EqualTo(GameText.Get("first.log_on")));
            Assert.That(ui.LogOffButton.GetComponentInChildren<Text>().text, Is.EqualTo(GameText.Get("first.log_off")));
            foreach (Text t in ui.GetComponentsInChildren<Text>(true))
                Assert.That(t.fontSize, Is.EqualTo(UiStyle.FontSize), $"'{t.name}' isn't the shared size");

            InputActionAsset actions = ui.GetType()
                .GetField("_actions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.GetValue(ui) as InputActionAsset;
            Assert.That(actions, Is.Not.Null, "The first screen needs the input actions to pause the game's keys");
            InputAction journal = actions.FindAction(JournalUi.JournalActionPath);
            Assert.That(journal.enabled, Is.False, "J shouldn't open the journal behind the first screen");

            ui.LogOffButton.onClick.Invoke();
            Assert.That(ui.IsShown, Is.False);
            Assert.That(ui.Intro.IsShown, Is.True, "The intro screens come next (#36)");
            Assert.That(journal.enabled, Is.False, "J stays off behind the intro screens too");
            ui.Intro.SkipButton.onClick.Invoke();
            Assert.That(ui.Intro.IsShown, Is.False);
            Assert.That(journal.enabled, Is.True, "The game's keys are back once the intro ends");
        }

        // ---------- the intro screens (#36) ----------

        [UnityTest, Timeout(30000)]
        public IEnumerator TheIntroScreens_FollowTheFirstScreen_InOrder_WithNextAndBegin()
        {
            PlaytestConsentUi.ShowInEditor = true;
            yield return FirstCaseMovementTests.LoadScene();
            yield return null;
            PlaytestConsentUi consent = Consent();
            Assert.That(consent.Intro, Is.Not.Null, "The first screen has no intro screens to hand over to");
            Assert.That(consent.Intro.IsShown, Is.False, "Not before the tester answers");
            consent.LogOffButton.onClick.Invoke();

            IntroScreensUi intro = consent.Intro;
            Text nextLabel = intro.NextButton.GetComponentInChildren<Text>();
            for (int i = 0; i < IntroText.Screens.Count; i++)
            {
                yield return null;
                bool last = i == IntroText.Screens.Count - 1;
                Assert.That(intro.IsShown, Is.True);
                Assert.That(intro.TitleText, Is.EqualTo(IntroText.Screens[i].Title));
                Assert.That(intro.BodyText, Is.EqualTo(IntroText.Screens[i].Body));
                Assert.That(intro.PageText, Is.EqualTo($"{i + 1} of {IntroText.Screens.Count}"));
                Assert.That(nextLabel.text, Is.EqualTo(last ? IntroText.LastLabel : IntroText.NextLabel));
                Assert.That(intro.SkipButton.gameObject.activeSelf, Is.EqualTo(!last), "Skip shows on every screen but the last");
                Assert.That(intro.BackButton.gameObject.activeSelf, Is.EqualTo(i > 0), "Back shows on every screen but the first");
                if (i > 0)
                {
                    intro.BackButton.onClick.Invoke();
                    Assert.That(intro.TitleText, Is.EqualTo(IntroText.Screens[i - 1].Title), "Back returns to the previous screen");
                    intro.NextButton.onClick.Invoke();
                    Assert.That(intro.TitleText, Is.EqualTo(IntroText.Screens[i].Title));
                }
                foreach (Text t in intro.GetComponentsInChildren<Text>(false))
                    Assert.That(t.fontSize, Is.EqualTo(UiStyle.FontSize), $"'{t.name}' isn't the shared size");
                bool controls = IntroText.Screens[i].Controls != null;
                Assert.That(intro.ControlsShown, Is.EqualTo(controls), "The controls grid shows on the controls screen only");
                if (controls) AssertControlsGrid(intro);
                intro.NextButton.onClick.Invoke();
            }

            Assert.That(intro.IsShown, Is.False, "Begin on the last screen starts the game");
            Assert.That(intro.Sequence.Skipped, Is.False);
        }

        /// <summary>
        /// Owner, PR #37: the headings, then every control as a row (label, what it does) in order; keys bold in the key
        /// colour, so they never look like the plain [Arcane Sense] / [Medicine] skill tags; other labels bold in the text
        /// colour; all at the shared size.
        /// </summary>
        private static void AssertControlsGrid(IntroScreensUi intro)
        {
            var expected = new System.Collections.Generic.List<string>();
            foreach (ControlSection s in IntroText.ControlSections)
            {
                expected.Add(s.Heading);
                foreach (ControlLine l in s.Lines)
                {
                    expected.Add(l.Label);
                    expected.Add(l.Does);
                }
            }

            Text[] texts = intro.ControlTexts.ToArray();
            Assert.That(texts.Select(t => t.text), Is.EqualTo(expected));
            foreach (ControlSection s in IntroText.ControlSections)
            foreach (ControlLine l in s.Lines)
            {
                Text key = texts.First(t => t.text == l.Label && t.name == "Key");
                Assert.That(key.fontStyle, Is.EqualTo(FontStyle.Bold), l.Label);
                Assert.That(key.color == UiStyle.KeyColor, Is.EqualTo(l.IsKey), $"'{l.Label}': only keys are in the key colour");
                Assert.That(key.fontSize, Is.EqualTo(UiStyle.FontSize));
            }
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator WithTheLogOn_TheLogRecordsThatTheIntroWasSkipped()
        {
            PlaytestConsentUi.ShowInEditor = true;
            yield return FirstCaseMovementTests.LoadScene();
            yield return null;
            Consent().LogOnButton.onClick.Invoke();
            IntroScreensUi intro = Consent().Intro;
            intro.NextButton.onClick.Invoke();
            intro.SkipButton.onClick.Invoke();
            Assert.That(intro.IsShown, Is.False);

            string[] lines = File.ReadAllLines(PlaytestSession.Current.Path);
            Assert.That(lines.Any(l => l.EndsWith($"Introduction: skipped at 2 of {IntroText.Screens.Count} ({IntroText.WorldTitle})")),
                Is.True, "The log says the intro was skipped, and where:\n" + string.Join("\n", lines));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator WithTheLogOn_TheLogRecordsThatTheIntroWasRead()
        {
            PlaytestConsentUi.ShowInEditor = true;
            yield return FirstCaseMovementTests.LoadScene();
            yield return null;
            Consent().LogOnButton.onClick.Invoke();
            IntroScreensUi intro = Consent().Intro;
            for (int i = 0; i < IntroText.Screens.Count; i++) intro.NextButton.onClick.Invoke();
            Assert.That(intro.IsShown, Is.False);

            string[] lines = File.ReadAllLines(PlaytestSession.Current.Path);
            Assert.That(lines.Any(l => l.EndsWith("Introduction: read to the end")), Is.True, string.Join("\n", lines));
        }

        // ---------- the credits (owner, PR #37) ----------

        private static void AssertCreditsShown(CreditsUi credits)
        {
            Assert.That(credits.IsShown, Is.True);
            Assert.That(credits.TitleText, Is.EqualTo(GameCredits.Title));
            Assert.That(credits.BodyText, Is.EqualTo(GameCredits.Body));
            foreach (Text t in credits.GetComponentsInChildren<Text>(false))
                Assert.That(t.fontSize, Is.EqualTo(UiStyle.FontSize), $"'{t.name}' isn't the shared size");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator TheFirstScreen_OpensTheCredits_AndBackReturnsToIt()
        {
            PlaytestConsentUi.ShowInEditor = true;
            yield return FirstCaseMovementTests.LoadScene();
            yield return null;
            PlaytestConsentUi consent = Consent();
            Assert.That(consent.CreditsButton.GetComponentInChildren<Text>().text, Is.EqualTo(GameText.Get("credits.open")));
            consent.CreditsButton.onClick.Invoke();
            AssertCreditsShown(consent.Credits);
            Assert.That(consent.IsShown, Is.False, "One window at a time: the first screen hides under the credits");
            Assert.That(PlaytestSession.ConsentAnswered, Is.False, "Opening the credits answers nothing");

            consent.Credits.BackButton.onClick.Invoke();
            Assert.That(consent.Credits.IsShown, Is.False);
            Assert.That(consent.IsShown, Is.True, "Back returns to the first screen");
            Assert.That(consent.Intro.IsShown, Is.False);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator TheEnding_OpensTheCredits_AndBackReturnsToIt()
        {
            yield return FirstCaseMovementTests.LoadScene();
            var close = UnityEngine.Object.FindAnyObjectByType<CloseCaseUi>(FindObjectsInactive.Include);
            close.Open();
            close.Answer.SetCulprit("nobody");
            close.Answer.Choose("firing", "no_magic");
            close.Answer.Choose("school", "none");
            close.Answer.Choose("target", "no_one");
            close.Answer.Choose("cause", "natural");
            close.AskToConfirm();
            close.Confirm();
            Assert.That(close.IsEndingShown, Is.True);

            close.EndingCreditsButton.onClick.Invoke();
            AssertCreditsShown(close.Credits);
            Assert.That(close.IsEndingShown, Is.False, "One window at a time: the ending hides under the credits");
            close.Credits.BackButton.onClick.Invoke();
            Assert.That(close.Credits.IsShown, Is.False);
            Assert.That(close.IsEndingShown, Is.True, "Back returns to the ending");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator InTheEditor_NoIntroScreensShow()
        {
            yield return FirstCaseMovementTests.LoadScene();
            yield return null;
            Assert.That(Consent().Intro.IsShown, Is.False, "Like the first screen, the intro is for built games");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator WithTheLogOff_NoFileIsMade()
        {
            PlaytestConsentUi.ShowInEditor = true;
            yield return FirstCaseMovementTests.LoadScene();
            yield return null;
            Assert.That(Consent().IsShown, Is.True);
            Consent().LogOffButton.onClick.Invoke();

            var runner = UnityEngine.Object.FindAnyObjectByType<CaseRunner>();
            runner.Notice(runner.Definition.FindClue("stopped_clock"));
            Assert.That(PlaytestSession.Current, Is.Null);
            Assert.That(Directory.Exists(_folder), Is.False, "Nothing may be written with the log off");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator WithTheLogOn_TheLogRecordsNotesTheFinalAnswerAndTheEnding()
        {
            PlaytestConsentUi.ShowInEditor = true;
            yield return FirstCaseMovementTests.LoadScene();
            yield return null;
            Assert.That(Consent().IsShown, Is.True);
            Consent().LogOnButton.onClick.Invoke();
            Assert.That(PlaytestSession.Current, Is.Not.Null);

            var runner = UnityEngine.Object.FindAnyObjectByType<CaseRunner>();
            runner.Notice(runner.Definition.FindClue("stopped_clock"));
            var close = UnityEngine.Object.FindAnyObjectByType<CloseCaseUi>(FindObjectsInactive.Include);
            close.Open();
            close.Answer.SetCulprit("nobody");
            close.Answer.Choose("firing", "no_magic");
            close.Answer.Choose("school", "none");
            close.Answer.Choose("target", "no_one");
            close.Answer.Choose("cause", "natural");
            close.AskToConfirm();
            close.Confirm();
            Assert.That(close.ClosedWith, Is.Not.Null);

            string[] lines = File.ReadAllLines(PlaytestSession.Current.Path);
            Assert.That(lines[0], Does.Contain("version " + Application.version), "The version is at the top");
            Assert.That(lines.Any(l => l.Contains("Noted: ") && l.Contains("(stopped_clock)")), Is.True, "The note found");
            Assert.That(lines.Any(l => l.Contains("Close the case: panel opened")), Is.True);
            Assert.That(lines.Any(l => l.Contains("Final answer: ") && l.Contains(runner.Definition.CulpritPrompt)), Is.True, "The final answer");
            Assert.That(lines.Any(l => l.Contains("Ending: wrong_natural")), Is.True, "The ending");
        }
    }
}
