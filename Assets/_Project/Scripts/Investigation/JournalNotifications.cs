using System.Collections.Generic;
using RpgGame.Localization;

namespace RpgGame.Investigation
{
    /// <summary>
    /// The "Journal updated: &lt;topic&gt;" notification (#29): one per event, never one per line. Lines found while
    /// something happens are collected (<see cref="Changed"/>) and shown together when the frame ends (<see cref="Flush"/>):
    /// presenting the boot dust adds Hollen's statement and the side-by-side line to the same topic, and that is one
    /// notification naming the topic once. A topic that gains another line while its notification still shows
    /// (a reaction several lines long) only keeps it up: no second notification. The event that finds the last thing also
    /// says, once, that there is nothing left to find (#8, <see cref="TryAnnounceEverythingFound"/>). Plain C# so it's EditMode-testable;
    /// <see cref="JournalUi"/> owns the scene's instance and shows <see cref="Text"/>.
    /// </summary>
    public sealed class JournalNotifications
    {
        public const string Separator = " · ";

        private readonly List<JournalTopic> _pending = new();
        private readonly List<JournalTopic> _shown = new();
        private readonly CaseDefinition _case;

        public JournalNotifications(CaseDefinition caseDef) => _case = caseDef;

        /// <summary>The notification currently showing names something (until <see cref="Expire"/>).</summary>
        public bool IsShowing => _shown.Count > 0;

        /// <summary>The topics the notification currently showing names, in the order they changed.</summary>
        public IReadOnlyList<JournalTopic> ShownTopics => _shown;

        /// <summary>How many notifications have been shown: each <see cref="Flush"/> that named a topic not already showing (it replaces the one showing).</summary>
        public int Count { get; private set; }

        /// <summary>At most this many topics are named; the rest are counted, so the pop-up never overflows (owner, PR #32).</summary>
        public const int MaxNamed = 2;

        /// <summary>
        /// "Journal updated: The rug · The wall clock"; with more than <see cref="MaxNamed"/> topics, the first two and
        /// "and N more" ("Journal updated: The rug · The wall clock and 1 more"). Empty while nothing shows.
        /// </summary>
        public string Text
        {
            get
            {
                if (_shown.Count == 0) return string.Empty;
                var titles = new List<string>();
                for (int i = 0; i < _shown.Count && i < MaxNamed; i++) titles.Add(ClueText.Title(_shown[i], _case));
                string text = string.Join(Separator, titles);
                int more = _shown.Count - titles.Count;
                return GameText.Get("journal.updated", more > 0 ? GameText.Get("journal.more", text, more) : text);
            }
        }

        /// <summary>A line of <paramref name="clue"/>'s topic was added or gained a skill finding. Shown at the next <see cref="Flush"/>.</summary>
        public void Changed(ClueDefinition clue)
        {
            JournalTopic topic = _case != null ? _case.TopicOf(clue) : null;
            if (topic != null && !_pending.Contains(topic)) _pending.Add(topic);
        }

        /// <summary>
        /// Ends the event: what changed since the last flush becomes one notification. Returns true if the notification
        /// should (re)appear: something changed, whether new (counted, text updated) or a topic already showing (kept up).
        /// </summary>
        public bool Flush()
        {
            if (_pending.Count == 0) return false;
            bool fresh = _pending.Exists(t => !_shown.Contains(t));
            if (fresh)
            {
                // A new event: its own notification, naming only what it changed (not piled onto the last one).
                _shown.Clear();
                _shown.AddRange(_pending);
                Count++;
            }

            _pending.Clear();
            return true;
        }

        /// <summary>The notification went away; the next change starts a new one.</summary>
        public void Expire() => _shown.Clear();

        /// <summary>"Nothing left to find" was added to a notification (once per case).</summary>
        public bool EverythingFoundAnnounced { get; private set; }

        /// <summary>
        /// True exactly once per case, the first time it's asked once everything is found: that notification then says
        /// there is nothing left to find, as a second line (#8: no window of its own, nothing to dismiss).
        /// </summary>
        public bool TryAnnounceEverythingFound(bool hasFoundEverything)
        {
            if (EverythingFoundAnnounced || !hasFoundEverything) return false;
            EverythingFoundAnnounced = true;
            return true;
        }
    }
}
