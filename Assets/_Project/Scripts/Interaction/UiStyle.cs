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
        /// <summary>Every UI text's size, at the reference resolution.</summary>
        public const int FontSize = 24;

        /// <summary>The UI font's Regular face; its other faces come with it (see the class summary).</summary>
        public const string FontAssetPath = "Assets/_Project/Art/Fonts/NotoSans/NotoSans-Regular.ttf";
        public const string FontName = "NotoSans-Regular";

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
