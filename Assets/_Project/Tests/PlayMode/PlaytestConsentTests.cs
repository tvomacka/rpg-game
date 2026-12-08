using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgGame.Investigation;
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
    /// log that records what happens or record nothing at all.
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
            Assert.That(ui.VersionText, Is.EqualTo("Version " + Application.version));
            Assert.That(ui.BodyText, Is.EqualTo(PlaytestConsent.Body(_folder)), "The disclaimer, with the real folder");
            Assert.That(ui.LogOnButton.GetComponentInChildren<Text>().text, Is.EqualTo(PlaytestConsent.LogOnLabel));
            Assert.That(ui.LogOffButton.GetComponentInChildren<Text>().text, Is.EqualTo(PlaytestConsent.LogOffLabel));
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
            Assert.That(journal.enabled, Is.True, "The game's keys are back once the tester answers");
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
            Assert.That(lines.Any(l => l.Contains("Final answer: ") && l.Contains("Who is responsible?")), Is.True, "The final answer");
            Assert.That(lines.Any(l => l.Contains("Ending: wrong_natural")), Is.True, "The ending");
        }
    }
}
