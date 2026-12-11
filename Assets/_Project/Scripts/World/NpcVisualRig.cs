using MindGame.Core;
using UnityEngine;

namespace MindGame.World
{
    /// <summary>
    /// Renders the placeholder Checkpoint NPC silhouette (Capsule body, Head cube, Visor bar, Status beacon),
    /// coat tint, attention head-turn poses, and short reaction flashes with zero per-frame allocations.
    /// </summary>
    public sealed class NpcVisualRig : MonoBehaviour, INpcVisualController
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Mesh & Pivot References")]
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private Transform headPivot;
        [SerializeField] private Renderer eyeVisorRenderer;
        [SerializeField] private Renderer statusRingRenderer;

        [Header("Attention State Materials")]
        [SerializeField] private Material lookingAtMaterial;
        [SerializeField] private Material lookingAwayMaterial;
        [SerializeField] private Material distractedMaterial;

        [Header("Head Rotation & Flash Tuning")]
        [SerializeField] private float headTurnSpeed = 12f;
        [SerializeField] private float lookingAwayYawDegrees = 55f;
        [SerializeField] private float distractedPitchDegrees = 34f;
        [SerializeField] private float distractedYawDegrees = -14f;
        [SerializeField] private float reactionFlashDuration = 0.35f;
        [SerializeField] private Color positiveFlashColor = new Color(0.18f, 1.0f, 0.42f, 1f);
        [SerializeField] private Color negativeFlashColor = new Color(1.0f, 0.18f, 0.14f, 1f);

        private MaterialPropertyBlock bodyPropertyBlock;
        private Color baseCoatColor = new Color(0.29f, 0.42f, 0.54f, 1f);
        private Quaternion targetHeadLocalRotation = Quaternion.identity;
        private bool headSettled = true;

        private float flashTimer;
        private Color activeFlashColor;
        private bool flashDirty;

        public AttentionState CurrentAttention { get; private set; } = AttentionState.LookingAtPlayer;
        public Color CurrentCoatColor => baseCoatColor;
        public Transform HeadPivot => headPivot;
        public bool IsFlashing => flashTimer > 0f;

        private void Awake()
        {
            ServiceRegistry.Register<INpcVisualController>(this);
            EnsurePropertyBlock();
            ApplyBodyColor(baseCoatColor, Color.black);
            SetAttentionVisual(CurrentAttention);
        }

