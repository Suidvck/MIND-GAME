using MindGame.Core;
using UnityEngine;

namespace MindGame.World
{
    /// <summary>
    /// Controls the Back Alley Dead-Drop Box status lamp and floating beacon marker during
    /// GamePhase.PlantingFakeIntel with zero per-frame GC allocations.
    /// </summary>
    public sealed class AlleyDeadDropVisual : MonoBehaviour
    {
        [Header("Dead-Drop Visual References")]
        [SerializeField] private GameObject beaconObject;
        [SerializeField] private Renderer statusLampRenderer;
        [SerializeField] private Material inactiveLampMaterial;
        [SerializeField] private Material activeLampMaterial;

        [Header("Beacon Hover Tuning")]
        [SerializeField] private float beaconHoverAmplitude = 0.12f;
        [SerializeField] private float beaconHoverSpeed = 3.0f;

        private float hoverTimer;
        private Vector3 beaconBaseLocalPos;
        private bool beaconBaseCaptured;

        public bool IsActiveForPlanting { get; private set; }

        private void Awake()
        {
            CaptureBeaconBasePose();
            SetPlantingActive(false);
        }

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnFakeIntelStageUpdated += HandleFakeIntelStageUpdated;
            GameEvents.OnGameEnded += HandleGameEnded;

            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                SetPlantingActive(session.CurrentPhase == GamePhase.PlantingFakeIntel);
            }
        }

        private void OnDisable()
        {
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnFakeIntelStageUpdated -= HandleFakeIntelStageUpdated;
            GameEvents.OnGameEnded -= HandleGameEnded;
        }

        private void Update()
        {
            if (!IsActiveForPlanting || beaconObject == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            CaptureBeaconBasePose();
            hoverTimer += dt;
            float hoverOffset = Mathf.Sin(hoverTimer * beaconHoverSpeed) * beaconHoverAmplitude;
            beaconObject.transform.localPosition = new Vector3(
                beaconBaseLocalPos.x,
                beaconBaseLocalPos.y + hoverOffset,
                beaconBaseLocalPos.z);
        }

        /// <summary>
        /// Wires dead-drop beacon object, status lamp renderer, and inactive/active URP Lit materials.
        /// </summary>
        public void ConfigureReferences(
            GameObject beacon,
            Renderer lampRenderer,
            Material inactiveMat,
            Material activeMat)
        {
            beaconObject = beacon;
            statusLampRenderer = lampRenderer;
            inactiveLampMaterial = inactiveMat;
            activeLampMaterial = activeMat;

            beaconBaseCaptured = false;
            CaptureBeaconBasePose();
            SetPlantingActive(false);
        }

        /// <summary>
        /// Enables or disables the active planting beacon and switches the status lamp material. Zero GC.
        /// </summary>
        public void SetPlantingActive(bool active)
        {
            IsActiveForPlanting = active;
            if (!active)
            {
                hoverTimer = 0f;
            }

            if (beaconObject != null)
            {
                CaptureBeaconBasePose();
                if (!active && beaconBaseCaptured)
                {
                    beaconObject.transform.localPosition = beaconBaseLocalPos;
                }

                if (beaconObject.activeSelf != active)
                {
                    beaconObject.SetActive(active);
                }
            }

            if (statusLampRenderer != null)
            {
                Material targetMat = active ? activeLampMaterial : inactiveLampMaterial;
                if (targetMat != null && statusLampRenderer.sharedMaterial != targetMat)
                {
                    statusLampRenderer.sharedMaterial = targetMat;
                }
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            SetPlantingActive(phase == GamePhase.PlantingFakeIntel);
        }

        private void HandleFakeIntelStageUpdated(FakeIntelStageSnapshot snapshot)
        {
            SetPlantingActive(snapshot.isActive);
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            SetPlantingActive(false);
        }

        private void CaptureBeaconBasePose()
        {
            if (beaconBaseCaptured || beaconObject == null)
            {
                return;
            }

            beaconBaseLocalPos = beaconObject.transform.localPosition;
            beaconBaseCaptured = true;
        }
    }
}
