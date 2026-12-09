using System;
using System.IO;
using UnityEngine;

namespace RpgGame.Playtest
{
    /// <summary>
    /// The running game's playtest log (#31). The tester chooses on the first screen (<see cref="PlaytestConsentUi"/>)
    /// whether it is kept; until then, after "off", in the editor and in batch mode, <see cref="Record"/> does nothing and
    /// no file is made. The choice holds for the rest of the run, "Start again" included.
    /// <para>
    /// What is recorded is exactly what <see cref="PlaytestConsent"/> tells the tester, so a new kind of event must be added
    /// to that text too. The game calls <see cref="Record"/> where it happens: notes added to the journal
    /// (<c>CaseRunner</c>), what is done with objects and presented to them (<c>PlayerInteractor</c>), conversations
    /// (<c>CaseDialogue</c>), questions asked and topics presented in them (<c>DialogueUi</c>), and closing the case
    /// (<c>CloseCaseUi</c>).
    /// </para>
    /// </summary>
    public static class PlaytestSession
    {
        /// <summary>The fallback folder's name, under the game's LocalLow folder (the only place before #8).</summary>
        public const string FolderName = "playtest-logs";

        /// <summary>
        /// Owner (#8): the logs go in this folder next to rpg-game.exe, so the tester finds them with the game. Made when the
        /// first log is written, and only with the log on. A build's zip never contains it (run-unity.ps1, publish-release.ps1).
        /// </summary>
        public const string GameLogsFolderName = "Game Logs";

        /// <summary>The log being kept; null when there is none (not chosen yet, chosen off, editor, batch mode).</summary>
        public static PlaytestLog Current { get; private set; }

        /// <summary>The tester has answered the first screen in this run, either way.</summary>
        public static bool ConsentAnswered { get; private set; }

        /// <summary>The game's own folder: in a build, the folder holding rpg-game.exe (the parent of its Data folder).</summary>
        public static string GameFolder => Path.GetFullPath(Path.Combine(Application.dataPath, "..")); // Windows slashes throughout

        /// <summary>The "Game Logs" folder next to the game (#8).</summary>
        public static string GameLogsFolder => Path.Combine(GameFolder, GameLogsFolderName);

        /// <summary>
        /// Where the logs go when the Game Logs folder can't be written (the game unzipped under Program Files, a read-only
        /// folder): <c>%USERPROFILE%\AppData\LocalLow\&lt;company&gt;\&lt;product&gt;\playtest-logs</c> on Windows.
        /// </summary>
        public static string FallbackFolder => Path.GetFullPath(Path.Combine(Application.persistentDataPath, FolderName));

        private static string _chosenFolder;

        /// <summary>
        /// Where the logs go in this run: the Game Logs folder next to the game if it can be written, otherwise
        /// <see cref="FallbackFolder"/> (with a warning). Chosen once per run, so the first screen and the log agree.
        /// </summary>
        public static string DefaultFolder => _chosenFolder ??= ChooseFolder(GameLogsFolder, FallbackFolder, CanWriteTo);

        /// <summary>
        /// <paramref name="gameLogs"/> if <paramref name="canWrite"/> says it can be written, otherwise <paramref name="fallback"/>,
        /// with a warning in the player log. Nothing is created here.
        /// </summary>
        public static string ChooseFolder(string gameLogs, string fallback, Func<string, bool> canWrite)
        {
            if (canWrite(gameLogs)) return gameLogs;
            Debug.LogWarning($"[Playtest] Can't write the playtest log next to the game ({gameLogs}); using {fallback} instead.");
            return fallback;
        }

        /// <summary>
        /// Whether a log could be written in <paramref name="folder"/>, without making it: a temporary file, deleted as soon
        /// as it is closed, in the folder if it exists, otherwise in its parent (where it would be made).
        /// </summary>
        public static bool CanWriteTo(string folder)
        {
            try
            {
                string probeIn = Directory.Exists(folder) ? folder : Path.GetDirectoryName(folder);
                if (string.IsNullOrEmpty(probeIn) || !Directory.Exists(probeIn)) return false;
                string probe = Path.Combine(probeIn, ".rpg-game-write-test-" + Guid.NewGuid().ToString("N") + ".tmp");
                using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or
                                          NotSupportedException or ArgumentException)
            {
                return false;
            }
        }

        /// <summary>The logs go to the fallback folder in this run (not next to the game, and not a test's folder).</summary>
        public static bool UsesFallback => string.IsNullOrEmpty(FolderOverride) && DefaultFolder != GameLogsFolder;

        /// <summary>
        /// The folder as the first screen names it (#8): "the Game Logs folder next to the game" in the usual case, the full
        /// path when the logs go anywhere else (the fallback, or a test's folder).
        /// </summary>
        public static string FolderForDisclaimer => PlaytestConsent.WhereItIs(Folder, GameLogsFolder);

        /// <summary>For tests: where <see cref="Begin"/> puts the log instead of <see cref="DefaultFolder"/>.</summary>
        public static string FolderOverride { get; set; }

        public static string Folder => string.IsNullOrEmpty(FolderOverride) ? DefaultFolder : FolderOverride;

        /// <summary>"Play with the log on": starts a new log file in <see cref="Folder"/>.</summary>
        public static PlaytestLog Begin(string version)
        {
            ConsentAnswered = true;
            if (Current != null) return Current;
            DateTime now = DateTime.Now;
            try
            {
                Current = new PlaytestLog(Path.Combine(Folder, PlaytestLog.FileName(now)), version, now);
            }
            catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && string.IsNullOrEmpty(FolderOverride) &&
                                      DefaultFolder != FallbackFolder)
            {
                // The Game Logs folder looked writable but wasn't: the fallback, as when it can't be written at all.
                Debug.LogWarning($"[Playtest] Could not create the playtest log in {Folder}: {e.Message}. Using {FallbackFolder} instead.");
                _chosenFolder = FallbackFolder;
                try
                {
                    Current = new PlaytestLog(Path.Combine(Folder, PlaytestLog.FileName(now)), version, now);
                }
                catch (Exception e2) when (e2 is IOException or UnauthorizedAccessException)
                {
                    Debug.LogWarning($"[Playtest] Could not create the playtest log in {Folder}: {e2.Message}");
                    return null;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Playtest] Could not create the playtest log in {Folder}: {e.Message}");
                return null;
            }

            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
            Record("Log started");
            return Current;
        }

        /// <summary>"Play with the log off": nothing is recorded for the rest of the run.</summary>
        public static void Decline()
        {
            ConsentAnswered = true;
            Stop();
        }

        /// <summary>Records one event (see the class summary) if a log is being kept.</summary>
        public static void Record(string kind, string text = null) => Current?.Record(kind, text, DateTime.Now);

        private static void OnQuitting() => RecordGameClosed();

        private static bool _closedRecorded;

        /// <summary>"Game closed", once: the Quit Game button records it, and so does quitting any other way (Alt+F4).</summary>
        public static void RecordGameClosed()
        {
            if (Current == null || _closedRecorded) return;
            _closedRecorded = true;
            Record("Game closed");
        }

        private static void Stop()
        {
            _closedRecorded = false;
            Application.quitting -= OnQuitting;
            Current = null;
        }

        /// <summary>For tests: forget the log and the answer, as at a fresh start.</summary>
        public static void ResetForTests()
        {
            Stop();
            ConsentAnswered = false;
            FolderOverride = null;
            _chosenFolder = null;
        }

        // Domain reload may be off in the editor: start every play session with no log.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            Stop();
            ConsentAnswered = false;
            _chosenFolder = null;
        }
    }
}
