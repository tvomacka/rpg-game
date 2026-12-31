using RpgGame.Dialogue;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Editor
{
    /// <summary>
    /// The window shared by talking to people (the Dialogue part) and using objects (the Interaction part), and the scrolling
    /// history it shares with the journal's Conversations tab.
    /// </summary>
    public static partial class FirstCaseSceneBuilder
    {
        /// <summary>
        /// The parts of a conversation-style window (see <see cref="BuildConversationWindow"/>).
        private struct ConversationWindow
        {
            public RectTransform Panel;
            public Text Title;
            public ConversationHistoryView History;
            public RectTransform Options;
            public Button OptionTemplate, Continue, PresentButton;
        }

        /// <summary>
        /// The window used for talking to people and for using objects (owner, PR #33: interacting with objects behaves
        /// like talking): a fixed-size panel right of centre (clear of the journal on the left, which ends at 552 of 1920,
        /// so entries can be dragged onto it), a title (the person's or object's name, #39), a scrollable history (newest at the
        /// bottom), the options below it, optionally a Continue button, and the Present line. It never resizes: the
        /// history takes whatever room is left and scrolls.
        /// </summary>
        private static ConversationWindow BuildConversationWindow(Transform canvas, Font font, bool withContinue)
        {
            var w = new ConversationWindow();
            RectTransform panel = UiPanel("Panel", canvas, UiStyle.PanelColor, raycastTarget: true);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(140f, 40f);
            panel.sizeDelta = new Vector2(1000f, 640f); // fixed: the history scrolls inside it
            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = UiStyle.Pad(32, 32, 22, 22);
            layout.spacing = UiStyle.Px(12f);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            w.Panel = panel;

            // The name of who or what the window is about, the same as its hover label (#8, #39); outside the history, so it never scrolls.
            w.Title = UiText("Title", panel, font, FontStyle.Bold, new Color(1f, 0.85f, 0.45f));

            // Everything shown so far, earlier visits included; newest at the bottom.
            w.History = BuildHistoryView(panel, font);

            var options = new GameObject("Options", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            options.SetParent(panel, false);
            var optionsLayout = options.GetComponent<VerticalLayoutGroup>();
            optionsLayout.spacing = UiStyle.Px(6f);
            optionsLayout.childControlWidth = optionsLayout.childControlHeight = true;
            optionsLayout.childForceExpandWidth = true;
            optionsLayout.childForceExpandHeight = false;
            w.Options = options;

            // Option template: a full-width button whose label wraps and sets its height.
            RectTransform option = UiPanel("OptionTemplate", options, new Color(0.2f, 0.16f, 0.1f, 1f), raycastTarget: true);
            var optionButton = option.gameObject.AddComponent<Button>();
            optionButton.targetGraphic = option.GetComponent<Image>();
            var optionColors = optionButton.colors;
            optionColors.highlightedColor = new Color(1.4f, 1.3f, 1f);
            optionButton.colors = optionColors;
            var optionLayout = option.gameObject.AddComponent<HorizontalLayoutGroup>();
            optionLayout.padding = UiStyle.Pad(16, 16, 5, 5);
            optionLayout.childControlWidth = optionLayout.childControlHeight = true;
            optionLayout.childForceExpandWidth = true;
            optionLayout.childForceExpandHeight = false;
            UiText("Label", option, font, FontStyle.Normal, new Color(1f, 0.92f, 0.7f));
            option.gameObject.SetActive(false);
            w.OptionTemplate = optionButton;

            if (withContinue)
            {
                (Button continueButton, _) = UiButton("Continue", panel, "Continue (Space)", font);
                continueButton.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(44f);
                w.Continue = continueButton;
            }

            // Presenting (#24): a way to the journal; the whole window takes dropped entries.
            (Button journalButton, _) = UiButton("PresentFromJournal", panel, "Present something from the journal (J)", font);
            journalButton.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(38f);
            journalButton.GetComponent<Image>().color = new Color(0.16f, 0.13f, 0.09f, 1f);
            w.PresentButton = journalButton;
            return w;
        }

        /// <summary>
        /// A conversation history: a masked scroll view whose content grows with its lines, and an inactive line
        /// template (wrapping text, then a small "noted" marker button per clue the line recorded).
        /// </summary>
        private static ConversationHistoryView BuildHistoryView(Transform parent, Font font)
        {
            (ScrollRect scroll, RectTransform view, RectTransform content) =
                ScrollView("History", parent, new Color(0f, 0f, 0f, 0.25f), UiStyle.Pad(14, 14, 10, 10), 8f);
            var element = view.gameObject.AddComponent<LayoutElement>();
            element.flexibleHeight = 1f;
            element.minHeight = 80f; // it scrolls: the options below get their full height first

            var entry = new GameObject("LineTemplate", typeof(RectTransform), typeof(VerticalLayoutGroup));
            entry.transform.SetParent(content, false);
            var entryLayout = entry.GetComponent<VerticalLayoutGroup>();
            entryLayout.spacing = UiStyle.Px(2f);
            entryLayout.childControlWidth = entryLayout.childControlHeight = true;
            entryLayout.childForceExpandWidth = false;
            entryLayout.childForceExpandHeight = false;
            Text text = UiText("Text", entry.transform, font, FontStyle.Normal, new Color(0.92f, 0.9f, 0.86f));
            text.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            RectTransform marker = UiPanel("Marker", entry.transform, new Color(0.3f, 0.25f, 0.12f, 1f), raycastTarget: true);
            var markerButton = marker.gameObject.AddComponent<Button>();
            markerButton.targetGraphic = marker.GetComponent<Image>();
            var markerSize = marker.gameObject.AddComponent<LayoutElement>();
            markerSize.preferredWidth = 260f;
            markerSize.preferredHeight = UiStyle.Px(32f);
            Text markerLabel = UiText("Label", marker, font, FontStyle.Italic, new Color(1f, 0.85f, 0.45f));
            markerLabel.text = ConversationHistoryView.MarkerLabel;
            markerLabel.alignment = TextAnchor.MiddleCenter;
            var labelRect = (RectTransform)markerLabel.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            marker.gameObject.SetActive(false);
            var entryView = entry.AddComponent<ConversationEntryView>();
            SetRef(entryView, "_text", text);
            SetRef(entryView, "_marker", markerButton);
            entry.SetActive(false);

            var history = view.gameObject.AddComponent<ConversationHistoryView>();
            SetRef(history, "_scroll", scroll);
            SetRef(history, "_content", content);
            SetRef(history, "_template", entryView);
            return history;
        }
    }
}
