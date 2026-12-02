using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Dialogue
{
    /// <summary>One line in a <see cref="ConversationHistoryView"/>: its text, and a marker per clue it recorded.</summary>
    public sealed class ConversationEntryView : MonoBehaviour
    {
        [SerializeField] private Text _text;
        [Tooltip("Inactive template for the \"noted\" marker, cloned once per clue.")]
        [SerializeField] private Button _marker;

        private readonly List<Button> _markers = new();
        private readonly List<string> _markerClues = new();

        public string Text => _text != null ? _text.text : null;
        /// <summary>The clue each marker opens, in order. Empty for a line that recorded nothing.</summary>
        public IReadOnlyList<string> MarkerClueIds => _markerClues;

        public void Show(string richText, IReadOnlyList<string> clueIds, Action<string> onMarker)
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
            }
        }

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
