using System;
using System.IO;
using UnityEditor;

namespace MindGame.Editor
{
    /// <summary>Keeps gameplay first and the London V3 world available for additive loading.</summary>
    public static class MindGameSceneBuildSettings
    {
        public const string GameplayScenePath = WorldSceneBuilder.SceneAssetPath;
        public const string EnvironmentScenePath = LondonSpyWorldV3SceneBuilder.ScenePath;

        public static string[] GetScenePaths()
        {
            string projectRoot = Directory.GetCurrentDirectory();
            RequireScene(projectRoot, GameplayScenePath);
            RequireScene(projectRoot, EnvironmentScenePath);
            return new[] { GameplayScenePath, EnvironmentScenePath };
        }

        public static void ConfigureEditorBuildSettings()
        {
            string[] paths = GetScenePaths();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(paths[0], true),
                new EditorBuildSettingsScene(paths[1], true)
            };
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log("[MindGameSceneBuildSettings] Active scenes: " + string.Join(", ", paths));
        }

        private static void RequireScene(string projectRoot, string scenePath)
        {
            if (!File.Exists(Path.Combine(projectRoot, scenePath)))
            {
                throw new FileNotFoundException($"Required build scene is missing: {scenePath}", scenePath);
            }
        }
    }
}
