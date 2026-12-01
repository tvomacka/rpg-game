using System.Collections.Generic;
using NUnit.Framework;
using RpgGame.Interaction;
using UnityEngine;

namespace RpgGame.Tests.EditMode
{
    /// <summary>Several explicit interaction points (inside, and outside under a window): the shortest walk wins.</summary>
    public class InteractionPointChooserTests
    {
        private static readonly Vector3 Inside = new(-4.4f, 0f, -2.1f);
        private static readonly Vector3 Outside = new(-4.6f, 0f, -3.9f);

        [Test]
        public void TheShortestWalk_Wins()
        {
            var lengths = new Dictionary<Vector3, float?> { [Inside] = 14f, [Outside] = 3f };
            Assert.That(InteractionPointChooser.TryChoose(new[] { Inside, Outside }, p => lengths[p], out Vector3 best), Is.True);
            Assert.That(best, Is.EqualTo(Outside));

            lengths[Inside] = 2f;
            InteractionPointChooser.TryChoose(new[] { Inside, Outside }, p => lengths[p], out best);
            Assert.That(best, Is.EqualTo(Inside));
        }

        [Test]
        public void UnreachablePoints_AreSkipped()
        {
            var lengths = new Dictionary<Vector3, float?> { [Inside] = null, [Outside] = 30f };
            InteractionPointChooser.TryChoose(new[] { Inside, Outside }, p => lengths[p], out Vector3 best);
            Assert.That(best, Is.EqualTo(Outside), "A far but reachable point beats an unreachable one");
        }

        [Test]
        public void NothingReachable_FallsToTheMainPoint_SoTheWalkFailsHonestly()
        {
            Assert.That(InteractionPointChooser.TryChoose(new[] { Inside, Outside }, _ => null, out Vector3 best), Is.True);
            Assert.That(best, Is.EqualTo(Inside));
        }

        [Test]
        public void TiesKeepTheMainPoint()
        {
            InteractionPointChooser.TryChoose(new[] { Inside, Outside }, _ => 5f, out Vector3 best);
            Assert.That(best, Is.EqualTo(Inside));
        }

        [Test]
        public void NoCandidates_CannotBeUsed() =>
            Assert.That(InteractionPointChooser.TryChoose(new Vector3[0], _ => 1f, out _), Is.False);
    }
}
