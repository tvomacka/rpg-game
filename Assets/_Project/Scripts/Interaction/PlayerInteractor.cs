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
    /// <see cref="InteractionPointResolver"/>, <see cref="InteractionMath"/> and, for the object window,
    /// <see cref="ObjectSession"/> (#49): this only connects them to input, the scene and the UI (rule C1).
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

        public bool HasPending => _pending != null && _pending.HasPending;
        /// <summary>A conversation is on. World clicks are ignored until it ends (Esc ends it).</summary>
        public bool IsTalking => _dialogue != null && _dialogue.IsRunning;
        public Interactable PendingTarget => _pending?.Target;
        public Vector3 PendingDestination => _pending?.Destination ?? default;
        public bool IsTurning => _faceRotation.HasValue;
        public bool IsPopupOpen => _ui != null && _ui.IsPopupOpen;

        /// <summary>The object window's state and rules (#49); created in Awake.</summary>
        public ObjectSession Session { get; private set; }

        private static string Key(Interactable target) => target.name; // the object's history is kept by its scene name

        /// <summary>
        /// The object last used, and so the current Present target; null when none (walked away, clicked something else).
        /// </summary>
        public Interactable CurrentObject => _current;

        /// <summary>The current object (see <see cref="CurrentObject"/>).</summary>
        public Interactable MenuTarget => _current;

        /// <summary>The object window is open, listing the object's actions (if any) and "Step away".</summary>
        public bool IsMenuShown => IsPopupOpen && Session != null && Session.IsMenuShown;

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
            Session = new ObjectSession(_settings, _case != null ? _case.State : null, _case != null ? _case.Skills : null);
            Session.WindowNeeded += EnsurePopup;
            Session.HistoryChanged += () => { if (_ui != null) _ui.ShowHistory(Session.History); };
            Session.ActionsChanged += () => { if (_ui != null) _ui.SetActions(Session.WindowLabels(), Session.WindowAsked(), ChooseFromWindow); };
            Session.ActionDone += Notify;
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
            Session?.Close();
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
                _current = target; // the current Present target; the session looks at it straight away
                _popupOrigin = transform.position;
                Session.Open(Key(target), target.DisplayName, target.Definition);
                return;
            }

            _popupOrigin = transform.position;
            if (_ui != null) _ui.ShowPopup(target.DisplayName, body);
        }

        // ---------- The object window (#30): rules in ObjectSession (#49), shown here ----------

        /// <summary>The current object's window, if Esc closed it (or it was just opened): acting or presenting brings it back.</summary>
        private void EnsurePopup()
        {
            if (_current == null || IsPopupOpen || _ui == null) return;
            Session.Refresh();
            _ui.ShowMenu(_current.DisplayName, Session.History, Session.WindowLabels(), Session.WindowAsked(), ChooseFromWindow);
        }

        private void ChooseFromWindow(int index)
        {
            if (index == Session.WindowLabels().Count - 1) StepAway();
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
        public bool ChooseAction(int index) => _current != null && Session.Choose(index);

        /// <summary>
        /// Does the first menu action whose label contains <paramref name="label"/> ("Lift the rug"). Exactly "Look" looks at
        /// the current object again, as reopening its window does (there is no "Look" option). The smoke test's way in.
        /// </summary>
        public bool ChooseAction(string label)
        {
            if (_current == null) return false;
            if (label == RpgGame.Dialogue.OptionStyle.CloseLabel)
            {
                StepAway();
                return true;
            }

            if (label == ObjectActions.LookLabel) return Session.LookAgain();

            List<string> labels = Session.MenuLabels;
            for (int i = 0; i < labels.Count; i++)
                if (labels[i].Contains(label)) return ChooseAction(i);
            return false;
        }

        /// <summary>The object's own components react to what was done to it (the rug folds back, the gate opens its panel).</summary>
        private void Notify(string actionId)
        {
            if (_current == null) return;
            foreach (IObjectActionHandler handler in _current.GetComponents<IObjectActionHandler>())
                handler.OnAction(actionId);
        }

        // ---------- Presenting to objects (#30) ----------

        /// <summary>The current object's name; null when there is none.</summary>
        public string PresentTo => _current != null ? _current.DisplayName : null;

        public bool CanPresent => _current != null && Session.CanPresent;

        public bool IsPresented(string topicId) => _current != null && Session.IsPresented(topicId);

        /// <summary>Presents a journal topic to the current object (see <see cref="ObjectSession.Present"/>).</summary>
        public bool Present(string topicId) => _current != null && Session.Present(topicId);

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
