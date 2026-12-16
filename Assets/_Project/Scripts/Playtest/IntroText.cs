using System.Collections.Generic;

namespace RpgGame.Playtest
{
    /// <summary>
    /// One intro screen: its title and its text. The controls screen also has <see cref="Controls"/>, shown as headed
    /// two-column rows (key, then what it does); its <see cref="Body"/> is the same list as plain text.
    /// </summary>
    public readonly struct IntroScreen
    {
        public IntroScreen(string title, string body, IReadOnlyList<ControlSection> controls = null)
        {
            Title = title;
            Body = body;
            Controls = controls;
        }

        public string Title { get; }
        public string Body { get; }
        public IReadOnlyList<ControlSection> Controls { get; }
    }

    /// <summary>One control: what you press or click (a key in square brackets, "[J]"), and what it does.</summary>
    public readonly struct ControlLine
    {
        public ControlLine(string label, string does)
        {
            Label = label;
            Does = does;
        }

        public string Label { get; }
        public string Does { get; }

        /// <summary>A key binding: its label is a key in square brackets, drawn in <see cref="UiStyle.KeyColor"/>.</summary>
        public bool IsKey => Label.StartsWith("[");
    }

    /// <summary>A heading and its controls.</summary>
    public readonly struct ControlSection
    {
        public ControlSection(string heading, params ControlLine[] lines)
        {
            Heading = heading;
            Lines = lines;
        }

        public string Heading { get; }
        public IReadOnlyList<ControlLine> Lines { get; }
    }


    /// <summary>
    /// Every word of the intro screens (#36), in one place: who you are, the world and magic, how spells are cast, the
    /// case and the controls, shown in that order after the playtest log's first screen (<see cref="IntroScreensUi"/>).
    /// <para>
    /// The magic screens explain only the known rules the owner chose (2026-12-08, PR #37): what quintessence is, that a
    /// mage draws a diagram and the spell draws from what is around it, people and animals last, that only mages make
    /// diagrams and scrolls, that a scroll works once for anyone, that a diagram can be set to go off on its own, that a
    /// spell meant for one person needs something from their body, that a spell can exploit a weakness, and the signs
    /// each school leaves on the one it strikes, all four evenly (decision: life-sign-taught, #69). In general
    /// terms only, in the Close the case panel's own words. Never how far the draw reaches, nothing from DESIGN.md §3.7's
    /// discoverable rules, and nothing about this case beyond its premise: <c>IntroScreensTests</c> checks it.
    /// </para>
    /// <para>
    /// The player-facing word is "spell", never "working" (owner, PR #37). The world's terms used in play (spell, draw,
    /// trace, aftertrace, the schools, Arcane Sense, Medicine) are explained here in the game's own words. The controls
    /// are HOW-TO-PLAY.txt's, word for word (<see cref="HowToPlay"/>). The credits are not part of the intro: they are
    /// <see cref="GameCredits"/>, opened from the first screen and the ending.
    /// </para>
    /// </summary>
    public static class IntroText
    {
        public const string NextLabel = "Next";
        public const string LastLabel = "Begin";
        public const string BackLabel = "Back";
        public const string SkipLabel = "Skip the introduction";

        /// <summary>The playtest log's kind for how the intro ended.</summary>
        public const string LogKind = "Introduction";

        public const string MouseHeading = "Mouse Controls";
        public const string KeysHeading = "Key Bindings";
        public const string MechanismsHeading = "Game Mechanisms";

        /// <summary>
        /// The controls (owner, PR #37): three headed sections, one control per line, every key in square brackets. The
        /// intro's controls screen shows them as two columns; HOW-TO-PLAY.txt has the same list as plain text
        /// (<see cref="ControlsPlainText"/>).
        /// </summary>
        public static readonly IReadOnlyList<ControlSection> ControlSections = new[]
        {
            new ControlSection(MouseHeading,
                new ControlLine("Left click the ground", "Walk there"),
                new ControlLine("Left click a person", "Talk to them"),
                new ControlLine("Click an object", "Look at it; its window lists what else you can do"),
                new ControlLine("Mouse wheel", "Zoom in and out")),
            new ControlSection(KeysHeading,
                new ControlLine("[J]", "Journal"),
                new ControlLine("[1-9]", "Pick an answer"),
                new ControlLine("[Space] / [Enter]", "Go on"),
                new ControlLine("[Esc]", "Close a window or end a conversation"),
                new ControlLine("[Alt+Enter]", "Full screen or window")),
            new ControlSection(MechanismsHeading,
                new ControlLine("Journal", "Your notes and conversations; the Journal button, top right"),
                new ControlLine("Present", "While talking or using an object: drag a topic from the journal onto the window"),
                new ControlLine("The gate", "When you know what happened, leave by it and give your account"),
                new ControlLine("Quit Game", "Top right; asks once, then quits")),
        };

