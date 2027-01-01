using System;
using System.Collections.Generic;
using RpgGame.Dialogue;
using RpgGame.Investigation;
using RpgGame.Localization;

namespace RpgGame.Interaction
{
    /// <summary>
    /// The object window's state and rules (#49), as <see cref="CaseState"/> holds the case's: which object is the current
    /// one (and so the current Present target), what was shown about each object (<see cref="ObjectLog"/>), and what the
    /// objects offer (<see cref="Objects"/>). Opening an object looks at it, every time (decision: opening-looks, PR #34);
    /// a skill look marks the plain look done too; presenting to objects is taught once; "Step away" is always the last
    /// option (decision: step-away-last, PR #33). Plain C# so the rules are EditMode-testable; <see cref="PlayerInteractor"/>
    /// owns the scene's instance and shows what the events say (rule C1).
    /// </summary>
    public sealed class ObjectSession
    {
        private readonly InteractionSettings _settings;
        private readonly CaseState _state; // null: looking shows the object's text and grants no clues
        private readonly PlayerSkills _skills;
        private readonly List<ObjectAction> _menuActions = new(); // the window's actions, in order (no "Look": opening looks)

        public ObjectSession(InteractionSettings settings, CaseState state, PlayerSkills skills)
        {
            _settings = settings;
            _state = state;
            _skills = skills;
        }

        /// <summary>The objects' action menus for this case: unlocked and done actions, what was presented (#30).</summary>
        public ObjectActions Objects { get; } = new();

        /// <summary>
        /// What was shown about each object and what the player did with it, as the dialogue keeps what was said (owner,
        /// PR #33): the object window's history. Keyed by the object's key (its scene name).
        /// </summary>
        public ConversationLog ObjectLog { get; } = new();

        /// <summary>The settings the window's texts come from ("Nothing comes of it."), for tests to compare to (rule T4).</summary>
        public InteractionSettings Settings => _settings;

        /// <summary>The window must show (an object was opened, or the player acts on one whose window Esc closed).</summary>
        public event Action WindowNeeded;

        /// <summary>A line joined the current object's history (newest at the bottom).</summary>
        public event Action HistoryChanged;

        /// <summary>What the window offers changed (an action unlocked or done, a skill toggled).</summary>
        public event Action ActionsChanged;

        /// <summary>An action (its <see cref="ObjectAction.Id"/>, "look" for looking) was done on the current object.</summary>
        public event Action<string> ActionDone;

        /// <summary>
        /// An action is about to be done on the current object: its name and the action's label (<see cref="ObjectActions.LookLabel"/>
        /// for looking). Raised before the action's result, so what it grants comes after it.
        /// </summary>
        public event Action<string, string> ActionStarted;

        /// <summary>
        /// A journal topic was presented to the current object: the topic's title, the object's name, what came of it and the
        /// action it unlocked (null when nothing came of it).
        /// </summary>
        public event Action<string, string, ObjectPresentOutcome, ObjectAction> TopicPresented;

        /// <summary>The current object's key (its scene name); null when there is none.</summary>
        public string CurrentKey { get; private set; }

        /// <summary>The current object's name, as the window's title; null when there is none.</summary>
        public string CurrentName { get; private set; }

        public InteractableDefinition CurrentDefinition { get; private set; }

        public bool HasCurrent => CurrentKey != null;

        /// <summary>The window lists the object's actions; Step away is always there.</summary>
        public bool IsMenuShown { get; private set; }

        /// <summary>What was shown about the current object so far; empty when there is none.</summary>
        public IReadOnlyList<ConversationEntry> History =>
            HasCurrent ? ObjectLog.History(CurrentKey) : Array.Empty<ConversationEntry>();

        /// <summary>
        /// What the current object offers, as labelled; empty when there is no current object or it offers nothing but its
        /// look. No "Look" option (owner, PR #34): opening the window already looks, so it would always be done.
        /// </summary>
        public List<string> MenuLabels => _menuActions.ConvertAll(ObjectActions.Label);

        /// <summary>The <see cref="ObjectAction.Id"/>s of <see cref="MenuLabels"/>, in the same order (rule T4: tests choose by id).</summary>
        public List<string> MenuIds => _menuActions.ConvertAll(a => a.Id);

        /// <summary>
        /// The window's options: the object's actions when the menu shows, then "Step away", always last (the slot of the
        /// dialogue's closing option, owner PR #33).
        /// </summary>
        public List<string> WindowLabels()
        {
            List<string> labels = IsMenuShown ? MenuLabels : new List<string>();
            labels.Add(OptionStyle.CloseLabel);
            return labels;
        }

        /// <summary>Per option: done already on this object (per object, per action), so shown dimmed like an asked question.</summary>
        public List<bool> WindowAsked()
        {
            var asked = new List<bool>();
            if (IsMenuShown)
                foreach (ObjectAction a in _menuActions) asked.Add(Objects.IsDone(CurrentDefinition, a.Id));

            asked.Add(false); // Step away
            return asked;
        }

