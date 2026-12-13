using MindGame.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MindGame.World
{
    /// <summary>
    /// Smoothly transitions mood lighting across Chapter 01 (Moonlit Twilight), Chapter 02 (Winter Fog Slate-Amber Midnight),
    /// and Back Alley Spotlight combat while strictly enforcing a single active directional shadow caster across the scene.
    /// Zero per-frame GC allocations.
    /// </summary>
    public sealed class TownLightingController : MonoBehaviour
    {
        public const string Chapter1Id = "ch1_foundry_whisper";
        public const string Chapter2Id = "ch2_winter_courier";

        [Header("Scene Lights")]
        [SerializeField] private Light townDirectionalLight;
        [SerializeField] private Light townPlazaFillLight;
        [SerializeField] private Light alleySpotlight;

        [Header("Ch. 01 — Cold War Moonlit Twilight Mood")]
        [SerializeField] private float townDirectionalIntensity = 1.15f;
        [SerializeField] private Color townDirectionalColor = new Color(0.64f, 0.76f, 0.90f, 1f);
        [SerializeField] private float townPlazaFillIntensity = 9.0f;
        [SerializeField] private Color townPlazaFillColor = new Color(0.76f, 0.84f, 0.94f, 1f);
        [SerializeField] private float alleyDimmedIntensity = 5.0f;
        [SerializeField] private Color townAmbientColor = new Color(0.16f, 0.21f, 0.28f, 1f);
        [SerializeField] private Color townFogColor = new Color(0.10f, 0.14f, 0.20f, 1f);
        [SerializeField] private float townFogDensity;

        [Header("Ch. 02 — Winter Fog Slate-Amber Midnight Mood")]
        [SerializeField] private float ch2DirectionalIntensity = 0.92f;
        [SerializeField] private Color ch2DirectionalColor = new Color(0.55f, 0.63f, 0.74f, 1f);
        [SerializeField] private float ch2PlazaFillIntensity = 10.5f;
        [SerializeField] private Color ch2PlazaFillColor = new Color(0.95f, 0.74f, 0.44f, 1f);
        [SerializeField] private Color ch2AmbientColor = new Color(0.13f, 0.15f, 0.19f, 1f);
        [SerializeField] private Color ch2FogColor = new Color(0.14f, 0.17f, 0.22f, 1f);
        [SerializeField] private float ch2FogDensity = 0.014f;

        [Header("Back Alley Combat Mood")]
        [SerializeField] private float alleyDirectionalIntensity = 0.26f;
        [SerializeField] private Color alleyDirectionalColor = new Color(0.42f, 0.48f, 0.60f, 1f);
        [SerializeField] private float alleyPlazaFillIntensity = 1.5f;
        [SerializeField] private Color alleyPlazaFillColor = new Color(0.76f, 0.84f, 0.94f, 1f);
        [SerializeField] private float alleyActiveIntensity = 62.0f;
        [SerializeField] private Color alleyAmbientColor = new Color(0.08f, 0.09f, 0.12f, 1f);

        [Header("Transition")]
        [SerializeField] private float transitionSpeed = 5.5f;

        private float targetDirectionalIntensity;
        private Color targetDirectionalColor;
        private float targetPlazaFillIntensity;
        private Color targetPlazaFillColor;
        private float targetAlleyIntensity;
        private Color targetAmbientColor;
        private bool targetFogEnabled;
        private Color targetFogColor;
        private float targetFogDensity;
        private bool isTransitioning;

        public GameZone ActiveZone { get; private set; } = GameZone.TownDistrict;
        public string ActiveChapterId { get; private set; } = Chapter1Id;
        public bool IsWinterFogChapter { get; private set; }

        private void Awake()
        {
            EnforceSingleDirectionalShadowCaster();
        }

        private void OnEnable()
        {
            GameEvents.OnZoneChanged += HandleZoneChanged;
            GameEvents.OnChapterStarted += HandleChapterStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnZoneChanged -= HandleZoneChanged;
            GameEvents.OnChapterStarted -= HandleChapterStarted;
        }

        private void Start()
        {
            ApplyZoneLighting(ActiveZone, true);
        }

        private void Update()
        {
            if (WorldLayoutState.LondonV3Active)
            {
                return;
            }

            if (!isTransitioning)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float step = Mathf.Clamp01(transitionSpeed * dt);
            bool converged = true;

            if (townDirectionalLight != null)
            {
                float nextInt = Mathf.Lerp(townDirectionalLight.intensity, targetDirectionalIntensity, step);
                if (Mathf.Abs(nextInt - targetDirectionalIntensity) > 0.02f)
                {
                    converged = false;
                }
                else
                {
                    nextInt = targetDirectionalIntensity;
                }

                townDirectionalLight.intensity = nextInt;
                townDirectionalLight.color = Color.Lerp(townDirectionalLight.color, targetDirectionalColor, step);
            }

            if (townPlazaFillLight != null)
            {
                float nextFill = Mathf.Lerp(townPlazaFillLight.intensity, targetPlazaFillIntensity, step);
                if (Mathf.Abs(nextFill - targetPlazaFillIntensity) > 0.05f)
                {
                    converged = false;
                }
                else
                {
                    nextFill = targetPlazaFillIntensity;
                }

                townPlazaFillLight.intensity = nextFill;
                Color nextFillColor = Color.Lerp(townPlazaFillLight.color, targetPlazaFillColor, step);
                if (Mathf.Abs(nextFillColor.r - targetPlazaFillColor.r) > 0.005f ||
                    Mathf.Abs(nextFillColor.g - targetPlazaFillColor.g) > 0.005f ||
                    Mathf.Abs(nextFillColor.b - targetPlazaFillColor.b) > 0.005f)
                {
                    converged = false;
                }
                else
                {
                    nextFillColor = targetPlazaFillColor;
                }

                townPlazaFillLight.color = nextFillColor;
            }

            if (alleySpotlight != null)
            {
                float nextSpot = Mathf.Lerp(alleySpotlight.intensity, targetAlleyIntensity, step);
                if (Mathf.Abs(nextSpot - targetAlleyIntensity) > 0.05f)
                {
                    converged = false;
                }
                else
                {
                    nextSpot = targetAlleyIntensity;
                }

                alleySpotlight.intensity = nextSpot;
            }

            Color currentAmbient = RenderSettings.ambientLight;
            Color nextAmbient = Color.Lerp(currentAmbient, targetAmbientColor, step);
            if (Mathf.Abs(nextAmbient.r - targetAmbientColor.r) > 0.005f ||
                Mathf.Abs(nextAmbient.g - targetAmbientColor.g) > 0.005f ||
                Mathf.Abs(nextAmbient.b - targetAmbientColor.b) > 0.005f)
            {
                converged = false;
            }
            else
            {
                nextAmbient = targetAmbientColor;
            }

            RenderSettings.ambientLight = nextAmbient;

            float nextFogDensity = Mathf.Lerp(RenderSettings.fogDensity, targetFogDensity, step);
            if (Mathf.Abs(nextFogDensity - targetFogDensity) > 0.0005f)
            {
                converged = false;
            }
            else
            {
                nextFogDensity = targetFogDensity;
            }

            RenderSettings.fogDensity = nextFogDensity;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetFogColor, step);

            if (converged)
            {
                if (townDirectionalLight != null)
                {
                    townDirectionalLight.color = targetDirectionalColor;
                }

                if (townPlazaFillLight != null)
                {
                    townPlazaFillLight.color = targetPlazaFillColor;
                }

                RenderSettings.fog = targetFogEnabled;
                RenderSettings.fogColor = targetFogColor;
                RenderSettings.fogDensity = targetFogDensity;
                isTransitioning = false;
            }
        }

        /// <summary>
        /// Wires Town twilight and Back Alley lights while enforcing the single directional shadow caster budget.
        /// </summary>
        public void ConfigureReferences(Light directionalLight, Light plazaFill, Light backAlleySpot)
        {
            townDirectionalLight = directionalLight;
            townPlazaFillLight = plazaFill;
            alleySpotlight = backAlleySpot;
            ActiveChapterId = Chapter1Id;
            IsWinterFogChapter = false;

            ApplyZoneLighting(GameZone.TownDistrict, true);
        }

        /// <summary>
        /// Switches the active Town atmosphere mood for Chapter 01 or Chapter 02 cleanly with zero GC.
        /// </summary>
        public void ApplyChapterMood(string chapterId, bool immediate = false)
        {
            ActiveChapterId = !string.IsNullOrEmpty(chapterId) ? chapterId : Chapter1Id;
            IsWinterFogChapter = string.Equals(ActiveChapterId, Chapter2Id, System.StringComparison.Ordinal);
            ApplyZoneLighting(ActiveZone, immediate);
        }

        /// <summary>
        /// Sets target lighting mood and enforces single active directional shadow caster. Zero GC.
        /// </summary>
        public void ApplyZoneLighting(GameZone zone, bool immediate = false)
        {
            ActiveZone = zone;
            if (WorldLayoutState.LondonV3Active)
            {
                // Preserve the Storybook Painterly lighting rig authored in LondonSpyWorldV3.unity.
                isTransitioning = false;
                return;
            }

            bool isAlley = zone == GameZone.BackAlley || zone == GameZone.Backroom;

            EnforceSingleDirectionalShadowCaster();

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            if (isAlley)
            {
                targetDirectionalIntensity = alleyDirectionalIntensity;
                targetDirectionalColor = alleyDirectionalColor;
                targetPlazaFillIntensity = alleyPlazaFillIntensity;
                targetPlazaFillColor = alleyPlazaFillColor;
                targetAlleyIntensity = alleyActiveIntensity;
                targetAmbientColor = alleyAmbientColor;
                targetFogEnabled = false;
                targetFogColor = alleyAmbientColor;
                targetFogDensity = 0f;
            }
            else if (IsWinterFogChapter)
            {
                targetDirectionalIntensity = ch2DirectionalIntensity;
                targetDirectionalColor = ch2DirectionalColor;
                targetPlazaFillIntensity = ch2PlazaFillIntensity;
                targetPlazaFillColor = ch2PlazaFillColor;
                targetAlleyIntensity = alleyDimmedIntensity;
                targetAmbientColor = ch2AmbientColor;
                targetFogEnabled = ch2FogDensity > 0.0001f;
                targetFogColor = ch2FogColor;
                targetFogDensity = ch2FogDensity;
            }
            else
            {
                targetDirectionalIntensity = townDirectionalIntensity;
                targetDirectionalColor = townDirectionalColor;
                targetPlazaFillIntensity = townPlazaFillIntensity;
                targetPlazaFillColor = townPlazaFillColor;
                targetAlleyIntensity = alleyDimmedIntensity;
                targetAmbientColor = townAmbientColor;
                targetFogEnabled = townFogDensity > 0.0001f;
                targetFogColor = townFogColor;
                targetFogDensity = townFogDensity;
            }

            if (immediate)
            {
                if (townDirectionalLight != null)
                {
                    townDirectionalLight.intensity = targetDirectionalIntensity;
                    townDirectionalLight.color = targetDirectionalColor;
                }

                if (townPlazaFillLight != null)
                {
                    townPlazaFillLight.intensity = targetPlazaFillIntensity;
                    townPlazaFillLight.color = targetPlazaFillColor;
                }

                if (alleySpotlight != null)
                {
                    alleySpotlight.intensity = targetAlleyIntensity;
                }

                RenderSettings.ambientLight = targetAmbientColor;
                RenderSettings.fog = targetFogEnabled;
                RenderSettings.fogColor = targetFogColor;
                RenderSettings.fogDensity = targetFogDensity;
                isTransitioning = false;
            }
            else
            {
                if (targetFogEnabled && !RenderSettings.fog)
                {
                    RenderSettings.fogDensity = 0f;
                    RenderSettings.fogColor = targetFogColor;
                    RenderSettings.fog = true;
                }

                isTransitioning = true;
            }
        }

        private void EnforceSingleDirectionalShadowCaster()
        {
            if (townDirectionalLight != null)
            {
                townDirectionalLight.shadows = LightShadows.Soft;
            }

            if (townPlazaFillLight != null)
            {
                townPlazaFillLight.shadows = LightShadows.None;
            }

            if (alleySpotlight != null)
            {
                alleySpotlight.shadows = LightShadows.None;
            }
        }

        private void HandleZoneChanged(GameZone zone)
        {
            ApplyZoneLighting(zone, false);
        }

        private void HandleChapterStarted(ChapterDefinitionData chapter)
        {
            ApplyChapterMood(chapter != null ? chapter.chapterId : Chapter1Id, false);
        }
    }
}
