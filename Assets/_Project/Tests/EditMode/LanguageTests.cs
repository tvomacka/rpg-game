using System;
using NUnit.Framework;
using RpgGame.Investigation;
using RpgGame.Localization;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// How a language file is read, which version of a gendered line is shown, and which language the game starts in (#43).
    /// On made-up languages, so nothing here depends on the real translations (<see cref="TranslationTests"/> checks those).
    /// </summary>
    public class LanguageTests
    {
        private static Language Make(string code, string texts = "", string system = "", bool released = true, bool gendered = false) =>
            new($"@code = {code}\n@name = {code}\n@system = {system}\n@released = {(released ? "yes" : "no")}\n" +
                $"@gendered = {(gendered ? "yes" : "no")}\n{texts}");

        private static readonly Language English = Make("en", system: "English");

        [TearDown]
        public void TearDown() => Languages.Use(Languages.Source, null);

        [Test]
        public void AFile_IsReadAsKeysAndTexts()
        {
            Language l = Make("xx", "# a comment\r\n\r\na.b = One = two\\nthree\r\nline:x = Žluťoučký kůň");
            Assert.That(l.Texts.Count, Is.EqualTo(2));
            Assert.That(l.Find("a.b", default), Is.EqualTo("One = two\nthree"));
            Assert.That(l.Find("line:x", default), Is.EqualTo("Žluťoučký kůň"));
        }

        [TestCase("no equals sign")]
        [TestCase("a = 1\na = 2")]
        public void ABrokenFile_IsRefused_NamingTheLine(string texts) =>
            Assert.That(() => Make("xx", texts), Throws.TypeOf<FormatException>().With.Message.Contains("Line "));

        [Test]
        public void AGenderedText_ShowsTheVersionForThePlayer_AndASingleOneIsTheSameForBoth()
        {
            Language l = Make("xx", "came.m = Přišel jsem.\ncame.f = Přišla jsem.\nhere = Jsem tady.", gendered: true);
            Assert.That(l.Find("came", PlayerGender.Male), Is.EqualTo("Přišel jsem."));
            Assert.That(l.Find("came", PlayerGender.Female), Is.EqualTo("Přišla jsem."));
            Assert.That(l.Find("here", PlayerGender.Male), Is.EqualTo("Jsem tady."));
            Assert.That(l.Find("here", PlayerGender.Female), Is.EqualTo("Jsem tady."));

            Languages.Use(l, PlayerGender.Female);
            Assert.That(GameText.Translate("came", "I came."), Is.EqualTo("Přišla jsem."));
            Languages.Use(l, PlayerGender.Male);
            Assert.That(GameText.Translate("came", "I came."), Is.EqualTo("Přišel jsem."));
        }

        [Test]
        public void AMissingText_ShowsInEnglish_Marked()
        {
            Languages.Use(Make("xx", "empty ="), null);
            Assert.That(GameText.Translate("empty", "Rest."), Is.EqualTo(GameText.MissingMark + "Rest."));
            Assert.That(GameText.Translate("not.there", "Rest."), Is.EqualTo(GameText.MissingMark + "Rest."));
            Languages.Use(Languages.Source, null);
            Assert.That(GameText.Translate("not.there", "Rest."), Is.EqualTo("Rest."), "English is never marked");
        }

        [Test]
        public void TheGameStarts_InTheRememberedLanguage_ElseTheSystems_ElseEnglish()
        {
            Language[] offered = { English, Make("cs", system: "Czech"), Make("de", system: "German") };
            Assert.That(Languages.Choose(offered, "", "Czech").Code, Is.EqualTo("cs"));
            Assert.That(Languages.Choose(offered, "de", "Czech").Code, Is.EqualTo("de"));
            Assert.That(Languages.Choose(offered, "", "French").Code, Is.EqualTo("en"));
        }

        [Test]
        public void AnUnreleasedLanguage_IsNeverTheDefault_AndOnlyDevelopmentBuildsOfferIt()
        {
            Language[] all = { English, Make("cs", system: "Czech", released: false) };
            var normal = Languages.Offered(all, developmentBuild: false);
            Assert.That(normal, Is.EqualTo(new[] { English }));
            Assert.That(Languages.Choose(normal, "cs", "Czech").Code, Is.EqualTo("en"), "not even if it was picked in a development build before");

            var development = Languages.Offered(all, developmentBuild: true);
            Assert.That(Languages.Choose(development, "", "Czech").Code, Is.EqualTo("en"));
            Assert.That(Languages.Choose(development, "cs", "Czech").Code, Is.EqualTo("cs"), "picked by hand");
        }

        [Test]
        public void TheLogText_NamesTheLanguage_AndTheForms()
        {
            Assert.That(Languages.LogText, Is.EqualTo("en"));
            Languages.Use(Make("cs", gendered: true), null);
            Assert.That(Languages.NeedsGender, Is.True);
            Assert.That(Languages.LogText, Is.EqualTo("cs, forms not chosen"));
            Languages.Use(Languages.Current, PlayerGender.Female);
            Assert.That(Languages.NeedsGender, Is.False);
            Assert.That(Languages.LogText, Is.EqualTo("cs, female forms"));
        }

        [Test]
        public void TimesAgesAndNumbers_ComeFromTheLanguagesFile()
        {
            Languages.Use(Make("xx", "time.21:40 = T\nage.hours.3 = H\nage.half_days.3 = D\nnumber.2 = N\nlayers.2 = L"), null);
            SpokenWords words = SpokenWords.Current;
            Assert.That(words.Time(21, 40), Is.EqualTo("T"));
            Assert.That(words.RoughAge(3f), Is.EqualTo("H"));
            Assert.That(words.RoughAge(36f), Is.EqualTo("D"));
            Assert.That(words.Number(2), Is.EqualTo("N"));
            Assert.That(words.Layers(2), Is.EqualTo("L"));
            Assert.That(words.Number(3), Is.EqualTo(GameText.MissingMark + "three"));
        }
    }
}
