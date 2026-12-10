using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Playtest;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// #8 (M6) in the FirstCase scene: every thing a container lists has a model, the traces look different from their
    /// ordinary counterparts, the hover label is the window's title, and the journal says when nothing is left to find.
    /// A person's conversation window has the same title as their hover label, in the object window title's place and
    /// style, and it doesn't move when the conversation scrolls (#39).
    /// </summary>
    public class FirstCaseVisibleTracesTests
    {
        private string _logFolder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            PlaytestSession.ResetForTests();
            _logFolder = Path.Combine(Path.GetTempPath(), "rpg-game-traces-tests-" + System.Guid.NewGuid().ToString("N"));
            yield return FirstCaseMovementTests.LoadScene();
        }

        [TearDown]
        public void TearDown()
        {
            PlaytestSession.ResetForTests();
            if (Directory.Exists(_logFolder)) Directory.Delete(_logFolder, recursive: true);
        }

        private static IEnumerable<Interactable> AllInteractables() =>
            Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        /// <summary>The things a container lists: its actions on a surface, bar a skill way of looking at one of them.</summary>
        private static IEnumerable<ObjectAction> ListedThings(Interactable it) =>
            it.Definition == null
                ? Enumerable.Empty<ObjectAction>()
                : it.Definition.Actions.Where(a => a != null && a.AfterLook && string.IsNullOrEmpty(a.LooksAt) && !a.IsHidden);

        // ---------- item models ----------

        /// <summary>
        /// Owner rule: the art never leaks which item matters. Every thing a container lists, ordinary ones included, has a
        /// visible model, so the clue items don't stand out by being the only ones modelled.
        /// </summary>
        [Test]
        public void EveryThingAContainerLists_HasAVisibleModel()
        {
            int checkedItems = 0;
            foreach (Interactable it in AllInteractables())
            {
                ItemModel[] models = it.GetComponentsInChildren<ItemModel>(true);
                foreach (ObjectAction thing in ListedThings(it))
                {
                    ItemModel[] mine = models.Where(m => m.ItemId == thing.Id).ToArray();
                    Assert.That(mine, Is.Not.Empty, $"{it.name}: '{thing.Label}' ({thing.Id}) has no model");
                    Renderer[] renderers = mine.SelectMany(m => m.GetComponentsInChildren<Renderer>(true)).ToArray();
                    Assert.That(renderers, Is.Not.Empty, $"{it.name}: the model of '{thing.Id}' has no renderer");
                    Assert.That(renderers.All(r => r.enabled && r.sharedMaterial != null), Is.True,
                        $"{it.name}: the model of '{thing.Id}' has a hidden or unpainted part");
                    checkedItems++;
                }

                foreach (ItemModel m in models)
                    Assert.That(ListedThings(it).Any(a => a.Id == m.ItemId), Is.True,
                        $"{it.name}/{m.name}: its model is for '{m.ItemId}', which {it.name} doesn't list");
            }

            Assert.That(checkedItems, Is.GreaterThanOrEqualTo(15), "Fewer listed things than the case has: the check ran on nothing");
        }

        /// <summary>
        /// The models are about the same size, so none stands out by size either: each listed thing is at least a few
        /// centimetres across (readable at the default camera) and none is more than a few times the bottle's size.
        /// </summary>
        [Test]
        public void TheThingsOnContainers_AreOfASimilarSize()
        {
            float bottle = ModelBounds("Study_Desk", "bottle").size.magnitude;
            foreach (Interactable it in AllInteractables())
            foreach (ObjectAction thing in ListedThings(it))
            {
                if (thing.Id == "books") continue; // the row of books is part of the bookshelf's model
                float size = ModelBounds(it.name, thing.Id).size.magnitude;
                Assert.That(size, Is.GreaterThan(0.1f), $"{it.name}: '{thing.Id}' is too small to see ({size:0.00} m)");
                Assert.That(size, Is.LessThan(bottle * 5f), $"{it.name}: '{thing.Id}' is much bigger than the bottle ({size:0.00} m)");
            }
        }

        /// <summary>The traces show: the back sill's herbs are painted differently from the front sill's, and so are the kitchen's.</summary>
        [Test]
        public void TheWitheredHerbs_LookDifferentFromTheHealthyOnes()
        {
            Material Paint(string container, string item) =>
                Model(container, item).GetComponentInChildren<Renderer>().sharedMaterial;

            Assert.That(Paint("Study_BackSill", "herbs"), Is.Not.SameAs(Paint("Study_FrontSill", "herbs")),
                "The withered herbs look the same as the healthy ones");
            Assert.That(Paint("Study_BackSill", "herbs").GetTexture("_BaseMap"),
                Is.Not.SameAs(Paint("Study_FrontSill", "herbs").GetTexture("_BaseMap")));
        }

        private static ItemModel Model(string container, string item)
        {
            Interactable it = AllInteractables().FirstOrDefault(i => i.name == container);
            Assert.That(it, Is.Not.Null, $"No {container}");
            ItemModel m = it.GetComponentsInChildren<ItemModel>(true).FirstOrDefault(x => x.ItemId == item);
            Assert.That(m, Is.Not.Null, $"{container} has no model for '{item}'");
            return m;
        }

        private static Bounds ModelBounds(string container, string item)
        {
            Interactable it = AllInteractables().First(i => i.name == container);
            Renderer[] rs = it.GetComponentsInChildren<ItemModel>(true).Where(m => m.ItemId == item)
                              .SelectMany(m => m.GetComponentsInChildren<Renderer>(true)).ToArray();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        // ---------- hover labels ----------

        /// <summary>
        /// #8: hovering a thing shows its neutral name, the same as its window's title, at the one text size. For each object:
        /// open its window, then hover it.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator TheHoverLabel_IsTheWindowsTitle_ForEveryObject()
        {
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var hover = Object.FindAnyObjectByType<InteractionHover>();
            var ui = Object.FindAnyObjectByType<InteractionUi>(FindObjectsInactive.Include);
            hover.enabled = false; // the test's pointer, not the (absent) mouse
            Assert.That(ui.HoverText.fontSize, Is.EqualTo(UiStyle.FontSize), "The hover label isn't the one text size");
            Assert.That(ui.HoverText.font.name, Is.EqualTo(UiStyle.FontName));

            int count = 0;
            foreach (Interactable it in AllInteractables().Where(i => i.isActiveAndEnabled && i.Action == InteractionKind.Inspect)
                                                          .OrderBy(i => i.name).ToList())
            {
                interactor.Interact(it);
                float deadline = Time.time + 30f;
                while (!ui.IsPopupOpen && Time.time < deadline) yield return null;
                Assert.That(ui.IsPopupOpen, Is.True, $"{it.name}'s window didn't open");
                yield return new WaitForSeconds(0.5f); // the camera settles on the player

                Vector2? point = PointOver(it);
                Assert.That(point, Is.Not.Null, $"{it.name} can't be hovered from where the player stands to use it");
                Assert.That(hover.Refresh(point.Value), Is.SameAs(it));
                Assert.That(ui.IsHoverLabelVisible, Is.True, $"{it.name}: no hover label");
                Assert.That(ui.HoverLabelText, Is.EqualTo(ui.PopupTitle), $"{it.name}: the hover label isn't its window's title");
                Assert.That(ui.HoverLabelText, Is.EqualTo(it.DisplayName));
                count++;
            }

            Assert.That(count, Is.GreaterThanOrEqualTo(10));
        }

        /// <summary>
        /// People: the hover label is the name their conversation goes by (the journal's Conversations tab and the dialogue's
        /// speaker), and the label stays on screen however close to its edge they stand.
        /// </summary>
        [Test]
        public void ThePeoplesHoverLabel_IsTheirName_AndStaysOnScreen()
        {
            var ui = Object.FindAnyObjectByType<InteractionUi>(FindObjectsInactive.Include);
            foreach (Interactable it in AllInteractables().Where(i => i.Action == InteractionKind.Talk))
                Assert.That(it.DisplayName, Is.EqualTo(it.Definition.DialogueNode), $"{it.name}'s label isn't the name they talk as");

            foreach (Vector2 at in new[] { Vector2.zero, new Vector2(Screen.width, Screen.height), new Vector2(Screen.width, 0f) })
            {
                ui.ShowHover("Front windowsill", at);
                Rect r = ui.HoverLabelScreenRect;
                Assert.That(r.xMin, Is.GreaterThanOrEqualTo(-0.5f), $"At {at}: the label goes off the left edge");
                Assert.That(r.yMin, Is.GreaterThanOrEqualTo(-0.5f), $"At {at}: the label goes off the bottom");
                Assert.That(r.xMax, Is.LessThanOrEqualTo(Screen.width + 0.5f), $"At {at}: the label goes off the right edge");
                Assert.That(r.yMax, Is.LessThanOrEqualTo(Screen.height + 0.5f), $"At {at}: the label goes off the top");
            }

            ui.HideHover();
        }

        /// <summary>
        /// #39: the conversation window has a title like the object window's: the person's name, identical to their hover
        /// label, in the same place and style (the window's first line, bold, the same colour and the one text size), and it
        /// stays put while the conversation scrolls. For each person: talk to them, then hover them.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator TheConversationsTitle_IsTheHoverLabel_ForEveryPerson()
        {
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            var hover = Object.FindAnyObjectByType<InteractionHover>();
            var ui = Object.FindAnyObjectByType<InteractionUi>(FindObjectsInactive.Include);
            var talk = Object.FindAnyObjectByType<DialogueUi>(FindObjectsInactive.Include);
            var dialogue = Object.FindAnyObjectByType<CaseDialogue>();
            hover.enabled = false; // the test's pointer, not the (absent) mouse

            Text title = talk.TitleText, objects = ui.PopupTitleText;
            Assert.That(title, Is.Not.Null, "The conversation window has no title");
            Assert.That(title.fontSize, Is.EqualTo(UiStyle.FontSize).And.EqualTo(objects.fontSize), "Not the one text size");
            Assert.That(title.font, Is.SameAs(objects.font));
            Assert.That(title.fontStyle, Is.EqualTo(objects.fontStyle));
            Assert.That(title.color, Is.EqualTo(objects.color), "Not the object window title's colour");
            Assert.That(title.transform.GetSiblingIndex(), Is.EqualTo(0).And.EqualTo(objects.transform.GetSiblingIndex()),
                "The title isn't the window's first line, as the object window's is");
            Assert.That(title.GetComponentInParent<ScrollRect>(true), Is.Null, "The title is inside the scrolling history");

            int count = 0;
            foreach (Interactable it in AllInteractables().Where(i => i.isActiveAndEnabled && i.Action == InteractionKind.Talk)
                                                          .OrderBy(i => i.name).ToList())
            {
                Assert.That(interactor.Interact(it), Is.True, $"Couldn't start walking to {it.name}");
                float deadline = Time.time + 30f;
                while (!talk.IsOpen && Time.time < deadline) yield return null;
                Assert.That(talk.IsOpen, Is.True, $"The conversation with {it.name} didn't open");
                yield return new WaitForSeconds(0.5f); // the camera settles on the player

                Vector2? point = PointOver(it);
                Assert.That(point, Is.Not.Null, $"{it.name} can't be hovered from where the player stands to talk");
                Assert.That(hover.Refresh(point.Value), Is.SameAs(it));
                Assert.That(ui.IsHoverLabelVisible, Is.True, $"{it.name}: no hover label");
                Assert.That(talk.Title, Is.EqualTo(ui.HoverLabelText), $"{it.name}: the conversation's title isn't the hover label");
                Assert.That(talk.Title, Is.EqualTo(it.DisplayName));

                // Scrolling the conversation leaves the title where it is.
                Canvas.ForceUpdateCanvases();
                Vector3 before = title.rectTransform.position;
                talk.History.SetScrollOffset(0f);
                Canvas.ForceUpdateCanvases();
                talk.History.ScrollToBottom();
                Canvas.ForceUpdateCanvases();
                Assert.That(title.rectTransform.position, Is.EqualTo(before), $"{it.name}: the title moved with the scroll");

                dialogue.End();
                deadline = Time.time + 5f;
                while (talk.IsOpen && Time.time < deadline) yield return null;
                Assert.That(talk.IsOpen, Is.False);
                count++;
            }

            Assert.That(count, Is.GreaterThanOrEqualTo(2), "Fewer people than the case has: the check ran on nothing");
        }

        /// <summary>A screen point whose ray hits <paramref name="it"/> first, sampled over its colliders; null if none does.</summary>
        private static Vector2? PointOver(Interactable it)
        {
            Camera cam = Camera.main;
            foreach (Collider c in it.GetComponentsInChildren<Collider>())
            {
                Bounds b = c.bounds;
                for (int i = 0; i <= 4; i++)
                for (int j = 0; j <= 4; j++)
                for (int k = 0; k <= 2; k++)
                {
                    var p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, i / 4f), Mathf.Lerp(b.min.y, b.max.y, k / 2f),
                                        Mathf.Lerp(b.min.z, b.max.z, j / 4f));
                    Vector3 s = cam.WorldToScreenPoint(p);
                    if (s.z <= 0f) continue;
                    if (InteractionHover.InteractableUnder(cam, s, Physics.DefaultRaycastLayers, 200f) == it) return s;
                }
            }

            return null;
        }

        // ---------- nothing left to find ----------

        /// <summary>
        /// Meets every clue of the case but <paramref name="except"/>, over and over until nothing new is found (a side-by-side
        /// entry needs both its sides first, the healthy herbs something abnormal).
        /// </summary>
        private static void NoticeAll(CaseState state, PlayerSkills skills, ClueDefinition except)
        {
            for (int pass = 0; pass < 10; pass++)
            {
                int before = state.FoundClues.Count;
                foreach (ClueDefinition clue in state.Definition.Clues)
                    if (clue != except) state.Notice(clue, skills);
                if (state.FoundClues.Count == before) return;
            }
        }

        /// <summary>
        /// #8: the journal says there is nothing left to find only once every clue and finding is in it: not one step
        /// earlier, then in the notification of the event that found the last thing, at the top of the notes, and in the
        /// playtest log.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator TheNothingLeftHint_AppearsOnlyWhenEverythingIsFound()
        {
            var runner = Object.FindAnyObjectByType<CaseRunner>();
            var journal = Object.FindAnyObjectByType<JournalUi>();
            string message = runner.Definition.EverythingFoundText;
            Assert.That(message, Is.Not.Empty);
            PlaytestSession.FolderOverride = _logFolder;
            PlaytestLog log = PlaytestSession.Begin("0.0.0+test");

            ClueDefinition last = runner.Definition.FindClue("brazier_papers");
            NoticeAll(runner.State, runner.Skills, except: last);
            yield return null; // the event ends: its notification
            yield return null;
            Assert.That(runner.State.HasFoundEverything, Is.False);
            Assert.That(journal.NotificationText, Does.Not.Contain(message), "The hint showed with one thing still to find");
            journal.Open();
            Assert.That(journal.IsEverythingFoundShown, Is.False, "The journal says nothing is left with one thing still to find");
            journal.Close();

            runner.Notice(last);
            yield return null;
            yield return null;
            Assert.That(runner.State.HasFoundEverything, Is.True);
            Assert.That(journal.IsNotificationVisible, Is.True);
            Assert.That(journal.NotificationText, Does.Contain(message), "The last find doesn't say nothing is left");
            journal.Open();
            Assert.That(journal.IsEverythingFoundShown, Is.True);
            Assert.That(journal.EverythingFoundText, Is.EqualTo(message));
            Assert.That(File.ReadAllText(log.Path), Does.Contain("Nothing left to find: " + message), "Not in the playtest log");

            // Said once: a later event's notification doesn't repeat it.
            journal.Close();
            yield return null;
            Assert.That(File.ReadAllLines(log.Path).Count(l => l.Contains("Nothing left to find")), Is.EqualTo(1));
        }
    }
}
