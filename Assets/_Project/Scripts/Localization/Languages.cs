using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RpgGame.Localization
{
    /// <summary>
    /// The languages there are (every file in Resources/Localization), and the one the game is shown in (#43): the
    /// player's remembered choice, else the system's language, else English. A language that isn't released yet is only
    /// offered in the editor and development builds, and never picked by itself, so no player lands in a half-translated game.
    /// </summary>
    public static class Languages
    {
        public const string ResourceFolder = "Localization";
        public const string LanguagePref = "rpg-game.language";
        public const string GenderPref = "rpg-game.player-gender";

        private static IReadOnlyList<Language> _all;
        private static Language _current;
        private static PlayerGender? _gender;

        public static IReadOnlyList<Language> All =>
            _all ??= Resources.LoadAll<TextAsset>(ResourceFolder).Select(f => new Language(f.text))
                .OrderBy(l => !l.IsSource).ToList(); // English first

        public static Language Source => All.First(l => l.IsSource);

        /// <summary>The languages this build lets the player pick.</summary>
        public static IReadOnlyList<Language> Available => Offered(All, Debug.isDebugBuild);

        public static Language Current
        {
            get
            {
                if (_current == null) Restore();
                return _current;
            }
        }

        /// <summary>The player's gender for gendered texts; null until it was chosen.</summary>
        public static PlayerGender? Gender
        {
            get
            {
                if (_current == null) Restore();
                return _gender;
            }
        }

        /// <summary>The language needs the player's gender and doesn't have it yet: the first screen asks before play.</summary>
        public static bool NeedsGender => Current.IsGendered && Gender == null;

        public static IReadOnlyList<Language> Offered(IEnumerable<Language> all, bool developmentBuild) =>
            all.Where(l => l.IsReleased || developmentBuild).ToList();

        /// <summary>The language to start in: the remembered one if it's offered, else the released one of the system, else English.</summary>
        public static Language Choose(IReadOnlyList<Language> offered, string remembered, string system) =>
            offered.FirstOrDefault(l => l.Code == remembered) ??
            offered.FirstOrDefault(l => l.IsReleased && l.SystemLanguage == system) ??
            offered.First(l => l.IsSource);

        /// <summary>
        /// The player's choice: remembered for the next start, and the scene starts again in it, so that every text made when
        /// the scene starts is in the new language too. Only offered where there is nothing to lose: the first screen and the
        /// debug panel.
        /// </summary>
        public static void SwitchTo(Language language, PlayerGender? gender)
        {
            Use(language, gender);
            PlayerPrefs.SetString(LanguagePref, language.Code);
            if (gender != null) PlayerPrefs.SetString(GenderPref, gender.ToString());
            PlayerPrefs.Save();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name, LoadSceneMode.Single);
        }

        /// <summary>The language of every text read from now on, for this run only. What is on screen stays (see <see cref="SwitchTo"/>).</summary>
        public static void Use(Language language, PlayerGender? gender)
        {
            _current = language;
            _gender = gender;
        }

        /// <summary>For the playtest log's header, always in English: "en", or "cs, female forms".</summary>
        public static string LogText =>
            Current.Code + (!Current.IsGendered ? "" : Gender is { } gender ? $", {gender.ToString().ToLowerInvariant()} forms" : ", forms not chosen");

        private static void Restore()
        {
            _current = Choose(Available, PlayerPrefs.GetString(LanguagePref, ""), Application.systemLanguage.ToString());
            _gender = Enum.TryParse(PlayerPrefs.GetString(GenderPref, ""), out PlayerGender gender) ? gender : null;
        }

        // Domain reload may be off in the editor: every play session reads the files and the choice again.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            _all = null;
            _current = null;
            _gender = null;
        }
    }
}
