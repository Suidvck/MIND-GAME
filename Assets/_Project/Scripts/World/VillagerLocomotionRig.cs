using MindGame.Core;
using UnityEngine;

namespace MindGame.World
{
    /// <summary>
    /// Procedural Idle/Walk/Sprint/Crouch locomotion rig for imported skinned GLB characters
    /// (Player and all Town NPCs), because the GLB files carry no embedded animation clips.
    /// Zero per-frame GC allocations.
    /// </summary>
    public sealed class VillagerLocomotionRig : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour playerControllerSource;
        [SerializeField] private Transform hips;
        [SerializeField] private Transform spine;
        [SerializeField] private Transform head;
        [SerializeField] private Transform leftUpLeg;
        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightUpLeg;
        [SerializeField] private Transform rightLeg;
        [SerializeField] private Transform leftArm;
        [SerializeField] private Transform leftForeArm;
        [SerializeField] private Transform rightArm;
        [SerializeField] private Transform rightForeArm;

        private ITownPlayerController player;
        private Vector3 lastWorldPosition;
        private bool hasLastPosition;
        private Vector3 hipsPosition;
        private Vector3 spinePosition;
        private Quaternion hipsRotation;
        private Quaternion spineRotation;
        private Quaternion headRotation;
        private Quaternion leftUpLegRotation;
        private Quaternion leftLegRotation;
        private Quaternion rightUpLegRotation;
        private Quaternion rightLegRotation;
        private Quaternion leftArmRotation;
        private Quaternion leftForeArmRotation;
        private Quaternion rightArmRotation;
        private Quaternion rightForeArmRotation;
        private float phase;
        private float idlePhase;
        private float smoothedMoveWeight;
        private float smoothedSpeedRatio;
        private bool basePoseCaptured;

        public bool HasValidBones => hips != null && leftUpLeg != null && rightUpLeg != null;

        public void Configure(Transform rigRoot, MonoBehaviour controller)
        {
            playerControllerSource = controller;
            player = controller as ITownPlayerController;
            BindBonesUnder(rigRoot != null ? rigRoot : transform);
            CaptureBasePose(force: true);
            lastWorldPosition = GetTrackedPosition();
            hasLastPosition = true;
            if (player != null)
            {
                HidePlaceholderBody();
            }
        }

        public void AutoBindFromSelf()
        {
            if (player == null && playerControllerSource != null)
            {
                player = playerControllerSource as ITownPlayerController;
            }

            BindBonesUnder(transform);
            CaptureBasePose(force: true);
            if (player != null)
            {
                HidePlaceholderBody();
            }
        }

        private void BindBonesUnder(Transform root)
        {
            if (root == null)
            {
                return;
            }

            hips = FindBone(root, "Hips");
            spine = FindBone(root, "Spine");
            head = FindBone(root, "Head");
            leftUpLeg = FindBone(root, "LeftUpLeg");
            leftLeg = FindBone(root, "LeftLeg");
            rightUpLeg = FindBone(root, "RightUpLeg");
            rightLeg = FindBone(root, "RightLeg");
            leftArm = FindBone(root, "LeftArm");
            leftForeArm = FindBone(root, "LeftForeArm");
            rightArm = FindBone(root, "RightArm");
            rightForeArm = FindBone(root, "RightForeArm");
        }

