using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Localization;
using RpgGame.Playtest;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// The UI at the shared text size (owner, PR #34: 20 px at 1080p, down from 24): on every screen (the first screen, the credits, each intro screen, the ending, the
    /// HUD and journal, Quit Game, Close the case, a conversation, the debug panel), every fixed-size button's label fits
    /// on one line inside its button: nothing clipped, nothing wrapped. In every language there is a file for (#43); a label
    /// that isn't translated yet is not checked. Option buttons grow with their text by design and
    /// are checked by <c>FirstCaseFenceAndMenuTests</c>.
    /// </summary>
    public class UiFitTests
    {
        private static IEnumerable<string> LanguageCodes => Languages.All.Select(l => l.Code);

        [SetUp]
        public void SetUp()
        {
            PlaytestSession.ResetForTests();
            PlaytestConsentUi.ShowInEditor = true;
        }

        [TearDown]
        public void TearDown()
        {
            PlaytestConsentUi.ShowInEditor = false;
            Languages.Use(Languages.Source, null);
            PlaytestSession.ResetForTests();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator EveryButtonLabel_FitsOnOneLine_OnEveryScreen([ValueSource(nameof(LanguageCodes))] string language)
        {
            Languages.Use(Languages.All.First(l => l.Code == language), PlayerGender.Female);
            yield return FirstCaseMovementTests.LoadScene();
            yield return null; // the first screen shows
            var failures = new List<string>();
            int buttons = 0;

            void Check(string screen)
            {
                Canvas.ForceUpdateCanvases();
                foreach (Button b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                {
                    if (!b.isActiveAndEnabled || b.GetComponent<HorizontalLayoutGroup>() != null) continue; // options: they grow
                    Text t = b.GetComponentInChildren<Text>();
                    if (t == null || string.IsNullOrEmpty(t.text) || t.text.Contains(GameText.MissingMark)) continue;
                    buttons++;
                    Rect r = t.rectTransform.rect;
                    var gen = new TextGenerator();
                    gen.Populate(t.text, t.GetGenerationSettings(r.size));
                    string who = $"{screen}: \"{t.text}\" ({b.name}, {r.width:0}×{r.height:0})";
                    if (gen.lineCount > 1) failures.Add($"{who} wraps onto {gen.lineCount} lines");
                    if (t.preferredWidth > r.width + 1f) failures.Add($"{who} is wider than its button ({t.preferredWidth:0})");
                    if (t.preferredHeight > r.height + 1f) failures.Add($"{who} is taller than its button ({t.preferredHeight:0})");
                }
            }

            var consent = Object.FindAnyObjectByType<PlaytestConsentUi>();
            Assert.That(consent.IsShown, Is.True);
            Check("first screen");
            consent.ShowCredits();
            yield return null;
            Check("credits");
            consent.Credits.Close();
            consent.Choose(false);
            for (int i = 0; i < IntroText.Screens.Count; i++)
            {
                yield return null;
                Check($"intro {i + 1} ({IntroText.Screens[i].Title})");
                // Owner, PR #37: every intro screen, the controls above all, fits a 1080p screen with no scrolling. The
                // canvas is laid out at 1920x1080 reference units, so the window's height in those units is its height at 1080p.
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(consent.Intro.Window);
                float h = consent.Intro.Window.rect.height;
                if (h > UiStyle.ReferenceResolution.y - 2 * UiStyle.Px(40f))
                    failures.Add($"intro {i + 1} ({IntroText.Screens[i].Title}) is {h:0} units tall: it doesn't fit 1080p with a margin");
                consent.Intro.Next();
            }

            var journal = Object.FindAnyObjectByType<JournalUi>(FindObjectsInactive.Include);
            var runner = Object.FindAnyObjectByType<CaseRunner>();
            runner.Notice(runner.Definition.FindClue("stopped_clock"));
            journal.Open();
            yield return null;
            Check("HUD and journal");
            journal.Close();

            var quit = Object.FindAnyObjectByType<QuitGameUi>(FindObjectsInactive.Include);
            quit.Ask();
            yield return null;
            Check("Quit Game");
            quit.Cancel();

            var close = Object.FindAnyObjectByType<CloseCaseUi>(FindObjectsInactive.Include);
            close.Open();
            yield return null;
            Check("Close the case");
            close.Cancel();

            var debug = Object.FindAnyObjectByType<DebugPanel>(FindObjectsInactive.Include);
            debug.SetOpen(true);
            yield return null;
            Check("debug panel");
            debug.SetOpen(false);

            var dialogue = Object.FindAnyObjectByType<CaseDialogue>();
            var ui = Object.FindAnyObjectByType<DialogueUi>(FindObjectsInactive.Include);
            Assert.That(dialogue.Begin("Hollen"), Is.True);
            for (int i = 0; i < 300 && !ui.IsWaitingOnLine; i++) yield return null;
            Check("conversation (a line)");

            close.Open();
            close.Answer.SetCulprit("nobody");
            close.Answer.Choose("firing", "no_magic");
            close.Answer.Choose("school", "none");
            close.Answer.Choose("target", "no_one");
            close.Answer.Choose("cause", "natural");
            close.AskToConfirm();
            close.Confirm();
            yield return null;
            Check("ending (Credits and Start again)");

            Assert.That(buttons, Is.GreaterThan(15), "Suspiciously few buttons checked");
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }
    }
}
