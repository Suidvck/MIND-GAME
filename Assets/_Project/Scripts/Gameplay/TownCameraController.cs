using MindGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MindGame.Gameplay
{
    /// <summary>
    /// 3rd-person follow-orbit camera for the Town District with smooth transitions to
    /// Back Alley combat framing, Main Menu fountain orbit, Intro Cutscene shots, and hit-shake support.
    /// Zero per-frame GC allocations.
    /// </summary>
    public sealed class TownCameraController : MonoBehaviour, ITownCameraController, ICameraRigController, ICinematicCameraController
    {
        private enum CameraMode
        {
            Explore = 0,
            AlleyCombat = 1,
            MenuOrbit = 2,
            CinematicShot = 3
        }

        private static readonly Vector3 DefaultAlleyPosition = new Vector3(19.0f, 5.4f, -7.2f);
        private static readonly Quaternion DefaultAlleyRotation = Quaternion.Euler(36.0f, 0.0f, 0.0f);

        [Header("Camera & Anchors")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform exploreTarget;
        [SerializeField] private Transform alleyCombatAnchor;

        [Header("Explore Orbit Tuning")]
        [SerializeField] private float exploreFov = 54f;
        [SerializeField] private float alleyFov = 48f;
        [SerializeField] private float followDistance = 5.4f;
        [SerializeField] private float lookAtHeightOffset = 1.35f;
        [SerializeField] private float defaultYawDegrees;
        [SerializeField] private float defaultPitchDegrees = 22f;
        [SerializeField] private float minPitchDegrees = 10f;
        [SerializeField] private float maxPitchDegrees = 42f;
        [SerializeField] private float mouseYawSensitivity = 0.16f;
        [SerializeField] private float mousePitchSensitivity = 0.12f;
        [SerializeField] private float keyboardYawSpeed = 95f;
        [SerializeField] private float followSmoothSpeed = 9.0f;
        [SerializeField] private float transitionSmoothSpeed = 6.5f;

        [Header("Menu Orbit & Cutscene Tuning")]
        [SerializeField] private Vector3 menuOrbitPivot = new Vector3(0.0f, 1.4f, 0.0f);
        [SerializeField] private float menuOrbitRadius = 12.5f;
        [SerializeField] private float menuOrbitHeight = 6.8f;
        [SerializeField] private float menuOrbitDegreesPerSecond = 8.5f;
        [SerializeField] private float menuOrbitFov = 50f;
        [SerializeField] private float cinematicSmoothSpeed = 3.2f;

        private CameraMode cameraMode = CameraMode.Explore;
        private float currentYaw;
        private float currentPitch = 22f;
        private float menuOrbitAngleDeg = 20f;

        private Vector3 cinematicTargetPosition;
        private Quaternion cinematicTargetRotation = Quaternion.identity;
        private float cinematicTargetFov = 50f;

        private Vector3 currentPosition;
        private Quaternion currentRotation;
        private float currentFov;
        private bool hasInitializedPose;

        private float shakeIntensity;
        private float shakeDuration;
        private float shakeTimer;

        public Transform CameraTransform => targetCamera != null ? targetCamera.transform : transform;
        public float CurrentYaw => currentYaw;
        public float CurrentPitch => currentPitch;
        public bool IsInAlleyFraming => cameraMode == CameraMode.AlleyCombat;
        public bool IsInMenuOrbit => cameraMode == CameraMode.MenuOrbit;
        public bool IsInCinematicShot => cameraMode == CameraMode.CinematicShot;
        public bool IsCameraInputEnabled { get; private set; } = true;

        private void Awake()
        {
            ServiceRegistry.Register<ITownCameraController>(this);
            ServiceRegistry.Register<ICameraRigController>(this);
            ServiceRegistry.Register<ICinematicCameraController>(this);

            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
            }

            currentYaw = defaultYawDegrees;
            currentPitch = Mathf.Clamp(defaultPitchDegrees, minPitchDegrees, maxPitchDegrees);
            SnapToExploreImmediate();
        }

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnIntelDossierToggleRequested += HandleIntelToggled;
        }

        private void OnDisable()
        {
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnIntelDossierToggleRequested -= HandleIntelToggled;
            ReleaseCursorLock();
        }

        private void OnDestroy()
        {
            ServiceRegistry.Unregister<ITownCameraController>(this);
            ServiceRegistry.Unregister<ICameraRigController>(this);
            ServiceRegistry.Unregister<ICinematicCameraController>(this);
            ReleaseCursorLock();
        }

        private void LateUpdate()
        {
            TickCamera(Time.deltaTime);
        }

        /// <summary>
        /// Wires camera, player explore follow target, and Back Alley combat anchor from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            Camera cam,
            Transform playerFollowTarget,
            Transform cameraAnchorAlley,
            float townExploreFov = 54f,
            float alleyCombatFov = 48f)
        {
            targetCamera = cam != null ? cam : GetComponent<Camera>();
            exploreTarget = playerFollowTarget;
            alleyCombatAnchor = cameraAnchorAlley;
            exploreFov = townExploreFov;
            alleyFov = alleyCombatFov;

            ServiceRegistry.Register<ITownCameraController>(this);
            ServiceRegistry.Register<ICameraRigController>(this);
            ServiceRegistry.Register<ICinematicCameraController>(this);

            currentYaw = defaultYawDegrees;
            currentPitch = Mathf.Clamp(defaultPitchDegrees, minPitchDegrees, maxPitchDegrees);
            cameraMode = CameraMode.Explore;
            hasInitializedPose = false;
            SnapToExploreImmediate();
        }

        public void SetExploreTarget(Transform followTarget)
        {
            exploreTarget = followTarget;
            if (cameraMode == CameraMode.Explore && !hasInitializedPose)
            {
                SnapToExploreImmediate();
            }
        }

        public void SetYawPitch(float yawDegrees, float pitchDegrees)
        {
            currentYaw = Mathf.Repeat(yawDegrees + 180f, 360f) - 180f;
            currentPitch = Mathf.Clamp(pitchDegrees, minPitchDegrees, maxPitchDegrees);
        }

        public void ApplyManualOrbitInput(float yawDeltaDeg, float pitchDeltaDeg)
        {
            currentYaw = Mathf.Repeat(currentYaw + yawDeltaDeg + 180f, 360f) - 180f;
            currentPitch = Mathf.Clamp(currentPitch + pitchDeltaDeg, minPitchDegrees, maxPitchDegrees);
        }

        public void SnapToExploreImmediate()
        {
            cameraMode = CameraMode.Explore;
            IsCameraInputEnabled = true;
            ComputeExplorePose(out currentPosition, out currentRotation, out currentFov);
            hasInitializedPose = true;
            shakeTimer = 0f;
            shakeIntensity = 0f;
            shakeDuration = 0f;
            ApplyPose(currentPosition, currentRotation, currentFov);
        }

        public void EnterAlleyCombatFraming()
        {
            // In London V3 there is no separate dark room: stay in normal Explore camera outdoors behind the building.
            if (WorldLayoutState.LondonV3Active)
            {
                cameraMode = CameraMode.Explore;
                IsCameraInputEnabled = true;
                return;
            }

            cameraMode = CameraMode.AlleyCombat;
            IsCameraInputEnabled = false;
            ReleaseCursorLock();
        }

        public void ExitAlleyCombatFraming()
        {
            cameraMode = CameraMode.Explore;
            IsCameraInputEnabled = true;
        }

        public void EnterMenuOrbit()
        {
            cameraMode = CameraMode.MenuOrbit;
            IsCameraInputEnabled = false;
            ReleaseCursorLock();

            if (!hasInitializedPose)
            {
                ComputeMenuOrbitPose(out currentPosition, out currentRotation, out currentFov);
                hasInitializedPose = true;
                ApplyPose(currentPosition, currentRotation, currentFov);
            }
        }

        public void SetCinematicShot(Vector3 position, Vector3 lookAtPoint, float fov, bool instant)
        {
            cameraMode = CameraMode.CinematicShot;
            IsCameraInputEnabled = false;
            ReleaseCursorLock();

            cinematicTargetPosition = position;
            Vector3 lookVec = lookAtPoint - position;
            cinematicTargetRotation = lookVec.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(lookVec.normalized, Vector3.up)
                : Quaternion.identity;
            cinematicTargetFov = fov > 1f ? fov : 50f;

            if (instant || !hasInitializedPose)
            {
                currentPosition = cinematicTargetPosition;
                currentRotation = cinematicTargetRotation;
                currentFov = cinematicTargetFov;
                hasInitializedPose = true;
                shakeTimer = 0f;
                shakeIntensity = 0f;
                shakeDuration = 0f;
                ApplyPose(currentPosition, currentRotation, currentFov);
            }
        }

        public void ExitCinematicToExplore()
        {
            cameraMode = CameraMode.Explore;
            IsCameraInputEnabled = true;
        }

        public void SetCameraInputEnabled(bool enabled)
        {
            IsCameraInputEnabled = enabled;
            if (!enabled)
            {
                ReleaseCursorLock();
            }
        }

        public void TriggerShake(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f)
            {
                return;
            }

            shakeIntensity = Mathf.Max(shakeIntensity, intensity);
            shakeDuration = Mathf.Max(shakeDuration, duration);
            shakeTimer = shakeDuration;
        }

        public void SnapToZone(GameZone zone)
        {
            if (zone == GameZone.BackAlley || zone == GameZone.Backroom)
            {
                if (WorldLayoutState.LondonV3Active)
                {
                    SnapToExploreImmediate();
                    return;
                }

                cameraMode = CameraMode.AlleyCombat;
                IsCameraInputEnabled = false;
                ReleaseCursorLock();
                ComputeAlleyPose(out currentPosition, out currentRotation, out currentFov);
                hasInitializedPose = true;
                shakeTimer = 0f;
                shakeIntensity = 0f;
                shakeDuration = 0f;
                ApplyPose(currentPosition, currentRotation, currentFov);
            }
            else
            {
                currentYaw = defaultYawDegrees;
                currentPitch = Mathf.Clamp(defaultPitchDegrees, minPitchDegrees, maxPitchDegrees);
                SnapToExploreImmediate();
            }
        }

        public void TransitionToZone(GameZone zone)
        {
            if (zone == GameZone.BackAlley || zone == GameZone.Backroom)
            {
                EnterAlleyCombatFraming();
            }
            else
            {
                ExitAlleyCombatFraming();
            }
        }

        /// <summary>
        /// Steps camera orbit input, smooth follow/alley/menu/cinematic interpolation, and hit-shake decay with zero GC.
        /// </summary>
        public void TickCamera(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (!hasInitializedPose)
            {
                SnapToExploreImmediate();
            }

            Vector3 goalPos;
            Quaternion goalRot;
            float goalFov;
            float smoothSpeed;

            switch (cameraMode)
            {
                case CameraMode.AlleyCombat:
                    ComputeAlleyPose(out goalPos, out goalRot, out goalFov);
                    smoothSpeed = transitionSmoothSpeed;
                    break;

                case CameraMode.MenuOrbit:
                    menuOrbitAngleDeg = Mathf.Repeat(menuOrbitAngleDeg + menuOrbitDegreesPerSecond * deltaTime, 360f);
                    ComputeMenuOrbitPose(out goalPos, out goalRot, out goalFov);
                    smoothSpeed = cinematicSmoothSpeed;
                    break;

                case CameraMode.CinematicShot:
                    goalPos = cinematicTargetPosition;
                    goalRot = cinematicTargetRotation;
                    goalFov = cinematicTargetFov;
                    smoothSpeed = cinematicSmoothSpeed;
                    break;

                default:
                    if (IsCameraInputEnabled)
                    {
                        ProcessOrbitInput(deltaTime);
                    }
                    ComputeExplorePose(out goalPos, out goalRot, out goalFov);
                    smoothSpeed = followSmoothSpeed;
                    break;
            }

            float lerpFactor = 1f - Mathf.Exp(-smoothSpeed * deltaTime);
            currentPosition = Vector3.Lerp(currentPosition, goalPos, lerpFactor);
            currentRotation = Quaternion.Slerp(currentRotation, goalRot, lerpFactor);
            currentFov = Mathf.Lerp(currentFov, goalFov, lerpFactor);

            Vector3 shakeOffset = Vector3.zero;
            if (shakeTimer > 0f && shakeDuration > 0f)
            {
                shakeTimer = Mathf.Max(0f, shakeTimer - deltaTime);
                float normalized = shakeTimer / shakeDuration;
                float strength = shakeIntensity * normalized;
                float phase = (shakeDuration - shakeTimer) * 58f;
                shakeOffset.x = Mathf.Sin(phase) * strength;
                shakeOffset.y = Mathf.Cos(phase * 1.37f) * strength * 0.7f;
            }
            else
            {
                shakeIntensity = 0f;
                shakeDuration = 0f;
            }

            ApplyPose(currentPosition + shakeOffset, currentRotation, currentFov);
        }

        private void ProcessOrbitInput(float deltaTime)
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (keyboard != null)
            {
                if (keyboard.qKey.isPressed)
                {
                    currentYaw -= keyboardYawSpeed * deltaTime;
                }

                if (keyboard.xKey.isPressed)
                {
                    currentYaw += keyboardYawSpeed * deltaTime;
                }

                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    ReleaseCursorLock();
                }
            }

            if (mouse != null)
            {
                bool allowRuntimeCursor = Application.isPlaying && !Application.isBatchMode;
                if (allowRuntimeCursor && mouse.leftButton.wasPressedThisFrame)
                {
                    EventSystem currentEventSystem = EventSystem.current;
                    bool overUi = currentEventSystem != null && currentEventSystem.IsPointerOverGameObject();
                    if (!overUi && Cursor.lockState != CursorLockMode.Locked)
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                }

                bool lookActive = mouse.rightButton.isPressed || (allowRuntimeCursor && Cursor.lockState == CursorLockMode.Locked);
                if (lookActive)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    currentYaw += delta.x * mouseYawSensitivity;
                    currentPitch = Mathf.Clamp(currentPitch - delta.y * mousePitchSensitivity, minPitchDegrees, maxPitchDegrees);
                }
            }

            currentYaw = Mathf.Repeat(currentYaw + 180f, 360f) - 180f;
        }

        private void ComputeExplorePose(out Vector3 pos, out Quaternion rot, out float fov)
        {
            Vector3 targetOrigin = exploreTarget != null ? exploreTarget.position : new Vector3(0f, 0f, -11.5f);
            Vector3 pivot = targetOrigin + Vector3.up * lookAtHeightOffset;

            Quaternion orbitRot = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 offsetDir = orbitRot * Vector3.forward;
            pos = pivot - offsetDir * followDistance;
            pos.x = Mathf.Clamp(pos.x, -14.3f, 24.5f);
            pos.z = Mathf.Clamp(pos.z, -14.3f, 14.3f);
            pos.y = Mathf.Max(1.0f, pos.y);

            Vector3 lookVec = pivot - pos;
            rot = lookVec.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(lookVec.normalized, Vector3.up)
                : Quaternion.Euler(currentPitch, currentYaw, 0f);
            fov = exploreFov;
        }

        private void ComputeAlleyPose(out Vector3 pos, out Quaternion rot, out float fov)
        {
            pos = alleyCombatAnchor != null ? alleyCombatAnchor.position : DefaultAlleyPosition;
            rot = alleyCombatAnchor != null ? alleyCombatAnchor.rotation : DefaultAlleyRotation;
            fov = alleyFov;
        }

        private void ComputeMenuOrbitPose(out Vector3 pos, out Quaternion rot, out float fov)
        {
            float rad = menuOrbitAngleDeg * Mathf.Deg2Rad;
            Vector3 pivot = menuOrbitPivot;
            float radius = menuOrbitRadius;
            float height = menuOrbitHeight;
            fov = menuOrbitFov;

            // London V3 map spans roughly x[-19,27] z[-22,22]. The legacy orbit (r=12.5, h=6.8)
            // ends up inside the buildings, so orbit wide and high above the rooftops instead.
            if (WorldLayoutState.LondonV3Active)
            {
                pivot = new Vector3(4.0f, 1.5f, 0.0f);
                radius = 38.0f;
                height = 22.0f;
                fov = 45.0f;
            }

            pos = new Vector3(
                pivot.x + Mathf.Sin(rad) * radius,
                height,
                pivot.z - Mathf.Cos(rad) * radius);

            Vector3 lookVec = pivot - pos;
            rot = lookVec.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(lookVec.normalized, Vector3.up)
                : Quaternion.identity;
        }

        private void ApplyPose(Vector3 pos, Quaternion rot, float fov)
        {
            Transform tr = CameraTransform;
            tr.SetPositionAndRotation(pos, rot);

            if (targetCamera != null)
            {
                targetCamera.fieldOfView = fov;
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            switch (phase)
            {
                case GamePhase.TownExploration:
                case GamePhase.LureLeadingToAlley:
                case GamePhase.PlantingFakeIntel:
                    IsCameraInputEnabled = true;
                    break;

                case GamePhase.MainMenu:
                case GamePhase.ChapterSelect:
                case GamePhase.IntroCutscene:
                case GamePhase.DialogueOverlay:
                case GamePhase.LureSelection:
                case GamePhase.AlleyCombat:
                case GamePhase.BackroomCombat:
                case GamePhase.GameOverWin:
                case GamePhase.GameOverLose:
                    IsCameraInputEnabled = false;
                    ReleaseCursorLock();
                    break;
            }
        }

        private void HandleIntelToggled()
        {
            ReleaseCursorLock();
        }

        private static void ReleaseCursorLock()
        {
            if (Application.isPlaying && !Application.isBatchMode)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}
