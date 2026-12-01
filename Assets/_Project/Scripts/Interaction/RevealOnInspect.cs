using UnityEngine;

namespace RpgGame.Interaction
{
    /// <summary>Something an object does when it's inspected, besides showing its text.</summary>
    public interface IInspectHandler
    {
        void OnInspected();
    }

    /// <summary>
    /// The first inspection uncovers what was hidden: moves one transform (the rug folds back) and activates objects
    /// (the chalk circle under it). Once only; never hides again.
    /// </summary>
    public sealed class RevealOnInspect : MonoBehaviour, IInspectHandler
    {
        [SerializeField] private GameObject[] _reveal = new GameObject[0];
        [Tooltip("Optional: moved to the pose below when revealed (e.g. the rug's model, folded back).")]
        [SerializeField] private Transform _move;
        [SerializeField] private Vector3 _movedLocalPosition;
        [SerializeField] private Vector3 _movedLocalEuler;
        [SerializeField] private Vector3 _movedLocalScale = Vector3.one;

        public bool IsRevealed { get; private set; }

        private void Awake()
        {
            foreach (GameObject go in _reveal)
                if (go != null) go.SetActive(false);
        }

        public void OnInspected()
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
