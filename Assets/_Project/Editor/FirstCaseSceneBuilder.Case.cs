using RpgGame.Investigation;
using UnityEditor;
using UnityEngine;

namespace RpgGame.Editor
{
    /// <summary>The case runner: the case's clues and the player's skills.</summary>
    public static partial class FirstCaseSceneBuilder
    {
        private const string PlayerSkillsPath = "Assets/_Project/Data/PlayerSkills.asset";

        private static CaseRunner BuildCase(CaseDefinition caseDef)
        {
            var runner = new GameObject("Case").AddComponent<CaseRunner>();
            SetRef(runner, "_case", caseDef);
            SetRef(runner, "_skills", GetOrCreatePlayerSkills());
            return runner;
        }

        private static PlayerSkillsDefinition GetOrCreatePlayerSkills()
        {
            var existing = AssetDatabase.LoadAssetAtPath<PlayerSkillsDefinition>(PlayerSkillsPath);
            if (existing != null) return existing; // keep designer-tuned values
            var created = ScriptableObject.CreateInstance<PlayerSkillsDefinition>(); // Arcane Sense trained, Medicine not
            AssetDatabase.CreateAsset(created, PlayerSkillsPath);
            return created;
        }
    }
}
