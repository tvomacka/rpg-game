using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// Debug only: flips the player's fixed skills between trained and untrained, so both outcomes of every skill
    /// check can be tried (MVP plan, M3). On-screen buttons, plus F1 (Arcane Sense) and F2 (Medicine).
    /// Also the debug view of ids (owner, PR #25, <see cref="DebugIds"/>): F3 or its button, off unless
    /// <c>Show Ids</c> is set. Hidden in release builds, where ids are never shown.
    /// </summary>
    public sealed class DebugSkillToggle : MonoBehaviour
    {
        [SerializeField] private CaseRunner _case;
        [SerializeField] private Button _arcaneSenseButton;
        [SerializeField] private Text _arcaneSenseLabel;
        [SerializeField] private Button _medicineButton;
        [SerializeField] private Text _medicineLabel;
        [Tooltip("Debug view: show the ids of clues, journal entries, conversation lines and links from the start.")]
        [SerializeField] private bool _showIds;
        [SerializeField] private Button _idsButton;
        [SerializeField] private Text _idsLabel;

        private void Awake()
        {
            DebugIds.Visible = Debug.isDebugBuild && _showIds; // every scene starts from its own setting
            if (!Debug.isDebugBuild)
            {
                gameObject.SetActive(false);
                return;
            }

            if (_arcaneSenseButton != null) _arcaneSenseButton.onClick.AddListener(() => Toggle(Skill.ArcaneSense));
            if (_medicineButton != null) _medicineButton.onClick.AddListener(() => Toggle(Skill.Medicine));
            if (_idsButton != null) _idsButton.onClick.AddListener(ToggleIds);
        }

        /// <summary>Shows or hides ids everywhere (F3).</summary>
        public void ToggleIds()
        {
            DebugIds.Visible = !DebugIds.Visible;
            RefreshLabels();
        }

        private void Start() => RefreshLabels();

        private void Update()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (k.f1Key.wasPressedThisFrame) Toggle(Skill.ArcaneSense);
            if (k.f2Key.wasPressedThisFrame) Toggle(Skill.Medicine);
            if (k.f3Key.wasPressedThisFrame) ToggleIds();
        }

        public void Toggle(Skill skill)
        {
            if (_case == null || _case.Skills == null) return;
            _case.Skills.Toggle(skill);
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            if (_case == null || _case.Skills == null) return;
            if (_arcaneSenseLabel != null) _arcaneSenseLabel.text = Label(Skill.ArcaneSense, "F1");
            if (_medicineLabel != null) _medicineLabel.text = Label(Skill.Medicine, "F2");
            if (_idsLabel != null) _idsLabel.text = $"Ids: {(DebugIds.Visible ? "shown" : "hidden")} (F3)";
        }

        private string Label(Skill skill, string key) =>
            $"{SkillNames.Of(skill)}: {(_case.Skills.Rank(skill) >= PlayerSkills.TrainedRank ? "trained" : "untrained")} ({key})";
    }
}
