using System.Collections.Generic;
using System.Linq;
using RpgGame.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yarn.Unity;

#nullable enable

namespace RpgGame.Dialogue
{
    /// <summary>
    /// Placeholder uGUI dialogue presenter (lines and options), in the same legacy-Text style as the rest of the MVP UI.
    /// <list type="bullet">
    /// <item>The title is the person's name, exactly as their hover label shows it (<see cref="CaseDialogue.CurrentTitle"/>),
    /// in the object window's place and style; it sits above the history, so it never scrolls (#39).</item>
    /// <item>Lines go into a scrollable history of everything said with this person, earlier conversations included;
    /// the newest line is at the bottom and scrolled to. Continue (or Space / Enter) moves on.</item>
    /// <item>Options are buttons (or number keys) under the history. Options a condition hides are not shown. A
    /// question already asked is dimmed with an "asked" mark and still works; the menu keeps its order
    /// (<see cref="ConversationLog.MenuOrder"/>), with the closing option (<c>#last</c>) always last.</item>
    /// <item>Presenting (#24): a person's question menu has one option tagged <c>#present</c>. It is never shown; it is
    /// the way in to their reaction. <see cref="Present"/> (a journal entry's Present button, or dropping the entry
    /// on this window) tells the bridge which entry it is and picks that option, so the reaction runs through Yarn like
    /// any answer: in the history, with clue markers, back to the menu after.</item>
    /// </list>
    /// Public <see cref="Advance"/> / <see cref="Choose(int)"/> / <see cref="Present"/> let PlayMode tests drive it without faking input.
    /// </summary>
    public sealed class DialogueUi : DialoguePresenterBase, Investigation.IPresentTarget
    {
        /// <summary>The line tag that keeps an option at the end of its menu ("That's all for now").</summary>
        public const string LastOptionTag = "last";
        /// <summary>The line tag of the hidden option that leads to the person's reaction to a presented entry.</summary>
        public const string PresentOptionTag = "present";
        public static string AskedMark => OptionStyle.AskedMark;
        /// <summary>How presenting shows in the history, after "You:": "(Presents) The rug".</summary>
        public static string Presented(string title) => GameText.Get("history.presents", title);

        [SerializeField] private GameObject? _panel;
        [Tooltip("The person's name, as their hover label shows it (#39). Above the history, so it doesn't scroll.")]
        [SerializeField] private Text? _title;
        [SerializeField] private CaseDialogue? _dialogue;
        [SerializeField] private ConversationHistoryView? _history;
        [SerializeField] private Button? _continueButton;
        [SerializeField] private RectTransform? _optionParent;
        [Tooltip("Inactive template, cloned once per option.")]
        [SerializeField] private Button? _optionTemplate;
        [Tooltip("Opens the journal to present an entry. Optional.")]
        [SerializeField] private Button? _journalButton;

        private readonly List<Button> _optionButtons = new();
        private DialogueOption? _presentOption;
        private readonly List<DialogueOption> _shownOptions = new();
        private readonly List<string> _optionTexts = new();
        private readonly List<bool> _optionAsked = new();
        private bool _advanceRequested;
        private DialogueOption? _chosen;
        private string? _person;

        public bool IsOpen => _panel != null && _panel.activeSelf;
        /// <summary>A line is on screen, waiting for Continue.</summary>
        public bool IsWaitingOnLine { get; private set; }
        /// <summary>Options are on screen, waiting for a choice.</summary>
        public bool IsWaitingOnOptions { get; private set; }
        /// <summary>The speaker of the current line; empty for narration.</summary>
        public string Speaker { get; private set; } = string.Empty;
        /// <summary>The current line's text, as shown, without the speaker.</summary>
        public string LineText { get; private set; } = string.Empty;
        /// <summary>The Yarn id of the line shown ("line:mira_greet_first"), so tests follow lines by id, not by English (rule T4).</summary>
        public string LineId { get; private set; } = string.Empty;
        /// <summary>The options on screen in display order, as shown (without their number or "asked" mark).</summary>
        public IReadOnlyList<string> OptionTexts => _optionTexts;
        /// <summary>The Yarn line ids of the options shown, in the order of <see cref="OptionTexts"/> (rule T4: tests pick by id).</summary>
        public IReadOnlyList<string> OptionIds => _shownOptions.Select(o => o.TextID).ToList();
        /// <summary>For each option on screen: already asked, so shown dimmed.</summary>
        public IReadOnlyList<bool> OptionAsked => _optionAsked;
        /// <summary>The player picked a question: who it was asked (their node) and the option's text as shown.</summary>
        public event System.Action<string?, string>? Asked;
        /// <summary>A journal topic was presented: to whom (their node) and the topic's title.</summary>
        public event System.Action<string?, string>? TopicPresented;
        /// <summary>The option buttons on screen, in display order.</summary>
        public IReadOnlyList<Button> OptionButtons => _optionButtons;
        /// <summary>Every line shown in this conversation ("Mira: …" or bare narration), for tests.</summary>
        public List<string> Transcript { get; } = new();
        public ConversationHistoryView? History => _history;

