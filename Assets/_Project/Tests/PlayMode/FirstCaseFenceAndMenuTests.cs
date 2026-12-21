using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// Owner requests on PR #33: the yard is fenced on every side with no way out (the gate is closed, with a Look of its
    /// own), and the action menu stays readable and on screen at small window sizes. Every UI text uses
    /// <c>UiStyle.FontSize</c>, and every canvas scales the same way (decision: one-text-size, PR #33).
    /// </summary>
    public class FirstCaseFenceAndMenuTests
    {
        // The fenced yard, as FirstCaseSceneBuilder lays it out (the house's back wall closes the north side).
        private const float West = -12f, East = 7f, South = -11.5f, North = 3f;

        private PlayerInteractor _interactor;
        private InteractionUi _ui;
        private CaseRunner _case;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return FirstCaseMovementTests.LoadScene();
            _interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            _ui = Object.FindAnyObjectByType<InteractionUi>(FindObjectsInactive.Include);
            _case = Object.FindAnyObjectByType<CaseRunner>();
        }

        // ---------- the fence ----------

        private static IEnumerable<Vector3> PointsOutside()
        {
            for (float z = South + 0.5f; z < North; z += 2f)
            {
                yield return new Vector3(West - 1.5f, 0f, z);
                yield return new Vector3(East + 1.5f, 0f, z);
            }

            for (float x = West + 0.5f; x < East; x += 2f)
            {
                yield return new Vector3(x, 0f, South - 1.5f);
                yield return new Vector3(x, 0f, North + 2f); // behind the house
            }
        }

        /// <summary>No NavMesh outside the fence, and no path from the yard to anywhere beyond it.</summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator ThereIsNoWayOutOfTheFencedYard()
        {
            yield return null;
            Assert.That(NavMesh.SamplePosition(FirstCaseMovementTests.YardPoint, out NavMeshHit start, 0.5f, NavMesh.AllAreas), Is.True);
            var path = new NavMeshPath();
            int checkedPoints = 0;
            foreach (Vector3 p in PointsOutside())
            {
                checkedPoints++;
                if (NavMesh.SamplePosition(p, out NavMeshHit hit, 1f, NavMesh.AllAreas))
                    Assert.That(Inside(hit.position), Is.True, $"Walkable ground outside the fence at {hit.position}");
                NavMesh.CalculatePath(start.position, p, NavMesh.AllAreas, path);
                Assert.That(path.status, Is.Not.EqualTo(NavMeshPathStatus.PathComplete), $"A path leads out of the yard to {p}");
                if (path.corners.Length > 0)
                    Assert.That(Inside(path.corners[path.corners.Length - 1]), Is.True, $"A path towards {p} ends outside the fence");
            }

            Assert.That(checkedPoints, Is.GreaterThan(20));
        }

        private static bool Inside(Vector3 p) => p.x > West - 0.3f && p.x < East + 0.3f && p.z > South - 0.3f && p.z < North + 0.3f;

        /// <summary>
        /// The gate is how the investigator came in and where the case is closed (owner, PR #33): its window offers Look,
        /// "Close the case and give your account" and Step away; reaching it and looking at it record nothing and leave the yard closed.
        /// </summary>
        [UnityTest, Timeout(40000)]
        public IEnumerator TheGate_IsClosed_AndHasALook()
        {
            Interactable gate = null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == "Yard_Gate") gate = it;
            Assert.That(gate, Is.Not.Null, "No gate in the scene");
            Assert.That(_interactor.Interact(gate), Is.True);
            float deadline = Time.time + 20f;
            while (!_ui.IsPopupOpen && Time.time < deadline) yield return null;
            Assert.That(_ui.IsPopupOpen, Is.True, "Clicking the gate did nothing");
            Assert.That(_ui.PopupTitle, Is.EqualTo(gate.Definition.DisplayName));
            Assert.That(_interactor.Session.MenuIds, Is.EqualTo(new[] { "account" }), "No Look option: opening looks (owner, PR #34)");
            Assert.That(_ui.ActionLabels, Is.EqualTo(new[] { gate.Definition.FindAction("account").Label, OptionStyle.CloseLabel }));
            Assert.That(_interactor.ChooseAction(ObjectActions.LookLabel), Is.True);
            Assert.That(_ui.PopupBody, Is.EqualTo(gate.Definition.InspectText));
            Assert.That(_case.State.FoundClues, Is.Empty);
            Assert.That(Inside(_interactor.transform.position), Is.True, "The player left the yard");
        }

        // ---------- the object window (owner, PR #33: like talking to someone) ----------

        private Interactable Find(string name)
        {
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == name) return it;
            Assert.Fail($"No interactable named '{name}'");
            return null;
        }

        private IEnumerator OpenDesk()
        {
            _case.Skills.SetRank(Skill.Medicine, PlayerSkills.TrainedRank); // the desk: Look, the ledger, the inkstand and quill, [Medicine] (in the bottle's place)
            _case.Notice(_case.Definition.FindClue("stopped_clock"));        // something in the journal: the hint shows too
            Assert.That(_interactor.Interact(Find("Study_Desk")), Is.True);
            float deadline = Time.time + 20f;
            while (!_ui.IsPopupOpen && Time.time < deadline) yield return null;
            Assert.That(_ui.IsPopupOpen, Is.True);
            yield return null;
        }

        /// <summary>
        /// The window keeps its size and place whatever is shown (the desk's three lines, Look's six, the ledger's five),
        /// and its history keeps every description, newest at the bottom, as the dialogue does.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator TheObjectWindow_KeepsItsSizeAndPlace_AndItsHistory()
        {
            yield return OpenDesk();
            RectTransform window = _ui.PopupRect;
            Rect rect = window.rect;
            Vector2 position = window.anchoredPosition;
            Assert.That(window.GetComponent<ContentSizeFitter>(), Is.Null, "The window grows with its text");
            InteractableDefinition def = Find("Study_Desk").Definition;
            string deskLook = _ui.PopupBody;
            Assert.That(deskLook, Is.EqualTo(def.InspectText));

            foreach (string action in new[] { "ledger", "examine_bottle", "inkstand_quill" })
            {
                Assert.That(_interactor.ChooseAction(_interactor.Session.MenuIds.IndexOf(action)), Is.True, action);
                yield return null;
                yield return null;
                Assert.That(window.rect, Is.EqualTo(rect), $"The window changed size after \"{action}\"");
                Assert.That(window.anchoredPosition, Is.EqualTo(position), $"The window moved after \"{action}\"");
            }

            IReadOnlyList<string> lines = _ui.History.Lines;
            int desk = IndexOf(lines, deskLook), ledger = IndexOf(lines, def.FindAction("ledger").Text),
                quill = IndexOf(lines, def.FindAction("inkstand_quill").Text); // the inkstand and quill, looked at last
            Assert.That(desk, Is.GreaterThanOrEqualTo(0), "The desk's description is gone from the history");
            Assert.That(ledger, Is.GreaterThan(desk), "The ledger's description isn't after the desk's");
            Assert.That(quill, Is.GreaterThan(ledger), "The newest description isn't at the bottom");
            ConversationEntry did = _interactor.Session.ObjectLog.History("Study_Desk")
                .First(e => e.Kind == ConversationEntryKind.Choice && e.Text == ObjectActions.Label(def.FindAction("ledger")));
            Assert.That(lines, Has.Some.EqualTo(ConversationHistoryView.Render(did, false)), "What the player did isn't in the history");
            for (int i = 0; i < 3; i++) yield return null;
            Assert.That(_ui.History.IsShowingNewest, Is.True, "The history doesn't show the newest description");
        }

        private static int IndexOf(IReadOnlyList<string> lines, string start)
        {
            for (int i = 0; i < lines.Count; i++)
                if (lines[i].StartsWith(start)) return i;
            return -1;
        }

        private static readonly Vector2Int[] Sizes = { new(1280, 720), new(800, 600) };

        /// <summary>
        /// The desk's window at 1280×720 and 800×600: the window is on screen, every action button is inside it and none
        /// overlap, every label fits its button, and every text in it uses the shared size.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator TheObjectWindow_IsReadableAndOnScreen_AtSmallSizes([ValueSource(nameof(Sizes))] Vector2Int size)
        {
            yield return OpenDesk();
            Assert.That(_ui.ActionLabels.Count, Is.EqualTo(4), "Ledger, inkstand and quill, [Medicine] bottle and Step away (owner, PR #34: no Look option): " + string.Join(" | ", _ui.ActionLabels));
            Assert.That(_ui.PopupHint, Is.Not.Empty);

            // A window of the given size, without rendering (batch runs have no graphics): the canvas laid out in world
            // space as the screen-scaled canvas would be (UiStyle's reference size and match), 1 world unit = 1 pixel.
            var canvas = _ui.GetComponent<Canvas>();
            var canvasRect = (RectTransform)canvas.transform;
            float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(size.x / UiStyle.ReferenceResolution.x, 2f),
                                                   Mathf.Log(size.y / UiStyle.ReferenceResolution.y, 2f), UiStyle.MatchWidthOrHeight));
            try
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvasRect.pivot = Vector2.zero;
                canvasRect.position = Vector3.zero;
                canvasRect.rotation = Quaternion.identity;
                canvasRect.localScale = Vector3.one * scale;
                canvasRect.sizeDelta = new Vector2(size.x, size.y) / scale;
                // A scale change doesn't mark the layout dirty: rebuild it, as a real window size change would.
                foreach (Text t in canvasRect.GetComponentsInChildren<Text>()) t.SetAllDirty();
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRect);
                for (int i = 0; i < 3; i++) yield return null;
                LayoutRebuilder.ForceRebuildLayoutImmediate(_ui.PopupRect);
                Canvas.ForceUpdateCanvases();

                Rect screen = ScreenRect(canvasRect);
                Assert.That(screen.size.x, Is.EqualTo(size.x).Within(1f), "The canvas didn't take the window's size");
                Rect popup = ScreenRect(_ui.PopupRect);
                Assert.That(Contains(screen, popup), Is.True, $"{size}: the window {popup} isn't fully on screen");
                var rows = new List<Rect>();
                for (int i = 0; i < _ui.ActionButtons.Count; i++)
                {
                    Button b = _ui.ActionButtons[i];
                    Rect r = ScreenRect((RectTransform)b.transform);
                    string label = _ui.ActionLabels[i];
                    Assert.That(Contains(popup, r), Is.True, $"{size}: \"{label}\" {r} is outside the window {popup}");
                    foreach (Rect other in rows)
                        Assert.That(Shrink(r).Overlaps(Shrink(other)), Is.False, $"{size}: \"{label}\" overlaps another button");
                    rows.Add(r);

                    Text text = b.GetComponentInChildren<Text>();
                    Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f), $"{size}: \"{label}\" doesn't fit its button");
                    Assert.That(Contains(r, ScreenRect(text.rectTransform)), Is.True, $"{size}: \"{label}\" spills out of its button");
                }

                foreach (Text t in _ui.PopupRect.GetComponentsInChildren<Text>())
                    Assert.That(t.fontSize, Is.EqualTo(UiStyle.FontSize), $"'{t.name}' isn't the shared size");
            }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
        }

        // ---------- one font size everywhere (owner, PR #33) ----------

        /// <summary>
        /// Every text in the game UI (hover label, object window, dialogue, journal, debug panel, Close the case) uses the
        /// shared size the dialogue was built with, and every UI canvas scales with the screen the same way. Checked with
        /// the journal and the dialogue open, so their entries (made at runtime from templates) are counted too.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator EveryUiText_UsesTheSharedSize()
        {
            yield return OpenDesk();
            var journal = Object.FindAnyObjectByType<JournalUi>(FindObjectsInactive.Include);
            journal.Open();
            yield return null;

            int texts = 0;
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                var scaler = canvas.GetComponent<CanvasScaler>();
                Assert.That(scaler, Is.Not.Null, $"{canvas.name} has no scaler");
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize), canvas.name);
                Assert.That(scaler.referenceResolution, Is.EqualTo(UiStyle.ReferenceResolution), canvas.name);
                Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(UiStyle.MatchWidthOrHeight), canvas.name);
                foreach (Text t in canvas.GetComponentsInChildren<Text>(true))
                {
                    texts++;
                    Assert.That(t.fontSize, Is.EqualTo(UiStyle.FontSize), $"{canvas.name}/{t.transform.parent.name}/{t.name} isn't the shared size");
                    Assert.That(t.text, Does.Not.Contain("<size="), $"{t.name} changes its size in rich text");
                    Assert.That(t.font != null ? t.font.name : null, Is.EqualTo(UiStyle.FontName),
                        $"{canvas.name}/{t.transform.parent.name}/{t.name} doesn't use the UI font (owner, PR #34)");
                }
            }

            Assert.That(texts, Is.GreaterThan(30), "Suspiciously few texts; are the canvases found?");
        }

        /// <summary>The rect's corners in the world-space canvas's plane: the window's pixels.</summary>
        private static Rect ScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 min = corners[0], max = min;
            foreach (Vector3 c in corners)
            {
                min = Vector2.Min(min, c);
                max = Vector2.Max(max, c);
            }

            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static bool Contains(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 1f && inner.yMin >= outer.yMin - 1f && inner.xMax <= outer.xMax + 1f && inner.yMax <= outer.yMax + 1f;

        private static Rect Shrink(Rect r) => Rect.MinMaxRect(r.xMin + 1f, r.yMin + 1f, r.xMax - 1f, r.yMax - 1f);
    }
}
