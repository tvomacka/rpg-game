using UnityEngine;
using UnityEngine.UI;

namespace RpgGame
{
    /// <summary>
    /// The one place the game UI's look is set (owner, PR #33): every text in the game UI uses <see cref="FontSize"/>, the
    /// size the dialogue with people was built with, and every UI canvas scales with the screen the same way. The scene
    /// builder and the few texts made at runtime read it from here, so sizes can't drift apart again.
    /// </summary>
    public static class UiStyle
    {
        /// <summary>Every UI text's size, at the reference resolution.</summary>
        public const int FontSize = 24;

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
