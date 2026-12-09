using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// Closing the case (M5): the "Close the case" panel, opened at the gate ("Close the case and give your account", owner PR #33;
    /// the debug panel's Case section can open it too), the "Are you sure?" question, and the ending screen with Credits, Start again and Exit.
    /// <para>
    /// The panel never gives the answer away (owner rule): the player names a culprit and builds the method from a few
    /// independent questions. Every list comes from the case definition when the scene starts, all options there from
    /// the start, and none of them grows, shrinks or changes as clues are found. Thin: the lookup is
    /// <see cref="CaseEndings"/>; the answer is a <see cref="CaseAnswer"/>.
    /// </para>
    /// Restart reloads the scene, which builds a fresh case state (the Yarn registry is freed by <c>CaseDialogue</c>).
    /// </summary>
    public sealed class CloseCaseUi : MonoBehaviour
    {
        public const string ConfirmQuestion = "Are you sure? The case will be closed.";
        public const string CulpritButtonPrefix = "Culprit_";
        public const string OptionButtonPrefix = "Option_";
        /// <summary>The ending's button that quits the game (owner, PR #40).</summary>
        public const string ExitLabel = "Exit";

        [SerializeField] private CaseRunner _case;
        [SerializeField] private JournalUi _journal;
        [Tooltip("Ended when the panel opens: closing the case isn't done mid-conversation.")]
        [SerializeField] private RpgGame.Dialogue.CaseDialogue _dialogue;
        [Tooltip("Optional: a button that opens the panel. Since PR #33 the gate opens it; the journal has none.")]
        [SerializeField] private Button _openButton;

        [Header("Panel")]
        [SerializeField] private GameObject _panel;
        [SerializeField] private RectTransform _rows;
        [Tooltip("The panel's window: hidden while \"Are you sure?\" shows, so one window is visible at a time.")]
        [SerializeField] private GameObject _window;
        [Tooltip("Inactive template: a question's prompt, then its option buttons.")]
        [SerializeField] private GameObject _rowTemplate;
        [SerializeField] private Button _closeCaseButton;
        [SerializeField] private Button _cancelButton;

        [Header("Are you sure?")]
        [SerializeField] private GameObject _confirm;
        [SerializeField] private Text _confirmText;
        [SerializeField] private Button _yesButton;
        [SerializeField] private Button _noButton;

        [Header("Ending")]
        [SerializeField] private GameObject _ending;
        [SerializeField] private Text _endingTitle;
        [SerializeField] private Text _endingText;
        [SerializeField] private Button _restartButton;
        [Tooltip("Opens the credits from the ending (owner, PR #37); the ending hides while they show.")]
        [SerializeField] private Button _creditsButton;
        [SerializeField] private RpgGame.Playtest.CreditsUi _credits;
        [Tooltip("Quits the game from the ending (owner, PR #40). No question first: the case is over.")]
        [SerializeField] private Button _exitButton;

        private static readonly Color Picked = new(0.85f, 0.66f, 0.3f, 1f);
        private static readonly Color PickedLabel = new(0.12f, 0.08f, 0.03f, 1f);
        private static readonly Color NotPickedLabel = new(1f, 0.92f, 0.7f, 1f);
        private static readonly Color NotPicked = new(0.2f, 0.16f, 0.1f, 0.95f);

        private readonly Dictionary<string, List<Button>> _buttons = new(); // "" = culprits, else question id
        private bool _reopenJournal;
        private System.Action _onCancel; // brings back the window the panel was opened from (the gate's)

        public CaseAnswer Answer { get; private set; }
        public bool IsOpen => _panel != null && _panel.activeSelf;
        public bool IsConfirming => _confirm != null && _confirm.activeSelf;
        public bool IsEndingShown => _ending != null && _ending.activeSelf;
        /// <summary>The ending the case was closed with; null while it's open.</summary>
        public EndingEntry ClosedWith { get; private set; }
        public string EndingTitleText => _endingTitle != null ? _endingTitle.text : null;
        public string EndingBodyText => _endingText != null ? _endingText.text : null;
        public Text EndingBody => _endingText;
        public Button CloseCaseButton => _closeCaseButton;

        /// <summary>The culprit buttons' labels, then each question's, in order. For the "never changes" checks.</summary>
        public List<string> OptionLabels()
        {
            var labels = new List<string>();
            foreach (List<Button> row in _buttons.Values)
                foreach (Button b in row)
                    labels.Add(b.GetComponentInChildren<Text>(true).text);
            return labels;
        }

        private void Awake()
        {
            if (_window == null && _rows != null) _window = _rows.parent.gameObject; // scenes built before PR #34
            foreach (GameObject go in new[] { _panel, _confirm, _ending, _rowTemplate })
                if (go != null) go.SetActive(false);
            if (_case == null || _case.Definition == null)
            {
                Debug.LogError($"{nameof(CloseCaseUi)} on '{name}' has no case.", this);
                enabled = false;
                return;
            }

            Answer = new CaseAnswer(_case.Definition);
            Answer.Changed += Refresh;
            BuildRows();
            if (_openButton != null) _openButton.onClick.AddListener(Open);
            if (_closeCaseButton != null) _closeCaseButton.onClick.AddListener(AskToConfirm);
            if (_cancelButton != null) _cancelButton.onClick.AddListener(Cancel);
            if (_yesButton != null) _yesButton.onClick.AddListener(Confirm);
            if (_noButton != null) _noButton.onClick.AddListener(Decline);
            if (_restartButton != null) _restartButton.onClick.AddListener(Restart);
            if (_creditsButton != null) _creditsButton.onClick.AddListener(ShowCredits);
            if (_exitButton != null) _exitButton.onClick.AddListener(Exit);
            if (_confirmText != null) _confirmText.text = ConfirmQuestion;
            Refresh();
        }

        /// <summary>One row for the culprit and one per method question, built once from the case definition.</summary>
        private void BuildRows()
        {
            if (_rowTemplate == null || _rows == null) return;
            CaseDefinition def = _case.Definition;
            var culprits = new List<(string, string)>();
            foreach (SuspectEntry s in def.Suspects) culprits.Add((s.Id, s.Name));
            AddRow("", def.CulpritPrompt, culprits, CulpritButtonPrefix, id => Answer.SetCulprit(id));
            foreach (MethodQuestion q in def.MethodQuestions)
            {
                var options = new List<(string, string)>();
                foreach (MethodOption o in q.Options) options.Add((o.Id, o.Label));
                string qid = q.Id;
                AddRow(qid, q.Prompt, options, OptionButtonPrefix + qid + "_", id => Answer.Choose(qid, id));
            }
        }

        private void AddRow(string key, string prompt, List<(string Id, string Label)> options, string prefix, System.Action<string> pick)
        {
            GameObject row = Instantiate(_rowTemplate, _rows);
            row.name = "Row_" + (key == "" ? "culprit" : key);
            row.transform.Find("Prompt").GetComponent<Text>().text = prompt;
            Transform optionParent = row.transform.Find("Options");
            Button template = optionParent.GetComponentInChildren<Button>(true);
            var buttons = new List<Button>();
            foreach ((string id, string label) in options)
            {
                Button b = Instantiate(template, optionParent);
                b.name = prefix + id;
                b.GetComponentInChildren<Text>(true).text = label;
                b.onClick.AddListener(() => pick(id));
                b.gameObject.SetActive(true);
                buttons.Add(b);
            }
            template.gameObject.SetActive(false);
            Destroy(template.gameObject);
            row.SetActive(true);
            _buttons[key] = buttons;
        }

        /// <summary>Tints what's picked; the "Close the case" button works once everything is.</summary>
        private void Refresh()
        {
            if (Answer == null) return;
            foreach (KeyValuePair<string, List<Button>> row in _buttons)
            {
                string picked = row.Key == "" ? Answer.Culprit : Answer.Choice(row.Key);
                foreach (Button b in row.Value)
                {
                    bool on = picked != null && b == ButtonFor(row.Key, picked);
                    b.targetGraphic.color = on ? Picked : NotPicked;
                    b.GetComponentInChildren<Text>(true).color = on ? PickedLabel : NotPickedLabel; // dark on gold reads better
                }
            }
            if (_closeCaseButton != null) _closeCaseButton.interactable = Answer.IsComplete && ClosedWith == null;
        }

        /// <summary>The button for a culprit (<paramref name="questionId"/> null or "") or a question's option; null if there's none.</summary>
        public Button ButtonFor(string questionId, string optionId)
        {
            string key = questionId ?? "";
            string name = key == "" ? CulpritButtonPrefix + optionId : OptionButtonPrefix + key + "_" + optionId;
            if (_buttons.TryGetValue(key, out List<Button> row))
                foreach (Button b in row)
                    if (b.name == name) return b;
            return null;
        }

        /// <summary>Whether a button shows as picked (tinted).</summary>
        public static bool LooksPicked(Button b) => b != null && b.targetGraphic.color == Picked;

        /// <summary>Opens the panel. A conversation in progress ends; the journal steps aside and comes back on Cancel.</summary>
        public void Open() => Open(null);

        /// <summary>
        /// Opens the panel from another window (the gate's, owner PR #34: one window at a time): that window was hidden by
        /// the caller, and <paramref name="onCancel"/> brings it back on "Not yet". Closing the case drops it.
        /// </summary>
        public void Open(System.Action onCancel)
        {
            if (_panel == null || ClosedWith != null) return;
            _onCancel = onCancel;
            if (_window != null) _window.SetActive(true);
            if (_dialogue != null && _dialogue.IsRunning) _dialogue.End();
            _reopenJournal = _journal != null && _journal.IsOpen;
            if (_reopenJournal) _journal.Close();
            _panel.SetActive(true);
            if (_confirm != null) _confirm.SetActive(false);
            Refresh();
            RpgGame.Playtest.PlaytestSession.Record("Close the case", "panel opened");
        }

        public void Cancel()
        {
            if (IsOpen) RpgGame.Playtest.PlaytestSession.Record("Close the case", "not yet (panel closed)");
            if (_panel != null) _panel.SetActive(false);
            if (_confirm != null) _confirm.SetActive(false);
            if (_reopenJournal && _journal != null) _journal.Open();
            _reopenJournal = false;
            System.Action back = _onCancel;
            _onCancel = null;
            back?.Invoke();
        }

        /// <summary>"Close the case": it's final, so it asks once more.</summary>
        public void AskToConfirm()
        {
            if (!IsOpen || Answer == null || !Answer.IsComplete) return;
            if (_confirm != null) _confirm.SetActive(true);
            if (_window != null) _window.SetActive(false); // one window at a time (owner, PR #34)
        }

        public void Decline()
        {
            if (_confirm != null) _confirm.SetActive(false);
            if (_window != null) _window.SetActive(true);
        }

        /// <summary>The panel's window is on screen (not hidden behind "Are you sure?").</summary>
        public bool IsWindowShown => IsOpen && (_window == null || _window.activeSelf);

        /// <summary>"Yes": the case is closed with the answer's ending, shown full screen.</summary>
        public void Confirm()
        {
            if (!IsConfirming || Answer?.Ending is not { } ending) return;
            ClosedWith = ending;
            _onCancel = null; // the case is closed: there is no window to go back to
            _confirm.SetActive(false);
            _panel.SetActive(false);
            if (_journal != null) _journal.Close();
            if (_endingTitle != null) _endingTitle.text = CaseEndings.Title(ending, _case.Definition);
            if (_endingText != null) _endingText.text = CaseEndings.Text(ending, _case.Definition);
            if (_ending != null) _ending.SetActive(true);
            RpgGame.Playtest.PlaytestSession.Record("Final answer", DescribeAnswer());
            RpgGame.Playtest.PlaytestSession.Record("Ending", $"{ending.Id} ({ending.Outcome}): {CaseEndings.Title(ending, _case.Definition)}");
        }

        /// <summary>The answer as the panel shows it, for the playtest log: "Culprit: Hollen; How did it fire?: …".</summary>
        private string DescribeAnswer()
        {
            CaseDefinition def = _case.Definition;
            var parts = new List<string>();
            string culprit = def.Suspects.Find(s => s.Id == Answer.Culprit)?.Name ?? Answer.Culprit;
            parts.Add($"{def.CulpritPrompt} {culprit}");
            foreach (MethodQuestion q in def.MethodQuestions)
            {
                string id = Answer.Choice(q.Id);
                parts.Add($"{q.Prompt} {q.Options.Find(o => o.Id == id)?.Label ?? id}");
            }
            return string.Join("; ", parts);
        }

        public Button EndingCreditsButton => _creditsButton;
        public Button EndingExitButton => _exitButton;
        public RpgGame.Playtest.CreditsUi Credits => _credits;

        /// <summary>The credits, over the ending, which hides until they close (one window at a time).</summary>
        public void ShowCredits()
        {
            if (_credits == null || !IsEndingShown) return;
            _ending.SetActive(false);
            _credits.Open(() => _ending.SetActive(true));
        }

        /// <summary>Starts the case again: the scene reloads with a fresh case state.</summary>
        public void Restart()
        {
            RpgGame.Playtest.PlaytestSession.Record("Started again");
            SceneManager.LoadScene(SceneManager.GetActiveScene().name, LoadSceneMode.Single);
        }

        /// <summary>
        /// Exit on the ending (owner, PR #40): quits the game straight away, the same way as the Quit Game button's Quit
        /// (records "Game closed", then <see cref="Interaction.QuitGameUi.QuitAction"/>: Application.Quit in a build).
        /// </summary>
        public void Exit()
        {
            if (!IsEndingShown) return;
            RpgGame.Playtest.PlaytestSession.RecordGameClosed();
            Interaction.QuitGameUi.QuitAction?.Invoke();
        }
    }
}
