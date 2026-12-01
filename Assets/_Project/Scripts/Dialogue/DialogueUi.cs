using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yarn.Unity;

#nullable enable

namespace RpgGame.Dialogue
{
    /// <summary>
    /// Placeholder uGUI dialogue presenter (lines and options), in the same legacy-Text style as the rest of the MVP UI.
    /// A line shows the speaker and text with a Continue button (or Space / Enter); options are buttons (or number
    /// keys) under the last line, so the player still sees what was just said. Options a condition hides are not shown.
    /// Public <see cref="Advance"/> / <see cref="Choose(int)"/> let PlayMode tests drive it without faking input.
    /// </summary>
    public sealed class DialogueUi : DialoguePresenterBase
    {
        [SerializeField] private GameObject? _panel;
        [SerializeField] private GameObject? _speakerRoot;
        [SerializeField] private Text? _speaker;
        [SerializeField] private Text? _line;
        [SerializeField] private Button? _continueButton;
        [SerializeField] private RectTransform? _optionParent;
        [Tooltip("Inactive template, cloned once per option.")]
        [SerializeField] private Button? _optionTemplate;

        private readonly List<Button> _optionButtons = new();
        private readonly List<DialogueOption> _shownOptions = new();
        private readonly List<string> _optionTexts = new();
        private bool _advanceRequested;
        private DialogueOption? _chosen;

        public bool IsOpen => _panel != null && _panel.activeSelf;
        /// <summary>A line is on screen, waiting for Continue.</summary>
        public bool IsWaitingOnLine { get; private set; }
        /// <summary>Options are on screen, waiting for a choice.</summary>
        public bool IsWaitingOnOptions { get; private set; }
        /// <summary>The speaker of the current line; empty for narration.</summary>
        public string Speaker { get; private set; } = string.Empty;
        /// <summary>The current line's text, as shown, without the speaker.</summary>
        public string LineText { get; private set; } = string.Empty;
        /// <summary>The options on screen, as shown (without their number).</summary>
        public IReadOnlyList<string> OptionTexts => _optionTexts;
        /// <summary>Every line shown since the conversation started ("Mira: …" or bare narration), for tests and reading back.</summary>
        public List<string> Transcript { get; } = new();

        private void Awake()
        {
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

        /// <summary>Pick the shown option at <paramref name="index"/>. False if there's no such option on screen.</summary>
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
            SetOpen(true);
            return YarnTask.CompletedTask;
        }

        public override YarnTask OnDialogueCompleteAsync(System.Threading.CancellationToken token)
        {
            IsWaitingOnLine = IsWaitingOnOptions = false;
            ClearOptions();
            if (this != null) SetOpen(false);
            return YarnTask.CompletedTask;
        }

        public override async YarnTask RunLineAsync(LocalizedLine line, LineCancellationToken token)
        {
            Speaker = line.CharacterName ?? string.Empty;
            LineText = line.TextWithoutCharacterName.Text?.Trim() ?? string.Empty;
            Transcript.Add(Speaker.Length > 0 ? $"{Speaker}: {LineText}" : LineText);
            ClearOptions();
            if (_speakerRoot != null) _speakerRoot.SetActive(Speaker.Length > 0);
            if (_speaker != null) _speaker.text = Speaker;
            if (_line != null) _line.text = LineText;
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
            foreach (DialogueOption option in options)
            {
                if (!option.IsAvailable) continue; // hidden by its condition: not shown at all
                string text = option.Line.TextWithoutCharacterName.Text?.Trim() ?? string.Empty;
                _shownOptions.Add(option);
                _optionTexts.Add(text);
                if (_optionTemplate == null || _optionParent == null) continue;
                Button button = Instantiate(_optionTemplate, _optionParent);
                int index = _shownOptions.Count - 1;
                button.name = $"Option{index + 1}";
                button.GetComponentInChildren<Text>().text = $"{index + 1}. {text}";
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
            if (this != null) ClearOptions();
            return chosen;
        }

        private void ClearOptions()
        {
            foreach (Button b in _optionButtons)
                if (b != null) Destroy(b.gameObject);
            _optionButtons.Clear();
            _shownOptions.Clear();
            _optionTexts.Clear();
        }

        private void SetOpen(bool open)
        {
            if (_panel != null) _panel.SetActive(open);
        }
    }
}
