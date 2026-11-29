using System;
using System.Collections.Generic;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>Someone the player can name as the culprit.</summary>
    [Serializable]
    public sealed class SuspectEntry
    {
        public string Id;
        public string Name;
    }

    /// <summary>A way the death could have happened, for the "Close the case" panel (M5).</summary>
    [Serializable]
    public sealed class MethodEntry
    {
        public string Id;
        [TextArea(1, 3)] public string Description;
    }

    public enum EndingOutcome
    {
        Right,
        Partial,
        Wrong,
    }

    /// <summary>An ending. Which (culprit, method) pairs lead to it, and its final text, are M5's.</summary>
    [Serializable]
    public sealed class EndingEntry
    {
        public string Id;
        public EndingOutcome Outcome;
        public string Title;
        [TextArea(2, 8)] public string Text;
    }

    /// <summary>One case: its clues, the people and methods the player can name, and its endings.</summary>
    [CreateAssetMenu(menuName = "RpgGame/Case", fileName = "Case")]
    public sealed class CaseDefinition : ScriptableObject
    {
        public string Id;
        public string Title;
        public List<ClueDefinition> Clues = new();
        public List<SuspectEntry> Suspects = new();
        public List<MethodEntry> Methods = new();
        public List<EndingEntry> Endings = new();

        public ClueDefinition FindClue(string id)
        {
            foreach (ClueDefinition c in Clues)
                if (c != null && c.Id == id) return c;
            return null;
        }
    }
}
