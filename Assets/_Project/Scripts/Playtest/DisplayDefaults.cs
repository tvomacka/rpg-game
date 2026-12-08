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
            if (Application.isEditor || Application.isBatchMode || HasScreenArguments()) return;
            if (PlayerPrefs.GetString(PrefKey, string.Empty) == Application.version) return;

            int width = Display.main.systemWidth, height = Display.main.systemHeight;
            if (width > 0 && height > 0) Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
            else Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerPrefs.SetString(PrefKey, Application.version);
            PlayerPrefs.Save();
        }

        private static bool HasScreenArguments()
        {
            foreach (string arg in System.Environment.GetCommandLineArgs())
                if (arg.StartsWith("-screen-", System.StringComparison.OrdinalIgnoreCase) || arg.Equals("-popupwindow", System.StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }
}
