using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Playtest
{
    /// <summary>
    /// The intro screens (#36), shown right after the playtest log's first screen (<see cref="PlaytestConsentUi"/> starts
    /// them) and only when it is shown: who you are, the world and magic, how spells are cast, the case and the controls
    /// (<see cref="IntroText"/>). One screen at a time, the same opaque window and text size as the first screen.
    /// <para>
    /// Next (or Space, Enter) goes on, "Begin" on the last screen; Back (or Backspace, Left arrow) goes back, on every
    /// screen but the first; "Skip the introduction" (or Esc) ends it at once.
    /// The game's keys stay off until it ends (the first screen turns them back on); the playtest log records how it
    /// ended (<see cref="IntroSequence"/>).
    /// </para>
    /// </summary>
    public sealed class IntroScreensUi : MonoBehaviour
    {
        [SerializeField] private GameObject _screen;
        [SerializeField] private Text _title;
        [SerializeField] private Text _page;
        [SerializeField] private Text _body;
        [SerializeField] private Button _nextButton;
        [SerializeField] private Text _nextLabel;
        [SerializeField] private Button _skipButton;
        [SerializeField] private Button _backButton;

        private Action _onDone;

        public bool IsShown => _screen != null && _screen.activeSelf;
        public IntroSequence Sequence { get; private set; }
        public string TitleText => _title != null ? _title.text : null;
        public string PageText => _page != null ? _page.text : null;
        public string BodyText => _body != null ? _body.text : null;
        public Button NextButton => _nextButton;
        public Button SkipButton => _skipButton;
        public Button BackButton => _backButton;

        private void Awake()
        {
            if (_screen != null) _screen.SetActive(false);
            if (_nextButton != null) _nextButton.onClick.AddListener(Next);
            if (_skipButton != null) _skipButton.onClick.AddListener(Skip);
            if (_backButton != null) _backButton.onClick.AddListener(Back);
        }

        /// <summary>Shows the first screen; <paramref name="onDone"/> runs once, when the intro ends.</summary>
        public void Begin(Action onDone)
        {
            Sequence = new IntroSequence(IntroText.Screens);
            _onDone = onDone;
            Refresh();
        }

        public void Next()
        {
            Sequence?.Next();
            Refresh();
        }

        public void Back()
        {
            Sequence?.Back();
            Refresh();
        }

        public void Skip()
        {
            Sequence?.Skip();
            Refresh();
        }

        private void Update()
        {
            if (!IsShown) return;
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (k.escapeKey.wasPressedThisFrame) Skip();
            else if (k.backspaceKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame) Back();
            else if (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Next();
        }

        private void Refresh()
        {
            // A clicked button stays selected, and Space or Enter would then press it as well as go on: one step per key.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

            if (Sequence == null || Sequence.IsDone)
            {
                if (_screen != null) _screen.SetActive(false);
                Action done = _onDone;
                _onDone = null;
                done?.Invoke();
                return;
            }

            IntroScreen s = Sequence.Current;
            if (_title != null) _title.text = s.Title;
            if (_page != null) _page.text = Sequence.PageLabel;
            if (_body != null) _body.text = s.Body;
            if (_nextLabel != null) _nextLabel.text = Sequence.IsLast ? IntroText.LastLabel : IntroText.NextLabel;
            if (_skipButton != null) _skipButton.gameObject.SetActive(!Sequence.IsLast);
            if (_backButton != null) _backButton.gameObject.SetActive(!Sequence.IsFirst);
            if (_screen != null) _screen.SetActive(true);
        }
    }
}
