using System;
using MindGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Choreographs IntroCutscene story beats, cinematic camera shots, Beat audio cues,
    /// [Space]/Left-Click advance, and [Esc] skip with zero per-frame GC allocations.
    /// </summary>
    public sealed class CutsceneDirectorController : MonoBehaviour
    {
        private const string FirstMissionChapterId = "ch1_foundry_whisper";
        private const string FirstMissionOpeningVideoPath = "Cutscenes/mission_01_cutscene.mp4";

        [Header("Camera Reference")]
        [SerializeField] private MonoBehaviour cinematicCameraSource;

        private ICinematicCameraController cinematicCamera;
        private ChapterDefinitionData activeChapter;
        private CutsceneBeatData[] activeBeats = Array.Empty<CutsceneBeatData>();
        private Action completionCallback;

        private int currentBeatIndex;
        private float beatElapsed;
        private float beatDuration = 4.0f;
        private bool isPlaying;
        private int lastInputTransitionFrame = -1;
        private bool videoMode;

        public bool IsPlaying => isPlaying;
        public int CurrentBeatIndex => currentBeatIndex;
        public int TotalBeats => activeBeats != null ? activeBeats.Length : 0;
        public bool IsMissionOpeningVideo => isPlaying && videoMode;

        private void Awake()
        {
            ResolveCinematicCamera();
        }

        private void Update()
        {
            TickCutscene(Time.deltaTime);
        }

        /// <summary>
        /// Wires the cinematic camera controller implementation from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(MonoBehaviour cinematicCameraComponent)
        {
            cinematicCameraSource = cinematicCameraComponent;
            cinematicCamera = cinematicCameraComponent as ICinematicCameraController;
        }

        public void SetCinematicCamera(ICinematicCameraController cameraController)
        {
            cinematicCamera = cameraController;
            cinematicCameraSource = cameraController as MonoBehaviour;
        }

        /// <summary>
        /// Begins playing the chapter's intro story beats and invokes onCompleted upon finish or skip.
        /// </summary>
        public void StartCutscene(ChapterDefinitionData chapter, Action onCompleted)
        {
            activeChapter = chapter;
            activeBeats = chapter != null && chapter.cutsceneBeats != null
                ? chapter.cutsceneBeats
                : Array.Empty<CutsceneBeatData>();
            completionCallback = onCompleted;
            lastInputTransitionFrame = Time.frameCount;

            if (activeBeats.Length == 0)
            {
                FinishCutscene();
                return;
            }

            videoMode = chapter != null &&
                        string.Equals(chapter.chapterId, FirstMissionChapterId, StringComparison.Ordinal);
            isPlaying = true;
            currentBeatIndex = 0;
            EnterCurrentBeat(instantCamera: false);
        }

        /// <summary>
        /// Steps cutscene timers and handles [Space]/LMB advance and [Esc] skip with zero GC.
        /// </summary>
        public void TickCutscene(float deltaTime)
        {
            if (!isPlaying)
            {
                return;
            }

            if (Time.frameCount != lastInputTransitionFrame)
            {
                Mouse mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    EventSystem currentEventSystem = EventSystem.current;
                    bool pointerOverUi = currentEventSystem != null && currentEventSystem.IsPointerOverGameObject();
                    if (!pointerOverUi)
                    {
                        AdvanceBeat();
                        return;
                    }
                }
            }

            if (deltaTime <= 0f)
            {
                return;
            }

            beatElapsed += deltaTime;
            if (beatElapsed >= beatDuration)
            {
                AdvanceBeat();
                return;
            }

            GameEvents.RaiseCutsceneUpdated(GetSnapshot());
        }

        /// <summary>
        /// Advances to the next cutscene beat or completes the cutscene after the final beat.
        /// </summary>
        public void AdvanceBeat()
        {
            if (!isPlaying)
            {
                return;
            }

            lastInputTransitionFrame = Time.frameCount;
            if (videoMode)
            {
                FinishCutscene();
                return;
            }

            currentBeatIndex++;
            if (activeBeats == null || currentBeatIndex >= activeBeats.Length)
            {
                FinishCutscene();
                return;
            }

            EnterCurrentBeat(instantCamera: false);
        }

        /// <summary>
        /// Skips the remaining cutscene beats and triggers the completion callback immediately.
        /// </summary>
        public void Skip()
        {
            if (!isPlaying)
            {
                return;
            }

            lastInputTransitionFrame = Time.frameCount;
            PlayAudio(AudioCueType.UiClick);
            FinishCutscene();
        }

        /// <summary>
        /// Cancels an active cutscene without invoking the completion callback (used when returning to menu).
        /// </summary>
        public void StopCutsceneSilently()
        {
            isPlaying = false;
            completionCallback = null;
            currentBeatIndex = 0;
            beatElapsed = 0f;
            activeBeats = Array.Empty<CutsceneBeatData>();
            activeChapter = null;
            videoMode = false;
            GameEvents.RaiseCutsceneUpdated(GetSnapshot());
        }

        public CutsceneOverlaySnapshot GetSnapshot()
        {
            if (!isPlaying || activeBeats == null || currentBeatIndex < 0 || currentBeatIndex >= activeBeats.Length)
            {
                return new CutsceneOverlaySnapshot
                {
                    isPlaying = false,
                    chapterTitle = activeChapter != null ? (activeChapter.title ?? string.Empty) : string.Empty,
                    locationStamp = string.Empty,
                    narrationText = string.Empty,
                    beatIndex = 0,
                    totalBeats = 0,
                    beatProgress01 = 0f,
                    artResourcePath = string.Empty,
                    videoStreamingPath = string.Empty
                };
            }

            CutsceneBeatData beat = activeBeats[currentBeatIndex];
            float safeDuration = beatDuration > 0.01f ? beatDuration : 4.0f;
            return new CutsceneOverlaySnapshot
            {
                isPlaying = true,
                chapterTitle = activeChapter != null ? (activeChapter.title ?? string.Empty) : string.Empty,
                locationStamp = beat != null ? (beat.locationStamp ?? string.Empty) : string.Empty,
                narrationText = beat != null ? (beat.narrationText ?? string.Empty) : string.Empty,
                beatIndex = currentBeatIndex,
                totalBeats = activeBeats.Length,
                beatProgress01 = Mathf.Clamp01(beatElapsed / safeDuration),
                artResourcePath = beat != null ? (beat.optionalArtResourcePath ?? string.Empty) : string.Empty,
                videoStreamingPath = videoMode ? FirstMissionOpeningVideoPath : string.Empty
            };
        }

        private void EnterCurrentBeat(bool instantCamera)
        {
            CutsceneBeatData beat = activeBeats != null && currentBeatIndex >= 0 && currentBeatIndex < activeBeats.Length
                ? activeBeats[currentBeatIndex]
                : null;

            beatElapsed = 0f;
            beatDuration = videoMode ? 3600f : (beat != null && beat.durationSeconds > 0.05f ? beat.durationSeconds : 4.0f);

            if (beat != null)
            {
                float fov = beat.cameraFov > 1f ? beat.cameraFov : 50f;
                ResolveCinematicCamera()?.SetCinematicShot(beat.cameraPosition, beat.cameraLookAt, fov, instantCamera);
            }

            if (!videoMode)
            {
                PlayAudio(AudioCueType.CutsceneBeat);
            }
            GameEvents.RaiseCutsceneUpdated(GetSnapshot());
        }

        private void FinishCutscene()
        {
            isPlaying = false;
            videoMode = false;
            Action callback = completionCallback;
            completionCallback = null;
            GameEvents.RaiseCutsceneUpdated(GetSnapshot());
            callback?.Invoke();
        }

        private ICinematicCameraController ResolveCinematicCamera()
        {
            if (cinematicCamera is UnityEngine.Object unityObj && unityObj == null)
            {
                cinematicCamera = null;
            }

            if (cinematicCamera == null && cinematicCameraSource != null)
            {
                cinematicCamera = cinematicCameraSource as ICinematicCameraController;
            }

            if (cinematicCamera == null)
            {
                ServiceRegistry.TryGet(out cinematicCamera);
            }

            return cinematicCamera;
        }

        private static void PlayAudio(AudioCueType cue)
        {
            if (ServiceRegistry.TryGet(out IAudioService audio))
            {
                audio.PlayCue(cue);
            }
        }
    }
}
