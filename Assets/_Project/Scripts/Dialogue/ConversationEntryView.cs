using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Dialogue
{
    /// <summary>
    /// One line in a <see cref="ConversationHistoryView"/>: its text, and a marker per clue it recorded. On the journal's
    /// Conversations tab during a conversation (#24), each marker also gets a Present button, and the line can be
    /// dragged onto the dialogue window to present what it recorded.
    /// </summary>
    public sealed class ConversationEntryView : MonoBehaviour
    {
        public const string PresentLabel = "Present";

        [SerializeField] private Text _text;
        [Tooltip("Inactive template for the \"noted\" marker, cloned once per clue.")]
        [SerializeField] private Button _marker;

        private readonly List<Button> _markers = new();
        private readonly List<JournalNote> _notes = new();
        private readonly List<Button> _presentButtons = new();

        public string Text => _text != null ? _text.text : null;
        /// <summary>The journal topic each marker opens (#29), in order. Empty for a line that recorded nothing.</summary>
        public IReadOnlyList<string> MarkerTopicIds => _notes.ConvertAll(n => n.TopicId);
        /// <summary>What each marker opens: its topic and the lines it highlights.</summary>
        public IReadOnlyList<JournalNote> Notes => _notes;
        /// <summary>The Present buttons, one per marker, in the same order; empty outside a conversation.</summary>
        public IReadOnlyList<Button> PresentButtons => _presentButtons;

        /// <summary>
        /// The line and one "noted" marker per journal topic it recorded lines of (#29). <paramref name="onPresent"/>
        /// gets the topic id.
        /// </summary>
        public void Show(string richText, IReadOnlyList<JournalNote> notes, Action<JournalNote> onMarker,
                         Action<string> onPresent = null, bool presentEnabled = false)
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

                if (onPresent == null) continue;
                // A different button, and it must look it: the clone starts as a copy of the "noted" marker. The clone
                // is inactive until shown, so its label is found including inactive children (PR #25: with the
                // default lookup the rename was skipped, and one clue showed two "noted" markers).
                Button p = Instantiate(_marker, _marker.transform.parent);
                p.name = "Present_" + note.TopicId;
                SetLabel(p, Investigation.DebugIds.Link(PresentLabel, note.TopicId));
                if (p.targetGraphic != null) p.targetGraphic.color = new Color(0.2f, 0.16f, 0.1f, 0.95f);
                p.interactable = presentEnabled;
                p.onClick.AddListener(() => onPresent(note.TopicId));
                p.gameObject.SetActive(true);
                _presentButtons.Add(p);
            }

            if (onPresent == null || notes.Count == 0) return;
            if (!TryGetComponent(out PresentDragSource drag)) drag = gameObject.AddComponent<PresentDragSource>();
            drag.Set(notes[0].TopicId, StripTags(richText), () => presentEnabled);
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

        /// <summary>The label of each link on this line ("noted" markers, then Present buttons), for tests.</summary>
        public IEnumerable<string> LinkLabels()
        {
            foreach (Button b in _markers) yield return b.GetComponentInChildren<Text>(true).text;
            foreach (Button b in _presentButtons) yield return b.GetComponentInChildren<Text>(true).text;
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
