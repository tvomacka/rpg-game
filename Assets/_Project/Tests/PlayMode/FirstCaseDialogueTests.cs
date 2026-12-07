using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>Talking to Mira and Hollen in the real FirstCase scene (M4). Presenting entries (#24) is in FirstCasePresentTests.cs.</summary>
    public partial class FirstCaseDialogueTests
    {
        private PlayerInteractor _interactor;
        private CaseRunner _case;
        private CaseDialogue _dialogue;
        private DialogueUi _ui;
        private JournalUi _journal;
        private DebugSkillToggle _debugSkills;
        private InteractionUi _interactionUi;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return FirstCaseMovementTests.LoadScene();
            FindSceneObjects();
        }

        /// <summary>The scene's objects the tests drive; again after a restart reloads the scene (M5).</summary>
        private void FindSceneObjects()
        {
            _interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            _case = Object.FindAnyObjectByType<CaseRunner>();
            _dialogue = Object.FindAnyObjectByType<CaseDialogue>();
            _ui = Object.FindAnyObjectByType<DialogueUi>(FindObjectsInactive.Include);
            _journal = Object.FindAnyObjectByType<JournalUi>(FindObjectsInactive.Include);
            _debugSkills = Object.FindAnyObjectByType<DebugSkillToggle>(FindObjectsInactive.Include);
            _interactionUi = Object.FindAnyObjectByType<InteractionUi>(FindObjectsInactive.Include);
            Assert.That(_dialogue, Is.Not.Null, "Scene has no CaseDialogue");
            Assert.That(_ui, Is.Not.Null, "Scene has no DialogueUi");
            Assert.That(_ui.IsOpen, Is.False, "The dialogue panel should start hidden");
            // Owner (PR #34): both skills start trained in the game. These tests were written from an untrained Medicine
            // and train it where they need it, so they start from there explicitly.
            Assert.That(_case.Skills.Rank(Skill.Medicine), Is.EqualTo(PlayerSkills.TrainedRank), "Medicine starts trained (owner, PR #34)");
            Assert.That(_case.Skills.Rank(Skill.ArcaneSense), Is.EqualTo(PlayerSkills.TrainedRank), "Arcane Sense starts trained");
            _case.Skills.SetRank(Skill.Medicine, 0);
        }

        [UnityTest, Timeout(45000)]
        public IEnumerator TalkingToMira_StartsHerDialogue_AndSheTurnsToThePlayerAndBack()
        {
            Interactable mira = Find("NPC_Mira");
            var facing = mira.GetComponent<NpcFacing>();
            yield return Talk("NPC_Mira");

            Assert.That(_dialogue.CurrentNode, Is.EqualTo("Mira"));
            Assert.That(_ui.IsOpen, Is.True);
            Assert.That(_ui.Speaker, Is.EqualTo("Mira"));
            Assert.That(_ui.LineText, Does.Not.Contain("has nothing to say"), "The placeholder line came up instead");
            Assert.That(_interactionUi.IsPopupOpen, Is.False, "Talking must not open the inspect popup");
            Assert.That(facing.IsFacingSomeone, Is.True, "Mira should turn to face the player");

            // Ordinary questions first: nothing is handed over in the opening, and nothing goes in the journal.
            yield return UntilOptions();
            Assert.That(_case.State.FoundClues, Is.Empty, "The greeting added a clue");
            Assert.That(_ui.OptionTexts, Has.None.Contains("heart drops"), "Asking about the drops needs the drops found first");

            yield return Choose("That's all for now");
            yield return UntilEnded();
            Assert.That(_ui.IsOpen, Is.False);
            Assert.That(facing.IsFacingSomeone, Is.False, "Mira should turn back when the talk ends");
        }

        /// <summary>
        /// Looking Hollen over shows pale dust and never names chalk. Finding the circle no longer adds a question about
        /// the dust (#24): the player presents the circle or the dust, and that is what raises it.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator HollensChalkDust_IsRaisedByPresenting_NotByAQuestionTheCircleUnlocks()
        {
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.None.Contains("chalk"), "Chalk named before the circle was found");
            yield return Choose("Look him over");
            yield return UntilOptions();
            Assert.That(_ui.Transcript, Has.None.Contains("chalk"), "Looking him over named chalk");
            Assert.That(_case.State.HasClue("chalk_dust_boots"), Is.True);
            Assert.That(_case.Definition.TopicOf("chalk_dust_boots").Title, Is.EqualTo("The dust on Hollen's boots"));
            Assert.That(_ui.OptionTexts, Has.Some.Contains("Where were you"));
            yield return Choose("That's all for now");
            yield return UntilEnded();

            _case.Notice(_case.Definition.FindClue("chalk_circle")); // as inspecting the rug does
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.None.Contains("chalk").And.None.Contains("boots"), "The circle unlocked a question again");

            yield return PresentEntry("rug");
            yield return UntilLine(() => _ui.Speaker == "Hollen" && _ui.LineText.Contains("Tailor's chalk"));
        }

        /// <summary>
        /// Owner (PR #23): the excuse can be caught by observation. Before he says "tailor's chalk" the player has
        /// seen the powder on his boots; right after it he says what tailor's chalk is. Both go in the journal; the
        /// game never says they don't match.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator HollensTailorsChalk_TheFactsToCatchItAreRightThere()
        {
            string powder = ClueFacts.Resolve("{powder}", _case.Definition);
            _case.Notice(_case.Definition.FindClue("chalk_circle"));
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            yield return PresentEntry("rug");
            yield return UntilLine(() => _ui.LineText.Contains("Tailor's chalk"));
            Assert.That(_case.State.HasClue("chalk_dust_boots"), Is.True, "Seeing the dust should note it");
            Assert.That(_ui.Transcript, Has.Some.Contains(powder), "The powder was described before the excuse");
            yield return UntilLine(() => _ui.Speaker == "Hollen" && _ui.LineText.Contains("waxy"));
            Assert.That(_ui.LineText, Does.Contain(ClueFacts.Resolve("{tailors_chalk}", _case.Definition)));
            yield return UntilOptions();

            Assert.That(_journal.LineText("chalk_dust_boots"), Does.Contain(powder));
            Assert.That(_journal.LineText("chalk_circle"), Does.Contain(powder));
            Assert.That(_journal.LineText("hollen_tailors_chalk"), Does.Contain("waxy").And.Contain("blue and yellow"));
            foreach (string line in _ui.Transcript)
                Assert.That(line, Does.Not.Match(@"\b(lie|lied|lying)\b"), "The game called it a lie");
            Assert.That(_journal.LineText("contradiction_chalk"), Does.Contain(powder).And.Contain("blue and yellow"),
                "His words and the dust, side by side");
        }

        /// <summary>
        /// Optional Arcane Sense on the dust, through the same path as every skill finding: shown as the journal has
        /// it (age from the data), recorded once, kept when the skill goes; untrained, nothing, until looked at again.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator ArcaneSenseOnTheDust_IsRecordedOnce_AndKept()
        {
            ClueDefinition boots = _case.Definition.FindClue("chalk_dust_boots");
            string finding = ClueText.Finding(boots, _case.Definition);
            Assert.That(finding, Does.StartWith("[Arcane Sense] ")
                .And.Contain(ClueFacts.RoughAge(_case.Definition.FindClue("circle_two_layers").Trace.AgeHours)));
            int found = 0, updated = 0;
            _case.State.OnClueFound += c => { if (c == boots) found++; };
            _case.State.OnClueUpdated += c => { if (c == boots) updated++; };

            _debugSkills.Toggle(Skill.ArcaneSense); // untrained: the plain look, showing only what anyone sees
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.Some.EqualTo("(Look him over.)"));
            Assert.That(_ui.OptionTexts, Has.None.Contains("[Arcane Sense]"));
            yield return Choose("Look him over");
            yield return UntilOptions();
            Assert.That(_ui.Transcript, Has.None.Contains("[Arcane Sense]"));
            Assert.That(_journal.LineText("chalk_dust_boots"), Is.EqualTo(ClueText.BaseText(boots, _case.Definition)));

            // Trained: a skill look replaces the plain look (owner, PR #34). One option, "[Arcane Sense] (Look him over.)",
            // showing what anyone sees followed by the finding.
            _debugSkills.Toggle(Skill.ArcaneSense);
            yield return Choose("That's all for now");
            yield return UntilEnded();
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.None.Contains("chalk"), "Chalk named before the circle was found");
            Assert.That(_ui.OptionTexts, Has.None.EqualTo("(Look him over.)"), "The plain look is offered next to the skill look");
            Assert.That(_ui.OptionTexts.Count(o => o.Contains("Look him over")), Is.EqualTo(1));
            yield return Choose("[Arcane Sense] (Look him over.)");
            yield return UntilLine(() => _ui.LineText == finding);
            Assert.That(_ui.Transcript.IndexOf(_ui.Transcript.Last(l => l.Contains("boots are another matter"))),
                Is.LessThan(_ui.Transcript.LastIndexOf(finding)), "The look's text, then the finding");
            string journal = _journal.LineText("chalk_dust_boots");
            Assert.That(journal, Is.EqualTo(ClueText.BaseText(boots, _case.Definition) + "\n" + finding));
            yield return UntilOptions();
            AssertAsked("[Arcane Sense]"); // used: it stays where it was, dimmed

            _debugSkills.Toggle(Skill.ArcaneSense);
            Assert.That(_journal.LineText("chalk_dust_boots"), Is.EqualTo(journal), "Lost when the skill was toggled off");
            Assert.That((found, updated), Is.EqualTo((1, 1)), "Found once, then the finding added once");
        }

        /// <summary>Hollen's alibi is in the journal with the case's times, in words.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator HollensAlibi_IsRecordedWithTheCaseTimes()
        {
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            yield return Choose("Where were you");
            yield return UntilLine(() => _ui.LineText.Contains("didn't leave until"));
            string from = ClueFacts.Resolve("{time:hall_from}", _case.Definition), until = ClueFacts.Resolve("{time:hall_until}", _case.Definition);
            Assert.That(_ui.LineText, Does.Contain(from).And.Contain(until), "The times come from the case data");
            Assert.That(_ui.LineText, Does.Not.Match(@"\d"), "Times are spoken in words");
            yield return UntilOptions();
            Assert.That(_case.State.HasClue("hollen_alibi"), Is.True);
        }

        /// <summary>
        /// Owner rule: Medicine on Mira goes through the same path as M3's skill findings. It is shown in the dialogue
        /// with the skill's name and exactly the journal's text, recorded once, and kept when the skill is gone.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator MedicineOnMira_IsShownAsTheJournalHasIt_RecordedOnce_AndKept()
        {
            ClueDefinition clue = _case.Definition.FindClue("mira_lost_time");
            string finding = ClueText.Finding(clue, _case.Definition);
            Assert.That(finding, Does.StartWith("[Medicine] "));
            int found = 0, updated = 0;
            _case.State.OnClueFound += c => { if (c == clue) found++; };
            _case.State.OnClueUpdated += c => { if (c == clue) updated++; };
            _debugSkills.Toggle(Skill.Medicine); // trained

            yield return TellLostTime();
            Assert.That(_ui.LineText, Is.EqualTo(finding), "The finding line must be exactly the journal's");
            Assert.That(_ui.Speaker, Is.Empty, "The finding is the investigator's, not Mira's");
            Assert.That(_case.State.HasFinding(clue), Is.True);
            Assert.That(_journal.LineText("mira_lost_time"), Is.EqualTo(ClueText.BaseText(clue, _case.Definition) + "\n" + finding));
            Assert.That((found, updated), Is.EqualTo((1, 0)), "One new clue with its finding, not 'new' then 'updated'");

            _debugSkills.Toggle(Skill.Medicine); // untrained again
            string journal = _journal.LineText("mira_lost_time");
            yield return UntilOptions();
            yield return Choose("That's all for now");
            yield return UntilEnded();

            yield return TellLostTime(expectFinding: true); // what was learned is still shown
            Assert.That(_ui.LineText, Is.EqualTo(finding));
            Assert.That(_journal.LineText("mira_lost_time"), Is.EqualTo(journal), "The journal changed");
            Assert.That(_case.State.FoundClues.Count(c => c == clue), Is.EqualTo(1));
            Assert.That((found, updated), Is.EqualTo((1, 0)), "Recorded again");
        }

        /// <summary>Without Medicine nothing extra is shown or written; trained later, looking her over reveals it.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutMedicine_NothingIsShown_AndLookingHerOverLaterRevealsIt()
        {
            ClueDefinition clue = _case.Definition.FindClue("mira_lost_time");
            yield return TellLostTime(expectFinding: false);
            Assert.That(_case.State.HasClue(clue), Is.True, "What she said is noted");
            Assert.That(_case.State.HasFinding(clue), Is.False);
            Assert.That(_ui.Transcript, Has.None.Contains("[Medicine]"));
            Assert.That(_journal.LineText("mira_lost_time"), Is.EqualTo(ClueText.BaseText(clue, _case.Definition)));
            Assert.That(_ui.OptionTexts, Has.None.Contains("[Medicine]"), "Medicine offered while untrained");

            _debugSkills.Toggle(Skill.Medicine);
            yield return Choose("That's all for now");
            yield return UntilEnded();
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Has.Some.StartsWith("[Medicine]"), "The skill's option shows its name");
            yield return Choose("[Medicine]");
            string finding = ClueText.Finding(clue, _case.Definition);
            yield return UntilLine(() => _ui.LineText == finding);
            Assert.That(_journal.LineText("mira_lost_time"), Is.EqualTo(ClueText.BaseText(clue, _case.Definition) + "\n" + finding));
            Assert.That(_journal.NotificationText, Does.Contain("Journal updated: " + ClueText.Title(_case.Definition.TopicOf(clue), _case.Definition)));
            yield return UntilOptions();
            AssertAsked("[Medicine]"); // used: it stays where it was, dimmed
        }

        [UnityTest, Timeout(45000)]
        public IEnumerator WhileTalking_ClicksInTheWorldDoNothing_AndEscEndsIt()
        {
            var input = Object.FindAnyObjectByType<RpgGame.Movement.ClickToMoveInput>();
            var mover = Object.FindAnyObjectByType<RpgGame.Movement.PlayerMover>();
            yield return Talk("NPC_Hollen");
            Vector3 before = mover.transform.position;
            RpgGame.Movement.ClickResolution click = input.HandleClick(new Vector2(Screen.width * 0.2f, Screen.height * 0.6f));
            Assert.That(click.Rejection, Is.EqualTo(RpgGame.Movement.ClickRejection.InConversation));
            Assert.That(_dialogue.IsRunning, Is.True, "A world click ended the conversation");
            yield return null;
            Assert.That(FirstCaseMovementTests.FlatDistance(mover.transform.position, before), Is.LessThan(0.05f));

            _interactor.CancelAndDismiss(); // what Esc and a new interaction do
            yield return UntilEnded();
            Assert.That(_ui.IsOpen, Is.False);
        }

        /// <summary>
        /// Owner (PR #23): an asked question is dimmed with an "asked" mark, still works, and stays where it was, in
        /// this conversation and the next.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator AnAskedQuestion_IsDimmed_StillWorks_AndKeepsItsPosition()
        {
            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            var menu = _ui.OptionTexts.ToList();
            Assert.That(_ui.OptionAsked, Has.All.False, "Nothing asked yet");
            Assert.That(menu.Last(), Is.EqualTo("That's all for now."), "The closing option is last");
            int where = menu.FindIndex(o => o.Contains("Where were you"));

            yield return Choose("Where were you");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Is.EqualTo(menu), "The menu moved");
            AssertAsked("Where were you");
            Assert.That(_ui.OptionAsked.Count(a => a), Is.EqualTo(1), "Only the question asked is dimmed");

            yield return Choose("Where were you"); // still clickable, still answered
            yield return UntilLine(() => _ui.LineText.Contains("guild hall"));
            yield return UntilOptions();
            yield return Choose("That's all for now");
            yield return UntilEnded();

            yield return Talk("NPC_Hollen");
            yield return UntilOptions();
            Assert.That(_ui.OptionTexts, Is.EqualTo(menu), "The menu moved between conversations");
            Assert.That(_ui.OptionAsked[where], Is.True, "Forgotten between conversations");
        }

        /// <summary>
        /// A newly unlocked option is added after the others, never by re-lighting one. Since #24 only a skill together
        /// with a clue unlocks one: Medicine with Mira once she has spoken of her lost minutes (her [Arcane Sense] option is
        /// there from the start, and the new one goes after it).
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator ANewlyUnlockedQuestion_AppearsAsANewOption_BeforeTheClosingOne()
        {
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            yield return Choose("What happened the evening");
            yield return UntilOptions();
            var before = _ui.OptionTexts.ToList();
            var askedBefore = _ui.OptionAsked.ToList();
            yield return Choose("That's all for now");
            yield return UntilEnded();

            // Noted without its skill finding (Medicine is untrained in these tests), then Medicine: looking her over is offered.
            _case.State.TryGrant(_case.Definition.FindClue("mira_lost_time"), _case.Skills);
            _case.Skills.SetRank(Skill.Medicine, PlayerSkills.TrainedRank);
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            var after = _ui.OptionTexts.ToList();
            Assert.That(after.Count, Is.EqualTo(before.Count + 1));
            Assert.That(after.Take(before.Count - 1), Is.EqualTo(before.Take(before.Count - 1)), "Known options moved");
            Assert.That(after[before.Count - 1], Does.StartWith("[Medicine]"), "The new option goes after the others");
            Assert.That(after.Last(), Is.EqualTo("That's all for now."));
            Assert.That(_ui.OptionAsked[before.Count - 1], Is.False, "A new question isn't asked");
            Assert.That(_ui.OptionAsked.Take(before.Count - 1), Is.EqualTo(askedBefore.Take(before.Count - 1)), "An asked one was re-lit");
        }

        /// <summary>
        /// Owner (PR #23): everything said with a person stays readable, rendered as shown (facts filled in, times in
        /// words), in the dialogue window across conversations and on the journal's Conversations tab. Only lines that
        /// recorded a clue carry the neutral marker, and it opens that clue in the journal.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator History_PersistsAcrossConversations_InBothPlaces_WithMarkersOnlyOnClueLines()
        {
            string bell = ClueFacts.Resolve("{time:last_bell}", _case.Definition);
            yield return TellLostTime(expectFinding: false);
            const string clueLine = "Mira: I don't remember anything in between. Not a thing.";
            yield return Choose("That's all for now");
            yield return UntilEnded();

            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            ConversationHistoryView window = _ui.History;
            Assert.That(window.Lines, Does.Contain(clueLine), "The last conversation isn't in the dialogue window");
            Assert.That(window.Lines, Has.Some.Contains(bell), "History shows the rendered time");
            Assert.That(window.Lines.Any(l => l.Contains("{") || System.Text.RegularExpressions.Regex.IsMatch(l, @"\d")), Is.False, "A template or digits in history");
            Assert.That(window.Lines, Does.Contain("· · ·"), "No break between conversations");
            Assert.That(window.Lines.Last(), Is.EqualTo("Mira: " + _ui.LineText), "The newest line isn't at the bottom");
            Assert.That(window.Lines, Does.Contain("You: You look pale. Are you well?"), "The player's questions are in the history");
            yield return null; // layout settles
            yield return null;
            Assert.That(window.Scroll.content.rect.height, Is.GreaterThan(window.Scroll.viewport.rect.height), "Too little history to check scrolling");
            Assert.That(window.IsShowingNewest, Is.True, "The newest line isn't scrolled into view");
            AssertMarkers(window, clueLine, "mira_lost_time");

            yield return Choose("That's all for now");
            yield return UntilEnded();
            _journal.ShowPerson("Mira");
            Assert.That(_journal.IsOpen, Is.True);
            Assert.That(_journal.ActiveTab, Is.EqualTo(JournalUi.Tab.Conversations));
            Assert.That(_journal.ConversationPeople, Does.Contain("Mira"));
            ConversationHistoryView tab = _journal.ConversationHistory;
            Assert.That(tab.Lines, Is.EqualTo(_dialogue.Log.History("Mira").Select(e => ConversationHistoryView.Render(e, false))));
            Assert.That(tab.Lines, Does.Contain(clueLine));
            AssertMarkers(tab, clueLine, "mira_lost_time");

            ConversationEntryView marked = tab.Entries.First(e => e.MarkerTopicIds.Count > 0);
            Assert.That(marked.ClickMarker("mira_night_before_last"), Is.True);
            Assert.That(_journal.ActiveTab, Is.EqualTo(JournalUi.Tab.Notes), "The marker should open the topic");
            Assert.That(_journal.HighlightedTopicId, Is.EqualTo("mira_night_before_last"));
            Assert.That(_journal.HighlightedLineIds, Is.EqualTo(new[] { "mira_lost_time" }), "...with the line highlighted");
            JournalEntryView topic = _journal.Entry("mira_night_before_last");
            Assert.That(topic.IsHighlighted, Is.True);
            Assert.That(topic.HighlightedLineIds, Does.Contain("mira_lost_time"));
            Assert.That(topic.Body, Does.Contain(JournalEntryView.HighlightColour), "The highlighted line isn't marked on screen");
        }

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

        // ---------- helpers ----------

        private void AssertAsked(string option)
        {
            int i = _ui.OptionTexts.ToList().FindIndex(o => o.Contains(option));
            Assert.That(i, Is.GreaterThanOrEqualTo(0), $"\"{option}\" isn't on the menu; options: {string.Join(" | ", _ui.OptionTexts)}");
            Assert.That(_ui.OptionAsked[i], Is.True, $"\"{option}\" isn't marked as asked");
            Assert.That(_ui.OptionButtons[i].interactable, Is.True, "An asked option must stay clickable");
            UnityEngine.UI.Text label = _ui.OptionButtons[i].GetComponentInChildren<UnityEngine.UI.Text>();
            Assert.That(label.text, Does.Contain(DialogueUi.AskedMark));
            UnityEngine.UI.Text fresh = _ui.OptionButtons.Select((b, n) => (b, n)).Where(x => !_ui.OptionAsked[x.n])
                .Select(x => x.b.GetComponentInChildren<UnityEngine.UI.Text>()).FirstOrDefault();
            if (fresh != null) Assert.That(label.color.grayscale, Is.LessThan(fresh.color.grayscale), "Asked isn't dimmer than new");
        }

        /// <summary>Exactly one entry has a marker: the line that recorded <paramref name="clueId"/>, linking to its topic and that line (#29).</summary>
        private void AssertMarkers(ConversationHistoryView view, string line, string clueId)
        {
            var marked = view.Entries.Select((e, i) => (e, i)).Where(x => x.e.MarkerTopicIds.Count > 0).ToList();
            Assert.That(marked.Count, Is.EqualTo(1), "Markers on lines that recorded nothing: " + string.Join(" | ", marked.Select(x => view.Lines[x.i])));
            Assert.That(view.Lines[marked[0].i], Is.EqualTo(line));
            Assert.That(marked[0].e.MarkerTopicIds, Is.EqualTo(new[] { _case.Definition.TopicOf(clueId).Id }));
            Assert.That(marked[0].e.Notes[0].LineIds, Is.EqualTo(new[] { clueId }));
        }

        /// <summary>Asks Mira how she is and why, up to the line after her account (the finding, if there is one).</summary>
        private IEnumerator TellLostTime(bool expectFinding = true)
        {
            yield return Talk("NPC_Mira");
            yield return UntilOptions();
            yield return Choose("Are you well");
            yield return UntilOptions();
            yield return Choose("Did something happen");
            yield return UntilLine(() => _ui.LineText.StartsWith("I don't remember"));
            Assert.That(_ui.Transcript, Has.Some.Contains(ClueFacts.Resolve("{time:last_bell}", _case.Definition)), "Her times come from the case");
            _ui.Advance();
            if (expectFinding) yield return UntilLine(() => _ui.LineText.StartsWith("[Medicine]"));
            else yield return UntilOptions();
        }

        private IEnumerator Talk(string npc)
        {
            Interactable target = Find(npc);
            _interactor.CancelAndDismiss();
            yield return Until(() => !_dialogue.IsRunning, 5f, "The last conversation didn't end");
            Assert.That(_interactor.Interact(target), Is.True, $"Couldn't start walking to {npc}");
            yield return Until(() => _dialogue.IsRunning && (_ui.IsWaitingOnLine || _ui.IsWaitingOnOptions), 25f, $"Talking to {npc} never started dialogue");
        }

        /// <summary>Continues through lines until options come up.</summary>
        private IEnumerator UntilOptions()
        {
            float deadline = Time.time + 10f;
            while (!_ui.IsWaitingOnOptions)
            {
                Assert.That(Time.time, Is.LessThan(deadline), $"No options came up; last line: \"{_ui.LineText}\"");
                Assert.That(_dialogue.IsRunning, Is.True, "The conversation ended before any options");
                if (_ui.IsWaitingOnLine) _ui.Advance();
                yield return null;
            }
        }

        /// <summary>Continues through lines until one matches. Fails if options come up first.</summary>
        private IEnumerator UntilLine(Func<bool> match)
        {
            float deadline = Time.time + 10f;
            while (!(_ui.IsWaitingOnLine && match()))
            {
                Assert.That(Time.time, Is.LessThan(deadline), $"The line never came; last line: \"{_ui.LineText}\"");
                Assert.That(_ui.IsWaitingOnOptions, Is.False, $"Reached options first; transcript:\n{string.Join("\n", _ui.Transcript)}");
                if (_ui.IsWaitingOnLine) _ui.Advance();
                yield return null;
            }
        }

        private IEnumerator Choose(string text)
        {
            Assert.That(_ui.Choose(text), Is.True, $"No option with \"{text}\"; options: {string.Join(" | ", _ui.OptionTexts)}");
            yield return Until(() => !_ui.IsWaitingOnOptions, 5f, "The choice wasn't taken");
        }

        private IEnumerator UntilEnded()
        {
            float deadline = Time.time + 10f;
            while (_dialogue.IsRunning)
            {
                Assert.That(Time.time, Is.LessThan(deadline), "The conversation didn't end");
                if (_ui.IsWaitingOnLine) _ui.Advance();
                yield return null;
            }

            yield return new WaitForSeconds(1f); // let the person turn back
        }

        private static IEnumerator Until(Func<bool> condition, float seconds, string message)
        {
            float deadline = Time.time + seconds;
            while (!condition() && Time.time < deadline) yield return null;
            Assert.That(condition(), Is.True, message);
        }

        private static Interactable Find(string name)
        {
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (it.name == name) return it;
            Assert.Fail($"No interactable named '{name}' in the scene");
            return null;
        }
    }
}
