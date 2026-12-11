using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Smoothly transitions the main camera between Checkpoint and Backroom anchors
    /// and applies decaying hit-shake offsets in LateUpdate with zero GC allocations.
    /// </summary>
    public sealed class CameraRigController : MonoBehaviour, ICameraRigController
    {
        private static readonly Vector3 DefaultCheckpointPos = new Vector3(0.0f, 2.15f, -3.55f);
        private static readonly Quaternion DefaultCheckpointRot = Quaternion.Euler(14.0f, 0.0f, 0.0f);
        private static readonly Vector3 DefaultBackroomPos = new Vector3(13.0f, 5.20f, -6.20f);
        private static readonly Quaternion DefaultBackroomRot = Quaternion.Euler(36.0f, 0.0f, 0.0f);

        [Header("Camera & Anchors")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform checkpointAnchor;
        [SerializeField] private Transform backroomAnchor;

        [Header("Transition & FOV")]
        [SerializeField] private float checkpointFov = 50f;
        [SerializeField] private float backroomFov = 48f;
        [SerializeField] private float transitionSpeed = 6.0f;

        private Vector3 basePosition;
        private Quaternion baseRotation;
        private float baseFov;

        private Vector3 goalPosition;
        private Quaternion goalRotation;
        private float goalFov;

        private float shakeIntensity;
        private float shakeDuration;
        private float shakeTimer;

        private void Awake()
        {
            ServiceRegistry.Register<ICameraRigController>(this);
            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
            }

            SnapToZone(GameZone.Checkpoint);
        }

        private void OnDestroy()
        {
            ServiceRegistry.Unregister<ICameraRigController>(this);
        }

        private void LateUpdate()
        {
            TickCamera(Time.deltaTime);
        }

        /// <summary>
        /// Wires camera and anchor transform references from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            Camera cam,
            Transform cameraAnchorCheckpoint,
            Transform cameraAnchorBackroom,
            float checkpointFieldOfView = 50f,
            float backroomFieldOfView = 48f)
        {
            targetCamera = cam != null ? cam : GetComponent<Camera>();
            checkpointAnchor = cameraAnchorCheckpoint;
            backroomAnchor = cameraAnchorBackroom;
            checkpointFov = checkpointFieldOfView;
            backroomFov = backroomFieldOfView;
            ServiceRegistry.Register<ICameraRigController>(this);
        }

        public void SnapToZone(GameZone zone)
        {
            ResolveGoalPose(zone, out goalPosition, out goalRotation, out goalFov);
            basePosition = goalPosition;
            baseRotation = goalRotation;
            baseFov = goalFov;
            shakeTimer = 0f;
            shakeIntensity = 0f;
            shakeDuration = 0f;

            ApplyPoseToTransform(basePosition, baseRotation, baseFov);
        }

        public void TransitionToZone(GameZone zone)
        {
            ResolveGoalPose(zone, out goalPosition, out goalRotation, out goalFov);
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

        /// <summary>
        /// Updates camera interpolation and shake decay deterministically with zero GC allocations.
        /// </summary>
        public void TickCamera(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            float lerpFactor = 1f - Mathf.Exp(-transitionSpeed * deltaTime);
            basePosition = Vector3.Lerp(basePosition, goalPosition, lerpFactor);
            baseRotation = Quaternion.Slerp(baseRotation, goalRotation, lerpFactor);
            baseFov = Mathf.Lerp(baseFov, goalFov, lerpFactor);

            Vector3 shakeOffset = Vector3.zero;
            if (shakeTimer > 0f && shakeDuration > 0f)
            {
                shakeTimer = Mathf.Max(0f, shakeTimer - deltaTime);
                float normalized = shakeTimer / shakeDuration;
                float currentStrength = shakeIntensity * normalized;
                float phase = (shakeDuration - shakeTimer) * 58f;
                shakeOffset.x = Mathf.Sin(phase) * currentStrength;
                shakeOffset.y = Mathf.Cos(phase * 1.37f) * currentStrength * 0.7f;
            }
            else
            {
                shakeIntensity = 0f;
                shakeDuration = 0f;
            }

            ApplyPoseToTransform(basePosition + shakeOffset, baseRotation, baseFov);
        }

        private void ResolveGoalPose(GameZone zone, out Vector3 pos, out Quaternion rot, out float fov)
        {
            if (zone == GameZone.Backroom)
            {
                pos = backroomAnchor != null ? backroomAnchor.position : DefaultBackroomPos;
                rot = backroomAnchor != null ? backroomAnchor.rotation : DefaultBackroomRot;
                fov = backroomFov;
            }
            else
            {
                pos = checkpointAnchor != null ? checkpointAnchor.position : DefaultCheckpointPos;
                rot = checkpointAnchor != null ? checkpointAnchor.rotation : DefaultCheckpointRot;
                fov = checkpointFov;
            }
        }

        private void ApplyPoseToTransform(Vector3 pos, Quaternion rot, float fov)
        {
            Transform targetTransform = targetCamera != null ? targetCamera.transform : transform;
            targetTransform.SetPositionAndRotation(pos, rot);

            if (targetCamera != null)
            {
                targetCamera.fieldOfView = fov;
            }
        }
    }
}
