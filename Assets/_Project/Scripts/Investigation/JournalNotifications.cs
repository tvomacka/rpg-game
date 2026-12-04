using System.Collections.Generic;

namespace RpgGame.Investigation
{
    /// <summary>
    /// The "Journal updated: &lt;topic&gt;" notification (#29): one per event, never one per line. Lines found while
    /// something happens are collected (<see cref="Changed"/>) and shown together when the frame ends (<see cref="Flush"/>):
    /// presenting the boot dust adds Hollen's statement and the side-by-side line to the same topic, and that is one
    /// notification naming the topic once. A topic that gains another line while its notification still shows
    /// (a reaction several lines long) only keeps it up: no second notification. Plain C# so it's EditMode-testable;
    /// <see cref="JournalUi"/> owns the scene's instance and shows <see cref="Text"/>.
    /// </summary>
    public sealed class JournalNotifications
    {
        public const string Prefix = "Journal updated: ";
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

        /// <summary>"Journal updated: The rug · The wall clock"; empty while nothing shows.</summary>
        public string Text
        {
            get
            {
                if (_shown.Count == 0) return string.Empty;
                var titles = new List<string>();
                foreach (JournalTopic t in _shown) titles.Add(ClueText.Title(t, _case));
                return Prefix + string.Join(Separator, titles);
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
    }
}
