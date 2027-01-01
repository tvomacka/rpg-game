using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Localization;
using UnityEditor;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The object window's rules (#49), without a scene: <see cref="ObjectSession"/> on the first case's own data and the
    /// game's starting skills. Opening an object looks at it, every time (decision: opening-looks, PR #34); a skill look
    /// takes the plain look's place and marks it done (decision: skill-look-replaces-plain-look, PR #34); presenting to
    /// objects is taught once; done actions are per object and per action and stay offered (decision: done-is-dimmed,
    /// PR #34); "Step away" is always last (decision: step-away-last, PR #33); every clue on a surface is reachable from its
    /// window (decision: no-pixel-hunting, PR #33). What a skill reveals is shown and written the same (owner, PR #20).
    /// The scene's wiring (clicks, buttons, the journal, the rug folding back) is in the PlayMode <c>FirstCaseClueTests</c>.
    /// </summary>
    public class ObjectSessionTests
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string SettingsPath = "Assets/_Project/Data/Interaction.asset";
        private const string SkillsPath = "Assets/_Project/Data/PlayerSkills.asset";
        private const string InteractablesFolder = "Assets/_Project/Data/Interactables";

        private CaseDefinition _case;
        private CaseState _state;
        private PlayerSkills _skills;
        private InteractionSettings _settings;
        private ObjectSession _session;
        private readonly List<string> _done = new(); // the action ids the session said were done, in order

        [SetUp]
        public void SetUp()
        {
            _case = Load<CaseDefinition>(CasePath);
            _state = new CaseState(_case);
            _skills = Load<PlayerSkillsDefinition>(SkillsPath).CreateRuntime(); // as the game starts (decision: skills-start-trained)
            _settings = Load<InteractionSettings>(SettingsPath);
            _session = new ObjectSession(_settings, _state, _skills);
            _done.Clear();
            _session.ActionDone += _done.Add;
        }

        // ---------- Opening an object looks at it; Step away is last ----------

        [Test]
        public void OpeningAnObject_LooksAtIt_EveryTime_AndOffersNoLookOption()
        {
            Open("Study_Clock");
            Assert.That(Body, Does.StartWith(Look("Study_Clock")));
            Assert.That(_state.HasClue("stopped_clock"), Is.True, "Looked at, but nothing recorded");
            Assert.That(_done, Is.EqualTo(new[] { ObjectActions.LookId }));
            Assert.That(_session.WindowLabels(), Is.EqualTo(Window("Study_Clock")), "The clock offers nothing but its look: only Step away");

            Open("Study_Clock");
            Assert.That(Body, Does.StartWith(Look("Study_Clock")), "Reopening shows the look again");
            Assert.That(_done, Is.EqualTo(new[] { ObjectActions.LookId, ObjectActions.LookId }), "Reopening didn't look again");

            Open("Study_Desk");
            Assert.That(_session.MenuIds, Has.None.EqualTo(ObjectActions.LookId));
            Assert.That(_session.MenuLabels, Has.None.EqualTo(ObjectActions.LookLabel));
        }

        /// <summary>Every object's window ends with "Step away", once, never marked done; it stays last as actions appear.</summary>
        [Test]
        public void StepAway_IsAlwaysTheLastOption_AndThereOnce()
        {
            foreach (InteractableDefinition def in Objects())
            {
                _session.Open(def.name, def.DisplayName, def);
                AssertStepAwayLast(def.name);
                foreach (string id in _session.MenuIds.ToList())
                {
                    Do(id);
                    AssertStepAwayLast($"{def.name} after {id}");
                }
            }

            Open("Study_Rug");
            Assert.That(_session.Present("rug"), Is.True);
            AssertStepAwayLast("the rug, once Lift the rug is unlocked");
        }

        private void AssertStepAwayLast(string where)
        {
            List<string> labels = _session.WindowLabels();
            Assert.That(labels.Last(), Is.EqualTo(OptionStyle.CloseLabel), $"{where}: Step away isn't last");
            Assert.That(labels.Count(l => l == OptionStyle.CloseLabel), Is.EqualTo(1), $"{where}: Step away twice");
            Assert.That(_session.WindowAsked().Count, Is.EqualTo(labels.Count), $"{where}: an option without its done mark");
            Assert.That(_session.WindowAsked().Last(), Is.False, $"{where}: Step away is marked done");
        }

        /// <summary>Closing (Step away, walking away) ends the current object: nothing is offered and nothing can be presented to it.</summary>
        [Test]
        public void Closing_EndsTheCurrentObject()
        {
            Open("Study_Clock");
            Open("Study_Rug");
            Assert.That(_session.CanPresent, Is.True);
            _session.Close();
            Assert.That(_session.HasCurrent, Is.False);
            Assert.That(_session.MenuIds, Is.Empty);
            Assert.That(_session.CanPresent, Is.False);
            Assert.That(_session.Present("wall_clock"), Is.False, "Presented to an object the player left");
            Assert.That(_session.LookAgain(), Is.False);
        }

        /// <summary>
        /// An action already done is marked done (dimmed in the window) and stays offered in its place; per object and per
        /// action: the desk's ledger being done says nothing about the side table's book.
        /// </summary>
        [Test]
        public void DoneActions_AreMarkedPerObjectAndPerAction_AndStayOffered()
        {
            Open("Study_Desk"); // looked at straight away: its things are listed
            Assert.That(Do("ledger"), Is.True);
            List<string> before = _session.WindowLabels();
            int ledger = _session.MenuIds.IndexOf("ledger"), quill = _session.MenuIds.IndexOf("inkstand_quill");
            Assert.That(_session.WindowAsked()[ledger], Is.True, "Done actions aren't marked");
            Assert.That(_session.WindowAsked()[quill], Is.False, "An action not done yet is marked");

            Assert.That(Do("ledger"), Is.True, "A done action must still work");
            Assert.That(Body, Does.StartWith(ActionText("Study_Desk", "ledger")));
            Assert.That(_session.WindowLabels(), Is.EqualTo(before), "The options moved");

            Open("Study_SideTable");
            Assert.That(_session.WindowAsked()[_session.MenuIds.IndexOf("book")], Is.False, "Done-ness leaked from the desk to the side table");
        }

        // ---------- Surfaces holding small things (owner, PR #33: no pixel-hunting) ----------

        /// <summary>
        /// The desk: its look lists what's on it and records nothing; then every thing on it is an action, the ordinary
        /// ones adding nothing to the journal, the bottle and the inkstand recording their lines. Opening it again shows the
        /// desk's look again (owner, PR #34).
        /// </summary>
        [Test]
        public void TheDesk_ListsWhatsOnIt_AndEachThingIsAnAction()
        {
            Open("Study_Desk");
            Assert.That(Body, Does.StartWith(Look("Study_Desk")), "Its look lists what's on it (checked on the data in ObjectActionsTests)");
            Assert.That(_state.FoundClues, Is.Empty, "The desk's look recorded something");
            // Owner (PR #34): the inkstand and the quill are one thing; Medicine is trained from the start, so the skill look
            // at the bottle is offered in place of the plain one; no Look option (opening looks). Four options in all.
            Assert.That(_session.WindowLabels(), Is.EqualTo(Window("Study_Desk", "ledger", "inkstand_quill", "examine_bottle")));

            Assert.That(Do("ledger"), Is.True);
            Assert.That(_state.FoundClues, Is.Empty, "The ledger added something to the journal");
            Assert.That(Body, Is.Not.Empty);

            Assert.That(Do("examine_bottle"), Is.True);
            Assert.That(_state.HasClue("heart_tonic") && _state.HasClue("drops_strength"), Is.True, "The skill look records the plain look's line too");
            Assert.That(Do("inkstand_quill"), Is.True);
            Assert.That(_state.HasClue("tarnished_inkstand"), Is.True);
            Assert.That(Body, Does.StartWith(ActionText("Study_Desk", "inkstand_quill")));

            Open("Study_Desk");
            Assert.That(Body, Does.StartWith(Look("Study_Desk")), "Reopening shows the desk's look again");
        }

        /// <summary>Every clue on a surface is reachable from its window, after the surface was looked at.</summary>
        [Test]
        public void EverySmallClueItem_IsReachableFromItsContainersWindow()
        {
            var expected = new (string Container, string Item, string Clue)[]
            {
                ("Study_Desk", "inkstand_quill", "tarnished_inkstand"),
                ("Study_Desk", "examine_bottle", "heart_tonic"), // the skill look includes the plain look
                ("Study_Desk", "examine_bottle", "drops_strength"),
                ("Study_SideTable", "hairbrush", "picked_hairbrush"),
                ("Study_BackSill", "herbs", "withered_herbs"),
                ("Study_FrontSill", "herbs", "healthy_herbs"),
                ("Kitchen_Shelf", "bread", "mouldy_shelf"),
            };
            foreach ((string container, string item, string clue) in expected)
            {
                Open(container);
                Assert.That(Do(item), Is.True, $"{container} offers no \"{item}\": {string.Join(" | ", _session.MenuIds)}");
                Assert.That(_state.HasClue(clue), Is.True, $"{container}/{item} didn't record '{clue}'");
            }
        }

        // ---------- Skill looks ----------

        /// <summary>
        /// [Medicine] on the heart drops (#30), from the desk's window: only while Medicine is trained, and then in the plain
        /// look's place instead of it (owner, PR #34), marked with its skill.
        /// </summary>
        [Test]
        public void MedicineOnTheHeartDrops_IsOfferedOnlyWhenTrained_InThePlainLooksPlace()
        {
            const string action = "examine_bottle", plain = "bottle";
            _skills.SetRank(Skill.Medicine, 0);
            Open("Study_Desk");
            Assert.That(_session.MenuIds, Has.None.EqualTo(action), "A [Medicine] action without the skill");
            Assert.That(_session.MenuIds, Does.Contain(plain), "Untrained: the plain look");
            int place = _session.MenuIds.IndexOf(plain);

            _skills.SetRank(Skill.Medicine, PlayerSkills.TrainedRank);
            Open("Study_Desk");
            Assert.That(_session.MenuIds, Has.None.EqualTo(plain), "The plain look is offered next to the skill look");
            Assert.That(_session.MenuIds.IndexOf(action), Is.EqualTo(place), "The skill look takes the plain look's place");
            Assert.That(_session.MenuLabels[place], Is.EqualTo(ClueText.SkillLine(Skill.Medicine, Def("Study_Desk").FindAction(action).Label)),
                "The skill look isn't marked with its skill");

            _skills.SetRank(Skill.Medicine, 0);
            Open("Study_Desk");
            Assert.That(_session.MenuIds, Has.None.EqualTo(action));
        }

        /// <summary>
        /// The skill look shows the plain look's text followed by its finding (never a repeat), marks the plain look done
        /// too, records the finding once as a line of "Aldric's heart", and keeps it when the skill is lost.
        /// </summary>
        [Test]
        public void ASkillLook_ShowsThePlainLookThenItsFinding_MarksThePlainLookDone_AndIsKept()
        {
            InteractableDefinition desk = Def("Study_Desk");
            Open("Study_Desk");
            Assert.That(Do("examine_bottle"), Is.True);
            Assert.That(_session.Objects.IsDone(desk, "bottle"), Is.True, "The skill look didn't mark the plain look done");

            ClueDefinition strength = _case.FindClue("drops_strength");
            string finding = ClueText.Finding(strength, _case);
            string look = ClueFacts.Resolve(desk.FindAction("bottle").Text, _case, new[] { _case.FindClue("heart_tonic") });
            Assert.That(finding, Does.StartWith(ClueText.SkillLine(Skill.Medicine, "")));
            Assert.That(Body, Does.StartWith(look).And.EndWith(finding), "The plain look's text, then the finding");
            Assert.That(look, Does.Not.Contain(ClueText.FindingText(strength, _case)), "The finding repeats the look");
            Assert.That(_case.TopicOf(strength).Id, Is.EqualTo("aldric_heart"));
            Assert.That(JournalLine("drops_strength"), Is.EqualTo(finding));

            int changes = 0;
            _state.OnClueFound += _ => changes++;
            _state.OnClueUpdated += _ => changes++;
            Assert.That(Do("examine_bottle"), Is.True, "Doing it again");
            Assert.That(changes, Is.Zero, "Recorded twice");

            _skills.SetRank(Skill.Medicine, 0);
            Assert.That(JournalLine("drops_strength"), Is.EqualTo(finding), "Lost when the skill was lost");
        }

        /// <summary>
        /// Owner rule (PR #20): what a skill reveals is shown in the window, marked with the skill, with exactly the journal's
        /// text, and written for good: losing the skill later doesn't take it back.
        /// </summary>
        [Test]
        public void ArcaneSenseOnTheClock_IsShownAndWrittenTheSame_AndStaysWhenLost()
        {
            Open("Study_Clock"); // Arcane Sense is trained from the start
            ClueDefinition clock = _case.FindClue("stopped_clock");
            string finding = ClueText.Finding(clock, _case);
            Assert.That(finding, Is.EqualTo(ClueText.SkillLine(Skill.ArcaneSense, ClueText.FindingText(clock, _case)))
                .And.Not.Contain(ClueFacts.Resolve("{time:stopped_at}", _case)),
                "The finding adds only what the skill reveals; the stop time is in the base text");
            Assert.That(Body, Does.EndWith("\n\n" + finding), "The window must show the finding");
            string journal = JournalLine("stopped_clock");
            Assert.That(journal, Is.EqualTo(ClueText.BaseText(clock, _case) + "\n" + finding), "The journal must hold exactly what the window showed");

            _skills.Toggle(Skill.ArcaneSense);
            Assert.That(JournalLine("stopped_clock"), Is.EqualTo(journal), "Losing the skill took the finding back");
            Open("Study_Clock");
            Assert.That(JournalLine("stopped_clock"), Is.EqualTo(journal), "Looking again without the skill changed the journal");
            Assert.That(Body, Does.EndWith(finding), "What was learned is still shown");
        }

        /// <summary>A failed check shows and records nothing; looking again with the skill reveals and records it.</summary>
        [Test]
        public void AFailedClockCheck_RecordsNothing_AndLookingAgainWithTheSkillRevealsIt()
        {
            ClueDefinition clock = _case.FindClue("stopped_clock");
            _skills.SetRank(Skill.ArcaneSense, 0);
            Open("Study_Clock");
            Assert.That(Body, Is.EqualTo(ClueFacts.Resolve(Def("Study_Clock").InspectText, _case, new[] { clock })), "Something extra was shown");
            Assert.That(JournalLine("stopped_clock"), Is.EqualTo(ClueText.BaseText(clock, _case)), "Something extra was recorded");

            _skills.SetRank(Skill.ArcaneSense, PlayerSkills.TrainedRank); // nothing changes until the player looks again
            Assert.That(JournalLine("stopped_clock"), Is.EqualTo(ClueText.BaseText(clock, _case)));

            Open("Study_Clock");
            string finding = ClueText.Finding(clock, _case);
            Assert.That(Body, Does.EndWith("\n\n" + finding));
            Assert.That(JournalLine("stopped_clock"), Is.EqualTo(ClueText.BaseText(clock, _case) + "\n" + finding));
            Assert.That(_state.FoundTopics().Select(t => t.Id), Is.EqualTo(new[] { "wall_clock" }), "The finding is a line of the same topic, not a second entry");
            Assert.That(ClueText.Lines(_case.FindTopic("wall_clock"), _state).Select(l => l.Kind),
                Is.EqualTo(new[] { JournalLineKind.Observation, JournalLineKind.SkillFinding }));
        }

        [Test]
        public void ArcaneSenseOnTheCircle_TheOlderLayer_FailsQuietly_ThenIsRevealedAndKept()
        {
            ClueDefinition layers = _case.FindClue("circle_two_layers");
            LiftTheRug();
            _skills.SetRank(Skill.ArcaneSense, 0);
            Open("Study_ChalkCircle");
            Assert.That(_state.HasClue(layers), Is.False, "Found the older layer without Arcane Sense");
            Assert.That(Body, Does.Not.Contain(ClueText.SkillLine(Skill.ArcaneSense, "")), "A failed check showed something");

            _skills.SetRank(Skill.ArcaneSense, PlayerSkills.TrainedRank);
            Open("Study_ChalkCircle");
            string finding = ClueText.Finding(layers, _case);
            Assert.That(finding, Does.StartWith(ClueText.SkillLine(Skill.ArcaneSense, "")).And.Not.Contain("{"));
            Assert.That(Body, Does.EndWith("\n\n" + finding));
            Assert.That(JournalLine("circle_two_layers"), Is.EqualTo(finding), "Journal differs from the window");

            _skills.SetRank(Skill.ArcaneSense, 0);
            Assert.That(JournalLine("circle_two_layers"), Is.EqualTo(finding), "Lost when the skill was lost");
        }

        // ---------- The rug and presenting to objects (#30) ----------

        /// <summary>
        /// Looking at the rug records "The rug" (askew, powder at its edge, the same powder wording as the circle) and
        /// reveals nothing: "Lift the rug" is offered only once presenting unlocks it.
        /// </summary>
        [Test]
        public void LookingAtTheRug_RecordsTheRug_ButRevealsNothing()
        {
            Open("Study_Rug");
            Assert.That(_state.HasClue("chalk_circle"), Is.False);
            Assert.That(_state.HasClue("rug_askew"), Is.True);
            string powder = ClueFacts.Resolve("{powder}", _case);
            Assert.That(Body, Does.StartWith(Look("Study_Rug")).And.Contain(powder));
            Assert.That(JournalLine("rug_askew"), Does.Contain(powder), "The rug's line uses the same powder fact");
            Assert.That(_session.MenuIds, Is.Empty, "Lift the rug is there before anything was presented");
        }

        /// <summary>#43: a text kept in a data asset shows in the game's language; its English stays in the asset.</summary>
        [Test]
        public void TheNeutralLine_IsShownInTheGamesLanguage()
        {
            Open("Study_Clock");
            Open("Study_Rug");
            Language czech = Languages.All.First(l => l.Code == "cs");
            Languages.Use(czech, null);
            try
            {
                Assert.That(_session.Present("wall_clock"), Is.True);
                Assert.That(Body, Is.EqualTo(czech.Find("Interaction.NothingComesOfIt", default)));
            }
            finally
            {
                Languages.Use(Languages.Source, null);
            }
        }

        /// <summary>Presenting something irrelevant to the rug: the neutral line, nothing unlocked, nothing recorded, no cost.</summary>
        [Test]
        public void PresentingSomethingIrrelevantToTheRug_GivesTheNeutralLine_AndUnlocksNothing()
        {
            Open("Study_Clock");
            Open("Study_Rug");
            int found = _state.FoundClues.Count;

            Assert.That(_session.CanPresent, Is.True, "Nothing can be presented to an open object");
            Assert.That(_session.Present("wall_clock"), Is.True);
            Assert.That(Body, Is.EqualTo(_settings.NothingComesOfIt));
            Assert.That(_session.MenuIds, Is.Empty, "An irrelevant topic unlocked something");
            Assert.That(Do("lift"), Is.False);
            Assert.That(_done, Has.None.EqualTo("lift"));
            Assert.That(_state.FoundClues.Count, Is.EqualTo(found), "Presenting to an object recorded something");
            Assert.That(_session.Present("aldric_heart"), Is.False, "A topic not in the journal was presented");
        }

        /// <summary>Presenting "The dust on Hollen's boots" to the rug unlocks "Lift the rug" too (#30).</summary>
        [Test]
        public void PresentingTheDustOnHollensBootsToTheRug_UnlocksLiftTheRug()
        {
            _state.Notice(_case.FindClue("chalk_dust_boots"), _skills); // as if Hollen had been looked over
            Open("Study_Rug");
            Assert.That(_session.Present("dust_boots"), Is.True);
            ObjectAction lift = Def("Study_Rug").FindAction("lift");
            Assert.That(Body, Is.EqualTo(ClueFacts.Resolve(lift.UnlockText, _case, lift.Clues)), "Not the rug's unlock line");
            Assert.That(_session.MenuIds, Is.EqualTo(new[] { "lift" }));
            Assert.That(_session.IsPresented("dust_boots"), Is.True, "Not marked presented to the rug");
            Assert.That(Do("lift"), Is.True);
            Assert.That(_done.Last(), Is.EqualTo("lift"), "The rug wasn't told it was lifted");
            Assert.That(_state.HasClue("chalk_circle"), Is.True);
        }

        /// <summary>Lift the rug is done once; the rug's look then follows its state: folded back, not askew (PR #33).</summary>
        [Test]
        public void AfterLiftingTheRug_ItsLookFollowsItsState_AndItCantBeLiftedAgain()
        {
            LiftTheRug();
            Assert.That(_session.MenuIds, Is.Empty, "The rug can be lifted only once");

            Assert.That(_session.LookAgain(), Is.True);
            ObjectAction lifted = Def("Study_Rug").FindAction("lift");
            Assert.That(Body, Does.StartWith(ClueFacts.Resolve(lifted.LookTextAfter, _case, Def("Study_Rug").Clues))
                .And.Not.Contain(Look("Study_Rug")));
            Assert.That(Body, Does.Contain(ClueFacts.Resolve("{powder}", _case)));
            Assert.That(ClueText.Lines(_case.FindTopic("rug"), _state).Select(l => l.Id), Is.EqualTo(new[] { "rug_askew", "chalk_circle" }),
                "The circle's lines join \"The rug\"");
        }

        /// <summary>
        /// Presenting to objects is taught once (#30), the first time it's possible (an object's window opens with something
        /// in the journal), in the investigator's own words, never naming the rug.
        /// </summary>
        [Test]
        public void PresentingToObjects_IsTaughtOnce_TheFirstTimeItIsPossible()
        {
            Open("Study_Clock");
            Assert.That(Hint, Is.Empty, "Taught while the journal was empty");
            Open("Study_Desk");
            Assert.That(Hint, Is.EqualTo(_settings.PresentHint), "Not taught the first time it was possible");
            Assert.That(Hint, Does.Not.Contain(Def("Study_Rug").DisplayName).IgnoreCase);
            Open("Study_Clock");
            Assert.That(Hint, Is.Empty, "Taught twice");
        }

        // ---------- helpers: the game's own data and texts (rule T4: no English typed in the tests) ----------

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, $"No {typeof(T).Name} at {path}");
            return asset;
        }

        private static InteractableDefinition Def(string name) => Load<InteractableDefinition>($"{InteractablesFolder}/{name}.asset");

        /// <summary>Every object's data (people are talked to, not opened).</summary>
        private static IEnumerable<InteractableDefinition> Objects() =>
            AssetDatabase.FindAssets("t:InteractableDefinition", new[] { InteractablesFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<InteractableDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(d => d.Action == InteractionKind.Inspect);

        /// <summary>Opens <paramref name="name"/>'s window, as arriving at it in the scene does (its scene name is the key).</summary>
        private void Open(string name)
        {
            InteractableDefinition def = Def(name);
            _session.Open(name, def.DisplayName, def);
        }

        /// <summary>Does the current object's action <paramref name="id"/>, as its button does.</summary>
        private bool Do(string id) => _session.Choose(_session.MenuIds.IndexOf(id));

        /// <summary>Look at the rug, present "The rug" to it, lift it.</summary>
        private void LiftTheRug()
        {
            Open("Study_Rug");
            Assert.That(_session.Present("rug"), Is.True, "Couldn't present the rug to itself");
            Assert.That(Do("lift"), Is.True);
        }

        /// <summary>The newest description of this visit, as the window shows it (<see cref="InteractionUi.PopupBody"/>).</summary>
        private string Body => ThisVisit().LastOrDefault(e => e.Kind == ConversationEntryKind.Line && e.Id != InteractionUi.HintId)?.Text ?? string.Empty;

        /// <summary>The hint shown in this visit; empty if none.</summary>
        private string Hint => ThisVisit().LastOrDefault(e => e.Id == InteractionUi.HintId)?.Text ?? string.Empty;

        private IEnumerable<ConversationEntry> ThisVisit() =>
            _session.History.Reverse().TakeWhile(e => e.Kind != ConversationEntryKind.Break).Reverse();

        /// <summary>The window's options for these actions of <paramref name="obj"/>, labelled from its data, then "Step away".</summary>
        private static string[] Window(string obj, params string[] actionIds) =>
            actionIds.Select(id => ObjectActions.Label(Def(obj).FindAction(id))).Append(OptionStyle.CloseLabel).ToArray();

        /// <summary>What looking at <paramref name="obj"/> shows first: its look text with its facts filled in.</summary>
        private string Look(string obj) => ClueFacts.Resolve(Def(obj).InspectText, _case, Def(obj).Clues);

        /// <summary>What doing <paramref name="obj"/>'s action <paramref name="actionId"/> shows first.</summary>
        private string ActionText(string obj, string actionId)
        {
            ObjectAction a = Def(obj).FindAction(actionId);
            return ClueFacts.Resolve(a.Text, _case, a.Clues);
        }

        /// <summary>The clue's line as the journal shows it: its text, then its skill finding if recorded (<see cref="ClueText.Lines"/>).</summary>
        private string JournalLine(string clueId)
        {
            List<string> texts = ClueText.Lines(_case.TopicOf(_case.FindClue(clueId)), _state)
                .Where(l => l.ClueId == clueId).Select(l => l.Text).ToList();
            return texts.Count == 0 ? null : string.Join("\n", texts);
        }
    }
}
