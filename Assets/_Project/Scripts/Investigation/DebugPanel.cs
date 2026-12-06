using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// The Debug panel (owner, PR #25): a button under the Journal button, and F4, open and collapse it, the way the
    /// Journal button and J do. Collapsed by default. Inside, one labelled section per thing it debugs: "Skills" (F1/F2)
    /// and "Ids" (F3), "Case" (M5) and "Version" (#31). The shortcut keys work whether the panel is open or not (<see cref="DebugSkillToggle"/>
    /// sits on this always-active object).
    /// <para>
    /// To add a section (e.g. "Case state" for M5): in <c>FirstCaseSceneBuilder.BuildDebugPanel</c>, call
    /// <c>DebugSection(body, "Case state")</c> and put its controls in the returned transform; <see cref="Section"/>
    /// finds it by name.
    /// </para>
    /// <para>
    /// Gating: only in development builds and the editor (<see cref="Debug.isDebugBuild"/>). In a release build the
    /// whole panel, button and keys included, is switched off when the scene starts, and ids stay hidden.
    /// </para>
    /// </summary>
    public sealed class DebugPanel : MonoBehaviour
    {
        public const Key ToggleKey = Key.F4;
        public const string SectionPrefix = "Section_";

        [SerializeField] private GameObject _body;
        [SerializeField] private Button _openButton;
        [SerializeField] private Text _openLabel;
        [Tooltip("Start with the panel open. Off: collapsed until the button or F4.")]
        [SerializeField] private bool _openAtStart;
        [Tooltip("The \"Version\" section's text: the game's version (#31).")]
        [SerializeField] private Text _versionText;

        public bool IsOpen => _body != null && _body.activeSelf;
        public string VersionText => _versionText != null ? _versionText.text : null;

        private void Awake()
        {
            if (!Debug.isDebugBuild)
            {
                gameObject.SetActive(false);
                return;
            }

            if (_versionText != null) _versionText.text = RpgGame.Playtest.GameVersion.Label;
            if (_openButton != null) _openButton.onClick.AddListener(Toggle);
            SetOpen(_openAtStart);
        }

        private void Update()
        {
            Keyboard k = Keyboard.current;
            if (k != null && k[ToggleKey].wasPressedThisFrame) Toggle();
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (_body != null) _body.SetActive(open);
            if (_openLabel != null) _openLabel.text = open ? "Debug (F4)  [close]" : "Debug (F4)";
        }

        /// <summary>A section of the panel by its name ("Skills", "Ids"); null if there's none.</summary>
        public Transform Section(string name) => _body != null ? _body.transform.Find(SectionPrefix + name) : null;
    }
}
