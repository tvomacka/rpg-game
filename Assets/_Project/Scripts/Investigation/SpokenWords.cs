using RpgGame.Localization;

namespace RpgGame.Investigation
{
    /// <summary>
    /// How one language speaks the facts a clue's texts are filled with: times, rough ages and small numbers (C4: one
    /// formatter, in one place). English builds them (<see cref="EnglishWords"/>). Grammar differs per language (Czech has
    /// three plural forms), so every other language writes out the ones the case uses (<see cref="TableWords"/>, #43).
    /// <see cref="ClueFacts"/> uses <see cref="Current"/>.
    /// </summary>
    public abstract class SpokenWords
    {
        /// <summary>The language the game speaks now.</summary>
        public static SpokenWords Current => Languages.Current.IsSource ? English : Translated;

        private static readonly SpokenWords English = new EnglishWords();
        private static readonly SpokenWords Translated = new TableWords(English);

        /// <summary>A 24-hour time (0–23, 0–59) spoken as people say it ("twenty to ten").</summary>
        public abstract string Time(int hour, int minute);

        /// <summary>A trace's age in hours, rough, as Arcane Sense reads it ("about half a day").</summary>
        public abstract string RoughAge(float hours);

        /// <summary>A whole number in words ("two").</summary>
        public abstract string Number(int n);

        /// <summary>How many layers a diagram has ("two layers"), for the duplicate check.</summary>
        public abstract string Layers(int count);
    }
}
