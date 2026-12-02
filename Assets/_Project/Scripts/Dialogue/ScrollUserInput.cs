using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RpgGame.Dialogue
{
    /// <summary>
    /// Reports when the player moves a scroll view themselves: mouse wheel, dragging the content, or dragging/clicking
    /// its scrollbar. Put it on the ScrollRect's object and on the scrollbar's. Scrolling caused by layout (new lines)
    /// isn't reported, which is the point: <see cref="ConversationHistoryView"/> only stops following the newest line
    /// when the player scrolled up on purpose.
    /// </summary>
    public sealed class ScrollUserInput : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        public event Action Moved;

        public void OnScroll(PointerEventData eventData) => Moved?.Invoke();
        public void OnBeginDrag(PointerEventData eventData) => Moved?.Invoke();
        public void OnDrag(PointerEventData eventData) => Moved?.Invoke();
        public void OnEndDrag(PointerEventData eventData) => Moved?.Invoke();
        public void OnPointerDown(PointerEventData eventData) => Moved?.Invoke();
        public void OnPointerUp(PointerEventData eventData) => Moved?.Invoke();
    }
}
