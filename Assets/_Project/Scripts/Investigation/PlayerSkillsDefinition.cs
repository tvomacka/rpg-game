using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>
    /// The player's fixed starting skills (MVP: no character creation). Both MVP skills are trained from the start
    /// (owner, PR #34): a tester can't switch skills on (the debug keys are off in a release build), so the demo must
    /// show every skill finding. The debug panel (F1/F2) can still switch them off in the editor.
    /// </summary>
    [CreateAssetMenu(menuName = "RpgGame/Player Skills", fileName = "PlayerSkills")]
    public sealed class PlayerSkillsDefinition : ScriptableObject
    {
        [Min(0)] public int ArcaneSense = PlayerSkills.TrainedRank;
        [Min(0)] public int Medicine = PlayerSkills.TrainedRank;

        public PlayerSkills CreateRuntime() => new(ArcaneSense, Medicine);
    }
}
