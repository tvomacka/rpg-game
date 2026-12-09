using System.Collections.Generic;

namespace RpgGame.Playtest
{
    /// <summary>
    /// Keeps a per-frame error from filling the disk (owner, PR #40). Each distinct error (its type, message and stack
    /// trace) is written to the playtest log at most <see cref="MaxPerError"/> times; after that its repeats are only
    /// counted, and the count is written every <see cref="SummaryEvery"/> repeats and when the game closes. No more than
    /// <see cref="MaxEntries"/> error entries are written in one run, however many different errors there are. Plain C#,
    /// not thread-safe: the caller locks.
    /// </summary>
    public sealed class ErrorRepeats
    {
        public const int MaxPerError = 20;
        public const int MaxEntries = 200;
        public const int SummaryEvery = 1000;

        /// <summary>What to do with one error.</summary>
        public enum Verdict
        {
            /// <summary>Write it.</summary>
            Write,
            /// <summary>Write it; it is the last time this error is written (say so).</summary>
            WriteLast,
            /// <summary>Only count it.</summary>
            Count,
            /// <summary>Only count it, and write the count now (<see cref="SummaryEvery"/> repeats since the last count).</summary>
            CountAndSummarise,
        }

        private sealed class Seen
        {
            public string Message;
            public int Times;
            public int NotWritten;
        }

        private readonly Dictionary<string, Seen> _seen = new();
        private int _written;

        /// <summary>How many error entries have been written.</summary>
        public int Written => _written;

        /// <summary>
        /// One more error; <paramref name="key"/> tells repeats apart, <paramref name="message"/> names it in the counts.
        /// <paramref name="unwritten"/> is how many of its repeats have gone unwritten since its last count.
        /// </summary>
        public Verdict Next(string key, string message, out int unwritten)
        {
            if (!_seen.TryGetValue(key, out Seen seen)) _seen[key] = seen = new Seen { Message = message };
            seen.Times++;
            if (seen.Times <= MaxPerError && _written < MaxEntries)
            {
                _written++;
                unwritten = 0;
                return seen.Times == MaxPerError || _written == MaxEntries ? Verdict.WriteLast : Verdict.Write;
            }

            seen.NotWritten++;
            unwritten = seen.NotWritten;
            if (seen.NotWritten < SummaryEvery) return Verdict.Count;
            seen.NotWritten = 0;
            return Verdict.CountAndSummarise;
        }

        /// <summary>The errors with repeats not yet written as a count (message, how many), clearing them. For the game's close.</summary>
        public List<(string Message, int Times)> TakeUnwrittenCounts()
        {
            var counts = new List<(string, int)>();
            foreach (Seen s in _seen.Values)
                if (s.NotWritten > 0)
                {
                    counts.Add((s.Message, s.NotWritten));
                    s.NotWritten = 0;
                }
            return counts;
        }
    }
}
