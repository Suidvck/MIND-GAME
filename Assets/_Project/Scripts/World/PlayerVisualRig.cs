using MindGame.Core;
using UnityEngine;

namespace MindGame.World
{
    /// <summary>
    /// Renders the Town District player trenchcoat silhouette with smooth crouch posture lowering,
    /// physical right-hand held prop attachments, and brief stealth reach animations. Zero per-frame GC.
    /// </summary>
    public sealed class PlayerVisualRig : MonoBehaviour
    {
        [Header("Gameplay & Visual Pivots")]
        [SerializeField] private MonoBehaviour playerControllerSource;
        [SerializeField] private Transform torsoPivot;
        [SerializeField] private Transform headPivot;
        [SerializeField] private Transform rightArmPivot;

        [Header("Physical Right-Hand Held Props")]
        [SerializeField] private GameObject heldCoffeeVisual;
        [SerializeField] private GameObject heldCigaretteVisual;
        [SerializeField] private GameObject heldNewspaperVisual;
        [SerializeField] private Renderer[] visualRenderers;

        [Header("Posture & Stealth Gesture Tuning")]
        [SerializeField] private float crouchLerpSpeed = 12f;
        [SerializeField] private float gestureDuration = 0.42f;
        [SerializeField] private Vector3 standingTorsoLocalPos = new Vector3(0f, 0.92f, 0f);
        [SerializeField] private Vector3 crouchedTorsoLocalPos = new Vector3(0f, 0.56f, 0.08f);
        [SerializeField] private Vector3 crouchedTorsoEuler = new Vector3(16f, 0f, 0f);
        [SerializeField] private Vector3 standingHeadLocalPos = new Vector3(0f, 1.72f, 0f);
        [SerializeField] private Vector3 crouchedHeadLocalPos = new Vector3(0f, 1.24f, 0.22f);

        private ITownPlayerController playerController;
        private bool isCrouchingVisual;
        private float crouchBlend = -1f;

        private ShelfItemType currentHeldProp = ShelfItemType.None;
        private StealthActionType activeGesture = StealthActionType.None;
        private float gestureTimer;
        private bool gestureDirty;

        private Vector3 rightArmDefaultLocalPos;
        private Quaternion rightArmDefaultLocalRot = Quaternion.identity;
        private bool armDefaultCaptured;
        private bool isVisibleInZone = true;

        public bool IsCrouchingVisual => isCrouchingVisual;
        public ShelfItemType CurrentHeldProp => currentHeldProp;
        public bool IsPlayingStealthGesture => gestureTimer > 0f;
        public StealthActionType ActiveStealthGesture => activeGesture;

        private void Awake()
        {
            ResolvePlayerController();
            CaptureArmDefaultPose();
            ApplyCrouchPose(0f);
            SetHeldPropVisual(ShelfItemType.None);
        }

        private void OnEnable()
        {
            GameEvents.OnHeldShelfItemChanged += HandleHeldShelfItemChanged;
            GameEvents.OnStealthActionResolved += HandleStealthActionResolved;
            GameEvents.OnZoneChanged += HandleZoneChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnHeldShelfItemChanged -= HandleHeldShelfItemChanged;
            GameEvents.OnStealthActionResolved -= HandleStealthActionResolved;
            GameEvents.OnZoneChanged -= HandleZoneChanged;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (playerController != null)
            {
                isCrouchingVisual = playerController.IsCrouching;
            }

            float targetBlend = isCrouchingVisual ? 1f : 0f;
            if (!Mathf.Approximately(crouchBlend, targetBlend))
            {
                float current = crouchBlend < 0f ? targetBlend : crouchBlend;
                crouchBlend = Mathf.MoveTowards(current, targetBlend, crouchLerpSpeed * dt);
                ApplyCrouchPose(crouchBlend);
            }

            if (rightArmPivot != null)
            {
                if (gestureTimer > 0f)
                {
                    gestureTimer = Mathf.Max(0f, gestureTimer - dt);
                    float safeDuration = Mathf.Max(0.01f, gestureDuration);
                    float progress = 1f - (gestureTimer / safeDuration);
                    float curve = Mathf.Sin(progress * Mathf.PI);

                    if (activeGesture == StealthActionType.PluckHair)
                    {
                        rightArmPivot.localPosition = rightArmDefaultLocalPos + new Vector3(-0.04f * curve, 0.22f * curve, 0.36f * curve);
                        rightArmPivot.localRotation = Quaternion.Euler(-85f * curve, -14f * curve, 0f);
                    }
                    else
                    {
                        rightArmPivot.localPosition = rightArmDefaultLocalPos + new Vector3(-0.06f * curve, -0.08f * curve, 0.34f * curve);
                        rightArmPivot.localRotation = Quaternion.Euler(-52f * curve, -18f * curve, 0f);
                    }

                    gestureDirty = true;
                }
                else if (gestureDirty)
                {
                    if (armDefaultCaptured)
                    {
                        rightArmPivot.localPosition = rightArmDefaultLocalPos;
                        rightArmPivot.localRotation = rightArmDefaultLocalRot;
                    }

                    activeGesture = StealthActionType.None;
                    gestureDirty = false;
                }
            }
        }

