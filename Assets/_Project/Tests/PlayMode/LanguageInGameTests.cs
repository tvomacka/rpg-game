using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Localization;
using RpgGame.Playtest;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// A second language in the real scene (#43), on Czech as far as it goes: a label and a line of dialogue are
    /// translated, a missing one is marked, and the first screen asks for the language and the forms. A data asset's text
    /// is checked in <c>ObjectSessionTests</c>.
    /// </summary>
    public class LanguageInGameTests
    {
        private string _savedLanguage, _savedGender;

        private static Language Czech => Languages.All.First(l => l.Code == "cs");

        [SetUp]
        public void SetUp()
        {
            _savedLanguage = PlayerPrefs.GetString(Languages.LanguagePref, null);
            _savedGender = PlayerPrefs.GetString(Languages.GenderPref, null);
            PlaytestSession.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            Restore(Languages.LanguagePref, _savedLanguage);
            Restore(Languages.GenderPref, _savedGender);
            PlaytestConsentUi.ShowInEditor = false;
            PlaytestSession.ResetForTests();
            Languages.Use(Languages.Source, null);
        }

        private static void Restore(string pref, string value)
        {
            if (string.IsNullOrEmpty(value)) PlayerPrefs.DeleteKey(pref);
            else PlayerPrefs.SetString(pref, value);
        }

        private static string Label(Component c) => c.GetComponentInChildren<Text>(true).text;

        [UnityTest, Timeout(60000)]
        public IEnumerator InCzech_ALabelAndALine_AreTranslated_AndAMissingOneIsMarked()
        {
            Languages.Use(Czech, PlayerGender.Female);
            yield return FirstCaseMovementTests.LoadScene();

            Assert.That(Label(Object.FindAnyObjectByType<QuitGameUi>().OpenButton), Is.EqualTo(Czech.Find("quit.button", default)));

            var dialogue = Object.FindAnyObjectByType<CaseDialogue>();
            var ui = Object.FindAnyObjectByType<DialogueUi>(FindObjectsInactive.Include);
            Assert.That(dialogue.Begin("Mira"), Is.True);
            int rest = -1;
            for (int i = 0; i < 900 && rest < 0; i++)
            {
                if (ui.IsWaitingOnLine)
                {
                    Assert.That(ui.Speaker + ui.LineText, Does.Contain(GameText.MissingMark.Trim())); // before the name, if it has one
                    ui.Advance();
                }
                else if (ui.IsWaitingOnOptions)
                {
                    rest = ui.OptionIds.ToList().IndexOf("line:mira_ask_rest");
                    int unwell = ui.OptionIds.ToList().IndexOf("line:mira_ask_unwell"); // the way to it
                    if (rest < 0 && unwell >= 0) ui.Choose(unwell);
                }
                yield return null;
            }
            Assert.That(rest, Is.GreaterThanOrEqualTo(0), "The translated question never came up");
            Assert.That(ui.OptionTexts[rest], Is.EqualTo(Czech.Find("line:mira_ask_rest", default)));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator TheFirstScreen_ChangesTheLanguage_AndAsksForTheForms_BeforePlay()
        {
            PlaytestConsentUi.ShowInEditor = true;
            yield return FirstCaseMovementTests.LoadScene();
            yield return null;
            var consent = Object.FindAnyObjectByType<PlaytestConsentUi>();
            var choice = Object.FindAnyObjectByType<LanguageChoiceUi>();
            Assert.That(choice.AsksLanguage, Is.True, "a development build offers every language");
            Assert.That(choice.AsksGender, Is.False, "English has no gendered texts");
            Assert.That(consent.LogOffButton.interactable, Is.True);

            choice.LanguageButtons.First(b => Label(b) == Czech.Name).onClick.Invoke();
            yield return null;
            yield return null;
            yield return null;
            consent = Object.FindAnyObjectByType<PlaytestConsentUi>();
            choice = Object.FindAnyObjectByType<LanguageChoiceUi>();
            Assert.That(Languages.Current, Is.EqualTo(Czech));
            Assert.That(PlayerPrefs.GetString(Languages.LanguagePref), Is.EqualTo("cs"), "remembered");
            Assert.That(consent.IsShown, Is.True, "the first screen is back, in Czech");
            Assert.That(Label(consent.LogOffButton), Is.EqualTo(Czech.Find("first.log_off", default)));
            Assert.That(choice.AsksGender, Is.True);
            Assert.That(consent.LogOnButton.interactable || consent.LogOffButton.interactable, Is.False, "the forms come first");

            choice.FemaleButton.onClick.Invoke();
            yield return null;
            yield return null;
            yield return null;
            consent = Object.FindAnyObjectByType<PlaytestConsentUi>();
            Assert.That(Languages.Gender, Is.EqualTo(PlayerGender.Female));
            Assert.That(PlayerPrefs.GetString(Languages.GenderPref), Is.EqualTo(nameof(PlayerGender.Female)), "remembered");
            Assert.That(consent.LogOnButton.interactable && consent.LogOffButton.interactable, Is.True);
        }
    }
}
