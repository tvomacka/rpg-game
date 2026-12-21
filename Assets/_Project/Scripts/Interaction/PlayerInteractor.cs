using RpgGame.Investigation;
using System.Collections.Generic;
using RpgGame.Movement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace RpgGame.Interaction
{
    /// <summary>
    /// Click an interactable → walk to its interaction point → talk to a person, or use an object (#30):
    /// Left and right click do the same (owner, PR #34): the object is looked at straight away, every time its window
    /// opens, and the window lists what else it offers (things on a surface, an unlocked action such as "Lift the rug", a
    /// skill look) and "Step away". There is no "Look" option: it would always be done already.
    /// The object used becomes the <b>current Present target</b> (<see cref="IPresentTarget"/>), as the person talked to
    /// is: a journal topic presented now goes to it. An authored pair unlocks a hidden action, anything else shows
    /// "Nothing comes of it.". It stays current until the player walks away or clicks something else; Esc only closes
    /// the popup (presenting brings it back). The rules live in <see cref="PendingInteraction{T}"/>,
    /// <see cref="InteractionPointResolver"/>, <see cref="InteractionMath"/> and <see cref="ObjectActions"/>.
    /// </summary>
    [RequireComponent(typeof(PlayerMover))]
    public sealed class PlayerInteractor : MonoBehaviour, IPresentTarget
    {
        public const string CancelActionPath = "Gameplay/Cancel";

        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private PlayerMover _mover;
        [SerializeField] private InteractionSettings _settings;
        [SerializeField] private InteractionUi _ui;
        [SerializeField] private ClickMarker _marker;
        [Tooltip("Optional. Without it, inspecting shows the object's text and grants no clues.")]
        [SerializeField] private CaseRunner _case;
        [Tooltip("Optional. Without it, talking shows the placeholder line.")]
        [SerializeField] private RpgGame.Dialogue.CaseDialogue _dialogue;

        private PendingInteraction<Interactable> _pending;
        private InteractionPointResolver _resolver;
        private InputAction _cancel;
        private int _requestFrame;
        private Quaternion? _faceRotation;
        private Vector3 _popupOrigin;
        private NpcFacing _talkPartner; // faces the player while the talk popup is open
        private Interactable _current; // the object last used: the current Present target; null when none
        private bool _pendingOpensMenu; // the pending interaction was a right click: show the full menu
        private readonly List<ObjectAction> _menuActions = new(); // the window's actions, in order (no "Look": opening looks)

        public bool HasPending => _pending != null && _pending.HasPending;
        /// <summary>A conversation is on. World clicks are ignored until it ends (Esc ends it).</summary>
        public bool IsTalking => _dialogue != null && _dialogue.IsRunning;
        public Interactable PendingTarget => _pending?.Target;
        public Vector3 PendingDestination => _pending?.Destination ?? default;
        public bool IsTurning => _faceRotation.HasValue;
        public bool IsPopupOpen => _ui != null && _ui.IsPopupOpen;

        /// <summary>The objects' action menus for this case: unlocked and done actions, what was presented (#30).</summary>
        public ObjectActions Objects { get; } = new();

        /// <summary>
        /// What was shown about each object and what the player did with it, as the dialogue keeps what was said (owner,
        /// PR #33): the object window's history. Keyed by the object's scene name.
        /// </summary>
        public RpgGame.Dialogue.ConversationLog ObjectLog { get; } = new();

        private static string Key(Interactable target) => target.name;

        /// <summary>
        /// The object last used, and so the current Present target; null when none (walked away, clicked something else).
        /// </summary>
        public Interactable CurrentObject => _current;

        /// <summary>The current object (see <see cref="CurrentObject"/>).</summary>
        public Interactable MenuTarget => _current;

        /// <summary>The object window is open, listing the object's actions (if any) and "Step away".</summary>
        public bool IsMenuShown => IsPopupOpen && _menuShown;

        private bool _menuShown; // the window lists the object's actions; Step away is always there

        /// <summary>
        /// What the current object offers, as labelled; empty when there is no current object or it offers nothing but its
        /// look. No "Look" option (owner, PR #34): opening the window already looks, so it would always be done.
        /// </summary>
        public List<string> MenuLabels
        {
            get
            {
                var labels = new List<string>();
                if (_current == null) return labels;
                foreach (ObjectAction a in _menuActions) labels.Add(ObjectActions.Label(a));
                return labels;
            }
        }

        /// <summary>The settings the window's texts come from ("Nothing comes of it."), for tests to compare to (rule T4).</summary>
        public InteractionSettings Settings => _settings;

        /// <summary>The <see cref="ObjectAction.Id"/>s of <see cref="MenuLabels"/>, in the same order (rule T4: tests choose by id).</summary>
        public List<string> MenuIds
        {
            get
            {
                var ids = new List<string>();
                if (_current == null) return ids;
                foreach (ObjectAction a in _menuActions) ids.Add(a.Id);
                return ids;
            }
        }

        private void Awake()
        {
            if (_mover == null) _mover = GetComponent<PlayerMover>();
            if (_settings == null)
            {
                Debug.LogError($"{nameof(PlayerInteractor)} on '{name}' has no {nameof(InteractionSettings)}.", this);
                enabled = false;
                return;
            }

            _pending = new PendingInteraction<Interactable>(_settings.ArrivalTolerance);
            _resolver = new InteractionPointResolver(new UnityNavMeshSampler(), _settings.InteractionPointSnap, _settings.FallbackRange);
        }

        private void OnEnable()
        {
            if (_actions == null) return; // Esc just won't close the popup
            _cancel = _actions.FindAction(CancelActionPath, throwIfNotFound: true);
            _cancel.Enable();
        }

        private void OnDisable() => _cancel?.Disable();

        /// <summary>
        /// Start walking to <paramref name="target"/>; replaces any pending interaction. Left and right click do the same
        /// since PR #34 (owner): the object is looked at and its window lists what else it offers. <paramref name="openMenu"/>
        /// is kept for the right click's input path.
        /// </summary>
        public bool Interact(Interactable target, bool openMenu = false)
        {
            if (!enabled || target == null) return false;
            CancelAndDismiss();
            _pendingOpensMenu = openMenu;

            if (!TryChooseDestination(target, out Vector3 destination))
            {
                Debug.LogWarning($"'{target.name}' has no interaction point on the NavMesh.", target);
                return false;
            }

            if (!_mover.MoveTo(destination)) return false;
            _pending.Request(target, destination);
            _requestFrame = Time.frameCount;
            if (_marker != null) _marker.Show(destination);
            return true;
        }

        /// <summary>
        /// Every explicit interaction point that is on the NavMesh, then the one with the shortest walk from here.
        /// No points at all: the resolver's fallback near the object.
        /// </summary>
        private bool TryChooseDestination(Interactable target, out Vector3 destination)
        {
            var candidates = new List<Vector3>();
            IReadOnlyList<Transform> points = target.InteractionPoints;
            if (points.Count == 0)
            {
                if (_resolver.TryResolve(null, target.transform.position, out Vector3 fallback)) candidates.Add(fallback);
            }
            else
            {
                foreach (Transform p in points)
                    if (_resolver.TryResolve(p.position, target.transform.position, out Vector3 d)) candidates.Add(d);
            }

            return InteractionPointChooser.TryChoose(candidates, WalkLength, out destination);
        }

        private NavMeshPath _path; // created on first use: not in a MonoBehaviour field initializer

        private float? WalkLength(Vector3 destination)
        {
            _path ??= new NavMeshPath();
            if (!NavMesh.CalculatePath(_mover.Agent.nextPosition, destination, NavMesh.AllAreas, _path)) return null;
            if (_path.status != NavMeshPathStatus.PathComplete) return null;
            float length = 0f;
            Vector3[] corners = _path.corners;
            for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }

        /// <summary>The player clicked something else: the walk, the popup and the current object all go.</summary>
        public void CancelAndDismiss()
        {
            if (_pending == null) return;
            _pending.Cancel();
            _faceRotation = null;
            ClearCurrent();
            if (IsTalking) _dialogue.End();
        }

        /// <summary>No current object any more (walked away, clicked something else): its popup closes too.</summary>
        private void ClearCurrent()
        {
            _current = null;
            _menuShown = false;
            _menuActions.Clear();
            ClosePopup();
        }

        /// <summary>The only way the popup closes, so a talk partner always turns back.</summary>
        private void ClosePopup()
        {
            if (_ui != null) _ui.HidePopup();
            if (_talkPartner != null) _talkPartner.ReturnToRest();
            _talkPartner = null;
        }

        private void Update()
        {
            if (_cancel != null && _cancel.WasPressedThisFrame())
            {
                ClosePopup();
                if (IsTalking) _dialogue.End();
            }

            // Skip the request frame: the agent's path (and so HasArrived) isn't valid until the next one.
            if (_pending.HasPending && Time.frameCount > _requestFrame)
            {
                float distance = InteractionMath.FlatDistance(transform.position, _pending.Destination);
                PendingOutcome outcome = _pending.Tick(_mover.HasArrived, distance, out Interactable done);
                if (outcome == PendingOutcome.Arrived) Run(done);
                else if (outcome == PendingOutcome.Failed && done != null)
                    Debug.Log($"Couldn't reach '{done.name}' (stopped {distance:F1} m short).", done);
            }

            if ((IsPopupOpen || _current != null) &&
                InteractionMath.HasWalkedAway(_popupOrigin, transform.position, _settings.PopupWalkAwayDistance))
                ClearCurrent();

            TurnTowardsTarget();
        }

        private void Run(Interactable target)
        {
            if (target == null) return; // destroyed while we walked
            _mover.Stop();
            ClearCurrent();

            string body;
            if (target.Action == InteractionKind.Talk)
            {
                if (InteractionMath.TryFlatLookRotation(transform.position, target.transform.position, out Quaternion face))
                    _faceRotation = face;
                var partner = target.GetComponent<NpcFacing>();
                if (partner != null) partner.FaceTowards(transform.position);

                // Their Yarn node if they have one; otherwise the placeholder line in the popup.
                string node = target.Definition != null ? target.Definition.DialogueNode : null;
                if (_dialogue != null && !string.IsNullOrEmpty(node) && _dialogue.Begin(node, () => EndConversation(partner)))
                    return;

                _talkPartner = partner;
                body = InteractionMath.TalkPlaceholder(_settings.TalkPlaceholderFormat, target.DisplayName);
            }
            else
            {
                UseObject(target, _pendingOpensMenu);
                return;
            }

            _popupOrigin = transform.position;
            if (_ui != null) _ui.ShowPopup(target.DisplayName, body);
        }

        // ---------- The action menu (#30) ----------

        /// <summary>
        /// Arrived at an object: it becomes the current Present target, and it is looked at straight away, every time the
        /// window opens (owner, PR #34: there is no "Look" option; left and right click are the same). The window shows the
        /// object's current look (with any skill finding, and its changed text after an action such as lifting the rug),
        /// then lists what else it offers and "Step away".
        /// </summary>
        private void UseObject(Interactable target, bool openMenu)
        {
            _current = target;
            _popupOrigin = transform.position;
            bool journalHasSomething = _case != null && _case.State != null && _case.State.FoundTopics().Count > 0;
            string hint = Objects.TryShowPresentHint(journalHasSomething) ? _settings.PresentHint : null;
            RefreshMenuActions();
            ObjectLog.BeginConversation(Key(target)); // a break after what was shown on an earlier visit
            if (hint != null) ObjectLog.AddLine(Key(target), string.Empty, hint, InteractionUi.HintId); // the investigator's thought
            _menuShown = true;
            if (_ui != null) _ui.ShowMenu(target.DisplayName, ObjectLog.History(Key(target)), WindowLabels(), WindowAsked(), ChooseFromWindow);
            RpgGame.Playtest.PlaytestSession.Record("Object", $"{target.DisplayName}: {ObjectActions.LookLabel}");
            Look(target);
        }

        /// <summary>The current object's popup, if Esc closed it: presenting or acting brings it back.</summary>
        private void EnsurePopup()
        {
            if (_current == null || IsPopupOpen || _ui == null) return;
            RefreshMenuActions();
            _menuShown |= _menuActions.Count > 0;
            _ui.ShowMenu(_current.DisplayName, ObjectLog.History(Key(_current)), WindowLabels(), WindowAsked(), ChooseFromWindow);
        }

        private void RefreshMenuActions()
        {
            _menuActions.Clear();
            if (_current == null) return;
            _menuActions.AddRange(Objects.Available(_current.Definition, _case != null ? _case.Skills : null));
        }

        /// <summary>
        /// The buttons follow what's available now (an action unlocked or done, a skill toggled). A popup that showed no
        /// buttons (Look was all there was) gets them as soon as there is more than Look.
        /// </summary>
        private void RefreshMenuButtons()
        {
            RefreshMenuActions();
            _menuShown |= _menuActions.Count > 0;
            if (_ui != null) _ui.SetActions(WindowLabels(), WindowAsked(), ChooseFromWindow);
        }

        /// <summary>
        /// The window's options: the object's actions when the menu shows, then "Step away", always last (the slot of the
        /// dialogue's closing option, owner PR #33).
        /// </summary>
        private List<string> WindowLabels()
        {
            List<string> labels = _menuShown ? MenuLabels : new List<string>();
            labels.Add(RpgGame.Dialogue.OptionStyle.CloseLabel);
            return labels;
        }

        /// <summary>Per option: done already on this object (per object, per action), so shown dimmed like an asked question.</summary>
        private List<bool> WindowAsked()
        {
            var asked = new List<bool>();
            InteractableDefinition def = _current != null ? _current.Definition : null;
            if (_menuShown)
                foreach (ObjectAction a in _menuActions) asked.Add(Objects.IsDone(def, a.Id));

            asked.Add(false); // Step away
            return asked;
        }

        private void ChooseFromWindow(int index)
        {
            if (index == WindowLabels().Count - 1) StepAway();
            else ChooseAction(index);
        }

        /// <summary>
        /// Hides the object window while another window opened from it is up (the gate's Close the case panel, owner PR #34:
        /// one window at a time). The object stays the current one; <see cref="ShowWindow"/> brings the window back.
        /// </summary>
        public void HideWindow() => ClosePopup();

        /// <summary>Brings back the current object's window after <see cref="HideWindow"/> (nothing if the player walked away).</summary>
        public void ShowWindow() => EnsurePopup();

        /// <summary>"Step away": closes the window and ends the object being the current Present target (Esc only closes it).</summary>
        public void StepAway() => ClearCurrent();

        /// <summary>Does the current object's action at <paramref name="index"/> (the first listed is 0). False if there's no such action.</summary>
        public bool ChooseAction(int index)
        {
            if (_current == null) return false;
            RefreshMenuActions();
            if (index < 0 || index >= _menuActions.Count) return false;
            EnsurePopup();
            ObjectLog.AddChoice(Key(_current), MenuLabels[index]); // "You: Look at the ledger", as in a conversation
            RpgGame.Playtest.PlaytestSession.Record("Object", $"{_current.DisplayName}: {MenuLabels[index]}");
            Do(_current, _menuActions[index]);
            return true;
        }

        /// <summary>
        /// Does the first menu action whose label contains <paramref name="label"/> ("Lift the rug"). Exactly "Look" looks at
        /// the current object again, as reopening its window does (there is no "Look" option).
        /// </summary>
        public bool ChooseAction(string label)
        {
            if (label == RpgGame.Dialogue.OptionStyle.CloseLabel)
            {
                if (_current == null) return false;
                StepAway();
                return true;
            }

            if (label == ObjectActions.LookLabel)
            {
                if (_current == null) return false;
                EnsurePopup();
                RpgGame.Playtest.PlaytestSession.Record("Object", $"{_current.DisplayName}: {ObjectActions.LookLabel}");
                Look(_current);
                return true;
            }

            List<string> labels = MenuLabels;
            for (int i = 0; i < labels.Count; i++)
                if (labels[i].Contains(label)) return ChooseAction(i);
            return false;
        }

        private void Look(Interactable target)
        {
            InteractableDefinition def = target.Definition;
            string text = Objects.LookText(def); // follows the object's state (#30: the rug, once lifted)
            string body = _case != null && def != null ? _case.Inspect(text, def.Clues) : text;
            Describe(target, body);
            Objects.MarkDone(def, ObjectActions.LookId); // things on a surface are offered from now on
            Notify(target, ObjectActions.LookId);
            RefreshMenuButtons();
        }

        private void Do(Interactable target, ObjectAction action)
        {
            (string text, ClueDefinition[] clues) = ObjectActions.Result(target.Definition, action); // a skill look: plain look + finding
            string body = _case != null ? _case.Inspect(text, clues) : text;
            Objects.MarkDone(target.Definition, action.Id);
            if (ObjectActions.IsSkillLook(action)) Objects.MarkDone(target.Definition, action.LooksAt); // the plain look was done too
            Describe(target, body);
            Notify(target, action.Id);
            RefreshMenuButtons();
        }

        /// <summary>A description joins the object's history, newest at the bottom (the window scrolls to it).</summary>
        private void Describe(Interactable target, string text)
        {
            ObjectLog.AddLine(Key(target), string.Empty, text);
            if (_ui != null) _ui.ShowHistory(ObjectLog.History(Key(target)));
        }

        private static void Notify(Interactable target, string actionId)
        {
            foreach (IObjectActionHandler handler in target.GetComponents<IObjectActionHandler>())
                handler.OnAction(actionId);
        }

        // ---------- Presenting to objects (#30) ----------

        /// <summary>The current object's name; null when there is none.</summary>
        public string PresentTo => _current != null ? _current.DisplayName : null;

        /// <summary>There is a current object and the case is there to say what the journal holds.</summary>
        public bool CanPresent => _current != null && _case != null && _case.State != null && _case.Definition != null;

        public bool IsPresented(string topicId) => _current != null && Objects.IsPresented(_current.Definition, topicId);

        /// <summary>
        /// Presents a journal topic to the current object: an authored pair unlocks its hidden action (its line shows and
        /// the menu gains a button), anything else shows "Nothing comes of it.", at no cost. False (and nothing happens)
        /// if there is no current object or the topic isn't in the journal.
        /// </summary>
        public bool Present(string topicId)
        {
            if (!CanPresent || !_case.State.HasTopic(_case.Definition.FindTopic(topicId))) return false;
            EnsurePopup();
            ObjectLog.AddChoice(Key(_current), RpgGame.Dialogue.DialogueUi.PresentedPrefix +
                                               ClueText.Title(_case.Definition.FindTopic(topicId), _case.Definition), "present:" + topicId);
            ObjectPresentOutcome outcome = Objects.Present(_current.Definition, topicId, out ObjectAction action);
            string result = outcome == ObjectPresentOutcome.Nothing || action == null ? "nothing came of it"
                : (outcome == ObjectPresentOutcome.Unlocked ? "unlocked " : "already unlocked ") + ObjectActions.Label(action);
            RpgGame.Playtest.PlaytestSession.Record("Presented",
                $"{ClueText.Title(_case.Definition.FindTopic(topicId), _case.Definition)} to {_current.DisplayName}: {result}");
            string body = outcome == ObjectPresentOutcome.Nothing || action == null
                ? _settings.NothingComesOfIt
                : ClueFacts.Resolve(action.UnlockText, _case.Definition, action.Clues);
            Describe(_current, body);
            RefreshMenuButtons();
            return true;
        }

        /// <summary>The conversation ended (last line, Esc, or a new interaction): the person turns back.</summary>
        private static void EndConversation(NpcFacing partner)
        {
            if (partner != null) partner.ReturnToRest();
        }

        private void TurnTowardsTarget()
        {
            if (!_faceRotation.HasValue) return;
            float step = _mover.Agent.angularSpeed * Time.deltaTime;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, _faceRotation.Value, step);
            if (Quaternion.Angle(transform.rotation, _faceRotation.Value) < 0.5f) _faceRotation = null;
        }
    }
}