        private static Transform FindBone(Transform root, string boneName)
        {
            if (root.name == boneName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindBone(root.GetChild(i), boneName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>The imported villager has its own head and body; hide the primitive placeholder head/hat/body so only one head shows.</summary>
        private void HidePlaceholderBody()
        {
            if (hips == null)
            {
                return;
            }

            HideRenderersUnder(transform.Find("HeadPivot"));
            HideRenderersUnder(transform.Find("TorsoPivot"));
        }

        private static void HideRenderersUnder(Transform root)
        {
            if (root == null)
            {
                return;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer rend = renderers[i];
                if (rend != null && !rend.transform.name.StartsWith("Held", System.StringComparison.Ordinal))
                {
                    rend.enabled = false;
                }
            }
        }

        private void Awake()
        {
            if (player == null && playerControllerSource != null)
            {
                player = playerControllerSource as ITownPlayerController;
            }

            if (hips == null || leftUpLeg == null || rightUpLeg == null || leftArm == null || rightArm == null)
            {
                BindBonesUnder(transform);
            }

            // Deterministic per-character phase offset so crowd NPCs never breathe/walk in unison.
            int hash = gameObject.name != null ? gameObject.name.GetHashCode() : 0;
            float seed = Mathf.Abs(hash % 1000) * 0.006283185f;
            phase = seed;
            idlePhase = seed * 1.7f;

            CaptureBasePose(force: true);
            lastWorldPosition = GetTrackedPosition();
            hasLastPosition = true;
            if (player != null)
            {
                HidePlaceholderBody();
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || hips == null)
            {
                return;
            }

            if (!basePoseCaptured)
            {
                CaptureBasePose(force: true);
            }

            Vector3 currentPosition = GetTrackedPosition();
            float speed = 0f;
            if (hasLastPosition)
            {
                Vector3 deltaPosition = currentPosition - lastWorldPosition;
                deltaPosition.y = 0f;
                speed = deltaPosition.magnitude / dt;
            }
            else
            {
                hasLastPosition = true;
            }

            lastWorldPosition = currentPosition;

            bool isPlayer = player != null;
            bool movementLocked = isPlayer && player.IsMovementLocked;

            // NPCs patrol slower (~1.6–2.4 m/s), so normalize against a lower reference for NPCs to keep strides full & visible.
            float refSpeed = isPlayer ? 5.2f : 2.2f;
            float rawSpeedRatio = movementLocked ? 0f : Mathf.Clamp01(speed / refSpeed);
            float targetMoveWeight = rawSpeedRatio > 0.04f ? 1f : 0f;

            float blendFactor = 1f - Mathf.Exp(-10f * dt);
            smoothedMoveWeight = Mathf.Lerp(smoothedMoveWeight, targetMoveWeight, blendFactor);
            smoothedSpeedRatio = Mathf.Lerp(smoothedSpeedRatio, rawSpeedRatio, blendFactor);

            float crouch = isPlayer && player.IsCrouching ? 1f : 0f;

            // Advance cycles
            float walkFreq = Mathf.Lerp(5.8f, 10.8f, smoothedSpeedRatio);
            phase += dt * walkFreq;
            idlePhase += dt * 2.1f;

            float walkWave = Mathf.Sin(phase);
            float walkWaveCos = Mathf.Cos(phase);
            float absWalk = Mathf.Abs(walkWave);

            // Clear, visible Idle motion (breathing bob, gentle chest tilt, soft arm sway, slight head turn)
            float idleBreath = Mathf.Sin(idlePhase) * 0.018f;
            float idleSway = Mathf.Sin(idlePhase * 0.5f);
            float idleArmSway = Mathf.Sin(idlePhase) * 5.5f;
            float idleHeadYaw = Mathf.Sin(idlePhase * 0.37f) * 6.0f;
            float idleHeadPitch = Mathf.Sin(idlePhase * 0.74f) * 2.2f;

            // Clear, visible Walk motion
            float walkAmp = Mathf.Lerp(0.55f, 1.0f, smoothedSpeedRatio);
            float w = smoothedMoveWeight;
            float invW = 1f - w;

            float hipBob = idleBreath * invW + (absWalk * 0.042f * walkAmp) * w - crouch * 0.14f;
            float hipRoll = (idleSway * 1.6f) * invW + (walkWave * 5.0f * walkAmp) * w;
            float hipYaw = (walkWave * 6.5f * walkAmp) * w;

            hips.localPosition = hipsPosition + Vector3.up * hipBob;
            hips.localRotation = hipsRotation * Quaternion.Euler(0f, hipYaw, hipRoll);

            if (spine != null)
            {
                float spinePitch = (Mathf.Sin(idlePhase) * 2.5f) * invW + (6.0f * walkAmp) * w + 16.0f * crouch;
                float spineYaw = (-walkWave * 7.5f * walkAmp) * w;
                spine.localPosition = spinePosition + Vector3.up * (idleBreath * 0.35f * invW);
                spine.localRotation = spineRotation * Quaternion.Euler(spinePitch, spineYaw, 0f);
            }

            if (head != null)
            {
                float headPitch = idleHeadPitch * invW + (-3.0f * walkAmp) * w - 6.0f * crouch;
                float headYaw = idleHeadYaw * invW + (walkWave * 2.5f * walkAmp) * w;
                head.localRotation = headRotation * Quaternion.Euler(headPitch, headYaw, 0f);
            }

            // Legs: wide, unmistakable swing + knee bend on back-swing
            float thighSwing = 42f * walkAmp * w;
            float leftThighAngle = walkWave * thighSwing + (crouch * -22f);
            float rightThighAngle = -walkWave * thighSwing + (crouch * -22f);
            if (leftUpLeg != null) leftUpLeg.localRotation = leftUpLegRotation * Quaternion.Euler(leftThighAngle, 0f, 0f);
            if (rightUpLeg != null) rightUpLeg.localRotation = rightUpLegRotation * Quaternion.Euler(rightThighAngle, 0f, 0f);

            float leftKneeBend = Mathf.Clamp01(-walkWaveCos * 0.5f + 0.35f) * 38f * walkAmp * w + crouch * 32f;
            float rightKneeBend = Mathf.Clamp01(walkWaveCos * 0.5f + 0.35f) * 38f * walkAmp * w + crouch * 32f;
            if (leftLeg != null) leftLeg.localRotation = leftLegRotation * Quaternion.Euler(leftKneeBend, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = rightLegRotation * Quaternion.Euler(rightKneeBend, 0f, 0f);

            // Arms: counter-swing with natural elbow bend during walk, gentle breathing sway during idle
            float armSwing = 34f * walkAmp * w;
            float leftArmPitch = idleArmSway * invW + (-walkWave * armSwing) * w;
            float rightArmPitch = idleArmSway * invW + (walkWave * armSwing) * w;
            if (leftArm != null) leftArm.localRotation = leftArmRotation * Quaternion.Euler(leftArmPitch, 0f, -6f);
            if (rightArm != null) rightArm.localRotation = rightArmRotation * Quaternion.Euler(rightArmPitch, 0f, 6f);

            float leftElbow = (-8f * invW) + (-14f - Mathf.Max(0f, -walkWave) * 24f * walkAmp) * w;
            float rightElbow = (-8f * invW) + (-14f - Mathf.Max(0f, walkWave) * 24f * walkAmp) * w;
            if (leftForeArm != null) leftForeArm.localRotation = leftForeArmRotation * Quaternion.Euler(leftElbow, 0f, 0f);
            if (rightForeArm != null) rightForeArm.localRotation = rightForeArmRotation * Quaternion.Euler(rightElbow, 0f, 0f);
        }

        private Vector3 GetTrackedPosition()
        {
            return player != null ? player.WorldPosition : transform.position;
        }

        private void CaptureBasePose(bool force)
        {
            if (basePoseCaptured && !force)
            {
                return;
            }

            if (hips != null)
            {
                hipsPosition = hips.localPosition;
                hipsRotation = hips.localRotation;
            }

            if (spine != null)
            {
                spinePosition = spine.localPosition;
                spineRotation = spine.localRotation;
            }

            if (head != null) headRotation = head.localRotation;
            if (leftUpLeg != null) leftUpLegRotation = leftUpLeg.localRotation;
            if (leftLeg != null) leftLegRotation = leftLeg.localRotation;
            if (rightUpLeg != null) rightUpLegRotation = rightUpLeg.localRotation;
            if (rightLeg != null) rightLegRotation = rightLeg.localRotation;
            if (leftArm != null) leftArmRotation = leftArm.localRotation;
            if (leftForeArm != null) leftForeArmRotation = leftForeArm.localRotation;
            if (rightArm != null) rightArmRotation = rightArm.localRotation;
            if (rightForeArm != null) rightForeArmRotation = rightForeArm.localRotation;
            basePoseCaptured = hips != null;
        }
    }
}
