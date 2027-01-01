using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgGame.Interaction;
using RpgGame.Movement;
using RpgGame.Localization;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// Not a test — a tool. Renders the game camera to TestResults/Screenshots/*.png.
    /// [Explicit] so normal (-nographics) runs skip it. Run with graphics, e.g.:
    ///   Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode
    ///     -testFilter RpgGame.Tests.PlayMode.ScreenshotCapture -testResults TestResults/screenshot.xml
    /// </summary>
    [Explicit("Captures a screenshot; needs a graphics device. Run by name.")]
    public class ScreenshotCapture
    {
        /// <summary>M1: the player walked into the study and clicked the kitchen; writes FirstCase-play.png.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator CaptureFirstCaseInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var mover = Object.FindAnyObjectByType<PlayerMover>();
            var input = Object.FindAnyObjectByType<ClickToMoveInput>();

            mover.MoveTo(FirstCaseMovementTests.StudyPoint + new Vector3(0.5f, 0f, -1f));
            yield return FirstCaseMovementTests.WalkUntilArrived(mover);
            yield return new WaitForSeconds(1.5f); // let the damped camera settle

            Camera cam = Camera.main;
            input.HandleClick(cam.WorldToScreenPoint(FirstCaseMovementTests.KitchenPoint)); // shows the click marker
            yield return null;

            yield return Capture(cam, "FirstCase-play.png");
        }

        /// <summary>M2: the player has inspected the clock (popup open) and the pointer hovers the desk (label).</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator CaptureInteractInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var hover = Object.FindAnyObjectByType<InteractionHover>();
            var ui = Object.FindAnyObjectByType<InteractionUi>();
            hover.enabled = false;

            Interactable clock = null, desk = null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
            {
                if (it.name == "Study_Clock") clock = it;
                if (it.name == "Study_Desk") desk = it;
            }

            interactor.Interact(clock);
            float deadline = Time.time + 15f;
            while (!ui.IsPopupOpen && Time.time < deadline) yield return null;
            interactor.ChooseAction(ObjectActions.LookLabel); // #30: the action menu, then Look
            yield return new WaitForSeconds(1.5f); // camera settles

            Camera cam = Camera.main;
            var canvas = ui.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; // overlay UI doesn't render into a camera's RenderTexture
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;

            yield return Capture(cam, "M2-Interact.png", beforeRender: () =>
                hover.Refresh(cam.WorldToScreenPoint(desk.GetComponentInChildren<Collider>().bounds.center)));
        }

        /// <summary>#11: the KayKit scene with all three people in frame — Mira in the kitchen, Hollen in the yard.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator CaptureArtInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var mover = Object.FindAnyObjectByType<PlayerMover>();

            // Inside the study near the front door (roof hidden), facing the yard, so Hollen and Mira both fit.
            mover.MoveTo(new Vector3(-2.2f, 0f, -1.6f));
            yield return FirstCaseMovementTests.WalkUntilArrived(mover);

            var vcam = Object.FindAnyObjectByType<Unity.Cinemachine.CinemachineCamera>();
            vcam.GetComponent<RpgGame.CameraControl.CameraZoom>().enabled = false;
            Unity.Cinemachine.LensSettings lens = vcam.Lens;
            lens.OrthographicSize = 8.5f;
            vcam.Lens = lens;
            yield return new WaitForSeconds(1.5f); // let the damped camera settle

            yield return Capture(Camera.main, "011-FirstCase-art.png");
        }

        /// <summary>
        /// M3: a few clues found, the rug folded back over the revealed chalk circle, the clock just inspected
        /// (popup with its Arcane Sense reading, "Journal updated" notification) and the journal open, one entry per topic.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CaptureJournalInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var ui = Object.FindAnyObjectByType<InteractionUi>();
            var runner = Object.FindAnyObjectByType<RpgGame.Investigation.CaseRunner>();
            var journal = Object.FindAnyObjectByType<RpgGame.Investigation.JournalUi>();
            Object.FindAnyObjectByType<InteractionHover>().enabled = false;

            var byName = new System.Collections.Generic.Dictionary<string, Interactable>();
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                byName[it.name] = it;

            // Found earlier (no walking needed for the shot): the trace, the drops, the rug and the circle under it.
            foreach (string name in new[] { "Study_BackSill", "Study_Desk", "Study_FrontSill", "Study_Rug", "Study_ChalkCircle" })
            {
                Interactable it = byName[name];
                runner.Inspect(it.Definition.InspectText, it.Definition.Clues);
                foreach (ObjectAction a in it.Definition.Actions) // things on a surface (PR #33)
                    if (a.AfterLook && !a.Skill.HasCheck) runner.Inspect(a.Text, a.Clues);
            }

            // The rug lifted (#30: "Lift the rug", unlocked by presenting).
            ObjectAction lift = byName["Study_Rug"].Definition.FindAction("lift");
            runner.Inspect(lift.Text, lift.Clues);
            byName["Study_Rug"].GetComponent<RevealOnAction>().Reveal();

            interactor.Interact(byName["Study_Clock"]);
            float deadline = Time.time + 15f;
            while (!ui.IsPopupOpen && Time.time < deadline) yield return null;
            interactor.ChooseAction(ObjectActions.LookLabel);
            journal.Open();
            yield return new WaitForSeconds(1.5f); // camera settles

            Camera cam = Camera.main;
            foreach (Canvas canvas in new[] { ui.GetComponent<Canvas>(), journal.GetComponent<Canvas>() })
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera; // overlay UI doesn't render into a camera's RenderTexture
                canvas.worldCamera = cam;
                canvas.planeDistance = canvas == ui.GetComponent<Canvas>() ? 1.2f : 1f; // journal in front
            }

            yield return Capture(cam, "M3-Journal.png");
        }

        /// <summary>
        /// M4: talking to Hollen in the yard after the chalk circle is found: his greeting, and his questions with the
        /// chalk-dust one the circle unlocks.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CaptureDialogueInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var runner = Object.FindAnyObjectByType<RpgGame.Investigation.CaseRunner>();
            var dialogue = Object.FindAnyObjectByType<RpgGame.Dialogue.DialogueUi>();
            Object.FindAnyObjectByType<InteractionHover>().enabled = false;
            foreach (string id in new[] { "chalk_circle", "heart_tonic" }) runner.Notice(runner.Definition.FindClue(id));

            Interactable hollen = null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == "NPC_Hollen") hollen = it;
            interactor.Interact(hollen);
            float deadline = Time.time + 30f;
            System.Collections.IEnumerator UntilOptions()
            {
                while (!dialogue.IsWaitingOnOptions && Time.time < deadline)
                {
                    if (dialogue.IsWaitingOnLine) dialogue.Advance();
                    yield return null;
                }

                Assert.That(dialogue.IsWaitingOnOptions, Is.True, "Hollen's questions never came up");
            }

            // Two questions asked: their answers fill the history, and they show dimmed as asked.
            yield return UntilOptions();
            dialogue.Choose("Where were you");
            while (dialogue.IsWaitingOnOptions) yield return null;
            yield return UntilOptions();
            dialogue.Choose("Look him over");
            while (dialogue.IsWaitingOnOptions) yield return null;
            yield return UntilOptions();
            yield return new WaitForSeconds(1.5f); // camera settles, Hollen turns

            Camera cam = Camera.main;
            var canvas = dialogue.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; // overlay UI doesn't render into a camera's RenderTexture
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var journal = Object.FindAnyObjectByType<RpgGame.Investigation.JournalUi>().GetComponent<Canvas>();
            journal.renderMode = RenderMode.ScreenSpaceCamera;
            journal.worldCamera = cam;
            journal.planeDistance = 1.2f;

            yield return Capture(cam, "M4-Dialogue.png");

            // The journal's Conversations tab with Hollen's history (the dialogue hidden for this shot).
            canvas.enabled = false;
            var journalUi = Object.FindAnyObjectByType<RpgGame.Investigation.JournalUi>();
            journalUi.ShowPerson("Hollen");
            yield return null;
            yield return Capture(cam, "M4-Conversations.png");
        }

        /// <summary>The dialogue as rendered at common Game-view sizes, mid-conversation with Mira (owner report on PR #23).</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CaptureDialogueAtCommonSizes()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var dialogue = Object.FindAnyObjectByType<RpgGame.Dialogue.DialogueUi>();
            Object.FindAnyObjectByType<InteractionHover>().enabled = false;
            Interactable mira = null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == "NPC_Mira") mira = it;
            interactor.Interact(mira);
            float deadline = Time.time + 30f;
            while (!dialogue.IsWaitingOnOptions && Time.time < deadline)
            {
                if (dialogue.IsWaitingOnLine) dialogue.Advance();
                yield return null;
            }

            dialogue.Choose("What happened the evening");
            while (!(dialogue.IsWaitingOnLine && dialogue.LineText.StartsWith("I took him his tea")) && Time.time < deadline)
            {
                if (dialogue.IsWaitingOnLine) dialogue.Advance();
                yield return null;
            }

            yield return new WaitForSeconds(1.5f);
            Camera cam = Camera.main;
            var canvas = dialogue.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            foreach ((int w, int h) in new[] { (1920, 1080), (1280, 720), (800, 450), (640, 720) })
                yield return Capture(cam, $"M4-Dialogue-{w}x{h}.png", width: w, height: h);
        }

        /// <summary>
        /// Presenting (#24): talking to Hollen with the journal open beside the dialogue. Mira's word on his heart was
        /// presented (his denial, the side-by-side entry noted, the entry marked "shown"); writes 024-Present.png.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CapturePresentInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var runner = Object.FindAnyObjectByType<RpgGame.Investigation.CaseRunner>();
            var dialogue = Object.FindAnyObjectByType<RpgGame.Dialogue.DialogueUi>();
            var journal = Object.FindAnyObjectByType<RpgGame.Investigation.JournalUi>();
            Object.FindAnyObjectByType<InteractionHover>().enabled = false;
            foreach (string id in new[] { "brazier_papers", "chalk_circle", "mira_heart_drops" }) runner.Notice(runner.Definition.FindClue(id));

            Interactable hollen = null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == "NPC_Hollen") hollen = it;
            interactor.Interact(hollen);
            float deadline = Time.time + 30f;
            System.Collections.IEnumerator UntilOptions()
            {
                while (!dialogue.IsWaitingOnOptions && Time.time < deadline)
                {
                    if (dialogue.IsWaitingOnLine) dialogue.Advance();
                    yield return null;
                }

                Assert.That(dialogue.IsWaitingOnOptions, Is.True, "Hollen's questions never came up");
            }

            yield return UntilOptions();
            journal.Open();
            yield return null;
            Assert.That(journal.Present("aldric_heart"), Is.True);
            while (dialogue.IsWaitingOnOptions) yield return null;
            yield return UntilOptions();
            yield return null;
            yield return new WaitForSeconds(1.5f); // camera settles, Hollen turns

            Camera cam = Camera.main;
            foreach (Canvas c in new[] { dialogue.GetComponent<Canvas>(), journal.GetComponent<Canvas>() })
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
            }
            dialogue.GetComponent<Canvas>().planeDistance = 1f;
            journal.GetComponent<Canvas>().planeDistance = 0.8f;
            yield return Capture(cam, "024-Present.png", width: 1920, height: 1080);
        }

        /// <summary>
        /// #29: topics. Hollen is shown the dust on his boots: his "tailor's chalk" and the side-by-side line join that one
        /// topic, under one "Journal updated" notification. The journal is open at it, the new side-by-side line
        /// highlighted as a "noted" marker leaves it, with "Aldric's heart" and the wall clock listed too. Writes
        /// 029-Topics.png (1920×1080).
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CaptureTopicsInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var runner = Object.FindAnyObjectByType<RpgGame.Investigation.CaseRunner>();
            var dialogue = Object.FindAnyObjectByType<RpgGame.Dialogue.DialogueUi>();
            var journal = Object.FindAnyObjectByType<RpgGame.Investigation.JournalUi>();
            Object.FindAnyObjectByType<InteractionHover>().enabled = false;
            foreach (string id in new[] { "stopped_clock", "heart_tonic", "mira_heart_drops", "chalk_dust_boots" })
                runner.Notice(runner.Definition.FindClue(id));

            Interactable hollen = null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == "NPC_Hollen") hollen = it;
            interactor.Interact(hollen);
            float deadline = Time.time + 30f;
            System.Collections.IEnumerator UntilOptions()
            {
                while (!dialogue.IsWaitingOnOptions && Time.time < deadline)
                {
                    if (dialogue.IsWaitingOnLine) dialogue.Advance();
                    yield return null;
                }

                Assert.That(dialogue.IsWaitingOnOptions, Is.True, "Hollen's questions never came up");
            }

            yield return UntilOptions();
            // The setup above was one event (one notification for its three topics): let it go first.
            while (journal.IsNotificationVisible && Time.time < deadline + 10f) yield return null;
            journal.Open();
            yield return null;
            Assert.That(journal.Present("dust_boots"), Is.True);
            while (dialogue.IsWaitingOnOptions) yield return null;
            yield return UntilOptions();
            yield return null; // the notification shows at the end of the frame
            journal.ShowLine("contradiction_chalk");
            yield return new WaitForSeconds(1f); // camera settles, Hollen turns
            Assert.That(journal.NotificationText, Is.EqualTo("Journal updated: The dust on Hollen's boots"));

            Camera cam = Camera.main;
            foreach (Canvas c in new[] { dialogue.GetComponent<Canvas>(), journal.GetComponent<Canvas>() })
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
            }
            dialogue.GetComponent<Canvas>().planeDistance = 1f;
            journal.GetComponent<Canvas>().planeDistance = 0.8f;
            yield return Capture(cam, "029-Topics.png", width: 1920, height: 1080);
        }

        /// <summary>
        /// #30: the rug's action menu after looking at it and presenting "The rug" from the journal, which is open beside
        /// it: the investigator's line, "Look" and the newly unlocked "Lift the rug", and the rug marked "(shown)". Writes
        /// 030-Rug.png (1920×1080).
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CaptureRugInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var ui = Object.FindAnyObjectByType<InteractionUi>();
            var runner = Object.FindAnyObjectByType<RpgGame.Investigation.CaseRunner>();
            var journal = Object.FindAnyObjectByType<RpgGame.Investigation.JournalUi>();
            Object.FindAnyObjectByType<InteractionHover>().enabled = false;
            foreach (string id in new[] { "stopped_clock", "chalk_dust_boots" }) runner.Notice(runner.Definition.FindClue(id));

            Interactable rug = null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == "Study_Rug") rug = it;
            interactor.Interact(rug);
            float deadline = Time.time + 15f;
            while (!ui.IsPopupOpen && Time.time < deadline) yield return null;
            Assert.That(interactor.ChooseAction(ObjectActions.LookLabel), Is.True);
            yield return null;
            while (journal.IsNotificationVisible && Time.time < deadline + 10f) yield return null;
            journal.Open();
            yield return null;
            Assert.That(journal.Present("rug"), Is.True);
            Assert.That(interactor.Session.MenuLabels, Does.Contain("Lift the rug"));
            yield return new WaitForSeconds(1.5f); // camera settles

            Camera cam = Camera.main;
            foreach (Canvas c in new[] { ui.GetComponent<Canvas>(), journal.GetComponent<Canvas>() })
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
            }
            ui.GetComponent<Canvas>().planeDistance = 1f;
            journal.GetComponent<Canvas>().planeDistance = 0.8f;
            yield return Capture(cam, "030-Rug.png", width: 1920, height: 1080);
        }

        /// <summary>PR #33: the desk's full menu after looking at it, with Medicine trained; writes 033-DeskMenu.png (1280×720).</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CaptureDeskMenuInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var ui = Object.FindAnyObjectByType<InteractionUi>();
            var runner = Object.FindAnyObjectByType<RpgGame.Investigation.CaseRunner>();
            Object.FindAnyObjectByType<InteractionHover>().enabled = false;
            runner.Skills.SetRank(RpgGame.Investigation.Skill.Medicine, RpgGame.Investigation.PlayerSkills.TrainedRank);
            Interactable desk = null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == "Study_Desk") desk = it;
            interactor.Interact(desk);
            float deadline = Time.time + 15f;
            while (!ui.IsPopupOpen && Time.time < deadline) yield return null;
            yield return new WaitForSeconds(1.5f); // camera settles

            Camera cam = Camera.main;
            var canvas = ui.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            yield return Capture(cam, "033-DeskMenu.png");
        }

        /// <summary>The Debug panel open, with ids shown in the journal and the dialogue history; writes 024-Debug.png.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CaptureDebugInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var runner = Object.FindAnyObjectByType<RpgGame.Investigation.CaseRunner>();
            var dialogue = Object.FindAnyObjectByType<RpgGame.Dialogue.DialogueUi>();
            var journal = Object.FindAnyObjectByType<RpgGame.Investigation.JournalUi>();
            Object.FindAnyObjectByType<InteractionHover>().enabled = false;
            foreach (string id in new[] { "brazier_papers", "mira_heart_drops" }) runner.Notice(runner.Definition.FindClue(id));
            Interactable hollen = null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == "NPC_Hollen") hollen = it;
            interactor.Interact(hollen);
            float deadline = Time.time + 30f;
            while (!dialogue.IsWaitingOnOptions && Time.time < deadline)
            {
                if (dialogue.IsWaitingOnLine) dialogue.Advance();
                yield return null;
            }

            journal.Open();
            yield return null;
            journal.Present("aldric_heart");
            while (!dialogue.IsWaitingOnOptions && Time.time < deadline)
            {
                if (dialogue.IsWaitingOnLine) dialogue.Advance();
                yield return null;
            }

            Object.FindAnyObjectByType<RpgGame.Investigation.DebugPanel>().SetOpen(true);
            Object.FindAnyObjectByType<RpgGame.Investigation.DebugSkillToggle>().ToggleIds();
            yield return new WaitForSeconds(1.5f);
            Camera cam = Camera.main;
            foreach (Canvas c in new[] { dialogue.GetComponent<Canvas>(), journal.GetComponent<Canvas>() })
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
            }
            dialogue.GetComponent<Canvas>().planeDistance = 1f;
            journal.GetComponent<Canvas>().planeDistance = 0.8f;
            yield return Capture(cam, "024-Debug.png", width: 1920, height: 1080);
        }

        /// <summary>
        /// M5: the Close the case panel with a full answer picked, over the study (M5-CloseCase.png), then the ending it
        /// leads to (M5-Ending.png). Both 1920×1080.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CaptureCloseCaseInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var mover = Object.FindAnyObjectByType<PlayerMover>();
            var close = Object.FindAnyObjectByType<RpgGame.Investigation.CloseCaseUi>();
            Object.FindAnyObjectByType<InteractionHover>().enabled = false;
            mover.MoveTo(FirstCaseMovementTests.StudyPoint + new Vector3(0.5f, 0f, -1f));
            yield return FirstCaseMovementTests.WalkUntilArrived(mover);
            yield return new WaitForSeconds(1.5f);

            close.Open();
            foreach ((string q, string o) in new[] { ((string)null, "hollen"), ("firing", "triggered"), ("school", "life"), ("target", "aldric"), ("cause", "weakness") })
                close.ButtonFor(q, o).onClick.Invoke();
            Camera cam = Camera.main;
            var canvas = close.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            yield return null;
            yield return Capture(cam, "M5-CloseCase.png", width: 1920, height: 1080);

            close.AskToConfirm();
            close.Confirm();
            yield return null;
            yield return Capture(cam, "M5-Ending.png", width: 1920, height: 1080);
        }

        /// <summary>
        /// #36: the intro screens after the first screen, one shot each (036-Intro-1.png … -5.png), 1920×1080, and each
        /// again at 1280×720 (036-Intro-1-1280x720.png …; #69: the longer world screen must fit).
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CaptureIntroScreensInPlayMode()
        {
            RequireGraphics();
            RpgGame.Playtest.PlaytestSession.ResetForTests();
            RpgGame.Playtest.PlaytestConsentUi.ShowInEditor = true;
            try
            {
                yield return FirstCaseMovementTests.LoadScene();
                yield return null; // Start shows the first screen
                var consent = Object.FindAnyObjectByType<RpgGame.Playtest.PlaytestConsentUi>();
                Camera cam = Camera.main;
                var canvas = consent.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                consent.Choose(false);
                for (int i = 1; i <= RpgGame.Playtest.IntroText.Screens.Count; i++)
                {
                    yield return null;
                    yield return Capture(cam, $"036-Intro-{i}.png", width: 1920, height: 1080);
                    yield return Capture(cam, $"036-Intro-{i}-1280x720.png", width: 1280, height: 720);
                    consent.Intro.Next();
                }
            }
            finally
            {
                RpgGame.Playtest.PlaytestConsentUi.ShowInEditor = false;
                RpgGame.Playtest.PlaytestSession.ResetForTests();
            }
        }

        /// <summary>#31: the playtest build's first screen (version and the playtest log's disclaimer), 1920×1080.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator CapturePlaytestFirstScreenInPlayMode()
        {
            RequireGraphics();
            RpgGame.Playtest.PlaytestSession.ResetForTests();
            RpgGame.Playtest.PlaytestConsentUi.ShowInEditor = true;
            try
            {
                yield return FirstCaseMovementTests.LoadScene();
                yield return null; // Start shows it
                var consent = Object.FindAnyObjectByType<RpgGame.Playtest.PlaytestConsentUi>();
                Camera cam = Camera.main;
                var canvas = consent.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                yield return null;
                yield return Capture(cam, "031-FirstScreen.png", width: 1920, height: 1080);
            }
            finally
            {
                RpgGame.Playtest.PlaytestConsentUi.ShowInEditor = false;
                RpgGame.Playtest.PlaytestSession.ResetForTests();
            }
        }

        /// <summary>
        /// #43: the first screen and a conversation with Mira in Czech as far as it is translated, 1920×1080. Texts marked
        /// with the missing mark are still in English.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator CaptureCzechInPlayMode()
        {
            RequireGraphics();
            RpgGame.Playtest.PlaytestSession.ResetForTests();
            RpgGame.Playtest.PlaytestConsentUi.ShowInEditor = true;
            Languages.Use(Languages.All.First(l => l.Code == "cs"), PlayerGender.Female);
            try
            {
                yield return FirstCaseMovementTests.LoadScene();
                yield return null; // Start shows the first screen
                var consent = Object.FindAnyObjectByType<RpgGame.Playtest.PlaytestConsentUi>();
                var dialogue = Object.FindAnyObjectByType<RpgGame.Dialogue.DialogueUi>();
                var journal = Object.FindAnyObjectByType<RpgGame.Investigation.JournalUi>();
                Camera cam = Camera.main;
                float distance = 0.8f;
                foreach (Component ui in new Component[] { consent, journal, dialogue })
                {
                    var canvas = ui.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = cam;
                    canvas.planeDistance = distance += 0.1f;
                }
                yield return null;
                yield return Capture(cam, "043-Czech-FirstScreen.png", width: 1920, height: 1080);

                consent.ChooseAndSkipIntro(false);
                Object.FindAnyObjectByType<RpgGame.Dialogue.CaseDialogue>().Begin("Mira");
                float deadline = Time.time + 20f;
                while (!dialogue.IsWaitingOnOptions && Time.time < deadline)
                {
                    if (dialogue.IsWaitingOnLine) dialogue.Advance();
                    yield return null;
                }
                journal.Open();
                yield return new WaitForSeconds(0.5f);
                yield return Capture(cam, "043-Czech-Conversation.png", width: 1920, height: 1080);
            }
            finally
            {
                Languages.Use(Languages.Source, null);
                RpgGame.Playtest.PlaytestConsentUi.ShowInEditor = false;
                RpgGame.Playtest.PlaytestSession.ResetForTests();
            }
        }

        // ---------- helpers ----------

        /// <summary>
        /// #8 (M6): the study (twice: as found, and with the rug lifted over the chalk circle), the kitchen and the yard,
        /// each from the default camera at the default zoom with the player standing in it, at 1920×1080: the visible traces
        /// and the models of every thing the containers list. Writes <c>008-Study.png</c>, <c>008-StudyRugLifted.png</c>,
        /// <c>008-Kitchen.png</c> and <c>008-Yard.png</c>.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator CaptureTracesInPlayMode()
        {
            RequireGraphics();
            yield return FirstCaseMovementTests.LoadScene();
            var mover = Object.FindAnyObjectByType<PlayerMover>();
            Object.FindAnyObjectByType<InteractionHover>().enabled = false;

            foreach ((Vector3 at, string file) in new[]
                     {
                         (new Vector3(-3.2f, 0f, -1.2f), "008-Study.png"),
                         (new Vector3(-3.2f, 0f, -1.2f), "008-StudyRugLifted.png"),
                         (new Vector3(2.4f, 0f, -0.9f), "008-Kitchen.png"),
                         (new Vector3(-5.5f, 0f, -6.5f), "008-Yard.png"),
                     })
            {
                if (file == "008-StudyRugLifted.png")
                    foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                        if (it.name == "Study_Rug") it.GetComponent<RevealOnAction>().Reveal();
                mover.MoveTo(at);
                yield return FirstCaseMovementTests.WalkUntilArrived(mover);
                yield return new WaitForSeconds(2f); // let the damped camera settle
                yield return Capture(Camera.main, file, width: 1920, height: 1080);
            }
        }

        private static void RequireGraphics()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("No graphics device (-nographics); cannot render.");
        }

        private static IEnumerator Capture(Camera cam, string fileName, System.Action beforeRender = null, int width = 1280, int height = 720)
        {
            var rt = new RenderTexture(width, height, 24);
            cam.targetTexture = rt;
            yield return null; // camera now renders at the RT's size
            beforeRender?.Invoke(); // screen positions are only right once the RT size applies
            yield return null; // WaitForEndOfFrame never fires in batch mode; the next frame is enough
            yield return null;

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            cam.targetTexture = null;

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestResults", "Screenshots"));
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, fileName);
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Debug.Log($"[ScreenshotCapture] Wrote {file}");

            Object.Destroy(tex);
            rt.Release();
        }
    }
}
