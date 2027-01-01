using NUnit.Framework;
using RpgGame.Localization;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// The tests run in English, whatever the computer's language is and whatever was picked in the editor (#43). A test
    /// for another language calls <see cref="Languages.Use"/> and puts English back after.
    /// </summary>
    [SetUpFixture]
    public class EnglishInTests
    {
        [OneTimeSetUp]
        public void UseEnglish() => Languages.Use(Languages.Source, null);
    }
}