        /// <summary>The window's title: the person's name, the same as their hover label (#39), as the object window has.</summary>
        public string Title => _title != null ? _title.text : string.Empty;
        /// <summary>The title's text component, for tests of its style and place.</summary>
        public Text? TitleText => _title;

        /// <summary>Who the conversation is with (their node); null when none is open.</summary>
        public string? Person => _person;

        /// <summary>
        /// A journal entry can be presented now: the person's question menu is up and has the way in to their reactions.
        /// Not while a line is being said, nor in a follow-up menu.
        /// </summary>
        public bool CanPresent => IsWaitingOnOptions && _chosen == null && _presentOption != null && _person != null &&
                                  _dialogue != null && _dialogue.Bridge != null;

        /// <summary>Who is being talked to while the window is open (their node); null otherwise.</summary>
        public string? PresentTo => IsOpen ? _person : null;

        /// <summary>The topic was already presented to the person being talked to.</summary>
        public bool IsPresented(string topicId) => _person != null && Log != null && Log.IsPresented(_person, topicId);

        /// <summary>The conversation's log (history, asked questions, presented entries); null without a CaseDialogue.</summary>
        public ConversationLog? Log => _dialogue != null ? _dialogue.Log : null;

        /// <summary>
        /// Presents the journal topic <paramref name="topicId"/> to the person (#24, #29): it goes in the history, is
        /// marked as presented to them, and their reaction starts. False (and nothing happens) if presenting isn't
        /// possible now or the topic isn't in the journal.
        /// </summary>
        public bool Present(string topicId)
        {
            if (!CanPresent || !_dialogue!.Bridge.IsInJournal(topicId)) return false;
            _dialogue.Bridge.Presented = topicId;
            Log!.MarkPresented(_person!, topicId);
            Log.AddChoice(_person!, Presented(_dialogue.Bridge.Title(topicId)), "present:" + topicId);
            TopicPresented?.Invoke(_person, _dialogue.Bridge.Title(topicId));
            _chosen = _presentOption;
            return true;
        }

        private void Awake()
        {
            // Every line is shown through the history view. A scene built before it existed would show the options
            // and nothing else (PR #23: an open editor kept the old scene in memory after a pull), so say so loudly.
            if (_history == null || _dialogue == null || _title == null)
                Debug.LogError($"{nameof(DialogueUi)} on '{name}' has no history view, title or CaseDialogue, so no dialogue text can show. " +
                               "The open scene is older than the code: reopen Assets/_Project/Scenes/FirstCase.unity from disk " +
                               "(don't save the open one), or run RpgGame > Rebuild FirstCase Scene.", this);
            if (_continueButton != null) _continueButton.onClick.AddListener(Advance);
            if (_journalButton != null) _journalButton.onClick.AddListener(OpenJournal);
            if (_optionTemplate != null) _optionTemplate.gameObject.SetActive(false);
            SetOpen(false);
        }

