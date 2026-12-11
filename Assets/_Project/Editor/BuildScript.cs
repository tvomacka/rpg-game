using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using RpgGame.Playtest;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RpgGame.Editor
{
    /// <summary>
    /// The playtest build (#31): a Windows 64-bit <b>release</b> build of FirstCase in
    /// <c>Builds/rpg-game-&lt;version&gt;-win64/</c>, with HOW-TO-PLAY.txt next to the exe. A release build has no debug
    /// panel and no F1–F4 (<see cref="Investigation.DebugPanel"/> switches itself off when <c>Debug.isDebugBuild</c> is false).
    /// <para>
    /// The version comes from the <c>VERSION</c> file at the repository root, the one source of truth. The build sets
    /// <c>PlayerSettings.bundleVersion</c> to it plus the short commit hash (<c>0.1.0+abc1234</c>; <c>.dirty</c> is added
    /// if tracked files have uncommitted changes) and sets it back to the plain number afterwards, so ProjectSettings
    /// always holds the <c>VERSION</c> number.
    /// </para>
    /// Normally run by <c>run-unity.ps1 -Build</c>, which then smoke-tests the exe and zips the folder. From the editor:
    /// <b>RpgGame → Build Windows Release</b>. Batch mode:
    /// <c>Unity.exe -batchmode -nographics -projectPath . -executeMethod RpgGame.Editor.BuildScript.BuildWindowsFromCommandLine</c>
    /// </summary>
    public static class BuildScript
    {
        public const string ProductSlug = "rpg-game";
        public const string ExeName = "rpg-game.exe";
        public const string BuildsFolder = "Builds";
        public const string VersionFileName = "VERSION";

        public static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        /// <summary>The build's folder (and zip) name: "rpg-game-0.1.0-win64".</summary>
        public static string BuildName(string version) => $"{ProductSlug}-{version}-win64";

        /// <summary>The plain version in the <c>VERSION</c> file ("0.1.0"). Throws if it's missing or not major.minor.patch.</summary>
        public static string ReadVersion()
        {
            string path = Path.Combine(RepoRoot, VersionFileName);
            if (!File.Exists(path)) throw new InvalidOperationException($"No {VersionFileName} file at {path}.");
            string version = File.ReadAllText(path).Trim();
            if (!GameVersion.IsValid(version) || version.Contains('+'))
                throw new InvalidOperationException($"{VersionFileName} must hold a plain major.minor.patch version (like 0.1.0), not '{version}'.");
            return version;
        }

        [MenuItem("RpgGame/Build Windows Release")]
        public static void BuildFromMenu()
        {
            string exe = BuildWindows();
            EditorUtility.RevealInFinder(exe);
        }

        public static void BuildWindowsFromCommandLine()
        {
            try
            {
                BuildWindows();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[BuildScript] FAILED: " + e.Message);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Builds the game and returns the exe's path. Throws if anything fails.</summary>
        public static string BuildWindows()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException(MissingModuleMessage());

            string version = ReadVersion();
            // run-unity.ps1 passes the commit as it was before Unity started: Unity itself rewrites settings files
            // (URP assets, ProjectSettings) while it runs, which would make every build look ".dirty".
            string commit = CommandLineValue(CommitArg);
            if (string.IsNullOrEmpty(commit))
            {
                commit = Git("rev-parse --short HEAD");
                if (commit != null && !string.IsNullOrEmpty(Git("status --porcelain --untracked-files=no"))) commit += ".dirty";
            }
            string fullVersion = GameVersion.WithBuild(version, commit);

            string outDir = StagingFolder(version, commit);
            string exe = Path.Combine(outDir, ExeName);
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new InvalidOperationException("No scenes are enabled in the build settings.");

            SwitchOffUnityServices("before the build");
            ApplyScreenDefaults();
            PlayerSettings.bundleVersion = fullVersion;
            try
            {
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = exe,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None, // release: no development build, so no debug panel
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException($"The build {report.summary.result} with {report.summary.totalErrors} error(s); see the log above.");
            }
            finally
            {
                PlayerSettings.bundleVersion = version; // ProjectSettings keeps the plain VERSION number
                SwitchOffUnityServices("after the build"); // the build has been seen to switch Unity Connect on
                AssetDatabase.SaveAssets();
            }

            // Burst's debug information isn't for players ("DoNotShip").
            foreach (string dir in Directory.GetDirectories(outDir, "*DoNotShip")) Directory.Delete(dir, recursive: true);
            File.WriteAllText(Path.Combine(outDir, HowToPlay.FileName),
                HowToPlay.Text(fullVersion, PlayerSettings.companyName, PlayerSettings.productName));

            File.WriteAllText(Path.Combine(RepoRoot, BuildsFolder, LastBuildFile), outDir);
            Debug.Log($"[BuildScript] Built version {fullVersion}: {exe}");
            return exe;
        }

        /// <summary>Names the folder of the latest build (run-unity.ps1 zips it, publish-release.ps1 checks it).</summary>
        public const string LastBuildFile = "last-build.txt";

        /// <summary>
        /// Where a build goes (owner, PR #34): a fresh folder under <c>Builds/staging/</c> per build, never the folder of an
        /// earlier build, so a copy of the game someone is playing never blocks a build. Earlier staging folders are removed
        /// when nothing has them open; the zip still unzips into <c>rpg-game-&lt;version&gt;-win64/</c>.
        /// </summary>
        private static string StagingFolder(string version, string commit)
        {
            string staging = Path.Combine(RepoRoot, BuildsFolder, "staging");
            RemoveOldStagingFolders(staging);
            return StagingPath(staging, version, commit, DateTime.Now);
        }

        /// <summary>A new build's folder under <paramref name="staging"/>: one per commit and second, then the build's name.</summary>
        public static string StagingPath(string staging, string version, string commit, DateTime time) =>
            Path.Combine(staging, (commit ?? "local") + "-" + time.ToString("yyyyMMdd-HHmmss"), BuildName(version));

        /// <summary>Removes earlier builds' folders under <paramref name="staging"/>, keeping any that something has open.</summary>
        public static void RemoveOldStagingFolders(string staging)
        {
            if (!Directory.Exists(staging)) return;
            foreach (string old in Directory.GetDirectories(staging))
                try
                {
                    Directory.Delete(old, recursive: true);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Debug.Log($"[BuildScript] Kept {old}: it is in use ({e.Message}).");
                }
        }

        /// <summary>
        /// The disclaimer promises that nothing is sent anywhere, so no Unity cloud service may be on in the build:
        /// Unity Connect, Analytics, Engine Diagnostics, Cloud Diagnostics (crash reporting) and performance reporting.
        /// Sets each off in <c>ProjectSettings/UnityConnectSettings.asset</c> and logs what it had to change.
        /// </summary>
        public static readonly string[] ServiceFlags =
        {
            "m_Enabled",
            "InsightsSettings.m_EngineDiagnosticsEnabled",
            "InsightsSettings.m_Enabled",
            "CrashReportingSettings.m_EnableCloudDiagnosticsReporting",
            "UnityAnalyticsSettings.m_Enabled",
            "UnityPurchasingSettings.m_Enabled",
            "UnityAdsSettings.m_Enabled",
            "PerformanceReportingSettings.m_Enabled",
        };

        private static void SwitchOffUnityServices(string when)
        {
            UnityEngine.Object settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/UnityConnectSettings.asset").FirstOrDefault();
            if (settings == null) throw new InvalidOperationException("Can't read ProjectSettings/UnityConnectSettings.asset to check that Unity's services are off.");
            var so = new SerializedObject(settings);
            foreach (string path in ServiceFlags)
            {
                SerializedProperty p = so.FindProperty(path);
                if (p == null) throw new InvalidOperationException($"UnityConnectSettings has no '{path}'; check BuildScript.ServiceFlags against this Unity version.");
                bool isInt = p.propertyType == SerializedPropertyType.Integer;
                if (isInt ? p.intValue == 0 : !p.boolValue) continue;
                if (isInt) p.intValue = 0;
                else p.boolValue = false;
                Debug.LogWarning($"[BuildScript] Switched off {path} in UnityConnectSettings {when}: the playtest build sends nothing anywhere.");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Full screen by default (owner, PR #34): a borderless full-screen window at the display's native resolution;
        /// Alt+Enter switches to a resizable window. <see cref="DisplayDefaults"/> makes the first launch of each version
        /// ignore a window size saved by an earlier run.
        /// </summary>
        public static void ApplyScreenDefaults()
        {
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.resizableWindow = true;
        }

        private static string MissingModuleMessage()
        {
            ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            string module = backend == ScriptingImplementation.IL2CPP ? "Windows Build Support (IL2CPP)" : "Windows Build Support (Mono)";
            return $"{module} is not installed for Unity {Application.unityVersion}, so a Windows build can't be made. " +
                   $"Add it in Unity Hub > Installs > {Application.unityVersion} > (gear) Add modules > {module}, then run the build again.";
        }

        /// <summary>"-buildCommit abc1234" (or "abc1234.dirty"): the build metadata, from run-unity.ps1.</summary>
        public const string CommitArg = "-buildCommit";

        private static string CommandLineValue(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        /// <summary>Runs git in the repository; its trimmed output, or null if git isn't there or fails.</summary>
        private static string Git(string args)
        {
            try
            {
                var psi = new ProcessStartInfo("git", args)
                {
                    WorkingDirectory = RepoRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using Process p = Process.Start(psi);
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(10000);
                return p.ExitCode == 0 ? output.Trim() : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BuildScript] git {args} failed: {e.Message}");
                return null;
            }
        }
    }
}
