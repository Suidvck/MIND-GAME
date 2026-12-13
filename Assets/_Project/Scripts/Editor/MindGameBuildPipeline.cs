using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MindGame.Editor
{
    /// <summary>
    /// Cross-platform Windows Standalone64 build pipeline for MIND GAME using BuildOptions.StrictMode.
    /// </summary>
    public static class MindGameBuildPipeline
    {
        public const string OutputDirectoryRelative = "Builds/Windows64";
        public const string OutputExecutableRelative = "Builds/Windows64/MIND-GAME.exe";

        [MenuItem("MindGame/Build Windows64")]
        public static void BuildWindows64()
        {
            if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), WorldSceneBuilder.SceneAssetPath)))
            {
                PrototypeMasterBuilder.RebuildPrototypeAll();
            }

            MindGameSceneBuildSettings.ConfigureEditorBuildSettings();
            string[] scenes = MindGameSceneBuildSettings.GetScenePaths();

            string outputDir = Path.Combine(Directory.GetCurrentDirectory(), OutputDirectoryRelative);
            if (!Directory.Exists(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            BuildPlayerOptions buildOptions = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputExecutableRelative,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.StrictMode
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            BuildSummary summary = report.summary;

            string fullExePath = Path.Combine(Directory.GetCurrentDirectory(), OutputExecutableRelative);
            if (summary.result != BuildResult.Succeeded || summary.totalErrors > 0 || !File.Exists(fullExePath))
            {
                string message =
                    $"[MindGameBuildPipeline] Windows64 build failed: result={summary.result}, " +
                    $"errors={summary.totalErrors}, warnings={summary.totalWarnings}, exeExists={File.Exists(fullExePath)}";
                Debug.LogError(message);
                foreach (BuildStep step in report.steps)
                {
                    foreach (BuildStepMessage stepMessage in step.messages)
                    {
                        Debug.Log($"[MindGameBuildPipeline] {stepMessage.type} in '{step.name}': {stepMessage.content}");
                    }
                }

                throw new InvalidOperationException(message);
            }

            long sizeBytes = new FileInfo(fullExePath).Length;
            Debug.Log(
                $"[MindGameBuildPipeline] Windows64 build succeeded: path={OutputExecutableRelative}, " +
                $"sizeBytes={sizeBytes}, totalErrors={summary.totalErrors}, totalWarnings={summary.totalWarnings}, " +
                $"totalTime={summary.totalTime.TotalSeconds:F2}s");
        }
    }
}