        private void Update()
        {
            Keyboard? k = Keyboard.current;
            if (k == null) return;
            if (IsWaitingOnLine && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                Advance();
            if (!IsWaitingOnOptions) return;
            for (int i = 0; i < _shownOptions.Count && i < 9; i++)
                if (k[Key.Digit1 + i].wasPressedThisFrame) Choose(i);
        }

        /// <summary>Continue past the current line.</summary>
        public void Advance()
        {
            if (IsWaitingOnLine) _advanceRequested = true;
        }

        /// <summary>Pick the option shown at <paramref name="index"/>. False if there's no such option on screen.</summary>
        public bool Choose(int index)
        {
            if (!IsWaitingOnOptions || index < 0 || index >= _shownOptions.Count) return false;
            _chosen = _shownOptions[index];
            Asked?.Invoke(_person, _optionTexts[index]);
            return true;
        }

        /// <summary>Pick the first shown option whose text contains <paramref name="text"/>.</summary>
        public bool Choose(string text)
        {
            for (int i = 0; i < _optionTexts.Count; i++)
                if (_optionTexts[i].Contains(text)) return Choose(i);
            return false;
        }

        public override YarnTask OnDialogueStartedAsync(System.Threading.CancellationToken token)
        {
            Transcript.Clear();
            Speaker = LineText = LineId = string.Empty;
            _person = _dialogue != null ? _dialogue.CurrentNode : null;
            if (_person != null) Log?.BeginConversation(_person);
            if (_title != null) _title.text = _dialogue != null ? _dialogue.CurrentTitle ?? _person ?? string.Empty : string.Empty;
            SetOpen(true);
            RefreshHistory(jumpToNewest: true);
            return YarnTask.CompletedTask;
        }

        public override YarnTask OnDialogueCompleteAsync(System.Threading.CancellationToken token)
        {
            IsWaitingOnLine = IsWaitingOnOptions = false;
            _person = null;
            _presentOption = null;
            if (this != null)
            {
                ClearOptions();
                SetOpen(false);
            }

            return YarnTask.CompletedTask;
        }

        public override async YarnTask RunLineAsync(LocalizedLine line, LineCancellationToken token)
        {
            Speaker = line.CharacterName ?? string.Empty;
            LineText = line.TextWithoutCharacterName.Text?.Trim() ?? string.Empty;
            LineId = line.TextID;
            Transcript.Add(Speaker.Length > 0 ? $"{Speaker}: {LineText}" : LineText);
            if (_person != null) Log?.AddLine(_person, Speaker, LineText, line.TextID);
            ClearOptions();
            RefreshHistory();
            if (_continueButton != null) _continueButton.gameObject.SetActive(true);

            _advanceRequested = false;
            IsWaitingOnLine = true;
            try
            {
                while (!_advanceRequested && !token.IsNextContentRequested && this != null)
                    await YarnTask.Yield();
            }
            finally
            {
                IsWaitingOnLine = false;
            }
        }

        public override async YarnTask<DialogueOption?> RunOptionsAsync(DialogueOption[] options, LineCancellationToken token)
        {
            if (_continueButton != null) _continueButton.gameObject.SetActive(false);
            ClearOptions();
            RefreshHistory(); // a clue recorded after the last line gets its marker now, not after the next line

            // Hidden by its condition: not shown at all. The way in to presenting is never shown either. The rest in
            // the menu's stable order.
            _presentOption = options.FirstOrDefault(o => o.IsAvailable && HasTag(o, PresentOptionTag));
            List<DialogueOption> available = options.Where(o => o.IsAvailable && o != _presentOption).ToList();
            List<int> order = Log != null && _person != null
                ? Log.MenuOrder(_person, available.Select(o => o.TextID).ToList(), available.Select(IsLast).ToList())
                : Enumerable.Range(0, available.Count).ToList();

            foreach (int i in order)
            {
                DialogueOption option = available[i];
                string text = option.Line.TextWithoutCharacterName.Text?.Trim() ?? string.Empty;
                bool asked = Log != null && Log.IsAsked(_person!, option.TextID);
                _shownOptions.Add(option);
                _optionTexts.Add(text);
                _optionAsked.Add(asked);
                if (_optionTemplate == null || _optionParent == null) continue;
                Button button = Instantiate(_optionTemplate, _optionParent);
                int index = _shownOptions.Count - 1;
                button.name = $"Option{index + 1}";
                Text label = button.GetComponentInChildren<Text>();
                OptionStyle.Apply(label, index, text, asked); // the same as an object's actions (owner, PR #33)
                button.onClick.AddListener(() => Choose(index));
                button.gameObject.SetActive(true);
                _optionButtons.Add(button);
            }

            _chosen = null;
            IsWaitingOnOptions = true;
            try
            {
                while (_chosen == null && !token.IsNextContentRequested && this != null)
                    await YarnTask.Yield();
            }
            finally
            {
                IsWaitingOnOptions = false;
            }

            DialogueOption? chosen = _chosen;
            bool presented = chosen != null && chosen == _presentOption; // already in the history (Present)
            _presentOption = null;
            if (chosen != null && !presented && _person != null && Log != null)
            {
                Log.MarkAsked(_person, chosen.TextID);
                Log.AddChoice(_person, chosen.Line.TextWithoutCharacterName.Text?.Trim() ?? string.Empty, chosen.TextID);
            }

            if (this != null)
            {
                ClearOptions();
                RefreshHistory();
            }

            return chosen;
        }

        private static bool IsLast(DialogueOption option) => HasTag(option, LastOptionTag);

        private static bool HasTag(DialogueOption option, string tag) =>
            option.Line.Metadata != null && System.Array.IndexOf(option.Line.Metadata, tag) >= 0;

        /// <summary>The journal, on its Notes tab, to pick a topic to present.</summary>
        private void OpenJournal()
        {
            var journal = FindAnyObjectByType<Investigation.JournalUi>(FindObjectsInactive.Include);
            if (journal != null) journal.ShowTab(Investigation.JournalUi.Tab.Notes);
        }

        private void RefreshHistory(bool jumpToNewest = false)
        {
            if (_history == null) return;
            _history.Show(_person != null && Log != null ? Log.History(_person) : null, OpenJournalAt, jumpToNewest);
        }

        private void OpenJournalAt(JournalNote note)
        {
            var journal = FindAnyObjectByType<Investigation.JournalUi>(FindObjectsInactive.Include);
            if (journal != null) journal.ShowNote(note);
        }

        private void ClearOptions()
        {
            foreach (Button b in _optionButtons)
                if (b != null)
                {
                    b.gameObject.SetActive(false);
                    Destroy(b.gameObject);
                }
            _optionButtons.Clear();
            _shownOptions.Clear();
            _optionTexts.Clear();
            _optionAsked.Clear();
        }

        private void SetOpen(bool open)
        {
            if (_panel != null) _panel.SetActive(open);
        }
    }
}
