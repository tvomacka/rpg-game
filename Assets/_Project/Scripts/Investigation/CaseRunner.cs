using System.Collections.Generic;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>
    /// The scene's case: owns the runtime <see cref="CaseState"/> and <see cref="PlayerSkills"/>, and turns an
    /// inspection into granted clues and popup text. Thin: the rules are in <see cref="CaseState"/> and <see cref="ClueText"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)] // Awake before the UI that subscribes to it
    public sealed class CaseRunner : MonoBehaviour
    {
        [SerializeField] private CaseDefinition _case;
        [SerializeField] private PlayerSkillsDefinition _skills;

        public CaseDefinition Definition => _case;
        public CaseState State { get; private set; }
        public PlayerSkills Skills { get; private set; }

        private void Awake()
        {
            if (_case == null) Debug.LogError($"{nameof(CaseRunner)} on '{name}' has no {nameof(CaseDefinition)}.", this);
            State = new CaseState(_case);
            Skills = _skills != null ? _skills.CreateRuntime() : new PlayerSkills();
        }

        /// <summary>Grants what the player finds on an inspected object and returns the popup body.</summary>
        public string Inspect(string inspectText, IReadOnlyList<ClueDefinition> clues, IReadOnlyList<ObservationRef> observations = null)
        {
            if (clues != null)
                foreach (ClueDefinition clue in clues)
                    Notice(clue);
            if (observations != null)
                foreach (ObservationRef o in observations)
                    State.Observe(o.Clue, o.Observation);
            // The object's text may insert facts from any clue on it, including clues it only adds observations to.
            var onIt = new List<ClueDefinition>();
            if (clues != null) onIt.AddRange(clues);
            if (observations != null)
                foreach (ObservationRef o in observations)
                    if (o.Clue != null && !onIt.Contains(o.Clue)) onIt.Add(o.Clue);
            return ClueText.Inspect(inspectText, onIt, State);
        }

        /// <summary>
        /// The player meets <paramref name="clue"/> (see <see cref="CaseState.Notice"/>). Inspection uses it now;
        /// dialogue in M4 (Medicine on Mira) must use it too, so skill findings behave the same everywhere.
        /// </summary>
        public bool Notice(ClueDefinition clue) => State.Notice(clue, Skills);
    }
}
