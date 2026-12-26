using System;
using RpgGame.Investigation;
using UnityEngine;
using Yarn.Unity;

namespace RpgGame.Dialogue
{
    /// <summary>
    /// The scene's conversations: wires the case into Yarn (<see cref="DialogueBridge"/>) and starts a person's node when
    /// the player talks to them. One conversation at a time. Thin: the rules are in the bridge and the Yarn scripts.
    /// </summary>
    public sealed class CaseDialogue : MonoBehaviour
    {
        [SerializeField] private DialogueRunner _runner;
        [SerializeField] private CaseRunner _case;

        private bool _running;
        private Action _onEnded;

        public DialogueRunner Runner => _runner;

        /// <summary>A conversation started from this node (the person's).</summary>
        public event Action<string> TalkStarted;

        /// <summary>The conversation from this node ended, however it ended; raised before the caller's <c>onEnded</c>.</summary>
        public event Action<string> TalkEnded;
        public DialogueBridge Bridge { get; private set; }

        /// <summary>Everything said with each person, and the questions asked, for as long as the case runs.</summary>
        public ConversationLog Log { get; } = new();

        /// <summary>A conversation is on: from <see cref="Begin"/> until its last line or <see cref="End"/>.</summary>
        public bool IsRunning => _running;

        /// <summary>
        /// The node the current conversation started from; null when none is running. It names the person: each
        /// person's dialogue starts at their own node, and their history and asked questions are kept under it.
        /// </summary>
        public string CurrentNode { get; private set; }

        /// <summary>
        /// The current conversation's title (#39): the person's name, exactly as their hover label shows it
        /// (<see cref="PersonName"/>); null when none is running.
        /// </summary>
        public string CurrentTitle { get; private set; }

        /// <summary>
        /// The name the person whose dialogue starts at <paramref name="node"/> goes by: the hover label of the scene's
        /// <see cref="Interaction.Interactable"/> with that dialogue node, so the window's title and the label can't differ.
        /// The node itself when no one in the scene has it.
        /// </summary>
        public static string PersonName(string node)
        {
            foreach (var it in FindObjectsByType<Interaction.Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (it.Definition != null && it.Definition.DialogueNode == node)
                    return it.DisplayName;
            return node;
        }

        private void Awake()
        {
            if (_runner == null || _case == null || _case.State == null)
            {
                Debug.LogError($"{nameof(CaseDialogue)} on '{name}' needs a DialogueRunner and a CaseRunner.", this);
                enabled = false;
                return;
            }

            Bridge = new DialogueBridge(_case.State, _case.Skills);
            Bridge.Register(_runner);
            _case.State.OnClueFound += MarkClue;
            _case.State.OnClueUpdated += MarkClue;
        }

        /// <summary>Yarn's registry is static: free the names for the next scene (a restart reloads this one).</summary>
        private void OnDestroy()
        {
            if (Bridge == null) return;
            DialogueBridge.Unregister();
            _case.State.OnClueFound -= MarkClue;
            _case.State.OnClueUpdated -= MarkClue;
        }

        /// <summary>A clue recorded while talking (by <c>add_clue</c>) is marked on the line just said, under its journal topic.</summary>
        private void MarkClue(ClueDefinition clue)
        {
            if (_running && CurrentNode != null && clue != null)
                Log.MarkClue(CurrentNode, clue.Id, _case.Definition != null ? _case.Definition.TopicOf(clue)?.Id : null);
        }

        public bool HasNode(string node) =>
            enabled && !string.IsNullOrEmpty(node) && _runner.YarnProject != null && _runner.YarnProject.Program != null &&
            System.Array.IndexOf(_runner.YarnProject.NodeNames, node) >= 0;

        /// <summary>
        /// Starts <paramref name="node"/>. <paramref name="onEnded"/> runs once it ends, however it ends.
        /// False (and nothing happens) if a conversation is already on or the node doesn't exist.
        /// </summary>
        public bool Begin(string node, Action onEnded = null)
        {
            if (_running) return false;
            if (!HasNode(node))
            {
                Debug.LogError($"No dialogue node '{node}' in the Yarn project.", this);
                return false;
            }

            _running = true;
            CurrentNode = node;
            CurrentTitle = PersonName(node);
            TalkStarted?.Invoke(node);
            _onEnded = onEnded;
            Run(node).Forget();
            return true;
        }

        /// <summary>Ends the current conversation now (Esc, or the player is sent elsewhere).</summary>
        public void End()
        {
            if (_running && _runner != null) _runner.Stop().Forget();
        }

        private async YarnTask Run(string node)
        {
            try
            {
                await _runner.RunDialogue(node);
            }
            catch (OperationCanceledException)
            {
                // Stopped (or the scene unloaded): ending is all that's left to do.
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
            finally
            {
                _running = false;
                CurrentNode = null;
                CurrentTitle = null;
                TalkEnded?.Invoke(node);
                Action ended = _onEnded;
                _onEnded = null;
                ended?.Invoke();
            }
        }
    }
}
