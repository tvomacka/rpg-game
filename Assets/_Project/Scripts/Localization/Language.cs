using System;
using System.Collections.Generic;

namespace RpgGame.Localization
{
    /// <summary>Which version of a gendered line the player reads (#43). Character creation (#93) will set it later.</summary>
    public enum PlayerGender
    {
        Male,
        Female,
    }

    /// <summary>
    /// One language's text file (Resources/Localization/&lt;code&gt;.txt), read into a table: a <c>key = text</c> per line,
    /// <c>\n</c> for a line break, <c>#</c> for a comment. A text the player's gender changes is two lines,
    /// <c>key.m</c> and <c>key.f</c>, instead of one. Lines starting with <c>@</c> describe the language itself, so a new
    /// language is a new file and no code. Plain C#, so it's EditMode-testable.
    /// </summary>
    public sealed class Language
    {
        /// <summary>The language the game is written in; every other one translates it.</summary>
        public const string SourceCode = "en";
        public const string MaleSuffix = ".m";
        public const string FemaleSuffix = ".f";

        private readonly Dictionary<string, string> _texts = new();

        /// <summary>"@code": "cs".</summary>
        public string Code { get; }
        /// <summary>"@name": the language's own name, as the player picks it.</summary>
        public string Name { get; }
        /// <summary>"@system": Unity's name for a system in this language (<c>SystemLanguage</c>), which makes it the default.</summary>
        public string SystemLanguage { get; }
        /// <summary>"@released = yes": players may get it. Until then only the editor and development builds offer it.</summary>
        public bool IsReleased { get; }
        /// <summary>"@gendered = yes": its texts depend on the player's gender, so the first screen asks.</summary>
        public bool IsGendered { get; }

        public bool IsSource => Code == SourceCode;
        public IReadOnlyDictionary<string, string> Texts => _texts;

        public Language(string file)
        {
            var about = new Dictionary<string, string>();
            string[] lines = file.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int equals = line.IndexOf('=');
                if (equals <= 0) throw new FormatException($"Line {i + 1} isn't 'key = text': {line}");
                string key = line.Substring(0, equals).Trim();
                string text = line.Substring(equals + 1).Trim().Replace("\\n", "\n");
                if (!(key[0] == '@' ? about : _texts).TryAdd(key, text))
                    throw new FormatException($"Line {i + 1}: '{key}' is there twice.");
            }

            string About(string key) => about.TryGetValue(key, out string value) ? value : throw new FormatException($"No '{key}' line.");
            Code = About("@code");
            Name = About("@name");
            SystemLanguage = About("@system");
            IsReleased = About("@released") == "yes";
            IsGendered = About("@gendered") == "yes";
        }

        /// <summary>The text for <paramref name="key"/>: the single one, or the one for the player's gender. Null if missing or empty.</summary>
        public string Find(string key, PlayerGender gender)
        {
            if (!_texts.TryGetValue(key, out string text))
                _texts.TryGetValue(key + (gender == PlayerGender.Female ? FemaleSuffix : MaleSuffix), out text);
            return string.IsNullOrEmpty(text) ? null : text;
        }
    }
}
