namespace RpgGame.Playtest
{
    /// <summary>
    /// HOW-TO-PLAY.txt, which the build script puts next to the game (#31): how to start, the controls and the playtest
    /// log's disclaimer, word for word as on the first screen. No spoilers: nothing about the case beyond its premise.
    /// </summary>
    public static class HowToPlay
    {
        public const string FileName = "HOW-TO-PLAY.txt";

        public static string Text(string version, string company, string product)
        {
            string nl = System.Environment.NewLine;
            string body =
                $"rpg-game, version {version}\n" +
                "A short investigation: one crime scene, about 10 to 15 minutes.\n\n" +
                "STARTING\n" +
                "Unzip the folder anywhere and run rpg-game.exe. You don't need Unity or anything else.\n" +
                "Windows may warn that the program is from an unknown publisher: choose \"More info\", then \"Run anyway\".\n\n" +
                "CONTROLS\n" +
                "- Left click the ground to walk there.\n" +
                "- Left click a person to talk, or an object to look at it (or see what you can do with it).\n" +
                "- Right click an object to see everything you can do with it.\n" +
                "- Mouse wheel: zoom in and out.\n" +
                "- J or the Journal button: your journal (Notes, and Conversations).\n" +
                "- While talking to someone or using an object, show them something from your journal: its Present button, or drag it onto the window.\n" +
                "- Number keys pick an answer; Space or Enter goes on.\n" +
                "- Esc closes a window or ends a conversation.\n" +
                "- When you think you know what happened, leave by the gate you came in by and give your account.\n" +
                "- Quit Game (top right, next to the Journal button) asks once, then quits.\n" +
                "- The game starts full screen. Alt+Enter switches between full screen and a window.\n\n" +
                "THE PLAYTEST LOG\n" +
                PlaytestConsent.Body(PlaytestConsent.FolderForReadme(company, product)) + "\n";
            return body.Replace("\n", nl);
        }
    }
}
