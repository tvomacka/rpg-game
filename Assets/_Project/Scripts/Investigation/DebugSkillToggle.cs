using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// Debug only: flips the player's fixed skills between trained and untrained, so both outcomes of every skill
    /// check can be tried (MVP plan, M3). On-screen buttons, plus F1 (Arcane Sense) and F2 (Medicine).
    /// Hidden in release builds.
    /// </summary>
    public sealed class DebugSkillToggle : MonoBehaviour
    {
        [SerializeField] private CaseRunner _case;
        [SerializeField] private Button _arcaneSenseButton;
        [SerializeField] private Text _arcaneSenseLabel;
        [SerializeField] private Button _medicineButton;
        [SerializeField] private Text _medicineLabel;

        private void Awake()
        {
            if (!Debug.isDebugBuild)
            {
                gameObject.SetActive(false);
                return;
            }

            if (_arcaneSenseButton != null) _arcaneSenseButton.onClick.AddListener(() => Toggle(Skill.ArcaneSense));
            if (_medicineButton != null) _medicineButton.onClick.AddListener(() => Toggle(Skill.Medicine));
        }

        private void Start() => RefreshLabels();

        private void Update()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (k.f1Key.wasPressedThisFrame) Toggle(Skill.ArcaneSense);
            if (k.f2Key.wasPressedThisFrame) Toggle(Skill.Medicine);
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
        }

        private string Label(Skill skill, string key) =>
            $"{SkillNames.Of(skill)}: {(_case.Skills.Rank(skill) >= PlayerSkills.TrainedRank ? "trained" : "untrained")} ({key})";
    }
}
