using System;
using System.Collections.Generic;

namespace RpgGame.Dialogue
{
    public enum ConversationEntryKind
    {
        /// <summary>Something a person said, or narration ("(You glance down …)") and skill readings.</summary>
        Line,
        /// <summary>What the player chose to say.</summary>
        Choice,
        /// <summary>Between two conversations with the same person.</summary>
        Break,
    }

    /// <summary>One line of a conversation, as it was shown: facts filled in, times in words. Never a template.</summary>
    public sealed class ConversationEntry
    {
        public ConversationEntryKind Kind;
        /// <summary>Who said it; empty for narration and the player's choices.</summary>
        public string Speaker = string.Empty;
        public string Text = string.Empty;
        /// <summary>The Yarn line or option id it came from ("present:<topic>" for presenting); shown by the debug view.</summary>
        public string Id = string.Empty;
        /// <summary>Clues (journal lines) recorded right after this line (a new line, or a skill finding added). Usually empty.</summary>
        public readonly List<string> ClueIds = new();
        /// <summary>
        /// The same, grouped by journal topic (#29): one "noted" marker per topic, which opens the topic and highlights
        /// these lines. Usually empty.
        /// </summary>
        public readonly List<JournalNote> Notes = new();
    }

    /// <summary>A "noted in journal" marker (#29): the topic it opens and the lines it highlights there.</summary>
    public sealed class JournalNote
    {
        public string TopicId = string.Empty;
        public readonly List<string> LineIds = new();

        /// <summary>"topic/line": what the debug view shows the marker leads to.</summary>
        public string DebugTarget => LineIds.Count > 0 ? TopicId + "/" + string.Join("+", LineIds) : TopicId;
    }

    /// <summary>
    /// Everything said with each person, and which of their questions the player has asked (owner, PR #23). Plain C#
    /// so it's EditMode-testable; <see cref="CaseDialogue"/> owns the scene's instance and lives as long as the case.
    /// <list type="bullet">
    /// <item>History is stored rendered, exactly as shown, so it reads the same in the dialogue window and the journal.</item>
    /// <item>A question once asked stays asked (shown dimmed, still clickable). The menu never reorders: options keep the
    /// order they were first offered in, a newly unlocked question is added after them, and the closing option
    /// ("That's all for now", tagged <c>#last</c>) is always last.</item>
    /// </list>
    /// </summary>
    public sealed class ConversationLog
    {
        private readonly Dictionary<string, List<ConversationEntry>> _history = new();
        private readonly List<string> _people = new();
        private readonly Dictionary<string, HashSet<string>> _asked = new();
        private readonly Dictionary<string, HashSet<string>> _presented = new();
        private readonly Dictionary<string, Dictionary<string, int>> _firstOffered = new();

        /// <summary>A person's history changed.</summary>
        public event Action<string> Changed;

        /// <summary>Everyone the player has talked to, in the order they first did.</summary>
        public IReadOnlyList<string> People => _people;

        public IReadOnlyList<ConversationEntry> History(string person) =>
            person != null && _history.TryGetValue(person, out List<ConversationEntry> h) ? h : Array.Empty<ConversationEntry>();

        /// <summary>A conversation with <paramref name="person"/> starts; a break separates it from the last one.</summary>
        public void BeginConversation(string person)
        {
            List<ConversationEntry> h = Entries(person);
            if (h.Count > 0 && h[h.Count - 1].Kind != ConversationEntryKind.Break)
            {
                h.Add(new ConversationEntry { Kind = ConversationEntryKind.Break });
                Changed?.Invoke(person);
            }
        }

        public ConversationEntry AddLine(string person, string speaker, string text, string id = null) =>
            Add(person, new ConversationEntry { Kind = ConversationEntryKind.Line, Speaker = speaker ?? string.Empty, Text = text ?? string.Empty, Id = id ?? string.Empty });

        public ConversationEntry AddChoice(string person, string text, string id = null) =>
            Add(person, new ConversationEntry { Kind = ConversationEntryKind.Choice, Text = text ?? string.Empty, Id = id ?? string.Empty });

        /// <summary>
        /// A clue was recorded during this conversation: its marker goes on the line just before, under its journal
        /// topic (<paramref name="topicId"/>; the clue's own id without one). Two lines of one topic recorded after the
        /// same line share one marker.
        /// </summary>
        public void MarkClue(string person, string clueId, string topicId = null)
        {
            if (clueId == null) return;
            topicId ??= clueId;
            List<ConversationEntry> h = Entries(person);
            for (int i = h.Count - 1; i >= 0; i--)
            {
                if (h[i].Kind == ConversationEntryKind.Break) break;
                if (h[i].ClueIds.Contains(clueId)) return;
                h[i].ClueIds.Add(clueId);
                JournalNote note = h[i].Notes.Find(n => n.TopicId == topicId);
                if (note == null) h[i].Notes.Add(note = new JournalNote { TopicId = topicId });
                note.LineIds.Add(clueId);
                Changed?.Invoke(person);
                return;
            }
        }

        /// <summary>Journal topics already presented to <paramref name="person"/> (#24, #29): marked in the Present list, still presentable.</summary>
        public bool IsPresented(string person, string clueId) =>
            person != null && clueId != null && _presented.TryGetValue(person, out HashSet<string> p) && p.Contains(clueId);

        public void MarkPresented(string person, string clueId)
        {
            if (person == null || clueId == null) return;
            if (!_presented.TryGetValue(person, out HashSet<string> p)) _presented[person] = p = new HashSet<string>();
            p.Add(clueId);
        }

        public bool IsAsked(string person, string optionId) =>
            person != null && optionId != null && _asked.TryGetValue(person, out HashSet<string> a) && a.Contains(optionId);

        public void MarkAsked(string person, string optionId)
        {
            if (person == null || optionId == null) return;
            if (!_asked.TryGetValue(person, out HashSet<string> a)) _asked[person] = a = new HashSet<string>();
            a.Add(optionId);
        }

        /// <summary>
        /// The order to show a menu in: indices into <paramref name="optionIds"/>. Options already offered keep their first
        /// order; new ones follow in script order; those flagged <paramref name="isLast"/> go at the very end.
        /// Offering is remembered, so the next menu with these options shows them in the same order.
        /// </summary>
        public List<int> MenuOrder(string person, IReadOnlyList<string> optionIds, IReadOnlyList<bool> isLast)
        {
            if (!_firstOffered.TryGetValue(person ?? string.Empty, out Dictionary<string, int> seen))
                _firstOffered[person ?? string.Empty] = seen = new Dictionary<string, int>();
            for (int i = 0; i < optionIds.Count; i++)
                if (!seen.ContainsKey(optionIds[i])) seen[optionIds[i]] = seen.Count;

            var order = new List<int>();
            for (int i = 0; i < optionIds.Count; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                int last = isLast[a].CompareTo(isLast[b]);
                return last != 0 ? last : seen[optionIds[a]].CompareTo(seen[optionIds[b]]);
            });
            return order;
        }

        private ConversationEntry Add(string person, ConversationEntry entry)
        {
            Entries(person).Add(entry);
            Changed?.Invoke(person);
            return entry;
        }

        private List<ConversationEntry> Entries(string person)
        {
            person ??= string.Empty;
            if (_history.TryGetValue(person, out List<ConversationEntry> h)) return h;
            _people.Add(person);
            return _history[person] = new List<ConversationEntry>();
        }
    }
}
