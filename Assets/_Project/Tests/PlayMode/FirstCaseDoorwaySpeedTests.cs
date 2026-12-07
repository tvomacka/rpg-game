using System.Collections;
using NUnit.Framework;
using RpgGame.Movement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// Issue #21: the player must not slow down in the doorways. Measures the average ground speed while inside a
    /// doorway and compares it with the speed on open ground, measured the same way.
    /// </summary>
    public class FirstCaseDoorwaySpeedTests
    {
        /// <summary>Average doorway speed may be at most this fraction below open-ground speed.</summary>
        private const float AllowedSlowdown = 0.1f;
        private const float WalkTimeoutSeconds = 15f;

        /// <summary>Axis-aligned rectangle on the ground (x, z).</summary>
        public readonly struct Zone
        {
            public readonly Vector2 Min, Max;
            public Zone(float minX, float maxX, float minZ, float maxZ) { Min = new Vector2(minX, minZ); Max = new Vector2(maxX, maxZ); }
            public bool Contains(Vector3 p) => p.x >= Min.x && p.x <= Max.x && p.z >= Min.y && p.z <= Max.y;
        }

        // Layout from FirstCaseSceneBuilder: house x ∈ [-5, 5], z ∈ [-3, 3]. Doorways are 1.6 m wide in 0.4 m walls;
        // the zones reach 0.6 m either side of the wall line, covering the narrow NavMesh corridor through each.
        private static readonly Zone FrontDoor = new(-3.3f, -1.7f, -3.6f, -2.4f);
        private static readonly Zone InnerDoorway = new(-0.6f, 0.6f, -0.8f, 0.8f);
        // Middle of a long straight walk in the yard: past acceleration, short of braking.
        private static readonly Zone OpenGround = new(-7f, 1f, -10f, -9f);
        private static readonly Vector3 OpenFrom = new(-10f, 0f, -9.5f);
        private static readonly Vector3 OpenTo = new(4f, 0f, -9.5f);

        public readonly struct DoorwayWalk
        {
            public readonly string Name;
            public readonly Vector3 From, To;
            public readonly Zone Zone;
            public DoorwayWalk(string name, Vector3 from, Vector3 to, Zone zone) { Name = name; From = from; To = to; Zone = zone; }
            public override string ToString() => Name;
        }

        // Diagonal walks make the path turn at a door jamb, where the slowdown showed; straight ones are the control.
        private static readonly DoorwayWalk[] Walks =
        {
            new("FrontDoor_Straight_In", new Vector3(-2.5f, 0f, -7f), new Vector3(-2.5f, 0f, 1.2f), FrontDoor),
            new("FrontDoor_Diagonal_In", new Vector3(-6.5f, 0f, -6f), new Vector3(-0.9f, 0f, 0.6f), FrontDoor),
            new("FrontDoor_Diagonal_Out", new Vector3(-4f, 0f, 0.5f), new Vector3(1f, 0f, -6.5f), FrontDoor),
            new("StudyToKitchen_Straight", new Vector3(-3f, 0f, 0f), FirstCaseMovementTests.KitchenPoint, InnerDoorway),
            new("StudyToKitchen_Diagonal", new Vector3(-1.5f, 0f, -2.4f), new Vector3(1.5f, 0f, 2.3f), InnerDoorway),
            new("KitchenToStudy_Diagonal", new Vector3(1.5f, 0f, 2.3f), new Vector3(-3.5f, 0f, -1.8f), InnerDoorway),
        };

        private PlayerMover _mover;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return FirstCaseMovementTests.LoadScene();
            _mover = Object.FindAnyObjectByType<PlayerMover>();
            Assert.That(_mover, Is.Not.Null);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator DoorwaySpeed_StaysCloseToOpenGroundSpeed([ValueSource(nameof(Walks))] DoorwayWalk walk)
        {
            var open = new SpeedSample();
            yield return Walk(OpenFrom, OpenTo, OpenGround, open);
            Assert.That(open.Time, Is.GreaterThan(0f), "Never measured the open-ground walk");

            var doorway = new SpeedSample();
            yield return Walk(walk.From, walk.To, walk.Zone, doorway);
            Assert.That(doorway.Time, Is.GreaterThan(0f), $"{walk.Name} never passed through the doorway zone");

            Assert.That(doorway.Average, Is.GreaterThanOrEqualTo(open.Average * (1f - AllowedSlowdown)),
                $"{walk.Name}: {doorway.Average:F2} m/s in the doorway vs {open.Average:F2} m/s on open ground " +
                $"(slowest {doorway.Min:F2} m/s)");
        }

        private sealed class SpeedSample
        {
            public float Distance, Time, Min = float.MaxValue;
            public float Average => Time > 0f ? Distance / Time : 0f;
        }

        /// <summary>Warps the player to <paramref name="from"/>, walks to <paramref name="to"/> and records ground speed inside <paramref name="zone"/>.</summary>
        private IEnumerator Walk(Vector3 from, Vector3 to, Zone zone, SpeedSample sample)
        {
            NavMeshAgent agent = _mover.Agent;
            Assert.That(NavMesh.SamplePosition(from, out NavMeshHit start, 0.5f, NavMesh.AllAreas), Is.True, $"{from} is off the NavMesh");
            Assert.That(NavMesh.SamplePosition(to, out NavMeshHit end, 0.5f, NavMesh.AllAreas), Is.True, $"{to} is off the NavMesh");
            Assert.That(agent.Warp(start.position), Is.True);
            yield return null;
            Assert.That(_mover.MoveTo(end.position), Is.True);
            yield return null;

            Vector3 prev = _mover.transform.position;
            float deadline = Time.time + WalkTimeoutSeconds;
            while (!_mover.HasArrived && Time.time < deadline)
            {
                yield return null;
                Vector3 pos = _mover.transform.position;
                float dt = Time.deltaTime;
                if (dt > 0f && zone.Contains(prev) && zone.Contains(pos))
                {
                    float step = FirstCaseMovementTests.FlatDistance(prev, pos);
                    sample.Distance += step;
                    sample.Time += dt;
                    sample.Min = Mathf.Min(sample.Min, step / dt);
                }
                prev = pos;
            }

            Assert.That(_mover.HasArrived, Is.True, $"Player didn't reach {to} within {WalkTimeoutSeconds} s");
        }
    }
}
