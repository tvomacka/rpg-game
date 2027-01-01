using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RpgGame.Dialogue;
using RpgGame.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// One topic in the journal (#29): its title and its lines, one bullet each. While talking to someone or using an
    /// object, the whole entry is the handle to drag onto that window to present it (#24; owner, PR #40: no Present
    /// button, so a click never presents by mistake); a topic already presented there is marked "(shown)" after its title.
    /// A "noted" marker opens it with the lines it noted highlighted.
    /// </summary>
    public sealed class JournalEntryView : MonoBehaviour
    {
        public static string PresentedMark => GameText.Get("journal.shown");
        public const string PresentedColour = "#9E9A8F";
        public const string Bullet = "• ";
        public const string HighlightMark = "» ";
        public const string HighlightColour = "#FFE08A";

        [SerializeField] private Text _title;
        [SerializeField] private Text _body;
        [Tooltip("The whole entry: dragged onto the dialogue window or an object's window to present the topic.")]
        [SerializeField] private PresentDragSource _drag;

        private string _plainTitle = string.Empty;
        private List<JournalLine> _lines = new();
        private readonly HashSet<string> _highlighted = new(); // clue ids whose lines are highlighted

        public string TopicId { get; private set; }
        /// <summary>The title as shown (with the debug view's id, if on).</summary>
        public string Title => _title != null ? _title.text : null;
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

        /// <summary>There is someone or something to present to (a conversation or an object's window is open).</summary>
        public bool HasPresentTarget { get; private set; }
        /// <summary>Dragging the entry onto that window presents it now (the person's questions are up).</summary>
        public bool CanPresent { get; private set; }
        /// <summary>Marked as already presented to the person being talked to.</summary>
        public bool IsMarkedPresented { get; private set; }
        public PresentDragSource DragSource => _drag;

        public void Show(string topicId, string title, IReadOnlyList<JournalLine> lines)
        {
            TopicId = topicId;
            _plainTitle = title ?? string.Empty;
            _lines = lines != null ? new List<JournalLine>(lines) : new List<JournalLine>();
            ShowTitle();
            ShowBody();
            if (_drag != null)
            {
                _drag.Set(topicId, title, () => CanPresent);
                _drag.ShowAsHandle(HasPresentTarget);
            }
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

        /// <summary>
        /// The title, marked if highlighted, with the topic's id while the debug view is on, and "(shown)" after it once
        /// presented to whoever is presented to now.
        /// </summary>
        private void ShowTitle()
        {
            if (_title == null) return;
            string shown = IsMarkedPresented ? $"  <color={PresentedColour}>{PresentedMark}</color>" : "";
            _title.text = (IsHighlighted ? HighlightMark : "") + DebugIds.Tag(TopicId) + _plainTitle + shown;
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
        }

        /// <summary>
        /// Presenting: <paramref name="target"/> is someone or something to present to (the entry then reads as a handle
        /// to drag), <paramref name="enabled"/> whether a drop presents it now, <paramref name="presented"/> whether it was
        /// already presented there ("(shown)" after the title).
        /// </summary>
        public void SetPresent(bool target, bool enabled, bool presented)
        {
            HasPresentTarget = target;
            CanPresent = target && enabled;
            IsMarkedPresented = target && presented;
            if (_drag != null) _drag.ShowAsHandle(target);
            ShowTitle();
        }
    }
}
