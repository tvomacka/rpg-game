using RpgGame.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Editor
{
    /// <summary>The "Quit the game?" screen.</summary>
    public static partial class FirstCaseSceneBuilder
    {
        /// <summary>
        /// "Quit the game?" with Quit and Cancel (owner, PR #34), on its own canvas over the journal, the dialogue and the
        /// Close the case panel: the same dimmed backdrop and box as the case's "Are you sure?".
        /// </summary>
        private static void BuildQuitGameUi(Font font, Button openButton)
        {
            var canvasGo = new GameObject("QuitGameUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25; // over the Close the case panel (20), under the playtest first screen (30)
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());

            RectTransform confirm = FullScreen("Confirm", canvasGo.transform, UiStyle.ScreenColor); // covers every window: one at a time
            RectTransform box = CentredWindow("Box", confirm, 760f, UiStyle.Pad(36, 36, 28, 28), 20f);
            box.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            Text question = UiText("Question", box, font, FontStyle.Bold, new Color(1f, 0.85f, 0.45f));
            question.alignment = TextAnchor.MiddleCenter;
            question.text = QuitGameUi.Question;
            var answers = new GameObject("Answers", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            answers.transform.SetParent(box, false);
            var answersLayout = answers.GetComponent<HorizontalLayoutGroup>();
            answersLayout.spacing = UiStyle.Px(16f);
            answersLayout.childControlWidth = answersLayout.childControlHeight = true;
            answersLayout.childForceExpandWidth = true;
            answersLayout.childForceExpandHeight = false;
            (Button cancel, _) = UiButton("Cancel", answers.transform, QuitGameUi.CancelLabel, font);
            (Button quit, _) = UiButton("Quit", answers.transform, QuitGameUi.QuitLabel, font);
            quit.GetComponent<Image>().color = new Color(0.45f, 0.14f, 0.08f, 1f);
            cancel.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(54f);
            quit.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(54f);
            confirm.gameObject.SetActive(false);

            var ui = canvasGo.AddComponent<QuitGameUi>();
            SetRef(ui, "_openButton", openButton);
            SetRef(ui, "_confirm", confirm.gameObject);
            SetRef(ui, "_quitButton", quit);
            SetRef(ui, "_cancelButton", cancel);
        }
    }
}
