using System;
using System.Collections;
using System.Collections.Generic;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RpgGame.Playtest
{
    /// <summary>
    /// The build's smoke test (#31): <c>rpg-game.exe -batchmode -nographics -smoketest</c> starts the game, checks that
    /// FirstCase loaded with its case, its player and its first screen, logs "[Smoke] OK" (or "[Smoke] FAIL: why") and
    /// quits with exit code 0 (or 1). <c>run-unity.ps1 -Build</c> runs it on every build. Does nothing without the flag,
    /// and never in the editor. No playtest log is made: batch mode never shows the first screen.
    /// </summary>
    public sealed class SmokeTest : MonoBehaviour
    {
        public const string Flag = "-smoketest";
        public const string ExpectedScene = "FirstCase";
        public const string OkMarker = "[Smoke] OK";
        public const string FailMarker = "[Smoke] FAIL";
        private const int FramesToRun = 30;
        private const float TimeoutSeconds = 60f;

        private readonly List<string> _errors = new();

        public const string ScreenshotFlag = "-smoketest-screenshot";
        /// <summary>"-smoketest-talk Hollen": before the screenshot, answer the first screen (log off) and talk to them.</summary>
        public const string TalkFlag = "-smoketest-talk";
        /// <summary>"-smoketest-choose "Look him over"": then pick the first option containing this text.</summary>
        public const string ChooseFlag = "-smoketest-choose";

        /// <summary>Shows a conversation for the screenshot: Continue through its lines up to the questions, pick one, go on.</summary>
        private static IEnumerator Talk(string node, string choose, List<string> problems)
        {
            var consent = FindAnyObjectByType<PlaytestConsentUi>();
            if (consent != null) consent.ChooseAndSkipIntro(LogOn); // nothing is logged unless -smoketest-log-on
            var dialogue = FindAnyObjectByType<Dialogue.CaseDialogue>();
            var ui = FindAnyObjectByType<Dialogue.DialogueUi>(FindObjectsInactive.Include);
            if (dialogue == null || ui == null || !dialogue.Begin(node))
            {
                problems.Add($"couldn't start the conversation '{node}'");
                yield break;
            }

            yield return ToOptions(ui);
            if (string.IsNullOrEmpty(choose)) yield break;
            if (!ui.Choose(choose)) problems.Add($"no option '{choose}'"); yield return null; // the choice is taken on the next frame
            yield return ToOptions(ui);
        }

        /// <summary>"-smoketest-walk -2.5,0.3": answer the first screen (log off) and walk the player to that x,z.</summary>
        public const string WalkFlag = "-smoketest-walk";

        private static IEnumerator Walk(string at, List<string> problems)
        {
            var consent = FindAnyObjectByType<PlaytestConsentUi>();
            if (consent != null) consent.ChooseAndSkipIntro(LogOn); // nothing is logged unless -smoketest-log-on
            string[] xz = at.Split(',');
            var mover = FindAnyObjectByType<Movement.PlayerMover>();
            if (xz.Length != 2 || mover == null ||
                !float.TryParse(xz[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x) ||
                !float.TryParse(xz[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z) ||
                !mover.MoveTo(new Vector3(x, 0f, z)))
            {
                problems.Add($"couldn't walk to '{at}'");
                yield break;
            }

            yield return null; // the path is valid from the next frame
            float until = Time.realtimeSinceStartup + 30f;
            while (!mover.HasArrived && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 60; i++) yield return null; // the camera follows and the roof hides
        }

        /// <summary>"-smoketest-use Study_Desk": walk to that object and open its window (its full menu), then do the
        /// "-smoketest-choose" actions in order ("Look|Examine the bottle").</summary>
        public const string UseFlag = "-smoketest-use";

        /// <summary>"-smoketest-intro 5": answer the first screen (log off) and go to that intro screen (#36) for the shot.</summary>
        public const string IntroFlag = "-smoketest-intro";

        private static IEnumerator ShowIntroScreen(string number, List<string> problems)
        {
            var consent = FindAnyObjectByType<PlaytestConsentUi>();
            if (consent == null || !consent.IsShown || consent.Intro == null ||
                !int.TryParse(number, out int n) || n < 1 || n > IntroText.Screens.Count)
            {
                problems.Add($"couldn't show intro screen '{number}'");
                yield break;
            }

            consent.Choose(false); // nothing is logged
            for (int i = 1; i < n; i++) consent.Intro.Next();
            for (int i = 0; i < 10; i++) yield return null; // laid out and drawn
        }

        private static IEnumerator Use(string objectName, string choose, List<string> problems)
        {
            var consent = FindAnyObjectByType<PlaytestConsentUi>();
            if (consent != null) consent.ChooseAndSkipIntro(LogOn); // nothing is logged unless -smoketest-log-on
            var interactor = FindAnyObjectByType<Interaction.PlayerInteractor>();
            Interaction.Interactable target = null;
            foreach (Interaction.Interactable i in FindObjectsByType<Interaction.Interactable>(FindObjectsSortMode.None))
                if (i.name == objectName) target = i;
            if (interactor == null || target == null || !interactor.Interact(target, openMenu: true))
            {
                problems.Add($"couldn't use '{objectName}'");
                yield break;
            }

            float until = Time.realtimeSinceStartup + 30f;
            while (!interactor.IsPopupOpen && Time.realtimeSinceStartup < until) yield return null;
            if (!interactor.IsPopupOpen)
            {
                problems.Add($"'{objectName}' didn't open its window");
                yield break;
            }

            foreach (string label in (choose ?? string.Empty).Split('|'))
            {
                if (string.IsNullOrWhiteSpace(label)) continue;
                if (!interactor.ChooseAction(label.Trim())) problems.Add($"'{objectName}' has no action '{label}'");
                for (int i = 0; i < 5; i++) yield return null;
            }
            for (int i = 0; i < 10; i++) yield return null; // the history settles and scrolls to the newest line
        }

        /// <summary>"-smoketest-log-on": the smoke's answer to the first screen turns the playtest log on (it is off otherwise).</summary>
        public const string LogOnFlag = "-smoketest-log-on";
        private static bool LogOn => HasFlag(LogOnFlag);

        /// <summary>
        /// "-smoketest-ending "hollen;firing=triggered;school=life"": answer the first screen, close the case with that
        /// culprit and those method answers, and show the ending (owner, PR #40: its Exit button).
        /// </summary>
        public const string EndingFlag = "-smoketest-ending";

        /// <summary>"-smoketest-exit": after the checks (and the screenshot), press the ending's Exit; the game must quit.</summary>
        public const string ExitFlag = "-smoketest-exit";

        /// <summary>"-smoketest-journal": then open the journal on its notes (with -smoketest-talk: the entries as handles to drag).</summary>
        public const string JournalFlag = "-smoketest-journal";

        /// <summary>"-smoketest-throw": throw one exception nothing catches, to see it in the playtest log (owner, PR #40).</summary>
        public const string ThrowFlag = "-smoketest-throw";
        /// <summary>The thrown exception's message; the smoke test doesn't count it as a failure.</summary>
        public const string DeliberateMessage = "[Smoke] A deliberate exception, to check the playtest log";

        private static IEnumerator ShowEnding(string answer, List<string> problems)
        {
            var consent = FindAnyObjectByType<PlaytestConsentUi>();
            if (consent != null) consent.ChooseAndSkipIntro(LogOn);
            var close = FindAnyObjectByType<CloseCaseUi>(FindObjectsInactive.Include);
            if (close == null)
            {
                problems.Add("no Close the case panel");
                yield break;
            }

            close.Open();
            yield return null;
            string[] parts = answer.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string[] qo = parts[i].Split('=');
                UnityEngine.UI.Button b = i == 0 ? close.ButtonFor(null, parts[0].Trim()) : qo.Length == 2 ? close.ButtonFor(qo[0].Trim(), qo[1].Trim()) : null;
                if (b == null) problems.Add($"no answer '{parts[i]}' on the Close the case panel");
                else b.onClick.Invoke();
            }

            close.AskToConfirm();
            close.Confirm();
            for (int i = 0; i < 10; i++) yield return null; // laid out and drawn
            if (!close.IsEndingShown) problems.Add("the ending didn't show");
        }

        private sealed class Thrower : MonoBehaviour
        {
            private void Update()
            {
                Destroy(this);
                throw new InvalidOperationException(DeliberateMessage);
            }
        }

        private static bool HasFlag(string flag)
        {
            foreach (string arg in Environment.GetCommandLineArgs())
                if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static IEnumerator ToOptions(Dialogue.DialogueUi ui)
        {
            for (int i = 0; i < 200 && !ui.IsWaitingOnOptions; i++)
            {
                if (ui.IsWaitingOnLine) ui.Advance();
                yield return null;
            }
            for (int i = 0; i < 10; i++) yield return null; // the history settles and scrolls to the newest line
        }

        private static string Value(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        public static bool Requested()
        {
            foreach (string arg in Environment.GetCommandLineArgs())
                if (string.Equals(arg, Flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartIfRequested()
        {
            if (Application.isEditor || !Requested()) return;
            var go = new GameObject(nameof(SmokeTest));
            DontDestroyOnLoad(go);
            go.AddComponent<SmokeTest>();
        }

        private void OnEnable() => Application.logMessageReceived += Collect;
        private void OnDisable() => Application.logMessageReceived -= Collect;

        private void Collect(string message, string stackTrace, LogType type)
        {
            if ((type == LogType.Exception || type == LogType.Error || type == LogType.Assert) && !message.Contains(DeliberateMessage))
                _errors.Add(type + ": " + message);
        }

        private IEnumerator Start()
        {
            float started = Time.realtimeSinceStartup;
            for (int i = 0; i < FramesToRun; i++)
            {
                if (Time.realtimeSinceStartup - started > TimeoutSeconds) break;
                yield return null;
            }

            List<string> problems = Check();
            problems.AddRange(_errors);

            // "-smoketest-screenshot <png>" (with graphics, not batch mode): what the game shows, from inside the game.
            string shot = Value(ScreenshotFlag);
            string talk = Value(TalkFlag);
            if (!string.IsNullOrEmpty(talk)) yield return Talk(talk, Value(ChooseFlag), problems);
            string walk = Value(WalkFlag);
            if (!string.IsNullOrEmpty(walk)) yield return Walk(walk, problems);
            string use = Value(UseFlag);
            if (!string.IsNullOrEmpty(use)) yield return Use(use, Value(ChooseFlag), problems);
            string intro = Value(IntroFlag);
            if (!string.IsNullOrEmpty(intro)) yield return ShowIntroScreen(intro, problems);
            string ending = Value(EndingFlag);
            if (!string.IsNullOrEmpty(ending)) yield return ShowEnding(ending, problems);
            if (HasFlag(JournalFlag))
            {
                var journal = FindAnyObjectByType<JournalUi>(FindObjectsInactive.Include);
                if (journal == null) problems.Add("no journal");
                else journal.ShowTab(JournalUi.Tab.Notes);
                for (int i = 0; i < 10; i++) yield return null; // laid out and drawn
            }
            if (HasFlag(ThrowFlag))
            {
                new GameObject("SmokeThrower").AddComponent<Thrower>();
                for (int i = 0; i < 5; i++) yield return null;
            }
            if (!string.IsNullOrEmpty(shot))
            {
                ScreenCapture.CaptureScreenshot(shot);
                for (int i = 0; i < 5; i++) yield return null; // written at the end of a frame
                Debug.Log($"[Smoke] Screenshot {Screen.width}x{Screen.height} ({Screen.fullScreenMode}): {shot}");
            }
            if (problems.Count == 0)
            {
                Debug.Log($"{OkMarker}: version {GameVersion.Current}, scene {SceneManager.GetActiveScene().name}, case loaded.");
                if (HasFlag(ExitFlag))
                {
                    // The ending's Exit quits the game itself (Application.Quit); if it doesn't, say so and quit with 1.
                    var close = FindAnyObjectByType<CloseCaseUi>(FindObjectsInactive.Include);
                    if (close != null && close.IsEndingShown && close.EndingExitButton != null)
                    {
                        Debug.Log("[Smoke] Pressing the ending's Exit");
                        close.EndingExitButton.onClick.Invoke();
                        float until = Time.realtimeSinceStartup + 10f;
                        while (Time.realtimeSinceStartup < until) yield return null;
                    }
                    Debug.Log($"{FailMarker}: the ending's Exit didn't quit the game");
                    Application.Quit(1);
                    yield break;
                }
                Application.Quit(0);
            }
            else
            {
                Debug.Log($"{FailMarker}: {string.Join(" | ", problems)}");
                Application.Quit(1);
            }
        }

        private static List<string> Check()
        {
            var problems = new List<string>();
            string scene = SceneManager.GetActiveScene().name;
            if (scene != ExpectedScene) problems.Add($"the active scene is '{scene}', not {ExpectedScene}");
            var runner = FindAnyObjectByType<CaseRunner>();
            if (runner == null || runner.State == null || runner.Definition == null) problems.Add("no case is running");
            if (FindAnyObjectByType<Interaction.PlayerInteractor>() == null) problems.Add("no player");
            if (FindAnyObjectByType<PlaytestConsentUi>(FindObjectsInactive.Include) == null) problems.Add("no first screen");
            if (Debug.isDebugBuild) problems.Add("this is a development build, not a release build");
            if (FindAnyObjectByType<DebugPanel>() != null) problems.Add("the debug panel is active");
            if (PlaytestSession.Current != null) problems.Add("a playtest log was started without the tester's answer");
            CheckFont(problems);
            return problems;
        }

        /// <summary>
        /// The UI font made it into the build with its real faces (owner, PR #34): every text uses Noto Sans, and bold is
        /// drawn with the Bold face (wider than the Regular one; Unity's faked bold keeps the regular width).
        /// </summary>
        private static void CheckFont(List<string> problems)
        {
            Font font = null;
            foreach (UnityEngine.UI.Text t in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.font == null || t.font.name != UiStyle.FontName)
                {
                    problems.Add($"'{t.name}' uses {(t.font != null ? t.font.name : "no font")}, not {UiStyle.FontName}");
                    return;
                }
                font = t.font;
            }
            if (font == null)
            {
                problems.Add("no UI text found");
                return;
            }

            const string sample = "Příliš žluťoučký kůň";
            float regular = Width(font, FontStyle.Normal, sample), bold = Width(font, FontStyle.Bold, sample);
            if (bold <= regular) problems.Add($"bold text is faked (bold width {bold} <= regular {regular}): the Bold face is missing from the build");
        }

        private static float Width(Font font, FontStyle style, string text) =>
            new TextGenerator().GetPreferredWidth(text, new TextGenerationSettings
            {
                font = font, fontSize = UiStyle.FontSize, fontStyle = style, scaleFactor = 1f, color = Color.white, lineSpacing = 1f,
                horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow,
                generationExtents = new Vector2(10000f, 1000f), updateBounds = true,
            });
    }
}
