using UnityEngine;

namespace RpgGame.Localization
{
    /// <summary>
    /// Every text the player reads, in the current language (#43, rule C4). Three kinds, one table per language:
    /// <list type="bullet">
    /// <item>UI labels: the English is in en.txt too, looked up by key (<see cref="Get(string)"/>).</item>
    /// <item>Texts in data assets: the English stays in the asset, a translation is under <c>&lt;asset&gt;.&lt;field&gt;</c> (<see cref="Of"/>).</item>
    /// <item>Dialogue: the English stays in the Yarn script, a translation is under its <c>line:</c> id (<c>TableLineProvider</c>).</item>
    /// </list>
    /// A text the language doesn't have yet shows in English with <see cref="MissingMark"/> in front, so gaps are easy to see.
    /// </summary>
    public static class GameText
    {
        public const string MissingMark = "‹EN› ";

        public static string Get(string key) => Translate(key, Languages.Source.Find(key, default) ?? key);

        /// <summary>The same, with {0}, {1}… filled in.</summary>
        public static string Get(string key, params object[] values) => string.Format(Get(key), values);

        /// <summary>A text whose English lives elsewhere: itself in English, its translation in any other language.</summary>
        public static string Translate(string key, string english) =>
            Languages.Current.IsSource || string.IsNullOrEmpty(english) ? english
            : Languages.Current.Find(key, Languages.Gender ?? PlayerGender.Male) ?? MissingMark + english;

        /// <summary>A data asset's text: <paramref name="english"/> is what its <paramref name="field"/> holds.</summary>
        public static string Of(Object asset, string field, string english) => Translate($"{asset.name}.{field}", english);
    }
}
