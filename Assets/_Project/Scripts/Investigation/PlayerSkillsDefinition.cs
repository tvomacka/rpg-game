using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>
    /// The player's fixed starting skills (MVP: no character creation). By default one MVP check passes and one fails
    /// (MVP plan, M3): the investigator reads traces (Arcane Sense) but isn't a healer (Medicine).
    /// </summary>
    [CreateAssetMenu(menuName = "RpgGame/Player Skills", fileName = "PlayerSkills")]
    public sealed class PlayerSkillsDefinition : ScriptableObject
    {
        [Min(0)] public int ArcaneSense = PlayerSkills.TrainedRank;
        [Min(0)] public int Medicine;

        public PlayerSkills CreateRuntime() => new(ArcaneSense, Medicine);
    }
}
