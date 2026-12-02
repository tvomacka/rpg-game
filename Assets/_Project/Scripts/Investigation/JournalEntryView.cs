using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>One clue in the journal: title and text.</summary>
    public sealed class JournalEntryView : MonoBehaviour
    {
        [SerializeField] private Text _title;
        [SerializeField] private Text _body;

        public string ClueId { get; private set; }
        public string Title => _title != null ? _title.text : null;
        public string Body => _body != null ? _body.text : null;

        public bool IsHighlighted { get; private set; }

        public void Show(string clueId, string title, string body)
        {
            ClueId = clueId;
            if (_title != null) _title.text = title;
            if (_body != null) _body.text = body;
        }

        /// <summary>Opened from a conversation's "noted" marker: the title is marked so the eye finds it.</summary>
        public void SetHighlighted(bool on)
        {
            IsHighlighted = on;
            if (_title != null) _title.text = (on ? "» " : "") + _title.text.TrimStart('»', ' ');
        }
    }
}
