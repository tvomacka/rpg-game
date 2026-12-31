using RpgGame.Dialogue;
using RpgGame.Investigation;
using RpgGame.Playtest;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Editor
{
    /// <summary>The Close the case screen: the questions, "Are you sure?" and the ending.</summary>
    public static partial class FirstCaseSceneBuilder
    {
        /// <summary>
        /// Its own canvas, above everything: the Close the case panel (a dimmed backdrop that blocks the world, a window
        /// with one row per question, built at runtime from the case data), the "Are you sure?" box over it, and the
        /// full-screen ending.
        /// </summary>
        private static CloseCaseUi BuildCloseCaseUi(Font font, CaseRunner runner, JournalUi journal, CaseDialogue dialogue, CreditsUi credits)
        {
            var canvasGo = new GameObject("CloseCaseUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20; // over the journal and the dialogue
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());
            var gold = new Color(1f, 0.85f, 0.45f);
            var paper = new Color(0.92f, 0.9f, 0.86f);
            var dim = new Color(0.7f, 0.68f, 0.64f);

            // The panel: a backdrop over the whole screen (blocks clicks on the world), a window in the middle.
            RectTransform backdrop = FullScreen("CloseCasePanel", canvasGo.transform, new Color(0f, 0f, 0f, 0.6f));
            RectTransform window = CentredWindow("Window", backdrop, 1200f, UiStyle.Pad(36, 36, 26, 28), 14f);
            UiText("Title", window, font, FontStyle.Bold, gold).text = "Close the case";
            UiText("Hint", window, font, FontStyle.Italic, dim).text =
                "Name who is responsible and how it was done: one answer in each row. Once you close the case, it stays closed.";

            var rows = new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            rows.SetParent(window, false);
            var rowsLayout = rows.GetComponent<VerticalLayoutGroup>();
            rowsLayout.spacing = UiStyle.Px(14f);
            rowsLayout.childControlWidth = rowsLayout.childControlHeight = true;
            rowsLayout.childForceExpandWidth = true;
            rowsLayout.childForceExpandHeight = false;

            // Row template: the question, then its options side by side (cloned per option at runtime).
            var row = new GameObject("RowTemplate", typeof(RectTransform), typeof(VerticalLayoutGroup));
            row.transform.SetParent(rows, false);
            var rowLayout = row.GetComponent<VerticalLayoutGroup>();
            rowLayout.spacing = UiStyle.Px(6f);
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = true;
            rowLayout.childForceExpandHeight = false;
            UiText("Prompt", row.transform, font, FontStyle.Bold, gold);
            var options = new GameObject("Options", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            options.transform.SetParent(row.transform, false);
            var optionsLayout = options.GetComponent<HorizontalLayoutGroup>();
            optionsLayout.spacing = UiStyle.Px(8f);
            optionsLayout.childControlWidth = optionsLayout.childControlHeight = true;
            optionsLayout.childForceExpandWidth = true;
            optionsLayout.childForceExpandHeight = true;
            (Button option, Text optionLabel) = UiButton("OptionTemplate", options.transform, "Option", font);
            optionLabel.fontStyle = FontStyle.Normal;
            var optionSize = option.gameObject.AddComponent<LayoutElement>();
            optionSize.preferredHeight = UiStyle.Px(54f);
            optionSize.flexibleWidth = 1f;
            option.gameObject.SetActive(false);
            row.SetActive(false);

            var actions = new GameObject("Actions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actions.transform.SetParent(window, false);
            var actionsLayout = actions.GetComponent<HorizontalLayoutGroup>();
            actionsLayout.spacing = UiStyle.Px(16f);
            actionsLayout.childControlWidth = actionsLayout.childControlHeight = true;
            actionsLayout.childForceExpandWidth = actionsLayout.childForceExpandHeight = false;
            actionsLayout.childAlignment = TextAnchor.MiddleRight;
            (Button cancel, _) = UiButton("Cancel", actions.transform, "Not yet", font);
            (Button closeCase, _) = UiButton("CloseTheCase", actions.transform, "Close the case", font);
            closeCase.GetComponent<Image>().color = new Color(0.45f, 0.14f, 0.08f, 1f);
            foreach (Button b in new[] { cancel, closeCase })
            {
                var size = b.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = 260f;
                size.preferredHeight = UiStyle.Px(54f);
            }

            // "Are you sure?": over the panel, which stays visible behind it.
            RectTransform confirm = FullScreen("Confirm", backdrop, new Color(0f, 0f, 0f, 0.55f));
            RectTransform box = CentredWindow("Box", confirm, 760f, UiStyle.Pad(36, 36, 28, 28), 20f);
            box.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            Text question = UiText("Question", box, font, FontStyle.Bold, gold);
            question.alignment = TextAnchor.MiddleCenter;
            question.text = CloseCaseUi.ConfirmQuestion;
            var answers = new GameObject("Answers", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            answers.transform.SetParent(box, false);
            var answersLayout = answers.GetComponent<HorizontalLayoutGroup>();
            answersLayout.spacing = UiStyle.Px(16f);
            answersLayout.childControlWidth = answersLayout.childControlHeight = true;
            answersLayout.childForceExpandWidth = true;
            answersLayout.childForceExpandHeight = false;
            (Button no, _) = UiButton("No", answers.transform, "No, go back", font);
            (Button yes, _) = UiButton("Yes", answers.transform, "Yes, close it", font);
            yes.GetComponent<Image>().color = new Color(0.45f, 0.14f, 0.08f, 1f);
            no.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(54f);
            yes.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(54f);
            confirm.gameObject.SetActive(false);

            // The ending: the whole screen, the scene's last word, then a restart.
            RectTransform ending = FullScreen("Ending", canvasGo.transform, UiStyle.ScreenColor);
            RectTransform endingWindow = CentredWindow("Window", ending, 1100f, UiStyle.Pad(40, 40, 30, 30), 24f);
            // The ending's window: the same opaque panel as every window (owner, PR #34).
            Text endingTitle = UiText("Title", endingWindow, font, FontStyle.Bold, gold);
            endingTitle.alignment = TextAnchor.MiddleCenter;
            Text endingText = UiText("Text", endingWindow, font, FontStyle.Normal, paper);
            endingText.lineSpacing = 1.15f;
            var restartRow = new GameObject("RestartRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            restartRow.transform.SetParent(endingWindow, false);
            var restartLayout = restartRow.GetComponent<HorizontalLayoutGroup>();
            restartLayout.childControlWidth = restartLayout.childControlHeight = true;
            restartLayout.childForceExpandWidth = restartLayout.childForceExpandHeight = false;
            restartLayout.childAlignment = TextAnchor.MiddleCenter;
            restartLayout.spacing = UiStyle.Px(16f);
            (Button endingCredits, _) = UiButton("Credits", restartRow.transform, GameCredits.OpenLabel, font);
            var endingCreditsSize = endingCredits.gameObject.AddComponent<LayoutElement>();
            endingCreditsSize.preferredWidth = 280f;
            endingCreditsSize.preferredHeight = UiStyle.Px(58f);
            (Button restart, _) = UiButton("Restart", restartRow.transform, "Start again", font);
            var restartSize = restart.gameObject.AddComponent<LayoutElement>();
            restartSize.preferredWidth = 280f;
            restartSize.preferredHeight = UiStyle.Px(58f);
            // Exit (owner, PR #40): quits the game, with no question first, since the case is over.
            (Button exit, _) = UiButton("Exit", restartRow.transform, CloseCaseUi.ExitLabel, font);
            var exitSize = exit.gameObject.AddComponent<LayoutElement>();
            exitSize.preferredWidth = 280f;
            exitSize.preferredHeight = UiStyle.Px(58f);
            ending.gameObject.SetActive(false);

            var ui = canvasGo.AddComponent<CloseCaseUi>();
            SetRef(ui, "_case", runner);
            SetRef(ui, "_journal", journal);
            SetRef(ui, "_dialogue", dialogue);
            SetRef(ui, "_panel", backdrop.gameObject);
            SetRef(ui, "_rows", rows);
            SetRef(ui, "_window", window.gameObject); // hidden while "Are you sure?" shows
            SetRef(ui, "_rowTemplate", row);
            SetRef(ui, "_closeCaseButton", closeCase);
            SetRef(ui, "_cancelButton", cancel);
            SetRef(ui, "_confirm", confirm.gameObject);
            SetRef(ui, "_confirmText", question);
            SetRef(ui, "_yesButton", yes);
            SetRef(ui, "_noButton", no);
            SetRef(ui, "_ending", ending.gameObject);
            SetRef(ui, "_endingTitle", endingTitle);
            SetRef(ui, "_endingText", endingText);
            SetRef(ui, "_restartButton", restart);
            SetRef(ui, "_creditsButton", endingCredits);
            SetRef(ui, "_exitButton", exit);
            SetRef(ui, "_credits", credits);
            backdrop.gameObject.SetActive(false);
            return ui;
        }
    }
}
