using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// Placeholder uGUI journal: a panel listing the found clues with their text (J key or the Journal button), and a
    /// short "New clue" notification whenever one is found. Entries are rebuilt from what the case has recorded
    /// (<see cref="ClueText.Journal"/>): a skill finding, once written, stays even if the skill is toggled off.
    /// </summary>
    public sealed class JournalUi : MonoBehaviour
    {
        public const string JournalActionPath = "Gameplay/Journal";
        public const string CancelActionPath = "Gameplay/Cancel";

        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private CaseRunner _case;
        [SerializeField] private GameObject _panel;
        [SerializeField] private RectTransform _entryParent;
        [Tooltip("Inactive template, cloned once per found clue.")]
        [SerializeField] private JournalEntryView _entryTemplate;
        [SerializeField] private GameObject _emptyHint;
        [SerializeField] private Button _openButton;
        [SerializeField] private Button _closeButton;
        [SerializeField] private GameObject _notification;
        [SerializeField] private Text _notificationText;
        [SerializeField, Min(0.5f)] private float _notificationSeconds = 3.5f;

        private readonly List<JournalEntryView> _entries = new();
        private readonly List<string> _recent = new(); // new clues in the notification currently showing
        private readonly List<string> _recentUpdates = new(); // journal updates in it
        private InputAction _toggle;
        private InputAction _cancel;
        private float _notificationUntil;
        private bool _subscribed;

        public bool IsOpen => _panel != null && _panel.activeSelf;
        public IReadOnlyList<JournalEntryView> Entries => _entries;
        public bool IsNotificationVisible => _notification != null && _notification.activeSelf;
        public string NotificationText => _notificationText != null ? _notificationText.text : null;

        private void Awake()
        {
            if (_entryTemplate != null) _entryTemplate.gameObject.SetActive(false);
            if (_panel != null) _panel.SetActive(false);
            if (_notification != null) _notification.SetActive(false);
            if (_openButton != null) _openButton.onClick.AddListener(Toggle);
            if (_closeButton != null) _closeButton.onClick.AddListener(Close);
        }

        private void OnEnable()
        {
            if (_actions != null)
            {
                _toggle = _actions.FindAction(JournalActionPath, throwIfNotFound: true);
                _cancel = _actions.FindAction(CancelActionPath, throwIfNotFound: true);
                _toggle.Enable();
                _cancel.Enable();
            }

            Subscribe();
        }

        private void Start() => Subscribe(); // the CaseRunner's state exists once every Awake has run

        private void OnDisable()
        {
            _toggle?.Disable();
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_subscribed || _case == null || _case.State == null) return;
            _case.State.OnClueFound += HandleClueFound;
            _case.State.OnClueUpdated += HandleClueUpdated;
            _subscribed = true;
            Rebuild();
        }

        private void Unsubscribe()
        {
            if (!_subscribed || _case == null) return;
            if (_case.State != null)
            {
                _case.State.OnClueFound -= HandleClueFound;
                _case.State.OnClueUpdated -= HandleClueUpdated;
            }
            _subscribed = false;
        }

        private void Update()
        {
            if (_toggle != null && _toggle.WasPressedThisFrame()) Toggle();
            else if (_cancel != null && _cancel.WasPressedThisFrame()) Close();

            if (IsNotificationVisible && Time.unscaledTime >= _notificationUntil)
            {
                _notification.SetActive(false);
                _recent.Clear();
                _recentUpdates.Clear();
            }
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (_panel == null) return;
            Rebuild();
            _panel.SetActive(true);
        }

        public void Close()
        {
            if (_panel != null) _panel.SetActive(false);
        }

        /// <summary>The journal text shown for a clue, or null if it isn't listed.</summary>
        public string EntryText(string clueId)
        {
            foreach (JournalEntryView e in _entries)
                if (e.ClueId == clueId) return e.Body;
            return null;
        }

        private void HandleClueFound(ClueDefinition clue)
        {
            Rebuild();
            _recent.Add(ClueText.Title(clue, _case.Definition));
            ShowNotification();
        }

        /// <summary>
        /// The journal changed for something already known (a skill finding, or herbs seen earlier now recorded):
        /// "Journal updated", not counted as a new clue.
        /// </summary>
        private void HandleClueUpdated(ClueDefinition clue)
        {
            Rebuild();
            _recentUpdates.Add(ClueText.Title(clue, _case.Definition));
            ShowNotification();
        }

        /// <summary>
        /// One line for whatever happened while it shows: the latest of each kind by name, the rest counted, e.g.
        /// "New clue: Withered herbs (desk window) · Journal updated: Healthy herbs (far window)".
        /// </summary>
        private void ShowNotification()
        {
            if (_notification == null) return;
            var parts = new List<string>();
            if (_recent.Count > 0) parts.Add("New clue: " + Latest(_recent));
            if (_recentUpdates.Count > 0) parts.Add("Journal updated: " + Latest(_recentUpdates));
            _notificationText.text = string.Join(" · ", parts);
            _notification.SetActive(true);
            _notificationUntil = Time.unscaledTime + _notificationSeconds;
        }

        private static string Latest(List<string> titles) =>
            titles[titles.Count - 1] + (titles.Count > 1 ? $" (+{titles.Count - 1} more)" : "");

        private void Rebuild()
        {
            if (_entryTemplate == null || _entryParent == null || _case == null || _case.State == null) return;
            foreach (JournalEntryView e in _entries)
                if (e != null) Destroy(e.gameObject);
            _entries.Clear();

            foreach (ClueDefinition clue in _case.State.FoundClues)
            {
                JournalEntryView view = Instantiate(_entryTemplate, _entryParent);
                view.name = "Entry_" + clue.Id;
                view.Show(clue.Id, ClueText.Title(clue, _case.Definition), ClueText.Journal(clue, _case.State));
                view.gameObject.SetActive(true);
                _entries.Add(view);
            }

            if (_emptyHint != null) _emptyHint.SetActive(_entries.Count == 0);
        }
    }
}
