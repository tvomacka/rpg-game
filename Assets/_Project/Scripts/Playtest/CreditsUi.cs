using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Playtest
{
    /// <summary>
    /// The credits (owner, PR #37): <see cref="GameCredits"/> on its own full-screen window (under Quit Game). Opened from
    /// the first screen (<see cref="PlaytestConsentUi"/>) and from the ending (<c>CloseCaseUi</c>); the window that opened
    /// it hides itself first and comes back when Back (or Esc, Backspace) closes the credits: one window at a time.
    /// </summary>
    public sealed class CreditsUi : MonoBehaviour
    {
        [SerializeField] private GameObject _screen;
        [SerializeField] private Text _title;
        [SerializeField] private Text _body;
        [SerializeField] private Button _backButton;

        private Action _onClosed;

        public bool IsShown => _screen != null && _screen.activeSelf;
        public string TitleText => _title != null ? _title.text : null;
        public string BodyText => _body != null ? _body.text : null;
        public Button BackButton => _backButton;

        private void Awake()
        {
            if (_screen != null) _screen.SetActive(false);
            if (_backButton != null) _backButton.onClick.AddListener(Close);
        }

        /// <summary>Shows the credits; <paramref name="onClosed"/> runs once, when they close (to bring back the window underneath).</summary>
        public void Open(Action onClosed)
        {
            _onClosed = onClosed;
            if (_title != null) _title.text = GameCredits.Title;
            if (_body != null) _body.text = GameCredits.Body;
            if (_screen != null) _screen.SetActive(true);
        }

        public void Close()
        {
            if (!IsShown) return;
            _screen.SetActive(false);
            Action closed = _onClosed;
            _onClosed = null;
            closed?.Invoke();
        }

        private void Update()
        {
            if (!IsShown) return;
            Keyboard k = Keyboard.current;
            if (k != null && (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame)) Close();
        }
    }
}
