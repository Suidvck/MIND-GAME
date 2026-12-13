using System;
using System.Collections.Generic;
using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Controls an autonomous Cold War Town resident: waypoint patrol, scan pauses,
    /// 3D vision cone with crouch/distraction scaling and fountain LOS blocking,
    /// behind-the-back stealth geometry, suspicion/trust state, and diegetic visual sync.
    /// Zero per-frame GC allocations.
    /// </summary>
    public sealed class TownNpcAgent : MonoBehaviour, ITownNpcController
    {
        private const string ScrutinyReliefWhisper = "ฮึ่ม... คงเป็นแค่ลมพัดล่ะมั้ง";
        private const string ScrutinyBreachedWhisper = "เฮ้ย! มาแอบย่องอยู่ข้างหลังฉันทำไม?!";
        private static readonly RaycastHit[] EscortCollisionHits = new RaycastHit[12];
        private static readonly RaycastHit[] GroundHits = new RaycastHit[8];
        private static readonly RaycastHit[] VisionHits = new RaycastHit[16];
        private static readonly HashSet<Collider> RegisteredNpcColliders = new HashSet<Collider>();

        /// <summary>
        /// Zero-GC lookup used by TownPlayerController so NPC capsules never pin or trap the player.
        /// </summary>
        public static bool IsRegisteredNpcCollider(Collider col)
        {
            return col != null && RegisteredNpcColliders.Contains(col);
        }
        private const float VisionEyeHeight = 1.50f;
        private const float TargetEyeHeight = 0.95f;
        // Curbs, plinths and low steps up to 0.35 m are traversed cleanly (matching TownPlayerController).
        private const float StepHeight = 0.35f;
        private const float CollisionSkin = 0.03f;
        private const float GroundProbeUp = 0.15f;
        private const float GroundSnapDownDistance = 0.85f;
        private const float GroundSnapSmoothSpeed = 16f;
        private const float MinWalkableGroundNormalY = 0.5f;

        [Header("References")]
        [SerializeField] private MonoBehaviour visualControllerSource;
        [SerializeField] private TownMissionSessionController sessionController;

        [Header("Patrol & Scan Tuning")]
        [SerializeField] private float waypointArrivalThreshold = 0.18f;
        [SerializeField] private float scanPauseDuration = 2.0f;
        [SerializeField] private float turnSpeedDegreesPerSec = 180f;
        [SerializeField] private float alertDuration = 3.5f;
        [SerializeField] private float fountainLosRadius = 1.65f;

        private ITownNpcVisualController visualController;
        private ITownPlayerController cachedPlayerController;
        private Renderer[] cachedRenderers;
        private CapsuleCollider cachedCapsule;
        private Collider[] cachedNpcColliders;
        private NpcQueueConfigSO activeConfig;
        private NpcQueueConfigSO runtimeFallbackConfig;

        private int currentWaypointIndex;
        private int currentScanIndex;
        private float scanBaseYaw;
        private float stateTimer;
        private float alertedTimer;
        private int observationLineIndex;

        private Vector3 conversationFocusPoint;
        private Vector3 alertFocusPoint;
        private Vector3 alleyWalkTarget;
        private Action alleyArrivalCallback;
        private bool isDynamicEscortWalk;
        private bool behindStealthReadyVisual;

        private float suspicionFloat;
        private float suspicionDecayCooldown;
        private float stareExposureTimer;
        private float visionRangeOverride;
        private float visionHalfAngleOverride;

        private float scrutinyTimer;
        private float scrutinyTotalDuration;
        private float scrutinyElapsed;
        private bool scrutinyBreached;
        private float scrutinySnapshotThrottleTimer;
        private bool lastScrutinyActingCasual;
        private bool lastScrutinyBreached;
        private int lastScrutinySuspicion;
        private bool hasPublishedScrutinySnapshot;
        private PostPluckScrutinySnapshot currentScrutinySnapshot;

        private bool hasSyncedVisual;
        private NpcBehaviorState lastVisualBehavior;
        private AttentionState lastVisualAttention;
        private int lastVisualSuspicion;
        private bool lastVisualBehindReady;
        private bool lastVisualEliminated;
        private float lastVisionRange = -1f;
        private float lastVisionHalfAngle = -1f;

        // Zero-GC A* navigation path buffer & stuck recovery state
        private const int MaxNavPathNodes = 32;
        private const float NavNodeArrivalRadius = 0.42f;
        private const float NavEscortRepathInterval = 0.35f;
        private const float NavEscortGoalMoveThresholdSq = 1.0f;
        private const float StuckCheckDuration = 0.45f;
        private const float StuckMinMoveDistSq = 0.12f * 0.12f;
        private const float StuckSteerDuration = 0.32f;
        private readonly Vector3[] navPathBuffer = new Vector3[MaxNavPathNodes];
        private int navPathCount;
        private int navPathIndex;
        private float navRepathTimer;
        private Vector3 navLastGoal;
        private bool hasNavLastGoal;
        private float stuckTimer;
        private Vector3 stuckProgressAnchor;
        private bool hasStuckAnchor;
        private float stuckRecoveryTimer;
        private int stuckTurnSign = 1;

        public NpcProfileData Profile { get; private set; }
        public Transform ActorTransform => transform;
        public Vector3 WorldPosition => transform.position;
        public Vector3 Forward => transform.forward;
        public int Suspicion { get; private set; }
        public int Trust { get; private set; }
        public AttentionState Attention { get; private set; } = AttentionState.LookingAtPlayer;
        public NpcBehaviorState BehaviorState { get; private set; } = NpcBehaviorState.Idle;
        public float DistractedTimeRemaining { get; private set; }
        public float SuspicionDecayCooldown => suspicionDecayCooldown;
        public float StareExposureTimer => stareExposureTimer;
        public float EffectiveVisionRange => ResolveEffectiveVisionRange(ResolveConfig());
        public float EffectiveVisionHalfAngle => ResolveEffectiveVisionHalfAngle(ResolveConfig());
        public bool HairPlucked { get; private set; }
        public bool PocketEvidenceStolen { get; private set; }
        public bool WeaponIntelStolen { get; private set; }
        public bool HasTier3CombatBuff { get; private set; }
        public bool IsEliminated { get; private set; }
        public PostPluckScrutinySnapshot CurrentScrutinySnapshot => currentScrutinySnapshot;
        public bool IsInPostPluckScrutiny => BehaviorState == NpcBehaviorState.PostPluckScrutiny;

        private void Awake()
        {
            cachedCapsule = GetComponent<CapsuleCollider>();
            cachedNpcColliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cachedNpcColliders.Length; i++)
            {
                if (cachedNpcColliders[i] != null)
                {
                    RegisteredNpcColliders.Add(cachedNpcColliders[i]);
                    TownNavigationGrid.RegisterDynamicCollider(cachedNpcColliders[i]);
                }
            }
            CacheRenderers();
            ResolveVisualController();
        }

        private void OnDestroy()
        {
            if (cachedNpcColliders != null)
            {
                for (int i = 0; i < cachedNpcColliders.Length; i++)
                {
                    if (!ReferenceEquals(cachedNpcColliders[i], null))
                    {
                        RegisteredNpcColliders.Remove(cachedNpcColliders[i]);
                        TownNavigationGrid.UnregisterDynamicCollider(cachedNpcColliders[i]);
                    }
                }
            }

            if (runtimeFallbackConfig != null)
            {
                DestroyImmediate(runtimeFallbackConfig);
                runtimeFallbackConfig = null;
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>
        /// Wires owning session controller and diegetic NPC visual controller from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            TownMissionSessionController session,
            MonoBehaviour npcVisualComponent = null)
        {
            sessionController = session;
            visualControllerSource = npcVisualComponent;
            visualController = npcVisualComponent as ITownNpcVisualController;
            CacheRenderers();
        }

        public void SetVisualController(ITownNpcVisualController visual)
        {
            visualController = visual;
            visualControllerSource = visual as MonoBehaviour;
        }

        public void SetSessionController(TownMissionSessionController session)
        {
            sessionController = session;
        }

        /// <summary>
        /// Sets optional per-chapter vision overrides (pass <= 0 to clear back to config defaults).
        /// </summary>
        public void SetVisionOverride(float rangeOverride, float halfAngleOverride)
        {
            visionRangeOverride = rangeOverride > 0f ? rangeOverride : 0f;
            visionHalfAngleOverride = halfAngleOverride > 0f ? halfAngleOverride : 0f;
            SyncVisualState(force: false);
        }

        /// <summary>
        /// Resets runtime stats, intel flags, patrol state, and spawn pose from a Town resident profile.
        /// </summary>
        public void Initialize(NpcProfileData sourceProfile, NpcQueueConfigSO config)
        {
            activeConfig = config;
            Profile = sourceProfile != null
                ? sourceProfile.Clone()
                : DefaultSampleNpcFactory.CreateCivilianIvan();

            Suspicion = Mathf.Clamp(Profile.initialSuspicion, 0, 100);
            suspicionFloat = Suspicion;
            suspicionDecayCooldown = 0f;
            stareExposureTimer = 0f;
            visionRangeOverride = 0f;
            visionHalfAngleOverride = 0f;
            Trust = Mathf.Clamp(Profile.initialTrust, 0, 100);
            Attention = AttentionState.LookingAtPlayer;
            DistractedTimeRemaining = 0f;

            HairPlucked = false;
            PocketEvidenceStolen = false;
            WeaponIntelStolen = false;
            HasTier3CombatBuff = false;
            IsEliminated = false;

            observationLineIndex = 0;
            currentScanIndex = 0;
            stateTimer = 0f;
            alertedTimer = 0f;
            alleyArrivalCallback = null;
            isDynamicEscortWalk = false;
            behindStealthReadyVisual = false;
            scrutinyTimer = 0f;
            scrutinyTotalDuration = 0f;
            scrutinyElapsed = 0f;
            scrutinyBreached = false;
            scrutinySnapshotThrottleTimer = 0f;
            lastScrutinyActingCasual = false;
            lastScrutinyBreached = false;
            lastScrutinySuspicion = 0;
            hasPublishedScrutinySnapshot = false;
            currentScrutinySnapshot = default;
            hasSyncedVisual = false;
            lastVisionRange = -1f;
            lastVisionHalfAngle = -1f;
            ClearNavPath();

            Vector3 spawnPos = new Vector3(Profile.spawnPosition.x, Profile.spawnPosition.y, Profile.spawnPosition.z);
            spawnPos.y = ResolveGroundY(spawnPos.x, spawnPos.z, spawnPos.y);
            transform.SetPositionAndRotation(spawnPos, Quaternion.Euler(0f, Profile.spawnYaw, 0f));
            SetRenderersVisible(true);

            Vector3[] waypoints = Profile.patrolWaypoints;
            if (waypoints != null && waypoints.Length > 1)
            {
                BehaviorState = NpcBehaviorState.Patrolling;
                Vector3 wp0 = new Vector3(waypoints[0].x, 0f, waypoints[0].z);
                float distSq = (spawnPos - wp0).sqrMagnitude;
                currentWaypointIndex = distSq <= waypointArrivalThreshold * waypointArrivalThreshold ? 1 : 0;
            }
            else
            {
                BehaviorState = NpcBehaviorState.Scanning;
                currentWaypointIndex = 0;
                scanBaseYaw = Profile.spawnYaw;
                stateTimer = scanPauseDuration;
            }

            ITownNpcVisualController visual = ResolveVisualController();
            if (visual != null)
            {
                visual.ApplyProfileAppearance(Profile);
            }

            SyncVisualState(force: true);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        /// <summary>
        /// Steps patrol, scanning, distraction countdown, alert facing, and alley walk with zero GC.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || Profile == null || IsEliminated)
            {
                return;
            }

            if (sessionController != null &&
                (sessionController.CurrentPhase == GamePhase.GameOverWin ||
                 sessionController.CurrentPhase == GamePhase.GameOverLose))
            {
                return;
            }

            if (sessionController != null && sessionController.CurrentPhase == GamePhase.TheftQuickTimeEvent)
            {
                return;
            }

            if (BehaviorState == NpcBehaviorState.InCombat)
            {
                SyncVisualState(force: false);
                return;
            }

            NpcQueueConfigSO cfg = ResolveConfig();

            switch (BehaviorState)
            {
                case NpcBehaviorState.Distracted:
                    DistractedTimeRemaining = Mathf.Max(0f, DistractedTimeRemaining - deltaTime);
                    if (DistractedTimeRemaining <= 0f)
                    {
                        Attention = AttentionState.LookingAtPlayer;
                        ResumePatrolOrScan();
                        GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
                    }
                    break;

                case NpcBehaviorState.Conversing:
                    RotateTowardPointXZ(conversationFocusPoint, turnSpeedDegreesPerSec * 1.4f, deltaTime);
                    break;

                case NpcBehaviorState.Alerted:
                    RotateTowardPointXZ(alertFocusPoint, turnSpeedDegreesPerSec * 2.2f, deltaTime);
                    alertedTimer -= deltaTime;
                    if (alertedTimer <= 0f)
                    {
                        Attention = AttentionState.LookingAtPlayer;
                        ResumePatrolOrScan();
                        GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
                    }
                    break;

                case NpcBehaviorState.WalkingToAlley:
                {
                    if (isDynamicEscortWalk)
                    {
                        TickEscortWalk(cfg, deltaTime);
                    }
                    else
                    {
                        Vector3 pos = transform.position;
                        Vector3 target = new Vector3(alleyWalkTarget.x, pos.y, alleyWalkTarget.z);
                        Vector3 steerTarget = ResolveNavTarget(pos, target, deltaTime, forceRepathInterval: 0.6f);
                        Vector3 next = MoveWithStuckRecovery(pos, steerTarget, target, cfg.npcWalkToAlleySpeed * deltaTime, deltaTime, allowThroughGate: true);
                        Vector3 delta = next - pos;
                        delta.y = 0f;
                        if (delta.sqrMagnitude > 0.00001f)
                        {
                            Quaternion targetRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
                            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeedDegreesPerSec * 2.0f * deltaTime);
                        }

                        transform.position = next;
                        float dx = next.x - target.x;
                        float dz = next.z - target.z;
                        if (dx * dx + dz * dz <= waypointArrivalThreshold * waypointArrivalThreshold)
                        {
                            transform.position = new Vector3(target.x, next.y, target.z);
                            ClearNavPath();
                            Action callback = alleyArrivalCallback;
                            alleyArrivalCallback = null;
                            callback?.Invoke();
                        }
                    }
                    break;
                }

                case NpcBehaviorState.PostPluckScrutiny:
                    TickPostPluckScrutiny(cfg, deltaTime);
                    break;

                case NpcBehaviorState.Patrolling:
                    TickPatrol(cfg.npcPatrolSpeed, deltaTime);
                    break;

                case NpcBehaviorState.Scanning:
                    TickScanning(deltaTime);
                    break;
            }

            TickStareSuspicion(cfg, deltaTime);
            TickSuspicionDecay(cfg, deltaTime);
            SyncVisualState(force: false);
        }

        public bool IsPointInVisionCone(Vector3 worldPoint, float crouchMultiplier)
        {
            if (IsEliminated || BehaviorState == NpcBehaviorState.InCombat)
            {
                return false;
            }

            NpcQueueConfigSO cfg = ResolveConfig();
            float baseRange = ResolveEffectiveVisionRange(cfg);
            float halfAngleDeg = ResolveEffectiveVisionHalfAngle(cfg);

            float mult = crouchMultiplier > 0f ? crouchMultiplier : 1f;
            float effectiveRange = baseRange * mult;

            Vector3 npcEyePosition = transform.position + Vector3.up * VisionEyeHeight;
            Vector3 targetEyePosition = worldPoint + Vector3.up * TargetEyeHeight;
            float dx = targetEyePosition.x - npcEyePosition.x;
            float dz = targetEyePosition.z - npcEyePosition.z;
            float distSq = dx * dx + dz * dz;
            if (distSq > effectiveRange * effectiveRange)
            {
                return false;
            }

            if (distSq <= 0.0001f)
            {
                return true;
            }

            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            float fwdMagSq = fwd.sqrMagnitude;
            if (fwdMagSq < 0.0001f)
            {
                fwd = Vector3.forward;
            }
            else
            {
                fwd /= Mathf.Sqrt(fwdMagSq);
            }

            float invDist = 1f / Mathf.Sqrt(distSq);
            float dot = fwd.x * (dx * invDist) + fwd.z * (dz * invDist);
            float cosThreshold = Mathf.Cos(Mathf.Clamp(halfAngleDeg, 1f, 179f) * Mathf.Deg2Rad);
            if (dot < cosThreshold)
            {
                return false;
            }

            if (IsLineOfSightBlockedByFountain(npcEyePosition.x, npcEyePosition.z, targetEyePosition.x, targetEyePosition.z) ||
                IsEyeLineBlockedByWorld(npcEyePosition, targetEyePosition))
            {
                return false;
            }

            return true;
        }

        private bool IsEyeLineBlockedByWorld(Vector3 eyePosition, Vector3 targetEyePosition)
        {
            Vector3 ray = targetEyePosition - eyePosition;
            float distance = ray.magnitude;
            if (distance <= 0.05f)
            {
                return false;
            }

            Vector3 direction = ray / distance;
            int count = Physics.RaycastNonAlloc(eyePosition, direction, VisionHits, distance - 0.03f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            ITownPlayerController player = ResolvePlayerController();
            Transform playerRoot = player != null ? player.PlayerTransform : null;
            for (int i = 0; i < count; i++)
            {
                Collider collider = VisionHits[i].collider;
                if (collider == null || collider.transform == transform || collider.transform.IsChildOf(transform) ||
                    (playerRoot != null && (collider.transform == playerRoot || collider.transform.IsChildOf(playerRoot))) ||
                    RegisteredNpcColliders.Contains(collider))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        public bool IsPointInBehindStealthArc(Vector3 worldPoint, float maxDistance)
        {
            if (IsEliminated || BehaviorState == NpcBehaviorState.InCombat)
            {
                return false;
            }

            NpcQueueConfigSO cfg = ResolveConfig();
            float reach = maxDistance > 0f ? maxDistance : cfg.stealthReachRange;

            Vector3 npcPos = transform.position;
            float dx = worldPoint.x - npcPos.x;
            float dz = worldPoint.z - npcPos.z;
            float distSq = dx * dx + dz * dz;
            if (distSq > reach * reach || distSq <= 0.0001f)
            {
                return false;
            }

            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            float fwdMagSq = fwd.sqrMagnitude;
            if (fwdMagSq < 0.0001f)
            {
                fwd = Vector3.forward;
            }
            else
            {
                fwd /= Mathf.Sqrt(fwdMagSq);
            }

            float invDist = 1f / Mathf.Sqrt(distSq);
            float dot = fwd.x * (dx * invDist) + fwd.z * (dz * invDist);
            return dot <= cfg.behindArcMaxDot;
        }

        public TownNpcSummarySnapshot BuildTownSnapshot()
        {
            return new TownNpcSummarySnapshot
            {
                npcId = Profile != null ? Profile.npcId : string.Empty,
                displayName = Profile != null ? Profile.displayName : string.Empty,
                townLocationLabel = Profile != null ? Profile.townLocationLabel : string.Empty,
                role = Profile != null ? Profile.role : NpcRole.Civilian,
                suspicion = Suspicion,
                trust = Trust,
                attention = Attention,
                behaviorState = BehaviorState,
                distractedTimeRemaining = DistractedTimeRemaining,
                hairPlucked = HairPlucked,
                pocketEvidenceStolen = PocketEvidenceStolen,
                weaponIntelStolen = WeaponIntelStolen,
                hasTier3CombatBuff = HasTier3CombatBuff,
                isEliminated = IsEliminated,
                worldPosition = transform.position,
                forward = transform.forward
            };
        }

        public void SetBehindStealthReadyVisual(bool ready)
        {
            if (behindStealthReadyVisual == ready)
            {
                return;
            }

            behindStealthReadyVisual = ready;
            SyncVisualState(force: false);
        }

        public void ModifyStats(
            int suspicionDelta,
            int trustDelta,
            bool triggerVisualReaction = false,
            bool positiveReaction = false)
        {
            int nextSuspicion = Mathf.Clamp(Suspicion + suspicionDelta, 0, 100);
            Suspicion = nextSuspicion;
            suspicionFloat = nextSuspicion;
            if (suspicionDelta > 0)
            {
                suspicionDecayCooldown = Mathf.Max(0f, ResolveConfig().suspicionDecayDelaySeconds);
            }

            Trust = Mathf.Clamp(Trust + trustDelta, 0, 100);

            if (triggerVisualReaction)
            {
                ResolveVisualController()?.PlayReactionFlash(positiveReaction);
            }

            SyncVisualState(force: false);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());

            if (Suspicion >= 100)
            {
                sessionController?.HandleNpcSuspicionMaxed(this);
            }
        }

        public void ApplyDistraction(float duration)
        {
            ClearPostPluckScrutinyIfActive();
            stareExposureTimer = 0f;
            Attention = AttentionState.Distracted;
            DistractedTimeRemaining = Mathf.Max(0.1f, duration);
            BehaviorState = NpcBehaviorState.Distracted;
            SyncVisualState(force: false);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void AddContinuousSuspicion(float deltaAmount, bool triggerSuspicionMaxed = true)
        {
            if (deltaAmount <= 0f || IsEliminated)
            {
                return;
            }

            NpcQueueConfigSO cfg = ResolveConfig();
            suspicionFloat = Mathf.Clamp(suspicionFloat + deltaAmount, 0f, 100f);
            suspicionDecayCooldown = Mathf.Max(0f, cfg.suspicionDecayDelaySeconds);

            int nextInt = Mathf.Clamp(Mathf.FloorToInt(suspicionFloat + 0.0001f), Suspicion, 100);
            if (nextInt != Suspicion)
            {
                Suspicion = nextInt;
                SyncVisualState(force: false);
                GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
            }

            if (triggerSuspicionMaxed && Suspicion >= 100)
            {
                sessionController?.HandleNpcSuspicionMaxed(this);
            }
        }

        public void TriggerPostPluckTurnAround(Vector3 playerWorldPos, float duration)
        {
            if (IsEliminated || BehaviorState == NpcBehaviorState.InCombat || BehaviorState == NpcBehaviorState.WalkingToAlley)
            {
                return;
            }

            NpcQueueConfigSO cfg = ResolveConfig();
            float safeDuration = duration > 0.1f
                ? duration
                : (cfg.postPluckScrutinyDuration > 0.1f ? cfg.postPluckScrutinyDuration : 3.2f);

            BehaviorState = NpcBehaviorState.PostPluckScrutiny;
            Attention = AttentionState.LookingAtPlayer;
            DistractedTimeRemaining = 0f;
            behindStealthReadyVisual = false;
            stareExposureTimer = 0f;
            suspicionDecayCooldown = Mathf.Max(suspicionDecayCooldown, cfg.suspicionDecayDelaySeconds);

            Vector3 dir = playerWorldPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            scrutinyTotalDuration = safeDuration;
            scrutinyTimer = safeDuration;
            scrutinyElapsed = 0f;
            scrutinyBreached = false;
            scrutinySnapshotThrottleTimer = 0f;
            hasPublishedScrutinySnapshot = false;

            SyncVisualState(force: false);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
            PublishScrutinySnapshot(cfg, ResolvePlayerController(), force: true);
        }

        public void ClearPostPluckScrutinyIfActive()
        {
            if (!hasPublishedScrutinySnapshot &&
                !currentScrutinySnapshot.isActive &&
                BehaviorState != NpcBehaviorState.PostPluckScrutiny)
            {
                return;
            }

            scrutinyTimer = 0f;
            scrutinyElapsed = 0f;
            scrutinyBreached = false;
            scrutinySnapshotThrottleTimer = 0f;
            hasPublishedScrutinySnapshot = false;
            currentScrutinySnapshot = default;
            GameEvents.RaisePostPluckScrutinyUpdated(currentScrutinySnapshot);
        }

        public void TriggerAlertToward(Vector3 worldPoint)
        {
            ClearPostPluckScrutinyIfActive();
            isDynamicEscortWalk = false;
            stareExposureTimer = 0f;
            alertFocusPoint = worldPoint;
            Attention = AttentionState.LookingAtPlayer;
            DistractedTimeRemaining = 0f;
            BehaviorState = NpcBehaviorState.Alerted;
            alertedTimer = alertDuration;
            behindStealthReadyVisual = false;

            Vector3 dir = worldPoint - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            SyncVisualState(force: false);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void EnterConversation(Vector3 playerWorldPos)
        {
            if (IsEliminated || BehaviorState == NpcBehaviorState.InCombat)
            {
                return;
            }

            ClearPostPluckScrutinyIfActive();
            stareExposureTimer = 0f;
            conversationFocusPoint = playerWorldPos;
            BehaviorState = NpcBehaviorState.Conversing;
            behindStealthReadyVisual = false;

            Vector3 dir = playerWorldPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            SyncVisualState(force: false);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void ExitConversation()
        {
            if (BehaviorState != NpcBehaviorState.Conversing)
            {
                return;
            }

            if (DistractedTimeRemaining > 0f)
            {
                Attention = AttentionState.Distracted;
                BehaviorState = NpcBehaviorState.Distracted;
            }
            else
            {
                Attention = AttentionState.LookingAtPlayer;
                ResumePatrolOrScan();
            }

            SyncVisualState(force: false);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public string GetNextObservationLine()
        {
            if (Profile == null)
            {
                return string.Empty;
            }

            string[] lines = Profile.observationDialogueLines;
            if (lines == null || lines.Length == 0)
            {
                return Profile.greetingLine ?? string.Empty;
            }

            int idx = observationLineIndex % lines.Length;
            observationLineIndex++;
            return lines[idx] ?? Profile.greetingLine ?? string.Empty;
        }

        public bool CanPickpocketTier2(NpcQueueConfigSO config)
        {
            NpcQueueConfigSO cfg = config != null ? config : ResolveConfig();
            return Trust >= cfg.tier2TrustThreshold || Attention == AttentionState.Distracted;
        }

        public bool CanPickpocketTier3(NpcQueueConfigSO config)
        {
            NpcQueueConfigSO cfg = config != null ? config : ResolveConfig();
            return Trust >= cfg.tier3TrustThreshold ||
                   (Attention == AttentionState.Distracted && Trust >= cfg.tier3DistractedTrustThreshold);
        }

        public void MarkHairPlucked()
        {
            HairPlucked = true;
            ResolveVisualController()?.PlayReactionFlash(true);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void MarkPocketEvidenceStolen()
        {
            PocketEvidenceStolen = true;
            ResolveVisualController()?.PlayReactionFlash(true);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void MarkWeaponIntelStolen()
        {
            WeaponIntelStolen = true;
            HasTier3CombatBuff = true;
            ResolveVisualController()?.PlayReactionFlash(true);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void BeginEscortWalk()
        {
            ClearPostPluckScrutinyIfActive();
            isDynamicEscortWalk = true;
            alleyArrivalCallback = null;
            Attention = AttentionState.LookingAtPlayer;
            DistractedTimeRemaining = 0f;
            stareExposureTimer = 0f;
            BehaviorState = NpcBehaviorState.WalkingToAlley;
            behindStealthReadyVisual = false;
            SyncVisualState(force: false);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void BeginWalkToAlley(Vector3 destination, Action onArrived = null)
        {
            ClearPostPluckScrutinyIfActive();
            isDynamicEscortWalk = false;
            stareExposureTimer = 0f;
            alleyWalkTarget = new Vector3(destination.x, 0f, destination.z);
            alleyArrivalCallback = onArrived;
            BehaviorState = NpcBehaviorState.WalkingToAlley;
            behindStealthReadyVisual = false;
            SyncVisualState(force: false);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void EnterAlleyCombat(Vector3 alleyEnemySpawnPos)
        {
            ClearPostPluckScrutinyIfActive();
            isDynamicEscortWalk = false;
            stareExposureTimer = 0f;
            BehaviorState = NpcBehaviorState.InCombat;
            alleyArrivalCallback = null;
            behindStealthReadyVisual = false;
            transform.position = new Vector3(alleyEnemySpawnPos.x, 0f, alleyEnemySpawnPos.z);
            SetRenderersVisible(false);
            SyncVisualState(force: true);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void MarkEliminated()
        {
            ClearPostPluckScrutinyIfActive();
            isDynamicEscortWalk = false;
            stareExposureTimer = 0f;
            IsEliminated = true;
            BehaviorState = NpcBehaviorState.Idle;
            behindStealthReadyVisual = false;
            SetRenderersVisible(false);
            SyncVisualState(force: true);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void SetPoseForTest(Vector3 position, float yawDegrees)
        {
            transform.SetPositionAndRotation(new Vector3(position.x, 0f, position.z), Quaternion.Euler(0f, yawDegrees, 0f));
        }

        private void TickPatrol(float patrolSpeed, float deltaTime)
        {
            Vector3[] waypoints = Profile.patrolWaypoints;
            if (waypoints == null || waypoints.Length == 0)
            {
                BehaviorState = NpcBehaviorState.Scanning;
                scanBaseYaw = transform.eulerAngles.y;
                stateTimer = scanPauseDuration;
                return;
            }

            if (currentWaypointIndex < 0 || currentWaypointIndex >= waypoints.Length)
            {
                currentWaypointIndex = 0;
            }

            Vector3 wp = waypoints[currentWaypointIndex];
            Vector3 pos = transform.position;
            Vector3 target = new Vector3(wp.x, pos.y, wp.z);

            Vector3 steerTarget = ResolveNavTarget(pos, target, deltaTime, forceRepathInterval: 1.5f);
            Vector3 next = MoveWithStuckRecovery(pos, steerTarget, target, patrolSpeed * deltaTime, deltaTime, allowThroughGate: false);
            Vector3 delta = next - pos;
            delta.y = 0f;
            if (delta.sqrMagnitude > 0.00001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeedDegreesPerSec * 1.8f * deltaTime);
            }

            transform.position = next;

            float dx = next.x - target.x;
            float dz = next.z - target.z;
            if (dx * dx + dz * dz <= waypointArrivalThreshold * waypointArrivalThreshold)
            {
                transform.position = new Vector3(target.x, next.y, target.z);
                ClearNavPath();
                BehaviorState = NpcBehaviorState.Scanning;
                scanBaseYaw = transform.eulerAngles.y;
                currentScanIndex = 0;
                stateTimer = scanPauseDuration;
            }
        }

        private void TickScanning(float deltaTime)
        {
            float[] offsets = Profile.scanYawOffsets;
            float offset = (offsets != null && offsets.Length > 0)
                ? offsets[currentScanIndex % offsets.Length]
                : 0f;

            Quaternion targetRot = Quaternion.Euler(0f, scanBaseYaw + offset, 0f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeedDegreesPerSec * deltaTime);

            stateTimer -= deltaTime;
            if (stateTimer > 0f)
            {
                return;
            }

            if (offsets != null && currentScanIndex + 1 < offsets.Length)
            {
                currentScanIndex++;
                stateTimer = scanPauseDuration;
                return;
            }

            Vector3[] waypoints = Profile.patrolWaypoints;
            if (waypoints != null && waypoints.Length > 1)
            {
                currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
                BehaviorState = NpcBehaviorState.Patrolling;
            }
            else
            {
                currentScanIndex = 0;
                stateTimer = scanPauseDuration;
            }
        }

        private void ResumePatrolOrScan()
        {
            Vector3[] waypoints = Profile != null ? Profile.patrolWaypoints : null;
            if (waypoints != null && waypoints.Length > 1)
            {
                BehaviorState = NpcBehaviorState.Patrolling;
            }
            else
            {
                BehaviorState = NpcBehaviorState.Scanning;
                scanBaseYaw = transform.eulerAngles.y;
                currentScanIndex = 0;
                stateTimer = scanPauseDuration;
            }
        }

        private void RotateTowardPointXZ(Vector3 targetPoint, float degPerSec, float deltaTime)
        {
            Vector3 dir = targetPoint - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, degPerSec * deltaTime);
        }

        private bool IsLineOfSightBlockedByFountain(float ax, float az, float bx, float bz)
        {
            float abx = bx - ax;
            float abz = bz - az;
            float lenSq = abx * abx + abz * abz;
            if (lenSq <= 0.0001f)
            {
                return false;
            }

            float t = -(ax * abx + az * abz) / lenSq;
            if (t <= 0f || t >= 1f)
            {
                return false;
            }

            float closestX = ax + abx * t;
            float closestZ = az + abz * t;
            float distToCenterSq = closestX * closestX + closestZ * closestZ;
            return distToCenterSq < fountainLosRadius * fountainLosRadius;
        }

        private void SyncVisualState(bool force)
        {
            ITownNpcVisualController visual = ResolveVisualController();
            if (visual == null)
            {
                return;
            }

            if (force ||
                !hasSyncedVisual ||
                BehaviorState != lastVisualBehavior ||
                Attention != lastVisualAttention ||
                Suspicion != lastVisualSuspicion ||
                behindStealthReadyVisual != lastVisualBehindReady ||
                IsEliminated != lastVisualEliminated)
            {
                lastVisualBehavior = BehaviorState;
                lastVisualAttention = Attention;
                lastVisualSuspicion = Suspicion;
                lastVisualBehindReady = behindStealthReadyVisual;
                lastVisualEliminated = IsEliminated;
                hasSyncedVisual = true;

                visual.UpdateDiegeticState(
                    BehaviorState,
                    Attention,
                    Suspicion,
                    behindStealthReadyVisual,
                    IsEliminated);
            }

            NpcQueueConfigSO cfg = ResolveConfig();
            float desiredRange;
            float desiredAngle;
            if (IsEliminated || BehaviorState == NpcBehaviorState.InCombat)
            {
                desiredRange = 0f;
                desiredAngle = 0f;
            }
            else
            {
                desiredRange = ResolveEffectiveVisionRange(cfg);
                desiredAngle = ResolveEffectiveVisionHalfAngle(cfg);
            }

            if (force ||
                !Mathf.Approximately(desiredRange, lastVisionRange) ||
                !Mathf.Approximately(desiredAngle, lastVisionHalfAngle))
            {
                lastVisionRange = desiredRange;
                lastVisionHalfAngle = desiredAngle;
                visual.UpdateVisionConeGeometry(desiredRange, desiredAngle);
            }
        }

        private float ResolveEffectiveVisionRange(NpcQueueConfigSO cfg)
        {
            if (Attention == AttentionState.Distracted)
            {
                return cfg.distractedVisionRange;
            }

            return visionRangeOverride > 0f ? visionRangeOverride : cfg.npcVisionRange;
        }

        private float ResolveEffectiveVisionHalfAngle(NpcQueueConfigSO cfg)
        {
            if (Attention == AttentionState.Distracted)
            {
                return cfg.distractedVisionHalfAngleDeg;
            }

            return visionHalfAngleOverride > 0f ? visionHalfAngleOverride : cfg.npcVisionHalfAngleDeg;
        }

        private void TickEscortWalk(NpcQueueConfigSO cfg, float deltaTime)
        {
            ITownPlayerController player = ResolvePlayerController();
            if (player == null)
            {
                return;
            }

            Vector3 playerPos = player.WorldPosition;
            Vector3 pos = transform.position;
            float speed = cfg.npcWalkToAlleySpeed > 0f ? cfg.npcWalkToAlleySpeed : 3.8f;

            // Legacy town east-gate forced alignment only applies when London V3 is NOT active.
            if (!WorldLayoutState.LondonV3Active && playerPos.x >= 13.2f)
            {
                Vector3 gateTarget;
                if (pos.x < 12.6f && Mathf.Abs(pos.z) > 0.75f)
                {
                    gateTarget = new Vector3(12.6f, pos.y, 0f);
                }
                else if (pos.x < 12.95f)
                {
                    gateTarget = new Vector3(13.0f, pos.y, 0f);
                }
                else
                {
                    gateTarget = new Vector3(15.2f, pos.y, 0f);
                }

                Vector3 next = MoveEscortWithObstacles(pos, gateTarget, speed * deltaTime, deltaTime, allowThroughGate: true);
                Vector3 delta = next - pos;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.00001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeedDegreesPerSec * 2.2f * deltaTime);
                }

                transform.position = next;
                return;
            }

            float dx = playerPos.x - pos.x;
            float dz = playerPos.z - pos.z;
            float distSq = dx * dx + dz * dz;
            float stopDist = Mathf.Max(1.65f, cfg.escortFollowStopDistance > 0f ? cfg.escortFollowStopDistance : 1.75f);

            if (distSq > stopDist * stopDist)
            {
                float dist = Mathf.Sqrt(distSq);
                float maxStep = Mathf.Min(speed * deltaTime, dist - stopDist);
                if (maxStep > 0.0001f)
                {
                    Vector3 goal = new Vector3(playerPos.x, pos.y, playerPos.z);
                    Vector3 steerTarget = ResolveNavTarget(pos, goal, deltaTime, forceRepathInterval: NavEscortRepathInterval);
                    Vector3 next = MoveWithStuckRecovery(pos, steerTarget, goal, maxStep, deltaTime, allowThroughGate: WorldLayoutState.LondonV3Active);
                    Vector3 delta = next - pos;
                    delta.y = 0f;
                    if (delta.sqrMagnitude > 0.00001f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeedDegreesPerSec * 2.4f * deltaTime);
                    }

                    transform.position = next;
                }
            }
            else
            {
                stuckTimer = 0f;
                hasStuckAnchor = false;
                stuckRecoveryTimer = 0f;
                RotateTowardPointXZ(playerPos, turnSpeedDegreesPerSec * 1.8f, deltaTime);
            }
        }

        private void ClearNavPath()
        {
            navPathCount = 0;
            navPathIndex = 0;
            navRepathTimer = 0f;
            hasNavLastGoal = false;
            stuckTimer = 0f;
            hasStuckAnchor = false;
            stuckRecoveryTimer = 0f;
        }

        private Vector3 ResolveNavTarget(Vector3 currentPos, Vector3 goalPos, float deltaTime, float forceRepathInterval)
        {
            if (navRepathTimer > 0f)
            {
                navRepathTimer = Mathf.Max(0f, navRepathTimer - deltaTime);
            }

            float goalDeltaSq = hasNavLastGoal
                ? ((goalPos.x - navLastGoal.x) * (goalPos.x - navLastGoal.x) +
                   (goalPos.z - navLastGoal.z) * (goalPos.z - navLastGoal.z))
                : float.MaxValue;

            bool needRepath = !hasNavLastGoal ||
                              goalDeltaSq >= NavEscortGoalMoveThresholdSq ||
                              (navPathIndex >= navPathCount && !TownNavigationGrid.IsSegmentClear(currentPos, goalPos)) ||
                              (navRepathTimer <= 0f && forceRepathInterval > 0f && navPathCount > 0);

            if (needRepath && navRepathTimer <= 0f)
            {
                navLastGoal = goalPos;
                hasNavLastGoal = true;
                navRepathTimer = forceRepathInterval;

                if (TownNavigationGrid.TryFindPath(currentPos, goalPos, navPathBuffer, out int count, MaxNavPathNodes))
                {
                    navPathCount = count;
                    navPathIndex = 0;
                }
                else
                {
                    navPathCount = 0;
                    navPathIndex = 0;
                }
            }

            // Advance past reached intermediate path nodes
            while (navPathIndex < navPathCount)
            {
                Vector3 node = navPathBuffer[navPathIndex];
                float dx = node.x - currentPos.x;
                float dz = node.z - currentPos.z;
                if (dx * dx + dz * dz <= NavNodeArrivalRadius * NavNodeArrivalRadius)
                {
                    navPathIndex++;
                }
                else
                {
                    return new Vector3(node.x, currentPos.y, node.z);
                }
            }

            return goalPos;
        }

        private Vector3 MoveWithStuckRecovery(
            Vector3 currentPos,
            Vector3 steerTarget,
            Vector3 finalGoal,
            float maxStep,
            float deltaTime,
            bool allowThroughGate)
        {
            if (stuckRecoveryTimer > 0f)
            {
                stuckRecoveryTimer = Mathf.Max(0f, stuckRecoveryTimer - deltaTime);
                Vector3 toTarget = steerTarget - currentPos;
                toTarget.y = 0f;
                Vector3 fwd = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : transform.forward;
                Vector3 side = new Vector3(-fwd.z * stuckTurnSign, 0f, fwd.x * stuckTurnSign);
                Vector3 nudgeTarget = currentPos + (side * 0.85f + fwd * 0.35f) * Mathf.Max(0.4f, maxStep * 2.5f);
                return MoveEscortWithObstacles(currentPos, nudgeTarget, maxStep, deltaTime, allowThroughGate);
            }

            Vector3 next = MoveEscortWithObstacles(currentPos, steerTarget, maxStep, deltaTime, allowThroughGate);

            if (!hasStuckAnchor)
            {
                stuckProgressAnchor = currentPos;
                hasStuckAnchor = true;
                stuckTimer = 0f;
                return next;
            }

            stuckTimer += deltaTime;
            if (stuckTimer >= StuckCheckDuration)
            {
                float mdx = next.x - stuckProgressAnchor.x;
                float mdz = next.z - stuckProgressAnchor.z;
                if (mdx * mdx + mdz * mdz < StuckMinMoveDistSq)
                {
                    // Stuck against a corner/prop: force immediate A* repath and apply a brief lateral steer nudge.
                    navRepathTimer = 0f;
                    hasNavLastGoal = false;
                    stuckTurnSign = -stuckTurnSign;
                    stuckRecoveryTimer = StuckSteerDuration;
                    ResolveNavTarget(next, finalGoal, 0f, forceRepathInterval: 0.25f);
                }

                stuckProgressAnchor = next;
                stuckTimer = 0f;
            }

            return next;
        }

        private Vector3 MoveEscortWithObstacles(Vector3 pos, Vector3 target, float maxStep, float deltaTime, bool allowThroughGate)
        {
            const float FountainRadius = 2.25f;
            Vector3 next = Vector3.MoveTowards(pos, new Vector3(target.x, pos.y, target.z), maxStep);

            if (!WorldLayoutState.LondonV3Active)
            {
                float radSq = next.x * next.x + next.z * next.z;
                if (radSq < FountainRadius * FountainRadius)
                {
                    float nx;
                    float nz;
                    if (radSq > 0.0001f)
                    {
                        float invR = 1f / Mathf.Sqrt(radSq);
                        nx = next.x * invR;
                        nz = next.z * invR;
                    }
                    else
                    {
                        float posSq = pos.x * pos.x + pos.z * pos.z;
                        if (posSq > 0.0001f)
                        {
                            float invPos = 1f / Mathf.Sqrt(posSq);
                            nx = pos.x * invPos;
                            nz = pos.z * invPos;
                        }
                        else
                        {
                            nx = 0f;
                            nz = 1f;
                        }
                    }

                    float dx = target.x - pos.x;
                    float dz = target.z - pos.z;
                    float t1x = -nz;
                    float t1z = nx;
                    float t2x = nz;
                    float t2z = -nx;
                    float d1 = dx * t1x + dz * t1z;
                    float d2 = dx * t2x + dz * t2z;

                    float tx;
                    float tz;
                    if (Mathf.Abs(d1 - d2) < 0.01f)
                    {
                        if (t1z >= 0f)
                        {
                            tx = t1x;
                            tz = t1z;
                        }
                        else
                        {
                            tx = t2x;
                            tz = t2z;
                        }
                    }
                    else if (d1 >= d2)
                    {
                        tx = t1x;
                        tz = t1z;
                    }
                    else
                    {
                        tx = t2x;
                        tz = t2z;
                    }

                    next.x = pos.x + tx * maxStep;
                    next.z = pos.z + tz * maxStep;
                    float slidSq = next.x * next.x + next.z * next.z;
                    if (slidSq < FountainRadius * FountainRadius)
                    {
                        if (slidSq > 0.0001f)
                        {
                            float invSlid = 1f / Mathf.Sqrt(slidSq);
                            next.x = next.x * invSlid * FountainRadius;
                            next.z = next.z * invSlid * FountainRadius;
                        }
                        else
                        {
                            next.x = nx * FountainRadius;
                            next.z = nz * FountainRadius;
                        }
                    }
                }

                if (Mathf.Abs(next.z) > 0.95f)
                {
                    if (!allowThroughGate && next.x > 12.45f)
                    {
                        next.x = 12.45f;
                    }
                    else if (allowThroughGate && next.x > 12.45f && next.x < 13.55f)
                    {
                        next.x = 12.45f;
                    }
                }
            }

            return SweepAndSnapPosition(pos, next, deltaTime, smoothSnap: true);
        }

        private Vector3 SweepAndSnapPosition(Vector3 start, Vector3 target, float deltaTime, bool smoothSnap)
        {
            Vector3 moved = SweepEscortColliders(start, target);
            float groundY = ResolveGroundY(moved.x, moved.z, start.y);
            if (smoothSnap && deltaTime > 0f)
            {
                float t = 1f - Mathf.Exp(-GroundSnapSmoothSpeed * deltaTime);
                moved.y = Mathf.Lerp(start.y, groundY, t);
            }
            else
            {
                moved.y = groundY;
            }

            return moved;
        }

        private float ResolveGroundY(float x, float z, float referenceY)
        {
            float rayStartY = referenceY + StepHeight + GroundProbeUp;
            float rayDistance = StepHeight + GroundProbeUp + GroundSnapDownDistance;
            int count = Physics.RaycastNonAlloc(
                new Vector3(x, rayStartY, z),
                Vector3.down,
                GroundHits,
                rayDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            Transform playerRoot = ResolvePlayerTransform();
            float bestY = float.NegativeInfinity;
            float maxStepUpY = referenceY + StepHeight + 0.05f;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = GroundHits[i];
                Collider hitCollider = hit.collider;
                if (hitCollider == null ||
                    hitCollider.transform == transform ||
                    hitCollider.transform.IsChildOf(transform) ||
                    (playerRoot != null && (hitCollider.transform == playerRoot || hitCollider.transform.IsChildOf(playerRoot))) ||
                    RegisteredNpcColliders.Contains(hitCollider))
                {
                    continue;
                }

                if (hit.normal.y < MinWalkableGroundNormalY)
                {
                    continue;
                }

                float hitY = hit.point.y;
                if (hitY <= maxStepUpY && hitY > bestY)
                {
                    bestY = hitY;
                }
            }

            return bestY > float.NegativeInfinity ? bestY : referenceY;
        }

        private Transform ResolvePlayerTransform()
        {
            ITownPlayerController player = ResolvePlayerController();
            return player != null ? player.PlayerTransform : null;
        }

        private Vector3 SweepEscortColliders(Vector3 start, Vector3 target)
        {
            if (cachedCapsule == null)
            {
                return target;
            }

            float scaleX = Mathf.Abs(cachedCapsule.transform.lossyScale.x);
            float scaleY = Mathf.Abs(cachedCapsule.transform.lossyScale.y);
            float scaleZ = Mathf.Abs(cachedCapsule.transform.lossyScale.z);
            float radius = cachedCapsule.radius * Mathf.Max(scaleX, scaleZ);
            float height = Mathf.Max(cachedCapsule.height * scaleY, radius * 2f);
            float centerY = cachedCapsule.center.y * scaleY;
            float stepLift = Mathf.Min(StepHeight, Mathf.Max(0f, height - radius * 2f - 0.05f));
            Vector3 remaining = target - start;
            remaining.y = 0f;

            Transform playerRoot = ResolvePlayerTransform();
            for (int iteration = 0; iteration < 2; iteration++)
            {
                float distance = remaining.magnitude;
                if (distance <= 0.0001f) break;
                Vector3 bottom = new Vector3(start.x, start.y + centerY - height * 0.5f + radius + stepLift, start.z);
                Vector3 top = new Vector3(start.x, start.y + centerY + height * 0.5f - radius, start.z);
                int count = Physics.CapsuleCastNonAlloc(bottom, top, Mathf.Max(0.01f, radius - CollisionSkin),
                    remaining / distance, EscortCollisionHits, distance + CollisionSkin, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                int nearest = -1;
                float nearestDistance = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    Collider hitCollider = EscortCollisionHits[i].collider;
                    if (hitCollider == null ||
                        hitCollider.transform == transform ||
                        hitCollider.transform.IsChildOf(transform) ||
                        (playerRoot != null && (hitCollider.transform == playerRoot || hitCollider.transform.IsChildOf(playerRoot))) ||
                        RegisteredNpcColliders.Contains(hitCollider))
                    {
                        continue;
                    }

                    float hitDistance = EscortCollisionHits[i].distance;
                    if (hitDistance < nearestDistance)
                    {
                        nearestDistance = hitDistance;
                        nearest = i;
                    }
                }

                if (nearest < 0)
                {
                    start += remaining;
                    break;
                }

                RaycastHit hit = EscortCollisionHits[nearest];
                Vector3 moved = remaining.normalized * Mathf.Max(0f, hit.distance - CollisionSkin);
                start += moved;
                remaining -= moved;
                Vector3 normal = hit.normal;
                normal.y = 0f;
                if (normal.sqrMagnitude <= 0.0001f) break;
                normal.Normalize();
                float intoSurface = Vector3.Dot(remaining, normal);
                if (intoSurface < 0f) remaining -= normal * intoSurface;
            }

            return start;
        }

        private void TickPostPluckScrutiny(NpcQueueConfigSO cfg, float deltaTime)
        {
            if (sessionController != null && sessionController.CurrentPhase != GamePhase.TownExploration)
            {
                return;
            }

            ITownPlayerController player = ResolvePlayerController();
            Vector3 playerPos = player != null ? player.WorldPosition : transform.position;
            float crouchMult = player != null && player.IsCrouching ? cfg.crouchVisionRangeMultiplier : 1.0f;
            bool inCone = player != null && IsPointInVisionCone(playerPos, crouchMult);
            if (inCone)
            {
                RotateTowardPointXZ(playerPos, turnSpeedDegreesPerSec * 2.4f, deltaTime);
            }

            scrutinyElapsed += deltaTime;
            scrutinyTimer -= deltaTime;

            bool playerSprinting = player is TownPlayerController tpc && tpc.IsSprinting;
            bool actingCasual = player != null && player.IsActingCasual && !player.IsCrouching && !playerSprinting;

            if (scrutinyElapsed > cfg.actCasualReactionGraceSeconds && inCone && !actingCasual)
            {
                float activeDt = Mathf.Min(deltaTime, scrutinyElapsed - cfg.actCasualReactionGraceSeconds);
                if (activeDt > 0.0001f)
                {
                    if (!scrutinyBreached)
                    {
                        scrutinyBreached = true;
                        PlayAudio(AudioCueType.SuspicionAlert);
                        ResolveVisualController()?.PlayReactionFlash(false);
                    }

                    AddContinuousSuspicion(cfg.postPluckFailSuspicionRatePerSec * activeDt, triggerSuspicionMaxed: true);
                    if (sessionController != null &&
                        (sessionController.CurrentPhase == GamePhase.GameOverLose ||
                         sessionController.CurrentPhase == GamePhase.GameOverWin))
                    {
                        ClearPostPluckScrutinyIfActive();
                        return;
                    }
                }
            }

            if (scrutinyTimer <= 0.0001f)
            {
                bool wasBreached = scrutinyBreached;
                ClearPostPluckScrutinyIfActive();
                Attention = AttentionState.LookingAtPlayer;
                ResumePatrolOrScan();
                SyncVisualState(force: false);
                GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());

                if (!wasBreached)
                {
                    PlayAudio(AudioCueType.BluffSuccess);
                    GameEvents.RaiseWhisperMessage(new WhisperMessage
                    {
                        speaker = Profile != null ? Profile.displayName : string.Empty,
                        text = ScrutinyReliefWhisper,
                        isMindRead = false,
                        isWarning = false,
                        durationSeconds = 3.2f
                    });

                    if (player != null && player.IsActingCasual)
                    {
                        player.SetActingCasual(false);
                    }
                }
                else
                {
                    GameEvents.RaiseWhisperMessage(new WhisperMessage
                    {
                        speaker = Profile != null ? Profile.displayName : string.Empty,
                        text = ScrutinyBreachedWhisper,
                        isMindRead = false,
                        isWarning = true,
                        durationSeconds = 3.8f
                    });
                }

                return;
            }

            scrutinySnapshotThrottleTimer += deltaTime;
            PublishScrutinySnapshot(cfg, player, force: false);
        }

        private void PublishScrutinySnapshot(NpcQueueConfigSO cfg, ITownPlayerController player, bool force)
        {
            bool playerSprinting = player is TownPlayerController tpc && tpc.IsSprinting;
            bool actingCasual = player != null && player.IsActingCasual && !player.IsCrouching && !playerSprinting;

            if (!force &&
                hasPublishedScrutinySnapshot &&
                lastScrutinyActingCasual == actingCasual &&
                lastScrutinyBreached == scrutinyBreached &&
                lastScrutinySuspicion == Suspicion &&
                scrutinySnapshotThrottleTimer < 0.05f)
            {
                return;
            }

            scrutinySnapshotThrottleTimer = 0f;
            lastScrutinyActingCasual = actingCasual;
            lastScrutinyBreached = scrutinyBreached;
            lastScrutinySuspicion = Suspicion;
            hasPublishedScrutinySnapshot = true;

            currentScrutinySnapshot = new PostPluckScrutinySnapshot
            {
                isActive = true,
                npcId = Profile != null ? Profile.npcId : string.Empty,
                npcName = Profile != null ? Profile.displayName : string.Empty,
                timeRemaining = Mathf.Max(0f, scrutinyTimer),
                totalDuration = scrutinyTotalDuration > 0.01f ? scrutinyTotalDuration : 3.2f,
                graceRemaining = Mathf.Max(0f, cfg.actCasualReactionGraceSeconds - scrutinyElapsed),
                isPlayerActingCasual = actingCasual,
                isBreached = scrutinyBreached,
                suspicion = Suspicion
            };

            GameEvents.RaisePostPluckScrutinyUpdated(currentScrutinySnapshot);
        }

        private void TickStareSuspicion(NpcQueueConfigSO cfg, float deltaTime)
        {
            if (cfg.stareSuspicionRatePerSec <= 0f)
            {
                return;
            }

            if (sessionController != null && sessionController.CurrentPhase != GamePhase.TownExploration)
            {
                return;
            }

            bool eligibleState = BehaviorState == NpcBehaviorState.Patrolling ||
                                 BehaviorState == NpcBehaviorState.Scanning ||
                                 BehaviorState == NpcBehaviorState.Idle;
            if (!eligibleState)
            {
                stareExposureTimer = Mathf.Max(0f, stareExposureTimer - deltaTime * 1.5f);
                return;
            }

            ITownPlayerController player = ResolvePlayerController();
            bool inRangeAndCone = false;
            if (player != null && !player.IsActingCasual)
            {
                Vector3 playerPos = player.WorldPosition;
                Vector3 npcPos = transform.position;
                float dx = playerPos.x - npcPos.x;
                float dz = playerPos.z - npcPos.z;
                float stareRange = cfg.stareDetectionRange > 0f ? cfg.stareDetectionRange : 7.5f;
                if (dx * dx + dz * dz <= stareRange * stareRange)
                {
                    float crouchMult = player.IsCrouching ? cfg.crouchVisionRangeMultiplier : 1.0f;
                    inRangeAndCone = IsPointInVisionCone(playerPos, crouchMult);
                }
            }

            if (inRangeAndCone)
            {
                stareExposureTimer += deltaTime;
                if (stareExposureTimer > cfg.stareGraceSeconds)
                {
                    float activeDt = Mathf.Min(deltaTime, stareExposureTimer - cfg.stareGraceSeconds);
                    if (activeDt > 0.0001f)
                    {
                        float mult = player.IsCrouching ? cfg.stareCrouchMultiplier : 1.0f;
                        AddContinuousSuspicion(cfg.stareSuspicionRatePerSec * mult * activeDt, triggerSuspicionMaxed: true);
                    }
                }
            }
            else
            {
                stareExposureTimer = Mathf.Max(0f, stareExposureTimer - deltaTime * 1.5f);
            }
        }

        private void TickSuspicionDecay(NpcQueueConfigSO cfg, float deltaTime)
        {
            if (IsEliminated ||
                BehaviorState == NpcBehaviorState.InCombat ||
                BehaviorState == NpcBehaviorState.WalkingToAlley ||
                BehaviorState == NpcBehaviorState.PostPluckScrutiny ||
                cfg.suspicionDecayRatePerSecond <= 0f)
            {
                return;
            }

            if (sessionController != null && sessionController.CurrentPhase != GamePhase.TownExploration)
            {
                return;
            }

            if (suspicionDecayCooldown > 0f)
            {
                suspicionDecayCooldown = Mathf.Max(0f, suspicionDecayCooldown - deltaTime);
                return;
            }

            if (BehaviorState == NpcBehaviorState.Alerted && IsPlayerCurrentlyInVisionCone(cfg))
            {
                return;
            }

            float floor = Mathf.Clamp(cfg.suspicionMinFloor, 0, 100);
            if (suspicionFloat <= floor)
            {
                return;
            }

            suspicionFloat = Mathf.Max(floor, suspicionFloat - cfg.suspicionDecayRatePerSecond * deltaTime);
            int nextInt = Mathf.Clamp(Mathf.RoundToInt(suspicionFloat), cfg.suspicionMinFloor, Suspicion);
            if (nextInt != Suspicion)
            {
                Suspicion = nextInt;
                SyncVisualState(force: false);
                GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
            }
        }

        private ITownPlayerController ResolvePlayerController()
        {
            if (cachedPlayerController is UnityEngine.Object unityObj && unityObj == null)
            {
                cachedPlayerController = null;
            }

            if (cachedPlayerController == null && sessionController != null)
            {
                cachedPlayerController = sessionController.PlayerController;
            }

            if (cachedPlayerController == null)
            {
                ServiceRegistry.TryGet(out cachedPlayerController);
            }

            return cachedPlayerController;
        }

        private static void PlayAudio(AudioCueType cue)
        {
            if (ServiceRegistry.TryGet(out IAudioService audio))
            {
                audio.PlayCue(cue);
            }
        }

        private bool IsPlayerCurrentlyInVisionCone(NpcQueueConfigSO cfg)
        {
            ITownPlayerController player = ResolvePlayerController();
            if (player == null)
            {
                return false;
            }

            float crouchMult = player.IsCrouching ? cfg.crouchVisionRangeMultiplier : 1f;
            return IsPointInVisionCone(player.WorldPosition, crouchMult);
        }

        private NpcQueueConfigSO ResolveConfig()
        {
            if (activeConfig != null)
            {
                return activeConfig;
            }

            if (runtimeFallbackConfig == null)
            {
                runtimeFallbackConfig = ScriptableObject.CreateInstance<NpcQueueConfigSO>();
                DefaultSampleNpcFactory.ApplyDefaultTownDistrictTuning(runtimeFallbackConfig);
            }

            return runtimeFallbackConfig;
        }

        private ITownNpcVisualController ResolveVisualController()
        {
            if (visualController is UnityEngine.Object unityObj && unityObj == null)
            {
                visualController = null;
            }

            if (visualController == null && visualControllerSource != null)
            {
                visualController = visualControllerSource as ITownNpcVisualController;
            }

            return visualController;
        }

        private void CacheRenderers()
        {
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
        }

        private void SetRenderersVisible(bool visible)
        {
            if (cachedRenderers == null)
            {
                CacheRenderers();
            }

            if (cachedRenderers == null)
            {
                return;
            }

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null)
                {
                    cachedRenderers[i].enabled = visible;
                }
            }
        }
    }
}
