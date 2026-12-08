namespace RpgGame.Playtest
{
    /// <summary>
    /// The playtest log's disclaimer (owner, #31): what is logged, where the file is, that nothing is sent anywhere, and
    /// that the tester chooses whether to send it back. Shown on the first screen (<see cref="PlaytestConsentUi"/>) and
    /// written word for word into HOW-TO-PLAY.txt (<see cref="HowToPlay"/>), so the two can't drift apart.
    /// <para>
    /// It must list everything <see cref="PlaytestSession.Record"/> is called for. Add a new kind of event here first.
    /// </para>
    /// </summary>
    public static class PlaytestConsent
    {
        public const string Title = "Before you play: the playtest log";
        public const string LogOnLabel = "Play with the log on";
        public const string LogOffLabel = "Play with the log off";

        /// <summary>
        /// The text, with <paramref name="folder"/> as where the log goes: the real folder on screen, a general
        /// description in HOW-TO-PLAY.txt.
        /// </summary>
        public static string Body(string folder) =>
            "This is a playtest build. While you play, it can keep a log in a text file on this computer, so we can see " +
            "where the case was clear and where you got stuck.\n\n" +
            "What the log records, each with the time: when you start and quit, whether you read the introduction or " +
            "skipped it, each note added to your journal, what " +
            "you choose to do with objects, who you talk to and the questions you ask, what you present and to whom, " +
            "your final answer and the ending you get. Nothing else: not your name, not your keystrokes, nothing about " +
            "your computer.\n\n" +
            "Where it is: " + folder + " (a new file each time you play).\n\n" +
            "Nothing is sent anywhere: the game never uses the internet. Whether you send the file back to the person " +
            "who gave you the game is up to you. You can read it first, or delete it.\n\n" +
            "You can play with the log on or off. The game is the same either way.";

        /// <summary>The folder as HOW-TO-PLAY.txt describes it (on screen, the real path is shown).</summary>
        public static string FolderForReadme(string company, string product) =>
            $"%USERPROFILE%\\AppData\\LocalLow\\{company}\\{product}\\{PlaytestSession.FolderName}";
    }
}
