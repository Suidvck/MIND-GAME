using MindGame.Core;
using UnityEngine;

namespace MindGame.World
{
    /// <summary>
    /// Diegetic Cold War resident visual rig featuring coat tinting, clear forward-facing visor,
    /// reusable triangle-fan URP Lit vision cone, behind-the-back stealth ring, and head suspicion/distracted markers.
    /// Zero per-frame GC allocations.
    /// </summary>
    public sealed class TownNpcVisualRig : MonoBehaviour, ITownNpcVisualController
    {
        // Vision cone is hidden from the player; detection logic does not use this renderer.
        private const bool ShowVisionConeVisual = false;
        private const int ConeSegments = 24;
        private const float DefaultConeRange = 10.5f;
        private const float DefaultConeHalfAngle = 68f;
        private const float MinConeHeightOffset = 0.03f;
        private const float MaxConeHeightOffset = 1.60f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Color DefaultCoatColor = new Color(0.29f, 0.42f, 0.54f, 1f);
        private static readonly Quaternion DistractedHeadRot = Quaternion.Euler(26f, 0f, 0f);
        private static readonly Quaternion AlertedHeadRot = Quaternion.Euler(-6f, 0f, 0f);

        [Header("Body & Head References")]
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private Transform headPivot;
        [SerializeField] private Renderer eyeVisorRenderer;

        [Header("Diegetic Ground Vision & Stealth")]
        [SerializeField] private MeshFilter visionConeMeshFilter;
        [SerializeField] private Renderer visionConeRenderer;
        [SerializeField] private float visionConeHeightOffset = 1.50f;
        [SerializeField] private GameObject behindStealthRingObject;
        [SerializeField] private Renderer behindStealthRingRenderer;

        [Header("Diegetic Head Status Indicators")]
        [SerializeField] private GameObject suspicionBarRoot;
        [SerializeField] private Transform suspicionBarFillTransform;
        [SerializeField] private Renderer suspicionBarFillRenderer;
        [SerializeField] private GameObject distractedRingObject;

        [Header("URP Lit Materials")]
        [SerializeField] private Material visionConeNormalMaterial;
        [SerializeField] private Material visionConeDistractedMaterial;
        [SerializeField] private Material visionConeAlertedMaterial;
        [SerializeField] private Material suspicionAmberMaterial;
        [SerializeField] private Material suspicionRedMaterial;

        [Header("Animation & Flash Tuning")]
        [SerializeField] private Color baseCoatColor = DefaultCoatColor;
        [SerializeField] private float reactionFlashDuration = 0.35f;
        [SerializeField] private float headTiltSpeed = 10f;
        [SerializeField] private Color positiveFlashColor = new Color(0.18f, 1.0f, 0.42f, 1f);
        [SerializeField] private Color negativeFlashColor = new Color(1.0f, 0.18f, 0.14f, 1f);
        [SerializeField] private float suspicionFillMaxWidth = 0.72f;

        private MaterialPropertyBlock bodyPropertyBlock;
        private Mesh proceduralVisionConeMesh;
        private Vector3[] coneVertices;
        private Vector3[] coneNormals;
        private Vector2[] coneUvs;
        private int[] coneTriangles;

        private float currentConeRange = -1f;
        private float currentConeHalfAngle = -1f;
        private bool coneHiddenByState;

        private Quaternion targetHeadLocalRotation = Quaternion.identity;
        private bool headSettled = true;

        private float flashTimer;
        private Color activeFlashColor;
        private bool flashDirty;

        public NpcBehaviorState CurrentBehaviorState { get; private set; } = NpcBehaviorState.Idle;
        public AttentionState CurrentAttention { get; private set; } = AttentionState.LookingAtPlayer;
        public int CurrentSuspicion { get; private set; }
        public bool IsBehindStealthRingVisible => behindStealthRingObject != null && behindStealthRingObject.activeSelf;
        public bool IsSuspicionBarVisible => suspicionBarRoot != null && suspicionBarRoot.activeSelf;
        public bool IsDistractedRingVisible => distractedRingObject != null && distractedRingObject.activeSelf;
        public float CurrentVisionRange => currentConeRange;
        public float CurrentVisionHalfAngle => currentConeHalfAngle;
        public float VisionConeHeightOffset => visionConeHeightOffset;

