using System;
using System.Collections.Generic;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>Someone the player can name as the culprit: a person, or "nobody" / "someone I haven't met".</summary>
    [Serializable]
    public sealed class SuspectEntry
    {
        public string Id;
        [Tooltip("What the Close the case panel shows.")]
        public string Name;

        [Tooltip("The ids of the clues that point to this answer. Read by the case report (Tools › Case Report), never by the game. " +
                 "Its three-clue check counts them for the answers the right ending needs.")]
        public List<string> SupportedBy = new();
    }

    /// <summary>One option of a <see cref="MethodQuestion"/>.</summary>
    [Serializable]
    public sealed class MethodOption
    {
        public string Id;
        [Tooltip("Neutral: one part of a method, never a whole account the right answer could be recognised by.")]
        public string Label;

        [Tooltip("The ids of the clues that point to this answer. Read by the case report (Tools › Case Report), never by the game. " +
                 "Its three-clue check counts them for the answers the right ending needs.")]
        public List<string> SupportedBy = new();
    }

    /// <summary>
    /// One independent part of how it was done ("How was it done?", "Which school?"). The player builds the method from
    /// one option of each (owner rule, M5): the panel never lists whole methods, where the right one would stand out.
    /// Every option is there from the start; none is unlocked by clues.
    /// </summary>
    [Serializable]
    public sealed class MethodQuestion
    {
        public string Id;
        public string Prompt;
        public List<MethodOption> Options = new();
    }

    public enum EndingOutcome
    {
        Right,
        Partial,
        Wrong,
    }

    /// <summary>An ending: a short scene shown when the case is closed. Its text inserts facts as <c>{key}</c> (see <see cref="ClueFacts"/>).</summary>
    [Serializable]
    public sealed class EndingEntry
    {
        public string Id;
        public EndingOutcome Outcome;
        public string Title;
        [TextArea(3, 10)] public string Text;
    }

    /// <summary>One method question's allowed answers in an <see cref="EndingRule"/>.</summary>
    [Serializable]
    public sealed class RuleCondition
    {
        public string Question;
        public List<string> AnyOf = new();
    }

    /// <summary>
    /// Which answers lead to an ending: the culprit is one of <see cref="Culprits"/> (empty: anyone) and every condition
    /// holds (a question without one: any option). Rules are read in order and the first that matches wins (see
    /// <see cref="CaseEndings"/>).
    /// </summary>
    [Serializable]
    public sealed class EndingRule
    {
        public string Ending;
        public List<string> Culprits = new();
        public List<RuleCondition> Conditions = new();
    }

    /// <summary>One case: its clues, who and what the player can name when closing it, and its endings.</summary>
    [CreateAssetMenu(menuName = "RpgGame/Case", fileName = "Case")]
    public sealed class CaseDefinition : ScriptableObject
    {
        public string Id;
        public string Title;
        [Tooltip("Every clue of the case, as files: the one place a clue's file is named. Everything else names a clue by its id.")]
        public List<ClueDefinition> Clues = new();

        [Tooltip("#8, M6: what the journal says once everything in the case has been found (CaseState.HasFoundEverything). " +
                 "Plain, no hint at what anything means, and never shown earlier.")]
        [TextArea(2, 4)]
        public string EverythingFoundText =
            "You have seen everything there is to find here. When you are ready, close the case at the gate.";

        [Tooltip("The journal's topics (#29). Every clue is a line of exactly one topic.")]
        public List<JournalTopic> Topics = new();

        [Header("Close the case (M5)")]
        [Tooltip("Who the player can name. Fixed: the list never grows or shrinks as the case goes on.")]
        public string CulpritPrompt = "Who is responsible?";
        public List<SuspectEntry> Suspects = new();
        [Tooltip("The independent parts the player builds the method from, each with all its options from the start.")]
        public List<MethodQuestion> MethodQuestions = new();
        public List<EndingEntry> Endings = new();
        [Tooltip("Read in order; the first rule an answer matches picks its ending. Every answer must match one.")]
        public List<EndingRule> EndingRules = new();

        public ClueDefinition FindClue(string id)
        {
            foreach (ClueDefinition c in Clues)
                if (c != null && c.Id == id) return c;
            return null;
        }

        /// <summary>
        /// The clues with these ids, in order: how data that names clues by id (objects, actions) gets them. An id no clue
        /// has is logged as an error and left out; <see cref="CaseValidation.ValidateClueIds"/> finds it in the tests.
        /// </summary>
        public List<ClueDefinition> FindClues(IEnumerable<string> ids)
        {
            var clues = new List<ClueDefinition>();
            if (ids == null) return clues;
            foreach (string id in ids)
                if (FindClue(id) is { } clue) clues.Add(clue);
                else Debug.LogError($"No clue of case '{Id}' has the id '{id}'.", this);
            return clues;
        }

        public JournalTopic FindTopic(string id) => id == null ? null : Topics.Find(t => t != null && t.Id == id);

        /// <summary>The topic <paramref name="clue"/> is a line of; null if none.</summary>
        public JournalTopic TopicOf(ClueDefinition clue) => clue == null ? null : Topics.Find(t => t != null && t.Contains(clue));

        public JournalTopic TopicOf(string clueId) => TopicOf(FindClue(clueId));

        public EndingEntry FindEnding(string id) => Endings.Find(e => e != null && e.Id == id);
        public SuspectEntry FindSuspect(string id) => Suspects.Find(s => s != null && s.Id == id);
        public MethodQuestion FindQuestion(string id) => MethodQuestions.Find(q => q != null && q.Id == id);
    }
}
