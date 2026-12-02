using System;
using System.Collections.Generic;

namespace RpgGame.Investigation
{
    /// <summary>
    /// What the player has found in the current case. A clue is granted once; <see cref="OnClueFound"/> fires then.
    /// A found clue that later gains its skill finding raises <see cref="OnClueUpdated"/>.
    /// Plain C# so the rules are EditMode-testable; <see cref="CaseRunner"/> owns the scene's instance.
    /// </summary>
    public sealed class CaseState
    {
        private readonly List<ClueDefinition> _found = new();
        private readonly HashSet<string> _foundIds = new();
        private readonly HashSet<string> _findings = new(); // clue ids whose skill finding has been revealed
        private readonly List<ClueDefinition> _pending = new(); // seen, waiting for something abnormal (see IsRecordable)

        public CaseState(CaseDefinition definition = null) => Definition = definition;

        public CaseDefinition Definition { get; }

        /// <summary>Found clues, in the order they were found.</summary>
        public IReadOnlyList<ClueDefinition> FoundClues => _found;

        /// <summary>A clue was found for the first time.</summary>
        public event Action<ClueDefinition> OnClueFound;

        /// <summary>The journal changed for a clue the player already knew of: a skill finding was added, or an ordinary sight seen earlier is now recorded.</summary>
        public event Action<ClueDefinition> OnClueUpdated;

        public bool HasClue(string id) => id != null && _foundIds.Contains(id);
        public bool HasClue(ClueDefinition clue) => clue != null && HasClue(clue.Id);

        /// <summary>
        /// An ordinary sight (healthy plants) is worth recording only once something abnormal has been found: until
        /// then it's just plants (owner decision, PR #20). Clues without that condition are always recordable.
        /// </summary>
        public bool IsRecordable(ClueDefinition clue)
        {
            if (clue?.RecordedOnlyAfterAnyOf == null || clue.RecordedOnlyAfterAnyOf.Count == 0) return true;
            foreach (ClueDefinition other in clue.RecordedOnlyAfterAnyOf)
                if (HasClue(other)) return true;
            return false;
        }

        /// <summary>
        /// Grants <paramref name="clue"/> unless it's already found or not recordable yet. A clue that only a skill
        /// can find goes through <see cref="TryRevealFinding"/> instead. Returns true only when it was newly found.
        /// </summary>
        public bool TryGrant(ClueDefinition clue, PlayerSkills skills)
        {
            if (clue == null || string.IsNullOrEmpty(clue.Id) || HasClue(clue)) return false;
            if (!HasBothSides(clue)) return false; // nothing to put side by side yet; not remembered either
            if (clue.FoundOnlyIfCheckPasses) return TryRevealFinding(clue, skills);
            if (!IsRecordable(clue))
            {
                // Seen, but just plants for now: remembered silently, added once something abnormal is found.
                if (!_pending.Contains(clue)) _pending.Add(clue);
                return false;
            }

            Found(clue);
            return true;
        }

        /// <summary>
        /// A contradiction entry (#24) can only be recorded once both entries it puts side by side are in the journal.
        /// True for every ordinary clue.
        /// </summary>
        public bool HasBothSides(ClueDefinition clue)
        {
            if (clue == null || !clue.IsContradiction) return true;
            foreach (ClueDefinition side in clue.SideBySide)
                if (!HasClue(side)) return false;
            return true;
        }

        /// <summary>Seen, but not recorded yet (an ordinary sight before anything abnormal). Not in the journal.</summary>
        public bool IsPending(ClueDefinition clue) => _pending.Contains(clue);

        /// <summary>
        /// The player meets <paramref name="clue"/>, by inspecting something or (M4) in dialogue. The single entry point:
        /// its skill finding is tried first (recorded for good if the check passes now), then the clue is granted.
        /// Finding first, so a first meeting with the skill is one new clue, not "new" then "updated".
        /// Returns true if the skill finding was revealed just now.
        /// </summary>
        public bool Notice(ClueDefinition clue, PlayerSkills skills)
        {
            bool revealed = TryRevealFinding(clue, skills);
            TryGrant(clue, skills);
            return revealed;
        }

        /// <summary>The clue's skill finding was revealed. Once recorded it stays, whatever the skills do later.</summary>
        public bool HasFinding(ClueDefinition clue) => clue != null && clue.Id != null && _findings.Contains(clue.Id);

        /// <summary>
        /// The one path for everything a skill reveals (Arcane Sense on the clock and the circle; Medicine on Mira in
        /// M4). If the check passes now and the finding isn't recorded yet, it's recorded for good: the clue is found
        /// with it, or a found clue gains it (<see cref="OnClueUpdated"/>). A failed check records nothing, so a
        /// later attempt with the skill can still reveal it. Returns true only when something was newly revealed.
        /// </summary>
        public bool TryRevealFinding(ClueDefinition clue, PlayerSkills skills)
        {
            if (clue == null || string.IsNullOrEmpty(clue.Id) || !clue.Check.HasCheck || HasFinding(clue)) return false;
            if (skills == null || !skills.Passes(clue.Check)) return false;
            if (!HasClue(clue) && !IsRecordable(clue)) return false;

            _findings.Add(clue.Id);
            if (HasClue(clue)) OnClueUpdated?.Invoke(clue);
            else Found(clue);
            return true;
        }

        private void Found(ClueDefinition clue)
        {
            _found.Add(clue);
            _foundIds.Add(clue.Id);
            OnClueFound?.Invoke(clue);
            RecordPendingNowRecordable();
        }

        /// <summary>
        /// Ordinary sights remembered silently are added as soon as what they waited for is found. They were seen
        /// earlier, so it's a journal update (<see cref="OnClueUpdated"/>), not a new find.
        /// </summary>
        private void RecordPendingNowRecordable()
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                ClueDefinition clue = _pending[i];
                if (HasClue(clue) || !IsRecordable(clue)) continue;
                _pending.RemoveAt(i--);
                _found.Add(clue);
                _foundIds.Add(clue.Id);
                OnClueUpdated?.Invoke(clue);
            }
        }
    }
}
