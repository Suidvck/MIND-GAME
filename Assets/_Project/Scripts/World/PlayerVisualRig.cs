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
        private bool isActingCasualVisual;
        private float casualTimer;
        private float casualBlend;
        private bool casualPoseDirty;

        private ShelfItemType currentHeldProp = ShelfItemType.None;
        private StealthActionType activeGesture = StealthActionType.None;
        private float gestureTimer;
        private bool gestureDirty;

        private Vector3 rightArmDefaultLocalPos;
        private Quaternion rightArmDefaultLocalRot = Quaternion.identity;
        private bool armDefaultCaptured;
        private Quaternion headDefaultLocalRot = Quaternion.identity;
        private bool headDefaultCaptured;
        private bool isVisibleInZone = true;
        private GameZone currentZone = GameZone.TownDistrict;
        private GamePhase currentPhase = GamePhase.TownExploration;

        public bool IsCrouchingVisual => isCrouchingVisual;
        public bool IsActingCasualVisual => isActingCasualVisual;
        public bool IsVisibleInZone => isVisibleInZone;
        public ShelfItemType CurrentHeldProp => currentHeldProp;
        public bool IsPlayingStealthGesture => gestureTimer > 0f;
        public StealthActionType ActiveStealthGesture => activeGesture;

        private void Awake()
        {
            ResolvePlayerController();
            CaptureDefaultPoses();
            ApplyCrouchPose(0f);
            SetHeldPropVisual(ShelfItemType.None);
        }

        private void OnEnable()
        {
            GameEvents.OnHeldShelfItemChanged += HandleHeldShelfItemChanged;
            GameEvents.OnStealthActionResolved += HandleStealthActionResolved;
            GameEvents.OnZoneChanged += HandleZoneChanged;
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnPlayerActCasualChanged += HandlePlayerActCasualChanged;

            if (playerController == null)
            {
                ResolvePlayerController();
            }

            if (playerController != null)
            {
                isActingCasualVisual = playerController.IsActingCasual;
                isCrouchingVisual = playerController.IsCrouching;
            }

            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                currentZone = session.CurrentZone;
                currentPhase = session.CurrentPhase;
                RefreshVisibility();
            }
        }

        private void OnDisable()
        {
            GameEvents.OnHeldShelfItemChanged -= HandleHeldShelfItemChanged;
            GameEvents.OnStealthActionResolved -= HandleStealthActionResolved;
            GameEvents.OnZoneChanged -= HandleZoneChanged;
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnPlayerActCasualChanged -= HandlePlayerActCasualChanged;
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
                bool controllerCasual = playerController.IsActingCasual;
                if (controllerCasual != isActingCasualVisual)
                {
                    if (controllerCasual)
                    {
                        casualTimer = 0f;
                    }

                    isActingCasualVisual = controllerCasual;
                }
            }

            float targetBlend = (isCrouchingVisual && !isActingCasualVisual) ? 1f : 0f;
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
                    if (!isActingCasualVisual && casualBlend <= 0f && armDefaultCaptured)
                    {
                        rightArmPivot.localPosition = rightArmDefaultLocalPos;
                        rightArmPivot.localRotation = rightArmDefaultLocalRot;
                    }

                    activeGesture = StealthActionType.None;
                    gestureDirty = false;
                }
            }

            if (isActingCasualVisual)
            {
                casualTimer += dt;
                casualBlend = Mathf.MoveTowards(casualBlend, 1f, 8f * dt);

                if (headPivot != null)
                {
                    float glanceYaw = Mathf.Sin(casualTimer * 2.4f) * 28f * casualBlend;
                    float headTilt = Mathf.Sin(casualTimer * 1.2f) * 4f * casualBlend;
                    headPivot.localRotation = headDefaultLocalRot * Quaternion.Euler(-4f * casualBlend, glanceYaw, headTilt);
                }

                if (rightArmPivot != null && gestureTimer <= 0f)
                {
                    float armSway = Mathf.Sin(casualTimer * 1.8f) * 4f;
                    rightArmPivot.localPosition = rightArmDefaultLocalPos + new Vector3(-0.07f * casualBlend, 0.04f * casualBlend, 0.10f * casualBlend);
                    rightArmPivot.localRotation = rightArmDefaultLocalRot * Quaternion.Euler((-46f + armSway) * casualBlend, -16f * casualBlend, -22f * casualBlend);
                }

                casualPoseDirty = true;
            }
            else if (casualBlend > 0f || casualPoseDirty)
            {
                casualBlend = Mathf.MoveTowards(casualBlend, 0f, 10f * dt);
                if (casualBlend > 0.001f)
                {
                    if (headPivot != null)
                    {
                        float glanceYaw = Mathf.Sin(casualTimer * 2.4f) * 28f * casualBlend;
                        float headTilt = Mathf.Sin(casualTimer * 1.2f) * 4f * casualBlend;
                        headPivot.localRotation = headDefaultLocalRot * Quaternion.Euler(-4f * casualBlend, glanceYaw, headTilt);
                    }

                    if (rightArmPivot != null && gestureTimer <= 0f)
                    {
                        rightArmPivot.localPosition = rightArmDefaultLocalPos + new Vector3(-0.07f * casualBlend, 0.04f * casualBlend, 0.10f * casualBlend);
                        rightArmPivot.localRotation = rightArmDefaultLocalRot * Quaternion.Euler(-46f * casualBlend, -16f * casualBlend, -22f * casualBlend);
                    }
                }
                else
                {
                    casualBlend = 0f;
                    casualTimer = 0f;

                    if (headPivot != null && headDefaultCaptured)
                    {
                        headPivot.localRotation = headDefaultLocalRot;
                    }

                    if (rightArmPivot != null && gestureTimer <= 0f && armDefaultCaptured)
                    {
                        rightArmPivot.localPosition = rightArmDefaultLocalPos;
                        rightArmPivot.localRotation = rightArmDefaultLocalRot;
                    }

                    casualPoseDirty = false;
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
            headDefaultCaptured = false;
            CaptureDefaultPoses();
            isCrouchingVisual = false;
            crouchBlend = -1f;
            ApplyCrouchPose(0f);

            isActingCasualVisual = false;
            casualTimer = 0f;
            casualBlend = 0f;
            casualPoseDirty = false;

            gestureTimer = 0f;
            gestureDirty = false;
            activeGesture = StealthActionType.None;
            currentZone = GameZone.TownDistrict;
            currentPhase = GamePhase.TownExploration;
            isVisibleInZone = true;

            if (visualRenderers != null)
            {
                for (int i = 0; i < visualRenderers.Length; i++)
                {
                    Renderer rend = visualRenderers[i];
                    if (rend != null && !rend.enabled)
                    {
                        rend.enabled = true;
                    }
                }
            }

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
        /// Sets the nonchalant Act Casual posture state manually (also synced from ITownPlayerController / GameEvents).
        /// </summary>
        public void SetActingCasualVisual(bool actingCasual)
        {
            if (actingCasual && !isActingCasualVisual)
            {
                casualTimer = 0f;
            }

            isActingCasualVisual = actingCasual;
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
            CaptureDefaultPoses();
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

        private void HandlePlayerActCasualChanged(bool actingCasual)
        {
            if (actingCasual && !isActingCasualVisual)
            {
                casualTimer = 0f;
            }

            isActingCasualVisual = actingCasual;
        }

        private void HandleZoneChanged(GameZone zone)
        {
            currentZone = zone;
            RefreshVisibility();
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            currentPhase = phase;
            RefreshVisibility();
        }

        private void RefreshVisibility()
        {
            bool isCombatPhase = currentPhase == GamePhase.AlleyCombat || currentPhase == GamePhase.BackroomCombat;
            bool visible = !isCombatPhase &&
                           (currentZone == GameZone.TownDistrict ||
                            currentZone == GameZone.Checkpoint ||
                            currentPhase == GamePhase.PlantingFakeIntel);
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

        private void CaptureDefaultPoses()
        {
            if (!armDefaultCaptured && rightArmPivot != null)
            {
                rightArmDefaultLocalPos = rightArmPivot.localPosition;
                rightArmDefaultLocalRot = rightArmPivot.localRotation;
                armDefaultCaptured = true;
            }

            if (!headDefaultCaptured && headPivot != null)
            {
                headDefaultLocalRot = headPivot.localRotation;
                headDefaultCaptured = true;
            }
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
