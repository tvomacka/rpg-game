using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Dialogue
{
    /// <summary>
    /// One line in a <see cref="ConversationHistoryView"/>: its text, and a marker per clue it recorded. On the journal's
    /// Conversations tab during a conversation (#24), a line that recorded something is a handle: the whole line is
    /// dragged onto the dialogue window to present what it recorded (owner, PR #40: no Present button, so a click never
    /// presents).
    /// </summary>
    public sealed class ConversationEntryView : MonoBehaviour
    {
        [SerializeField] private Text _text;
        [Tooltip("Inactive template for the \"noted\" marker, cloned once per clue.")]
        [SerializeField] private Button _marker;

        private readonly List<Button> _markers = new();
        private readonly List<JournalNote> _notes = new();

        public string Text => _text != null ? _text.text : null;
        /// <summary>The journal topic each marker opens (#29), in order. Empty for a line that recorded nothing.</summary>
        public IReadOnlyList<string> MarkerTopicIds => _notes.ConvertAll(n => n.TopicId);
        /// <summary>What each marker opens: its topic and the lines it highlights.</summary>
        public IReadOnlyList<JournalNote> Notes => _notes;
        /// <summary>The drag handle (the whole line) while it can be presented from here; null otherwise.</summary>
        public PresentDragSource DragSource { get; private set; }

        /// <summary>
        /// The line and one "noted" marker per journal topic it recorded lines of (#29). <paramref name="presentable"/>:
        /// the line is a handle to drag onto the dialogue window; the drop presents its topic when
        /// <paramref name="presentEnabled"/>.
        /// </summary>
        public void Show(string richText, IReadOnlyList<JournalNote> notes, Action<JournalNote> onMarker,
                         bool presentable = false, bool presentEnabled = false)
        {
            if (_text != null) _text.text = richText;
            if (_marker == null) return;
            _marker.gameObject.SetActive(false);
            foreach (JournalNote n in notes)
            {
                JournalNote note = n;
                Button b = Instantiate(_marker, _marker.transform.parent);
                b.name = "Marker_" + note.TopicId;
                b.onClick.AddListener(() => onMarker?.Invoke(note));
                SetLabel(b, Investigation.DebugIds.Link(ConversationHistoryView.MarkerLabel, note.DebugTarget));
                b.gameObject.SetActive(true);
                _markers.Add(b);
                _notes.Add(note);
            }

            if (!presentable || notes.Count == 0) return;
            if (!TryGetComponent(out PresentDragSource drag)) drag = gameObject.AddComponent<PresentDragSource>();
            drag.Set(notes[0].TopicId, StripTags(richText), () => presentEnabled);
            drag.ShowAsHandle(true);
            DragSource = drag;
        }

        /// <summary>A link button's label (the clone may still be inactive), widened to fit it.</summary>
        private static void SetLabel(Button button, string text)
        {
            Text label = button.GetComponentInChildren<Text>(true);
            if (label == null) return;
            label.text = text;
            if (button.TryGetComponent(out LayoutElement size))
                size.preferredWidth = Mathf.Max(size.preferredWidth, label.preferredWidth + 20f);
        }

        /// <summary>The label of each link on this line (its "noted" markers), for tests.</summary>
        public IEnumerable<string> LinkLabels()
        {
            foreach (Button b in _markers) yield return b.GetComponentInChildren<Text>(true).text;
        }

        private static string StripTags(string rich) => System.Text.RegularExpressions.Regex.Replace(rich ?? string.Empty, "<.*?>", "");

        /// <summary>What clicking the marker for topic <paramref name="topicId"/> does (for tests, without faking a pointer).</summary>
        public bool ClickMarker(string topicId)
        {
            int i = _notes.FindIndex(n => n.TopicId == topicId);
            if (i < 0) return false;
            _markers[i].onClick.Invoke();
            return true;
        }
    }
}
