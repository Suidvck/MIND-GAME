using MindGame.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MindGame.World
{
    /// <summary>
    /// Controls Cold War Checkpoint fluorescent lighting vs dramatic Backroom interrogation spotlight,
    /// enforcing a single active shadow caster per zone within URP shadow budgets. Zero per-frame GC.
    /// </summary>
    public sealed class ZoneLightingController : MonoBehaviour
    {
        [Header("Zone Lights")]
        [SerializeField] private Light checkpointFluorescentLight;
        [SerializeField] private Light checkpointFillLight;
        [SerializeField] private Light backroomSpotlight;
        [SerializeField] private Light ambientDirectionalLight;

        [Header("Checkpoint Lighting")]
        [SerializeField] private float checkpointActiveIntensity = 34f;
        [SerializeField] private float checkpointDimIntensity = 5f;
        [SerializeField] private float checkpointFillActiveIntensity = 7f;
        [SerializeField] private float checkpointFillDimIntensity = 1f;

        [Header("Backroom Lighting")]
        [SerializeField] private float backroomActiveIntensity = 58f;
        [SerializeField] private float backroomDimIntensity = 6f;

        [Header("Ambient & Transition")]
        [SerializeField] private float directionalCheckpointIntensity = 0.22f;
        [SerializeField] private float directionalBackroomIntensity = 0.08f;
        [SerializeField] private Color checkpointAmbientColor = new Color(0.16f, 0.20f, 0.24f, 1f);
        [SerializeField] private Color backroomAmbientColor = new Color(0.08f, 0.09f, 0.11f, 1f);
        [SerializeField] private float transitionSpeed = 6f;

        private float targetCheckpointIntensity;
        private float targetFillIntensity;
        private float targetBackroomIntensity;
        private float targetDirectionalIntensity;
        private Color targetAmbientColor;
        private bool isTransitioning;

        public GameZone ActiveZone { get; private set; } = GameZone.Checkpoint;

        private void OnEnable()
        {
            GameEvents.OnZoneChanged += HandleZoneChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnZoneChanged -= HandleZoneChanged;
        }

        private void Start()
        {
            ApplyZoneLighting(ActiveZone, true);
        }

        private void Update()
        {
            if (!isTransitioning)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float step = transitionSpeed * dt;
            bool allConverged = true;

            if (checkpointFluorescentLight != null)
            {
                float next = Mathf.Lerp(checkpointFluorescentLight.intensity, targetCheckpointIntensity, step);
                if (Mathf.Abs(next - targetCheckpointIntensity) > 0.02f)
                {
                    allConverged = false;
                }
                else
                {
                    next = targetCheckpointIntensity;
                }
                checkpointFluorescentLight.intensity = next;
            }

            if (checkpointFillLight != null)
            {
                float next = Mathf.Lerp(checkpointFillLight.intensity, targetFillIntensity, step);
                if (Mathf.Abs(next - targetFillIntensity) > 0.02f)
                {
                    allConverged = false;
                }
                else
                {
                    next = targetFillIntensity;
                }
                checkpointFillLight.intensity = next;
            }

            if (backroomSpotlight != null)
            {
                float next = Mathf.Lerp(backroomSpotlight.intensity, targetBackroomIntensity, step);
                if (Mathf.Abs(next - targetBackroomIntensity) > 0.02f)
                {
                    allConverged = false;
                }
                else
                {
                    next = targetBackroomIntensity;
                }
                backroomSpotlight.intensity = next;
            }

            if (ambientDirectionalLight != null)
            {
                float next = Mathf.Lerp(ambientDirectionalLight.intensity, targetDirectionalIntensity, step);
                if (Mathf.Abs(next - targetDirectionalIntensity) > 0.02f)
                {
                    allConverged = false;
                }
                else
                {
                    next = targetDirectionalIntensity;
                }
                ambientDirectionalLight.intensity = next;
            }

            Color currentAmbient = RenderSettings.ambientLight;
            Color nextAmbient = Color.Lerp(currentAmbient, targetAmbientColor, step);
            if (Mathf.Abs(nextAmbient.r - targetAmbientColor.r) > 0.005f ||
                Mathf.Abs(nextAmbient.g - targetAmbientColor.g) > 0.005f ||
                Mathf.Abs(nextAmbient.b - targetAmbientColor.b) > 0.005f)
            {
                allConverged = false;
            }
            else
            {
                nextAmbient = targetAmbientColor;
            }

            RenderSettings.ambientLight = nextAmbient;

            if (allConverged)
            {
                isTransitioning = false;
            }
        }

        /// <summary>
        /// Wires all zone lights and applies the initial Checkpoint Cold War URP lighting budget.
        /// </summary>
        public void ConfigureReferences(
            Light checkpointLight,
            Light checkpointFill,
            Light backroomSpot,
            Light directionalFill)
        {
            checkpointFluorescentLight = checkpointLight;
            checkpointFillLight = checkpointFill;
            backroomSpotlight = backroomSpot;
            ambientDirectionalLight = directionalFill;

            ApplyZoneLighting(GameZone.Checkpoint, true);
        }

        /// <summary>
        /// Applies lighting intensities, flat ambient tone, and single-shadow-caster URP budget for the target zone.
        /// </summary>
        public void ApplyZoneLighting(GameZone zone, bool immediate = false)
        {
            ActiveZone = zone;
            bool isBackroom = zone == GameZone.Backroom;

            if (checkpointFluorescentLight != null)
            {
                checkpointFluorescentLight.shadows = isBackroom ? LightShadows.None : LightShadows.Soft;
            }

            if (backroomSpotlight != null)
            {
                backroomSpotlight.shadows = isBackroom ? LightShadows.Soft : LightShadows.None;
            }

            if (checkpointFillLight != null)
            {
                checkpointFillLight.shadows = LightShadows.None;
            }

            if (ambientDirectionalLight != null)
            {
                ambientDirectionalLight.shadows = LightShadows.None;
            }

            RenderSettings.ambientMode = AmbientMode.Flat;

            targetCheckpointIntensity = isBackroom ? checkpointDimIntensity : checkpointActiveIntensity;
            targetFillIntensity = isBackroom ? checkpointFillDimIntensity : checkpointFillActiveIntensity;
            targetBackroomIntensity = isBackroom ? backroomActiveIntensity : backroomDimIntensity;
            targetDirectionalIntensity = isBackroom ? directionalBackroomIntensity : directionalCheckpointIntensity;
            targetAmbientColor = isBackroom ? backroomAmbientColor : checkpointAmbientColor;

            if (immediate)
            {
                if (checkpointFluorescentLight != null) checkpointFluorescentLight.intensity = targetCheckpointIntensity;
                if (checkpointFillLight != null) checkpointFillLight.intensity = targetFillIntensity;
                if (backroomSpotlight != null) backroomSpotlight.intensity = targetBackroomIntensity;
                if (ambientDirectionalLight != null) ambientDirectionalLight.intensity = targetDirectionalIntensity;
                RenderSettings.ambientLight = targetAmbientColor;
                isTransitioning = false;
            }
            else
            {
                isTransitioning = true;
            }
        }

        private void HandleZoneChanged(GameZone zone)
        {
            ApplyZoneLighting(zone, false);
        }
    }
}
