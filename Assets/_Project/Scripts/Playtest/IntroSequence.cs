using System.Collections.Generic;
using RpgGame.Localization;

namespace RpgGame.Playtest
{
    /// <summary>
    /// Going through the intro screens (#36): one screen at a time, Next to the next one (on the last, it ends), Back to the
    /// previous one (not on the first), Skip to end at once. When it ends, the playtest log records how: read to the end, or skipped and where. Plain C# so it's
    /// EditMode-testable; <see cref="IntroScreensUi"/> shows it.
    /// </summary>
    public sealed class IntroSequence
    {
        private readonly IReadOnlyList<IntroScreen> _screens;

        public IntroSequence(IReadOnlyList<IntroScreen> screens)
        {
            _screens = screens;
            IsDone = screens.Count == 0;
        }

        /// <summary>The screen shown now, counted from 0.</summary>
        public int Index { get; private set; }

        public int Count => _screens.Count;
        public bool IsDone { get; private set; }

        /// <summary>Ended with Skip rather than Next on the last screen.</summary>
        public bool Skipped { get; private set; }

        public IntroScreen Current => _screens[Index];
        public bool IsFirst => Index == 0;
        public bool IsLast => Index == Count - 1;

        /// <summary>"2 of 5".</summary>
        public string PageLabel => GameText.Get("intro.page", Index + 1, Count);

        /// <summary>What the playtest log records once it ends: "read to the end", or "skipped at 2 of 5 (The world and magic)".</summary>
        public string Outcome => Skipped ? $"skipped at {Index + 1} of {Count} ({Current.Title})" : "read to the end";

        /// <summary>The next screen; on the last one, the end.</summary>
        public void Next()
        {
            if (IsDone) return;
            if (IsLast) Finish(skipped: false);
            else Index++;
        }

        /// <summary>The previous screen; nothing on the first.</summary>
        public void Back()
        {
            if (IsDone || IsFirst) return;
            Index--;
        }

        /// <summary>Ends now, wherever it is.</summary>
        public void Skip()
        {
            if (IsDone) return;
            Finish(skipped: true);
        }

        private void Finish(bool skipped)
        {
            Skipped = skipped;
            IsDone = true;
            PlaytestSession.Record(IntroText.LogKind, Outcome);
        }
    }
}
