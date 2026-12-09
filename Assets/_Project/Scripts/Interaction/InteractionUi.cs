using System;
using System.Collections.Generic;
using RpgGame.Dialogue;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Interaction
{
    /// <summary>
    /// Placeholder uGUI for interactions: a hover label that follows the hovered object, and the object window.
    /// <para>
    /// The object window works like talking to someone (owner, PR #33). It is built by the same builder code as the
    /// dialogue window and has the same layout: a fixed-size panel that never grows or shrinks, the object's name, a
    /// scrollable history of what was shown about it (newest at the bottom, with the dialogue's scroll rules), the actions
    /// as the options list below, and the Present line. Every text uses the shared UI font size (<see cref="UiStyle"/>).
    /// </para>
    /// It holds no rules about when to show or hide, or what the actions do: the callers do.
    /// </summary>
    public sealed class InteractionUi : MonoBehaviour
    {
        [SerializeField] private RectTransform _hoverLabel;
        [SerializeField] private Text _hoverText;
        [SerializeField] private GameObject _popup;
        [SerializeField] private Text _popupTitle;

        [Header("Object window (#30, PR #33)")]
        [Tooltip("What was shown about this object so far: the same view as the dialogue's history.")]
        [SerializeField] private ConversationHistoryView _history;
        [SerializeField] private RectTransform _actionParent;
        [Tooltip("Inactive template, cloned once per action.")]
        [SerializeField] private Button _actionTemplate;
        [Tooltip("Opens the journal to present a topic to the object. Optional.")]
        [SerializeField] private Button _journalButton;

        private readonly List<Button> _actionButtons = new();
        private readonly List<string> _actionLabels = new();
        private readonly List<bool> _actionAsked = new();
        private IReadOnlyList<ConversationEntry> _shown = Array.Empty<ConversationEntry>();

        public bool IsHoverLabelVisible => _hoverLabel != null && _hoverLabel.gameObject.activeSelf;
        public string HoverLabelText => _hoverText != null ? _hoverText.text : null;

        /// <summary>The id of the history line that teaches presenting to objects (shown once, in the investigator's voice).</summary>
        public const string HintId = "hint";
        public bool IsPopupOpen => _popup != null && _popup.activeSelf;
        public string PopupTitle => _popupTitle != null ? _popupTitle.text : null;
        /// <summary>The title's text component, so tests can check the conversation's title looks the same (#39).</summary>
        public Text PopupTitleText => _popupTitle;

        /// <summary>
        /// The newest description shown in this visit (the last line since the window was opened on this object); empty if
        /// nothing has been shown yet in this visit.
        /// </summary>
        public string PopupBody
        {
            get
            {
                for (int i = _shown.Count - 1; i >= 0; i--)
                {
                    ConversationEntry e = _shown[i];
                    if (e.Kind == ConversationEntryKind.Break) break;
                    if (e.Kind == ConversationEntryKind.Line && e.Id != HintId) return e.Text;
                }

                return string.Empty;
            }
        }

        /// <summary>The hint line in this visit's history; empty when it wasn't shown in this visit.</summary>
        public string PopupHint
        {
            get
            {
                for (int i = _shown.Count - 1; i >= 0; i--)
                {
                    if (_shown[i].Kind == ConversationEntryKind.Break) break;
                    if (_shown[i].Id == HintId) return _shown[i].Text;
                }

                return string.Empty;
            }
        }
        /// <summary>The action buttons on screen, in order ("Look" first).</summary>
        public IReadOnlyList<string> ActionLabels => _actionLabels;
        public IReadOnlyList<Button> ActionButtons => _actionButtons;
        /// <summary>For each action on screen: already done, so shown dimmed with "(asked)" (still clickable).</summary>
        public IReadOnlyList<bool> ActionAsked => _actionAsked;
        public RectTransform PopupRect => _popup != null ? (RectTransform)_popup.transform : null;
        public ConversationHistoryView History => _history;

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
            KeepOnScreen(canvasRect);
        }

        /// <summary>
        /// #8: the whole label stays on screen, so a name is never cut off by the screen's edge (the gate, Hollen by the
        /// fence). It is sized to its text first.
        /// </summary>
        private void KeepOnScreen(RectTransform canvasRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_hoverLabel);
            Vector2 size = _hoverLabel.rect.size, screen = canvasRect.rect.size, pivot = _hoverLabel.pivot;
            if (screen.x <= 0f || screen.y <= 0f) return;
            Vector3 local = canvasRect.InverseTransformPoint(_hoverLabel.position);
            // Canvas-local position of the label's pivot, measured from the canvas's bottom-left corner.
            Vector2 p = new Vector2(local.x, local.y) - canvasRect.rect.min;
            p.x = Mathf.Clamp(p.x, size.x * pivot.x, Mathf.Max(size.x * pivot.x, screen.x - size.x * (1f - pivot.x)));
            p.y = Mathf.Clamp(p.y, size.y * pivot.y, Mathf.Max(size.y * pivot.y, screen.y - size.y * (1f - pivot.y)));
            _hoverLabel.position = canvasRect.TransformPoint(p + canvasRect.rect.min);
        }

        /// <summary>The label's corners on screen (for tests: it stays inside the screen).</summary>
        public Rect HoverLabelScreenRect
        {
            get
            {
                if (_hoverLabel == null) return default;
                var corners = new Vector3[4];
                _hoverLabel.GetWorldCorners(corners);
                Canvas canvas = _hoverLabel.GetComponentInParent<Canvas>();
                Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
        }

        /// <summary>The hover label's text component (tests check its size and font).</summary>
        public Text HoverText => _hoverText;

        /// <summary>Number keys pick an action, as in the dialogue.</summary>
        private void Update()
        {
            Keyboard k = Keyboard.current;
            if (k == null || !IsPopupOpen) return;
            for (int i = 0; i < _actionButtons.Count && i < 9; i++)
                if (k[Key.Digit1 + i].wasPressedThisFrame && _actionButtons[i] != null) _actionButtons[i].onClick.Invoke();
        }

        public void HideHover()
        {
            if (_hoverLabel != null) _hoverLabel.gameObject.SetActive(false);
        }

        /// <summary>A plain window: a name and one line, no actions, no hint, no way to the journal (the talk placeholder).</summary>
        public void ShowPopup(string title, string body)
        {
            if (_popup == null) return;
            _popupTitle.text = title;
            SetActions(null, null, null);
            if (_journalButton != null) _journalButton.gameObject.SetActive(false);
            _popup.SetActive(true);
            ShowHistory(new[] { new ConversationEntry { Kind = ConversationEntryKind.Line, Text = body ?? string.Empty } }, jumpToNewest: true);
        }

        /// <summary>
        /// An object's window: its name, what was shown about it so far, one button per action (none when Look is all it
        /// offers and it is looked at straight away), and the way to the journal to present something to it.
        /// </summary>
        public void ShowMenu(string title, IReadOnlyList<ConversationEntry> history, IReadOnlyList<string> actions,
                             IReadOnlyList<bool> asked, Action<int> onChoose)
        {
            if (_popup == null) return;
            _popupTitle.text = title;
            SetActions(actions, asked, onChoose);
            if (_journalButton != null) _journalButton.gameObject.SetActive(true);
            _popup.SetActive(true);
            ShowHistory(history, jumpToNewest: true);
        }

        /// <summary>Shows the object's history again (a description was added): newest at the bottom, as the dialogue does.</summary>
        public void ShowHistory(IReadOnlyList<ConversationEntry> history, bool jumpToNewest = false)
        {
            _shown = history ?? Array.Empty<ConversationEntry>();
            if (_history != null && IsPopupOpen) _history.Show(_shown, null, jumpToNewest);
        }

        /// <summary>
        /// Replaces the action buttons, styled as the dialogue's options (<see cref="OptionStyle"/>): numbered, and those
        /// in <paramref name="asked"/> dimmed with "(asked)", still clickable, in their place. Null or empty: none.
        /// </summary>
        public void SetActions(IReadOnlyList<string> labels, IReadOnlyList<bool> asked, Action<int> onChoose)
        {
            foreach (Button b in _actionButtons)
                if (b != null)
                {
                    b.gameObject.SetActive(false);
                    Destroy(b.gameObject);
                }
            _actionButtons.Clear();
            _actionLabels.Clear();
            _actionAsked.Clear();
            bool any = labels != null && labels.Count > 0;
            if (_actionParent != null) _actionParent.gameObject.SetActive(any);
            if (!any) return;

            for (int i = 0; i < labels.Count; i++)
            {
                bool done = asked != null && i < asked.Count && asked[i];
                _actionLabels.Add(labels[i]);
                _actionAsked.Add(done);
                if (_actionTemplate == null || _actionParent == null) continue;
                Button button = Instantiate(_actionTemplate, _actionParent);
                button.name = $"Action{i + 1}";
                OptionStyle.ApplyAction(button.GetComponentInChildren<Text>(), i, labels[i], done); // dimmed, no "(asked)" (owner, PR #34)
                int index = i;
                button.onClick.AddListener(() => onChoose?.Invoke(index));
                button.gameObject.SetActive(true);
                _actionButtons.Add(button);
            }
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
