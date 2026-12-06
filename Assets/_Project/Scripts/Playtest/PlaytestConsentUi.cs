using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Playtest
{
    /// <summary>
    /// The first screen of a playtest build (owner, #31): the version, and the playtest log's disclaimer
    /// (<see cref="PlaytestConsent"/>) with the real folder the log goes to. The tester plays with the log on or off.
    /// <para>
    /// Shown once per run, before play, over everything; the game's own keys (journal, Esc, zoom) are off until it's
    /// answered. Not shown in the editor (unless <see cref="ShowInEditor"/>), in batch mode (the smoke test) or after
    /// "Start again". Without it, nothing is logged.
    /// </para>
    /// </summary>
    public sealed class PlaytestConsentUi : MonoBehaviour
    {
        public const string GameplayMap = "Gameplay";

        [SerializeField] private GameObject _screen;
        [SerializeField] private Text _title;
        [SerializeField] private Text _version;
        [SerializeField] private Text _body;
        [SerializeField] private Button _logOnButton;
        [SerializeField] private Button _logOffButton;
        [Tooltip("Its Gameplay map is switched off while the screen is up.")]
        [SerializeField] private InputActionAsset _actions;

        /// <summary>For tests and trying it out: show the screen in the editor too.</summary>
        public static bool ShowInEditor { get; set; }

        public bool IsShown => _screen != null && _screen.activeSelf;
        public string BodyText => _body != null ? _body.text : null;
        public string VersionText => _version != null ? _version.text : null;
        public Button LogOnButton => _logOnButton;
        public Button LogOffButton => _logOffButton;

        /// <summary>Whether the screen comes up when the scene starts.</summary>
        public static bool ShouldShow =>
            !PlaytestSession.ConsentAnswered && (Application.isEditor ? ShowInEditor : !Application.isBatchMode);

        private void Awake()
        {
            if (_screen != null) _screen.SetActive(false);
            if (_logOnButton != null) _logOnButton.onClick.AddListener(() => Choose(true));
            if (_logOffButton != null) _logOffButton.onClick.AddListener(() => Choose(false));
        }

        // Start, not Awake: every other component has enabled its input actions by then, so they stay off.
        private void Start()
        {
            if (ShouldShow) Show();
        }

        public void Show()
        {
            if (_title != null) _title.text = PlaytestConsent.Title;
            if (_version != null) _version.text = GameVersion.Label;
            if (_body != null) _body.text = PlaytestConsent.Body(PlaytestSession.Folder);
            if (_screen != null) _screen.SetActive(true);
            PauseGameplayKeys();
        }

        /// <summary>The tester's answer: the log on (a new file starts now) or off (nothing is recorded).</summary>
        public void Choose(bool logOn)
        {
            if (logOn) PlaytestSession.Begin(GameVersion.Current);
            else PlaytestSession.Decline();
            if (_screen != null) _screen.SetActive(false);
            ResumeGameplayKeys();
        }

        private readonly System.Collections.Generic.List<InputAction> _paused = new();

        /// <summary>Switches off the game's keys that are on now, so only those come back.</summary>
        private void PauseGameplayKeys()
        {
            InputActionMap map = _actions != null ? _actions.FindActionMap(GameplayMap) : null;
            if (map == null) return;
            foreach (InputAction action in map.actions)
                if (action.enabled)
                {
                    _paused.Add(action);
                    action.Disable();
                }
        }

        private void ResumeGameplayKeys()
        {
            foreach (InputAction action in _paused) action.Enable();
            _paused.Clear();
        }
    }
}
