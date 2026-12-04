using UnityEngine;
using UnityEngine.EventSystems;

namespace RpgGame.Dialogue
{
    /// <summary>
    /// The dialogue window (#24) or an object's action menu (#30): a journal entry dropped on it is presented to the
    /// person or the object.
    /// </summary>
    public sealed class PresentDropTarget : MonoBehaviour, IDropHandler
    {
        [Tooltip("What drops are presented to: an IPresentTarget (the DialogueUi, or the PlayerInteractor for objects).")]
        [SerializeField] private MonoBehaviour _ui;

        /// <summary>The last drop presented an entry.</summary>
        public bool LastDropPresented { get; private set; }

        public void OnDrop(PointerEventData eventData)
        {
            var source = eventData.pointerDrag != null ? eventData.pointerDrag.GetComponent<PresentDragSource>() : null;
            LastDropPresented = source != null && source.IsPresenting && _ui is RpgGame.Investigation.IPresentTarget target && target.Present(source.TopicId);
            if (!LastDropPresented) return;
            var journal = FindAnyObjectByType<RpgGame.Investigation.JournalUi>(FindObjectsInactive.Include);
            if (journal != null) journal.PresentChanged();
        }
    }
}
