using System;
using System.Collections.Generic;

namespace RpgGame.Investigation
{
    /// <summary>
    /// What the player has found in the current case. A clue is granted once; <see cref="OnClueFound"/> fires then.
    /// A clue made of observations builds up: each one seen is remembered, the clue is found on the first unusual one,
    /// and later observations raise <see cref="OnClueUpdated"/>.
    /// Plain C# so the rules are EditMode-testable; <see cref="CaseRunner"/> owns the scene's instance.
    /// </summary>
    public sealed class CaseState
    {
        private readonly List<ClueDefinition> _found = new();
        private readonly HashSet<string> _foundIds = new();
        private readonly Dictionary<string, List<string>> _seen = new(); // clue id → observation ids, in the order seen
        private readonly HashSet<string> _findings = new(); // clue ids whose skill finding has been revealed

        public CaseState(CaseDefinition definition = null) => Definition = definition;

        public CaseDefinition Definition { get; }

        /// <summary>Found clues, in the order they were found.</summary>
        public IReadOnlyList<ClueDefinition> FoundClues => _found;

        /// <summary>A clue was found for the first time.</summary>
        public event Action<ClueDefinition> OnClueFound;

        /// <summary>A found clue gained a line (a new observation).</summary>
        public event Action<ClueDefinition> OnClueUpdated;

        public bool HasClue(string id) => id != null && _foundIds.Contains(id);
        public bool HasClue(ClueDefinition clue) => clue != null && HasClue(clue.Id);

        /// <summary>The observations of <paramref name="clue"/> seen so far, in order (derived ones where they were added).</summary>
        public IReadOnlyList<string> SeenObservations(ClueDefinition clue) =>
            clue != null && clue.Id != null && _seen.TryGetValue(clue.Id, out List<string> s) ? s : Array.Empty<string>();

        public bool HasSeen(ClueDefinition clue, string observationId)
        {
            foreach (string id in SeenObservations(clue))
                if (id == observationId) return true;
            return false;
        }

        /// <summary>
        /// Grants <paramref name="clue"/> unless it's already found. A clue that only a skill can find goes through
        /// <see cref="TryRevealFinding"/> instead. Returns true only when it was newly found.
        /// </summary>
        public bool TryGrant(ClueDefinition clue, PlayerSkills skills)
        {
            if (clue == null || string.IsNullOrEmpty(clue.Id) || HasClue(clue)) return false;
            if (clue.FoundOnlyIfCheckPasses) return TryRevealFinding(clue, skills);
            Found(clue);
            return true;
        }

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

            _findings.Add(clue.Id);
            if (HasClue(clue)) OnClueUpdated?.Invoke(clue);
            else Found(clue);
            return true;
        }

        /// <summary>
        /// Records one observation of a clue. Derived observations (comparisons) follow once everything they need is
        /// seen. The clue is found on its first unusual observation. Returns true if anything new was seen.
        /// </summary>
        public bool Observe(ClueDefinition clue, string observationId)
        {
            if (clue == null || string.IsNullOrEmpty(clue.Id)) return false;
            ClueObservation observation = clue.FindObservation(observationId);
            if (observation == null || observation.IsDerived) return false; // derived ones are never seen directly

            if (!_seen.TryGetValue(clue.Id, out List<string> seen)) _seen[clue.Id] = seen = new List<string>();
            if (seen.Contains(observation.Id)) return false;
            seen.Add(observation.Id);
            AddDerived(clue, seen);

            if (HasClue(clue)) OnClueUpdated?.Invoke(clue);
            else if (AnyReveals(clue, seen)) Found(clue);
            return true;
        }

        private void Found(ClueDefinition clue)
        {
            _found.Add(clue);
            _foundIds.Add(clue.Id);
            OnClueFound?.Invoke(clue);
        }

        private static void AddDerived(ClueDefinition clue, List<string> seen)
        {
            bool added;
            do
            {
                added = false;
                foreach (ClueObservation o in clue.Observations)
                {
                    if (o == null || !o.IsDerived || seen.Contains(o.Id)) continue;
                    if (!AllSeen(o.Requires, seen)) continue;
                    seen.Add(o.Id);
                    added = true;
                }
            } while (added);
        }

        private static bool AllSeen(string[] ids, List<string> seen)
        {
            foreach (string id in ids)
                if (!seen.Contains(id)) return false;
            return true;
        }

        private static bool AnyReveals(ClueDefinition clue, List<string> seen)
        {
            foreach (string id in seen)
                if (clue.FindObservation(id) is { RevealsClue: true }) return true;
            return false;
        }
    }
}
