using UnityEngine;
using UnityEngine.AI;

namespace RpgGame.Movement
{
    /// <summary>
    /// Tunable movement values for a NavMeshAgent. The values live in the asset, not in code;
    /// a stat-modifier system can feed these later.
    /// </summary>
    [CreateAssetMenu(menuName = "RpgGame/Movement Settings", fileName = "MovementSettings")]
    public sealed class MovementSettings : ScriptableObject
    {
        [Tooltip("Top walking speed in metres per second.")]
        [Min(0.1f)] public float MoveSpeed = 3.5f;

        [Tooltip("How fast the character turns to face its path, in degrees per second.")]
        [Min(1f)] public float AngularSpeed = 720f;

        [Tooltip("Acceleration in metres per second squared.")]
        [Min(0.1f)] public float Acceleration = 20f;

        [Tooltip("How close to the destination counts as arrived, in metres.")]
        [Min(0f)] public float StoppingDistance = 0.1f;

        [Tooltip("Local avoidance. It steers round other moving agents, but it also treats the NavMesh edge as an " +
                 "obstacle: with it on, a path that turns at a door jamb runs along the edge and the agent brakes " +
                 "to well under half speed in the doorway (issue #21). Off while the player is the only moving " +
                 "agent; walls, props and NPCs are already baked into the NavMesh, so the path goes round them.")]
        public ObstacleAvoidanceType ObstacleAvoidance = ObstacleAvoidanceType.NoObstacleAvoidance;

        public void ApplyTo(NavMeshAgent agent)
        {
            agent.speed = MoveSpeed;
            agent.angularSpeed = AngularSpeed;
            agent.acceleration = Acceleration;
            agent.stoppingDistance = StoppingDistance;
            agent.obstacleAvoidanceType = ObstacleAvoidance;
        }
    }
}
