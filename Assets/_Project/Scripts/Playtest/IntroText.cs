using System.Collections.Generic;

namespace RpgGame.Playtest
{
    /// <summary>One intro screen: its title and its text.</summary>
    public readonly struct IntroScreen
    {
        public IntroScreen(string title, string body)
        {
            Title = title;
            Body = body;
        }

        public string Title { get; }
        public string Body { get; }
    }

    /// <summary>
    /// Every word of the intro screens (#36), in one place: who you are, the world and magic, the case, the controls and
    /// the credits, shown in that order after the playtest log's first screen (<see cref="IntroScreensUi"/>).
    /// <para>
    /// The magic screen explains only the known rules the owner chose (2026-12-08): what quintessence is, that a mage draws
    /// a diagram and the working draws from what is around it, people and animals last, that only mages make diagrams and
    /// scrolls, and that a scroll works once for anyone. Never how far the draw reaches, nothing from DESIGN.md §3.7's
    /// discoverable rules, and nothing about this case beyond its premise: <c>IntroScreensTests</c> checks it.
    /// </para>
    /// <para>
    /// The world's terms used in play (working, draw, trace, aftertrace, the schools, Arcane Sense, Medicine) are explained
    /// here in the game's own words. The controls are HOW-TO-PLAY.txt's, word for word (<see cref="HowToPlay"/>).
    /// </para>
    /// </summary>
    public static class IntroText
    {
        public const string NextLabel = "Next";
        public const string LastLabel = "Begin";
        public const string SkipLabel = "Skip the introduction";

        /// <summary>The playtest log's kind for how the intro ended.</summary>
        public const string LogKind = "Introduction";

        /// <summary>The controls, one per line: the intro's controls screen and HOW-TO-PLAY.txt both show these.</summary>
        public static readonly IReadOnlyList<string> Controls = new[]
        {
            "Left click the ground to walk there.",
            "Left click a person to talk to them.",
            "Left or right click an object to look at it; its window lists what else you can do with it.",
            "Mouse wheel: zoom in and out.",
            "J or the Journal button: your journal (Notes, and Conversations).",
            "While talking to someone or using an object, show them something from your journal: its Present button, or drag it onto the window.",
            "Number keys pick an answer; Space or Enter goes on.",
            "Esc closes a window or ends a conversation.",
            "When you think you know what happened, leave by the gate you came in by and give your account.",
            "Quit Game (top right, next to the Journal button) asks once, then quits.",
            "The game starts full screen. Alt+Enter switches between full screen and a window.",
        };

        /// <summary>The controls as a list, "- " before each line.</summary>
        public static string ControlsList() => "- " + string.Join("\n- ", Controls);

        public const string WhoYouAreTitle = "Who you are";
        public const string WorldTitle = "The world and magic";
        public const string CaseTitle = "The case";
        public const string ControlsTitle = "Controls";
        public const string CreditsTitle = "Credits";

        public static readonly IReadOnlyList<IntroScreen> Screens = new[]
        {
            new IntroScreen(WhoYouAreTitle,
                "You are an investigator of crimes involving magic. People send for you when something may have been " +
                "done by magic.\n\n" +
                "You are trained in two skills. Arcane Sense lets you feel the traces magic leaves on places, things and " +
                "people, and tell roughly how old they are. Medicine lets you read the signs on a body, or on someone " +
                "alive. What only a skill shows you is marked [Arcane Sense] or [Medicine].\n\n" +
                "Your skills show you what is there. What it means is for you to work out: no skill and no spell can " +
                "tell you who did it."),

            new IntroScreen(WorldTitle,
                "All magic runs on quintessence, which is in everything: people, animals, plants, food, wood, metal, even " +
                "stone. Magic can't make it; it can only move it.\n\n" +
                "A spell is called a working. To cast one, a mage draws a diagram. When the diagram fires, the working " +
                "draws the quintessence it needs from whatever is around the diagram. That draw leaves a trace: what it " +
                "took from withers, spoils or wears out. It takes from people and animals last.\n\n" +
                "Only a trained mage can draw a diagram that works, or make a scroll: a diagram that can be carried. " +
                "Anyone can use a scroll by following it, but only once; it is used up.\n\n" +
                "Every working belongs to one of four schools of magic: Life (the body's strength and health), Mind " +
                "(memory and feeling), Matter (objects and materials) and Sight (illusions). Someone who was near a " +
                "working can carry a faint trace of it for a while: an aftertrace."),

            new IntroScreen(CaseTitle,
                "Aldric, a cloth merchant, has been found dead in his study. The town healer says he died a natural " +
                "death. His sister doesn't believe it, and she has sent for you.\n\n" +
                "Find out what happened to Aldric. Look around his house and yard, and talk to the people you find " +
                "there. What you learn goes into your journal.\n\n" +
                "When you think you know, leave by the gate you came in by and give your account. Once you have given " +
                "it, it stands."),

            new IntroScreen(ControlsTitle, ControlsList()),

            new IntroScreen(CreditsTitle,
                "3D models and animations: KayKit by Kay Lousberg (kaylousberg.com), CC0 1.0.\n\n" +
                "Font: Noto Sans by the Noto Project Authors, SIL Open Font License 1.1.\n\n" +
                "Dialogue: Yarn Spinner, copyright Yarn Spinner Pty. Ltd., MIT License.\n\n" +
                "Made with Unity."),
        };
    }
}
