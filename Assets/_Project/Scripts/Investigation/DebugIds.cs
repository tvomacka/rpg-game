using System;

namespace RpgGame.Investigation
{
    /// <summary>
    /// Debug view (owner, PR #25): when on, the journal, its Conversations tab and the dialogue history show the ids of
    /// clues, journal entries and conversation lines, and every link shows the id it leads to. Off by default; set by
    /// <see cref="DebugSkillToggle"/> (F3, and its serialized starting value) when the scene starts.
    /// </summary>
    public static class DebugIds
    {
        private static bool _visible;

        public static bool Visible
        {
            get => _visible;
            set
            {
                if (_visible == value) return;
                _visible = value;
                Changed?.Invoke();
            }
        }

        /// <summary>The view was switched on or off: anything that shows ids redraws.</summary>
        public static event Action Changed;

        public const string Colour = "#7FD07F";

        /// <summary>A small id tag to append to rich text while the debug view is on; empty otherwise.</summary>
        public static string Tag(string id) =>
            Visible && !string.IsNullOrEmpty(id) ? $"  <size=14><color={Colour}>[{id}]</color></size>" : string.Empty;

        /// <summary>A link's label with the id it leads to while the debug view is on ("(noted in journal) → mira_lost_time").</summary>
        public static string Link(string label, string target) =>
            Visible && !string.IsNullOrEmpty(target) ? $"{label} → {target}" : label;
    }
}
