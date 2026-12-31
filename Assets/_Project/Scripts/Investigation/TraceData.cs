using System;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>The schools of magic (DESIGN.md §3.11).</summary>
    public enum MagicSchool
    {
        Life,
        Mind,
        Matter,
        Sight,
    }

    /// <summary>
    /// What a magical clue physically is: the trace one working left (DESIGN.md §3). Placed by hand in the MVP; after
    /// the MVP a simulation will produce the same data from the working, so clues store this, not just a found flag
    /// (owner decision 2026-11-28, issue #5).
    /// </summary>
    [Serializable]
    public sealed class TraceData
    {
        public const int MinTier = 1;
        public const int MaxTier = 5;
        /// <summary>Traces are gone within a week (DESIGN.md §3.9).</summary>
        public const float MaxAgeHours = 7f * 24f;

        [Tooltip("Groups the clues one working left. Clues with the same id must agree on draw centre, tier, age and school.")]
        public string WorkingId;

        [Tooltip("Centre of the draw: the name of the scene object that is the diagram, or that marks where a scroll's user stood " +
                 "(rule 2). Only the scene says where it is (decision: scene-owns-layout), so moving it changes no clue.")]
        public string DrawCentre;

        [Tooltip("Cost tier, 1–5 (rule 3). Each tier is about ten times the one below.")]
        [Range(MinTier, MaxTier)] public int Tier = MinTier;

        [Tooltip("Hours from the working firing (or, for a drawing layer, being drawn) to the investigator arriving (rule 9).")]
        [Min(0f)] public float AgeHours;

        public MagicSchool School;

        [Tooltip("Names of the scene objects this clue's trace shows on (withered plant, seized clock, …).")]
        public string[] AffectedObjects = Array.Empty<string>();
    }
}
