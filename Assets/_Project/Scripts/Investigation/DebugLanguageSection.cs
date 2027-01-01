using System.Collections.Generic;
using RpgGame.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Investigation
{
    /// <summary>
    /// The Debug panel's "Language" section (#43): each button goes to the next language or gender, unfinished languages
    /// included, and starts the case again in it. The editor shows no first screen, so this is the way to try a translation.
    /// </summary>
    public sealed class DebugLanguageSection : MonoBehaviour
    {
        [SerializeField] private Button _languageButton;
        [SerializeField] private Text _languageLabel;
        [SerializeField] private Button _genderButton;
        [SerializeField] private Text _genderLabel;

        private void Awake()
        {
            _languageButton.onClick.AddListener(NextLanguage);
            _genderButton.onClick.AddListener(NextGender);
            _languageLabel.text = $"Language: {Languages.Current.Code} (restarts)";
            _genderLabel.text = $"Gender: {(Languages.Gender ?? PlayerGender.Male).ToString().ToLowerInvariant()} (restarts)";
        }

        private static void NextLanguage()
        {
            IReadOnlyList<Language> all = Languages.Available;
            int current = 0;
            while (all[current] != Languages.Current) current++;
            Languages.SwitchTo(all[(current + 1) % all.Count], Languages.Gender);
        }

        private static void NextGender() =>
            Languages.SwitchTo(Languages.Current, Languages.Gender == PlayerGender.Female ? PlayerGender.Male : PlayerGender.Female);
    }
}
