using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Interaction
{
    /// <summary>
    /// Placeholder uGUI for interactions: a hover label that follows the hovered object, and a popup (title + body) that
    /// is also an object's action menu (#30): one action per row under the text, a one-time hint, and a way to the
    /// journal to present a topic. Readable at any window size (owner, PR #33): a fixed font size, and the popup's width
    /// and the list's height are fitted to the screen every frame, so it is always fully on screen; the list scrolls
    /// only if it can't fit. Holds no rules about when to show or hide, or what the actions do: the callers do.
    /// </summary>
    public sealed class InteractionUi : MonoBehaviour
    {
        [SerializeField] private RectTransform _hoverLabel;
        [SerializeField] private Text _hoverText;
        [SerializeField] private GameObject _popup;
        [SerializeField] private Text _popupTitle;
        [SerializeField] private Text _popupBody;

        [Header("Action menu (#30)")]
        [Tooltip("The investigator's own line that teaches presenting to objects, once. Optional.")]
        [SerializeField] private Text _popupHint;
        [SerializeField] private RectTransform _actionParent;
        [Tooltip("Inactive template, cloned once per action.")]
        [SerializeField] private Button _actionTemplate;
        [Tooltip("Opens the journal to present a topic to the object. Optional.")]
        [SerializeField] private Button _journalButton;
        [Tooltip("The list's scroll view; its LayoutElement's height is fitted to the screen. Optional.")]
        [SerializeField] private ScrollRect _actionScroll;
        [SerializeField] private LayoutElement _actionListSize;
        [SerializeField, Min(100f)] private float _maxPopupWidth = 560f;
        [SerializeField, Min(0f)] private float _screenMargin = 16f;

        private readonly List<Button> _actionButtons = new();
        private readonly List<string> _actionLabels = new();

        public bool IsHoverLabelVisible => _hoverLabel != null && _hoverLabel.gameObject.activeSelf;
        public string HoverLabelText => _hoverText != null ? _hoverText.text : null;
        public bool IsPopupOpen => _popup != null && _popup.activeSelf;
        public string PopupTitle => _popupTitle != null ? _popupTitle.text : null;
        public string PopupBody => _popupBody != null ? _popupBody.text : null;
        /// <summary>The hint line on screen; empty when none shows.</summary>
        public string PopupHint => _popupHint != null && _popupHint.gameObject.activeSelf ? _popupHint.text : string.Empty;
        /// <summary>The action buttons on screen, in order ("Look" first).</summary>
        public IReadOnlyList<string> ActionLabels => _actionLabels;
        public IReadOnlyList<Button> ActionButtons => _actionButtons;
        public RectTransform PopupRect => _popup != null ? (RectTransform)_popup.transform : null;
        /// <summary>The visible part of the action list (its scroll view's viewport); null without one.</summary>
        public RectTransform ActionViewport => _actionScroll != null ? _actionScroll.viewport : null;

        private void LateUpdate()
        {
            if (IsPopupOpen) FitToScreen();
        }

        /// <summary>
        /// The popup's width is at most its maximum and never wider than the screen; the action list is as tall as its
        /// rows, but no taller than the screen leaves room for (then it scrolls). Public so tests can apply it at once.
        /// </summary>
        public void FitToScreen()
        {
            if (_popup == null) return;
            var popup = (RectTransform)_popup.transform;
            var canvas = (RectTransform)popup.parent;
            Vector2 screen = canvas.rect.size;
            float width = Mathf.Min(_maxPopupWidth, screen.x - 2f * _screenMargin);
            if (!Mathf.Approximately(popup.sizeDelta.x, width)) popup.sizeDelta = new Vector2(width, popup.sizeDelta.y);
            if (_actionListSize == null || _actionParent == null) return;

            LayoutRebuilder.ForceRebuildLayoutImmediate(_actionParent);
            float rows = LayoutUtility.GetPreferredHeight(_actionParent);
            LayoutRebuilder.ForceRebuildLayoutImmediate(popup);
            float others = LayoutUtility.GetPreferredHeight(popup) - (_actionParent.gameObject.activeInHierarchy ? _actionListSize.preferredHeight : 0f);
            float room = Mathf.Max(40f, screen.y - 2f * _screenMargin - others);
            float height = Mathf.Min(rows, room);
            if (Mathf.Abs(_actionListSize.preferredHeight - height) > 0.5f)
            {
                _actionListSize.preferredHeight = height;
                LayoutRebuilder.ForceRebuildLayoutImmediate(popup);
            }
        }

        private void Awake()
        {
            if (_actionTemplate != null) _actionTemplate.gameObject.SetActive(false);
            if (_journalButton != null) _journalButton.onClick.AddListener(OpenJournal);
            HideHover();
            HidePopup();
        }

        public void ShowHover(string text, Vector2 screenPosition)
        {
            if (_hoverLabel == null) return;
            _hoverText.text = text;
            var canvasRect = (RectTransform)_hoverLabel.parent;
            Canvas canvas = canvasRect.GetComponentInParent<Canvas>();
            Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, screenPosition, uiCamera, out Vector3 world))
                _hoverLabel.position = world;
            _hoverLabel.gameObject.SetActive(true);
        }

        public void HideHover()
        {
            if (_hoverLabel != null) _hoverLabel.gameObject.SetActive(false);
        }

        /// <summary>A plain popup: title and text, no actions, no hint, no way to the journal (the talk placeholder).</summary>
        public void ShowPopup(string title, string body)
        {
            if (_popup == null) return;
            _popupTitle.text = title;
            SetBody(body);
            SetHint(null);
            SetActions(null, null);
            if (_journalButton != null) _journalButton.gameObject.SetActive(false);
            _popup.SetActive(true);
        }

        /// <summary>
        /// An object's popup (#30): its name, no text yet, one button per action (none when Look is all it offers and it
        /// was looked at straight away), and the way to the journal to present something to it.
        /// </summary>
        public void ShowMenu(string title, IReadOnlyList<string> actions, Action<int> onChoose, string hint)
        {
            if (_popup == null) return;
            _popupTitle.text = title;
            SetBody(null);
            SetHint(hint);
            SetActions(actions, onChoose);
            if (_journalButton != null) _journalButton.gameObject.SetActive(true);
            _popup.SetActive(true);
        }

        /// <summary>What the last action (or presenting) showed. Empty hides the text.</summary>
        public void SetBody(string body)
        {
            if (_popupBody == null) return;
            _popupBody.text = body ?? string.Empty;
            _popupBody.gameObject.SetActive(!string.IsNullOrEmpty(body));
        }

        public void SetHint(string hint)
        {
            if (_popupHint == null) return;
            _popupHint.text = hint ?? string.Empty;
            _popupHint.gameObject.SetActive(!string.IsNullOrEmpty(hint));
        }

        /// <summary>Replaces the action buttons. Null or empty: none.</summary>
        public void SetActions(IReadOnlyList<string> labels, Action<int> onChoose)
        {
            foreach (Button b in _actionButtons)
                if (b != null)
                {
                    b.gameObject.SetActive(false);
                    Destroy(b.gameObject);
                }
            _actionButtons.Clear();
            _actionLabels.Clear();
            bool any = labels != null && labels.Count > 0;
            GameObject list = _actionScroll != null ? _actionScroll.gameObject : _actionParent != null ? _actionParent.gameObject : null;
            if (list != null) list.SetActive(any);
            if (!any) return;

            for (int i = 0; i < labels.Count; i++)
            {
                _actionLabels.Add(labels[i]);
                if (_actionTemplate == null || _actionParent == null) continue;
                Button button = Instantiate(_actionTemplate, _actionParent);
                button.name = $"Action{i + 1}";
                button.GetComponentInChildren<Text>().text = labels[i];
                int index = i;
                button.onClick.AddListener(() => onChoose?.Invoke(index));
                button.gameObject.SetActive(true);
                _actionButtons.Add(button);
            }

            if (_actionScroll != null) _actionScroll.verticalNormalizedPosition = 1f; // the top: "Look" first
            if (IsPopupOpen) FitToScreen();
        }

        public void HidePopup()
        {
            if (_popup != null) _popup.SetActive(false);
        }

        /// <summary>The journal, on its Notes tab, to pick a topic to present.</summary>
        private void OpenJournal()
        {
            var journal = FindAnyObjectByType<Investigation.JournalUi>(FindObjectsInactive.Include);
            if (journal != null) journal.ShowTab(Investigation.JournalUi.Tab.Notes);
        }
    }
}
