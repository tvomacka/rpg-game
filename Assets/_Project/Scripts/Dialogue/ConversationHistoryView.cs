using System;
using System.Collections.Generic;
using RpgGame.Localization;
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
        public static string MarkerLabel => GameText.Get("history.noted");
        private const string SpeakerColour = "#FFD873";
        private const string PlayerColour = "#A9C7E8";

        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [Tooltip("Inactive template: a Text, and a Button child for the marker.")]
        [SerializeField] private ConversationEntryView _template;
        [Tooltip("The live dialogue window: follows the newest line while the player hasn't scrolled up. Off for the " +
                 "journal's Conversations tab, which stays where the player left it (owner, PR #25).")]
        [SerializeField] private bool _live = true;

        private readonly List<ConversationEntryView> _views = new();
        private bool _followNewest = true;
        private bool _userMoved;
        private float _pinnedOffset;
        private int _pinFrames;

        // What was shown last, to redraw it when the debug view is switched.
        private IReadOnlyList<ConversationEntry> _lastHistory;
        private Action<JournalNote> _lastOnMarker;
        private bool _lastPresentable;
        private bool _lastPresentEnabled;

        /// <summary>The lines shown, as plain text ("Mira: …", "You: …", "· · ·"), top to bottom.</summary>
        public List<string> Lines { get; } = new();
        public IReadOnlyList<ConversationEntryView> Entries => _views;
        public ScrollRect Scroll => _scroll;

        /// <summary>Following the newest line: true until the player scrolls up themselves. Never for a view that isn't live.</summary>
        public bool IsFollowingNewest => _followNewest;

        /// <summary>The live dialogue window (follows new lines), or a history to read (keeps its position).</summary>
        public bool IsLive
        {
            get => _live;
            set => _live = value;
        }

        /// <summary>How far down the history is scrolled: the content's offset from the top, in canvas units.</summary>
        public float ScrollOffset => _content != null ? _content.anchoredPosition.y : 0f;

        /// <summary>
        /// Scrolls to <paramref name="offset"/> (see <see cref="ScrollOffset"/>) and holds it while the layout settles.
        /// Stops following the newest line.
        /// </summary>
        public void SetScrollOffset(float offset)
        {
            _followNewest = false;
            _scrollFrames = 0;
            _pinnedOffset = offset;
            _pinFrames = 2;
            ApplyOffset();
        }

        private void OnEnable() => RpgGame.Investigation.DebugIds.Changed += Redraw;
        private void OnDisable() => RpgGame.Investigation.DebugIds.Changed -= Redraw;

        /// <summary>The debug view was switched: the same history again, ids shown or hidden, scrolled where it was.</summary>
        private void Redraw()
        {
            if (_lastHistory == null) return;
            bool follow = _followNewest;
            float offset = ScrollOffset;
            Show(_lastHistory, _lastOnMarker, false, _lastPresentable, _lastPresentEnabled);
            if (!follow) SetScrollOffset(offset);
        }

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
        /// Shows <paramref name="history"/>; <paramref name="onMarker"/> gets the marker's note (topic and lines, #29) when it is clicked.
        /// <paramref name="jumpToNewest"/>: start at the newest line and follow it (a conversation or tab just opened).
        /// Otherwise the view follows new lines only if the player hasn't scrolled up.
        /// </summary>
        /// <remarks><paramref name="presentable"/> (the journal, during a conversation, #24): a line that recorded something
        /// is a handle, the whole line, to drag onto the dialogue window; the drop presents it when
        /// <paramref name="presentEnabled"/>. No Present button (owner, PR #40).</remarks>
        public void Show(IReadOnlyList<ConversationEntry> history, Action<JournalNote> onMarker, bool jumpToNewest = false,
                         bool presentable = false, bool presentEnabled = false)
        {
            _lastHistory = history;
            _lastOnMarker = onMarker;
            _lastPresentable = presentable;
            _lastPresentEnabled = presentEnabled;
            if (jumpToNewest) _followNewest = true;
            bool keep = !_live && !jumpToNewest && _views.Count > 0; // a history to read stays where it is
            float offset = ScrollOffset;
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
                view.Show(Render(e, rich: true), e.Notes, onMarker, presentable, presentEnabled);
                view.gameObject.SetActive(true);
                _views.Add(view);
                Lines.Add(Render(e, rich: false));
            }

            if (keep) SetScrollOffset(offset);
            else if (_followNewest) ScrollToBottom();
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
                // A history to read never follows; the player's position wins over any pending one.
                _userMoved = false;
                _followNewest = _live && IsShowingNewest;
                _pinFrames = 0;
                if (!_followNewest) _scrollFrames = 0;
            }

            if (_pinFrames > 0)
            {
                _pinFrames--;
                ApplyOffset();
            }

            if (_scrollFrames <= 0 || !_followNewest) return;
            _scrollFrames--;
            ApplyBottom();
            if (_scrollFrames == 0 && !_live) _followNewest = false; // shown at the newest once, then left alone
        }

        private void ApplyOffset()
        {
            if (_content == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            Canvas.ForceUpdateCanvases();
            float max = _scroll != null ? Mathf.Max(0f, _content.rect.height - _scroll.viewport.rect.height) : _pinnedOffset;
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, Mathf.Clamp(_pinnedOffset, 0f, max));
            if (_scroll != null) _scroll.velocity = Vector2.zero;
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

        /// <summary>
        /// A line as shown: <paramref name="rich"/> for the history views (colours, and its id while the debug view is
        /// on), plain for comparisons. Plain text never carries ids.
        /// </summary>
        public static string Render(ConversationEntry e, bool rich) =>
            rich && e.Kind != ConversationEntryKind.Break ? RpgGame.Investigation.DebugIds.Tag(e.Id) + RenderText(e, true) : RenderText(e, rich);

        private static string RenderText(ConversationEntry e, bool rich)
        {
            switch (e.Kind)
            {
                case ConversationEntryKind.Break:
                    return rich ? "<color=#8A8478>· · ·</color>" : "· · ·";
                case ConversationEntryKind.Choice:
                    return rich ? $"<color={PlayerColour}><b>{GameText.Get("history.you")}</b> {e.Text}</color>" : $"{GameText.Get("history.you")} {e.Text}";
                default:
                    if (string.IsNullOrEmpty(e.Speaker)) return rich ? $"<i>{e.Text}</i>" : e.Text;
                    return rich ? $"<color={SpeakerColour}><b>{e.Speaker}:</b></color> {e.Text}" : $"{e.Speaker}: {e.Text}";
            }
        }
    }
}
