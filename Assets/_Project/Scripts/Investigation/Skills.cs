using System;
using System.Collections.Generic;

namespace RpgGame.Investigation
{
    /// <summary>The investigation skills the MVP has (DESIGN.md §7, §3.14). Arcane Sense reads traces; Medicine reads bodies and witnesses.</summary>
    public enum Skill
    {
        ArcaneSense,
        Medicine,
    }

    public static class SkillNames
    {
        public static string Of(Skill skill) => skill switch
        {
            Skill.ArcaneSense => "Arcane Sense",
            Skill.Medicine => "Medicine",
            _ => skill.ToString(),
        };
    }

    /// <summary>"Does the player notice this?" A rank threshold on one skill. No check = always passes.</summary>
    [Serializable]
    public struct SkillCheck
    {
        public bool HasCheck;
        public Skill Skill;
        [UnityEngine.Min(1)] public int MinRank;

        public SkillCheck(Skill skill, int minRank = PlayerSkills.TrainedRank)
        {
            HasCheck = true;
            Skill = skill;
            MinRank = minRank;
        }

        public static SkillCheck None => default;
    }

    /// <summary>
    /// The player's skill ranks. Fixed for the MVP (no character creation): the defaults come from a
    /// <see cref="PlayerSkillsDefinition"/> and only the debug toggle changes them. Plain C# so it's EditMode-testable.
    /// </summary>
    public sealed class PlayerSkills
    {
        /// <summary>The rank every MVP check asks for. The debug toggle flips a skill between 0 and this.</summary>
        public const int TrainedRank = 1;

        private readonly Dictionary<Skill, int> _ranks = new();

        /// <summary>A skill's rank changed (only the debug toggle does this in the MVP).</summary>
        public event Action<Skill> Changed;

        public PlayerSkills() { }

        public PlayerSkills(int arcaneSense, int medicine)
        {
            _ranks[Skill.ArcaneSense] = Math.Max(0, arcaneSense);
            _ranks[Skill.Medicine] = Math.Max(0, medicine);
        }

        public int Rank(Skill skill) => _ranks.TryGetValue(skill, out int r) ? r : 0;

        public void SetRank(Skill skill, int rank)
        {
            rank = Math.Max(0, rank);
            if (Rank(skill) == rank) return;
            _ranks[skill] = rank;
            Changed?.Invoke(skill);
        }

        /// <summary>Debug: trained ↔ untrained, so every MVP check on that skill flips between pass and fail.</summary>
        public void Toggle(Skill skill) => SetRank(skill, Rank(skill) >= TrainedRank ? 0 : TrainedRank);

        public bool Passes(SkillCheck check) => !check.HasCheck || Rank(check.Skill) >= check.MinRank;
    }
}
