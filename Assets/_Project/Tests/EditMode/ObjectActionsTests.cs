using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEditor;
using UnityEngine;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// Object actions and presenting to objects (#30), without a scene: the rules of <see cref="ObjectActions"/>, and the
    /// first case's objects' data (the rug, the heart drops). Hidden actions unlock only through their topics, skill actions
    /// show only while trained, a skill look replaces the plain look (decision: skill-look-replaces-plain-look, PR #34),
    /// the rug's circle is reachable only by "Lift the rug", and surfaces with small things are containers (decisions:
    /// no-pixel-hunting, PR #33; four-per-container, PR #34).
    /// </summary>
    public class ObjectActionsTests
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string InteractablesFolder = "Assets/_Project/Data/Interactables";

        private readonly List<Object> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private InteractableDefinition Def(params ObjectAction[] actions)
        {
            var d = ScriptableObject.CreateInstance<InteractableDefinition>();
            d.DisplayName = "Thing";
            d.Actions = actions.ToList();
            _created.Add(d);
            return d;
        }

        private static ObjectAction Hidden(string id, params string[] topics) =>
            new() { Id = id, Label = id, Text = "Done.", UnlockText = "Unlocked.", UnlockedBy = topics.ToList() };

        // ---------- the rules ----------

        [Test]
        public void AHiddenAction_IsNotOffered_UntilAPresentedTopicUnlocksIt_ThenForGood()
        {
            var objects = new ObjectActions();
            InteractableDefinition d = Def(Hidden("lift", "rug", "dust_boots"));
            Assert.That(objects.Available(d, new PlayerSkills()), Is.Empty);

            Assert.That(objects.Present(d, "wall_clock", out ObjectAction none), Is.EqualTo(ObjectPresentOutcome.Nothing));
            Assert.That(none, Is.Null);
            Assert.That(objects.Available(d, new PlayerSkills()), Is.Empty, "An irrelevant topic unlocked something");

            Assert.That(objects.Present(d, "dust_boots", out ObjectAction lift), Is.EqualTo(ObjectPresentOutcome.Unlocked));
            Assert.That(lift.Id, Is.EqualTo("lift"));
            Assert.That(objects.Available(d, new PlayerSkills()).Select(a => a.Id), Is.EqualTo(new[] { "lift" }));
            Assert.That(objects.Present(d, "rug", out _), Is.EqualTo(ObjectPresentOutcome.AlreadyUnlocked));
            Assert.That(objects.IsPresented(d, "wall_clock") && objects.IsPresented(d, "dust_boots"), Is.True, "(shown) marks");
        }

        [Test]
        public void UnlockingIsPerObject()
        {
            var objects = new ObjectActions();
            InteractableDefinition a = Def(Hidden("lift", "rug")), b = Def(Hidden("lift", "rug"));
            objects.Present(a, "rug", out _);
            Assert.That(objects.Available(b, new PlayerSkills()), Is.Empty);
            Assert.That(objects.IsPresented(b, "rug"), Is.False);
        }

        [Test]
        public void ASkillAction_IsOfferedOnlyWhileTheSkillPasses_AndIsMarkedWithIt()
        {
            var objects = new ObjectActions();
            var examine = new ObjectAction { Id = "examine", Label = "Examine the drops", Skill = new SkillCheck(Skill.Medicine) };
            InteractableDefinition d = Def(examine);
            var skills = new PlayerSkills(arcaneSense: 1, medicine: 0);
            Assert.That(objects.Available(d, skills), Is.Empty);
            skills.Toggle(Skill.Medicine);
            Assert.That(objects.Available(d, skills), Is.EqualTo(new[] { examine }));
            Assert.That(ObjectActions.Label(examine), Is.EqualTo(ClueText.SkillLine(Skill.Medicine, examine.Label)));
        }

        [Test]
        public void AOnceOnlyAction_IsGoneOnceDone()
        {
            var objects = new ObjectActions();
            ObjectAction lift = Hidden("lift", "rug");
            lift.Once = true;
            InteractableDefinition d = Def(lift);
            objects.Present(d, "rug", out _);
            objects.MarkDone(d, "lift");
            Assert.That(objects.Available(d, new PlayerSkills()), Is.Empty);
        }

        [Test]
        public void Look_FollowsTheObjectsState_OnceAnActionThatChangesItIsDone()
        {
            var objects = new ObjectActions();
            ObjectAction lift = Hidden("lift", "rug");
            lift.LookTextAfter = "Rolled back.";
            InteractableDefinition d = Def(lift, new ObjectAction { Id = "other", Label = "Other", Text = "x" });
            d.InspectText = "Lying flat.";
            Assert.That(objects.LookText(d), Is.EqualTo("Lying flat."));
            objects.MarkDone(d, "other");
            Assert.That(objects.LookText(d), Is.EqualTo("Lying flat."), "An action without its own Look text changed Look");
            objects.MarkDone(d, "lift");
            Assert.That(objects.LookText(d), Is.EqualTo("Rolled back."));
            Assert.That(new ObjectActions().LookText(d), Is.EqualTo("Lying flat."), "Per case: a new case starts unlifted");
        }

        [Test]
        public void AThingOnASurface_IsOfferedOnlyOnceTheSurfaceWasLookedAt()
        {
            var objects = new ObjectActions();
            var quill = new ObjectAction { Id = "quill", Label = "Look at the quill", Text = "A quill.", AfterLook = true };
            InteractableDefinition d = Def(quill);
            Assert.That(objects.Available(d, new PlayerSkills()), Is.Empty);
            objects.MarkDone(d, ObjectActions.LookId);
            Assert.That(objects.Available(d, new PlayerSkills()), Is.EqualTo(new[] { quill }));
        }

        /// <summary>
        /// Owner (PR #33): no pixel-hunting. Surfaces holding small things are containers: their Look lists what's on them
        /// and records nothing, every clue on them is a thing in their menu, and there are ordinary things too, which
        /// record nothing. Names don't single out the clue ("Desk", not "Desk with ledger").
        /// </summary>
        [Test]
        public void SurfacesWithSmallThings_AreContainers_WithOrdinaryThingsToo()
        {
            var containers = new Dictionary<string, string>
            {
                ["Study_Desk"] = "Desk", ["Study_SideTable"] = "Side table", ["Kitchen_Shelf"] = "Kitchen shelf",
                ["Study_BackSill"] = "Back windowsill", ["Study_FrontSill"] = "Front windowsill",
            };
            foreach (InteractableDefinition d in Definitions().Where(x => containers.ContainsKey(x.name)))
            {
                Assert.That(d.DisplayName, Is.EqualTo(containers[d.name]), d.name);
                Assert.That(d.Clues, Is.Empty, $"{d.name}'s Look records something");
                List<ObjectAction> things = d.Actions.Where(a => a.AfterLook).ToList();
                Assert.That(things.Count(a => a.Clues.Length > 0), Is.GreaterThanOrEqualTo(1), $"{d.name} holds no clue");
                Assert.That(things.Count(a => a.Clues.Length == 0), Is.GreaterThanOrEqualTo(1), $"{d.name} holds nothing ordinary");
                foreach (ObjectAction a in things.Where(a => !a.Skill.HasCheck))
                {
                    Assert.That(a.Label, Does.StartWith("Look at the "), $"{d.name}/{a.Id}");
                    string thing = a.Label.Substring("Look at the ".Length).Split(' ').Last();
                    Assert.That(d.InspectText, Does.Contain(thing), $"{d.name}'s Look doesn't list the {thing}");
                }

                containers.Remove(d.name);
            }

            Assert.That(containers.Keys, Is.Empty, "Missing containers");
        }

        [Test]
        public void PresentingToObjects_IsTaughtOnce_OnlyOncePossible()
        {
            var objects = new ObjectActions();
            Assert.That(objects.TryShowPresentHint(journalHasSomething: false), Is.False, "Nothing to present yet");
            Assert.That(objects.TryShowPresentHint(journalHasSomething: true), Is.True);
            Assert.That(objects.TryShowPresentHint(journalHasSomething: true), Is.False, "Taught twice");
        }

        // ---------- the first case's objects ----------

        private static CaseDefinition Case => AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);

        private static IEnumerable<InteractableDefinition> Definitions() =>
            AssetDatabase.FindAssets("t:InteractableDefinition", new[] { InteractablesFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<InteractableDefinition>(AssetDatabase.GUIDToAssetPath(g)));

        /// <summary>Every action is well formed: unique id and a label, clues of the case, unlocking topics that exist, facts that resolve.</summary>
        [Test]
        public void EveryObjectAction_IsValidCaseData()
        {
            CaseDefinition c = Case;
            int actions = 0;
            foreach (InteractableDefinition d in Definitions())
            {
                Assert.That(d.Actions.Select(a => a.Id), Is.Unique, d.name);
                foreach (ObjectAction a in d.Actions)
                {
                    actions++;
                    string who = $"{d.name}/{a.Id}";
                    Assert.That(a.Id, Is.Not.Empty.And.Not.EqualTo(ObjectActions.LookId), who);
                    Assert.That(a.Label, Is.Not.Empty, who);
                    if (ObjectActions.IsSkillLook(a)) Assert.That(d.FindAction(a.LooksAt), Is.Not.Null, $"{who}: looks at no action '{a.LooksAt}'"); // its text is the plain look's
                    else Assert.That(a.Text, Is.Not.Empty, who);
                    foreach (ClueDefinition clue in a.Clues) Assert.That(c.Clues, Does.Contain(clue), who);
                    foreach (string topic in a.UnlockedBy) Assert.That(c.FindTopic(topic), Is.Not.Null, $"{who}: no topic '{topic}'");
                    if (a.IsHidden) Assert.That(a.UnlockText, Is.Not.Empty, $"{who}: unlocked with no line");
                    foreach (string t in new[] { a.Text, a.UnlockText })
                        Assert.That(CaseValidation.Unresolved(ClueFacts.Resolve(t, c, a.Clues)), Is.Null, who);
                }
            }

            Assert.That(actions, Is.GreaterThanOrEqualTo(2));
        }

        /// <summary>
        /// The rug (owner, #30): looking records "The rug" (askew, the powder from the same fact as the boots and the
        /// circle); "Lift the rug" is hidden, unlocked only by "The rug" or "The dust on Hollen's boots", and is the only
        /// thing that grants the chalk circle besides the circle itself (which is hidden under it).
        /// </summary>
        [Test]
        public void TheRug_LookRecordsTheRug_AndOnlyLiftingItFindsTheCircle()
        {
            CaseDefinition c = Case;
            InteractableDefinition rug = Definitions().Single(d => d.name == "Study_Rug");
            Assert.That(rug.Clues.Select(x => x.Id), Is.EqualTo(new[] { "rug_askew" }), "Look must not find the circle");
            Assert.That(rug.InspectText, Does.Contain("askew").And.Contain("{powder}"));
            Assert.That(c.FindClue("rug_askew").Text, Does.Contain("{powder}"));
            Assert.That(c.TopicOf("rug_askew").Id, Is.EqualTo("rug"));

            ObjectAction lift = rug.FindAction("lift");
            Assert.That(lift, Is.Not.Null);
            Assert.That(lift.Label, Is.EqualTo("Lift the rug"));
            Assert.That(lift.UnlockedBy, Is.EquivalentTo(new[] { "rug", "dust_boots" }));
            Assert.That(lift.Clues.Select(x => x.Id), Is.EqualTo(new[] { "chalk_circle" }));
            Assert.That(lift.Skill.HasCheck, Is.False);

            // Once lifted, Look describes the rug as it is now: folded back, the circle beneath. Observation only, the
            // powder from the shared fact.
            Assert.That(lift.LookTextAfter, Does.Contain("{powder}").And.Contain("folded back").And.Not.Contain("askew"));
            Assert.That(CaseValidation.Unresolved(ClueFacts.Resolve(lift.LookTextAfter, c, rug.Clues)), Is.Null);
            Assert.That(lift.LookTextAfter, Does.Not.Match(@"(?i)\b(trigger\w*|ritual|working|spell|magic\w*|someone|hidden|hid|must|because)\b"),
                "The lifted rug's Look text concludes something");

            foreach (InteractableDefinition d in Definitions())
            {
                if (d.name == "Study_ChalkCircle") continue; // only reachable once the rug is lifted
                Assert.That(d.Clues.Select(x => x.Id), Has.None.EqualTo("chalk_circle"), $"Looking at {d.name} finds the circle");
                foreach (ObjectAction a in d.Actions)
                    if (!(d == rug && a == lift))
                        Assert.That(a.Clues.Select(x => x.Id), Has.None.EqualTo("chalk_circle"), $"{d.name}/{a.Id} finds the circle");
            }
        }

        /// <summary>
        /// [Medicine] on the heart drops: a skill action of the desk (the bottle is no object of its own since PR #33),
        /// whose finding is a line of "Aldric's heart".
        /// </summary>
        [Test]
        public void MedicineOnTheHeartDrops_IsASkillActionOfTheDesk_InAldricsHeart()
        {
            CaseDefinition c = Case;
            Assert.That(Definitions().Any(d => d.name == "Study_HeartDrops"), Is.False, "The bottle is still an object of its own");
            InteractableDefinition desk = Definitions().Single(d => d.name == "Study_Desk");
            ObjectAction examine = desk.FindAction("examine_bottle");
            Assert.That(examine.Skill.HasCheck && examine.Skill.Skill == Skill.Medicine, Is.True);
            Assert.That(examine.IsHidden, Is.False);
            Assert.That(examine.LooksAt, Is.EqualTo("bottle"), "It is the skill way of looking at the bottle (owner, PR #34)");
            ClueDefinition strength = examine.Clues.Single();
            Assert.That(strength.Id, Is.EqualTo("drops_strength"));
            Assert.That(strength.FoundOnlyIfCheckPasses && strength.Check.Skill == Skill.Medicine, Is.True);
            Assert.That(c.TopicOf(strength).Id, Is.EqualTo("aldric_heart"));
            Assert.That(ClueText.Finding(strength, c), Does.StartWith(ClueText.SkillLine(Skill.Medicine, "")).And.Contain("nightly dose"));
        }

        /// <summary>
        /// Owner (PR #33): the ordinary things on the desk, close to the circle, show the draw (rule 8: dead organic matter
        /// dries out), as observations only; ordinary things away from it (the front windowsill, the side table) are normal.
        /// None of them records anything.
        /// </summary>
        [Test]
        public void OrdinaryThingsNearTheCircle_ShowTheDraw_ThoseAwayFromItDont()
        {
            var draw = new System.Text.RegularExpressions.Regex(@"(?i)\b(dry|dried|brittle|cracked|crumbl\w*|stiff)\b");
            var meaning = new System.Text.RegularExpressions.Regex(@"(?i)\b(draw|trace|magic\w*|working|circle|because|must)\b");
            // The desk, and the bookshelf just above it (owner, PR #34: the letters and the candle moved there).
            foreach ((string name, string id) in new[] { ("Study_Desk", "ledger"),
                         ("Study_Bookshelf", "books"), ("Study_Bookshelf", "letters"), ("Study_Bookshelf", "candle") })
            {
                ObjectAction a = Definitions().Single(d => d.name == name).FindAction(id);
                Assert.That(a, Is.Not.Null, $"{name} has no '{id}'");
                Assert.That(a.Clues, Is.Empty, $"{name}/{id} records something");
                Assert.That(a.Text, Does.Match(draw.ToString()), $"{name}/{id} doesn't show the draw");
                Assert.That(meaning.IsMatch(a.Text), Is.False, $"{name}/{id} hints at what it means");
            }

            foreach (string name in new[] { "Study_FrontSill", "Study_SideTable" })
                foreach (ObjectAction a in Definitions().Single(d => d.name == name).Actions.Where(x => x.Clues.Length == 0))
                    Assert.That(draw.IsMatch(a.Text), Is.False, $"{name}/{a.Id} shows the draw, though it is away from the circle");
        }

        /// <summary>
        /// Owner (PR #34): a skill look replaces the plain look. Every object action with a skill check is a way of looking
        /// at a thing the object already offers a plain look at; while the skill passes only the skill one is offered, in
        /// the plain one's place, and its result is the plain look's text and clues followed by its own (the finding).
        /// </summary>
        [Test]
        public void ASkillLook_ReplacesThePlainLook_AndShowsItFollowedByTheFinding()
        {
            int skillLooks = 0;
            foreach (InteractableDefinition d in Definitions())
                foreach (ObjectAction a in d.Actions.Where(x => x.Skill.HasCheck))
                {
                    skillLooks++;
                    ObjectAction plain = d.FindAction(a.LooksAt);
                    Assert.That(plain, Is.Not.Null, $"{d.name}/{a.Id} is a skill action that isn't a way of looking at anything");
                    Assert.That(plain.Skill.HasCheck, Is.False, $"{d.name}/{a.Id} replaces another skill action");
                    Assert.That(string.IsNullOrEmpty(a.Text), Is.True, $"{d.name}/{a.Id} has a text of its own: its result is the plain look's text");

                    var actions = new ObjectActions();
                    actions.MarkDone(d, ObjectActions.LookId);
                    List<ObjectAction> trained = actions.Available(d, new PlayerSkills(PlayerSkills.TrainedRank, PlayerSkills.TrainedRank));
                    List<ObjectAction> untrained = actions.Available(d, new PlayerSkills(0, 0));
                    Assert.That(trained, Has.Member(a).And.No.Member(plain), $"{d.name}: trained, only the skill look");
                    Assert.That(untrained, Has.Member(plain).And.No.Member(a), $"{d.name}: untrained, only the plain look");
                    Assert.That(trained.IndexOf(a), Is.EqualTo(untrained.IndexOf(plain)), $"{d.name}: the skill look takes the plain look's place");

                    (string text, ClueDefinition[] clues) = ObjectActions.Result(d, a);
                    Assert.That(text, Is.EqualTo(plain.Text));
                    Assert.That(clues, Is.EquivalentTo(plain.Clues.Concat(a.Clues).Distinct()));
                    foreach (ClueDefinition c in a.Clues)
                        Assert.That(ClueFacts.Resolve(plain.Text, Case, plain.Clues), Does.Not.Contain(c.Text), $"{d.name}/{a.Id}: the finding repeats the look");
                }
            Assert.That(skillLooks, Is.GreaterThanOrEqualTo(1));
        }

        /// <summary>
        /// Owner (PR #34): no container lists more than four things (the side table is the model), and one that holds a clue
        /// always lists at least one ordinary thing too, so its list never gives the clue away. Its Look names every thing.
        /// </summary>
        [Test]
        public void EveryContainer_ListsAtMostFourThings_AndNeverOnlyClues()
        {
            int containers = 0;
            foreach (InteractableDefinition d in Definitions())
            {
                List<ObjectAction> things = d.Actions.Where(a => a.AfterLook && !a.Skill.HasCheck).ToList();
                if (things.Count == 0) continue;
                containers++;
                Assert.That(things.Count, Is.LessThanOrEqualTo(4), $"{d.name} lists {things.Count} things");
                if (things.Any(a => a.Clues.Length > 0))
                    Assert.That(things.Any(a => a.Clues.Length == 0), Is.True, $"{d.name} lists only clues");
                foreach (ObjectAction a in things)
                {
                    string thing = a.Label.Replace("Look at the ", "");
                    Assert.That(d.InspectText, Does.Contain(thing.Split(' ').Last()), $"{d.name}'s Look doesn't name the {thing}");
                }
            }
            Assert.That(containers, Is.GreaterThanOrEqualTo(6), "Desk, bookshelf, both sills, side table, kitchen shelf");
        }
    }
}
