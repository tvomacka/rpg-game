using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RpgGame.Dialogue
{
    /// <summary>
    /// A journal entry that can be dragged onto the dialogue window to present it (#24); the whole entry is the handle
    /// (<see cref="Background"/>). A click without a drag does nothing. While presenting isn't possible, drags go to the
    /// list's ScrollRect as usual, so the list still scrolls by dragging. While dragging, a small label with the entry's
    /// title follows the pointer; it never blocks the drop.
    /// </summary>
    public sealed class PresentDragSource : MonoBehaviour,
        IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private ScrollRect _scroll;
        private RectTransform _ghost;

        /// <summary>The journal topic (its id) this drags (#29).</summary>
        public string TopicId { get; private set; }
        public string Title { get; private set; }

        /// <summary>A drag to present this entry is under way (from begin drag until it ends).</summary>
        public bool IsPresenting { get; private set; }

        private Func<bool> _canPresent;

        public void Set(string topicId, string title, Func<bool> canPresent)
        {
            TopicId = topicId;
            Title = title;
            _canPresent = canPresent;
        }

        /// <summary>How the entry looks while it can be dragged somewhere to present it: a faint card behind it.</summary>
        public static readonly Color HandleColor = new(0.3f, 0.24f, 0.14f, 0.55f);

        private Image _background;

        /// <summary>
        /// The background over the entry's whole rect. It is what the pointer hits (the entry's texts aren't raycast
        /// targets), so a drag started anywhere on the entry starts here (owner, PR #40: the whole note is the handle).
        /// Clear when there is nothing to present to; a drag then scrolls the list as before.
        /// </summary>
        public Image Background
        {
            get
            {
                if (_background != null) return _background;
                if (!TryGetComponent(out _background)) _background = gameObject.AddComponent<Image>();
                _background.raycastTarget = true;
                _background.color = Color.clear;
                return _background;
            }
        }

        /// <summary>The entry reads as a handle (a faint card) while there is someone or something to present to.</summary>
        public void ShowAsHandle(bool presentable) => Background.color = presentable ? HandleColor : Color.clear;

        private ScrollRect Scroll => _scroll != null ? _scroll : _scroll = GetComponentInParent<ScrollRect>(true);

        public void OnInitializePotentialDrag(PointerEventData eventData) => Scroll?.OnInitializePotentialDrag(eventData);

        public void OnBeginDrag(PointerEventData eventData)
        {
            IsPresenting = _canPresent != null && _canPresent() && !string.IsNullOrEmpty(TopicId);
            if (!IsPresenting)
            {
                Scroll?.OnBeginDrag(eventData);
                return;
            }

            _ghost = MakeGhost();
            Follow(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (IsPresenting) Follow(eventData);
            else Scroll?.OnDrag(eventData);
        }

        /// <summary>Runs after the drop (uGUI drops first, then ends the drag).</summary>
        public void OnEndDrag(PointerEventData eventData)
        {
            if (!IsPresenting) Scroll?.OnEndDrag(eventData);
            IsPresenting = false;
            if (_ghost != null) Destroy(_ghost.gameObject);
            _ghost = null;
        }

        private void OnDisable()
        {
            IsPresenting = false;
            if (_ghost != null) Destroy(_ghost.gameObject);
            _ghost = null;
        }

        private void Follow(PointerEventData eventData)
        {
            if (_ghost == null) return;
            Canvas canvas = _ghost.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)_ghost.parent, eventData.position, cam, out Vector3 world))
                _ghost.position = world;
        }

        private RectTransform MakeGhost()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return null;
            Transform root = canvas.rootCanvas.transform;
            var go = new GameObject("PresentGhost", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            var rect = (RectTransform)go.transform;
            rect.SetParent(root, false);
            rect.SetAsLastSibling();
            rect.pivot = new Vector2(0f, 1f);
            go.GetComponent<CanvasGroup>().blocksRaycasts = false; // the drop target must get the pointer
            var image = go.GetComponent<Image>();
            image.color = new Color(0.25f, 0.2f, 0.12f, 0.92f);
            image.raycastTarget = false;
            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.padding = UiStyle.Pad(12, 12, 6, 6); // scales with the shared text size
            layout.childControlWidth = layout.childControlHeight = true;
            var fit = go.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(rect, false);
            Text source = GetComponentInChildren<Text>();
            label.font = source != null ? source.font : null;
            label.fontSize = UiStyle.FontSize;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(1f, 0.92f, 0.7f);
            label.raycastTarget = false;
            label.text = Title;
            return rect;
        }
    }
}
