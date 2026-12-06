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
            State.OnClueFound += clue => RecordInPlaytestLog("Noted", clue);
            State.OnClueUpdated += clue => RecordInPlaytestLog("Note updated", clue);
        }

        /// <summary>The playtest log (#31): which journal topic gained which line ("Noted: The rug (rug_askew)").</summary>
        private void RecordInPlaytestLog(string kind, ClueDefinition clue)
        {
            JournalTopic topic = _case != null ? _case.TopicOf(clue) : null;
            string title = topic != null ? ClueText.Title(topic, _case) : "no topic";
            RpgGame.Playtest.PlaytestSession.Record(kind, $"{title} ({clue.Id})");
        }

        /// <summary>Grants what the player finds on an inspected object and returns the popup body.</summary>
        public string Inspect(string inspectText, IReadOnlyList<ClueDefinition> clues)
        {
            if (clues != null)
                foreach (ClueDefinition clue in clues)
                    Notice(clue);
            return ClueText.Inspect(inspectText, clues, State);
        }

        /// <summary>
        /// The player meets <paramref name="clue"/> (see <see cref="CaseState.Notice"/>). Inspection uses it now;
        /// dialogue in M4 (Medicine on Mira) must use it too, so skill findings behave the same everywhere.
        /// </summary>
        public bool Notice(ClueDefinition clue) => State.Notice(clue, Skills);
    }
}
