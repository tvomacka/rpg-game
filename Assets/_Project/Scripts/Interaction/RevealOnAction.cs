using UnityEngine;

namespace RpgGame.Interaction
{
    /// <summary>Something an object does when one of its actions (#30) is done, besides showing its text.</summary>
    public interface IObjectActionHandler
    {
        /// <param name="actionId"><see cref="ObjectActions.LookId"/> for "Look", else the <see cref="ObjectAction.Id"/>.</param>
        void OnAction(string actionId);
    }

    /// <summary>
    /// One action uncovers what was hidden: moves one transform (the rug folds back) and activates objects (the chalk
    /// circle under it). Once only; never hides again. Since #30 that is "Lift the rug", not looking at it.
    /// </summary>
    public sealed class RevealOnAction : MonoBehaviour, IObjectActionHandler
    {
        [Tooltip("The action that reveals (its ObjectAction id on this object's definition).")]
        [SerializeField] private string _actionId = "lift";
        [SerializeField] private GameObject[] _reveal = new GameObject[0];
        [Tooltip("Optional: moved to the pose below when revealed (e.g. the rug's model, folded back).")]
        [SerializeField] private Transform _move;
        [SerializeField] private Vector3 _movedLocalPosition;
        [SerializeField] private Vector3 _movedLocalEuler;
        [SerializeField] private Vector3 _movedLocalScale = Vector3.one;

        public bool IsRevealed { get; private set; }
        public string ActionId => _actionId;

        private void Awake()
        {
            foreach (GameObject go in _reveal)
                if (go != null) go.SetActive(false);
        }

        public void OnAction(string actionId)
        {
            if (actionId == _actionId) Reveal();
        }

        public void Reveal()
        {
            if (IsRevealed) return;
            IsRevealed = true;
            if (_move != null)
            {
                _move.localPosition = _movedLocalPosition;
                _move.localRotation = Quaternion.Euler(_movedLocalEuler);
                _move.localScale = _movedLocalScale;
            }

            foreach (GameObject go in _reveal)
                if (go != null) go.SetActive(true);
        }
    }
}
