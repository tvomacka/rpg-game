using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Investigation;
using RpgGame.Localization;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// Closing the case (M5) in the real scene: the panel opens at the gate (owner, PR #33), confirming asks once more, the ending
    /// shows on screen, and restarting reloads the scene with a fresh case (no stale Yarn registry). The Debug panel's
    /// Case section. Looking at the gate or leaving it ends nothing.
    /// </summary>
    public partial class FirstCaseDialogueTests
    {
        private CloseCaseUi CloseCase()
        {
            var ui = Object.FindAnyObjectByType<CloseCaseUi>(FindObjectsInactive.Include);
            Assert.That(ui, Is.Not.Null, "The scene has no Close the case UI: rebuild or reopen FirstCase");
            return ui;
        }

        /// <summary>Walks to the gate and opens its window (it offers an action, so its menu shows).</summary>
        private IEnumerator OpenGate()
        {
            RpgGame.Interaction.Interactable gate = Find("Yard_Gate");
            _interactor.CancelAndDismiss();
            Assert.That(_interactor.Interact(gate), Is.True);
            yield return Until(() => _interactor.IsPopupOpen, 25f, "The gate's window never opened");
            Assert.That(_interactor.Session.MenuIds, Does.Contain(GiveAccount));
        }

        /// <summary>The gate's action: close the case and give your account (its <see cref="RpgGame.Interaction.ObjectAction.Id"/>).</summary>
        private const string GiveAccount = "account";

        /// <summary>The label of method question <paramref name="question"/>'s option <paramref name="option"/>, from the case data.</summary>
        private string OptionLabel(string question, string option) =>
            _case.Definition.MethodQuestions.Single(q => q.Id == question).Options.Single(o => o.Id == option).Label;

        private static void Click(Button b)
        {
            Assert.That(b, Is.Not.Null);
            Assert.That(b.isActiveAndEnabled && b.interactable, Is.True, $"'{b.name}' can't be clicked");
            b.onClick.Invoke();
        }

        /// <summary>Picks an answer on the panel by clicking its buttons, the culprit first.</summary>
        private static void Pick(CloseCaseUi ui, string culprit, params (string Question, string Option)[] parts)
        {
            Click(ui.ButtonFor(null, culprit));
            foreach ((string q, string o) in parts) Click(ui.ButtonFor(q, o));
        }

        private static readonly (string, string)[] RightMethod =
            { ("firing", "triggered"), ("school", "life"), ("target", "aldric"), ("cause", "weakness") };

        /// <summary>
        /// One window at a time (owner, PR #34): the gate's window, Close the case, "Are you sure?" and the ending. Each window
        /// opened from another hides it; cancelling brings it back; after the ending nothing comes back.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator OneWindowAtATime_FromTheGateToTheEnding()
        {
            CloseCaseUi ui = CloseCase();
            yield return OpenGate();
            Assert.That(_interactor.ChooseAction(_interactor.Session.MenuIds.IndexOf(GiveAccount)), Is.True);
            yield return null;
            Assert.That(ui.IsOpen && ui.IsWindowShown, Is.True, "Close the case didn't open");
            Assert.That(_interactor.IsPopupOpen, Is.False, "The gate's window shows under Close the case");

            ui.Cancel();
            yield return null;
            Assert.That(_interactor.IsPopupOpen, Is.True, "\"Not yet\" didn't bring the gate's window back");

            Assert.That(_interactor.ChooseAction(_interactor.Session.MenuIds.IndexOf(GiveAccount)), Is.True);
            yield return null;
            Pick(ui, "hollen", RightMethod);
            ui.AskToConfirm();
            Assert.That(ui.IsConfirming, Is.True);
            Assert.That(ui.IsWindowShown, Is.False, "Close the case shows under \"Are you sure?\"");
            Assert.That(_interactor.IsPopupOpen, Is.False, "The gate's window shows under \"Are you sure?\"");
            ui.Decline();
            Assert.That(ui.IsWindowShown, Is.True, "\"No, go back\" didn't bring Close the case back");

            ui.AskToConfirm();
            ui.Confirm();
            yield return null;
            Assert.That(ui.IsEndingShown, Is.True);
            Assert.That(ui.IsOpen || ui.IsConfirming, Is.False, "Close the case shows under the ending");
            Assert.That(_interactor.IsPopupOpen, Is.False, "The gate's window shows under the ending");
            yield return null;
            Assert.That(_interactor.IsPopupOpen, Is.False, "The gate's window came back after the ending");
        }

        /// <summary>
        /// Every window has the shared opaque background (owner, PR #34), so nothing in the world or the HUD shows through
        /// text; the screens that cover everything (the ending, Quit Game, the first screen) are opaque too, and Quit Game's
        /// is above every window but the first screen.
        /// </summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator EveryWindow_IsOpaque_AndQuitGameCoversEveryWindow()
        {
            yield return null;
            var windows = new[] { "Window", "Box", "Panel", "Popup", "JournalPanel" };
            int found = 0;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.isRootCanvas).ToList();
            foreach (Canvas canvas in canvases)
            foreach (Image img in canvas.GetComponentsInChildren<Image>(true))
            {
                if (System.Array.IndexOf(windows, img.name) < 0) continue;
                found++;
                Assert.That(img.color, Is.EqualTo(UiStyle.PanelColor), $"{canvas.name}/{img.transform.parent.name}/{img.name} isn't the shared opaque window colour");
            }
            Assert.That(found, Is.GreaterThanOrEqualTo(8), "Object, dialogue, journal, Close the case, two confirmations, the ending, the first screen");

            Canvas Named(string n) => canvases.Single(c => c.name == n);
            foreach ((string canvas, string screen) in new[] { ("CloseCaseUI", "Ending"), ("QuitGameUI", "Confirm"), ("PlaytestConsentUI", "ConsentScreen"), ("PlaytestConsentUI", "IntroScreen"), ("CreditsUI", "CreditsScreen") })
                Assert.That(Named(canvas).transform.Find(screen).GetComponent<Image>().color, Is.EqualTo(UiStyle.ScreenColor), $"{canvas}/{screen} isn't opaque");

            int quit = Named("QuitGameUI").sortingOrder;
            foreach (Canvas c in canvases)
                if (c.name != "QuitGameUI" && c.name != "PlaytestConsentUI")
                    Assert.That(c.sortingOrder, Is.LessThan(quit), $"{c.name} would show over Quit Game");
        }
        [UnityTest, Timeout(30000)]
        public IEnumerator ThePanel_OpensAtTheGate_AndConfirmingAsksOnceMore()
        {
            CloseCaseUi ui = CloseCase();
            Assert.That(ui.IsOpen || ui.IsEndingShown, Is.False, "Nothing of it shows at the start");
            // The debug panel shares the journal's canvas and keeps its own shortcut to the panel; nothing else may open it.
            Assert.That(_journal.GetComponentsInChildren<Button>(true)
                    .Where(b => b.GetComponentInParent<DebugPanel>(true) == null)
                    .Any(b => b.name == "CloseCaseButton" || b.GetComponentInChildren<Text>(true)?.text.Contains("Close the case") == true),
                Is.False, "The journal still has a Close the case button (owner, PR #33: the gate is the only way)");

            yield return OpenGate();
            Assert.That(ui.IsOpen, Is.False, "Reaching the gate opened the panel by itself");
            Assert.That(_interactor.ChooseAction(_interactor.Session.MenuIds.IndexOf(GiveAccount)), Is.True);
            yield return null;
            Assert.That(ui.IsOpen, Is.True, "The gate's action didn't open the panel");
            Assert.That(ui.CloseCaseButton.interactable, Is.False, "Closing needs a culprit and every part of the method");

            Pick(ui, "hollen", RightMethod.Take(3).ToArray());
            Assert.That(ui.CloseCaseButton.interactable, Is.False, "One part is still missing");
            Assert.That(CloseCaseUi.LooksPicked(ui.ButtonFor(null, "hollen")), Is.True, "The pick isn't shown");
            Assert.That(CloseCaseUi.LooksPicked(ui.ButtonFor(null, "mira")), Is.False);
            Pick(ui, "mira", RightMethod.Skip(3).ToArray());
            Click(ui.ButtonFor(null, "hollen")); // changed their mind
            Assert.That(CloseCaseUi.LooksPicked(ui.ButtonFor(null, "mira")), Is.False, "Only one culprit at a time");

            Click(ui.CloseCaseButton);
            yield return null;
            Assert.That(ui.IsConfirming, Is.True, "Closing must ask once more");
            Text question = ui.GetComponentsInChildren<Text>().Single(t => t.name == "Question");
            Assert.That(question.text, Is.EqualTo(GameText.Get("close.question")));
            Assert.That(ui.IsEndingShown, Is.False, "Ended before the player said yes");

            Click(ui.GetComponentsInChildren<Button>().Single(b => b.name == "No"));
            yield return null;
            Assert.That(ui.IsConfirming || ui.IsEndingShown, Is.False, "\"No\" must go back");
            Assert.That(ui.IsOpen, Is.True, "\"No\" goes back to the panel, picks kept");
            Assert.That(ui.Answer.IsComplete, Is.True);

            Click(ui.CloseCaseButton);
            yield return null;
            Click(ui.GetComponentsInChildren<Button>().Single(b => b.name == "Yes"));
            yield return null;
            Assert.That(ui.IsEndingShown, Is.True, "No ending after confirming");
            Assert.That(ui.IsOpen, Is.False);
            Assert.That(ui.ClosedWith.Id, Is.EqualTo("right"));
            Assert.That(ui.EndingTitleText, Is.EqualTo(CaseEndings.Title(_case.Definition.FindEnding("right"), _case.Definition)));
            Assert.That(ui.EndingBodyText, Is.EqualTo(CaseEndings.Text(_case.Definition.FindEnding("right"), _case.Definition)));
            Assert.That(ui.EndingBodyText, Does.Contain(ClueFacts.Resolve("{time:stopped_at}", _case.Definition)), "Its facts come from the data");
        }

        /// <summary>
        /// The gate only ends the case through its action (owner, PR #33): looking at it, its Look line (how you finish,
        /// in the investigator's voice) and "Step away" never open the panel or end anything.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator LookingAtTheGate_AndLeavingIt_EndNothing()
        {
            CloseCaseUi ui = CloseCase();
            yield return OpenGate();
            Assert.That(_interactor.ChooseAction(RpgGame.Interaction.ObjectActions.LookLabel), Is.True);
            yield return null;
            Assert.That(Object.FindAnyObjectByType<RpgGame.Interaction.InteractionUi>().PopupBody,
                Is.EqualTo(Find("Yard_Gate").Definition.InspectText));
            Assert.That(_interactor.ChooseAction(RpgGame.Dialogue.OptionStyle.CloseLabel), Is.True, "No Step away on the gate");
            yield return null;
            Assert.That(_interactor.IsPopupOpen, Is.False, "Step away didn't close the gate's window");
            Assert.That(ui.IsOpen || ui.IsConfirming || ui.IsEndingShown, Is.False, "Leaving the gate's window ended something");
            Assert.That(ui.ClosedWith, Is.Null);
        }

        /// <summary>Owner rule: the lists don't grow, shrink or change as clues are found, and all of it is there from the start.</summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator ThePanelsChoices_AreTheSame_BeforeAndAfterFindingEverything()
        {
            CloseCaseUi ui = CloseCase();
            ui.Open();
            yield return null;
            List<string> atStart = ui.OptionLabels();
            int expected = _case.Definition.Suspects.Count + _case.Definition.MethodQuestions.Sum(q => q.Options.Count);
            Assert.That(atStart.Count, Is.EqualTo(expected), "Every option should be there from the start");
            Assert.That(atStart, Does.Contain(_case.Definition.FindSuspect("unmet").Name).And.Contain(OptionLabel("firing", "no_magic")));
            ui.Cancel();

            foreach (Skill s in new[] { Skill.ArcaneSense, Skill.Medicine })
                if (_case.Skills.Rank(s) < PlayerSkills.TrainedRank) _debugSkills.Toggle(s); // trained in both
            for (int pass = 0; pass < 3; pass++)
                foreach (ClueDefinition c in _case.Definition.Clues) _case.Notice(c);
            Assert.That(_case.State.FoundClues.Count, Is.EqualTo(_case.Definition.Clues.Count), "Setup: every clue found");

            ui.Open();
            yield return null;
            Assert.That(ui.OptionLabels(), Is.EqualTo(atStart), "The choices changed with what was found");
            foreach (Button b in ui.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith(CloseCaseUi.CulpritButtonPrefix) ||
                                                                               b.name.StartsWith(CloseCaseUi.OptionButtonPrefix)))
                Assert.That(b.interactable, Is.True, $"'{b.name}' is locked");
        }

        /// <summary>The ending's text is on screen, whole, at common sizes, with the restart button below it.</summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator TheEndingText_IsVisibleOnScreen([Values(1280, 1920, 800)] int width)
        {
            int height = width * 9 / 16;
            CloseCaseUi ui = CloseCase();
            RenderTexture rt = null;
            try
            {
                System.Func<RectTransform, Rect> toScreen = EmulateCanvas(ui.GetComponent<Canvas>(), width, height, out rt);
                ui.Open();
                Pick(ui, "mira", ("firing", "present"), ("school", "mind"), ("target", "aldric"), ("cause", "working_alone"));
                ui.AskToConfirm();
                ui.Confirm();
                yield return Settle();
                Assert.That(ui.ClosedWith.Id, Is.EqualTo("wrong_mira"));

                Text text = ui.EndingBody;
                Assert.That(text.isActiveAndEnabled, Is.True, "The ending text is hidden");
                Assert.That(text.text, Is.Not.Empty);
                Assert.That(text.color.a, Is.GreaterThan(0.5f));
                Assert.That(text.rectTransform.rect.height, Is.GreaterThanOrEqualTo(text.preferredHeight - 1f), "The text is squashed");
                var screen = new Rect(0, 0, width, height);
                foreach (RectTransform r in new[] { text.rectTransform, (RectTransform)ui.GetComponentsInChildren<Button>().Single(b => b.name == "Restart").transform })
                {
                    Rect onScreen = toScreen(r);
                    Assert.That(screen.Contains(onScreen.min) && screen.Contains(onScreen.max - Vector2.one), Is.True,
                        $"'{r.name}' {onScreen} isn't inside the {width}x{height} screen");
                }
            }
            finally
            {
                EndEmulation(rt);
            }
        }

        /// <summary>
        /// "Start again" reloads the scene: a new, empty case state, nothing of the closing left, and conversations work
        /// (the Yarn registry was freed; a stale one logs errors, which fail the test).
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator Restart_ReloadsTheScene_WithAFreshCase()
        {
            CaseRunner before = _case;
            _case.Notice(_case.Definition.FindClue("stopped_clock"));
            yield return Talk("NPC_Mira");
            yield return UntilOptions();

            CloseCaseUi ui = CloseCase();
            ui.Open();
            yield return Until(() => !_dialogue.IsRunning, 5f, "Opening the panel should end the conversation");
            Pick(ui, "nobody", ("firing", "no_magic"), ("school", "none"), ("target", "no_one"), ("cause", "natural"));
            ui.AskToConfirm();
            ui.Confirm();
            Assert.That(ui.ClosedWith.Id, Is.EqualTo("wrong_natural"));

            Click(ui.GetComponentsInChildren<Button>().Single(b => b.name == "Restart"));
            yield return Until(() => before == null, 10f, "The scene didn't reload");
            yield return null;
            FindSceneObjects();
            Assert.That(_case, Is.Not.Null.And.Not.SameAs(before));
            Assert.That(_case.State.FoundClues, Is.Empty, "The new case should start with nothing found");
            CloseCaseUi fresh = CloseCase();
            Assert.That(fresh.IsEndingShown || fresh.IsOpen, Is.False, "The ending survived the restart");
            Assert.That(fresh.Answer.Culprit, Is.Null, "The old answer survived the restart");

            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            yield return Choose("mira_ask_unwell");
            yield return UntilOptions();
            yield return Choose("mira_unwell_what_happened");
            yield return UntilOptions();
            Assert.That(_case.State.HasClue("mira_lost_time"), Is.True, "add_clue went to the old case: the Yarn registry is stale");
            Assert.That(before == null, Is.True);
        }

        /// <summary>
        /// Owner (PR #40): the ending has an Exit button beside Credits and Start again, in the same style, that quits the
        /// game at once (no question: the case is over), recording "Game closed" once.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator TheEndingsExit_QuitsTheGame_WithoutAsking()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rpg-game-exit-tests-" + System.Guid.NewGuid().ToString("N"));
            int quits = 0;
            RpgGame.Playtest.PlaytestSession.FolderOverride = folder;
            RpgGame.Interaction.QuitGameUi.QuitAction = () => quits++;
            try
            {
                RpgGame.Playtest.PlaytestSession.Begin("0.1.0+test");
                CloseCaseUi ui = CloseCase();
                ui.Open();
                yield return null;
                Pick(ui, "hollen", RightMethod);
                ui.AskToConfirm();
                ui.Confirm();
                yield return null;
                Assert.That(ui.IsEndingShown, Is.True);

                Button exit = ui.EndingExitButton, credits = ui.EndingCreditsButton;
                Button restart = ui.GetComponentsInChildren<Button>().Single(b => b.name == "Restart");
                Assert.That(exit, Is.Not.Null, "The ending has no Exit button");
                Assert.That(exit.GetComponentInChildren<Text>().text, Is.EqualTo(GameText.Get("ending.exit")));
                Assert.That(exit.transform.parent, Is.SameAs(credits.transform.parent), "Exit isn't beside Credits");
                Assert.That(exit.transform.GetSiblingIndex(), Is.GreaterThan(restart.transform.GetSiblingIndex()), "Exit should come last");
                Assert.That(exit.targetGraphic.color, Is.EqualTo(credits.targetGraphic.color), "Not the other buttons' style");
                Text label = exit.GetComponentInChildren<Text>(), creditsLabel = credits.GetComponentInChildren<Text>();
                Assert.That(label.fontSize, Is.EqualTo(UiStyle.FontSize).And.EqualTo(creditsLabel.fontSize));
                Assert.That(label.fontStyle, Is.EqualTo(creditsLabel.fontStyle));
                Assert.That(((RectTransform)exit.transform).rect.size, Is.EqualTo(((RectTransform)credits.transform).rect.size), "Not the other buttons' size");

                Click(exit);
                Assert.That(quits, Is.EqualTo(1), "Exit didn't quit");
                Assert.That(Object.FindAnyObjectByType<RpgGame.Interaction.QuitGameUi>(FindObjectsInactive.Include).IsAsking, Is.False, "Exit asked first");
                RpgGame.Playtest.PlaytestSession.RecordGameClosed(); // quitting then records nothing more
                string log = System.IO.File.ReadAllText(RpgGame.Playtest.PlaytestSession.Current.Path);
                Assert.That(log.Split(new[] { "Game closed" }, System.StringSplitOptions.None).Length - 1, Is.EqualTo(1), "\"Game closed\" once");
            }
            finally
            {
                RpgGame.Interaction.QuitGameUi.QuitAction = null; // the real quit on the next play session
                RpgGame.Playtest.PlaytestSession.ResetForTests();
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, recursive: true);
            }
        }

        /// <summary>
        /// Owner bug on PR #28: talking to someone a second time repeated their introduction. It plays once per case;
        /// after that they greet the player as someone already met. A restart from an ending is a new case: introduction again.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator TheIntroduction_PlaysOncePerCase_AndAgainAfterARestart(
            [Values("NPC_Hollen", "NPC_Mira")] string npc)
        {
            string person = npc == "NPC_Hollen" ? "hollen" : "mira";
            string intro = Line(person + "_greet_first"), again = Line(person + "_greet_again");

            var said = new List<string>(); // the line ids said before the first question menu, last conversation
            IEnumerator Converse()
            {
                yield return Talk(npc);
                yield return UntilOptions();
                said = _dialogue.Log.History(_ui.Person).Reverse().TakeWhile(e => e.Kind != RpgGame.Dialogue.ConversationEntryKind.Break)
                    .Select(e => e.Id).ToList();
                yield return Choose(person + "_leave");
                yield return UntilEnded();
            }

            yield return Converse();
            Assert.That(said, Does.Contain(intro), "The first conversation should introduce them");
            Assert.That(said, Does.Not.Contain(again));

            yield return Converse();
            Assert.That(said, Does.Not.Contain(intro), "The introduction played again: " + string.Join(" | ", said));
            Assert.That(said, Does.Contain(again), "No \"back again\" greeting");

            CaseRunner before = _case;
            CloseCase().Restart();
            yield return Until(() => before == null, 10f, "The scene didn't reload");
            yield return null;
            FindSceneObjects();
            yield return Converse();
            Assert.That(said, Does.Contain(intro), "A restart is a new case: the introduction plays again");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator TheDebugPanelsCaseSection_ShowsThePicksAndTheirEnding_AndOpensThePanel()
        {
            DebugPanel panel = Panel();
            panel.SetOpen(true);
            yield return null;
            Transform section = panel.Section("Case");
            Assert.That(section, Is.Not.Null, "No 'Case' section");
            Assert.That(section.Find("Heading").GetComponent<Text>().text, Is.EqualTo("Case"));
            var debugCase = section.GetComponent<DebugCaseSection>();
            Assert.That(debugCase.IsExpanded, Is.False, "Collapsed by default");
            Click(section.Find("Toggle").GetComponent<Button>());
            yield return null;
            Assert.That(debugCase.IsExpanded, Is.True);
            Text status = section.GetComponentsInChildren<Text>().Single(t => t.name == "Status");
            Assert.That(status.fontSize, Is.EqualTo(section.parent.GetComponentsInChildren<Button>().First(b => b.name == "Ids")
                .GetComponentInChildren<Text>().fontSize), "Same size text as the rest of the panel");
            Assert.That(status.text, Does.Contain("not every part picked"));

            Click(section.GetComponentsInChildren<Button>().Single(b => b.name == "OpenCloseCase"));
            CloseCaseUi ui = CloseCase();
            Assert.That(ui.IsOpen, Is.True, "The debug button didn't open the panel");
            Pick(ui, "hollen", ("firing", "present"), ("school", "life"), ("target", "aldric"), ("cause", "weakness"));
            yield return null;
            Assert.That(status.text, Does.Contain(_case.Definition.FindSuspect("hollen").Name).And.Contain(OptionLabel("firing", "present")).And.Contain("partial_alibi"));
            Click(ui.ButtonFor("firing", "triggered"));
            yield return null;
            Assert.That(status.text, Does.Contain("→ ending: right (Right)"));
        }

        /// <summary>Lays one canvas out for a width×height screen (see <see cref="EmulateScreen"/>); returns its rect-to-screen map.</summary>
        private static System.Func<RectTransform, Rect> EmulateCanvas(Canvas canvas, int width, int height, out RenderTexture rt)
        {
            Camera cam = Camera.main;
            rt = null;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                rt = new RenderTexture(width, height, 24);
                cam.targetTexture = rt;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                return t => ScreenRect(t, cam);
            }

            var scaler = canvas.GetComponent<CanvasScaler>();
            float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(width / scaler.referenceResolution.x, 2f),
                Mathf.Log(height / scaler.referenceResolution.y, 2f), scaler.matchWidthOrHeight));
            scaler.enabled = false;
            canvas.renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)canvas.transform;
            root.sizeDelta = new Vector2(width / scale, height / scale);
            root.localScale = Vector3.one;
            root.position = new Vector3(0f, 5000f, 0f);
            root.rotation = Quaternion.identity;
            return t => CanvasRect(t, root, scale);
        }
    }
}