        /// <summary>
        /// Arrived at an object: it becomes the current one, and it is looked at straight away, every time the window opens
        /// (owner, PR #34: there is no "Look" option). The window shows the object's current look (with any skill finding,
        /// and its changed text after an action such as lifting the rug), then lists what else it offers and "Step away".
        /// The first time something is in the journal, the window also teaches presenting to objects, once per case.
        /// </summary>
        public void Open(string key, string displayName, InteractableDefinition def)
        {
            CurrentKey = key;
            CurrentName = displayName;
            CurrentDefinition = def;
            bool journalHasSomething = _state != null && _state.FoundTopics().Count > 0;
            string hint = Objects.TryShowPresentHint(journalHasSomething) ? _settings.PresentHint : null;
            Refresh();
            ObjectLog.BeginConversation(key); // a break after what was shown on an earlier visit
            if (hint != null) ObjectLog.AddLine(key, string.Empty, hint, InteractionUi.HintId); // the investigator's thought
            IsMenuShown = true;
            WindowNeeded?.Invoke();
            ActionStarted?.Invoke(displayName, ObjectActions.LookLabel);
            Look();
        }

        /// <summary>No current object any more (Step away, walked away, clicked something else).</summary>
        public void Close()
        {
            CurrentKey = null;
            CurrentName = null;
            CurrentDefinition = null;
            IsMenuShown = false;
            _menuActions.Clear();
        }

        /// <summary>
        /// Reads what the current object offers now. A window that showed no buttons (Look was all there was) gets them as
        /// soon as there is more than Look.
        /// </summary>
        public void Refresh()
        {
            _menuActions.Clear();
            if (!HasCurrent) return;
            _menuActions.AddRange(Objects.Available(CurrentDefinition, _skills));
            IsMenuShown |= _menuActions.Count > 0;
        }

        /// <summary>Looks at the current object again, as reopening its window does (there is no "Look" option). False if there is none.</summary>
        public bool LookAgain()
        {
            if (!HasCurrent) return false;
            WindowNeeded?.Invoke();
            ActionStarted?.Invoke(CurrentName, ObjectActions.LookLabel);
            Look();
            return true;
        }

        /// <summary>Does the current object's action at <paramref name="index"/> (the first listed is 0). False if there's no such action.</summary>
        public bool Choose(int index)
        {
            if (!HasCurrent) return false;
            Refresh();
            if (index < 0 || index >= _menuActions.Count) return false;
            WindowNeeded?.Invoke();
            string label = ObjectActions.Label(_menuActions[index]);
            ObjectLog.AddChoice(CurrentKey, label); // "You: Look at the ledger", as in a conversation
            ActionStarted?.Invoke(CurrentName, label);
            Do(_menuActions[index]);
            return true;
        }

        private void Look()
        {
            InteractableDefinition def = CurrentDefinition;
            string text = Objects.LookText(def); // follows the object's state (#30: the rug, once lifted)
            Describe(_state != null && def != null ? _state.Inspect(text, def.Clues, _skills) : text);
            Objects.MarkDone(def, ObjectActions.LookId); // things on a surface are offered from now on
            ActionDone?.Invoke(ObjectActions.LookId);
            RefreshActions();
        }

        private void Do(ObjectAction action)
        {
            InteractableDefinition def = CurrentDefinition;
            (string text, string[] clues) = ObjectActions.Result(def, action); // a skill look: plain look + finding
            string body = _state != null ? _state.Inspect(text, clues, _skills) : text;
            Objects.MarkDone(def, action.Id);
            if (ObjectActions.IsSkillLook(action)) Objects.MarkDone(def, action.LooksAt); // the plain look was done too
            Describe(body);
            ActionDone?.Invoke(action.Id);
            RefreshActions();
        }

        /// <summary>A description joins the object's history, newest at the bottom (the window scrolls to it).</summary>
        private void Describe(string text)
        {
            ObjectLog.AddLine(CurrentKey, string.Empty, text);
            HistoryChanged?.Invoke();
        }

        /// <summary>The buttons follow what's available now (an action unlocked or done, a skill toggled).</summary>
        private void RefreshActions()
        {
            Refresh();
            ActionsChanged?.Invoke();
        }

        // ---------- Presenting to objects (#30) ----------

        /// <summary>There is a current object and the case is there to say what the journal holds.</summary>
        public bool CanPresent => HasCurrent && _state != null && _state.Definition != null;

        public bool IsPresented(string topicId) => HasCurrent && Objects.IsPresented(CurrentDefinition, topicId);

        /// <summary>
        /// Presents a journal topic to the current object: an authored pair unlocks its hidden action (its line shows and
        /// the menu gains a button), anything else shows "Nothing comes of it.", at no cost. False (and nothing happens)
        /// if there is no current object or the topic isn't in the journal.
        /// </summary>
        public bool Present(string topicId)
        {
            if (!CanPresent) return false;
            CaseDefinition caseDef = _state.Definition;
            JournalTopic topic = caseDef.FindTopic(topicId);
            if (!_state.HasTopic(topic)) return false;
            WindowNeeded?.Invoke();
            string title = ClueText.Title(topic, caseDef);
            ObjectLog.AddChoice(CurrentKey, DialogueUi.Presented(title), "present:" + topicId);
            ObjectPresentOutcome outcome = Objects.Present(CurrentDefinition, topicId, out ObjectAction action);
            bool nothing = outcome == ObjectPresentOutcome.Nothing || action == null;
            TopicPresented?.Invoke(title, CurrentName, outcome, nothing ? null : action);
            Describe(nothing ? GameText.Of(_settings, nameof(InteractionSettings.NothingComesOfIt), _settings.NothingComesOfIt) : ClueFacts.Resolve(action.UnlockText, caseDef, action.Clues));
            RefreshActions();
            return true;
        }
    }
}
