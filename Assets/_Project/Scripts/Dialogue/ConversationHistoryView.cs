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
    /// <para>
    /// It follows the newest line (scrolled to the bottom) until the player scrolls up themselves (wheel, dragging,
    /// or the scrollbar); then new lines don't yank them back. Scrolling back to the bottom follows again.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(100)] // LateUpdate after the ScrollRect's, so positions are settled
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
        private bool _followNewest = true;
        private bool _userMoved;

        /// <summary>The lines shown, as plain text ("Mira: …", "You: …", "· · ·"), top to bottom.</summary>
        public List<string> Lines { get; } = new();
        public IReadOnlyList<ConversationEntryView> Entries => _views;
        public ScrollRect Scroll => _scroll;

        /// <summary>Following the newest line: true until the player scrolls up themselves.</summary>
        public bool IsFollowingNewest => _followNewest;

        private void Awake()
        {
            if (_template != null) _template.gameObject.SetActive(false);
            if (_scroll == null) return;
            foreach (ScrollUserInput input in new[]
                     {
                         _scroll.GetComponent<ScrollUserInput>(),
                         _scroll.verticalScrollbar != null ? _scroll.verticalScrollbar.GetComponent<ScrollUserInput>() : null,
                     })
                if (input != null) input.Moved += () => _userMoved = true;
        }

        /// <summary>
        /// Shows <paramref name="history"/>; <paramref name="onMarker"/> gets the clue id when a marker is clicked.
        /// <paramref name="jumpToNewest"/>: start at the newest line and follow it (a conversation or tab just opened).
        /// Otherwise the view follows new lines only if the player hasn't scrolled up.
        /// </summary>
        /// <remarks><paramref name="onPresent"/> (the journal, during a conversation, #24): lines that recorded something also
        /// get a Present button per entry, pressable when <paramref name="presentEnabled"/>, and can be dragged onto the
        /// dialogue window.</remarks>
        public void Show(IReadOnlyList<ConversationEntry> history, Action<string> onMarker, bool jumpToNewest = false,
                         Action<string> onPresent = null, bool presentEnabled = false)
        {
            if (jumpToNewest) _followNewest = true;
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
                view.Show(Render(e, rich: true), e.ClueIds, onMarker, onPresent, presentEnabled);
                view.gameObject.SetActive(true);
                _views.Add(view);
                Lines.Add(Render(e, rich: false));
            }

            if (_followNewest) ScrollToBottom();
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
            if (_userMoved)
            {
                // The player moved it: follow again only if they're back at the bottom.
                _userMoved = false;
                _followNewest = IsShowingNewest;
                if (!_followNewest) _scrollFrames = 0;
            }

            if (_scrollFrames <= 0 || !_followNewest) return;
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
