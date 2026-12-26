using System;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Interaction
{
    /// <summary>
    /// The Quit Game button (owner, PR #34): on the HUD next to the Journal button, in the same style. It asks "Quit the
    /// game?" with Quit and Cancel, like closing the case asks "Are you sure?". Quit records "Game closed" in the playtest
    /// log and quits the game (in the editor it stops play mode).
    /// </summary>
    public sealed class QuitGameUi : MonoBehaviour
    {
        public const string ButtonLabel = "Quit Game";
        public const string Question = "Quit the game?";
        public const string QuitLabel = "Quit";
        public const string CancelLabel = "Cancel";

        [SerializeField] private Button _openButton;
        [SerializeField] private GameObject _confirm;
        [SerializeField] private Button _quitButton;
        [SerializeField] private Button _cancelButton;

        /// <summary>What Quit does after recording it. Tests replace it so the run goes on.</summary>
        public static Action QuitAction { get; set; } = QuitNow;

        public bool IsAsking => _confirm != null && _confirm.activeSelf;
        public Button OpenButton => _openButton;
        public Button QuitButton => _quitButton;
        public Button CancelButton => _cancelButton;

        /// <summary>Quit was confirmed; raised before the game quits.</summary>
        public event Action Quitting;

        private void Awake()
        {
            if (_confirm != null) _confirm.SetActive(false);
            if (_openButton != null) _openButton.onClick.AddListener(Ask);
            if (_quitButton != null) _quitButton.onClick.AddListener(Quit);
            if (_cancelButton != null) _cancelButton.onClick.AddListener(Cancel);
        }

        public void Ask()
        {
            if (_confirm != null) _confirm.SetActive(true);
        }

        public void Cancel()
        {
            if (_confirm != null) _confirm.SetActive(false);
        }

        public void Quit()
        {
            if (!IsAsking) return;
            Quitting?.Invoke();
            QuitAction?.Invoke();
        }

        private static void QuitNow()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        // Domain reload may be off in the editor: every play session starts with the real quit.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => QuitAction = QuitNow;
    }
}
