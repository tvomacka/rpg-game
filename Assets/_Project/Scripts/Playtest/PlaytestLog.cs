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

        /// <summary>
        /// Starts the file. <paramref name="engineLogPath"/> (owner, PR #40): where Unity's own log of this run is
        /// (Player.log), so a crash the game itself can't record can be matched with it; written in the header. <paramref name="language"/> (#43): the language the game is shown in.
        /// </summary>
        public PlaytestLog(string path, string version, DateTime start, string engineLogPath = null, string language = null)
        {
            Path = path;
            Version = version;
            _start = start;
            string folder = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            string engineLog = string.IsNullOrEmpty(engineLogPath)
                ? ""
                : $"If the game crashed, Unity's own log of this run is {HideUserFolder(engineLogPath)}{Environment.NewLine}";
            File.WriteAllText(path,
                $"rpg-game playtest log, version {version}{Environment.NewLine}" +
                $"Started {start.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} (local time).{Environment.NewLine}" +
                (string.IsNullOrEmpty(language) ? "" : $"Language: {language}{Environment.NewLine}") +
                engineLog +
                $"Each line: local time, time since the start, what happened.{Environment.NewLine}{Environment.NewLine}");
        }

        /// <summary>
        /// The disclaimer promises nothing about the tester's computer, not their name: the user folder (which holds the
        /// user name) is written as %USERPROFILE% wherever it appears in a path or an error.
        /// </summary>
        public static string HideUserFolder(string text, string userFolder = null)
        {
            if (string.IsNullOrEmpty(text)) return text;
            userFolder ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrEmpty(userFolder)) return text;
            foreach (string form in new[] { userFolder, userFolder.Replace('\\', '/') })
            {
                int i;
                while ((i = text.IndexOf(form, StringComparison.OrdinalIgnoreCase)) >= 0)
                    text = text.Substring(0, i) + "%USERPROFILE%" + text.Substring(i + form.Length);
            }
            return text;
        }

        /// <summary>
        /// An error or exception (owner, PR #40), as its own entry: a first line like any event, with the scene and the
        /// time since it loaded and the version, then the message and the stack trace indented under it. Written and
        /// flushed at once, so it survives the game dying straight after.
        /// </summary>
        public void RecordError(string type, string message, string stackTrace, string scene, TimeSpan sceneTime, DateTime now,
                                bool lastTime = false)
        {
            string time = $"{sceneTime.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s";
            var sb = new System.Text.StringBuilder();
            sb.Append(FormatLine(_start, now, type, $"in {scene} at {time} after it loaded, version {Version}"))
              .Append(Environment.NewLine);
            foreach (string line in Lines(HideUserFolder(message))) sb.Append("    ").Append(line).Append(Environment.NewLine);
            foreach (string line in Lines(HideUserFolder(stackTrace))) sb.Append("      ").Append(line).Append(Environment.NewLine);
            if (lastTime)
                sb.Append($"    (This error is not written again in this run; its repeats are only counted.){Environment.NewLine}");
            Append(sb.ToString(), toDisk: true);
        }

        private static string[] Lines(string text) =>
            string.IsNullOrWhiteSpace(text)
                ? Array.Empty<string>()
                : text.TrimEnd().Replace("\r\n", "\n").Split('\n');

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
            Append(FormatLine(_start, now, kind, Flatten(text)) + Environment.NewLine);
        }

        private readonly object _write = new(); // errors can come from any thread

        /// <summary>
        /// Appends and closes the file at once, so a line is in the file before the call returns.
        /// <paramref name="toDisk"/> (errors): also flushed through the operating system's cache to the disk.
        /// </summary>
        private void Append(string text, bool toDisk = false)
        {
            try
            {
                lock (_write)
                    using (var file = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    using (var writer = new StreamWriter(file, new System.Text.UTF8Encoding(false)))
                    {
                        writer.Write(text);
                        writer.Flush();
                        if (toDisk) file.Flush(flushToDisk: true);
                    }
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
