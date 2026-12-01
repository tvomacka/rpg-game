using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// Placeholder uGUI journal: a panel listing the found clues with their text (J key or the Journal button), and a
    /// short "New clue" notification whenever one is found. Entries are rebuilt from <see cref="ClueText.Journal"/>,
    /// so toggling a skill changes what they say.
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
        private readonly List<string> _recent = new(); // titles in the notification currently showing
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
            _case.Skills.Changed += HandleSkillChanged;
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
            if (_case.Skills != null) _case.Skills.Changed -= HandleSkillChanged;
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
            if (_notification == null) return;
            _recent.Add(clue.Title);
            // The latest by name; any others found while it shows are counted, so the line stays short.
            _notificationText.text = "New clue: " + clue.Title + (_recent.Count > 1 ? $" (+{_recent.Count - 1} more)" : "");
            _notification.SetActive(true);
            _notificationUntil = Time.unscaledTime + _notificationSeconds;
        }

        /// <summary>A found clue gained a line: say so, without counting it as a new clue.</summary>
        private void HandleClueUpdated(ClueDefinition clue)
        {
            Rebuild();
            if (_notification == null) return;
            _recent.Clear();
            _notificationText.text = "Journal updated: " + clue.Title;
            _notification.SetActive(true);
            _notificationUntil = Time.unscaledTime + _notificationSeconds;
        }

        private void HandleSkillChanged(Skill _) => Rebuild();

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
                view.Show(clue.Id, clue.Title, ClueText.Journal(clue, _case.Skills, _case.State));
                view.gameObject.SetActive(true);
                _entries.Add(view);
            }

            if (_emptyHint != null) _emptyHint.SetActive(_entries.Count == 0);
        }
    }
}
