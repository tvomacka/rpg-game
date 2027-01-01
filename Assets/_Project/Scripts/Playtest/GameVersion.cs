using System.Text.RegularExpressions;
using RpgGame.Localization;
using UnityEngine;

namespace RpgGame.Playtest
{
    /// <summary>
    /// The game's version (#31). The one source of truth is the <c>VERSION</c> file at the repository root (semantic
    /// versioning, pre-1.0: 0.1.0 is the first playtest build). The build script copies it into
    /// <c>PlayerSettings.bundleVersion</c> with the short commit hash as build metadata (<c>0.1.0+abc1234</c>), and the
    /// game reads it back from <see cref="Application.version"/>. In the editor it is the plain <c>VERSION</c> number.
    /// </summary>
    public static class GameVersion
    {
        /// <summary>A major.minor.patch number, optionally with "+build" metadata.</summary>
        private static readonly Regex SemVer = new(@"^\d+\.\d+\.\d+(\+[0-9A-Za-z.-]+)?$");

        /// <summary>The running game's version, e.g. "0.1.0+abc1234".</summary>
        public static string Current => Application.version;

        /// <summary>How the version is shown on screen ("Version 0.1.0+abc1234").</summary>
        public static string Label => GameText.Get("first.version", Current);

        /// <summary>The version with its commit as build metadata; the plain version if there's no commit.</summary>
        public static string WithBuild(string version, string commit) =>
            string.IsNullOrWhiteSpace(commit) ? version : version + "+" + commit.Trim();

        /// <summary>A valid version: major.minor.patch, optionally with "+build".</summary>
        public static bool IsValid(string version) => version != null && SemVer.IsMatch(version);
    }
}
