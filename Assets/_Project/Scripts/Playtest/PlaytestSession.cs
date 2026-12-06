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
        public const string FolderName = "playtest-logs";

        /// <summary>The log being kept; null when there is none (not chosen yet, chosen off, editor, batch mode).</summary>
        public static PlaytestLog Current { get; private set; }

        /// <summary>The tester has answered the first screen in this run, either way.</summary>
        public static bool ConsentAnswered { get; private set; }

        /// <summary>Where the logs go: <c>%USERPROFILE%\AppData\LocalLow\&lt;company&gt;\&lt;product&gt;\playtest-logs</c> on Windows.</summary>
        public static string DefaultFolder => Path.GetFullPath(Path.Combine(Application.persistentDataPath, FolderName)); // Windows slashes throughout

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
        }

        // Domain reload may be off in the editor: start every play session with no log.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            Stop();
            ConsentAnswered = false;
        }
    }
}
