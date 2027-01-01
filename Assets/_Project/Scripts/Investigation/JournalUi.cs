using System.Collections.Generic;
using RpgGame.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// Placeholder uGUI journal: a panel listing the topics found so far, each with its lines (J key or the Journal
    /// button), and one short "Journal updated: &lt;topic&gt;" notification per event, however many lines it added
    /// (#29, see <see cref="JournalNotifications"/>). Entries are rebuilt from what the case has recorded
    /// (<see cref="ClueText.Lines"/>): a skill finding, once written, stays even if the skill is toggled off.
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

        [Header("Nothing left to find (#8, M6)")]
        [Tooltip("At the top of the Notes tab once everything in the case has been found; hidden until then. Optional.")]
        [SerializeField] private Text _everythingFoundText;
        [Tooltip("How long the notification stays up when it also says that everything has been found.")]
        [SerializeField, Min(0.5f)] private float _everythingFoundSeconds = 8f;

        [Header("Tabs (M4): Notes | Conversations")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("_notesTab")] private Button _notesTab;
        [SerializeField] private Button _conversationsTab;
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("_notesView")] private GameObject _notesView;
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("_notesScroll")] private ScrollRect _notesScroll;
        [SerializeField] private GameObject _conversationsView;
        [Tooltip("Optional. Without it there's no Conversations tab content.")]
        [SerializeField] private RpgGame.Dialogue.CaseDialogue _dialogue;
        [SerializeField] private RpgGame.Dialogue.ConversationHistoryView _history;
        [SerializeField] private RectTransform _personParent;
        [Tooltip("Inactive template, cloned once per person talked to.")]
        [SerializeField] private Button _personTemplate;
        [SerializeField] private GameObject _noConversationsHint;

        [Header("Presenting (#24)")]
        [Tooltip("The dialogue window entries are presented to. Optional: without it entries are never presented.")]
        [SerializeField] private RpgGame.Dialogue.DialogueUi _dialogueUi;
        [Tooltip("Objects' action menus (#30): topics can be presented to the open object. Optional.")]
        [SerializeField] private RpgGame.Interaction.PlayerInteractor _objectMenu;
        [Tooltip("Shows who or what Present goes to right now (\"Presenting to: Rug\"). Optional.")]
        [SerializeField] private Text _presentTargetText;

        /// <summary>The prefix of the current Present target's label.</summary>
        public static string PresentTarget(string name) => GameText.Get("journal.presenting_to", name);

        public enum Tab { Notes, Conversations }

        private static readonly Color ActiveTabColor = new(0.45f, 0.36f, 0.2f, 0.98f);
        private static readonly Color InactiveTabColor = new(0.2f, 0.16f, 0.1f, 0.9f);

        private readonly List<Button> _personButtons = new();
        private readonly List<JournalEntryView> _entries = new();
        private JournalNotifications _notifications;
        private readonly List<string> _highlightedLines = new(); // clue ids a "noted" marker highlighted
        private InputAction _toggle;
        private InputAction _cancel;
        private float _notificationUntil;
        private bool _subscribed;
        private (string Person, bool Enabled) _presentState; // what the entries were last set for
        private readonly Dictionary<string, float> _conversationScroll = new(); // per person: where the tab was left
        private string _shownPerson; // whose history the Conversations tab shows now; null while it isn't shown

        public bool IsOpen => _panel != null && _panel.activeSelf;
        public IReadOnlyList<JournalEntryView> Entries => _entries;
        public bool IsNotificationVisible => _notification != null && _notification.activeSelf;
        public string NotificationText => _notificationText != null ? _notificationText.text : null;
        public Tab ActiveTab { get; private set; } = Tab.Notes;
        /// <summary>Whose conversations the Conversations tab shows; null before anyone was talked to.</summary>
        public string SelectedPerson { get; private set; }
        /// <summary>The people listed on the Conversations tab, in the order they were first talked to.</summary>
        public IReadOnlyList<string> ConversationPeople => _dialogue != null ? _dialogue.Log.People : System.Array.Empty<string>();
        public RpgGame.Dialogue.ConversationHistoryView ConversationHistory => _history;
        /// <summary>"Presenting to: Rug" while something can be presented to; empty otherwise.</summary>
        public string PresentTargetLabel =>
            _presentTargetText != null && _presentTargetText.gameObject.activeSelf ? _presentTargetText.text : string.Empty;

        /// <summary>The topic a "noted" marker last opened; null if none.</summary>
        public string HighlightedTopicId { get; private set; }
        /// <summary>The clues whose lines that marker highlighted.</summary>
        public IReadOnlyList<string> HighlightedLineIds => _highlightedLines;
        /// <summary>How many "Journal updated" notifications have been shown (#29: one per event).</summary>
        public int NotificationCount => _notifications?.Count ?? 0;

        /// <summary>
        /// The "nothing left to find" line shows at the top of the Notes tab (#8): only once everything in the case has been
        /// found (<see cref="CaseState.HasFoundEverything"/>).
        /// </summary>
        public bool IsEverythingFoundShown => _everythingFoundText != null && _everythingFoundText.gameObject.activeSelf;

        /// <summary>The line's text, from the case data; empty while it isn't shown.</summary>
        public string EverythingFoundText => IsEverythingFoundShown ? _everythingFoundText.text : string.Empty;

        private void Awake()
        {
            if (_personTemplate != null) _personTemplate.gameObject.SetActive(false);
            if (_history != null) _history.IsLive = false; // a history to read: it stays where the player left it
            if (_notesTab != null) _notesTab.onClick.AddListener(() => ShowTab(Tab.Notes));
            if (_conversationsTab != null) _conversationsTab.onClick.AddListener(() => ShowTab(Tab.Conversations));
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
            _notifications ??= new JournalNotifications(_case.Definition);
            _case.State.OnClueFound += HandleClueFound;
            _case.State.OnClueUpdated += HandleClueUpdated;
            if (_dialogue != null) _dialogue.Log.Changed += HandleConversationChanged;
            _subscribed = true;
            Rebuild();
            ApplyTab();
        }

        private void Unsubscribe()
        {
            if (!_subscribed || _case == null) return;
            if (_case.State != null)
            {
                _case.State.OnClueFound -= HandleClueFound;
                _case.State.OnClueUpdated -= HandleClueUpdated;
            }
            if (_dialogue != null) _dialogue.Log.Changed -= HandleConversationChanged;
            _subscribed = false;
        }

        private void Update()
        {
            if (_toggle != null && _toggle.WasPressedThisFrame()) Toggle();
            else if (_cancel != null && _cancel.WasPressedThisFrame()) Close();

            if (IsNotificationVisible && Time.unscaledTime >= _notificationUntil)
            {
                _notification.SetActive(false);
                _notifications?.Expire();
            }

            // A conversation opened or closed, or its question menu came up or went: the entries follow.
            if (CurrentPresentState() != _presentState) RefreshPresent();
        }

        /// <summary>
        /// Everything recorded this frame is one event (an inspection, a reaction's commands): one notification (#29).
        /// </summary>
        private void LateUpdate()
        {
            if (_notifications != null && _notifications.Flush()) ShowNotification();
        }

        /// <summary>The case's "nothing left to find" text, or null if it has none.</summary>
        private string EverythingFoundMessage =>
            _case != null && _case.Definition != null && !string.IsNullOrWhiteSpace(_case.Definition.EverythingFoundText)
                ? _case.Definition.EverythingFoundText.Trim()
                : null;

        /// <summary>
        /// What topics are presented to now: the person being talked to (#24), else the object whose action menu is
        /// open (#30); null when neither.
        /// </summary>
        private IPresentTarget CurrentTarget()
        {
            if (_dialogueUi != null && _dialogueUi.IsOpen) return _dialogueUi;
            if (_objectMenu != null && _objectMenu.PresentTo != null) return _objectMenu;
            return null;
        }

        /// <summary>Who or what is presented to (null: nothing), and whether an entry can be presented right now.</summary>
        private (string Person, bool Enabled) CurrentPresentState() =>
            CurrentTarget() is { } t ? (t.PresentTo, t.CanPresent) : (null, false);

        /// <summary>Every entry a handle to drag while a conversation is open; "(shown)" on those already presented to that person.</summary>
        private void RefreshPresent()
        {
            _presentState = CurrentPresentState();
            if (_presentTargetText != null)
            {
                bool shown = _presentState.Person != null;
                _presentTargetText.text = shown ? PresentTarget(_presentState.Person) : string.Empty;
                _presentTargetText.gameObject.SetActive(shown);
            }

            foreach (JournalEntryView e in _entries) ApplyPresent(e);
            if (IsOpen && ActiveTab == Tab.Conversations) RefreshConversations();
        }

        private void ApplyPresent(JournalEntryView e)
        {
            (string person, bool enabled) = _presentState;
            bool presented = person != null && CurrentTarget() is { } t && t.IsPresented(e.TopicId);
            e.SetPresent(person != null, enabled, presented);
        }

        /// <summary>Presents a topic to the person being talked to (#24, #29) or the open object (#30). False if that isn't possible right now.</summary>
        public bool Present(string topicId)
        {
            bool done = CurrentTarget() is { } t && t.Present(topicId);
            if (done) RefreshPresent();
            return done;
        }

        /// <summary>Something was presented some other way (dropped on the target): the "(shown)" marks follow.</summary>
        public void PresentChanged() => RefreshPresent();

        /// <summary>The journal entry view for a topic, or null if it isn't listed.</summary>
        public JournalEntryView Entry(string topicId) => _entries.Find(e => e.TopicId == topicId);

        /// <summary>The entry view of the topic a clue is a line of, or null if that line isn't listed.</summary>
        public JournalEntryView EntryForLine(string clueId) => _entries.Find(e => e.LineText(clueId) != null);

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
            ApplyTab();
        }

        public void Close()
        {
            RememberConversationScroll();
            if (_panel != null) _panel.SetActive(false);
        }

        public void ShowTab(Tab tab)
        {
            if (tab != ActiveTab) RememberConversationScroll();
            ActiveTab = tab;
            if (tab == Tab.Conversations && SelectedPerson == null && ConversationPeople.Count > 0)
                SelectedPerson = ConversationPeople[0];
            if (IsOpen) ApplyTab();
            else Open();
        }

        /// <summary>The Conversations tab, showing everything said with <paramref name="person"/>.</summary>
        public void ShowPerson(string person)
        {
            RememberConversationScroll();
            SelectedPerson = person;
            ShowTab(Tab.Conversations);
        }

        /// <summary>A conversation's "noted" marker: open the journal at its topic with the lines it noted highlighted.</summary>
        public void ShowNote(RpgGame.Dialogue.JournalNote note)
        {
            if (note != null) ShowTopic(note.TopicId, note.LineIds);
        }

        /// <summary>Opens the journal at the topic <paramref name="clueId"/> is a line of, with that line highlighted.</summary>
        public void ShowLine(string clueId)
        {
            JournalTopic topic = _case != null && _case.Definition != null ? _case.Definition.TopicOf(clueId) : null;
            if (topic != null) ShowTopic(topic.Id, new[] { clueId });
        }

        /// <summary>Opens the journal at a topic and highlights the lines of <paramref name="clueIds"/> there.</summary>
        public void ShowTopic(string topicId, IEnumerable<string> clueIds)
        {
            RememberConversationScroll(); // a link followed from the Conversations tab: coming back finds the same place
            HighlightedTopicId = topicId;
            _highlightedLines.Clear();
            if (clueIds != null) _highlightedLines.AddRange(clueIds);
            ActiveTab = Tab.Notes;
            Open(); // rebuilds the entries, applies the highlight and the tab
            JournalEntryView entry = _entries.Find(e => e.TopicId == topicId);
            if (entry == null || _notesScroll == null) return;

            // Scroll so the entry's top is in view.
            Canvas.ForceUpdateCanvases();
            RectTransform content = _notesScroll.content, viewport = _notesScroll.viewport;
            float hidden = content.rect.height - viewport.rect.height;
            if (hidden <= 0f) return;
            float top = -((RectTransform)entry.transform).anchoredPosition.y - ((RectTransform)entry.transform).rect.height * (1f - ((RectTransform)entry.transform).pivot.y);
            _notesScroll.verticalNormalizedPosition = Mathf.Clamp01(1f - top / hidden);
        }

        private void ApplyTab()
        {
            bool notes = ActiveTab == Tab.Notes;
            if (_notesView != null) _notesView.SetActive(notes);
            if (_conversationsView != null) _conversationsView.SetActive(!notes);
            if (notes) _shownPerson = null;
            Tint(_notesTab, notes);
            Tint(_conversationsTab, !notes);
            if (!notes) RefreshConversations();
        }

        private static void Tint(Button tab, bool active)
        {
            if (tab != null && tab.targetGraphic != null) tab.targetGraphic.color = active ? ActiveTabColor : InactiveTabColor;
        }

        private void HandleConversationChanged(string person)
        {
            if (IsOpen && ActiveTab == Tab.Conversations) RefreshConversations();
        }

        /// <summary>
        /// Remembers where the Conversations tab is scrolled for the person it shows, before it is left (another tab, a
        /// followed link, another person, closing the journal). Owner, PR #25: coming back finds the same place.
        /// </summary>
        private void RememberConversationScroll()
        {
            if (_shownPerson != null && _history != null) _conversationScroll[_shownPerson] = _history.ScrollOffset;
        }

        /// <summary>Where the Conversations tab was left for <paramref name="person"/>; null if it was never shown.</summary>
        public float? ConversationScroll(string person) =>
            person != null && _conversationScroll.TryGetValue(person, out float y) ? y : null;

        /// <summary>
        /// One button per person talked to, and the selected person's whole history, oldest first. It stays where the
        /// player left it: refreshed in place, it keeps its position; shown again for a person, it returns to where it
        /// was left; shown for the first time, it starts at the newest line. It never follows new lines by itself:
        /// that is the live dialogue window's job.
        /// </summary>
        private void RefreshConversations()
        {
            foreach (Button b in _personButtons)
                if (b != null)
                {
                    b.gameObject.SetActive(false);
                    Destroy(b.gameObject);
                }
            _personButtons.Clear();
            IReadOnlyList<string> people = ConversationPeople;
            if (SelectedPerson == null && people.Count > 0) SelectedPerson = people[0];
            if (_noConversationsHint != null) _noConversationsHint.SetActive(people.Count == 0);

            if (_personTemplate != null && _personParent != null)
                foreach (string person in people)
                {
                    Button b = Instantiate(_personTemplate, _personParent);
                    b.name = "Person_" + person;
                    b.GetComponentInChildren<Text>().text = person;
                    string p = person;
                    b.onClick.AddListener(() => ShowPerson(p));
                    Tint(b, person == SelectedPerson);
                    b.gameObject.SetActive(true);
                    _personButtons.Add(b);
                }

            // While talking, a line that recorded something can be dragged from here too, to present its noted entry.
            if (_history != null && _dialogue != null)
            {
                bool inPlace = _shownPerson != null && _shownPerson == SelectedPerson;
                _history.Show(SelectedPerson != null ? _dialogue.Log.History(SelectedPerson) : null, ShowNote, false,
                    _presentState.Person != null, _presentState.Enabled);
                if (!inPlace && SelectedPerson != null)
                {
                    if (ConversationScroll(SelectedPerson) is { } y) _history.SetScrollOffset(y);
                    else _history.ScrollToBottom();
                }
                _shownPerson = SelectedPerson;
            }
        }

        /// <summary>
        /// The plain journal text of a clue's line (its text, then its skill finding on the next line), as listed under
        /// its topic; null if it isn't listed.
        /// </summary>
        public string LineText(string clueId)
        {
            foreach (JournalEntryView e in _entries)
                if (e.LineText(clueId) is { } text) return text;
            return null;
        }

        /// <summary>A line was added to a topic. Shown with whatever else this frame records (<see cref="LateUpdate"/>).</summary>
        private void HandleClueFound(ClueDefinition clue)
        {
            Rebuild();
            _notifications?.Changed(clue);
        }

        /// <summary>A known line gained its skill finding, or herbs seen earlier are now recorded: the same, one notification per event.</summary>
        private void HandleClueUpdated(ClueDefinition clue)
        {
            Rebuild();
            _notifications?.Changed(clue);
        }

        /// <summary>The notification said, once, that there is nothing left to find (#8): its message.</summary>
        public event System.Action<string> EverythingFoundAnnounced;

        /// <summary>"Journal updated: &lt;topic&gt;", naming each topic the event changed once, e.g. "Journal updated: The dust on Hollen's boots".</summary>
        private void ShowNotification()
        {
            if (_notification == null || _notifications == null) return;
            _notificationText.text = _notifications.Text;
            float seconds = _notificationSeconds;

            // #8: the event that found the last thing also says, once, that there is nothing left to find. The same
            // notification, a second line: no window of its own, nothing to dismiss.
            if (EverythingFoundMessage is { } message && _case.State != null &&
                _notifications.TryAnnounceEverythingFound(_case.State.HasFoundEverything))
            {
                _notificationText.text += "\n" + message;
                seconds = Mathf.Max(seconds, _everythingFoundSeconds);
                EverythingFoundAnnounced?.Invoke(message);
            }

            _notification.SetActive(true);
            _notificationUntil = Time.unscaledTime + seconds;
        }

        private void Rebuild()
        {
            if (_entryTemplate == null || _entryParent == null || _case == null || _case.State == null) return;
            foreach (JournalEntryView e in _entries)
                if (e != null) Destroy(e.gameObject);
            _entries.Clear();

            foreach (JournalTopic topic in _case.State.FoundTopics())
            {
                JournalEntryView view = Instantiate(_entryTemplate, _entryParent);
                view.name = "Entry_" + topic.Id;
                view.Show(topic.Id, ClueText.Title(topic, _case.Definition), ClueText.Lines(topic, _case.State));
                if (topic.Id == HighlightedTopicId) view.SetHighlighted(_highlightedLines);
                view.gameObject.SetActive(true);
                ApplyPresent(view);
                _entries.Add(view);
            }

            if (_emptyHint != null) _emptyHint.SetActive(_entries.Count == 0);

            if (_everythingFoundText != null)
            {
                string message = _case.State.HasFoundEverything ? EverythingFoundMessage : null;
                _everythingFoundText.text = message ?? string.Empty;
                _everythingFoundText.gameObject.SetActive(message != null);
                _everythingFoundText.transform.SetAsFirstSibling(); // above the topics, where it is seen first
            }
        }
    }
}
