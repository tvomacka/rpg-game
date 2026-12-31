using System.Collections.Generic;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>
    /// One thing the player can find. Inspecting an object grants its clues (see <c>InteractableDefinition.Clues</c>).
    /// In the journal a clue is a line of one topic (<see cref="JournalTopic"/>, #29), which carries the neutral title.
    /// A skill check can add text only a skilled investigator notices, or gate the whole clue (DESIGN.md §6: skills
    /// decide what you notice, never what you conclude).
    /// </summary>
    [CreateAssetMenu(menuName = "RpgGame/Clue", fileName = "Clue")]
    public sealed class ClueDefinition : ScriptableObject
    {
        [Tooltip("Stable id, unique within the case: the journal line's id. Dialogue (M4), objects, topics and other clues refer to it by this (#52).")]
        public string Id;

        [Tooltip("Who said it, for a statement (a witness's name); its text names them too. Empty: an observation.")]
        public string Speaker;

        [Tooltip("What the journal line says once it's found. A side-by-side entry: its two statements, one per line.")]
        [TextArea(2, 6)] public string Text;

        [Tooltip("Values its texts (and its objects' inspect texts) insert as {key}, so each is written once.")]
        public List<ClueFact> Facts = new();

        [Tooltip("Clue ids. An ordinary sight (healthy plants): only recorded once the player has found at least one of these. " +
                 "Before that, inspecting just shows the popup and nothing is remembered. Empty: always recorded.")]
        public List<string> RecordedOnlyAfterAnyOf = new();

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

        [Header("Side by side (#24)")]
        [Tooltip("A contradiction entry: the ids of the two entries whose statements it puts side by side (\"one witness said …; another said …\"). " +
                 "Recorded only once both are in the journal, and only when a reaction in dialogue records it. It observes, never " +
                 "concludes. Empty: an ordinary clue.")]
        public List<string> SideBySide = new();

        /// <summary>This entry puts two others side by side: a contradiction the player exposed, as an observation.</summary>
        public bool IsContradiction => SideBySide != null && SideBySide.Count > 0;

        /// <summary>The kind of journal line its text makes (#29). Its skill finding, if any, is a line of its own.</summary>
        public JournalLineKind Kind =>
            IsContradiction ? JournalLineKind.Contradiction
            : FoundOnlyIfCheckPasses ? JournalLineKind.SkillFinding
            : !string.IsNullOrWhiteSpace(Speaker) ? JournalLineKind.Statement
            : JournalLineKind.Observation;
    }
}
