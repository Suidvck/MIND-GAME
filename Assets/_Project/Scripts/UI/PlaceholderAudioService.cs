using MindGame.Core;
using UnityEngine;

namespace MindGame.UI
{
    /// <summary>
    /// Procedural Web/PCM AudioClip synthesizer and pooled AudioSource player implementing IAudioService.
    /// Zero external audio assets and zero per-frame allocations.
    /// </summary>
    public sealed class PlaceholderAudioService : MonoBehaviour, IAudioService
    {
        private const int SampleRate = 22050;
        private const int CueCount = 28;
        private static PlaceholderAudioService instance;

        [SerializeField] private AudioSource[] audioSourcePool;
        [SerializeField] [Range(0f, 1f)] private float masterVolume = 0.45f;
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioClip backgroundMusic;
        [SerializeField] private AudioClip menuMusic;
        [SerializeField] private AudioClip caughtMusic;
        [SerializeField] private AudioClip missionSuccessMusic;
        [SerializeField] private AudioClip missionFailMusic;
        [SerializeField] [Range(0f, 1f)] private float backgroundMusicVolume = 0.12f;

        private AudioClip[] cueClips;
        private int nextPoolIndex;
        private bool clipsInitialized;
        private AudioClip currentMusicClip;
        private bool endTrackActive;

        public int SynthesizedCueCount => cueClips != null ? cueClips.Length : 0;

        public bool HasClipForCue(AudioCueType cue)
        {
            if (!clipsInitialized || cueClips == null)
            {
                InitializeProceduralClips();
            }

            int idx = (int)cue;
            return idx >= 0 && idx < cueClips.Length && cueClips[idx] != null;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            ServiceRegistry.Register<IAudioService>(this);
            EnsureAudioSourcePool();
            InitializeProceduralClips();
            StartBackgroundMusic();
        }

