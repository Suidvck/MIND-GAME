using System;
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
        private Renderer[] cachedRenderers;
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
        private bool behindStealthReadyVisual;

        private float suspicionFloat;
        private float suspicionDecayCooldown;
        private float visionRangeOverride;
        private float visionHalfAngleOverride;

        private bool hasSyncedVisual;
        private NpcBehaviorState lastVisualBehavior;
        private AttentionState lastVisualAttention;
        private int lastVisualSuspicion;
        private bool lastVisualBehindReady;
        private bool lastVisualEliminated;
        private float lastVisionRange = -1f;
        private float lastVisionHalfAngle = -1f;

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
        public float EffectiveVisionRange => ResolveEffectiveVisionRange(ResolveConfig());
        public float EffectiveVisionHalfAngle => ResolveEffectiveVisionHalfAngle(ResolveConfig());
        public bool HairPlucked { get; private set; }
        public bool PocketEvidenceStolen { get; private set; }
        public bool WeaponIntelStolen { get; private set; }
        public bool HasTier3CombatBuff { get; private set; }
        public bool IsEliminated { get; private set; }

        private void Awake()
        {
            CacheRenderers();
            ResolveVisualController();
        }

        private void OnDestroy()
        {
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
            behindStealthReadyVisual = false;
            hasSyncedVisual = false;
            lastVisionRange = -1f;
            lastVisionHalfAngle = -1f;

            Vector3 spawnPos = new Vector3(Profile.spawnPosition.x, 0f, Profile.spawnPosition.z);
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
                    Vector3 pos = transform.position;
                    Vector3 target = new Vector3(alleyWalkTarget.x, 0f, alleyWalkTarget.z);
                    Vector3 next = Vector3.MoveTowards(pos, target, cfg.npcWalkToAlleySpeed * deltaTime);
                    Vector3 delta = next - pos;
                    delta.y = 0f;
                    if (delta.sqrMagnitude > 0.00001f)
                    {
                        transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
                    }

                    transform.position = next;
                    if ((next - target).sqrMagnitude <= waypointArrivalThreshold * waypointArrivalThreshold)
                    {
                        transform.position = target;
                        Action callback = alleyArrivalCallback;
                        alleyArrivalCallback = null;
                        callback?.Invoke();
                    }
                    break;
                }

                case NpcBehaviorState.Patrolling:
                    TickPatrol(cfg.npcPatrolSpeed, deltaTime);
                    break;

                case NpcBehaviorState.Scanning:
                    TickScanning(deltaTime);
                    break;
            }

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

            Vector3 npcPos = transform.position;
            float dx = worldPoint.x - npcPos.x;
            float dz = worldPoint.z - npcPos.z;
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

            if (IsLineOfSightBlockedByFountain(npcPos.x, npcPos.z, worldPoint.x, worldPoint.z))
            {
                return false;
            }

            return true;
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
            Attention = AttentionState.Distracted;
            DistractedTimeRemaining = Mathf.Max(0.1f, duration);
            BehaviorState = NpcBehaviorState.Distracted;
            SyncVisualState(force: false);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void TriggerAlertToward(Vector3 worldPoint)
        {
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

        public void BeginWalkToAlley(Vector3 destination, Action onArrived = null)
        {
            alleyWalkTarget = new Vector3(destination.x, 0f, destination.z);
            alleyArrivalCallback = onArrived;
            BehaviorState = NpcBehaviorState.WalkingToAlley;
            behindStealthReadyVisual = false;
            SyncVisualState(force: false);
            GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
        }

        public void EnterAlleyCombat(Vector3 alleyEnemySpawnPos)
        {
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
            Vector3 target = new Vector3(wp.x, 0f, wp.z);
            Vector3 pos = transform.position;
            pos.y = 0f;

            Vector3 next = Vector3.MoveTowards(pos, target, patrolSpeed * deltaTime);
            Vector3 delta = next - pos;
            delta.y = 0f;
            if (delta.sqrMagnitude > 0.00001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeedDegreesPerSec * 1.5f * deltaTime);
            }

            transform.position = next;

            if ((next - target).sqrMagnitude <= waypointArrivalThreshold * waypointArrivalThreshold)
            {
                transform.position = target;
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

        private void TickSuspicionDecay(NpcQueueConfigSO cfg, float deltaTime)
        {
            if (IsEliminated ||
                BehaviorState == NpcBehaviorState.InCombat ||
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
            int nextInt = Mathf.Clamp(Mathf.RoundToInt(suspicionFloat), cfg.suspicionMinFloor, 100);
            if (nextInt != Suspicion)
            {
                Suspicion = nextInt;
                SyncVisualState(force: false);
                GameEvents.RaiseTownNpcUpdated(BuildTownSnapshot());
            }
        }

        private bool IsPlayerCurrentlyInVisionCone(NpcQueueConfigSO cfg)
        {
            ITownPlayerController player = sessionController != null ? sessionController.PlayerController : null;
            if (player == null)
            {
                ServiceRegistry.TryGet(out player);
            }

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