        private void OnDestroy()
        {
            ServiceRegistry.Unregister<INpcVisualController>(this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (headPivot != null && !headSettled)
            {
                float remainingAngle = Quaternion.Angle(headPivot.localRotation, targetHeadLocalRotation);
                if (remainingAngle <= 0.05f)
                {
                    headPivot.localRotation = targetHeadLocalRotation;
                    headSettled = true;
                }
                else
                {
                    float factor = 1f - Mathf.Exp(-headTurnSpeed * dt);
                    headPivot.localRotation = Quaternion.Slerp(headPivot.localRotation, targetHeadLocalRotation, factor);
                    if (Quaternion.Angle(headPivot.localRotation, targetHeadLocalRotation) <= 0.05f)
                    {
                        headPivot.localRotation = targetHeadLocalRotation;
                        headSettled = true;
                    }
                }
            }

            if (flashTimer > 0f)
            {
                flashTimer = Mathf.Max(0f, flashTimer - dt);
                float safeDuration = Mathf.Max(0.01f, reactionFlashDuration);
                float t = flashTimer / safeDuration;
                Color blendedBase = Color.Lerp(baseCoatColor, activeFlashColor, t * 0.75f);
                Color emission = activeFlashColor * (t * 1.4f);
                ApplyBodyColor(blendedBase, emission);
            }
            else if (flashDirty)
            {
                ApplyBodyColor(baseCoatColor, Color.black);
                flashDirty = false;
            }
        }

        /// <summary>
        /// Wires body, head pivot, visor, status ring, and attention state materials.
        /// </summary>
        public void ConfigureReferences(
            Renderer body,
            Transform head,
            Renderer visor,
            Renderer statusRing,
            Material lookingAtMat,
            Material lookingAwayMat,
            Material distractedMat)
        {
            bodyRenderer = body;
            headPivot = head;
            eyeVisorRenderer = visor;
            statusRingRenderer = statusRing;
            lookingAtMaterial = lookingAtMat;
            lookingAwayMaterial = lookingAwayMat;
            distractedMaterial = distractedMat;

            EnsurePropertyBlock();
            if (headPivot != null)
            {
                headPivot.localRotation = Quaternion.identity;
            }

            headSettled = true;
            flashTimer = 0f;
            flashDirty = false;

            ApplyBodyColor(baseCoatColor, Color.black);
            SetAttentionVisual(AttentionState.LookingAtPlayer);
            ServiceRegistry.Register<INpcVisualController>(this);
        }

        /// <summary>
        /// Applies the active NPC profile coat color via MaterialPropertyBlock (no material instancing).
        /// </summary>
        public void ApplyProfileAppearance(NpcProfileData profile)
        {
            baseCoatColor = profile != null
                ? profile.placeholderCoatColor
                : new Color(0.29f, 0.42f, 0.54f, 1f);

            flashTimer = 0f;
            flashDirty = false;
            ApplyBodyColor(baseCoatColor, Color.black);
        }

        /// <summary>
        /// Updates target head orientation and swaps visor/beacon materials for the current AttentionState.
        /// </summary>
        public void SetAttentionVisual(AttentionState state)
        {
            CurrentAttention = state;
            Material stateMat;

            switch (state)
            {
                case AttentionState.LookingAway:
                    targetHeadLocalRotation = Quaternion.Euler(0f, lookingAwayYawDegrees, 0f);
                    stateMat = lookingAwayMaterial;
                    break;

                case AttentionState.Distracted:
                    targetHeadLocalRotation = Quaternion.Euler(distractedPitchDegrees, distractedYawDegrees, 0f);
                    stateMat = distractedMaterial;
                    break;

                default:
                    targetHeadLocalRotation = Quaternion.identity;
                    stateMat = lookingAtMaterial;
                    break;
            }

            headSettled = headPivot == null || Quaternion.Angle(headPivot.localRotation, targetHeadLocalRotation) <= 0.05f;
            if (headPivot != null && headSettled)
            {
                headPivot.localRotation = targetHeadLocalRotation;
            }

            if (stateMat != null)
            {
                if (eyeVisorRenderer != null && eyeVisorRenderer.sharedMaterial != stateMat)
                {
                    eyeVisorRenderer.sharedMaterial = stateMat;
                }

                if (statusRingRenderer != null && statusRingRenderer.sharedMaterial != stateMat)
                {
                    statusRingRenderer.sharedMaterial = stateMat;
                }
            }
        }

        /// <summary>
        /// Plays a brief positive (green) or negative (red) body flash reaction.
        /// </summary>
        public void PlayReactionFlash(bool positive)
        {
            activeFlashColor = positive ? positiveFlashColor : negativeFlashColor;
            flashTimer = reactionFlashDuration;
            flashDirty = true;
            ApplyBodyColor(Color.Lerp(baseCoatColor, activeFlashColor, 0.75f), activeFlashColor * 1.4f);
        }

        private void EnsurePropertyBlock()
        {
            if (bodyPropertyBlock == null)
            {
                bodyPropertyBlock = new MaterialPropertyBlock();
            }
        }

        private void ApplyBodyColor(Color baseColor, Color emissionColor)
        {
            if (bodyRenderer == null)
            {
                return;
            }

            EnsurePropertyBlock();
            bodyPropertyBlock.SetColor(BaseColorId, baseColor);
            bodyPropertyBlock.SetColor(EmissionColorId, emissionColor);
            bodyRenderer.SetPropertyBlock(bodyPropertyBlock);
        }
    }
}
