using System;
using RpgGame.Dialogue;
using RpgGame.Localization;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Editor
{
    /// <summary>
    /// The small pieces every screen's UI is put together from: panels, texts, buttons, full-screen backdrops, centred
    /// windows and scroll views. Nothing here knows which screen it is for.
    /// </summary>
    public static partial class FirstCaseSceneBuilder
    {
        public const float ScrollbarWidth = 16f;

        private static RectTransform FullScreen(string name, Transform parent, Color color)
        {
            RectTransform r = UiPanel(name, parent, color, raycastTarget: true);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        /// <summary>A window in the middle of its parent: fixed width, as tall as its content, children stacked.</summary>
        private static RectTransform CentredWindow(string name, Transform parent, float width, RectOffset padding, float spacing)
        {
            RectTransform w = UiPanel(name, parent, UiStyle.PanelColor, raycastTarget: true);
            w.anchorMin = w.anchorMax = w.pivot = new Vector2(0.5f, 0.5f);
            w.sizeDelta = new Vector2(width, 0f);
            var layout = w.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = padding;
            layout.spacing = UiStyle.Px(spacing);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            FitToContent(w.gameObject, horizontal: false);
            return w;
        }

        /// <summary>
        /// A vertical scroll view: the ScrollRect on <paramref name="name"/> (background, takes wheel and drag), a
        /// masked Viewport, a Content that grows with its children, and a draggable vertical Scrollbar on the right that
        /// hides (and gives its width back to the viewport) while everything fits. <see cref="ScrollUserInput"/> on the
        /// ScrollRect and the scrollbar reports when the player scrolls.
        /// </summary>
        private static (ScrollRect, RectTransform, RectTransform) ScrollView(string name, Transform parent, Color background,
                                                                            RectOffset padding, float spacing)
        {
            RectTransform root = UiPanel(name, parent, background, raycastTarget: true);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(root, false);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.pivot = new Vector2(0f, 1f);
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-ScrollbarWidth, 0f); // the ScrollRect widens it while the bar is hidden

            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var contentLayout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            contentLayout.padding = padding;
            contentLayout.spacing = UiStyle.Px(spacing);
            contentLayout.childControlWidth = contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;
            FitToContent(content.gameObject, horizontal: false);

            // Scrollbar: a track on the right, a handle that's dragged.
            RectTransform bar = UiPanel("Scrollbar", root, new Color(0f, 0f, 0f, 0.35f), raycastTarget: true);
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = Vector2.one;
            bar.pivot = new Vector2(1f, 0.5f);
            bar.sizeDelta = new Vector2(ScrollbarWidth, 0f);
            bar.anchoredPosition = Vector2.zero;
            var area = new GameObject("Sliding Area", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(bar, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(2f, 2f);
            area.offsetMax = new Vector2(-2f, -2f);
            RectTransform handle = UiPanel("Handle", area, new Color(0.75f, 0.62f, 0.38f, 0.95f), raycastTarget: true);
            handle.offsetMin = handle.offsetMax = Vector2.zero;
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            var colors = scrollbar.colors;
            colors.highlightedColor = new Color(1.25f, 1.2f, 1.1f);
            colors.pressedColor = new Color(1.4f, 1.3f, 1.1f);
            scrollbar.colors = colors;

            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scroll.verticalScrollbarSpacing = 0f;
            root.gameObject.AddComponent<ScrollUserInput>();
            bar.gameObject.AddComponent<ScrollUserInput>();
            return (scroll, root, content);
        }

        private static (Button, Text) UiButton(string name, Transform parent, string label, Font font)
        {
            RectTransform rect = UiPanel(name, parent, new Color(0.25f, 0.2f, 0.12f, 1f), raycastTarget: true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            Text text = UiText("Label", rect, font, FontStyle.Bold, new Color(1f, 0.92f, 0.7f));
            text.text = label;
            text.alignment = TextAnchor.MiddleCenter;
            var t = (RectTransform)text.transform;
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = t.offsetMax = Vector2.zero;
            return (button, text);
        }

        /// <summary>A button whose label is a text of the game: <paramref name="key"/> in Resources/Localization (#43).</summary>
        private static (Button, Text) UiTextButton(string name, Transform parent, string key, Font font)
        {
            (Button button, Text label) = UiButton(name, parent, "", font);
            ShowText(label, key);
            return (button, label);
        }

        /// <summary>The label shows the text of <paramref name="key"/> in the game's language; the scene file holds the English.</summary>
        private static void ShowText(Text label, string key)
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>(EnglishTexts);
            var localized = label.gameObject.AddComponent<LocalizedText>();
            var so = new SerializedObject(localized);
            so.FindProperty("_key").stringValue = key;
            so.ApplyModifiedPropertiesWithoutUndo();
            label.text = new Language(file.text).Find(key, default)
                         ?? throw new InvalidOperationException($"{EnglishTexts} has no text '{key}'.");
        }

        private const string EnglishTexts = "Assets/_Project/Resources/" + Languages.ResourceFolder + "/" + Language.SourceCode + ".txt";

        private static RectTransform UiPanel(string name, Transform parent, Color color, bool raycastTarget)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycastTarget;
            return (RectTransform)go.transform;
        }

        /// <summary>The UI font (owner, PR #34): Noto Sans with its real bold and italic faces, never Unity's built-in font.</summary>
        private static Font UiFont() =>
            AssetDatabase.LoadAssetAtPath<Font>(UiStyle.FontAssetPath)
            ?? throw new InvalidOperationException($"The UI font is missing: {UiStyle.FontAssetPath}");

        private static Text UiText(string name, Transform parent, Font font, FontStyle style, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = UiStyle.FontSize; // one size for every UI text (owner, PR #33)
            text.fontStyle = style;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void FitToContent(GameObject go, bool horizontal)
        {
            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = horizontal ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}
