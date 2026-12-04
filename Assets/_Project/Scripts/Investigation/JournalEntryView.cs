using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RpgGame.Dialogue;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// One topic in the journal (#29): its title and its lines, one bullet each. During a conversation it also has a
    /// Present button and can be dragged onto the dialogue window (#24); a topic already presented to that person is
    /// marked "(shown)". A "noted" marker opens it with the lines it noted highlighted.
    /// </summary>
    public sealed class JournalEntryView : MonoBehaviour
    {
        public const string PresentLabel = "Present";
        public const string PresentedMark = "(shown)";
        public const string Bullet = "• ";
        public const string HighlightMark = "» ";
        public const string HighlightColour = "#FFE08A";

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
        private List<JournalLine> _lines = new();
        private readonly HashSet<string> _highlighted = new(); // clue ids whose lines are highlighted

        public string TopicId { get; private set; }
        /// <summary>The title as shown (with the debug view's id, if on).</summary>
        public string Title => _title != null ? _title.text : null;
        /// <summary>The Present button's label as shown.</summary>
        public string PresentLabelText => _presentLabel != null ? _presentLabel.text : null;
        /// <summary>The lines as shown (rich text: bullets, highlight, ids while the debug view is on).</summary>
        public string Body => _body != null ? _body.text : null;
        /// <summary>The topic's lines, in the order shown.</summary>
        public IReadOnlyList<JournalLine> Lines => _lines;

        /// <summary>Opened from a "noted" marker: some of its lines are highlighted.</summary>
        public bool IsHighlighted => _highlighted.Count > 0;

        /// <summary>The ids of the lines shown highlighted.</summary>
        public IEnumerable<string> HighlightedLineIds => _lines.Where(l => _highlighted.Contains(l.ClueId)).Select(l => l.Id);

        /// <summary>
        /// The plain text of a clue's lines in this topic (its text, then its skill finding on the next line); null if it
        /// has none here. A contradiction reads as its two statements, one per line.
        /// </summary>
        public string LineText(string clueId)
        {
            List<string> texts = _lines.Where(l => l.ClueId == clueId).Select(l => l.Text).ToList();
            return texts.Count == 0 ? null : string.Join("\n", texts);
        }

        /// <summary>The Present button is on screen (a conversation is open).</summary>
        public bool IsPresentShown => _presentButton != null && _presentButton.gameObject.activeSelf;
        /// <summary>The Present button can be pressed now.</summary>
        public bool CanPresent => IsPresentShown && _presentButton.interactable;
        /// <summary>Marked as already presented to the person being talked to.</summary>
        public bool IsMarkedPresented { get; private set; }
        public Button PresentButton => _presentButton;
        public PresentDragSource DragSource => _drag;

        public void Show(string topicId, string title, IReadOnlyList<JournalLine> lines)
        {
            TopicId = topicId;
            _plainTitle = title ?? string.Empty;
            _lines = lines != null ? new List<JournalLine>(lines) : new List<JournalLine>();
            ShowTitle();
            ShowBody();
            if (_drag != null) _drag.Set(topicId, title, () => CanPresent);
        }

        /// <summary>
        /// Opened from a conversation's "noted" marker: the lines of these clues are marked and coloured, and so is the
        /// title, so the eye finds them. Null or empty: nothing highlighted.
        /// </summary>
        public void SetHighlighted(IEnumerable<string> clueIds)
        {
            _highlighted.Clear();
            if (clueIds != null)
                foreach (string id in clueIds)
                    if (_lines.Exists(l => l.ClueId == id)) _highlighted.Add(id);
            ShowTitle();
            ShowBody();
        }

        /// <summary>The title, marked if highlighted, with the topic's id while the debug view is on.</summary>
        private void ShowTitle()
        {
            if (_title != null) _title.text = (IsHighlighted ? HighlightMark : "") + DebugIds.Tag(TopicId) + _plainTitle;
        }

        /// <summary>One bullet per line, a highlighted line marked and coloured; each line's id while the debug view is on.</summary>
        private void ShowBody()
        {
            if (_body == null) return;
            var sb = new StringBuilder();
            foreach (JournalLine line in _lines)
            {
                if (sb.Length > 0) sb.Append('\n');
                string text = DebugIds.Tag(line.Id) + ClueText.Display(line);
                if (_highlighted.Contains(line.ClueId)) sb.Append($"<color={HighlightColour}>{HighlightMark}{text}</color>");
                else sb.Append(Bullet).Append(text);
            }

            _body.text = sb.ToString();
        }

        private void ShowPresentLabel()
        {
            if (_presentLabel == null) return;
            string label = DebugIds.Link(PresentLabel, TopicId);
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
            ShowBody();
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
            _onPresent(TopicId);
            return true;
        }
    }
}
