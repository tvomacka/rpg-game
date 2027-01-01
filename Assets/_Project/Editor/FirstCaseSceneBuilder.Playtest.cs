using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Playtest;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Editor
{
    /// <summary>
    /// For playtests (#31): the playtest log's recorder, the first screen that asks about the log, and the intro
    /// screens shown after it on the same canvas.
    /// </summary>
    public static partial class FirstCaseSceneBuilder
    {
        /// <summary>The playtest log's listener (#48): it hears the game's events and writes the log's lines.</summary>
        private static void BuildPlaytestRecorder(CaseRunner runner, CaseDialogue dialogue, PlayerInteractor interactor)
        {
            var recorder = new GameObject("PlaytestRecorder").AddComponent<PlaytestRecorder>();
            SetRef(recorder, "_case", runner);
            SetRef(recorder, "_dialogue", dialogue);
            SetRef(recorder, "_dialogueUi", Object.FindAnyObjectByType<DialogueUi>(FindObjectsInactive.Include));
            SetRef(recorder, "_interactor", interactor);
            SetRef(recorder, "_journal", Object.FindAnyObjectByType<JournalUi>(FindObjectsInactive.Include));
            SetRef(recorder, "_closeCase", Object.FindAnyObjectByType<CloseCaseUi>(FindObjectsInactive.Include));
            SetRef(recorder, "_quit", Object.FindAnyObjectByType<QuitGameUi>(FindObjectsInactive.Include));
        }

        /// <summary>
        /// The first screen of a playtest build, over everything: the version and the playtest log's disclaimer, then
        /// "Play with the log on" / "off". The texts are filled in at runtime from <see cref="PlaytestConsent"/>; it only
        /// shows in a built game (<see cref="PlaytestConsentUi"/>).
        /// </summary>
        private static void BuildPlaytestConsentUi(Font font, InputActionAsset actions, CreditsUi credits)
        {
            var canvasGo = new GameObject("PlaytestConsentUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30; // over the Close the case panel and everything else
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());
            var gold = new Color(1f, 0.85f, 0.45f);
            var paper = new Color(0.92f, 0.9f, 0.86f);
            var dim = new Color(0.7f, 0.68f, 0.64f);

            // Like the ending: the whole screen, the window in the middle.
            RectTransform screen = FullScreen("ConsentScreen", canvasGo.transform, UiStyle.ScreenColor);
            RectTransform window = CentredWindow("Window", screen, 1200f, UiStyle.Pad(40, 40, 30, 30), 18f);
            Text title = UiText("Title", window, font, FontStyle.Bold, gold);
            Text version = UiText("Version", window, font, FontStyle.Italic, dim);
            Text body = UiText("Body", window, font, FontStyle.Normal, paper);
            body.lineSpacing = 1.1f;
            BuildLanguageChoice(canvasGo, window, font);
            var answers = new GameObject("Answers", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            answers.transform.SetParent(window, false);
            var answersLayout = answers.GetComponent<HorizontalLayoutGroup>();
            answersLayout.spacing = UiStyle.Px(16f);
            answersLayout.childControlWidth = answersLayout.childControlHeight = true;
            answersLayout.childForceExpandWidth = true;
            answersLayout.childForceExpandHeight = false;
            (Button creditsButton, _) = UiTextButton("Credits", answers.transform, "credits.open", font);
            creditsButton.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(58f);
            (Button off, _) = UiTextButton("LogOff", answers.transform, "first.log_off", font);
            (Button on, _) = UiTextButton("LogOn", answers.transform, "first.log_on", font);
            off.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(58f);
            on.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(58f);

            var ui = canvasGo.AddComponent<PlaytestConsentUi>();
            SetRef(ui, "_screen", screen.gameObject);
            SetRef(ui, "_title", title);
            SetRef(ui, "_version", version);
            SetRef(ui, "_body", body);
            SetRef(ui, "_logOnButton", on);
            SetRef(ui, "_logOffButton", off);
            SetRef(ui, "_actions", actions);
            SetRef(ui, "_intro", BuildIntroScreens(canvasGo, font, gold, paper, dim));
            SetRef(ui, "_creditsButton", creditsButton);
            SetRef(ui, "_credits", credits);
            screen.gameObject.SetActive(false);
        }

        /// <summary>
        /// The language choice (#43), above the first screen's answers: a row of languages (made at runtime) and a row asking
        /// which gendered forms to use. <see cref="LanguageChoiceUi"/> hides each row that has nothing to ask.
        /// </summary>
        private static void BuildLanguageChoice(GameObject canvasGo, Transform window, Font font)
        {
            GameObject languages = ChoiceRow("Languages", window);
            (Button template, _) = ChoiceButton("LanguageTemplate", languages.transform, "");
            template.gameObject.SetActive(false);

            GameObject gender = ChoiceRow("Gender", window);
            Text question = UiText("Question", gender.transform, font, FontStyle.Normal, new Color(0.92f, 0.9f, 0.86f));
            question.alignment = TextAnchor.MiddleLeft;
            question.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            (Button male, Text maleLabel) = ChoiceButton("Male", gender.transform, "");
            (Button female, Text femaleLabel) = ChoiceButton("Female", gender.transform, "");
            ShowText(question, "gender.question");
            ShowText(maleLabel, "gender.male");
            ShowText(femaleLabel, "gender.female");

            var ui = canvasGo.AddComponent<LanguageChoiceUi>();
            SetRef(ui, "_languageRow", languages);
            SetRef(ui, "_languageTemplate", template);
            SetRef(ui, "_genderRow", gender);
            SetRef(ui, "_maleButton", male);
            SetRef(ui, "_femaleButton", female);
            languages.SetActive(false);
            gender.SetActive(false);

            static GameObject ChoiceRow(string name, Transform parent)
            {
                var row = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
                row.transform.SetParent(parent, false);
                var layout = row.GetComponent<HorizontalLayoutGroup>();
                layout.spacing = UiStyle.Px(16f);
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                return row;
            }

            (Button, Text) ChoiceButton(string name, Transform parent, string label)
            {
                (Button button, Text text) = UiButton(name, parent, label, font);
                var size = button.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = UiStyle.Px(300f);
                size.preferredHeight = UiStyle.Px(44f);
                return (button, text);
            }
        }

        /// <summary>
        /// The intro screens (#36), on the first screen's canvas and shown after it: the same full-screen backdrop and
        /// window, a title, "1 of 5", the text, then Back, "Skip the introduction" and Next. The texts are filled in at runtime
        /// from <see cref="IntroText"/>. The text keeps a minimum height so the window and its buttons stay put between
        /// screens.
        /// </summary>
        private static IntroScreensUi BuildIntroScreens(GameObject canvasGo, Font font, Color gold, Color paper, Color dim)
        {
            RectTransform screen = FullScreen("IntroScreen", canvasGo.transform, UiStyle.ScreenColor);
            RectTransform window = CentredWindow("Window", screen, 1200f, UiStyle.Pad(40, 40, 30, 30), 18f);
            Text title = UiText("Title", window, font, FontStyle.Bold, gold);
            Text page = UiText("Page", window, font, FontStyle.Italic, dim);
            Text body = UiText("Body", window, font, FontStyle.Normal, paper);
            body.lineSpacing = 1.1f;
            body.supportRichText = false; // "[Arcane Sense]" and the like are shown as written
            body.gameObject.AddComponent<LayoutElement>().minHeight = UiStyle.Px(460f);

            // The controls screen (owner, PR #37): headed sections of two-column rows (key or click, then what it does),
            // built at runtime from IntroText.ControlSections; shown in place of the body text on that screen.
            var controls = new GameObject("Controls", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            controls.SetParent(window, false);
            var controlsLayout = controls.GetComponent<VerticalLayoutGroup>();
            controlsLayout.spacing = UiStyle.Px(4f);
            controlsLayout.childControlWidth = controlsLayout.childControlHeight = true;
            controlsLayout.childForceExpandWidth = true;
            controlsLayout.childForceExpandHeight = false;
            controls.gameObject.AddComponent<LayoutElement>().minHeight = UiStyle.Px(460f);
            Text headingTemplate = UiText("HeadingTemplate", controls, font, FontStyle.Bold, gold);
            headingTemplate.gameObject.AddComponent<LayoutElement>().minHeight = UiStyle.Px(40f); // a little air above each heading
            headingTemplate.alignment = TextAnchor.LowerLeft;
            var rowTemplate = new GameObject("RowTemplate", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowTemplate.transform.SetParent(controls, false);
            var rowLayout = rowTemplate.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = UiStyle.Px(16f);
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;
            Text keyText = UiText("Key", rowTemplate.transform, font, FontStyle.Bold, paper);
            keyText.supportRichText = false;
            var keySize = keyText.gameObject.AddComponent<LayoutElement>();
            keySize.minWidth = keySize.preferredWidth = UiStyle.Px(330f); // the key column
            Text doesText = UiText("Does", rowTemplate.transform, font, FontStyle.Normal, paper);
            doesText.supportRichText = false;
            doesText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            headingTemplate.gameObject.SetActive(false);
            rowTemplate.SetActive(false);
            controls.gameObject.SetActive(false);

            var buttons = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            buttons.transform.SetParent(window, false);
            var buttonsLayout = buttons.GetComponent<HorizontalLayoutGroup>();
            buttonsLayout.spacing = UiStyle.Px(16f);
            buttonsLayout.childControlWidth = buttonsLayout.childControlHeight = true;
            buttonsLayout.childForceExpandWidth = false;
            buttonsLayout.childForceExpandHeight = false;
            // Back on the left; Skip and Next on the right. Fixed widths and a spacer, so no button moves when Back (first
            // screen) or Skip (last screen) hides.
            (Button back, _) = UiTextButton("Back", buttons.transform, "intro.back", font);
            var spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(buttons.transform, false);
            spacer.GetComponent<LayoutElement>().flexibleWidth = 1f;
            (Button skip, _) = UiTextButton("Skip", buttons.transform, "intro.skip", font);
            (Button next, Text nextLabel) = UiButton("Next", buttons.transform, "", font);
            foreach ((Button b, float width) in new[] { (back, 240f), (skip, 340f), (next, 240f) })
            {
                var size = b.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = UiStyle.Px(width);
                size.preferredHeight = UiStyle.Px(58f);
            }

            var ui = canvasGo.AddComponent<IntroScreensUi>();
            SetRef(ui, "_screen", screen.gameObject);
            SetRef(ui, "_title", title);
            SetRef(ui, "_page", page);
            SetRef(ui, "_body", body);
            SetRef(ui, "_nextButton", next);
            SetRef(ui, "_nextLabel", nextLabel);
            SetRef(ui, "_skipButton", skip);
            SetRef(ui, "_backButton", back);
            SetRef(ui, "_controls", controls);
            SetRef(ui, "_headingTemplate", headingTemplate);
            SetRef(ui, "_rowTemplate", rowTemplate);
            screen.gameObject.SetActive(false);
            return ui;
        }
    }
}
