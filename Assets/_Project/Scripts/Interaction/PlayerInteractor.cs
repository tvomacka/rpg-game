using RpgGame.Investigation;
using System.Collections.Generic;
using RpgGame.Movement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace RpgGame.Interaction
{
    /// <summary>
    /// Click an interactable → walk to its interaction point → talk to a person, or open an object's action menu (#30):
    /// "Look" plus whatever else it offers (<see cref="ObjectActions"/>). While the menu is open a journal topic can be
    /// presented to the object (<see cref="IPresentTarget"/>): an authored pair unlocks a hidden action, anything else
    /// shows "Nothing comes of it.". A click elsewhere cancels the walk and closes the popup; the popup also closes on
    /// Esc or when the player walks away. The rules live in <see cref="PendingInteraction{T}"/>,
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
        private Interactable _menuTarget; // whose action menu is open; null when none is
        private readonly List<ObjectAction> _menuActions = new(); // the menu's actions after "Look", in order

        public bool HasPending => _pending != null && _pending.HasPending;
        /// <summary>A conversation is on. World clicks are ignored until it ends (Esc ends it).</summary>
        public bool IsTalking => _dialogue != null && _dialogue.IsRunning;
        public Interactable PendingTarget => _pending?.Target;
        public Vector3 PendingDestination => _pending?.Destination ?? default;
        public bool IsTurning => _faceRotation.HasValue;
        public bool IsPopupOpen => _ui != null && _ui.IsPopupOpen;

        /// <summary>The objects' action menus for this case: unlocked and done actions, what was presented (#30).</summary>
        public ObjectActions Objects { get; } = new();

        /// <summary>The object whose action menu is open; null when none is.</summary>
        public Interactable MenuTarget => IsPopupOpen ? _menuTarget : null;

        /// <summary>The open menu's actions as labelled, "Look" first; empty when no menu is open.</summary>
        public List<string> MenuLabels
        {
            get
            {
                var labels = new List<string>();
                if (_menuTarget == null) return labels;
                labels.Add(ObjectActions.LookLabel);
                foreach (ObjectAction a in _menuActions) labels.Add(ObjectActions.Label(a));
                return labels;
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

        /// <summary>Start walking to <paramref name="target"/>; replaces any pending interaction.</summary>
        public bool Interact(Interactable target)
        {
            if (!enabled || target == null) return false;
            CancelAndDismiss();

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

        /// <summary>The player clicked somewhere that isn't an interactable.</summary>
        public void CancelAndDismiss()
        {
            if (_pending == null) return;
            _pending.Cancel();
            _faceRotation = null;
            ClosePopup();
            if (IsTalking) _dialogue.End();
        }

        /// <summary>The only way the popup closes, so a talk partner always turns back.</summary>
        private void ClosePopup()
        {
            _menuTarget = null;
            _menuActions.Clear();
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

            if (IsPopupOpen && InteractionMath.HasWalkedAway(_popupOrigin, transform.position, _settings.PopupWalkAwayDistance))
                ClosePopup();

            TurnTowardsTarget();
        }

        private void Run(Interactable target)
        {
            if (target == null) return; // destroyed while we walked
            _mover.Stop();
            ClosePopup();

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
                OpenMenu(target);
                return;
            }

            _popupOrigin = transform.position;
            if (_ui != null) _ui.ShowPopup(target.DisplayName, body);
        }

        // ---------- The action menu (#30) ----------

        private void OpenMenu(Interactable target)
        {
            _menuTarget = target;
            _popupOrigin = transform.position;
            bool journalHasSomething = _case != null && _case.State != null && _case.State.FoundTopics().Count > 0;
            string hint = Objects.TryShowPresentHint(journalHasSomething) ? _settings.PresentHint : null;
            RefreshMenuActions();
            if (_ui != null) _ui.ShowMenu(target.DisplayName, MenuLabels, i => ChooseAction(i), hint);
        }

        private void RefreshMenuActions()
        {
            _menuActions.Clear();
            if (_menuTarget == null) return;
            _menuActions.AddRange(Objects.Available(_menuTarget.Definition, _case != null ? _case.Skills : null));
        }

        /// <summary>The buttons follow what's available now (an action unlocked or done, a skill toggled).</summary>
        private void RefreshMenuButtons()
        {
            RefreshMenuActions();
            if (_ui != null) _ui.SetActions(MenuLabels, i => ChooseAction(i));
        }

        /// <summary>Does the menu's action at <paramref name="index"/> ("Look" is 0). False if there's no such action.</summary>
        public bool ChooseAction(int index)
        {
            if (MenuTarget == null || index < 0 || index > _menuActions.Count) return false;
            if (index == 0) Look(_menuTarget);
            else Do(_menuTarget, _menuActions[index - 1]);
            return true;
        }

        /// <summary>Does the first menu action whose label contains <paramref name="label"/> ("Look", "Lift the rug").</summary>
        public bool ChooseAction(string label)
        {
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
            if (_ui != null) _ui.SetBody(body);
            Notify(target, ObjectActions.LookId);
        }

        private void Do(Interactable target, ObjectAction action)
        {
            string body = _case != null ? _case.Inspect(action.Text, action.Clues) : action.Text;
            Objects.MarkDone(target.Definition, action.Id);
            if (_ui != null) _ui.SetBody(body);
            Notify(target, action.Id);
            RefreshMenuButtons();
        }

        private static void Notify(Interactable target, string actionId)
        {
            foreach (IObjectActionHandler handler in target.GetComponents<IObjectActionHandler>())
                handler.OnAction(actionId);
        }

        // ---------- Presenting to objects (#30) ----------

        public string PresentTo => MenuTarget != null ? MenuTarget.DisplayName : null;

        /// <summary>The menu is open and the case is there to say what the journal holds.</summary>
        public bool CanPresent => MenuTarget != null && _case != null && _case.State != null && _case.Definition != null;

        public bool IsPresented(string topicId) => MenuTarget != null && Objects.IsPresented(MenuTarget.Definition, topicId);

        /// <summary>
        /// Presents a journal topic to the open object: an authored pair unlocks its hidden action (its line shows and a
        /// new button appears), anything else shows "Nothing comes of it.", at no cost. False (and nothing happens) if
        /// no menu is open or the topic isn't in the journal.
        /// </summary>
        public bool Present(string topicId)
        {
            if (!CanPresent || !_case.State.HasTopic(_case.Definition.FindTopic(topicId))) return false;
            ObjectPresentOutcome outcome = Objects.Present(MenuTarget.Definition, topicId, out ObjectAction action);
            string body = outcome == ObjectPresentOutcome.Nothing || action == null
                ? _settings.NothingComesOfIt
                : ClueFacts.Resolve(action.UnlockText, _case.Definition, action.Clues);
            if (_ui != null) _ui.SetBody(body);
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