        private void Awake()
        {
            EnsurePropertyBlock();
            EnsureVisionConeMesh();
            ApplyBodyColor(baseCoatColor, Color.black);
            if (!ShowVisionConeVisual && visionConeRenderer != null)
            {
                SetObjectActiveIfChanged(visionConeRenderer.gameObject, false);
            }
        }

        private void OnDestroy()
        {
            if (proceduralVisionConeMesh != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(proceduralVisionConeMesh);
                }
                else
                {
                    DestroyImmediate(proceduralVisionConeMesh);
                }

                proceduralVisionConeMesh = null;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (headPivot != null && !headSettled)
            {
                float angle = Quaternion.Angle(headPivot.localRotation, targetHeadLocalRotation);
                if (angle <= 0.05f)
                {
                    headPivot.localRotation = targetHeadLocalRotation;
                    headSettled = true;
                }
                else
                {
                    float factor = 1f - Mathf.Exp(-headTiltSpeed * dt);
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
        /// Wires all diegetic visual references and URP Lit materials from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            Renderer body,
            Transform head,
            Renderer eyeVisor,
            MeshFilter coneMeshFilter,
            Renderer coneRenderer,
            GameObject stealthRingObj,
            Renderer stealthRingRenderer,
            GameObject suspBarRoot,
            Transform suspBarFillTransform,
            Renderer suspBarFillRenderer,
            GameObject distRingObj,
            Material coneNormalMat,
            Material coneDistractedMat,
            Material coneAlertedMat,
            Material suspAmberMat,
            Material suspRedMat,
            float coneHeightOffset = 0.03f)
        {
            bodyRenderer = body;
            headPivot = head;
            eyeVisorRenderer = eyeVisor;
            visionConeMeshFilter = coneMeshFilter;
            visionConeRenderer = coneRenderer;
            behindStealthRingObject = stealthRingObj;
            behindStealthRingRenderer = stealthRingRenderer;
            suspicionBarRoot = suspBarRoot;
            suspicionBarFillTransform = suspBarFillTransform;
            suspicionBarFillRenderer = suspBarFillRenderer;
            distractedRingObject = distRingObj;
            visionConeNormalMaterial = coneNormalMat;
            visionConeDistractedMaterial = coneDistractedMat;
            visionConeAlertedMaterial = coneAlertedMat;
            suspicionAmberMaterial = suspAmberMat;
            suspicionRedMaterial = suspRedMat;
            visionConeHeightOffset = Mathf.Clamp(coneHeightOffset, MinConeHeightOffset, MaxConeHeightOffset);

            if (body != null && body.sharedMaterial != null && body.sharedMaterial.HasProperty(BaseColorId))
            {
                baseCoatColor = body.sharedMaterial.GetColor(BaseColorId);
            }

            EnsurePropertyBlock();
            flashTimer = 0f;
            flashDirty = false;
            headSettled = true;
            if (headPivot != null)
            {
                headPivot.localRotation = Quaternion.identity;
            }

            if (visionConeMeshFilter != null)
            {
                visionConeMeshFilter.transform.localPosition = new Vector3(0f, visionConeHeightOffset, 0f);
            }

            if (visionConeRenderer != null && visionConeNormalMaterial != null)
            {
                visionConeRenderer.sharedMaterial = visionConeNormalMaterial;
            }

            SetObjectActiveIfChanged(behindStealthRingObject, false);
            SetObjectActiveIfChanged(suspicionBarRoot, false);
            SetObjectActiveIfChanged(distractedRingObject, false);
            ApplyBodyColor(baseCoatColor, Color.black);
        }

        /// <summary>
        /// Sets ground Y elevation offset for this NPC's vision cone so overlapping cones do not z-fight.
        /// </summary>
        public void SetVisionConeElevation(float heightOffset)
        {
            visionConeHeightOffset = Mathf.Clamp(heightOffset, MinConeHeightOffset, MaxConeHeightOffset);
            if (visionConeMeshFilter != null)
            {
                visionConeMeshFilter.transform.localPosition = new Vector3(0f, visionConeHeightOffset, 0f);
            }
        }

        /// <summary>
        /// Applies the resident's coat tint via MaterialPropertyBlock without instantiating materials.
        /// </summary>
        public void ApplyProfileAppearance(NpcProfileData profile)
        {
            baseCoatColor = profile != null ? profile.placeholderCoatColor : DefaultCoatColor;
            flashTimer = 0f;
            flashDirty = false;
            ApplyBodyColor(baseCoatColor, Color.black);
        }

        /// <summary>
        /// Updates diegetic vision cone tint, behind-the-back stealth ring, and head suspicion/distracted markers.
        /// Zero per-frame GC allocations.
        /// </summary>
        public void UpdateDiegeticState(
            NpcBehaviorState behavior,
            AttentionState attention,
            int suspicion,
            bool behindStealthReady,
            bool isEliminated)
        {
            CurrentBehaviorState = behavior;
            CurrentAttention = attention;
            CurrentSuspicion = suspicion;

            bool activeInTown = !isEliminated && behavior != NpcBehaviorState.InCombat;
            coneHiddenByState = !activeInTown;

            if (visionConeRenderer != null)
            {
                bool showCone = ShowVisionConeVisual && activeInTown && currentConeRange > 0.05f && currentConeHalfAngle > 0.5f;
                SetObjectActiveIfChanged(visionConeRenderer.gameObject, showCone);

                Material targetConeMat;
                if (behavior == NpcBehaviorState.Alerted ||
                    behavior == NpcBehaviorState.PostPluckScrutiny ||
                    suspicion >= 65)
                {
                    targetConeMat = visionConeAlertedMaterial;
                }
                else if (attention == AttentionState.Distracted || behavior == NpcBehaviorState.Distracted)
                {
                    targetConeMat = visionConeDistractedMaterial;
                }
                else
                {
                    targetConeMat = visionConeNormalMaterial;
                }

                if (targetConeMat != null && visionConeRenderer.sharedMaterial != targetConeMat)
                {
                    visionConeRenderer.sharedMaterial = targetConeMat;
                }
            }

            bool showStealthRing = activeInTown && behindStealthReady;
            SetObjectActiveIfChanged(behindStealthRingObject, showStealthRing);
            if (showStealthRing && behindStealthRingRenderer != null && !behindStealthRingRenderer.enabled)
            {
                behindStealthRingRenderer.enabled = true;
            }

            bool showPositiveSuspicion = behavior == NpcBehaviorState.WalkingToAlley ||
                                         behavior == NpcBehaviorState.PostPluckScrutiny;
            bool showSuspicionBar = activeInTown && (showPositiveSuspicion ? suspicion > 0 : suspicion > 25);
            SetObjectActiveIfChanged(suspicionBarRoot, showSuspicionBar);
            if (showSuspicionBar)
            {
                if (suspicionBarFillTransform != null)
                {
                    float fraction = Mathf.Clamp01(suspicion * 0.01f);
                    float width = suspicionFillMaxWidth * fraction;
                    Vector3 scale = suspicionBarFillTransform.localScale;
                    suspicionBarFillTransform.localScale = new Vector3(width, scale.y, scale.z);
                    suspicionBarFillTransform.localPosition = new Vector3((width - suspicionFillMaxWidth) * 0.5f, 0f, 0f);
                }

                if (suspicionBarFillRenderer != null)
                {
                    Material barMat = suspicion > 65 ? suspicionRedMaterial : suspicionAmberMaterial;
                    if (barMat != null && suspicionBarFillRenderer.sharedMaterial != barMat)
                    {
                        suspicionBarFillRenderer.sharedMaterial = barMat;
                    }
                }
            }

            bool showDistracted = activeInTown && (attention == AttentionState.Distracted || behavior == NpcBehaviorState.Distracted);
            SetObjectActiveIfChanged(distractedRingObject, showDistracted);

            if (showDistracted)
            {
                targetHeadLocalRotation = DistractedHeadRot;
            }
            else if (behavior == NpcBehaviorState.Alerted || behavior == NpcBehaviorState.PostPluckScrutiny)
            {
                targetHeadLocalRotation = AlertedHeadRot;
            }
            else
            {
                targetHeadLocalRotation = Quaternion.identity;
            }

            headSettled = headPivot == null || Quaternion.Angle(headPivot.localRotation, targetHeadLocalRotation) <= 0.05f;
            if (headPivot != null && headSettled)
            {
                headPivot.localRotation = targetHeadLocalRotation;
            }
        }

        /// <summary>
        /// Resizes the pre-allocated procedural triangle-fan vision cone mesh in XZ ground space. Zero GC after init.
        /// </summary>
        public void UpdateVisionConeGeometry(float range, float halfAngleDegrees)
        {
            float safeRange = Mathf.Max(0f, range);
            float safeAngle = Mathf.Clamp(halfAngleDegrees, 0f, 175f);

            bool shouldBeActive = ShowVisionConeVisual && !coneHiddenByState && safeRange > 0.05f && safeAngle > 0.5f;
            if (visionConeRenderer != null)
            {
                SetObjectActiveIfChanged(visionConeRenderer.gameObject, shouldBeActive);
            }

            if (safeRange <= 0.05f || safeAngle <= 0.5f)
            {
                currentConeRange = safeRange;
                currentConeHalfAngle = safeAngle;
                return;
            }

            EnsureVisionConeMesh();
            if (proceduralVisionConeMesh == null)
            {
                return;
            }

            if (Mathf.Approximately(safeRange, currentConeRange) &&
                Mathf.Approximately(safeAngle, currentConeHalfAngle))
            {
                return;
            }

            currentConeRange = safeRange;
            currentConeHalfAngle = safeAngle;

            coneVertices[0] = Vector3.zero;
            for (int i = 0; i <= ConeSegments; i++)
            {
                float t = i / (float)ConeSegments;
                float angleDeg = Mathf.Lerp(-safeAngle, safeAngle, t);
                float angleRad = angleDeg * Mathf.Deg2Rad;
                coneVertices[i + 1] = new Vector3(
                    Mathf.Sin(angleRad) * safeRange,
                    0f,
                    Mathf.Cos(angleRad) * safeRange);
            }

            proceduralVisionConeMesh.SetVertices(coneVertices);
            proceduralVisionConeMesh.RecalculateBounds();
        }

        /// <summary>
        /// Plays a brief green (positive) or red (negative) coat flash.
        /// </summary>
        public void PlayReactionFlash(bool positive)
        {
            activeFlashColor = positive ? positiveFlashColor : negativeFlashColor;
            flashTimer = reactionFlashDuration;
            flashDirty = true;
            ApplyBodyColor(Color.Lerp(baseCoatColor, activeFlashColor, 0.75f), activeFlashColor * 1.4f);
        }

        private void EnsureVisionConeMesh()
        {
            if (visionConeMeshFilter == null)
            {
                return;
            }

            if (proceduralVisionConeMesh == null)
            {
                int vertexCount = ConeSegments + 2;
                coneVertices = new Vector3[vertexCount];
                coneNormals = new Vector3[vertexCount];
                coneUvs = new Vector2[vertexCount];
                coneTriangles = new int[ConeSegments * 3];

                coneVertices[0] = Vector3.zero;
                coneNormals[0] = Vector3.up;
                coneUvs[0] = new Vector2(0.5f, 0f);

                for (int i = 0; i <= ConeSegments; i++)
                {
                    float t = i / (float)ConeSegments;
                    float rad = Mathf.Lerp(-DefaultConeHalfAngle, DefaultConeHalfAngle, t) * Mathf.Deg2Rad;
                    coneVertices[i + 1] = new Vector3(
                        Mathf.Sin(rad) * DefaultConeRange,
                        0f,
                        Mathf.Cos(rad) * DefaultConeRange);
                    coneNormals[i + 1] = Vector3.up;
                    coneUvs[i + 1] = new Vector2(t, 1f);
                }

                for (int i = 0; i < ConeSegments; i++)
                {
                    int tri = i * 3;
                    coneTriangles[tri] = 0;
                    coneTriangles[tri + 1] = i + 1;
                    coneTriangles[tri + 2] = i + 2;
                }

                proceduralVisionConeMesh = new Mesh
                {
                    name = "ProceduralVisionCone"
                };
                proceduralVisionConeMesh.MarkDynamic();
                proceduralVisionConeMesh.vertices = coneVertices;
                proceduralVisionConeMesh.normals = coneNormals;
                proceduralVisionConeMesh.uv = coneUvs;
                proceduralVisionConeMesh.triangles = coneTriangles;
                proceduralVisionConeMesh.RecalculateBounds();
            }

            if (visionConeMeshFilter.sharedMesh != proceduralVisionConeMesh)
            {
                visionConeMeshFilter.sharedMesh = proceduralVisionConeMesh;
            }

            Transform coneTr = visionConeMeshFilter.transform;
            coneTr.localPosition = new Vector3(0f, visionConeHeightOffset, 0f);
            coneTr.localRotation = Quaternion.identity;
            coneTr.localScale = Vector3.one;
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

        private static void SetObjectActiveIfChanged(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }
    }
}
