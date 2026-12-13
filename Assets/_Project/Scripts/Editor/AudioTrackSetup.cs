using System;
using MindGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    public static class AudioTrackSetup
    {
        public const string MenuMusicPath = "Assets/_Project/Audio/UI/UI_Start_Game.mp3";
        public const string InMissionMusicPath = "Assets/_Project/Audio/BGM/Pink_Panther_Theme.mp3";
        public const string CaughtMusicPath = "Assets/_Project/Audio/BGM/In_Mission_Caught.mp3";
        public const string SuccessMusicPath = "Assets/_Project/Audio/SFX/Mission_Success.mp3";
        public const string FailMusicPath = "Assets/_Project/Audio/SFX/Mission_Fail.mp3";
        public const string InMissionCopyPath = "Assets/_Project/Audio/BGM/In_Mission.mp3";

        [MenuItem("MindGame/Audio/Wire Drive Audio Tracks")]
        public static void WireDriveAudioTracks()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            AudioClip menuClip = LoadClipOrThrow(MenuMusicPath);
            AudioClip inMissionClip = LoadClipOrThrow(InMissionMusicPath);
            AudioClip caughtClip = LoadClipOrThrow(CaughtMusicPath);
            AudioClip successClip = LoadClipOrThrow(SuccessMusicPath);
            AudioClip failClip = LoadClipOrThrow(FailMusicPath);
            AudioClip inMissionCopy = AssetDatabase.LoadAssetAtPath<AudioClip>(InMissionCopyPath);

            Scene scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/MindGame.unity", OpenSceneMode.Single);
            PlaceholderAudioService audio = UnityEngine.Object.FindFirstObjectByType<PlaceholderAudioService>(FindObjectsInactive.Include);
            if (audio == null)
            {
                throw new InvalidOperationException("[AudioTrackSetup] PlaceholderAudioService not found in MindGame.unity");
            }

            audio.ConfigureMusicTracks(menuClip, inMissionClip, caughtClip, successClip, failClip);
            EditorUtility.SetDirty(audio);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log(
                $"[AudioTrackSetup] Wired 5 tracks in MindGame.unity: " +
                $"menu={menuClip.name} ({menuClip.length:F1}s), " +
                $"inMission={inMissionClip.name} ({inMissionClip.length:F1}s), " +
                $"caught={caughtClip.name} ({caughtClip.length:F1}s), " +
                $"success={successClip.name} ({successClip.length:F1}s), " +
                $"fail={failClip.name} ({failClip.length:F1}s), " +
                $"inMissionCopyImported={(inMissionCopy != null)}");
        }

        private static AudioClip LoadClipOrThrow(string path)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null)
            {
                throw new InvalidOperationException($"[AudioTrackSetup] Failed to import AudioClip at: {path}");
            }

            return clip;
        }
    }
}
