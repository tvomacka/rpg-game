using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// The UI font (owner, PR #34): Noto Sans, with real regular, bold, italic and bold-italic faces, so bold and italic
    /// text (and rich text's &lt;b&gt; and &lt;i&gt;) are never faked from the regular face. Czech letters are in every face.
    /// </summary>
    public class UiFontTests
    {
        private const string Folder = "Assets/_Project/Art/Fonts/NotoSans/";
        private const string Sample = "Hollen řekl: „Příliš žluťoučký kůň úpěl ďábelské ódy.“ ĚŠČŘŽÝÁÍÉÚŮŤĎŇ";

        private static Font Load(string face)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(Folder + "NotoSans-" + face + ".ttf");
            Assert.That(font, Is.Not.Null, $"No NotoSans-{face}.ttf");
            return font;
        }

        private static float Width(Font font, FontStyle style, string text, bool rich = false)
        {
            var settings = new TextGenerationSettings
            {
                font = font,
                fontSize = UiStyle.FontSize,
                fontStyle = style,
                richText = rich,
                scaleFactor = 1f,
                color = Color.white,
                lineSpacing = 1f,
                horizontalOverflow = HorizontalWrapMode.Overflow,
                verticalOverflow = VerticalWrapMode.Overflow,
                generationExtents = new Vector2(10000f, 1000f),
                pivot = Vector2.zero,
                textAnchor = TextAnchor.UpperLeft,
                updateBounds = true,
            };
            var gen = new TextGenerator();
            return gen.GetPreferredWidth(text, settings);
        }

        [TestCase("Bold", FontStyle.Bold)]
        [TestCase("Italic", FontStyle.Italic)]
        [TestCase("BoldItalic", FontStyle.BoldAndItalic)]
        public void AStyledText_UsesTheRealFace_NotAFakedOne(string face, FontStyle style)
        {
            Font regular = Load("Regular"), real = Load(face);
            float styled = Width(regular, style, Sample), expected = Width(real, FontStyle.Normal, Sample);
            Debug.Log($"[UiFontTests] {face}: regular+{style} = {styled}, real face = {expected}, regular = {Width(regular, FontStyle.Normal, Sample)}");
            Assert.That(styled, Is.EqualTo(expected).Within(0.5f), $"{style} text isn't drawn with NotoSans-{face}");
        }

        [TestCase("Bold", "<b>", "</b>")]
        [TestCase("Italic", "<i>", "</i>")]
        [TestCase("BoldItalic", "<b><i>", "</i></b>")]
        public void RichTextTags_UseTheRealFace(string face, string open, string close)
        {
            float tagged = Width(Load("Regular"), FontStyle.Normal, open + Sample + close, rich: true);
            Assert.That(tagged, Is.EqualTo(Width(Load(face), FontStyle.Normal, Sample)).Within(0.5f), $"{open} isn't drawn with NotoSans-{face}");
        }

        [Test]
        public void UiStyle_NamesTheRegularFace_AndEveryFaceHasTheCzechLetters()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<Font>(UiStyle.FontAssetPath), Is.SameAs(Load("Regular")));
            foreach (string face in new[] { "Regular", "Bold", "Italic", "BoldItalic" })
            {
                Font font = Load(face);
                font.RequestCharactersInTexture(Sample, UiStyle.FontSize);
                foreach (char c in Sample)
                    if (!char.IsWhiteSpace(c))
                        Assert.That(font.HasCharacter(c), Is.True, $"NotoSans-{face} has no '{c}'");
            }
        }

        /// <summary>Owner (PR #34): about 15 % smaller than 24, never under 18 px at 1080p; paddings and heights follow.</summary>
        [Test]
        public void TheSharedSize_Is20AtTheReferenceResolution_AndNeverUnder18()
        {
            Assert.That(UiStyle.FontSize, Is.EqualTo(20));
            Assert.That(UiStyle.FontSize, Is.GreaterThanOrEqualTo(18), "Owner: never under 18 px at 1080p");
            Assert.That(UiStyle.Px(UiStyle.LayoutFontSize), Is.EqualTo(UiStyle.FontSize), "Paddings and heights scale with the text");
            Assert.That(UiStyle.Px(54f), Is.EqualTo(45f));
        }

        [Test]
        public void TheOflLicence_IsNextToTheFont()
        {
            string licence = System.IO.File.ReadAllText(Folder + "OFL.txt");
            Assert.That(licence, Does.Contain("SIL Open Font License, Version 1.1"));
            Assert.That(System.IO.File.ReadAllText("CREDITS.md"), Does.Contain("Noto Sans"), "The font is credited in CREDITS.md");
        }
    }
}