        private void Start()
        {
            if (instance != this) return;
            ServiceRegistry.Register<IAudioService>(this);
            EnsureAudioSourcePool();
            InitializeProceduralClips();
            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                HandlePhaseChanged(session.CurrentPhase);
            }
            else
            {
                StartBackgroundMusic();
            }
        }

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnGameEnded += HandleGameEnded;
        }

        private void OnDisable()
        {
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnGameEnded -= HandleGameEnded;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                ServiceRegistry.Unregister<IAudioService>(this);
                instance = null;
            }
            if (cueClips == null)
            {
                return;
            }

            for (int i = 0; i < cueClips.Length; i++)
            {
                AudioClip clip = cueClips[i];
                if (clip != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(clip);
                    }
                    else
                    {
                        DestroyImmediate(clip);
                    }

                    cueClips[i] = null;
                }
            }

            clipsInitialized = false;
        }

        /// <summary>
        /// Wires the pooled AudioSource array and master volume from UISceneBuilder or tests.
        /// </summary>
        public void ConfigureReferences(AudioSource[] sources, float volume = 0.45f,
            AudioSource music = null, AudioClip musicClip = null, float musicVolume = 0.12f)
        {
            audioSourcePool = sources;
            masterVolume = Mathf.Clamp01(volume);
            musicSource = music;
            backgroundMusic = musicClip;
            backgroundMusicVolume = Mathf.Clamp01(musicVolume);
            StartBackgroundMusic();
        }

        public void ConfigureMusicTracks(AudioClip menu, AudioClip inMission, AudioClip caught, AudioClip success, AudioClip fail)
        {
            menuMusic = menu;
            backgroundMusic = inMission;
            caughtMusic = caught;
            missionSuccessMusic = success;
            missionFailMusic = fail;
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (musicSource == null)
            {
                return;
            }

            switch (phase)
            {
                case GamePhase.MainMenu:
                case GamePhase.ChapterSelect:
                    endTrackActive = false;
                    PlayMusicTrack(menuMusic != null ? menuMusic : backgroundMusic, true, backgroundMusicVolume);
                    break;

                case GamePhase.IntroCutscene:
                    endTrackActive = false;
                    StopMusic();
                    break;

                case GamePhase.AlleyCombat:
                case GamePhase.BackroomCombat:
                case GamePhase.PolicePursuit:
                    endTrackActive = false;
                    PlayMusicTrack(caughtMusic != null ? caughtMusic : backgroundMusic, true, Mathf.Clamp01(backgroundMusicVolume * 1.15f));
                    break;

                case GamePhase.GameOverWin:
                    endTrackActive = true;
                    PlayMusicTrack(missionSuccessMusic, false, Mathf.Clamp01(backgroundMusicVolume * 1.6f));
                    break;

                case GamePhase.GameOverLose:
                    endTrackActive = true;
                    PlayMusicTrack(missionFailMusic, false, Mathf.Clamp01(backgroundMusicVolume * 1.6f));
                    break;

                case GamePhase.TownExploration:
                case GamePhase.DialogueOverlay:
                case GamePhase.LureLeadingToAlley:
                case GamePhase.PlantingFakeIntel:
                case GamePhase.TheftQuickTimeEvent:
                    endTrackActive = false;
                    PlayMusicTrack(backgroundMusic, true, backgroundMusicVolume);
                    break;
            }
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            endTrackActive = true;
            AudioClip clip = won ? missionSuccessMusic : missionFailMusic;
            PlayMusicTrack(clip, false, Mathf.Clamp01(backgroundMusicVolume * 1.6f));
        }

        private void StartBackgroundMusic()
        {
            if (musicSource == null || backgroundMusic == null || endTrackActive) return;
            PlayMusicTrack(backgroundMusic, true, backgroundMusicVolume);
        }

        private void PlayMusicTrack(AudioClip clip, bool loop, float volume)
        {
            if (musicSource == null) return;
            if (clip == null)
            {
                StopMusic();
                return;
            }

            musicSource.playOnAwake = false;
            musicSource.loop = loop;
            musicSource.spatialBlend = 0f;
            musicSource.volume = Mathf.Clamp01(volume);

            if (currentMusicClip == clip && musicSource.clip == clip && (!loop || musicSource.isPlaying))
            {
                return;
            }

            currentMusicClip = clip;
            musicSource.clip = clip;
            if (Application.isPlaying)
            {
                musicSource.Play();
            }
        }

        private void StopMusic()
        {
            if (musicSource == null) return;
            musicSource.Stop();
            currentMusicClip = null;
        }

        /// <summary>
        /// Plays the procedural audio cue for the given AudioCueType using the pooled AudioSources.
        /// </summary>
        public void PlayCue(AudioCueType cue)
        {
            if (!clipsInitialized || cueClips == null)
            {
                InitializeProceduralClips();
            }

            int cueIndex = (int)cue;
            if (cueIndex < 0 || cueIndex >= cueClips.Length)
            {
                return;
            }

            AudioClip clip = cueClips[cueIndex];
            if (clip == null)
            {
                return;
            }

            AudioSource source = AcquireAudioSource();
            if (source == null || !source.enabled || !source.gameObject.activeInHierarchy)
            {
                return;
            }

            source.PlayOneShot(clip, masterVolume);
        }

        private AudioSource AcquireAudioSource()
        {
            if (audioSourcePool == null || audioSourcePool.Length == 0)
            {
                EnsureAudioSourcePool();
            }

            if (audioSourcePool == null || audioSourcePool.Length == 0)
            {
                return null;
            }

            int count = audioSourcePool.Length;
            for (int i = 0; i < count; i++)
            {
                AudioSource candidate = audioSourcePool[i];
                if (candidate != null && candidate.enabled && candidate.gameObject.activeInHierarchy && !candidate.isPlaying)
                {
                    return candidate;
                }
            }

            for (int i = 0; i < count; i++)
            {
                int idx = (nextPoolIndex + i) % count;
                AudioSource candidate = audioSourcePool[idx];
                if (candidate != null && candidate.enabled && candidate.gameObject.activeInHierarchy)
                {
                    nextPoolIndex = (idx + 1) % count;
                    return candidate;
                }
            }

            return null;
        }

        private void EnsureAudioSourcePool()
        {
            if (audioSourcePool != null && audioSourcePool.Length > 0)
            {
                for (int i = 0; i < audioSourcePool.Length; i++)
                {
                    if (audioSourcePool[i] != null)
                    {
                        return;
                    }
                }
            }

            const int fallbackPoolSize = 4;
            audioSourcePool = new AudioSource[fallbackPoolSize];
            for (int i = 0; i < fallbackPoolSize; i++)
            {
                GameObject channelGo = new GameObject($"AudioChannel_{i}");
                channelGo.transform.SetParent(transform, false);
                AudioSource src = channelGo.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.volume = 1f;
                audioSourcePool[i] = src;
            }
        }

        private void InitializeProceduralClips()
        {
            if (clipsInitialized && cueClips != null && cueClips.Length == CueCount)
            {
                return;
            }

            cueClips = new AudioClip[CueCount];

            // 0: UiClick - short crisp click
            cueClips[(int)AudioCueType.UiClick] = CreateToneClip("Cue_UiClick", 0.045f, 920f, 620f, WaveformType.Sine, 0.35f);
            // 1: ShelfPickup - light wooden tap + rising chime
            cueClips[(int)AudioCueType.ShelfPickup] = CreateTwoToneClip("Cue_ShelfPickup", 0.11f, 520f, 760f, WaveformType.Triangle, 0.45f);
            // 2: ItemGiveMatch - pleasant two-note positive chime
            cueClips[(int)AudioCueType.ItemGiveMatch] = CreateTwoToneClip("Cue_ItemGiveMatch", 0.24f, 587.33f, 880f, WaveformType.Sine, 0.55f);
            // 3: ItemGiveReject - low double-buzz rejection
            cueClips[(int)AudioCueType.ItemGiveReject] = CreateToneClip("Cue_ItemGiveReject", 0.22f, 175f, 130f, WaveformType.Square, 0.35f);
            // 4: StealSuccess - quiet ascending stealth shimmer
            cueClips[(int)AudioCueType.StealSuccess] = CreateTwoToneClip("Cue_StealSuccess", 0.22f, 660f, 990f, WaveformType.Triangle, 0.50f);
            // 5: StealCaught - sharp warning buzzer
            cueClips[(int)AudioCueType.StealCaught] = CreateToneClip("Cue_StealCaught", 0.32f, 240f, 145f, WaveformType.Sawtooth, 0.55f);
            // 6: DoorOpen - low steel slide/rumble
            cueClips[(int)AudioCueType.DoorOpen] = CreateToneClip("Cue_DoorOpen", 0.28f, 140f, 210f, WaveformType.Triangle, 0.50f);
            // 7: DoorLock - heavy metallic lock clunk
            cueClips[(int)AudioCueType.DoorLock] = CreateTwoToneClip("Cue_DoorLock", 0.18f, 320f, 120f, WaveformType.Square, 0.45f);
            // 8: LightSwing - brisk whoosh sweep
            cueClips[(int)AudioCueType.LightSwing] = CreateNoiseSweepClip("Cue_LightSwing", 0.12f, 0.40f, true);
            // 9: HeavySwing - deeper slower whoosh sweep
            cueClips[(int)AudioCueType.HeavySwing] = CreateNoiseSweepClip("Cue_HeavySwing", 0.22f, 0.55f, false);
            // 10: HitConfirm - punchy low thud
            cueClips[(int)AudioCueType.HitConfirm] = CreateToneClip("Cue_HitConfirm", 0.14f, 190f, 65f, WaveformType.Triangle, 0.70f);
            // 11: EnemyTelegraph - tense rising alert ping
            cueClips[(int)AudioCueType.EnemyTelegraph] = CreateToneClip("Cue_EnemyTelegraph", 0.18f, 440f, 780f, WaveformType.Sine, 0.50f);
            // 12: ParrySuccess - bright metallic ring
            cueClips[(int)AudioCueType.ParrySuccess] = CreateMetallicRingClip("Cue_ParrySuccess", 0.36f, 1180f, 1770f, 0.65f);
            // 13: BlockHit - muted shield thud
            cueClips[(int)AudioCueType.BlockHit] = CreateToneClip("Cue_BlockHit", 0.12f, 280f, 110f, WaveformType.Sine, 0.50f);
            // 14: Victory - 3-note major triad chime
            cueClips[(int)AudioCueType.Victory] = CreateTriadClip("Cue_Victory", 0.48f, 523.25f, 659.25f, 783.99f, 0.55f);
            // 15: Defeat - descending minor chord drop
            cueClips[(int)AudioCueType.Defeat] = CreateTriadClip("Cue_Defeat", 0.52f, 392.00f, 311.13f, 220.00f, 0.55f);
            // 16: HairPluck - crisp delicate pluck/snip with fast exponential decay
            cueClips[(int)AudioCueType.HairPluck] = CreatePluckClip("Cue_HairPluck", 0.085f, 1480f, 920f, 0.36f);
            // 17: PickpocketSuccess - subtle ascending two-tone stealth chime
            cueClips[(int)AudioCueType.PickpocketSuccess] = CreateTwoToneClip("Cue_PickpocketSuccess", 0.20f, 740f, 1110f, WaveformType.Triangle, 0.44f);
            // 18: DialogueBlip - soft short conversational sine blip
            cueClips[(int)AudioCueType.DialogueBlip] = CreateToneClip("Cue_DialogueBlip", 0.055f, 460f, 540f, WaveformType.Sine, 0.28f);
            // 19: FootstepSoft - soft filtered cobblestone step tap
            cueClips[(int)AudioCueType.FootstepSoft] = CreateSoftStepClip("Cue_FootstepSoft", 0.075f, 0.26f);
            // 20: SuspicionAlert - sharp Cold War double-tone sawtooth warning sting
            cueClips[(int)AudioCueType.SuspicionAlert] = CreateTwoToneClip("Cue_SuspicionAlert", 0.28f, 340f, 220f, WaveformType.Sawtooth, 0.52f);
            cueClips[(int)AudioCueType.MenuHover] = CreateToneClip("Cue_MenuHover", 0.035f, 1080f, 1320f, WaveformType.Sine, 0.20f);
            cueClips[(int)AudioCueType.MenuConfirm] = CreateTwoToneClip("Cue_MenuConfirm", 0.16f, 440f, 880f, WaveformType.Triangle, 0.42f);
            cueClips[(int)AudioCueType.CutsceneBeat] = CreateMetallicRingClip("Cue_CutsceneBeat", 0.30f, 330f, 495f, 0.32f);
            cueClips[(int)AudioCueType.NpcStartledTurn] = CreateTwoToneClip("Cue_NpcStartledTurn", 0.22f, 1320f, 760f, WaveformType.Square, 0.40f);
            cueClips[(int)AudioCueType.ActCasual] = CreateTwoToneClip("Cue_ActCasual", 0.52f, 587.33f, 698.46f, WaveformType.Sine, 0.24f);
            cueClips[(int)AudioCueType.BluffSuccess] = CreateTriadClip("Cue_BluffSuccess", 0.42f, 392f, 493.88f, 587.33f, 0.25f);
            cueClips[(int)AudioCueType.FakeIntelSent] = CreateFakeIntelSentClip("Cue_FakeIntelSent", 0.58f);

            clipsInitialized = true;
        }

        private enum WaveformType
        {
            Sine = 0,
            Triangle = 1,
            Square = 2,
            Sawtooth = 3
        }

        private static AudioClip CreateToneClip(
            string clipName,
            float durationSeconds,
            float startFreq,
            float endFreq,
            WaveformType waveform,
            float amplitude)
        {
            int sampleCount = Mathf.Max(64, Mathf.RoundToInt(durationSeconds * SampleRate));
            float[] samples = new float[sampleCount];
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / (sampleCount - 1);
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += freq / SampleRate;
                float wave = SampleWaveform(phase, waveform);
                float env = ComputeEnvelope(t, 0.06f, 0.65f);
                samples[i] = wave * env * amplitude;
            }

            return BuildClip(clipName, samples);
        }

        private static AudioClip CreatePluckClip(
            string clipName,
            float durationSeconds,
            float startFreq,
            float endFreq,
            float amplitude)
        {
            int sampleCount = Mathf.Max(64, Mathf.RoundToInt(durationSeconds * SampleRate));
            float[] samples = new float[sampleCount];
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / (sampleCount - 1);
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += freq / SampleRate;
                float wave = 0.70f * SampleWaveform(phase, WaveformType.Triangle) +
                             0.30f * Mathf.Sin(phase * 2.0f * Mathf.PI * 2f);
                float attack = Mathf.Clamp01(t / 0.04f);
                float decay = Mathf.Exp(-t * 10.5f);
                samples[i] = wave * attack * decay * amplitude;
            }

            return BuildClip(clipName, samples);
        }

        private static AudioClip CreateSoftStepClip(
            string clipName,
            float durationSeconds,
            float amplitude)
        {
            int sampleCount = Mathf.Max(64, Mathf.RoundToInt(durationSeconds * SampleRate));
            float[] samples = new float[sampleCount];
            uint seed = 0x51A7B3C9u;
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / (sampleCount - 1);
                seed = seed * 1664525u + 1013904223u;
                float white = ((seed >> 16) / 32768f) - 1f;
                float cutoff = Mathf.Lerp(0.18f, 0.04f, t);
                lp += (white - lp) * cutoff;

                float thumpFreq = Mathf.Lerp(135f, 68f, t);
                phase += thumpFreq / SampleRate;
                float thump = Mathf.Sin(phase * Mathf.PI * 2f);

                float attack = Mathf.Clamp01(t / 0.08f);
                float decay = Mathf.Exp(-t * 8.5f);
                samples[i] = (0.55f * lp + 0.45f * thump) * attack * decay * amplitude;
            }

            return BuildClip(clipName, samples);
        }

        private static AudioClip CreateTwoToneClip(
            string clipName,
            float durationSeconds,
            float firstFreq,
            float secondFreq,
            WaveformType waveform,
            float amplitude)
        {
            int sampleCount = Mathf.Max(64, Mathf.RoundToInt(durationSeconds * SampleRate));
            float[] samples = new float[sampleCount];
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / (sampleCount - 1);
                float freq = t < 0.45f ? firstFreq : secondFreq;
                phase += freq / SampleRate;
                float wave = SampleWaveform(phase, waveform);
                float env = ComputeEnvelope(t, 0.05f, 0.75f);
                samples[i] = wave * env * amplitude;
            }

            return BuildClip(clipName, samples);
        }

        private static AudioClip CreateTriadClip(
            string clipName,
            float durationSeconds,
            float freq1,
            float freq2,
            float freq3,
            float amplitude)
        {
            int sampleCount = Mathf.Max(64, Mathf.RoundToInt(durationSeconds * SampleRate));
            float[] samples = new float[sampleCount];
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / (sampleCount - 1);
                float freq = t < 0.33f ? freq1 : (t < 0.66f ? freq2 : freq3);
                phase += freq / SampleRate;
                float wave = Mathf.Sin(phase * Mathf.PI * 2f);
                float env = ComputeEnvelope(t, 0.04f, 0.80f);
                samples[i] = wave * env * amplitude;
            }

            return BuildClip(clipName, samples);
        }

        private static AudioClip CreateMetallicRingClip(
            string clipName,
            float durationSeconds,
            float freqA,
            float freqB,
            float amplitude)
        {
            int sampleCount = Mathf.Max(64, Mathf.RoundToInt(durationSeconds * SampleRate));
            float[] samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / (sampleCount - 1);
                float seconds = t * durationSeconds;
                float wave = 0.65f * Mathf.Sin(seconds * freqA * Mathf.PI * 2f) +
                             0.35f * Mathf.Sin(seconds * freqB * Mathf.PI * 2f);
                float decay = Mathf.Exp(-t * 6.0f);
                float attack = Mathf.Clamp01(t / 0.03f);
                samples[i] = wave * attack * decay * amplitude;
            }

            return BuildClip(clipName, samples);
        }

        private static AudioClip CreateFakeIntelSentClip(string clipName, float durationSeconds)
        {
            int sampleCount=Mathf.Max(64,Mathf.RoundToInt(durationSeconds*SampleRate));
            float[] samples=new float[sampleCount];
            for(int i=0;i<sampleCount;i++)
            {
                float t=(float)i/(sampleCount-1);
                float thud=Mathf.Sin(t*durationSeconds*2f*Mathf.PI*Mathf.Lerp(92f,48f,t))*Mathf.Exp(-t*25f);
                float ping=Mathf.Sin(t*durationSeconds*2f*Mathf.PI*740f)*Mathf.Exp(-Mathf.Max(0f,t-.22f)*7f)*(t>=.22f?1f:0f);
                float carrier=Mathf.Sin(t*durationSeconds*2f*Mathf.PI*1180f)*Mathf.Sin(t*durationSeconds*2f*Mathf.PI*37f)*Mathf.Exp(-Mathf.Max(0f,t-.34f)*4f)*(t>=.34f?1f:0f);
                samples[i]=Mathf.Clamp((thud*.75f+ping*.22f+carrier*.12f)*.48f,-1f,1f);
            }
            return BuildClip(clipName,samples);
        }

        private static AudioClip CreateNoiseSweepClip(
            string clipName,
            float durationSeconds,
            float amplitude,
            bool fast)
        {
            int sampleCount = Mathf.Max(64, Mathf.RoundToInt(durationSeconds * SampleRate));
            float[] samples = new float[sampleCount];
            uint seed = fast ? 0x13572468u : 0x24681357u;
            float lp = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / (sampleCount - 1);
                seed = seed * 1664525u + 1013904223u;
                float white = ((seed >> 16) / 32768f) - 1f;
                float cutoff = fast ? Mathf.Lerp(0.35f, 0.10f, t) : Mathf.Lerp(0.22f, 0.06f, t);
                lp += (white - lp) * cutoff;
                float env = ComputeEnvelope(t, 0.10f, 0.70f);
                samples[i] = lp * env * amplitude;
            }

            return BuildClip(clipName, samples);
        }

        private static float SampleWaveform(float phase, WaveformType waveform)
        {
            float frac = phase - Mathf.Floor(phase);
            switch (waveform)
            {
                case WaveformType.Triangle:
                    return 1f - 4f * Mathf.Abs(frac - 0.5f);
                case WaveformType.Square:
                    return frac < 0.5f ? 0.65f : -0.65f;
                case WaveformType.Sawtooth:
                    return (frac * 2f) - 1f;
                default:
                    return Mathf.Sin(phase * Mathf.PI * 2f);
            }
        }

        private static float ComputeEnvelope(float t, float attackEnd, float decayStart)
        {
            float attack = t < attackEnd ? (t / Mathf.Max(0.001f, attackEnd)) : 1f;
            float decay = t > decayStart ? (1f - (t - decayStart) / Mathf.Max(0.001f, 1f - decayStart)) : 1f;
            return Mathf.Clamp01(attack) * Mathf.Clamp01(decay);
        }

        private static AudioClip BuildClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