        /// <summary>The controls as plain text: each heading, then one line per control, the label padded to a column.</summary>
        public static string ControlsPlainText()
        {
            int width = 0;
            foreach (ControlSection s in ControlSections)
                foreach (ControlLine l in s.Lines)
                    width = System.Math.Max(width, l.Label.Length);
            var parts = new List<string>();
            foreach (ControlSection s in ControlSections)
            {
                var lines = new List<string> { s.Heading };
                foreach (ControlLine l in s.Lines) lines.Add(l.Label.PadRight(width + 3) + l.Does);
                parts.Add(string.Join("\n", lines));
            }

            return string.Join("\n\n", parts);
        }

        public const string WhoYouAreTitle = "Who you are";
        public const string WorldTitle = "The world and magic";
        public const string CastingTitle = "How spells are cast";
        public const string CaseTitle = "The case";
        public const string ControlsTitle = "Controls";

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
                "To cast a spell, a mage draws a diagram. When the spell fires, it draws the quintessence it needs from " +
                "whatever is around the diagram. That draw leaves a trace: what it took from withers, spoils or wears " +
                "out. It takes from people and animals last. Someone who was near a spell as it fired can carry a faint " +
                "trace of it for a while: an aftertrace.\n\n" +
                "Every spell belongs to one of four schools of magic: Life (the body's strength and health), Mind " +
                "(memory and feeling), Matter (objects and materials) and Sight (illusions).\n\n" +
                "Each school leaves its own signs on the one it strikes. Life takes the strength out of a body: someone " +
                "killed by a Life spell is pale and has no mark on them, as if the body had simply given out. Mind " +
                "leaves nausea, lost time and confusion. Matter leaves things warped, fused or unnaturally clean. Sight " +
                "leaves a faint shimmer, and witnesses who repeat the same detail word for word."),

            new IntroScreen(CastingTitle,
                "Only a trained mage can draw a diagram that works, or make a scroll: a diagram that can be carried. " +
                "Anyone can use a scroll by following it, but only once; it is used up.\n\n" +
                "A spell doesn't need anyone there when it fires. Its diagram can be set to go off on its own, when " +
                "something sets it off.\n\n" +
                "A spell meant for one particular person needs something from that person's body put into its diagram: " +
                "hair, blood, nails or the like. Without it, the spell strikes whoever sets it off.\n\n" +
                "A spell can also exploit a weakness its target already has. Then it takes far less to do harm."),

            new IntroScreen(CaseTitle,
                "Aldric, a cloth merchant, has been found dead in his study. The town healer says he died a natural " +
                "death. His sister doesn't believe it, and she has sent for you.\n\n" +
                "Find out what happened to Aldric. Look around his house and yard, and talk to the people you find " +
                "there. What you learn goes into your journal.\n\n" +
                "When you think you know, leave by the gate you came in by and give your account. Once you have given " +
                "it, it stands."),

            new IntroScreen(ControlsTitle, ControlsPlainText(), ControlSections),
        };
    }

    /// <summary>
    /// The credits (#36, owner PR #37): every third-party work in the game, in short (CREDITS.md has the details). Opened
    /// from the first screen and from the ending (<see cref="CreditsUi"/>); not part of the intro.
    /// </summary>
    public static class GameCredits
    {
        public const string Title = "Credits";
        public const string OpenLabel = "Credits";
        public const string BackLabel = "Back";

        public const string Body =
            "3D models and animations: KayKit by Kay Lousberg (kaylousberg.com), CC0 1.0.\n\n" +
            "Font: Noto Sans by the Noto Project Authors, SIL Open Font License 1.1.\n\n" +
            "Dialogue: Yarn Spinner, copyright Yarn Spinner Pty. Ltd., MIT License.\n\n" +
            "Made with Unity.";
    }
}
