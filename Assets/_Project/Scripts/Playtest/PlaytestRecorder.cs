using System.Collections.Generic;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEngine;

namespace RpgGame.Playtest
{
    /// <summary>
    /// Writes the game's events into the playtest log (#48, rules C2 and S1): the game announces what happens through C#
    /// events and never calls the log itself; this listens and words each line. It lives in the scene, so "Start again"
    /// (a scene reload) brings a fresh one listening to the fresh case, and the old one stops with its scene: no line
    /// twice. With the log off (or not chosen yet) <see cref="PlaytestSession.Record"/> writes nothing.
    /// <para>
    /// Every kind of line here must be in what <see cref="PlaytestConsent"/> tells the tester.
    /// </para>
    /// </summary>
    public sealed class PlaytestRecorder : MonoBehaviour
    {
        [SerializeField] private CaseRunner _case;
        [SerializeField] private CaseDialogue _dialogue;
        [SerializeField] private DialogueUi _dialogueUi;
        [SerializeField] private PlayerInteractor _interactor;
        [SerializeField] private JournalUi _journal;
        [SerializeField] private CloseCaseUi _closeCase;
        [SerializeField] private QuitGameUi _quit;

        private CaseState _state;
        private ObjectSession _objects;

        // Start, not Awake: the case state and the object session are made in their owners' Awake.
        private void Start()
        {
            if (_case == null || _dialogue == null || _dialogueUi == null || _interactor == null || _journal == null ||
                _closeCase == null || _quit == null)
                Debug.LogError($"{nameof(PlaytestRecorder)} on '{name}' is missing a reference, so the playtest log would miss " +
                               "lines. The open scene is older than the code: reopen Assets/_Project/Scenes/FirstCase.unity from " +
                               "disk (don't save the open one), or run RpgGame > Rebuild FirstCase Scene.", this);

            _state = _case != null ? _case.State : null;
            if (_state != null)
            {
                _state.OnClueFound += Noted;
                _state.OnClueUpdated += NoteUpdated;
            }

            _objects = _interactor != null ? _interactor.Session : null;
            if (_objects != null)
            {
                _objects.ActionStarted += ObjectAction;
                _objects.TopicPresented += PresentedToObject;
            }

            if (_dialogue != null)
            {
                _dialogue.TalkStarted += TalkStarted;
                _dialogue.TalkEnded += TalkEnded;
            }

            if (_dialogueUi != null)
            {
                _dialogueUi.Asked += Asked;
                _dialogueUi.TopicPresented += PresentedToPerson;
            }

            if (_journal != null) _journal.EverythingFoundAnnounced += NothingLeftToFind;

            if (_closeCase != null)
            {
                _closeCase.Opened += CloseCaseOpened;
                _closeCase.Cancelled += CloseCaseCancelled;
                _closeCase.CaseClosed += CaseClosed;
                _closeCase.Restarting += StartedAgain;
                _closeCase.Exiting += PlaytestSession.RecordGameClosed;
            }

            if (_quit != null) _quit.Quitting += PlaytestSession.RecordGameClosed;
        }

        // A source destroyed before this one (the scene unloading) can't raise anything, so it is skipped.
        private void OnDestroy()
        {
            if (_state != null)
            {
                _state.OnClueFound -= Noted;
                _state.OnClueUpdated -= NoteUpdated;
            }

            if (_objects != null)
            {
                _objects.ActionStarted -= ObjectAction;
                _objects.TopicPresented -= PresentedToObject;
            }

            if (_dialogue != null)
            {
                _dialogue.TalkStarted -= TalkStarted;
                _dialogue.TalkEnded -= TalkEnded;
            }

            if (_dialogueUi != null)
            {
                _dialogueUi.Asked -= Asked;
                _dialogueUi.TopicPresented -= PresentedToPerson;
            }

            if (_journal != null) _journal.EverythingFoundAnnounced -= NothingLeftToFind;

            if (_closeCase != null)
            {
                _closeCase.Opened -= CloseCaseOpened;
                _closeCase.Cancelled -= CloseCaseCancelled;
                _closeCase.CaseClosed -= CaseClosed;
                _closeCase.Restarting -= StartedAgain;
                _closeCase.Exiting -= PlaytestSession.RecordGameClosed;
            }

            if (_quit != null) _quit.Quitting -= PlaytestSession.RecordGameClosed;
        }

        // ---------- the journal ----------

        private void Noted(ClueDefinition clue) => RecordNote("Noted", clue);

        private void NoteUpdated(ClueDefinition clue) => RecordNote("Note updated", clue);

        /// <summary>Which journal topic gained which line ("Noted: The rug (rug_askew)").</summary>
        private void RecordNote(string kind, ClueDefinition clue)
        {
            CaseDefinition def = _case.Definition;
            JournalTopic topic = def != null ? def.TopicOf(clue) : null;
            string title = topic != null ? ClueText.Title(topic, def) : "no topic";
            PlaytestSession.Record(kind, $"{title} ({clue.Id})");
        }

        private static void NothingLeftToFind(string message) => PlaytestSession.Record("Journal", "Nothing left to find: " + message);

        // ---------- objects ----------

        private static void ObjectAction(string objectName, string label) => PlaytestSession.Record("Object", $"{objectName}: {label}");

        private static void PresentedToObject(string topicTitle, string objectName, ObjectPresentOutcome outcome, ObjectAction action)
        {
            bool nothing = outcome == ObjectPresentOutcome.Nothing || action == null;
            string result = nothing ? "nothing came of it"
                : (outcome == ObjectPresentOutcome.Unlocked ? "unlocked " : "already unlocked ") + ObjectActions.Label(action);
            PlaytestSession.Record("Presented", $"{topicTitle} to {objectName}: {result}");
        }

        // ---------- conversations ----------

        private static void TalkStarted(string node) => PlaytestSession.Record("Talk started", node);

        private static void TalkEnded(string node) => PlaytestSession.Record("Talk ended", node);

        private static void Asked(string person, string option) => PlaytestSession.Record("Asked", $"{person}: {option}");

        private static void PresentedToPerson(string person, string topicTitle) => PlaytestSession.Record("Presented", $"{topicTitle} to {person}");

        // ---------- closing the case ----------

        private static void CloseCaseOpened() => PlaytestSession.Record("Close the case", "panel opened");

        private static void CloseCaseCancelled() => PlaytestSession.Record("Close the case", "not yet (panel closed)");

        private void CaseClosed(CaseAnswer answer, EndingEntry ending)
        {
            CaseDefinition def = _case.Definition;
            PlaytestSession.Record("Final answer", DescribeAnswer(answer, def));
            PlaytestSession.Record("Ending", $"{ending.Id} ({ending.Outcome}): {CaseEndings.Title(ending, def)}");
        }

        /// <summary>The answer as the panel shows it: "Culprit: Hollen; How did it fire?: …".</summary>
        private static string DescribeAnswer(CaseAnswer answer, CaseDefinition def)
        {
            var parts = new List<string>();
            string culprit = def.Suspects.Find(s => s.Id == answer.Culprit)?.Name ?? answer.Culprit;
            parts.Add($"{def.CulpritPrompt} {culprit}");
            foreach (MethodQuestion q in def.MethodQuestions)
            {
                string id = answer.Choice(q.Id);
                parts.Add($"{q.Prompt} {q.Options.Find(o => o.Id == id)?.Label ?? id}");
            }
            return string.Join("; ", parts);
        }

        private static void StartedAgain() => PlaytestSession.Record("Started again");
    }
}
