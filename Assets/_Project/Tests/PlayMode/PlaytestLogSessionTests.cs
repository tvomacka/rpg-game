using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Playtest;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// One scripted playthrough with the log on that writes every kind of playtest log line (#48): the first screen and
    /// the intro, objects (look, an action, presenting to them), a conversation (asking, presenting), notes added and
    /// updated, "nothing left to find", closing the case (opened, not yet, the answer and the ending), "Start again" and
    /// the game closed, by the ending's Exit and by Quit Game. Each kind must be there, each event once: a line that goes
    /// missing or is written twice (a listener left over after the restart) fails it. The log is copied to
    /// <c>TestResults/PlaytestLogSession/</c>, so two runs can be compared line by line.
    /// </summary>
    public class PlaytestLogSessionTests
    {
        private string _folder;
        private PlayerInteractor _interactor;
        private CaseRunner _case;
        private CaseDialogue _dialogue;
        private DialogueUi _dialogueUi;
        private JournalUi _journal;
        private CloseCaseUi _close;

        [SetUp]
        public void SetUp()
        {
            PlaytestSession.ResetForTests();
            _folder = Path.Combine(Path.GetTempPath(), "rpg-game-log-session-" + Guid.NewGuid().ToString("N"));
            PlaytestSession.FolderOverride = _folder;
            QuitGameUi.QuitAction = () => { };
        }

        [TearDown]
        public void TearDown()
        {
            PlaytestConsentUi.ShowInEditor = false;
            QuitGameUi.QuitAction = null; // the real quit on the next play session
            PlaytestSession.ResetForTests();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator AScriptedSession_WritesEveryKindOfLine_EachEventOnce()
        {
            PlaytestConsentUi.ShowInEditor = true;
            yield return FirstCaseMovementTests.LoadScene();
            yield return null; // Start: the first screen shows
            var consent = Object.FindAnyObjectByType<PlaytestConsentUi>(FindObjectsInactive.Include);
            consent.LogOnButton.onClick.Invoke();
            consent.Intro.NextButton.onClick.Invoke();
            consent.Intro.SkipButton.onClick.Invoke();
            FindSceneObjects();

            // Objects: opening looks, an action, presenting (nothing, unlocked, already unlocked), looking again.
            // The clock is looked at without Arcane Sense, so its finding can update the note later.
            _case.Skills.SetRank(Skill.ArcaneSense, 0);
            yield return OpenObject("Study_Clock");
            yield return OpenObject("Study_Rug");
            Assert.That(_journal.Present("wall_clock"), Is.True);
            Assert.That(_journal.Present("rug"), Is.True);
            Assert.That(_journal.Present("rug"), Is.True);
            Assert.That(_interactor.ChooseAction(_interactor.Session.MenuIds.IndexOf("lift")), Is.True);
            Assert.That(_interactor.ChooseAction(ObjectActions.LookLabel), Is.True);

            // A conversation: a presented topic (from her question menu), a question, then Esc ends it.
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            _journal.Open();
            yield return null;
            Assert.That(_journal.Present("wall_clock"), Is.True);
            yield return Until(() => !_dialogueUi.IsWaitingOnOptions, 5f, "The reaction didn't start");
            yield return UntilOptions();
            _journal.Close();
            yield return Choose("mira_ask_unwell");
            yield return UntilOptions();
            _dialogue.End();
            yield return Until(() => !_dialogue.IsRunning, 10f, "The conversation didn't end");

            // Notes: one updated (the clock gains its Arcane Sense finding), then everything, so nothing is left to find.
            _case.Skills.SetRank(Skill.ArcaneSense, PlayerSkills.TrainedRank);
            _case.Notice(_case.Definition.FindClue("stopped_clock"));
            NoticeAll(_case.State, _case.Skills);
            yield return null; // the event's notification
            yield return null;
            Assert.That(_case.State.HasFoundEverything, Is.True);

            // Closing the case: not yet, then an answer and its ending, then Start again.
            _close.Open();
            yield return null;
            _close.Cancel();
            yield return CloseTheCase();
            _close.Restart();
            yield return null; // the scene reloads
            yield return null;
            FindSceneObjects();

            // After the restart: the new scene's lines, each once (no listener left over from the old one).
            yield return OpenObject("Study_Clock");
            yield return CloseTheCase();
            _close.Exit();

            string[] lines = SaveLog(nameof(AScriptedSession_WritesEveryKindOfLine_EachEventOnce));
            string[] kinds =
            {
                "Log started", "Introduction", "Object", "Noted", "Presented", "Talk started", "Asked", "Talk ended",
                "Note updated", "Journal", "Close the case", "Final answer", "Ending", "Started again", "Game closed",
            };
            foreach (string kind in kinds)
                Assert.That(lines.Any(l => l == kind || l.StartsWith(kind + ": ")), Is.True, $"No \"{kind}\" line:\n{string.Join("\n", lines)}");
            Assert.That(lines.Count(l => l == "Started again"), Is.EqualTo(1));
            Assert.That(lines.Count(l => l == "Game closed"), Is.EqualTo(1));
            Assert.That(lines.Count(l => l.StartsWith("Journal: Nothing left to find")), Is.EqualTo(1));
            string[] afterRestart = lines.SkipWhile(l => l != "Started again").Skip(1).ToArray();
            Assert.That(afterRestart.Count(l => l.StartsWith("Noted: ") && l.EndsWith("(stopped_clock)")), Is.EqualTo(1),
                "The clock noted once after the restart:\n" + string.Join("\n", afterRestart));
            Assert.That(afterRestart.Count(l => l.StartsWith("Object: ")), Is.EqualTo(1), string.Join("\n", afterRestart));
            Assert.That(afterRestart.Count(l => l.StartsWith("Ending: ")), Is.EqualTo(1), string.Join("\n", afterRestart));
            for (int i = 1; i < lines.Length; i++)
                Assert.That(lines[i], Is.Not.EqualTo(lines[i - 1]), $"Line {i} is written twice:\n{string.Join("\n", lines)}");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator QuitGame_WritesGameClosedOnce()
        {
            yield return FirstCaseMovementTests.LoadScene();
            PlaytestSession.Begin("0.0.0+test");
            var quit = Object.FindAnyObjectByType<QuitGameUi>(FindObjectsInactive.Include);
            quit.Ask();
            quit.Quit();
            string[] lines = SaveLog(nameof(QuitGame_WritesGameClosedOnce));
            Assert.That(lines, Is.EqualTo(new[] { "Log started", "Game closed" }));
        }

        // ---------- helpers ----------

        private void FindSceneObjects()
        {
            _interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            _case = Object.FindAnyObjectByType<CaseRunner>();
            _dialogue = Object.FindAnyObjectByType<CaseDialogue>();
            _dialogueUi = Object.FindAnyObjectByType<DialogueUi>(FindObjectsInactive.Include);
            _journal = Object.FindAnyObjectByType<JournalUi>(FindObjectsInactive.Include);
            _close = Object.FindAnyObjectByType<CloseCaseUi>(FindObjectsInactive.Include);
        }

        /// <summary>The log's event lines, without the header and each line's two times (they differ on every run); also copied to TestResults.</summary>
        private static string[] SaveLog(string name)
        {
            string path = PlaytestSession.Current.Path;
            string copy = Path.Combine(Application.dataPath, "..", "TestResults", "PlaytestLogSession", name + ".txt");
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            File.Copy(path, copy, overwrite: true);
            var time = new Regex(@"^\d\d:\d\d:\d\d  \+\d+:\d\d:\d\d  ");
            return File.ReadAllLines(path).Where(l => time.IsMatch(l)).Select(l => time.Replace(l, "")).ToArray();
        }

        private static Interactable Find(string name) =>
            Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None).Single(it => it.name == name);

        private IEnumerator OpenObject(string name)
        {
            Interactable target = Find(name);
            Assert.That(_interactor.Interact(target), Is.True, $"Couldn't walk to {name}");
            yield return Until(() => _interactor.IsPopupOpen && _interactor.CurrentObject == target, 25f, $"{name}'s window never opened");
        }

        private IEnumerator Talk(string npc)
        {
            Assert.That(_interactor.Interact(Find(npc)), Is.True, $"Couldn't walk to {npc}");
            yield return Until(() => _dialogue.IsRunning, 25f, $"Talking to {npc} never started");
        }

        private IEnumerator UntilOptions()
        {
            float deadline = Time.time + 10f;
            while (!_dialogueUi.IsWaitingOnOptions)
            {
                Assert.That(Time.time, Is.LessThan(deadline), "No options came up");
                if (_dialogueUi.IsWaitingOnLine) _dialogueUi.Advance();
                yield return null;
            }
        }

        private IEnumerator Choose(string lineId)
        {
            int i = _dialogueUi.OptionIds.ToList().IndexOf("line:" + lineId);
            Assert.That(_dialogueUi.Choose(i), Is.True, $"No option {lineId}");
            yield return Until(() => !_dialogueUi.IsWaitingOnOptions, 5f, "The choice wasn't taken");
        }

        private IEnumerator CloseTheCase()
        {
            _close.Open();
            yield return null;
            _close.Answer.SetCulprit("hollen");
            _close.Answer.Choose("firing", "triggered");
            _close.Answer.Choose("school", "life");
            _close.Answer.Choose("target", "aldric");
            _close.Answer.Choose("cause", "weakness");
            _close.AskToConfirm();
            _close.Confirm();
            Assert.That(_close.IsEndingShown, Is.True);
        }

        /// <summary>Meets every clue until nothing new is found (a side-by-side entry needs both its sides first).</summary>
        private static void NoticeAll(CaseState state, PlayerSkills skills)
        {
            for (int pass = 0; pass < 10; pass++)
            {
                int before = state.FoundClues.Count;
                foreach (ClueDefinition clue in state.Definition.Clues) state.Notice(clue, skills);
                if (state.FoundClues.Count == before) return;
            }
        }

        private static IEnumerator Until(Func<bool> done, float seconds, string failure)
        {
            float deadline = Time.time + seconds;
            while (!done())
            {
                Assert.That(Time.time, Is.LessThan(deadline), failure);
                yield return null;
            }
        }
    }
}