        /// <summary>
        /// Wires player controller source, body/arm pivots, held prop meshes, and visual renderers.
        /// </summary>
        public void ConfigureReferences(
            MonoBehaviour playerSource,
            Transform torso,
            Transform head,
            Transform rightArm,
            GameObject coffeeVisual,
            GameObject cigaretteVisual,
            GameObject newspaperVisual,
            Renderer[] allVisualRenderers)
        {
            playerControllerSource = playerSource;
            playerController = playerSource as ITownPlayerController;
            torsoPivot = torso;
            headPivot = head;
            rightArmPivot = rightArm;
            heldCoffeeVisual = coffeeVisual;
            heldCigaretteVisual = cigaretteVisual;
            heldNewspaperVisual = newspaperVisual;
            visualRenderers = allVisualRenderers;

            armDefaultCaptured = false;
            CaptureArmDefaultPose();
            isCrouchingVisual = false;
            crouchBlend = -1f;
            ApplyCrouchPose(0f);

            gestureTimer = 0f;
            gestureDirty = false;
            activeGesture = StealthActionType.None;
            isVisibleInZone = true;
            SetHeldPropVisual(ShelfItemType.None);
        }

        /// <summary>
        /// Sets the target crouch posture state manually (also synced from ITownPlayerController in Update).
        /// </summary>
        public void SetCrouchingVisual(bool crouching)
        {
            isCrouchingVisual = crouching;
        }

        /// <summary>
        /// Shows the physical prop mesh attached to the player's right hand, hiding others. Zero GC.
        /// </summary>
        public void SetHeldPropVisual(ShelfItemType itemType)
        {
            currentHeldProp = itemType;
            bool allowHeldMesh = isVisibleInZone;
            SetActiveIfChanged(heldCoffeeVisual, allowHeldMesh && itemType == ShelfItemType.Coffee);
            SetActiveIfChanged(heldCigaretteVisual, allowHeldMesh && itemType == ShelfItemType.Cigarette);
            SetActiveIfChanged(heldNewspaperVisual, allowHeldMesh && itemType == ShelfItemType.Newspaper);
        }

        /// <summary>
        /// Plays a brief forward right-arm stealth reach gesture for Hair Pluck or Pickpocket. Zero GC.
        /// </summary>
        public void PlayStealthGesture(StealthActionType action)
        {
            CaptureArmDefaultPose();
            activeGesture = action;
            if (action == StealthActionType.None)
            {
                gestureTimer = 0f;
                return;
            }

            gestureTimer = Mathf.Max(0.05f, gestureDuration);
            gestureDirty = true;
        }

        private void ApplyCrouchPose(float blend)
        {
            crouchBlend = blend;

            if (torsoPivot != null)
            {
                torsoPivot.localPosition = Vector3.Lerp(standingTorsoLocalPos, crouchedTorsoLocalPos, blend);
                torsoPivot.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(crouchedTorsoEuler), blend);
            }

            if (headPivot != null)
            {
                headPivot.localPosition = Vector3.Lerp(standingHeadLocalPos, crouchedHeadLocalPos, blend);
            }
        }

        private void HandleHeldShelfItemChanged(ShelfItemType itemType)
        {
            SetHeldPropVisual(itemType);
        }

        private void HandleStealthActionResolved(
            string npcId,
            StealthActionType action,
            StealAttemptOutcome outcome,
            string message)
        {
            if (action != StealthActionType.None)
            {
                PlayStealthGesture(action);
            }
        }

        private void HandleZoneChanged(GameZone zone)
        {
            bool visible = zone == GameZone.TownDistrict || zone == GameZone.Checkpoint;
            isVisibleInZone = visible;

            if (visualRenderers != null)
            {
                for (int i = 0; i < visualRenderers.Length; i++)
                {
                    Renderer rend = visualRenderers[i];
                    if (rend != null && rend.enabled != visible)
                    {
                        rend.enabled = visible;
                    }
                }
            }

            SetHeldPropVisual(currentHeldProp);
        }

        private void ResolvePlayerController()
        {
            if (playerController is Object unityObj && unityObj == null)
            {
                playerController = null;
            }

            if (playerController == null && playerControllerSource != null)
            {
                playerController = playerControllerSource as ITownPlayerController;
            }

            if (playerController == null)
            {
                ServiceRegistry.TryGet(out playerController);
            }
        }

        private void CaptureArmDefaultPose()
        {
            if (armDefaultCaptured || rightArmPivot == null)
            {
                return;
            }

            rightArmDefaultLocalPos = rightArmPivot.localPosition;
            rightArmDefaultLocalRot = rightArmPivot.localRotation;
            armDefaultCaptured = true;
        }

        private static void SetActiveIfChanged(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }
    }
}
