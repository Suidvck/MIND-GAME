using MindGame.Core;
using UnityEngine;

namespace MindGame.World
{
    /// <summary>
    /// Controls the steel divider door pivot swing, collider blocking, and Red/Green lock indicator lamp.
    /// Zero per-frame allocations.
    /// </summary>
    public sealed class LockableDoorController : MonoBehaviour, IDoorController
    {
        [Header("Door References")]
        [SerializeField] private Transform doorPivot;
        [SerializeField] private Renderer lockIndicatorRenderer;
        [SerializeField] private Collider doorCollider;

        [Header("Lock Indicator Materials")]
        [SerializeField] private Material lockedLampMaterial;
        [SerializeField] private Material unlockedLampMaterial;

        [Header("Swing Tuning")]
        [SerializeField] private float openAngleDegrees = -95f;
        [SerializeField] private float swingSpeedDegreesPerSec = 360f;

        [Header("Escort Gate Beacon")]
        [SerializeField] private GameObject escortBeaconObject;
        [SerializeField] private float beaconHoverAmplitude = 0.14f;
        [SerializeField] private float beaconPulseSpeed = 3.2f;
        [SerializeField] private float beaconScaleAmplitude = 0.08f;

        private float currentAngle;
        private float targetAngle;
        private bool isEscortBeaconActive;
        private float beaconPulseTimer;
        private Vector3 beaconBaseLocalPos;
        private Vector3 beaconBaseLocalScale = Vector3.one;
        private bool beaconBaseCaptured;

        public bool IsLocked { get; private set; }
        public bool IsOpen { get; private set; }
        public bool IsEscortBeaconActive => isEscortBeaconActive;

        private void Awake()
        {
            ServiceRegistry.Register<IDoorController>(this);
            currentAngle = IsOpen ? openAngleDegrees : 0f;
            targetAngle = currentAngle;

            if (doorPivot != null)
            {
                doorPivot.localRotation = Quaternion.Euler(0f, currentAngle, 0f);
            }

            if (doorCollider != null)
            {
                doorCollider.enabled = !IsOpen;
            }

            ApplyIndicatorMaterial();
            CaptureBeaconBasePose();
            SetEscortBeaconActive(false);
        }

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnGameEnded += HandleGameEnded;

            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                SetEscortBeaconActive(session.CurrentPhase == GamePhase.LureLeadingToAlley);
            }
        }

        private void OnDisable()
        {
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnGameEnded -= HandleGameEnded;
        }

        private void OnDestroy()
        {
            ServiceRegistry.Unregister<IDoorController>(this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (doorPivot != null && !Mathf.Approximately(currentAngle, targetAngle))
            {
                currentAngle = Mathf.MoveTowards(currentAngle, targetAngle, swingSpeedDegreesPerSec * dt);
                doorPivot.localRotation = Quaternion.Euler(0f, currentAngle, 0f);
            }

            if (isEscortBeaconActive && escortBeaconObject != null)
            {
                CaptureBeaconBasePose();
                beaconPulseTimer += dt;
                float wave = Mathf.Sin(beaconPulseTimer * beaconPulseSpeed);
                Transform beaconTr = escortBeaconObject.transform;
                beaconTr.localPosition = new Vector3(
                    beaconBaseLocalPos.x,
                    beaconBaseLocalPos.y + wave * beaconHoverAmplitude,
                    beaconBaseLocalPos.z);
                float scaleMult = 1f + wave * beaconScaleAmplitude;
                beaconTr.localScale = beaconBaseLocalScale * scaleMult;
            }
        }

        /// <summary>
        /// Wires door pivot, indicator renderer, door collider, lock/unlock URP materials, and escort beacon.
        /// </summary>
        public void ConfigureReferences(
            Transform pivot,
            Renderer indicatorRenderer,
            Collider collider,
            Material lockedMat,
            Material unlockedMat,
            GameObject escortBeacon = null)
        {
            doorPivot = pivot;
            lockIndicatorRenderer = indicatorRenderer;
            doorCollider = collider;
            lockedLampMaterial = lockedMat;
            unlockedLampMaterial = unlockedMat;
            escortBeaconObject = escortBeacon;

            IsOpen = false;
            IsLocked = false;
            currentAngle = 0f;
            targetAngle = 0f;

            if (doorPivot != null)
            {
                doorPivot.localRotation = Quaternion.identity;
            }

            if (doorCollider != null)
            {
                doorCollider.enabled = true;
            }

            beaconBaseCaptured = false;
            CaptureBeaconBasePose();
            SetEscortBeaconActive(false);

            ApplyIndicatorMaterial();
            ServiceRegistry.Register<IDoorController>(this);
        }

        /// <summary>
        /// Toggles the Back Alley gate escort beacon visibility and resets its pulse pose when deactivated. Zero GC.
        /// </summary>
        public void SetEscortBeaconActive(bool active)
        {
            CaptureBeaconBasePose();
            isEscortBeaconActive = active;

            if (!active)
            {
                beaconPulseTimer = 0f;
                if (escortBeaconObject != null && beaconBaseCaptured)
                {
                    Transform beaconTr = escortBeaconObject.transform;
                    beaconTr.localPosition = beaconBaseLocalPos;
                    beaconTr.localScale = beaconBaseLocalScale;
                }
            }

            if (escortBeaconObject != null && escortBeaconObject.activeSelf != active)
            {
                escortBeaconObject.SetActive(active);
            }
        }

        /// <summary>
        /// Sets the door open/closed and locked/unlocked state synchronously, updating lamp material and collider.
        /// </summary>
        public void SetDoorState(bool open, bool locked)
        {
            IsOpen = open;
            IsLocked = locked;
            targetAngle = open ? openAngleDegrees : 0f;

            if (doorCollider != null)
            {
                doorCollider.enabled = !open;
            }

            ApplyIndicatorMaterial();
        }

        private void ApplyIndicatorMaterial()
        {
            if (lockIndicatorRenderer == null)
            {
                return;
            }

            Material mat = IsLocked ? lockedLampMaterial : unlockedLampMaterial;
            if (mat != null && lockIndicatorRenderer.sharedMaterial != mat)
            {
                lockIndicatorRenderer.sharedMaterial = mat;
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            SetEscortBeaconActive(phase == GamePhase.LureLeadingToAlley);
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            SetEscortBeaconActive(false);
        }

        private void CaptureBeaconBasePose()
        {
            if (beaconBaseCaptured || escortBeaconObject == null)
            {
                return;
            }

            Transform beaconTr = escortBeaconObject.transform;
            beaconBaseLocalPos = beaconTr.localPosition;
            beaconBaseLocalScale = beaconTr.localScale;
            beaconBaseCaptured = true;
        }
    }
}
