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
        private readonly List<string> _markerClues = new();
        private readonly List<Button> _presentButtons = new();

        public string Text => _text != null ? _text.text : null;
        /// <summary>The clue each marker opens, in order. Empty for a line that recorded nothing.</summary>
        public IReadOnlyList<string> MarkerClueIds => _markerClues;
        /// <summary>The Present buttons, one per marker, in the same order; empty outside a conversation.</summary>
        public IReadOnlyList<Button> PresentButtons => _presentButtons;

        public void Show(string richText, IReadOnlyList<string> clueIds, Action<string> onMarker,
                         Action<string> onPresent = null, bool presentEnabled = false)
        {
            if (_text != null) _text.text = richText;
            if (_marker == null) return;
            _marker.gameObject.SetActive(false);
            foreach (string id in clueIds)
            {
                Button b = Instantiate(_marker, _marker.transform.parent);
                b.name = "Marker_" + id;
                string clue = id;
                b.onClick.AddListener(() => onMarker?.Invoke(clue));
                b.gameObject.SetActive(true);
                _markers.Add(b);
                _markerClues.Add(id);

                if (onPresent == null) continue;
                Button p = Instantiate(_marker, _marker.transform.parent);
                p.name = "Present_" + id;
                Text label = p.GetComponentInChildren<Text>();
                if (label != null) label.text = PresentLabel;
                p.interactable = presentEnabled;
                p.onClick.AddListener(() => onPresent(clue));
                p.gameObject.SetActive(true);
                _presentButtons.Add(p);
            }

            if (onPresent == null || clueIds.Count == 0) return;
            if (!TryGetComponent(out PresentDragSource drag)) drag = gameObject.AddComponent<PresentDragSource>();
            drag.Set(clueIds[0], StripTags(richText), () => presentEnabled);
        }

        private static string StripTags(string rich) => System.Text.RegularExpressions.Regex.Replace(rich ?? string.Empty, "<.*?>", "");

        /// <summary>What clicking the marker for <paramref name="clueId"/> does (for tests, without faking a pointer).</summary>
        public bool ClickMarker(string clueId)
        {
            int i = _markerClues.IndexOf(clueId);
            if (i < 0) return false;
            _markers[i].onClick.Invoke();
            return true;
        }
    }
}
