using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgGame.Investigation;
using UnityEditor;
using UnityEngine;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// #8 (M6): "nothing left to find". <see cref="CaseState.HasFoundEverything"/> holds only once every clue of the case and
    /// every skill finding is found, and the text says so plainly without counting or concluding anything.
    /// </summary>
    public class EverythingFoundTests
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";

        private static CaseDefinition Case()
        {
            var c = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            Assert.That(c, Is.Not.Null, $"No case at {CasePath}");
            return c;
        }

        private static PlayerSkills Trained() => new(PlayerSkills.TrainedRank, PlayerSkills.TrainedRank);

        /// <summary>
        /// Meets every clue but <paramref name="except"/>, over and over until nothing new is found (a side-by-side entry
        /// needs both its sides first, the healthy herbs something abnormal).
        /// </summary>
        public static void NoticeAll(CaseState state, PlayerSkills skills, ClueDefinition except = null)
        {
            for (int pass = 0; pass < 10; pass++)
            {
                int before = state.FoundClues.Count;
                foreach (ClueDefinition clue in state.Definition.Clues)
                    if (clue != except) state.Notice(clue, skills);
                if (state.FoundClues.Count == before) return;
            }
        }

        [Test]
        public void EveryClueOfTheCase_CanBeFoundInOneRun_ThenEverythingIsFound()
        {
            var state = new CaseState(Case());
            Assert.That(state.HasFoundEverything, Is.False, "Nothing found yet");
            NoticeAll(state, Trained());
            Assert.That(state.Definition.Clues.Where(c => !state.HasClue(c)).Select(c => c.Id), Is.Empty,
                "Some clues can't be found in the same run, so the hint could never show");
            Assert.That(state.HasFoundEverything, Is.True);
        }

        /// <summary>Not one step early: with any single clue still missing (optional ones included), it isn't everything.</summary>
        [Test]
        public void WithAnyOneClueMissing_ItIsNotEverything()
        {
            CaseDefinition c = Case();
            foreach (ClueDefinition missing in c.Clues)
            {
                var state = new CaseState(c);
                NoticeAll(state, Trained(), except: missing);
                Assert.That(state.HasFoundEverything, Is.False, $"Everything is found without '{missing.Id}'");
                state.Notice(missing, Trained());
                NoticeAll(state, Trained());
                Assert.That(state.HasFoundEverything, Is.True, $"Not everything after '{missing.Id}' too");
            }
        }

        /// <summary>A skill finding counts too: the clock seen without Arcane Sense is not everything, until it is read with it.</summary>
        [Test]
        public void AMissingSkillFinding_IsNotEverything()
        {
            CaseDefinition c = Case();
            ClueDefinition withFinding = c.Clues.First(x => x.Check.HasCheck && !x.FoundOnlyIfCheckPasses);
            var state = new CaseState(c);
            state.Notice(withFinding, new PlayerSkills()); // untrained: the clue, without its finding
            Assert.That(state.HasClue(withFinding), Is.True);
            Assert.That(state.HasFinding(withFinding), Is.False);
            NoticeAll(state, Trained(), except: withFinding);
            Assert.That(state.HasFoundEverything, Is.False, $"'{withFinding.Id}' has no finding yet");

            state.Notice(withFinding, Trained());
            Assert.That(state.HasFoundEverything, Is.True);
        }

        /// <summary>#8: "nothing left to find" is announced once, by the event that found the last thing, never before.</summary>
        [Test]
        public void NothingLeftToFind_IsAnnouncedOnce_OnlyOnceEverythingIsFound()
        {
            var notifications = new JournalNotifications(Case());
            Assert.That(notifications.TryAnnounceEverythingFound(hasFoundEverything: false), Is.False, "Announced too early");
            Assert.That(notifications.EverythingFoundAnnounced, Is.False);
            Assert.That(notifications.TryAnnounceEverythingFound(hasFoundEverything: true), Is.True, "Never announced");
            Assert.That(notifications.EverythingFoundAnnounced, Is.True);
            Assert.That(notifications.TryAnnounceEverythingFound(hasFoundEverything: true), Is.False, "Announced twice");
        }

        [Test]
        public void ACaseWithNoClues_IsNeverEverythingFound()
        {
            Assert.That(new CaseState().HasFoundEverything, Is.False);
            var empty = ScriptableObject.CreateInstance<CaseDefinition>();
            Assert.That(new CaseState(empty).HasFoundEverything, Is.False);
            Object.DestroyImmediate(empty);
        }

        /// <summary>
        /// The text says plainly that everything has been seen and where the case is closed. It never counts (no digits, no
        /// "how many"), never names a clue or a person, and never says "working".
        /// </summary>
        [Test]
        public void TheText_IsPlain_AndGivesNothingAway()
        {
            CaseDefinition c = Case();
            string text = c.EverythingFoundText;
            Assert.That(text, Does.Contain("everything there is to find"));
            Assert.That(text, Does.Contain("close the case at the gate"));
            Assert.That(Regex.IsMatch(text, @"\d"), Is.False, "It mustn't count anything");
            foreach (string word in new[] { "left", "remaining", "more", "working", "Aldric", "chalk", "circle", "heart" })
                Assert.That(text, Does.Not.Contain(word).IgnoreCase, $"It mustn't say '{word}'");
            foreach (SuspectEntry s in c.Suspects)
                Assert.That(text, Does.Not.Contain(s.Name), $"It names {s.Name}");
        }
    }
}
