using System;
using RpgGame.Dialogue;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// One clue in the journal: title and text. During a conversation it also has a Present button and can be dragged
    /// onto the dialogue window (#24); an entry already presented to that person is marked "(shown)".
    /// </summary>
    public sealed class JournalEntryView : MonoBehaviour
    {
        public const string PresentLabel = "Present";
        public const string PresentedMark = "(shown)";

        [SerializeField] private Text _title;
        [SerializeField] private Text _body;
        [Tooltip("Shown only during a conversation. Optional.")]
        [SerializeField] private Button _presentButton;
        [SerializeField] private Text _presentLabel;
        [SerializeField] private PresentDragSource _drag;
        [SerializeField] private Color _presentColor = new(1f, 0.92f, 0.7f, 1f);
        [SerializeField] private Color _presentedColor = new(0.62f, 0.6f, 0.56f, 1f);

        private Action<string> _onPresent;
        private string _plainTitle = string.Empty;
        private bool _presented;

        public string ClueId { get; private set; }
        /// <summary>The title as shown (with the debug view's id, if on).</summary>
        public string Title => _title != null ? _title.text : null;
        /// <summary>The Present button's label as shown.</summary>
        public string PresentLabelText => _presentLabel != null ? _presentLabel.text : null;
        public string Body => _body != null ? _body.text : null;

        public bool IsHighlighted { get; private set; }

        /// <summary>The Present button is on screen (a conversation is open).</summary>
        public bool IsPresentShown => _presentButton != null && _presentButton.gameObject.activeSelf;
        /// <summary>The Present button can be pressed now.</summary>
        public bool CanPresent => IsPresentShown && _presentButton.interactable;
        /// <summary>Marked as already presented to the person being talked to.</summary>
        public bool IsMarkedPresented { get; private set; }
        public Button PresentButton => _presentButton;
        public PresentDragSource DragSource => _drag;

        public void Show(string clueId, string title, string body)
        {
            ClueId = clueId;
            _plainTitle = title ?? string.Empty;
            if (_body != null) _body.text = body;
            ShowTitle();
            if (_drag != null) _drag.Set(clueId, title, () => CanPresent);
        }

        /// <summary>Opened from a conversation's "noted" marker: the title is marked so the eye finds it.</summary>
        public void SetHighlighted(bool on)
        {
            IsHighlighted = on;
            ShowTitle();
        }

        /// <summary>The title, marked if highlighted, with the entry's id while the debug view is on.</summary>
        private void ShowTitle()
        {
            if (_title != null) _title.text = (IsHighlighted ? "» " : "") + DebugIds.Tag(ClueId) + _plainTitle;
        }

        private void ShowPresentLabel()
        {
            if (_presentLabel == null) return;
            string label = DebugIds.Link(PresentLabel, ClueId);
            _presentLabel.text = _presented ? $"{label}  <size=16>{PresentedMark}</size>" : label;
            _presentLabel.color = _presented ? _presentedColor : _presentColor;
            if (_presentButton != null && _presentButton.TryGetComponent(out LayoutElement size))
                size.preferredWidth = Mathf.Max(190f, _presentLabel.preferredWidth + 24f); // the debug view's longer label fits
        }

        private void OnEnable()
        {
            DebugIds.Changed += Redraw;
            Redraw(); // switched while this tab was hidden
        }
        private void OnDisable() => DebugIds.Changed -= Redraw;

        private void Redraw()
        {
            ShowTitle();
            ShowPresentLabel();
        }

        /// <summary>
        /// The Present button: hidden outside a conversation (<paramref name="shown"/>), pressable only while the
        /// person's questions are up (<paramref name="enabled"/>), dimmed and marked once presented to them.
        /// </summary>
        public void SetPresent(bool shown, bool enabled, bool presented, Action<string> onPresent)
        {
            _onPresent = onPresent;
            IsMarkedPresented = shown && presented;
            if (_presentButton == null) return;
            _presentButton.gameObject.SetActive(shown);
            _presentButton.interactable = enabled;
            _presented = presented;
            ShowPresentLabel();
        }

        private void Awake()
        {
            if (_presentButton != null) _presentButton.onClick.AddListener(() => ClickPresent());
        }

        /// <summary>What pressing Present does (also for tests, without faking a pointer). False if it can't be pressed now.</summary>
        public bool ClickPresent()
        {
            if (!CanPresent || _onPresent == null) return false;
            _onPresent(ClueId);
            return true;
        }
    }
}
