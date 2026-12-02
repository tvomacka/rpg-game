using System.Collections.Generic;
using System.Linq;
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
    /// <item>Lines go into a scrollable history of everything said with this person, earlier conversations included;
    /// the newest line is at the bottom and scrolled to. Continue (or Space / Enter) moves on.</item>
    /// <item>Options are buttons (or number keys) under the history. Options a condition hides are not shown. A
    /// question already asked is dimmed with an "asked" mark and still works; the menu keeps its order
    /// (<see cref="ConversationLog.MenuOrder"/>), with the closing option (<c>#last</c>) always last.</item>
    /// </list>
    /// Public <see cref="Advance"/> / <see cref="Choose(int)"/> let PlayMode tests drive it without faking input.
    /// </summary>
    public sealed class DialogueUi : DialoguePresenterBase
    {
        /// <summary>The line tag that keeps an option at the end of its menu ("That's all for now").</summary>
        public const string LastOptionTag = "last";
        public const string AskedMark = "(asked)";

        [SerializeField] private GameObject? _panel;
        [SerializeField] private CaseDialogue? _dialogue;
        [SerializeField] private ConversationHistoryView? _history;
        [SerializeField] private Button? _continueButton;
        [SerializeField] private RectTransform? _optionParent;
        [Tooltip("Inactive template, cloned once per option.")]
        [SerializeField] private Button? _optionTemplate;
        [SerializeField] private Color _askedColor = new(0.62f, 0.6f, 0.56f, 1f);
        [SerializeField] private Color _optionColor = new(1f, 0.92f, 0.7f, 1f);

        private readonly List<Button> _optionButtons = new();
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
        /// <summary>The options on screen in display order, as shown (without their number or "asked" mark).</summary>
        public IReadOnlyList<string> OptionTexts => _optionTexts;
        /// <summary>For each option on screen: already asked, so shown dimmed.</summary>
        public IReadOnlyList<bool> OptionAsked => _optionAsked;
        /// <summary>The option buttons on screen, in display order.</summary>
        public IReadOnlyList<Button> OptionButtons => _optionButtons;
        /// <summary>Every line shown in this conversation ("Mira: …" or bare narration), for tests.</summary>
        public List<string> Transcript { get; } = new();
        public ConversationHistoryView? History => _history;

        private ConversationLog? Log => _dialogue != null ? _dialogue.Log : null;

        private void Awake()
        {
            // Every line is shown through the history view. A scene built before it existed would show the options
            // and nothing else (PR #23: an open editor kept the old scene in memory after a pull), so say so loudly.
            if (_history == null || _dialogue == null)
                Debug.LogError($"{nameof(DialogueUi)} on '{name}' has no history view or CaseDialogue, so no dialogue text can show. " +
                               "The open scene is older than the code: reopen Assets/_Project/Scenes/FirstCase.unity from disk " +
                               "(don't save the open one), or run RpgGame > Rebuild FirstCase Scene.", this);
            if (_continueButton != null) _continueButton.onClick.AddListener(Advance);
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
            Speaker = LineText = string.Empty;
            _person = _dialogue != null ? _dialogue.CurrentNode : null;
            if (_person != null) Log?.BeginConversation(_person);
            SetOpen(true);
            RefreshHistory(jumpToNewest: true);
            return YarnTask.CompletedTask;
        }

        public override YarnTask OnDialogueCompleteAsync(System.Threading.CancellationToken token)
        {
            IsWaitingOnLine = IsWaitingOnOptions = false;
            _person = null;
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
            Transcript.Add(Speaker.Length > 0 ? $"{Speaker}: {LineText}" : LineText);
            if (_person != null) Log?.AddLine(_person, Speaker, LineText);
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

            // Hidden by its condition: not shown at all. The rest in the menu's stable order.
            List<DialogueOption> available = options.Where(o => o.IsAvailable).ToList();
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
                label.text = asked ? $"{index + 1}. {text}  <size=18>{AskedMark}</size>" : $"{index + 1}. {text}";
                label.color = asked ? _askedColor : _optionColor;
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
            if (chosen != null && _person != null && Log != null)
            {
                Log.MarkAsked(_person, chosen.TextID);
                Log.AddChoice(_person, chosen.Line.TextWithoutCharacterName.Text?.Trim() ?? string.Empty);
            }

            if (this != null)
            {
                ClearOptions();
                RefreshHistory();
            }

            return chosen;
        }

        private static bool IsLast(DialogueOption option) =>
            option.Line.Metadata != null && System.Array.IndexOf(option.Line.Metadata, LastOptionTag) >= 0;

        private void RefreshHistory(bool jumpToNewest = false)
        {
            if (_history == null) return;
            _history.Show(_person != null && Log != null ? Log.History(_person) : null, OpenJournalAt, jumpToNewest);
        }

        private void OpenJournalAt(string clueId)
        {
            var journal = FindAnyObjectByType<Investigation.JournalUi>(FindObjectsInactive.Include);
            if (journal != null) journal.ShowClue(clueId);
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
