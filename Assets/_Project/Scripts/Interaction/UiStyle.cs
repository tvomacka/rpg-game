using UnityEngine;
using UnityEngine.UI;

namespace RpgGame
{
    /// <summary>
    /// The one place the game UI's look is set (owner, PR #33): every text in the game UI uses <see cref="FontSize"/>, the
    /// size the dialogue with people was built with, and every UI canvas scales with the screen the same way. The scene
    /// builder and the few texts made at runtime read it from here, so sizes can't drift apart again.
    /// <para>
    /// The font (owner, PR #34) is Noto Sans (SIL Open Font License, see CREDITS.md), at <see cref="FontAssetPath"/>. Its
    /// Regular face lists the Bold, Italic and Bold Italic faces as fallback references in its import settings, so bold and
    /// italic text, and rich text's &lt;b&gt; and &lt;i&gt;, are drawn with the real faces instead of being faked.
    /// Every text uses the Regular face plus a style; none uses Unity's built-in font.
    /// </para>
    /// </summary>
    public static class UiStyle
    {
        /// <summary>
        /// Every UI text's size, at the reference resolution (1920×1080). 20 since PR #34 (owner: about 15 % smaller than
        /// the 24 it was, and never under 18 at 1080p).
        /// </summary>
        public const int FontSize = 20;

        /// <summary>The size the UI's paddings, gaps and button heights were laid out for.</summary>
        public const int LayoutFontSize = 24;

        /// <summary>
        /// A padding, gap or button height laid out for <see cref="LayoutFontSize"/>, scaled to <see cref="FontSize"/>, so
        /// buttons and windows keep their proportions to the text when the size changes (whole pixels).
        /// </summary>
        public static float Px(float atLayoutSize) => Mathf.Round(atLayoutSize * FontSize / LayoutFontSize);

        /// <summary>A padding laid out for <see cref="LayoutFontSize"/>, scaled like <see cref="Px"/>.</summary>
        public static RectOffset Pad(int left, int right, int top, int bottom) =>
            new((int)Px(left), (int)Px(right), (int)Px(top), (int)Px(bottom));

        /// <summary>The UI font's Regular face; its other faces come with it (see the class summary).</summary>
        public const string FontAssetPath = "Assets/_Project/Art/Fonts/NotoSans/NotoSans-Regular.ttf";
        public const string FontName = "NotoSans-Regular";

        /// <summary>
        /// Every window's background (object, dialogue, journal, Close the case, the confirmations, the ending's text, Quit
        /// Game, the first screen): fully opaque, so nothing in the world or the HUD shows through text (owner, PR #34).
        /// </summary>
        public static readonly Color PanelColor = new(0.08f, 0.07f, 0.06f, 1f);

        /// <summary>A screen that covers everything (the first screen, the ending, Quit Game's question): opaque.</summary>
        public static readonly Color ScreenColor = new(0.04f, 0.035f, 0.03f, 1f);

        /// <summary>
        /// A key's label ("[J]", "[Esc]") on the controls screen (owner, PR #37): bold in this colour, so keys never look
        /// like the [Arcane Sense] and [Medicine] skill tags, which are plain text. Same size as every other text.
        /// </summary>
        public static readonly Color KeyColor = new(0.55f, 0.82f, 0.95f, 1f);

        public static readonly Vector2 ReferenceResolution = new(1920f, 1080f);
        public const float MatchWidthOrHeight = 0.5f;

        /// <summary>Sets a canvas to scale with the screen like every other UI canvas.</summary>
        public static void Apply(CanvasScaler scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = MatchWidthOrHeight;
        }
    }
}
