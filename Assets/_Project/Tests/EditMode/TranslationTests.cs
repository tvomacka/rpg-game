using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgGame.Investigation;
using RpgGame.Localization;
using UnityEditor;
using UnityEngine;
using Yarn.Unity;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The real language files (#43): every key the game asks for exists, a translation is only for a text there is, both
    /// versions of a gendered text are there, the blanks match, and a released language has everything. Also rule C4: no
    /// text the player reads is written in code.
    /// </summary>
    public class TranslationTests
    {
        private const string Project = "Assets/_Project/";

        /// <summary>
        /// Texts the tables don't reach yet, each moved by a follow-up PR of #43 that removes its line here. No second
        /// language can be released while one is left.
        /// </summary>
        private static readonly string[] NotInTheTablesYet =
        {
            "The introduction and the controls (IntroText)",
            "The credits' text (GameCredits.Body)",
            "The first screen's text about the log (PlaytestConsent.Body)",
            "HOW-TO-PLAY.txt (HowToPlay)",
            "The case: clues, topics, questions, endings (Data/Case)",
            "Objects and people: names, looks, actions (Data/Interactables)",
            "The hint about presenting to objects (Data/Interaction.asset)",
            "Times, ages and numbers in words: which ones the case uses",
        };

        private static IEnumerable<Language> Translations => Languages.All.Where(l => !l.IsSource);

        private static Yarn.Unity.Localization DialogueLines => AssetDatabase.FindAssets("t:YarnProject", new[] { Project })
            .Select(g => AssetDatabase.LoadAssetAtPath<YarnProject>(AssetDatabase.GUIDToAssetPath(g))).Single().baseLocalization;

        /// <summary>A gendered text's key without its .m or .f.</summary>
        private static string Plain(string key) =>
            key.EndsWith(Language.MaleSuffix) || key.EndsWith(Language.FemaleSuffix) ? key.Substring(0, key.Length - 2) : key;

        /// <summary>The English a key translates: a UI label, a line of dialogue or a data asset's field. Null if there's no such text.</summary>
        private static string EnglishOf(string key)
        {
            if (Languages.Source.Find(key, default) is { } label) return label;
            if (key.StartsWith("line:")) return DialogueLines.GetLocalizedString(key);
            if (Regex.IsMatch(key, @"^(time\.\d\d:\d\d|age\.(hours|half_days)\.\d+|number\.\d+|layers\.\d+)$")) return "";
            int dot = key.LastIndexOf('.');
            if (dot < 0) return null;
            return AssetDatabase.FindAssets("t:ScriptableObject " + key.Substring(0, dot), new[] { Project + "Data" })
                .Select(g => AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a => a.name == key.Substring(0, dot))
                .Select(a => new SerializedObject(a).FindProperty(key.Substring(dot + 1))?.stringValue)
                .FirstOrDefault();
        }

        [Test]
        public void EnglishIsReleased_AndHasAFileOfItsOwn()
        {
            Assert.That(Languages.Source.IsReleased, Is.True);
            Assert.That(Languages.All.Select(l => l.Code), Is.Unique);
        }

        [Test]
        public void EveryKeyTheGameAsksFor_HasAnEnglishText()
        {
            IEnumerable<string> inCode = Directory.GetFiles(Project + "Scripts", "*.cs", SearchOption.AllDirectories)
                .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"GameText\.Get\(""([^""]+)""[,)]").Select(m => m.Groups[1].Value));
            List<string> inScene = Regex.Matches(File.ReadAllText(Project + "Scenes/FirstCase.unity"), @"^  _key: (.+?)\r?$", RegexOptions.Multiline)
                .Select(m => m.Groups[1].Value).ToList();
            IEnumerable<string> skills = Enum.GetNames(typeof(Skill)).Select(s => "skill." + s);
            Assert.That(inScene.Count, Is.GreaterThan(20), "the scene's labels have keys");
            Assert.That(inCode.Concat(inScene).Concat(skills).Where(k => Languages.Source.Find(k, default) == null), Is.Empty);
        }

        [Test]
        public void EveryTranslation_IsOfATextThereIs_WithTheSameBlanks()
        {
            static string Blanks(string text) =>
                string.Join(" ", Regex.Matches(text, @"\{[^}]*\}").Select(m => m.Value).Distinct().OrderBy(b => b));

            var wrong = new List<string>();
            foreach (Language l in Translations)
                foreach ((string key, string text) in l.Texts.Select(t => (t.Key, t.Value)))
                {
                    string english = EnglishOf(Plain(key));
                    if (english == null) wrong.Add($"{l.Code}: '{key}' translates nothing");
                    else if (text != "" && Blanks(text) != Blanks(english)) wrong.Add($"{l.Code}: '{key}' has other blanks than \"{english}\"");
                }
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }

        [Test]
        public void AGenderedText_HasBothVersions_AndNoSingleOne()
        {
            var wrong = new List<string>();
            foreach (Language l in Languages.All)
                foreach (string key in l.Texts.Keys.Where(k => Plain(k) != k).Select(Plain).Distinct())
                {
                    if (!l.IsGendered) wrong.Add($"{l.Code}: '{key}' is gendered, but the language says @gendered = no");
                    if (l.Texts.ContainsKey(key)) wrong.Add($"{l.Code}: '{key}' has a single version too");
                    foreach (string version in new[] { key + Language.MaleSuffix, key + Language.FemaleSuffix })
                        if (!l.Texts.TryGetValue(version, out string text) || text == "") wrong.Add($"{l.Code}: '{version}' is missing");
                }
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }

        /// <summary>
        /// Switched on by the language's own file: "@released = yes" makes every gap a failure. Before that the gaps are
        /// only listed in the test's output.
        /// </summary>
        [Test]
        public void AReleasedLanguage_HasEveryText()
        {
            foreach (Language l in Translations)
            {
                List<string> missing = Languages.Source.Texts.Keys.Concat(DialogueLines.GetLineIDs())
                    .Where(k => l.Find(k, PlayerGender.Male) == null).ToList();
                string report = $"{l.Name}: {missing.Count} texts without a translation:\n  {string.Join("\n  ", missing)}\n" +
                                $"Not in the tables yet:\n  {string.Join("\n  ", NotInTheTablesYet)}";
                TestContext.WriteLine(report);
                if (l.IsReleased) Assert.That(missing.Concat(NotInTheTablesYet), Is.Empty, report);
            }
        }

        // ---------- C4: no text in code ----------

        /// <summary>C4: files that may hold sentences, and why.</summary>
        private static readonly Dictionary<string, string> MayHoldText = new()
        {
            ["Playtest/IntroText.cs"] = "not in the tables yet (NotInTheTablesYet)",
            ["Playtest/PlaytestConsent.cs"] = "not in the tables yet",
            ["Playtest/HowToPlay.cs"] = "not in the tables yet",
            ["Investigation/CaseDefinition.cs"] = "a new asset's first values; the real ones are in the data",
            ["Interaction/InteractionSettings.cs"] = "a new asset's first values",
            ["Investigation/EnglishWords.cs"] = "English times and numbers, which are built, not listed",
            ["Investigation/CaseValidation.cs"] = "messages for the author of a case",
            ["Investigation/CaseEndings.cs"] = "messages for the author of a case, and the playtest log",
            ["Investigation/DebugCaseSection.cs"] = "debug panel",
            ["Investigation/DebugSkillToggle.cs"] = "debug panel",
            ["Investigation/DebugLanguageSection.cs"] = "debug panel",
            ["Investigation/DebugPanel.cs"] = "debug panel",
            ["Interaction/ObjectActions.cs"] = "\"Look\" is only written to the playtest log",
            ["Localization/Languages.cs"] = "the playtest log's header",
            ["Playtest/IntroSequence.cs"] = "the playtest log",
            ["Playtest/PlaytestLog.cs"] = "the playtest log",
            ["Playtest/PlaytestRecorder.cs"] = "the playtest log",
            ["Playtest/PlaytestSession.cs"] = "the playtest log",
            ["Playtest/SmokeTest.cs"] = "messages for whoever runs the smoke test",
        };

        /// <summary>Single capitalised words that name an object, an animation or an input map, not something on screen.</summary>
        private static readonly HashSet<string> Names = new()
        {
            "Speed", "Idle", "Run", "Entry", "Option", "Action", "Label", "Prompt", "Options", "Heading", "Row", "Key", "Does",
            "Gameplay", "Localization",
        };

        /// <summary>Labels the scene builder may write as they are: templates the game fills in, a sign, the debug panel.</summary>
        private static readonly HashSet<string> BuilderLabels = new() { "Option", "Person", "×", "Ids: hidden (F3)" };

        [Test]
        public void C4_RuntimeCode_HoldsNoTextThePlayerReads()
        {
            var found = new List<string>();
            foreach (string file in Directory.GetFiles(Project + "Scripts", "*.cs", SearchOption.AllDirectories))
            {
                string relative = file.Replace('\\', '/').Substring((Project + "Scripts/").Length);
                if (!MayHoldText.ContainsKey(relative))
                    found.AddRange(TextsIn(File.ReadAllText(file)).Select(t => $"{relative}: \"{t}\""));
            }
            Assert.That(found, Is.Empty, "C4: put the text in Resources/Localization/en.txt and read it with GameText.\n" + string.Join("\n", found));
        }

        [Test]
        public void C4_TheSceneBuilder_WritesNoTextThePlayerReads()
        {
            var found = new List<string>();
            foreach (string file in Directory.GetFiles(Project + "Editor", "FirstCaseSceneBuilder*.cs"))
            {
                if (file.EndsWith("DebugPanel.cs")) continue;
                foreach (Match m in Regex.Matches(File.ReadAllText(file), @"(?:\bUiButton\([^;]*?|\.text\s*=\s*)\$?""([^""]+)""(?:, font\)|;)"))
                    if (!BuilderLabels.Contains(m.Groups[1].Value)) found.Add($"{Path.GetFileName(file)}: \"{m.Groups[1].Value}\"");
            }
            Assert.That(found, Is.Empty, "C4: give the label a key (UiTextButton, ShowText).\n" + string.Join("\n", found));
        }

        [Test]
        public void C4_TheCheck_SeesSentencesAndLabels_ButNotKeysNamesOrDeveloperMessages()
        {
            const string code = "[Tooltip(\"The quit button.\")] Debug.LogError($\"No case on {name}.\"); throw new Exception(\"Not here.\");\n" +
                                "// \"Just a comment.\"\na = \"quit.button\"; b = \"line:mira\"; c = \"Label\"; d = \"Quit\"; e = $\"and {n} more\"; f = \"Are you sure?\";";
            Assert.That(TextsIn(code), Is.EqualTo(new[] { "Quit", "and {n} more", "Are you sure?" }));
        }

        /// <summary>The string literals that read like text: two words or more, or one capitalised word that isn't a known name.</summary>
        private static IEnumerable<string> TextsIn(string code)
        {
            const string text = @"""(?:\\.|[^""\\])*""";
            code = Regex.Replace(code, @"\[(?:Tooltip|Header|CreateAssetMenu)\((?:[^)""]|" + text + @")*\)", "");
            code = Regex.Replace(code, @"(?:Debug\.Log\w*|new \w*Exception)\((?:[^;""]|" + text + @")*;", ";");
            foreach (string literal in CodingRuleChecksTests.StringLiterals(code))
            {
                string words = Regex.Replace(literal, @"<[^>]*>", "").Trim();
                if (Regex.IsMatch(words, @"\p{L}{2,}[,.!?:]* +[\p{L}{]|\} +\p{L}{2,}") ||
                    (Regex.IsMatch(words, @"^\(?\p{Lu}\p{Ll}+\W*$") && !Names.Contains(words)))
                    yield return literal;
            }
        }
    }
}
