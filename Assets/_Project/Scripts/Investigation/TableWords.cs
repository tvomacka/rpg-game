using RpgGame.Localization;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>
    /// Times, ages and numbers in words for every language but English (#43): each one the case uses is written out in the
    /// language's file ("time.21:40 = …"), so a new language needs no grammar in code.
    /// </summary>
    public sealed class TableWords : SpokenWords
    {
        private readonly SpokenWords _english;

        public TableWords(SpokenWords english) => _english = english;

        public override string Time(int hour, int minute) =>
            GameText.Translate($"time.{hour:00}:{minute:00}", _english.Time(hour, minute));

        /// <summary>"age.hours.3" under six hours, "age.half_days.3" (a day and a half) from there on, as the English rounds it.</summary>
        public override string RoughAge(float hours) =>
            GameText.Translate(hours < 6f
                ? $"age.hours.{Mathf.Max(1, Mathf.RoundToInt(hours))}"
                : $"age.half_days.{Mathf.Max(1, Mathf.RoundToInt(hours / 12f))}", _english.RoughAge(hours));

        public override string Number(int n) => GameText.Translate($"number.{n}", _english.Number(n));

        public override string Layers(int count) => GameText.Translate($"layers.{count}", _english.Layers(count));
    }
}
