using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>
    /// One thing the player can find. Inspecting an object grants its clues (see <c>InteractableDefinition.Clues</c>);
    /// the journal lists the found ones. A skill check can add text only a skilled investigator notices, or gate the
    /// whole clue (DESIGN.md §6: skills decide what you notice, never what you conclude).
    /// </summary>
    [CreateAssetMenu(menuName = "RpgGame/Clue", fileName = "Clue")]
    public sealed class ClueDefinition : ScriptableObject
    {
        [Tooltip("Stable id, unique within the case. Dialogue (M4) refers to clues by it.")]
        public string Id;

        public string Title;

        [Tooltip("What the journal says once it's found. May be empty if the clue is made of observations.")]
        [TextArea(2, 6)] public string Text;

        [Tooltip("Optional: lines found one at a time on different objects, each added to this entry (see ClueObservation).")]
        public System.Collections.Generic.List<ClueObservation> Observations = new();

        [Tooltip("Values its texts (and its objects' inspect texts) insert as {key}, so each is written once.")]
        public System.Collections.Generic.List<ClueFact> Facts = new();

        [Tooltip("Not needed for the right ending.")]
        public bool Optional;

        [Header("Skill check")]
        public SkillCheck Check;

        [Tooltip("Extra text shown only while the check passes.")]
        [TextArea(2, 6)] public string CheckText;

        [Tooltip("The clue is only found at all if the check passes (a skill reading, not something anyone can see).")]
        public bool FoundOnlyIfCheckPasses;

        [Header("Magical trace")]
        public bool IsMagical;
        public TraceData Trace = new();

        public bool HasObservations => Observations != null && Observations.Count > 0;

        public ClueObservation FindObservation(string id)
        {
            if (Observations == null || string.IsNullOrEmpty(id)) return null;
            foreach (ClueObservation o in Observations)
                if (o != null && o.Id == id) return o;
            return null;
        }
    }
}
