using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using RpgGame.Playtest;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// Owner (PR #40): with the playtest log on, an exception nothing catches is written to it as its own entry, and one
    /// that repeats every frame is written only <see cref="ErrorRepeats.MaxPerError"/> times, then counted.
    /// </summary>
    public class PlaytestErrorLogTests
    {
        private const string Message = "Thrown on purpose by a test";
        private string _folder;

        /// <summary>Throws in every Update, as a broken component would.</summary>
        private sealed class Thrower : MonoBehaviour
        {
            public int Frames;

            private void Update()
            {
                Frames++;
                throw new InvalidOperationException(Message);
            }
        }

        [SetUp]
        public void SetUp()
        {
            PlaytestSession.ResetForTests();
            _folder = Path.Combine(Path.GetTempPath(), "rpg-game-error-log-tests-" + Guid.NewGuid().ToString("N"));
            PlaytestSession.FolderOverride = _folder;
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
            PlaytestSession.ResetForTests();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator AThrownException_IsInTheLog_AndAPerFrameOne_IsCappedAndCounted()
        {
            PlaytestLog log = PlaytestSession.Begin("0.1.0+test");
            LogAssert.ignoreFailingMessages = true; // the exceptions are the point
            var thrower = new GameObject("Thrower").AddComponent<Thrower>();
            int frames = ErrorRepeats.MaxPerError + 15;
            while (thrower.Frames < frames) yield return null;
            UnityEngine.Object.Destroy(thrower.gameObject);
            yield return null;

            string text = File.ReadAllText(log.Path);
            Assert.That(text, Does.Contain("Exception: in "), "The exception isn't in the log:\n" + text);
            Assert.That(text, Does.Contain("    InvalidOperationException: " + Message));
            Assert.That(text, Does.Contain(nameof(Thrower) + ".Update"), "No stack trace");
            Assert.That(Count(text, "    InvalidOperationException: " + Message), Is.EqualTo(ErrorRepeats.MaxPerError),
                "A per-frame exception must be written only up to the cap");

            PlaytestSession.RecordGameClosed();
            text = File.ReadAllText(log.Path);
            Assert.That(text, Does.Contain($"Error repeated: {frames - ErrorRepeats.MaxPerError} more times, not written: InvalidOperationException: {Message}"),
                "The repeats aren't counted");
        }

        private static int Count(string text, string part) => text.Split(new[] { part }, StringSplitOptions.None).Length - 1;
    }
}
