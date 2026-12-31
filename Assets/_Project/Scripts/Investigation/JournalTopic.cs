using System;
using System.Collections.Generic;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>What kind of line a journal topic has (#29). Never a conclusion: the player draws those.</summary>
    public enum JournalLineKind
    {
        /// <summary>Something the player saw.</summary>
        Observation,
        /// <summary>Something a person said; the line names who.</summary>
        Statement,
        /// <summary>What only a skill reveals, marked "[Skill]".</summary>
        SkillFinding,
        /// <summary>Two statements side by side, with no verdict.</summary>
        Contradiction,
    }

    /// <summary>
    /// One subject in the journal (#29): "The dust on Hollen's boots", "Aldric's heart". It appears once its first line
    /// is found and gains lines as the investigation goes on. Its lines are the case's clues: each clue is a line of
    /// exactly one topic, so a clue keeps its facts, skill check and trace data (the later trace simulation produces
    /// the same clues). The title is neutral: a person, place or object, never what it means.
    /// </summary>
    [Serializable]
    public sealed class JournalTopic
    {
        [Tooltip("Stable id, unique within the case. Presenting (#24) and dialogue's presented() use it.")]
        public string Id;

        [Tooltip("Neutral: a person, place or object (\"The rug\"), never a conclusion.")]
        public string Title;

        [Tooltip("The ids of the clues that are this topic's lines. The journal lists the found ones in the order they were found.")]
        public List<string> Lines = new();

        public bool Contains(ClueDefinition clue) => clue != null && Lines != null && Lines.Contains(clue.Id);
    }

    /// <summary>One line of a topic as the journal shows it: facts filled in, times in words.</summary>
    public readonly struct JournalLine
    {
        /// <summary>Unique in the case: the clue's id, or "&lt;clue&gt;.finding" for a skill finding on an observation or statement.</summary>
        public readonly string Id;
        /// <summary>The clue the line comes from.</summary>
        public readonly string ClueId;
        public readonly JournalLineKind Kind;
        /// <summary>The line's text; a contradiction's two sides are separated by a line break.</summary>
        public readonly string Text;

        public JournalLine(string id, string clueId, JournalLineKind kind, string text)
        {
            Id = id;
            ClueId = clueId;
            Kind = kind;
            Text = text ?? string.Empty;
        }
    }
}
