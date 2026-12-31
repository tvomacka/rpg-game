using RpgGame.Playtest;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Editor
{
    /// <summary>The credits screen, opened from the playtest's first screen and from the ending.</summary>
    public static partial class FirstCaseSceneBuilder
    {
        /// <summary>
        /// The credits (owner, PR #37): their own canvas (the window that opens them hides), the same full-screen
        /// backdrop and window as the first screen, the text from <see cref="GameCredits"/>, and Back.
        /// </summary>
        private static CreditsUi BuildCreditsUi(Font font)
        {
            var canvasGo = new GameObject("CreditsUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 22; // over the ending (20), under Quit Game (25); the first screen (30) hides while it shows
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());
            RectTransform screen = FullScreen("CreditsScreen", canvasGo.transform, UiStyle.ScreenColor);
            RectTransform window = CentredWindow("Window", screen, 1200f, UiStyle.Pad(40, 40, 30, 30), 18f);
            Text title = UiText("Title", window, font, FontStyle.Bold, new Color(1f, 0.85f, 0.45f));
            Text body = UiText("Body", window, font, FontStyle.Normal, new Color(0.92f, 0.9f, 0.86f));
            body.lineSpacing = 1.1f;
            var row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(window, false);
            var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            (Button back, _) = UiButton("Back", row.transform, GameCredits.BackLabel, font);
            var backSize = back.gameObject.AddComponent<LayoutElement>();
            backSize.preferredWidth = UiStyle.Px(240f);
            backSize.preferredHeight = UiStyle.Px(58f);

            var ui = canvasGo.AddComponent<CreditsUi>();
            SetRef(ui, "_screen", screen.gameObject);
            SetRef(ui, "_title", title);
            SetRef(ui, "_body", body);
            SetRef(ui, "_backButton", back);
            screen.gameObject.SetActive(false);
            return ui;
        }
    }
}
