using System.Collections.Generic;
using RpgGame.Investigation;
using RpgGame.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Playtest
{
    /// <summary>
    /// The first screen's language choice (#43): a button per language this build offers, hidden while there is only one,
    /// and, for a language with gendered texts, which forms to use. A pick is remembered and starts the scene again, which
    /// brings this screen back in the new language. Character creation (#93) will take over the gender.
    /// </summary>
    public sealed class LanguageChoiceUi : MonoBehaviour
    {
        [SerializeField] private GameObject _languageRow;
        [Tooltip("Inactive template, cloned once per language.")]
        [SerializeField] private Button _languageTemplate;
        [SerializeField] private GameObject _genderRow;
        [SerializeField] private Button _maleButton;
        [SerializeField] private Button _femaleButton;

        private readonly List<Button> _languageButtons = new();

        public IReadOnlyList<Button> LanguageButtons => _languageButtons;
        public bool AsksLanguage => _languageRow.activeSelf;
        public bool AsksGender => _genderRow.activeSelf;
        public Button MaleButton => _maleButton;
        public Button FemaleButton => _femaleButton;

        private void Awake()
        {
            foreach (Language language in Languages.Available)
            {
                Button b = Instantiate(_languageTemplate, _languageTemplate.transform.parent);
                b.name = "Language_" + language.Code;
                b.GetComponentInChildren<Text>(true).text = language.Name; // each in its own language
                b.onClick.AddListener(() => Languages.SwitchTo(language, Languages.Gender));
                b.gameObject.SetActive(true);
                CloseCaseUi.ShowPicked(b, language == Languages.Current);
                _languageButtons.Add(b);
            }
            _languageRow.SetActive(_languageButtons.Count > 1);

            _maleButton.onClick.AddListener(() => Languages.SwitchTo(Languages.Current, PlayerGender.Male));
            _femaleButton.onClick.AddListener(() => Languages.SwitchTo(Languages.Current, PlayerGender.Female));
            CloseCaseUi.ShowPicked(_maleButton, Languages.Gender == PlayerGender.Male);
            CloseCaseUi.ShowPicked(_femaleButton, Languages.Gender == PlayerGender.Female);
            _genderRow.SetActive(Languages.Current.IsGendered);
        }
    }
}
