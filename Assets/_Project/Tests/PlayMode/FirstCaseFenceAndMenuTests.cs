using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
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
    /// own), and the action menu stays readable and on screen at small window sizes.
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

        /// <summary>The gate is how the investigator came in: closed, with a Look in their own voice. Nothing recorded.</summary>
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
            Assert.That(_ui.PopupTitle, Is.EqualTo("Gate"));
            Assert.That(_ui.PopupBody, Is.EqualTo("The lane back to town. Not until this is settled."));
            Assert.That(_interactor.IsMenuShown, Is.False);
            Assert.That(_case.State.FoundClues, Is.Empty);
            Assert.That(Inside(_interactor.transform.position), Is.True, "The player left the yard");
        }

        // ---------- the action menu at small window sizes ----------

        private static readonly Vector2Int[] Sizes = { new(1280, 720), new(800, 600) };

        /// <summary>
        /// The desk's menu, the longest (Look, six things, [Medicine]), with the one-time hint showing: every button is
        /// on screen and in the list's visible part, no two overlap, and each label fits its button.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator TheActionMenu_IsReadableAndOnScreen_AtSmallSizes([ValueSource(nameof(Sizes))] Vector2Int size)
        {
            _case.Skills.SetRank(Skill.Medicine, PlayerSkills.TrainedRank);
            _case.Notice(_case.Definition.FindClue("stopped_clock")); // something in the journal: the hint shows too
            Interactable desk = null;
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == "Study_Desk") desk = it;
            Assert.That(_interactor.Interact(desk), Is.True);
            float deadline = Time.time + 20f;
            while (!_ui.IsPopupOpen && Time.time < deadline) yield return null;
            Assert.That(_ui.ActionLabels.Count, Is.EqualTo(8), "Look, six things and [Medicine]: " + string.Join(" | ", _ui.ActionLabels));
            Assert.That(_ui.PopupHint, Is.Not.Empty);

            // A window of the given size, without rendering (batch runs have no graphics): the canvas laid out in world
            // space at exactly that size, 1 unit = 1 pixel, as the constant-pixel-size screen canvas is.
            var canvas = _ui.GetComponent<Canvas>();
            var canvasRect = (RectTransform)canvas.transform;
            try
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvasRect.localScale = Vector3.one;
                canvasRect.position = Vector3.zero;
                canvasRect.rotation = Quaternion.identity;
                canvasRect.sizeDelta = size;
                for (int i = 0; i < 3; i++) yield return null;
                _ui.FitToScreen();
                Canvas.ForceUpdateCanvases();
                yield return null;
                _ui.FitToScreen();
                Canvas.ForceUpdateCanvases();

                Rect screen = ScreenRect(canvasRect);
                Assert.That(screen.size, Is.EqualTo((Vector2)size), "The canvas didn't take the window's size");
                Rect popup = ScreenRect(_ui.PopupRect);
                Assert.That(Contains(screen, popup), Is.True, $"{size}: the popup {popup} isn't fully on screen");
                Rect viewport = ScreenRect(_ui.ActionViewport);
                var rows = new List<Rect>();
                for (int i = 0; i < _ui.ActionButtons.Count; i++)
                {
                    Button b = _ui.ActionButtons[i];
                    Rect r = ScreenRect((RectTransform)b.transform);
                    string label = _ui.ActionLabels[i];
                    Assert.That(Contains(screen, r), Is.True, $"{size}: \"{label}\" {r} is off screen");
                    Assert.That(Contains(viewport, r), Is.True, $"{size}: \"{label}\" {r} is scrolled out of the list {viewport}");
                    foreach (Rect other in rows)
                        Assert.That(Shrink(r).Overlaps(Shrink(other)), Is.False, $"{size}: \"{label}\" overlaps another button");
                    rows.Add(r);

                    Text text = b.GetComponentInChildren<Text>();
                    Assert.That(text.fontSize, Is.GreaterThanOrEqualTo(16), "Too small to read");
                    Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f), $"{size}: \"{label}\" doesn't fit its button");
                    Assert.That(Contains(r, ScreenRect(text.rectTransform)), Is.True, $"{size}: \"{label}\" spills out of its button");
                }
            }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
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
