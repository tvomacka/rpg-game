using RpgGame.Localization;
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
        [Tooltip("The intro screens (#36), shown once the tester answers; the game's keys stay off until they end.")]
        [SerializeField] private IntroScreensUi _intro;
        [Tooltip("Opens the credits (owner, PR #37); this screen hides while they show.")]
        [SerializeField] private Button _creditsButton;
        [SerializeField] private CreditsUi _credits;

        /// <summary>For tests and trying it out: show the screen in the editor too.</summary>
        public static bool ShowInEditor { get; set; }

        public bool IsShown => _screen != null && _screen.activeSelf;
        public string BodyText => _body != null ? _body.text : null;
        public string VersionText => _version != null ? _version.text : null;
        public Button LogOnButton => _logOnButton;
        public Button LogOffButton => _logOffButton;
        public IntroScreensUi Intro => _intro;
        public Button CreditsButton => _creditsButton;
        public CreditsUi Credits => _credits;

        /// <summary>Whether the screen comes up when the scene starts.</summary>
        public static bool ShouldShow =>
            !PlaytestSession.ConsentAnswered && (Application.isEditor ? ShowInEditor : !Application.isBatchMode);

        private void Awake()
        {
            if (_screen != null) _screen.SetActive(false);
            if (_logOnButton != null) _logOnButton.onClick.AddListener(() => Choose(true));
            if (_logOffButton != null) _logOffButton.onClick.AddListener(() => Choose(false));
            if (_creditsButton != null) _creditsButton.onClick.AddListener(ShowCredits);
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
            if (_body != null) _body.text = PlaytestConsent.Body(PlaytestSession.FolderForDisclaimer);
            // A language with gendered texts first needs to know which ones (#43, LanguageChoiceUi).
            if (_logOnButton != null) _logOnButton.interactable = !Languages.NeedsGender;
            if (_logOffButton != null) _logOffButton.interactable = !Languages.NeedsGender;
            if (_screen != null) _screen.SetActive(true);
            PauseGameplayKeys();
        }

        /// <summary>
        /// The tester's answer: the log on (a new file starts now) or off (nothing is recorded). Then the intro screens
        /// (#36); the game's keys come back when they end.
        /// </summary>
        public void Choose(bool logOn)
        {
            if (logOn) PlaytestSession.Begin(GameVersion.Current);
            else PlaytestSession.Decline();
            if (_screen != null) _screen.SetActive(false);
            if (_intro != null) _intro.Begin(ResumeGameplayKeys);
            else ResumeGameplayKeys();
        }

        /// <summary>The credits, over this screen, which hides until they close (one window at a time).</summary>
        public void ShowCredits()
        {
            if (_credits == null || !IsShown) return;
            _screen.SetActive(false);
            _credits.Open(() => _screen.SetActive(true));
        }

        /// <summary>For the smoke test's screenshots: answer with the log off and skip the intro, straight into the game.</summary>
        public void ChooseLogOffAndSkipIntro() => ChooseAndSkipIntro(false);

        /// <summary>For the smoke test: answer (the log on or off) and skip the intro, straight into the game.</summary>
        public void ChooseAndSkipIntro(bool logOn)
        {
            if (!IsShown) return;
            Choose(logOn);
            if (_intro != null && _intro.IsShown) _intro.Skip();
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
