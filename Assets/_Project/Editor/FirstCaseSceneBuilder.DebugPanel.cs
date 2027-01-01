using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Editor
{
    /// <summary>The Debug panel (decision: debug-panel) and its sections.</summary>
    public static partial class FirstCaseSceneBuilder
    {
        /// <summary>
        /// The Debug panel, top right under the Journal button: an always-active root with the open/collapse button and
        /// <see cref="DebugPanel"/>, and a collapsible body of labelled sections. Returns the root and the "Skills" and
        /// "Ids" sections. To add a section, call <see cref="DebugSection"/> on the body here.
        /// </summary>
        private static (RectTransform Root, Transform Skills, Transform Ids, Transform Case, Transform Language) BuildDebugPanel(Transform canvas, Font font)
        {
            var root = new GameObject("Debug", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            root.SetParent(canvas, false);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.one;
            root.anchoredPosition = new Vector2(-32f, -32f - UiStyle.Px(56f) - 12f); // under the Journal button
            root.sizeDelta = new Vector2(380f, 0f);
            var rootLayout = root.GetComponent<VerticalLayoutGroup>();
            rootLayout.spacing = UiStyle.Px(4f);
            rootLayout.childControlWidth = rootLayout.childControlHeight = true;
            rootLayout.childForceExpandWidth = true;
            rootLayout.childForceExpandHeight = false;
            FitToContent(root.gameObject, horizontal: false);

            (Button open, Text openLabel) = UiButton("DebugButton", root, "Debug (F4)", font);
            open.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            open.GetComponent<Image>().color = new Color(0.3f, 0.1f, 0.08f, 1f);

            RectTransform body = UiPanel("Body", root, new Color(0.15f, 0.05f, 0.05f, 1f), raycastTarget: true);
            var bodyLayout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyLayout.padding = UiStyle.Pad(10, 10, 8, 10);
            bodyLayout.spacing = UiStyle.Px(10f);
            bodyLayout.childControlWidth = bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;
            Transform skills = DebugSection(body, "Skills", font);
            Transform ids = DebugSection(body, "Ids", font);
            Transform caseSection = DebugSection(body, "Case", font);
            Transform languageSection = DebugSection(body, "Language", font);
            Transform versionSection = DebugSection(body, "Version", font); // #31: filled in at runtime
            Text version = UiText("Text", versionSection, font, FontStyle.Normal, new Color(0.92f, 0.9f, 0.86f));
            body.gameObject.SetActive(false); // collapsed by default

            var panel = root.gameObject.AddComponent<DebugPanel>();
            SetRef(panel, "_versionText", version);
            SetRef(panel, "_body", body.gameObject);
            SetRef(panel, "_openButton", open);
            SetRef(panel, "_openLabel", openLabel);
            return (root, skills, ids, caseSection, languageSection);
        }

        /// <summary>A labelled section of the Debug panel; its controls go in the returned transform, under the label.</summary>
        private static Transform DebugSection(Transform body, string title, Font font)
        {
            var section = new GameObject(DebugPanel.SectionPrefix + title, typeof(RectTransform), typeof(VerticalLayoutGroup));
            section.transform.SetParent(body, false);
            var layout = section.GetComponent<VerticalLayoutGroup>();
            layout.spacing = UiStyle.Px(6f);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            UiText("Heading", section.transform, font, FontStyle.Bold, new Color(1f, 0.7f, 0.6f)).text = title;
            return section.transform;
        }

        /// <summary>The Debug panel's "Language" section (#43): the next language, the next gender; labelled at runtime.</summary>
        private static void BuildDebugLanguageSection(Transform section, Font font)
        {
            (Button language, Text languageLabel) = UiButton("Language", section, "", font);
            (Button gender, Text genderLabel) = UiButton("Gender", section, "", font);
            language.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            gender.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            var debugLanguage = section.gameObject.AddComponent<DebugLanguageSection>();
            SetRef(debugLanguage, "_languageButton", language);
            SetRef(debugLanguage, "_languageLabel", languageLabel);
            SetRef(debugLanguage, "_genderButton", gender);
            SetRef(debugLanguage, "_genderLabel", genderLabel);
        }

        /// <summary>The Debug panel's "Case" section: a toggle, then (collapsed by default) the picks, their ending and a button to the panel.</summary>
        private static void BuildDebugCaseSection(Transform section, Font font, CloseCaseUi close)
        {
            (Button toggle, Text toggleLabel) = UiButton("Toggle", section, "Show case state", font);
            toggle.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            content.transform.SetParent(section, false);
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = UiStyle.Px(6f);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            Text status = UiText("Status", content.transform, font, FontStyle.Normal, new Color(0.92f, 0.9f, 0.86f));
            (Button open, _) = UiButton("OpenCloseCase", content.transform, "Open Close the case", font);
            open.gameObject.AddComponent<LayoutElement>().preferredHeight = UiStyle.Px(40f);
            content.SetActive(false);

            var debugCase = section.gameObject.AddComponent<DebugCaseSection>();
            SetRef(debugCase, "_closeCase", close);
            SetRef(debugCase, "_toggleButton", toggle);
            SetRef(debugCase, "_toggleLabel", toggleLabel);
            SetRef(debugCase, "_content", content);
            SetRef(debugCase, "_status", status);
            SetRef(debugCase, "_openPanelButton", open);
        }
    }
}
