using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// The dialogue and journal on screen in the real FirstCase scene (owner reports on PR #23): the line being said is
    /// visible at common sizes, and the histories and the clue list scroll. Split from FirstCaseDialogueTests.cs (#50).
    /// </summary>
    public partial class FirstCaseDialogueTests
    {
        /// <summary>
        /// What's on screen, not just in the data (owner report on PR #23: only the option buttons showed). At common
        /// sizes, the line being said is in an active, enabled, opaque text with a font and real size, fully inside
        /// the screen and inside its scroll mask, not culled, and above the options. Batch mode can't size the Game
        /// view, so with a graphics device the dialogue canvas renders through a camera with a render texture of exactly
        /// that size; without one (-nographics, where render textures can't be made) it becomes a world-space canvas of
        /// the size and scale the canvas scaler would give that screen. Either way the layout is the one the player gets.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator TheLineBeingSaid_IsVisibleOnScreen([Values(1280, 1920, 800)] int width)
        {
            int height = width * 9 / 16;
            Camera cam = Camera.main;
            RenderTexture rt = EmulateScreen(width, height);
            try
            {
                yield return Talk("NPC_Mira");
                yield return UntilLine(() => _ui.Speaker == "Mira");
                yield return null; // layout settles
                yield return null;
                AssertLineVisible(cam, width, height);

                // Still visible after answers pile up and the history scrolls.
                yield return UntilOptions();
                yield return Choose("What happened the evening");
                yield return UntilLine(() => _ui.LineText.StartsWith("I took him his tea"));
                yield return null;
                yield return null;
                AssertLineVisible(cam, width, height);
            }
            finally
            {
                EndEmulation(rt);
            }
        }

        private Func<RectTransform, Rect> _toScreen;
        /// <summary>Like <see cref="_toScreen"/>, for rects on the journal's canvas.</summary>
        private Func<RectTransform, Rect> _journalToScreen;

        /// <summary>
        /// Lays the dialogue and journal canvases out for a <paramref name="width"/>×<paramref name="height"/> screen (see
        /// <see cref="TheLineBeingSaid_IsVisibleOnScreen"/>) and sets <see cref="_toScreen"/> / <see cref="_journalToScreen"/>.
        /// Returns the camera's render texture, if one was made; release it with <see cref="EndEmulation"/>.
        /// </summary>
        private RenderTexture EmulateScreen(int width, int height)
        {
            Camera cam = Camera.main;
            RenderTexture rt = null;
            bool graphics = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (graphics)
            {
                rt = new RenderTexture(width, height, 24);
                cam.targetTexture = rt;
            }

            Func<RectTransform, Rect> Emulate(Canvas canvas, float plane, float y)
            {
                if (graphics)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = cam;
                    canvas.planeDistance = plane;
                    return t => ScreenRect(t, cam);
                }

                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(width / scaler.referenceResolution.x, 2f),
                    Mathf.Log(height / scaler.referenceResolution.y, 2f), scaler.matchWidthOrHeight));
                scaler.enabled = false;
                canvas.renderMode = RenderMode.WorldSpace;
                var root = (RectTransform)canvas.transform;
                root.sizeDelta = new Vector2(width / scale, height / scale);
                root.localScale = Vector3.one;
                root.position = new Vector3(0f, y, 0f); // out of the way; nothing renders anyway
                root.rotation = Quaternion.identity;
                return t => CanvasRect(t, root, scale);
            }

            _toScreen = Emulate(_ui.GetComponent<Canvas>(), 1f, 1000f);
            _journalToScreen = Emulate(_journal.GetComponent<Canvas>(), 0.8f, 3000f);
            return rt;
        }

        private static void EndEmulation(RenderTexture rt)
        {
            if (rt == null) return;
            Camera.main.targetTexture = null;
            rt.Release();
        }

        // ---------- scrolling (owner, PR #23) ----------

        /// <summary>
        /// The journal's clue list: no scrollbar while the clues fit; once they overflow, a visible scrollbar whose
        /// handle can be dragged, and the mouse wheel scrolls too.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator TheClueList_HasAScrollbar_OnlyWhenItOverflows_AndWheelAndDragScrollIt()
        {
            _journal.Open();
            ScrollRect clues = _journal.GetComponentsInChildren<ScrollRect>(true).First(s => s.name == "Entries");
            yield return Settle();
            Assert.That(clues.verticalScrollbar, Is.Not.Null, "The clue list has no scrollbar");
            Assert.That(clues.verticalScrollbar.gameObject.activeInHierarchy, Is.False, "Scrollbar shown while everything fits");

            foreach (ClueDefinition c in _case.Definition.Clues) _case.State.TryGrant(c, _case.Skills);
            _journal.Close();
            _journal.Open();
            yield return Settle();
            Assert.That(clues.content.rect.height, Is.GreaterThan(clues.viewport.rect.height), "The clues should overflow");
            AssertScrollbarUsable(clues);
            yield return AssertWheelAndDragScroll(clues);
        }

        /// <summary>The dialogue history and the journal's Conversations tab: scrollbar on overflow; wheel and drag work.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator TheConversationHistories_HaveScrollbars_OnlyWhenTheyOverflow()
        {
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            yield return Settle();
            ScrollRect window = _ui.History.Scroll;
            Assert.That(window.verticalScrollbar, Is.Not.Null, "The dialogue history has no scrollbar");
            if (window.content.rect.height <= window.viewport.rect.height)
                Assert.That(window.verticalScrollbar.gameObject.activeInHierarchy, Is.False, "Scrollbar shown while the greeting fits");

            yield return FillMiraHistory();
            AssertScrollbarUsable(window);
            yield return AssertWheelAndDragScroll(window);
            yield return FillMiraHistory(minLines: 60); // enough to overflow the taller journal tab too

            yield return Choose("That's all for now");
            yield return UntilEnded();
            _journal.ShowPerson("Mira");
            yield return Settle();
            ScrollRect tab = _journal.ConversationHistory.Scroll;
            Assert.That(tab.content.rect.height, Is.GreaterThan(tab.viewport.rect.height), "Mira's history should overflow the tab");
            AssertScrollbarUsable(tab);
            yield return AssertWheelAndDragScroll(tab);
        }

        /// <summary>
        /// The history follows the newest line, unless the player has scrolled up: then new lines don't yank them back.
        /// Scrolling back down to the bottom follows again.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator NewLines_DontAutoScroll_WhileThePlayerIsScrolledUp()
        {
            yield return Talk("NPC_Mira");
            yield return FillMiraHistory();
            ConversationHistoryView history = _ui.History;
            ScrollRect scroll = history.Scroll;
            Assert.That(history.IsShowingNewest && history.IsFollowingNewest, Is.True, "Should start at the newest line");

            // Up, well clear of the bottom: the history grows taller while a line shows (the options give way), and
            // Mira's menu is longer since #30 ([Arcane Sense]), so a small scroll could end up showing the newest line.
            Wheel(scroll, +8f);
            yield return Settle();
            Assert.That(history.IsFollowingNewest, Is.False, "Scrolling up should stop following");
            float y = scroll.content.anchoredPosition.y;
            int lines = history.Lines.Count;

            yield return Choose("Was your master in good health");
            yield return UntilLine(() => _ui.LineText.StartsWith("Well enough"));
            yield return Settle();
            Assert.That(history.Lines.Count, Is.GreaterThan(lines), "No new lines arrived");
            Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo(y).Within(1f), "A new line yanked the player back down");
            Assert.That(history.IsShowingNewest, Is.False);

            Wheel(scroll, -1000f); // all the way down
            yield return Settle();
            Assert.That(history.IsFollowingNewest, Is.True, "Back at the bottom should follow again");
            yield return UntilOptions();
            yield return Choose("Did he see the healer");
            yield return UntilLine(() => _ui.LineText.StartsWith("She gave him drops"));
            yield return Settle();
            Assert.That(history.IsShowingNewest, Is.True, "Following again, the newest line should be in view");
        }

        /// <summary>Asks Mira enough to overflow the dialogue history (or to reach <paramref name="minLines"/>); ends on her options.</summary>
        private IEnumerator FillMiraHistory(int minLines = 0)
        {
            ScrollRect scroll = _ui.History.Scroll;
            for (int round = 0; round < 20; round++)
            {
                string q = round % 2 == 0 ? "What happened the evening" : "Are you well";
                yield return UntilOptions();
                bool enough = minLines > 0 ? _ui.History.Lines.Count >= minLines : scroll.content.rect.height > scroll.viewport.rect.height * 1.5f;
                if (enough) break;
                yield return Choose(q);
                yield return UntilOptions(); // through her answer (and any follow-up menu)
                if (_ui.OptionTexts.Any(o => o.StartsWith("Did you hear")) || _ui.OptionTexts.Any(o => o.StartsWith("Since yesterday")))
                    yield return Choose(_ui.OptionTexts.Any(o => o.StartsWith("Did you hear")) ? "Did you hear" : "You should rest");
            }

            yield return UntilOptions();
            yield return Settle();
            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height), "The history should overflow by now");
        }

        private static void AssertScrollbarUsable(ScrollRect scroll)
        {
            Scrollbar bar = scroll.verticalScrollbar;
            Assert.That(bar.gameObject.activeInHierarchy, Is.True, $"{scroll.name}: no visible scrollbar although it overflows");
            Assert.That(bar.interactable && bar.enabled, Is.True, $"{scroll.name}: scrollbar can't be used");
            Assert.That(bar.handleRect.rect.height, Is.GreaterThan(8f), $"{scroll.name}: scrollbar handle too small to grab");
            Assert.That(bar.size, Is.LessThan(1f), $"{scroll.name}: the handle should show that part is hidden");
            Assert.That(((RectTransform)bar.transform).rect.width, Is.GreaterThan(8f), $"{scroll.name}: scrollbar has no width");
            Assert.That(scroll.GetComponent<Image>().raycastTarget, Is.True, $"{scroll.name}: the wheel needs a raycast target");
        }

        /// <summary>The wheel moves the view; dragging the scrollbar handle moves it back.</summary>
        private static IEnumerator AssertWheelAndDragScroll(ScrollRect scroll)
        {
            scroll.verticalNormalizedPosition = 0f; // bottom
            yield return Settle();
            Wheel(scroll, +2f); // up
            yield return Settle();
            float afterWheel = scroll.verticalNormalizedPosition;
            Assert.That(afterWheel, Is.GreaterThan(0.01f), $"{scroll.name}: the mouse wheel didn't scroll");

            Scrollbar bar = scroll.verticalScrollbar;
            Assert.That(bar.value, Is.EqualTo(afterWheel).Within(0.02f), $"{scroll.name}: the scrollbar doesn't follow the view");
            Vector2 start = RectTransformUtility.WorldToScreenPoint(null, bar.handleRect.TransformPoint(bar.handleRect.rect.center));
            float trackPixels = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)bar.transform).TransformPoint(new Vector3(0f, ((RectTransform)bar.transform).rect.height, 0f))).y
                                - RectTransformUtility.WorldToScreenPoint(null, bar.transform.position).y;
            var data = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left, position = start, pressPosition = start,
                pointerPressRaycast = new RaycastResult { screenPosition = start },
            };
            ExecuteEvents.Execute(bar.gameObject, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(bar.gameObject, data, ExecuteEvents.beginDragHandler);
            data.position = start + new Vector2(0f, Mathf.Max(20f, trackPixels));
            ExecuteEvents.Execute(bar.gameObject, data, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(bar.gameObject, data, ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(bar.gameObject, data, ExecuteEvents.pointerUpHandler);
            yield return Settle();
            Assert.That(scroll.verticalNormalizedPosition, Is.GreaterThan(afterWheel + 0.05f).Or.EqualTo(1f).Within(0.01f),
                $"{scroll.name}: dragging the handle up didn't scroll up (was {afterWheel})");
        }

        /// <summary>A mouse-wheel notch (or several): positive is up, as from a real wheel.</summary>
        private static void Wheel(ScrollRect scroll, float notches)
        {
            var data = new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, notches) };
            ExecuteEvents.Execute(scroll.gameObject, data, ExecuteEvents.scrollHandler);
        }

        private static IEnumerator Settle()
        {
            yield return null;
            yield return null;
            yield return null;
        }

        /// <summary>A rect in screen pixels of the emulated screen: canvas units from its bottom-left, times the scale.</summary>
        private static Rect CanvasRect(RectTransform t, RectTransform canvas, float scale)
        {
            var corners = new Vector3[4];
            t.GetWorldCorners(corners);
            Vector2 origin = canvas.rect.min;
            Vector2 a = ((Vector2)canvas.InverseTransformPoint(corners[0]) - origin) * scale;
            Vector2 c = ((Vector2)canvas.InverseTransformPoint(corners[2]) - origin) * scale;
            return Rect.MinMaxRect(a.x, a.y, c.x, c.y);
        }

        private void AssertLineVisible(Camera cam, int width, int height)
        {
            string where = $"at {width}x{height}";
            Assert.That(_ui.History, Is.Not.Null, "The dialogue has no history view: the scene is older than the code (rebuild or reopen FirstCase)");
            ConversationEntryView entry = _ui.History.Entries.LastOrDefault();
            Assert.That(entry, Is.Not.Null, $"Nothing in the history {where}");
            UnityEngine.UI.Text text = entry.GetComponentInChildren<UnityEngine.UI.Text>();
            Assert.That(text.text, Does.Contain(_ui.LineText), "The newest history line isn't the line being said");

            Assert.That(text.isActiveAndEnabled, Is.True, $"Line text inactive {where}");
            Assert.That(text.font, Is.Not.Null, "Line text has no font");
            Assert.That(text.color.a, Is.GreaterThan(0.5f), "Line text is transparent");
            Assert.That(text.canvasRenderer.GetAlpha(), Is.GreaterThan(0.5f), "Line text renderer is faded out");
            Assert.That(text.canvasRenderer.cull, Is.False, $"Line text is culled (clipped away) {where}");
            Rect r = text.rectTransform.rect;
            Assert.That(r.width, Is.GreaterThan(100f), $"Line text has no width {where}");
            Assert.That(r.height, Is.GreaterThanOrEqualTo(text.preferredHeight - 1f), $"Line text is squashed below its text {where}");
            Assert.That(r.height, Is.GreaterThan(10f), $"Line text has no height {where}");

            Rect onScreen = _toScreen(text.rectTransform);
            Assert.That(new Rect(0, 0, width, height).Contains(onScreen.min) && new Rect(0, 0, width, height).Contains(onScreen.max - Vector2.one), Is.True,
                $"Line text {onScreen} isn't inside the {width}x{height} screen");

            var mask = text.GetComponentInParent<UnityEngine.UI.RectMask2D>();
            Assert.That(mask, Is.Not.Null);
            Rect maskRect = _toScreen(mask.rectTransform);
            Assert.That(maskRect.height, Is.GreaterThan(text.preferredHeight), $"The history area is too small to show a line {where}: {maskRect}");
            Assert.That(onScreen.yMin >= maskRect.yMin - 1f && onScreen.yMax <= maskRect.yMax + 1f &&
                        onScreen.xMin >= maskRect.xMin - 1f && onScreen.xMax <= maskRect.xMax + 1f, Is.True,
                $"Line text {onScreen} is (partly) outside its mask {maskRect} {where}");

            // Nothing in the panel covers it: the options and Continue sit below the history.
            foreach (UnityEngine.UI.Button b in _ui.GetComponentsInChildren<UnityEngine.UI.Button>())
            {
                if (b.transform.IsChildOf(_ui.History.transform)) continue;
                Rect br = _toScreen((RectTransform)b.transform);
                Assert.That(br.Overlaps(onScreen), Is.False, $"'{b.name}' {br} covers the line {onScreen} {where}");
            }
        }

        private static Rect ScreenRect(RectTransform t, Camera cam)
        {
            var corners = new Vector3[4];
            t.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 c = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
        }
    }
}
