using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgGame.Editor;
using RpgGame.Interaction;
using UnityEditor;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The scene builder only reads object content (#52, rules C3, C5, S3): the names, texts, actions, clues and dialogue
    /// nodes of the case's objects live only in their assets in Data/Interactables, and the builder never writes a copy.
    /// </summary>
    public class SceneBuilderContentTests
    {
        private const string InteractablesFolder = "Assets/_Project/Data/Interactables";
        private const string EditorFolder = "Assets/_Project/Editor";
        private const string BuilderFiles = "FirstCaseSceneBuilder*.cs";
        /// <summary>
        /// Words this long found inside an object's text are a piece of it (texts split with +). Shorter ones match by
        /// chance: the Close the case panel's title starts the gate's label, and item ids ("handkerchief") are one word.
        /// </summary>
        private const int PieceLength = 20;

        [Test]
        public void SceneBuilder_WritesNoObjectText()
        {
            var texts = new List<(string Where, string Text)>();
            foreach (InteractableDefinition d in Definitions())
            {
                Add(texts, $"{d.name}.DisplayName", d.DisplayName);
                Add(texts, $"{d.name}.InspectText", d.InspectText);
                Add(texts, $"{d.name}.DialogueNode", d.DialogueNode);
                foreach (ObjectAction a in d.Actions ?? new List<ObjectAction>())
                {
                    Add(texts, $"{d.name}.{a.Id}.Label", a.Label);
                    Add(texts, $"{d.name}.{a.Id}.Text", a.Text);
                    Add(texts, $"{d.name}.{a.Id}.UnlockText", a.UnlockText);
                    Add(texts, $"{d.name}.{a.Id}.LookTextAfter", a.LookTextAfter);
                }
            }
            Assert.That(texts, Is.Not.Empty, "the objects have texts to look for");

            var found = new List<string>();
            foreach (string file in Directory.GetFiles(EditorFolder, BuilderFiles))
            foreach (string literal in CodingRuleChecksTests.StringLiterals(File.ReadAllText(file)).Select(l => l.Trim()))
            {
                if (literal.Length == 0) continue;
                foreach ((string where, string text) in texts)
                    if (literal == text || (literal.Length >= PieceLength && literal.Contains(' ') && text.Contains(literal)))
                        found.Add($"{Path.GetFileName(file)}: \"{literal}\" is {where}");
            }

            Assert.That(found, Is.Empty,
                $"S3: object content lives only in {InteractablesFolder}; the builder reads it and writes no copy.\n" +
                string.Join("\n", found));
        }

        [Test]
        public void SceneBuilder_MissingInteractableAsset_FailsNamingIt()
        {
            var e = Assert.Throws<InvalidOperationException>(() => FirstCaseSceneBuilder.Definition("No_Such_Object"));
            Assert.That(e.Message, Does.Contain($"{InteractablesFolder}/No_Such_Object.asset"));
        }

        [Test]
        public void EveryInteractableTheBuilderPlaces_HasItsAsset()
        {
            var names = Directory.GetFiles(EditorFolder, BuilderFiles)
                .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\bDefinition\(""(\w+)""\)").Select(m => m.Groups[1].Value))
                .Distinct().ToList();
            Assert.That(names, Is.Not.Empty, "the builder places interactables");

            var missing = names.Where(n => AssetDatabase.LoadAssetAtPath<InteractableDefinition>($"{InteractablesFolder}/{n}.asset") == null);
            Assert.That(missing, Is.Empty, "the builder places objects with no asset in " + InteractablesFolder);
        }

        private static IEnumerable<InteractableDefinition> Definitions() =>
            AssetDatabase.FindAssets("t:" + nameof(InteractableDefinition), new[] { InteractablesFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<InteractableDefinition>(AssetDatabase.GUIDToAssetPath(g)));

        private static void Add(List<(string, string)> texts, string where, string text)
        {
            if (!string.IsNullOrWhiteSpace(text)) texts.Add((where, text.Trim()));
        }
    }
}
