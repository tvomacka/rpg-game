using UnityEngine;

namespace RpgGame.Playtest
{
    /// <summary>
    /// Full screen by default (owner, PR #34): the first time each version starts, it opens as a borderless full-screen
    /// window at the display's native resolution, whatever window size an earlier run left in Unity's saved screen
    /// settings. Alt+Enter still switches to a window, and later runs of the same version keep the tester's choice.
    /// Start arguments (<c>-screen-width</c>, <c>-screen-fullscreen</c>, …) win, and the editor and batch mode are left alone.
    /// The build sets the same defaults in PlayerSettings (<c>BuildScript</c>).
    /// </summary>
    public static class DisplayDefaults
    {
        public const string PrefKey = "rpg-game.screen-defaults-applied-for";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyOnFirstLaunch()
        {
            if (!ShouldApply(Application.isEditor, Application.isBatchMode, System.Environment.GetCommandLineArgs(),
                    PlayerPrefs.GetString(PrefKey, string.Empty), Application.version))
                return;

            int width = Display.main.systemWidth, height = Display.main.systemHeight;
            if (width > 0 && height > 0) Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
            else Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerPrefs.SetString(PrefKey, Application.version);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Whether this start applies the full-screen defaults: only in a built game started without screen arguments,
        /// the first time <paramref name="version"/> starts (<paramref name="appliedForVersion"/> is the last version they
        /// were applied for).
        /// </summary>
        public static bool ShouldApply(bool isEditor, bool isBatchMode, string[] args, string appliedForVersion, string version) =>
            !isEditor && !isBatchMode && !HasScreenArguments(args) && appliedForVersion != version;

        private static bool HasScreenArguments(string[] args)
        {
            foreach (string arg in args ?? System.Array.Empty<string>())
                if (arg.StartsWith("-screen-", System.StringComparison.OrdinalIgnoreCase) || arg.Equals("-popupwindow", System.StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }
}
