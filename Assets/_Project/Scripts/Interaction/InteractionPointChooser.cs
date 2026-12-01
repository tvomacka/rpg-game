using System;
using System.Collections.Generic;
using UnityEngine;

namespace RpgGame.Interaction
{
    /// <summary>
    /// An object can have several explicit interaction points (inside, and outside under a window). Pick the one the
    /// player reaches by the shortest walk. Plain C# so it's EditMode-testable; the path length comes from outside.
    /// </summary>
    public static class InteractionPointChooser
    {
        /// <param name="candidates">Resolved NavMesh destinations, in the object's order (main point first).</param>
        /// <param name="walkLength">Length of the walk to a destination, or null if it can't be reached.</param>
        /// <param name="best">The shortest reachable one; if none is reachable, the first (the walk will fail honestly).</param>
        public static bool TryChoose(IReadOnlyList<Vector3> candidates, Func<Vector3, float?> walkLength, out Vector3 best)
        {
            best = default;
            if (candidates == null || candidates.Count == 0) return false;

            best = candidates[0];
            float bestLength = float.PositiveInfinity;
            foreach (Vector3 c in candidates)
            {
                float? length = walkLength?.Invoke(c);
                if (length.HasValue && length.Value < bestLength)
                {
                    bestLength = length.Value;
                    best = c;
                }
            }

            return true;
        }
    }
}
