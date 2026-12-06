using System;
using System.Globalization;
using System.IO;

namespace RpgGame.Playtest
{
    /// <summary>
    /// One playtest log file (#31): a plain text file on the tester's computer, the version at the top, then one line per
    /// event with the local time and the time since the log started. Every line is written straight to disk, so nothing is
    /// lost if the game is closed or crashes. Nothing is ever sent anywhere. Plain C# so it's EditMode-testable;
    /// <see cref="Playtest"/> owns the running game's log.
    /// </summary>
    public sealed class PlaytestLog
    {
        private readonly DateTime _start;

        public PlaytestLog(string path, string version, DateTime start)
        {
            Path = path;
            Version = version;
            _start = start;
            string folder = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(path,
                $"rpg-game playtest log, version {version}{Environment.NewLine}" +
                $"Started {start.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} (local time).{Environment.NewLine}" +
                $"Each line: local time, time since the start, what happened.{Environment.NewLine}{Environment.NewLine}");
        }

        public string Path { get; }
        public string Version { get; }

        /// <summary>The file name for a log started at <paramref name="start"/>: one file per time the game is played.</summary>
        public static string FileName(DateTime start) =>
            "playtest-log-" + start.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".txt";

        /// <summary>One line: "14:03:22  +00:05:10  Noted: The rug (rug_askew)".</summary>
        public static string FormatLine(DateTime start, DateTime now, string kind, string text)
        {
            TimeSpan since = now - start;
            if (since < TimeSpan.Zero) since = TimeSpan.Zero;
            string elapsed = $"+{(int)since.TotalHours:00}:{since.Minutes:00}:{since.Seconds:00}";
            string what = string.IsNullOrEmpty(text) ? kind : kind + ": " + text;
            return $"{now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}  {elapsed}  {what}";
        }

        public void Record(string kind, string text, DateTime now)
        {
            string line = FormatLine(_start, now, kind, Flatten(text)) + Environment.NewLine;
            try
            {
                File.AppendAllText(Path, line);
            }
            catch (IOException)
            {
                // A log the tester deleted or locked mid-game must never stop the game.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        /// <summary>One event is one line: line breaks in a text (a question that wraps) become spaces.</summary>
        private static string Flatten(string text) =>
            text?.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
    }
}
