using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// The Debug panel's "Case" section (M5): what the player has picked on the Close the case panel and the ending it
    /// leads to, and a button that opens that panel straight away. Collapsed by default: its toggle shows the rest.
    /// Debug only (the whole Debug panel is off in release builds).
    /// </summary>
    public sealed class DebugCaseSection : MonoBehaviour
    {
        [SerializeField] private CloseCaseUi _closeCase;
        [SerializeField] private Button _toggleButton;
        [SerializeField] private Text _toggleLabel;
        [SerializeField] private GameObject _content;
        [SerializeField] private Text _status;
        [SerializeField] private Button _openPanelButton;

        private string _shown;

        public bool IsExpanded => _content != null && _content.activeSelf;
        public string StatusText => _status != null ? _status.text : null;

        private void Awake()
        {
            if (_toggleButton != null) _toggleButton.onClick.AddListener(() => SetExpanded(!IsExpanded));
            if (_openPanelButton != null) _openPanelButton.onClick.AddListener(OpenPanel);
            SetExpanded(false);
        }

        public void SetExpanded(bool expanded)
        {
            if (_content != null) _content.SetActive(expanded);
            if (_toggleLabel != null) _toggleLabel.text = expanded ? "Hide case state" : "Show case state";
        }

        public void OpenPanel()
        {
            if (_closeCase != null) _closeCase.Open();
        }

        private void Update()
        {
            string text = Describe(_closeCase != null ? _closeCase.Answer : null);
            if (text == _shown || _status == null) return;
            _status.text = _shown = text;
        }

        /// <summary>The picks, one per line, then the ending they lead to ("→ ending: right (Right)") or what's missing.</summary>
        public static string Describe(CaseAnswer answer)
        {
            if (answer == null) return "No case.";
            string lines = string.Join("\n", answer.Describe());
            EndingEntry ending = answer.Ending;
            string result = ending != null ? $"→ ending: {ending.Id} ({ending.Outcome})"
                : answer.IsComplete ? "→ no ending matches (data error)" : "→ ending: not every part picked yet";
            return lines + "\n" + result;
        }
    }
}
