using RpgGame.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Dialogue
{
    /// <summary>
    /// How an option reads in a conversation-style window: the dialogue's questions and an object's actions (owner,
    /// PR #33: consistency). Numbered; one already asked or done is dimmed, stays clickable and keeps its place. A
    /// question already asked also says "(asked)"; a done object action doesn't, because nothing was asked (owner, PR #34).
    /// Both windows style their options here, so they can't drift apart.
    /// </summary>
    public static class OptionStyle
    {
        public static string AskedMark => GameText.Get("options.asked");
        /// <summary>The object window's closing option, in the slot of the dialogue's "That's all for now": always last.</summary>
        public static string CloseLabel => GameText.Get("options.step_away");

        public static readonly Color AskedColor = new(0.62f, 0.6f, 0.56f, 1f);
        public static readonly Color OptionColor = new(1f, 0.92f, 0.7f, 1f);

        /// <summary>A dialogue question: "2. Where were you?  (asked)" once asked.</summary>
        public static string Label(int index, string text, bool asked) =>
            asked ? $"{index + 1}. {text}  {AskedMark}" : $"{index + 1}. {text}";

        /// <summary>A dialogue question, dimmed with "(asked)" once asked.</summary>
        public static void Apply(Text label, int index, string text, bool asked)
        {
            label.text = Label(index, text, asked);
            label.color = asked ? AskedColor : OptionColor;
        }

        /// <summary>An object's action: dimmed once done, with no "(asked)".</summary>
        public static void ApplyAction(Text label, int index, string text, bool done)
        {
            label.text = Label(index, text, asked: false);
            label.color = done ? AskedColor : OptionColor;
        }
    }
}
