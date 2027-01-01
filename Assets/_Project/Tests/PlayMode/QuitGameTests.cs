using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using RpgGame.Interaction;
using RpgGame.Localization;
using RpgGame.Playtest;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// The Quit Game button (owner, PR #34): next to the Journal button in its style; it asks "Quit the game?", Cancel
    /// goes back, Quit records "Game closed" (once) in the playtest log and quits.
    /// </summary>
    public class QuitGameTests
    {
        private string _folder;
        private int _quits;

        [SetUp]
        public void SetUp()
        {
            PlaytestSession.ResetForTests();
            _folder = Path.Combine(Path.GetTempPath(), "rpg-game-quit-tests-" + Guid.NewGuid().ToString("N"));
            PlaytestSession.FolderOverride = _folder;
            _quits = 0;
            QuitGameUi.QuitAction = () => _quits++;
        }

        [TearDown]
        public void TearDown()
        {
            QuitGameUi.QuitAction = null; // reset to the real quit on the next play session
            PlaytestSession.ResetForTests();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator QuitGame_AsksFirst_CancelGoesBack_QuitRecordsGameClosedAndQuits()
        {
            yield return FirstCaseMovementTests.LoadScene();
            var ui = UnityEngine.Object.FindAnyObjectByType<QuitGameUi>(FindObjectsInactive.Include);
            Assert.That(ui, Is.Not.Null, "No Quit Game UI in the scene");

            Button open = ui.OpenButton;
            Assert.That(open.GetComponentInChildren<Text>().text, Is.EqualTo(GameText.Get("quit.button")));
            Button journal = GameObject.Find("JournalButton").GetComponent<Button>();
            Assert.That(open.transform.parent, Is.SameAs(journal.transform.parent), "Next to the Journal button, on the HUD");
            Assert.That(((RectTransform)open.transform).sizeDelta, Is.EqualTo(((RectTransform)journal.transform).sizeDelta), "The Journal button's size");
            Assert.That(open.targetGraphic.color, Is.EqualTo(journal.targetGraphic.color), "The Journal button's style");

            PlaytestSession.Begin("0.1.0+test");
            open.onClick.Invoke();
            Assert.That(ui.IsAsking, Is.True, "Quit Game should ask first");
            Assert.That(ui.GetComponentInChildren<Text>().text, Is.EqualTo(GameText.Get("quit.question")));
            ui.CancelButton.onClick.Invoke();
            Assert.That(ui.IsAsking, Is.False);
            Assert.That(_quits, Is.Zero, "Cancel quit the game");

            open.onClick.Invoke();
            ui.QuitButton.onClick.Invoke();
            Assert.That(_quits, Is.EqualTo(1), "Quit didn't quit");
            PlaytestSession.RecordGameClosed(); // quitting any other way afterwards doesn't record it again
            string log = File.ReadAllText(PlaytestSession.Current.Path);
            Assert.That(log.Split(new[] { "Game closed" }, StringSplitOptions.None).Length - 1, Is.EqualTo(1), "\"Game closed\" once");
        }
    }
}
