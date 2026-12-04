using UnityEngine;
using UnityEngine.EventSystems;

namespace RpgGame.Dialogue
{
    /// <summary>The dialogue window: a journal entry dropped on it is presented to the person (#24).</summary>
    public sealed class PresentDropTarget : MonoBehaviour, IDropHandler
    {
        [SerializeField] private DialogueUi _ui;

        /// <summary>The last drop presented an entry.</summary>
        public bool LastDropPresented { get; private set; }

        public void OnDrop(PointerEventData eventData)
        {
            var source = eventData.pointerDrag != null ? eventData.pointerDrag.GetComponent<PresentDragSource>() : null;
            LastDropPresented = source != null && source.IsPresenting && _ui != null && _ui.Present(source.TopicId);
        }
    }
}
