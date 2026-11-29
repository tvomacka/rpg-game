using System;
using System.Collections.Generic;

namespace RpgGame.Investigation
{
    /// <summary>
    /// What the player has found in the current case. A clue is granted once; <see cref="OnClueFound"/> fires then.
    /// Plain C# so the rules are EditMode-testable; <see cref="CaseRunner"/> owns the scene's instance.
    /// </summary>
    public sealed class CaseState
    {
        private readonly List<ClueDefinition> _found = new();
        private readonly HashSet<string> _foundIds = new();

        public CaseState(CaseDefinition definition = null) => Definition = definition;

        public CaseDefinition Definition { get; }

        /// <summary>Found clues, in the order they were found.</summary>
        public IReadOnlyList<ClueDefinition> FoundClues => _found;

        /// <summary>A clue was found for the first time.</summary>
        public event Action<ClueDefinition> OnClueFound;

        public bool HasClue(string id) => id != null && _foundIds.Contains(id);
        public bool HasClue(ClueDefinition clue) => clue != null && HasClue(clue.Id);

        /// <summary>
        /// Grants <paramref name="clue"/> unless it's already found, or it needs a skill check the player fails.
        /// Returns true only when it was newly found.
        /// </summary>
        public bool TryGrant(ClueDefinition clue, PlayerSkills skills)
        {
            if (clue == null || string.IsNullOrEmpty(clue.Id) || HasClue(clue)) return false;
            if (clue.FoundOnlyIfCheckPasses && (skills == null || !skills.Passes(clue.Check))) return false;

            _found.Add(clue);
            _foundIds.Add(clue.Id);
            OnClueFound?.Invoke(clue);
            return true;
        }
    }
}
