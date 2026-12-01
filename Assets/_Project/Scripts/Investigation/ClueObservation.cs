using System;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>
    /// One line of a clue that builds up step by step (PR #20, owner's pacing point): each object the player looks at
    /// adds its own observation to the same journal entry, so a merged clue never hands over the whole picture at the
    /// first touch. Observations only, never what they mean.
    /// </summary>
    [Serializable]
    public sealed class ClueObservation
    {
        [Tooltip("Unique within the clue. Interactables refer to it.")]
        public string Id;

        [TextArea(1, 4)] public string Text;

        [Tooltip("Something unusual: seeing it puts the clue in the journal. Ordinary sights (healthy plants) are " +
                 "remembered but don't make an entry on their own.")]
        public bool RevealsClue;

        [Tooltip("Derived: nobody shows it directly. It's added once every one of these has been seen (a comparison).")]
        public string[] Requires = Array.Empty<string>();

        public bool IsDerived => Requires != null && Requires.Length > 0;
    }

    /// <summary>An interactable's pointer to one observation of one clue.</summary>
    [Serializable]
    public struct ObservationRef
    {
        public ClueDefinition Clue;
        public string Observation;

        public ObservationRef(ClueDefinition clue, string observation)
        {
            Clue = clue;
            Observation = observation;
        }
    }
}
