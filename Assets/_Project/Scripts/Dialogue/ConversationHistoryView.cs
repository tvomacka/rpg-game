using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Dialogue
{
    /// <summary>
    /// A scrollable list of one person's conversation history (placeholder uGUI), used by the dialogue window and the
    /// journal's Conversations tab. Lines that recorded a clue carry a small neutral "noted" marker that opens the
    /// journal entry; it says that something was written down, never what it means.
    /// </summary>
    public sealed class ConversationHistoryView : MonoBehaviour
    {
        public const string MarkerLabel = "(noted in journal)";
        private const string SpeakerColour = "#FFD873";
        private const string PlayerColour = "#A9C7E8";

        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [Tooltip("Inactive template: a Text, and a Button child for the marker.")]
        [SerializeField] private ConversationEntryView _template;

        private readonly List<ConversationEntryView> _views = new();

        /// <summary>The lines shown, as plain text ("Mira: …", "You: …", "· · ·"), top to bottom.</summary>
        public List<string> Lines { get; } = new();
        public IReadOnlyList<ConversationEntryView> Entries => _views;
        public ScrollRect Scroll => _scroll;

        private void Awake()
        {
            if (_template != null) _template.gameObject.SetActive(false);
        }

        /// <summary>Shows <paramref name="history"/>; <paramref name="onMarker"/> gets the clue id when a marker is clicked.</summary>
        public void Show(IReadOnlyList<ConversationEntry> history, Action<string> onMarker, bool scrollToBottom = true)
        {
            foreach (ConversationEntryView v in _views)
                if (v != null)
                {
                    v.gameObject.SetActive(false); // out of the layout now; Destroy only happens at the end of the frame
                    Destroy(v.gameObject);
                }
            _views.Clear();
            Lines.Clear();
            if (history == null || _template == null || _content == null) return;

            foreach (ConversationEntry e in history)
            {
                ConversationEntryView view = Instantiate(_template, _content);
                view.name = "Entry" + _views.Count;
                view.Show(Render(e, rich: true), e.ClueIds, onMarker);
                view.gameObject.SetActive(true);
                _views.Add(view);
                Lines.Add(Render(e, rich: false));
            }

            if (scrollToBottom) ScrollToBottom();
        }

        /// <summary>
        /// Newest line at the bottom, in view. The content's size only settles after layout, so it's applied now and
        /// again after this frame's layout; the player can scroll up freely afterwards.
        /// </summary>
        public void ScrollToBottom()
        {
            if (_scroll == null) return;
            ApplyBottom();
            _scrollFrames = 2;
        }

        private int _scrollFrames;

        private void LateUpdate()
        {
            if (_scrollFrames <= 0) return;
            _scrollFrames--;
            ApplyBottom();
        }

        private void ApplyBottom()
        {
            if (_content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            Canvas.ForceUpdateCanvases();
            _scroll.verticalNormalizedPosition = 0f;
        }

        /// <summary>The newest line is in view: scrolled to the bottom, or everything fits.</summary>
        public bool IsShowingNewest =>
            _scroll == null || _scroll.content.rect.height <= _scroll.viewport.rect.height + 1f || _scroll.verticalNormalizedPosition <= 0.01f;

        public static string Render(ConversationEntry e, bool rich)
        {
            switch (e.Kind)
            {
                case ConversationEntryKind.Break:
                    return rich ? "<color=#8A8478>· · ·</color>" : "· · ·";
                case ConversationEntryKind.Choice:
                    return rich ? $"<color={PlayerColour}><b>You:</b> {e.Text}</color>" : $"You: {e.Text}";
                default:
                    if (string.IsNullOrEmpty(e.Speaker)) return rich ? $"<i>{e.Text}</i>" : e.Text;
                    return rich ? $"<color={SpeakerColour}><b>{e.Speaker}:</b></color> {e.Text}" : $"{e.Speaker}: {e.Text}";
            }
        }
    }
}
