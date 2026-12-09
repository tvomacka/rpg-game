namespace RpgGame.Playtest
{
    /// <summary>
    /// HOW-TO-PLAY.txt, which the build script puts next to the game (#31): how to start, the controls and the playtest
    /// log's disclaimer, word for word as on the first screen; the controls are the intro's controls screen (<see cref="IntroText.ControlSections"/>). No spoilers: nothing about the case beyond its premise.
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
                IntroText.ControlsPlainText() + "\n\n" +
                "THE PLAYTEST LOG\n" +
                PlaytestConsent.Body(PlaytestConsent.GameLogsDescription) + "\n\n" +
                PlaytestConsent.FallbackNote(company, product) + "\n";
            return body.Replace("\n", nl);
        }
    }
}
