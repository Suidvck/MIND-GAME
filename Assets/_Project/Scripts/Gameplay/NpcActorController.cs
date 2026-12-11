using System;
using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Controls the active Checkpoint NPC's runtime profile stats, attention cycle,
    /// tier steal tracking, and smooth movement between Spawn, Desk, and Exit markers.
    /// </summary>
    public sealed class NpcActorController : MonoBehaviour, INpcActorController
    {
        private static readonly Vector3 DefaultSpawnPosition = new Vector3(-6.0f, 0.0f, 1.65f);
        private static readonly Vector3 DefaultDeskPosition = new Vector3(0.0f, 0.0f, 1.35f);
        private static readonly Vector3 DefaultExitPosition = new Vector3(6.0f, 0.0f, 1.65f);

        private const float DistractedSnapshotInterval = 0.1f;

        [Header("Scene Markers")]
        [SerializeField] private Transform spawnMarker;
        [SerializeField] private Transform deskMarker;
        [SerializeField] private Transform exitMarker;

        [Header("Movement Tuning")]
        [SerializeField] private float moveSpeed = 6.0f;
        [SerializeField] private float arrivalThreshold = 0.05f;

        [Header("Optional References")]
        [SerializeField] private MonoBehaviour visualControllerSource;
        [SerializeField] private GameSessionController sessionController;

        private INpcVisualController visualController;
        private Renderer[] cachedRenderers;
        private NpcQueueConfigSO activeConfig;
        private int activeQueueIndex;
        private int activeQueueTotal;

        private bool tier1Stolen;
        private bool tier2Stolen;
        private bool tier3Stolen;

        private float attentionTimer;
        private float distractedSnapshotTimer;
        private bool isMoving;
        private Vector3 targetPosition;
        private Action exitCompletedCallback;

        public NpcProfileData Profile { get; private set; }
        public int Suspicion { get; private set; }
        public int Trust { get; private set; }
        public AttentionState Attention { get; private set; }
        public float DistractedTimeRemaining { get; private set; }
        public bool HasTier3CombatBuff { get; private set; }
        public bool IsAtDesk { get; private set; }
        public bool IsExiting { get; private set; }
        public bool IsActiveInCheckpoint { get; private set; }

        private void Awake()
        {
            ServiceRegistry.Register<INpcActorController>(this);
            CacheRenderers();
            ResolveVisualController();
        }

        private void OnDestroy()
        {
            ServiceRegistry.Unregister<INpcActorController>(this);
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>
        /// Wires scene transform markers and visual component references from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            Transform npcSpawnMarker,
            Transform npcDeskMarker,
            Transform npcExitMarker,
            MonoBehaviour npcVisualController = null)
        {
            spawnMarker = npcSpawnMarker;
            deskMarker = npcDeskMarker;
            exitMarker = npcExitMarker;
            visualControllerSource = npcVisualController;
            visualController = npcVisualController as INpcVisualController;
            ServiceRegistry.Register<INpcActorController>(this);
            CacheRenderers();
        }

        /// <summary>
        /// Injects an INpcVisualController implementation (useful for EditMode tests and mock rigs).
        /// </summary>
        public void SetVisualController(INpcVisualController visual)
        {
            visualController = visual;
            visualControllerSource = visual as MonoBehaviour;
        }

        /// <summary>
        /// Injects the owning GameSessionController directly.
        /// </summary>
        public void SetSessionController(GameSessionController session)
        {
            sessionController = session;
        }

        /// <summary>
        /// Spawns and initializes a new NPC at the Checkpoint spawn marker (or snapped to the desk).
        /// </summary>
        public void SpawnNpc(
            NpcProfileData sourceProfile,
            NpcQueueConfigSO config,
            int queueIndex,
            int queueTotal,
            bool snapToDesk = false)
        {
            ServiceRegistry.Register<INpcActorController>(this);

            activeConfig = config;
            activeQueueIndex = Mathf.Max(0, queueIndex);
            activeQueueTotal = Mathf.Max(1, queueTotal);

            Profile = sourceProfile != null
                ? sourceProfile.Clone()
                : DefaultSampleNpcFactory.CreateCivilianIvan();

            Suspicion = Mathf.Clamp(Profile.initialSuspicion, 0, 100);
            Trust = Mathf.Clamp(Profile.initialTrust, 0, 100);

            tier1Stolen = false;
            tier2Stolen = false;
            tier3Stolen = false;
            HasTier3CombatBuff = false;

            Attention = AttentionState.LookingAtPlayer;
            DistractedTimeRemaining = 0f;
            distractedSnapshotTimer = 0f;
            attentionTimer = SampleLookAtDuration();

            IsActiveInCheckpoint = true;
            IsExiting = false;
            exitCompletedCallback = null;

            SetRenderersVisible(true);

            Vector3 spawnPos = spawnMarker != null ? spawnMarker.position : DefaultSpawnPosition;
            Vector3 deskPos = deskMarker != null ? deskMarker.position : DefaultDeskPosition;

            targetPosition = deskPos;
            if (snapToDesk || (spawnPos - deskPos).sqrMagnitude <= arrivalThreshold * arrivalThreshold)
            {
                transform.position = deskPos;
                transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                isMoving = false;
                IsAtDesk = true;
            }
            else
            {
                transform.position = spawnPos;
                Vector3 toDesk = deskPos - spawnPos;
                toDesk.y = 0f;
                if (toDesk.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(toDesk.normalized, Vector3.up);
                }

                isMoving = true;
                IsAtDesk = false;
            }

            INpcVisualController visual = ResolveVisualController();
            if (visual != null)
            {
                visual.ApplyProfileAppearance(Profile);
                visual.SetAttentionVisual(Attention);
            }

            GameEvents.RaiseNpcSpawned(BuildSnapshot(activeQueueIndex, activeQueueTotal));
        }

        /// <summary>
        /// Advances movement and attention cycle timers with zero per-frame allocations.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (isMoving)
            {
                Vector3 currentPos = transform.position;
                Vector3 nextPos = Vector3.MoveTowards(currentPos, targetPosition, moveSpeed * deltaTime);
                Vector3 moveDelta = nextPos - currentPos;
                moveDelta.y = 0f;
                if (moveDelta.sqrMagnitude > 0.00001f)
                {
                    transform.rotation = Quaternion.LookRotation(moveDelta.normalized, Vector3.up);
                }

                transform.position = nextPos;
                if ((nextPos - targetPosition).sqrMagnitude <= arrivalThreshold * arrivalThreshold)
                {
                    transform.position = targetPosition;
                    isMoving = false;

                    if (IsExiting)
                    {
                        IsExiting = false;
                        IsActiveInCheckpoint = false;
                        Action completed = exitCompletedCallback;
                        exitCompletedCallback = null;
                        completed?.Invoke();
                        return;
                    }

                    IsAtDesk = true;
                    transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                }
            }

            if (!IsActiveInCheckpoint || IsExiting)
            {
                return;
            }

            IGameSessionController session = ResolveSessionController();
            if (session != null && session.CurrentPhase != GamePhase.CheckpointInvestigation)
            {
                return;
            }

            if (Attention == AttentionState.Distracted)
            {
                DistractedTimeRemaining = Mathf.Max(0f, DistractedTimeRemaining - deltaTime);
                distractedSnapshotTimer += deltaTime;

                if (DistractedTimeRemaining <= 0f)
                {
                    Attention = AttentionState.LookingAtPlayer;
                    attentionTimer = SampleLookAtDuration();
                    distractedSnapshotTimer = 0f;
                    ResolveVisualController()?.SetAttentionVisual(Attention);
                    GameEvents.RaiseNpcStatsChanged(BuildSnapshot(activeQueueIndex, activeQueueTotal));
                }
                else if (distractedSnapshotTimer >= DistractedSnapshotInterval)
                {
                    distractedSnapshotTimer -= DistractedSnapshotInterval;
                    GameEvents.RaiseNpcStatsChanged(BuildSnapshot(activeQueueIndex, activeQueueTotal));
                }

                return;
            }

            attentionTimer -= deltaTime;
            if (attentionTimer <= 0f)
            {
                if (Attention == AttentionState.LookingAtPlayer)
                {
                    Attention = AttentionState.LookingAway;
                    attentionTimer = SampleLookAwayDuration();
                }
                else
                {
                    Attention = AttentionState.LookingAtPlayer;
                    attentionTimer = SampleLookAtDuration();
                }

                ResolveVisualController()?.SetAttentionVisual(Attention);
                GameEvents.RaiseNpcStatsChanged(BuildSnapshot(activeQueueIndex, activeQueueTotal));
            }
        }

        public bool IsTierStolen(MindReadTier tier)
        {
            switch (tier)
            {
                case MindReadTier.Tier1Surface:
                    return tier1Stolen;
                case MindReadTier.Tier2Personal:
                    return tier2Stolen;
                case MindReadTier.Tier3Core:
                    return tier3Stolen;
                default:
                    return false;
            }
        }

        public bool CanAccessTier(MindReadTier tier, NpcQueueConfigSO config)
        {
            switch (tier)
            {
                case MindReadTier.Tier1Surface:
                    return true;

                case MindReadTier.Tier2Personal:
                {
                    int t2Trust = config != null ? config.tier2TrustThreshold : 30;
                    return Trust >= t2Trust || Attention == AttentionState.Distracted;
                }

                case MindReadTier.Tier3Core:
                {
                    int t3Trust = config != null ? config.tier3TrustThreshold : 60;
                    int t3DistractedTrust = config != null ? config.tier3DistractedTrustThreshold : 40;
                    return Trust >= t3Trust ||
                           (Attention == AttentionState.Distracted && Trust >= t3DistractedTrust);
                }

                default:
                    return false;
            }
        }

        public NpcRuntimeSnapshot BuildSnapshot(int queueIndex, int queueTotal)
        {
            return new NpcRuntimeSnapshot
            {
                npcId = Profile != null ? Profile.npcId : string.Empty,
                displayName = Profile != null ? Profile.displayName : string.Empty,
                coverStory = Profile != null ? Profile.coverStory : string.Empty,
                role = Profile != null ? Profile.role : NpcRole.Civilian,
                suspicion = Suspicion,
                trust = Trust,
                attentionState = Attention,
                distractedTimeRemaining = DistractedTimeRemaining,
                tier1Stolen = tier1Stolen,
                tier2Stolen = tier2Stolen,
                tier3Stolen = tier3Stolen,
                hasTier3CombatBuff = HasTier3CombatBuff,
                queueIndex = queueIndex,
                queueTotal = queueTotal
            };
        }

        /// <summary>
        /// Clamps Suspicion and Trust deltas and triggers SuspicionMaxed loss if Suspicion hits 100.
        /// </summary>
        public void ModifyStats(
            int suspicionDelta,
            int trustDelta,
            bool triggerVisualReaction = false,
            bool positiveReaction = false)
        {
            Suspicion = Mathf.Clamp(Suspicion + suspicionDelta, 0, 100);
            Trust = Mathf.Clamp(Trust + trustDelta, 0, 100);

            if (triggerVisualReaction)
            {
                ResolveVisualController()?.PlayReactionFlash(positiveReaction);
            }

            GameEvents.RaiseNpcStatsChanged(BuildSnapshot(activeQueueIndex, activeQueueTotal));

            if (Suspicion >= 100)
            {
                IGameSessionController session = ResolveSessionController();
                if (session != null &&
                    (session.CurrentPhase == GamePhase.CheckpointInvestigation ||
                     session.CurrentPhase == GamePhase.LureSelection))
                {
                    session.TriggerLoss(
                        GameEndReason.SuspicionMaxed,
                        "Suspicion reached 100%! The subject panicked and bolted.");
                }
            }
        }

        /// <summary>
        /// Places the NPC into the Distracted state for the specified duration in seconds.
        /// </summary>
        public void ApplyDistraction(float duration)
        {
            Attention = AttentionState.Distracted;
            DistractedTimeRemaining = Mathf.Max(0.1f, duration);
            distractedSnapshotTimer = 0f;
            ResolveVisualController()?.SetAttentionVisual(Attention);
            GameEvents.RaiseNpcStatsChanged(BuildSnapshot(activeQueueIndex, activeQueueTotal));
        }

        /// <summary>
        /// Explicitly sets the attention state and timer (for deterministic gameplay hooks or tests).
        /// </summary>
        public void SetAttentionState(AttentionState state, float durationOverride = -1f)
        {
            Attention = state;
            if (state == AttentionState.Distracted)
            {
                DistractedTimeRemaining = durationOverride > 0f
                    ? durationOverride
                    : (activeConfig != null ? activeConfig.cravingDistractDuration : 7.0f);
                distractedSnapshotTimer = 0f;
            }
            else if (state == AttentionState.LookingAway)
            {
                DistractedTimeRemaining = 0f;
                attentionTimer = durationOverride > 0f ? durationOverride : SampleLookAwayDuration();
            }
            else
            {
                DistractedTimeRemaining = 0f;
                attentionTimer = durationOverride > 0f ? durationOverride : SampleLookAtDuration();
            }

            ResolveVisualController()?.SetAttentionVisual(Attention);
            GameEvents.RaiseNpcStatsChanged(BuildSnapshot(activeQueueIndex, activeQueueTotal));
        }

        /// <summary>
        /// Marks the specified tier as stolen and enables the Tier 3 combat buff when Tier 3 is stolen.
        /// </summary>
        public void MarkTierStolen(MindReadTier tier)
        {
            switch (tier)
            {
                case MindReadTier.Tier1Surface:
                    tier1Stolen = true;
                    break;
                case MindReadTier.Tier2Personal:
                    tier2Stolen = true;
                    break;
                case MindReadTier.Tier3Core:
                    tier3Stolen = true;
                    HasTier3CombatBuff = true;
                    break;
            }

            GameEvents.RaiseNpcStatsChanged(BuildSnapshot(activeQueueIndex, activeQueueTotal));
        }

        /// <summary>
        /// Forwards a discrete visual reaction flash to the NPC visual rig.
        /// </summary>
        public void TriggerVisualReaction(bool positive)
        {
            ResolveVisualController()?.PlayReactionFlash(positive);
        }

        /// <summary>
        /// Walks the approved NPC smoothly toward the Checkpoint exit marker and invokes onReachedExit.
        /// </summary>
        public void BeginExit(Action onReachedExit)
        {
            IsExiting = true;
            IsAtDesk = false;
            isMoving = true;
            exitCompletedCallback = onReachedExit;
            targetPosition = exitMarker != null ? exitMarker.position : DefaultExitPosition;
        }

        /// <summary>
        /// Relocates the NPC actor to the Backroom enemy spawn and hides Checkpoint meshes during 1v1 combat.
        /// </summary>
        public void RelocateToBackroom(Vector3 backroomEnemySpawnPos)
        {
            IsActiveInCheckpoint = false;
            IsExiting = false;
            IsAtDesk = false;
            isMoving = false;
            exitCompletedCallback = null;
            transform.position = backroomEnemySpawnPos;
            SetRenderersVisible(false);
        }

        private float SampleLookAtDuration()
        {
            float min = activeConfig != null ? activeConfig.lookAtDurationMin : 3.5f;
            float max = activeConfig != null ? activeConfig.lookAtDurationMax : 5.0f;
            if (max < min)
            {
                max = min;
            }

            return UnityEngine.Random.Range(min, max);
        }

        private float SampleLookAwayDuration()
        {
            float min = activeConfig != null ? activeConfig.lookAwayDurationMin : 2.5f;
            float max = activeConfig != null ? activeConfig.lookAwayDurationMax : 3.5f;
            if (max < min)
            {
                max = min;
            }

            return UnityEngine.Random.Range(min, max);
        }

        private INpcVisualController ResolveVisualController()
        {
            if (visualController is UnityEngine.Object unityObj && unityObj == null)
            {
                visualController = null;
            }

            if (visualController == null && visualControllerSource != null)
            {
                visualController = visualControllerSource as INpcVisualController;
            }

            if (visualController == null)
            {
                ServiceRegistry.TryGet(out visualController);
            }

            return visualController;
        }

        private IGameSessionController ResolveSessionController()
        {
            if (sessionController != null)
            {
                return sessionController;
            }

            ServiceRegistry.TryGet(out IGameSessionController registered);
            return registered;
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
