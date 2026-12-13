using MindGame.Core;
using UnityEngine;
using UnityEngine.Serialization;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Runs the 1v1 Backroom / Back Alley combat loop with zero-GC Physics.OverlapBoxNonAlloc hitboxes,
    /// Parry/Block resolution, Tier 3 Mind-Read Buff bonuses, and Win/Loss routing.
    /// </summary>
    public sealed class BackroomCombatController : MonoBehaviour, IBackroomCombatController
    {
        private static readonly Vector3 DefaultPlayerSpawn = new Vector3(10.5f, 0.0f, 0.0f);
        private static readonly Vector3 DefaultEnemySpawn = new Vector3(14.5f, 0.0f, 0.0f);

        private const string BannerCombatStart = "BACKROOM 1v1 — FIGHT!";
        private const string BannerAlleyCombatStart = "BACK ALLEY 1v1 — FIGHT!";
        private const string BannerParrySuccess = "PERFECT PARRY! ENEMY STAGGERED (1.5x DMG)";
        private const string BannerBlockHit = "BLOCKED STRIKE (-75% DMG)";
        private const string BannerFirstHitBuff = "MIND-READ STRIKE! 2.0x FIRST-HIT DAMAGE!";

        [Header("Core References")]
        [FormerlySerializedAs("sessionController")]
        [SerializeField] private MonoBehaviour sessionControllerSource;
        [SerializeField] private CombatConfigSO combatConfig;
        [SerializeField] private PlayerCombatant playerCombatant;
        [SerializeField] private EnemyCombatant enemyCombatant;

        [Header("Spawn Anchors")]
        [SerializeField] private Transform playerSpawnPoint;
        [SerializeField] private Transform enemySpawnPoint;

        [Header("Optional Visual & Camera Interfaces")]
        [SerializeField] private MonoBehaviour combatVisualSource;
        [SerializeField] private MonoBehaviour cameraRigSource;
        [SerializeField] private LayerMask combatHitMask = ~0;

        private readonly Collider[] hitboxBuffer = new Collider[8];

        private IGameSessionController legacySessionController;
        private ITownSessionController townSessionController;
        private ICombatVisualController combatVisual;
        private ICameraRigController cameraRig;
        private CombatConfigSO runtimeFallbackConfig;

        private Vector2 currentMoveInput;
        private bool hasTier3CombatBuff;
        private bool firstHitBonusAvailable;

        private string cachedEnemyName = string.Empty;
        private string cachedWeaknessLabel = string.Empty;
        private string cachedTier3ParryBanner = string.Empty;

        public bool IsCombatActive { get; private set; }
        public PlayerCombatant Player => playerCombatant;
        public EnemyCombatant Enemy => enemyCombatant;
        public CombatConfigSO ActiveConfig => ResolveConfig();

        private void Awake()
        {
            ServiceRegistry.Register<IBackroomCombatController>(this);
            ResolveSessionControllers();
            ResolveCombatVisual();
            ResolveCameraRig();
        }

        private void OnDestroy()
        {
            ServiceRegistry.Unregister<IBackroomCombatController>(this);
            if (runtimeFallbackConfig != null)
            {
                DestroyImmediate(runtimeFallbackConfig);
                runtimeFallbackConfig = null;
            }
        }

        private void FixedUpdate()
        {
            TickCombat(Time.fixedDeltaTime);
        }

        /// <summary>
        /// Wires all Backroom combat dependencies from v1 scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            GameSessionController session,
            CombatConfigSO config,
            PlayerCombatant player,
            EnemyCombatant enemy,
            Transform backroomPlayerSpawn,
            Transform backroomEnemySpawn,
            MonoBehaviour combatVisualComponent = null,
            MonoBehaviour cameraRigComponent = null)
        {
            sessionControllerSource = session;
            legacySessionController = session;
            townSessionController = null;
            combatConfig = config;
            playerCombatant = player;
            enemyCombatant = enemy;
            playerSpawnPoint = backroomPlayerSpawn;
            enemySpawnPoint = backroomEnemySpawn;
            combatVisualSource = combatVisualComponent;
            cameraRigSource = cameraRigComponent;
            combatVisual = combatVisualComponent as ICombatVisualController;
            cameraRig = cameraRigComponent as ICameraRigController;

            ServiceRegistry.Register<IBackroomCombatController>(this);
        }

        /// <summary>
        /// Wires all Back Alley combat dependencies for Semi-Open-World Town District sessions.
        /// </summary>
        public void ConfigureTownReferences(
            MonoBehaviour sessionSource,
            CombatConfigSO config,
            PlayerCombatant player,
            EnemyCombatant enemy,
            Transform alleyPlayerSpawn,
            Transform alleyEnemySpawn,
            MonoBehaviour combatVisualComponent = null,
            MonoBehaviour cameraRigComponent = null)
        {
            sessionControllerSource = sessionSource;
            townSessionController = sessionSource as ITownSessionController;
            legacySessionController = sessionSource as IGameSessionController;
            combatConfig = config;
            playerCombatant = player;
            enemyCombatant = enemy;
            playerSpawnPoint = alleyPlayerSpawn;
            enemySpawnPoint = alleyEnemySpawn;
            combatVisualSource = combatVisualComponent;
            cameraRigSource = cameraRigComponent;
            combatVisual = combatVisualComponent as ICombatVisualController;
            cameraRig = cameraRigComponent as ICameraRigController;

            ServiceRegistry.Register<IBackroomCombatController>(this);
        }

        public void SetCombatVisual(ICombatVisualController visual)
        {
            combatVisual = visual;
            combatVisualSource = visual as MonoBehaviour;
        }

        public void SetCameraRig(ICameraRigController rig)
        {
            cameraRig = rig;
            cameraRigSource = rig as MonoBehaviour;
        }

        /// <summary>
        /// Places Player and Enemy combatants at the Backroom spawn poses facing each other.
        /// </summary>
        public void PositionCombatantsAtSpawns(Vector3 playerPos, Vector3 enemyPos)
        {
            Vector3 toEnemy = enemyPos - playerPos;
            toEnemy.y = 0f;
            Quaternion playerRot = toEnemy.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(toEnemy.normalized, Vector3.up)
                : Quaternion.LookRotation(Vector3.right, Vector3.up);

            Quaternion enemyRot = toEnemy.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(-toEnemy.normalized, Vector3.up)
                : Quaternion.LookRotation(Vector3.left, Vector3.up);

            if (playerCombatant != null)
            {
                playerCombatant.transform.SetPositionAndRotation(playerPos, playerRot);
            }

            if (enemyCombatant != null)
            {
                enemyCombatant.transform.SetPositionAndRotation(enemyPos, enemyRot);
            }
        }

        /// <summary>
        /// Initializes player HP for Checkpoint/Town restart without starting combat.
        /// </summary>
        public void ResetPlayerForRestart()
        {
            CombatConfigSO cfg = ResolveConfig();
            bool alleyMode = IsTownAlleyMode();
            Vector3 playerPos = playerSpawnPoint != null
                ? playerSpawnPoint.position
                : (alleyMode ? cfg.alleyPlayerSpawn : DefaultPlayerSpawn);
            if (playerCombatant != null)
            {
                playerCombatant.Initialize(cfg.playerMaxHp, playerPos, Quaternion.LookRotation(Vector3.right, Vector3.up));
            }
        }

        public void StartCombat(NpcProfileData enemyProfile, bool hasTier3Buff)
        {
            ServiceRegistry.Register<IBackroomCombatController>(this);

            CombatConfigSO cfg = ResolveConfig();
            bool alleyMode = IsTownAlleyMode();
            NpcProfileData activeProfile = enemyProfile != null
                ? enemyProfile
                : DefaultSampleNpcFactory.CreateSpyViktor();

            Vector3 playerSpawn;
            Vector3 enemySpawn;
            if (alleyMode && WorldLayoutState.LondonV3Active && playerCombatant != null && enemyCombatant != null)
            {
                // Preserve the behind-building world positions placed by TownMissionSessionController.
                playerSpawn = playerCombatant.transform.position;
                enemySpawn = enemyCombatant.transform.position;
            }
            else
            {
                playerSpawn = playerSpawnPoint != null
                    ? playerSpawnPoint.position
                    : (alleyMode ? cfg.alleyPlayerSpawn : DefaultPlayerSpawn);
                enemySpawn = enemySpawnPoint != null
                    ? enemySpawnPoint.position
                    : (alleyMode ? cfg.alleyEnemySpawn : DefaultEnemySpawn);
            }

            Vector3 dir = enemySpawn - playerSpawn;
            dir.y = 0f;
            Quaternion playerRot = dir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(dir.normalized, Vector3.up)
                : Quaternion.LookRotation(Vector3.right, Vector3.up);
            Quaternion enemyRot = dir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(-dir.normalized, Vector3.up)
                : Quaternion.LookRotation(Vector3.left, Vector3.up);

            if (playerCombatant != null)
            {
                playerCombatant.Initialize(cfg.playerMaxHp, playerSpawn, playerRot);
            }

            if (enemyCombatant != null)
            {
                enemyCombatant.Initialize(activeProfile, enemySpawn, enemyRot, hasTier3Buff);
            }

            currentMoveInput = Vector2.zero;
            hasTier3CombatBuff = hasTier3Buff;
            firstHitBonusAvailable = hasTier3Buff;
            IsCombatActive = true;

            cachedEnemyName = activeProfile.displayName ?? string.Empty;
            StealableItemData tier3Item = activeProfile.GetItem(MindReadTier.Tier3Core);
            cachedWeaknessLabel = tier3Item != null && !string.IsNullOrEmpty(tier3Item.combatWeaknessLabel)
                ? tier3Item.combatWeaknessLabel
                : activeProfile.primaryAttackSide.ToString();

            cachedTier3ParryBanner = $"WEAKNESS EXPOSED ({cachedWeaknessLabel}) — PARRY {activeProfile.primaryAttackSide.ToString().ToUpperInvariant()}!";

            ICombatVisualController visual = ResolveCombatVisual();
            if (visual != null)
            {
                visual.ConfigureEnemyAppearance(activeProfile);
                visual.SetEnemyTelegraph(false, activeProfile.primaryAttackSide, hasTier3Buff, 0f, false);
                if (playerCombatant != null && enemyCombatant != null)
                {
                    visual.UpdateCombatants(
                        playerCombatant.Position,
                        playerCombatant.Forward,
                        enemyCombatant.Position,
                        enemyCombatant.Forward,
                        playerCombatant.IsBlocking,
                        playerCombatant.ActiveAction);
                }
            }

            GameEvents.RaiseCombatBannerMessage(hasTier3Buff
                ? $"TIER 3 INTEL ACTIVE: {cachedWeaknessLabel} (2.0x First Hit + Extended Telegraph)"
                : (alleyMode ? BannerAlleyCombatStart : BannerCombatStart));
            GameEvents.RaiseCombatStateUpdated(GetSnapshot());
        }

        public void StopCombat()
        {
            IsCombatActive = false;
            currentMoveInput = Vector2.zero;

            if (playerCombatant != null)
            {
                playerCombatant.SetBlockHeld(false, 0f);
            }

            ICombatVisualController visual = ResolveCombatVisual();
            visual?.SetEnemyTelegraph(false, AttackSide.Center, false, 0f, false);

            GameEvents.RaiseCombatStateUpdated(GetSnapshot());
        }

        public void SubmitPlayerAction(CombatActionType action)
        {
            if (!IsCombatActive || playerCombatant == null || playerCombatant.IsDead)
            {
                return;
            }

            CombatConfigSO cfg = ResolveConfig();

            switch (action)
            {
                case CombatActionType.LightAttack:
                    if (playerCombatant.TryStartAttack(CombatActionType.LightAttack, cfg))
                    {
                        PlayAudio(AudioCueType.LightSwing);
                    }
                    break;

                case CombatActionType.HeavyAttack:
                    if (playerCombatant.TryStartAttack(CombatActionType.HeavyAttack, cfg))
                    {
                        PlayAudio(AudioCueType.HeavySwing);
                    }
                    break;

                case CombatActionType.ParryOrBlock:
                    playerCombatant.TriggerParryTap(cfg.parryWindow);
                    break;
            }
        }

        public void SetPlayerBlockHeld(bool held)
        {
            if (!IsCombatActive || playerCombatant == null)
            {
                return;
            }

            CombatConfigSO cfg = ResolveConfig();
            playerCombatant.SetBlockHeld(held, cfg.parryWindow);
        }

        public void SetPlayerMoveInput(Vector2 moveInput)
        {
            currentMoveInput = moveInput;
        }

        public CombatStateSnapshot GetSnapshot()
        {
            return new CombatStateSnapshot
            {
                isActive = IsCombatActive,
                enemyName = cachedEnemyName,
                playerHp = playerCombatant != null ? playerCombatant.CurrentHp : 0,
                playerMaxHp = playerCombatant != null ? playerCombatant.MaxHp : 100,
                enemyHp = enemyCombatant != null ? enemyCombatant.CurrentHp : 0,
                enemyMaxHp = enemyCombatant != null ? enemyCombatant.MaxHp : 100,
                enemyState = enemyCombatant != null ? enemyCombatant.CurrentState : EnemyCombatState.Idle,
                currentAttackSide = enemyCombatant != null ? enemyCombatant.CurrentAttackSide : AttackSide.Center,
                enemyTelegraphProgress = enemyCombatant != null ? enemyCombatant.TelegraphProgress : 0f,
                isHeavyEnemyAttack = enemyCombatant != null && enemyCombatant.IsHeavyAttack,
                hasTier3CombatBuff = hasTier3CombatBuff,
                firstHitBonusAvailable = firstHitBonusAvailable,
                weaknessLabel = cachedWeaknessLabel,
                isPlayerBlocking = playerCombatant != null && playerCombatant.IsBlocking,
                isParryWindowActive = playerCombatant != null && playerCombatant.IsParryWindowActive
            };
        }

        /// <summary>
        /// Steps Backroom combat simulation deterministically with zero GC allocations.
        /// </summary>
        public void TickCombat(float deltaTime)
        {
            if (!IsCombatActive || deltaTime <= 0f || playerCombatant == null || enemyCombatant == null)
            {
                return;
            }

            CombatConfigSO cfg = ResolveConfig();
            bool useAlleyBounds = IsTownAlleyMode();

            playerCombatant.TickTimers(deltaTime);
            playerCombatant.TickMovement(currentMoveInput, enemyCombatant.Position, cfg, deltaTime, useAlleyBounds);

            enemyCombatant.TickAI(
                playerCombatant.Position,
                cfg,
                deltaTime,
                out bool enteredTelegraph,
                out bool _,
                useAlleyBounds);

            if (enteredTelegraph)
            {
                PlayAudio(AudioCueType.EnemyTelegraph);
                if (hasTier3CombatBuff)
                {
                    GameEvents.RaiseCombatBannerMessage(cachedTier3ParryBanner);
                }
            }

            ResolvePlayerAttackHitbox(cfg);
            if (!IsCombatActive)
            {
                return;
            }

            ResolveEnemyStrikeHitbox(cfg);
            if (!IsCombatActive)
            {
                return;
            }

            ICombatVisualController visual = ResolveCombatVisual();
            if (visual != null)
            {
                visual.UpdateCombatants(
                    playerCombatant.Position,
                    playerCombatant.Forward,
                    enemyCombatant.Position,
                    enemyCombatant.Forward,
                    playerCombatant.IsBlocking,
                    playerCombatant.ActiveAction);

                bool showTelegraph = enemyCombatant.CurrentState == EnemyCombatState.Telegraphing;
                visual.SetEnemyTelegraph(
                    showTelegraph,
                    enemyCombatant.CurrentAttackSide,
                    hasTier3CombatBuff,
                    showTelegraph ? enemyCombatant.TelegraphProgress : 0f,
                    enemyCombatant.IsHeavyAttack);
            }

            GameEvents.RaiseCombatStateUpdated(GetSnapshot());
        }

        private void ResolvePlayerAttackHitbox(CombatConfigSO cfg)
        {
            if (playerCombatant.CurrentAttackPhase != PlayerCombatant.AttackPhase.Active ||
                playerCombatant.HasHitCurrentSwing ||
                enemyCombatant.IsDead)
            {
                return;
            }

            float range = playerCombatant.CurrentAttackRange;
            if (!CheckHitboxOverlap(
                playerCombatant.Position,
                playerCombatant.Forward,
                range,
                enemyCombatant.Position,
                enemyCombatant.HurtboxCollider,
                enemyCombatant.transform,
                0.25f))
            {
                return;
            }

            playerCombatant.MarkCurrentSwingHit();

            float multiplier = 1.0f;
            if (enemyCombatant.CurrentState == EnemyCombatState.Staggered)
            {
                multiplier *= cfg.staggerDamageMultiplier;
            }

            bool usedFirstHitBonus = false;
            if (firstHitBonusAvailable)
            {
                multiplier *= cfg.tier3FirstHitDamageMultiplier;
                firstHitBonusAvailable = false;
                usedFirstHitBonus = true;
            }

            int finalDamage = Mathf.Max(1, Mathf.RoundToInt(playerCombatant.CurrentAttackDamage * multiplier));
            enemyCombatant.ApplyDamage(finalDamage);

            PlayAudio(AudioCueType.HitConfirm);
            ResolveCombatVisual()?.TriggerHitFeedback(true, usedFirstHitBonus);
            ResolveCameraRig()?.TriggerShake(usedFirstHitBonus ? 0.16f : 0.09f, 0.14f);

            if (usedFirstHitBonus)
            {
                GameEvents.RaiseCombatBannerMessage(BannerFirstHitBuff);
            }

            if (enemyCombatant.IsDead)
            {
                IsCombatActive = false;
                ResolveCombatVisual()?.SetEnemyTelegraph(false, AttackSide.Center, false, 0f, false);
                GameEvents.RaiseCombatStateUpdated(GetSnapshot());
                NotifyCombatCompleted(true);
            }
        }

        private void ResolveEnemyStrikeHitbox(CombatConfigSO cfg)
        {
            if (enemyCombatant.CurrentState != EnemyCombatState.ActiveStrike ||
                enemyCombatant.HasHitCurrentStrike ||
                playerCombatant.IsDead)
            {
                return;
            }

            if (!CheckHitboxOverlap(
                enemyCombatant.Position,
                enemyCombatant.Forward,
                cfg.enemyAttackRange + 0.15f,
                playerCombatant.Position,
                playerCombatant.HurtboxCollider,
                playerCombatant.transform,
                0.20f))
            {
                return;
            }

            enemyCombatant.MarkCurrentStrikeHit();

            int rawDamage = enemyCombatant.GetCurrentStrikeDamage();
            playerCombatant.ReceiveHit(
                rawDamage,
                cfg.blockDamageMultiplier,
                out bool wasParried,
                out bool wasBlocked,
                out int _);

            if (wasParried)
            {
                enemyCombatant.ApplyStagger(cfg.staggerDuration);
                PlayAudio(AudioCueType.ParrySuccess);
                ResolveCombatVisual()?.TriggerHitFeedback(true, true);
                ResolveCameraRig()?.TriggerShake(0.14f, 0.16f);
                GameEvents.RaiseCombatBannerMessage(BannerParrySuccess);
                return;
            }

            if (wasBlocked)
            {
                PlayAudio(AudioCueType.BlockHit);
                ResolveCombatVisual()?.TriggerHitFeedback(false, false);
                ResolveCameraRig()?.TriggerShake(0.05f, 0.08f);
                GameEvents.RaiseCombatBannerMessage(BannerBlockHit);
            }
            else
            {
                PlayAudio(AudioCueType.HitConfirm);
                ResolveCombatVisual()?.TriggerHitFeedback(false, false);
                ResolveCameraRig()?.TriggerShake(0.15f, 0.15f);
            }

            if (playerCombatant.IsDead)
            {
                IsCombatActive = false;
                ResolveCombatVisual()?.SetEnemyTelegraph(false, AttackSide.Center, false, 0f, false);
                GameEvents.RaiseCombatStateUpdated(GetSnapshot());
                NotifyCombatCompleted(false);
            }
        }

        private bool CheckHitboxOverlap(
            Vector3 attackerPos,
            Vector3 attackerForward,
            float range,
            Vector3 targetPos,
            Collider targetHurtbox,
            Transform targetRoot,
            float minDot)
        {
            Vector3 flatForward = attackerForward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.0001f)
            {
                flatForward = Vector3.forward;
            }
            else
            {
                flatForward.Normalize();
            }

            Physics.SyncTransforms();

            Vector3 boxCenter = attackerPos + flatForward * (range * 0.5f) + Vector3.up * 0.9f;
            Vector3 halfExtents = new Vector3(0.65f, 0.85f, Mathf.Max(0.4f, range * 0.55f));
            Quaternion orientation = Quaternion.LookRotation(flatForward, Vector3.up);

            int hitCount = Physics.OverlapBoxNonAlloc(boxCenter, halfExtents, hitboxBuffer, orientation, combatHitMask);
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = hitboxBuffer[i];
                hitboxBuffer[i] = null;
                if (hit == null)
                {
                    continue;
                }

                if ((targetHurtbox != null && hit == targetHurtbox) ||
                    (targetRoot != null && hit.transform.IsChildOf(targetRoot)))
                {
                    return true;
                }
            }

            Vector3 toTarget = targetPos - attackerPos;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist <= range)
            {
                if (dist <= 0.35f)
                {
                    return true;
                }

                float dot = Vector3.Dot(flatForward, toTarget / dist);
                if (dot >= minDot)
                {
                    return true;
                }
            }

            return false;
        }

        private CombatConfigSO ResolveConfig()
        {
            if (combatConfig != null)
            {
                return combatConfig;
            }

            if (runtimeFallbackConfig == null)
            {
                runtimeFallbackConfig = ScriptableObject.CreateInstance<CombatConfigSO>();
                DefaultSampleNpcFactory.ApplyDefaultCombatTuning(runtimeFallbackConfig);
            }

            return runtimeFallbackConfig;
        }

        private ICombatVisualController ResolveCombatVisual()
        {
            if (combatVisual is Object unityObj && unityObj == null)
            {
                combatVisual = null;
            }

            if (combatVisual == null && combatVisualSource != null)
            {
                combatVisual = combatVisualSource as ICombatVisualController;
            }

            if (combatVisual == null)
            {
                ServiceRegistry.TryGet(out combatVisual);
            }

            return combatVisual;
        }

        private ICameraRigController ResolveCameraRig()
        {
            if (cameraRig is Object unityObj && unityObj == null)
            {
                cameraRig = null;
            }

            if (cameraRig == null && cameraRigSource != null)
            {
                cameraRig = cameraRigSource as ICameraRigController;
            }

            if (cameraRig == null)
            {
                ServiceRegistry.TryGet(out cameraRig);
            }

            return cameraRig;
        }

        private void ResolveSessionControllers()
        {
            if (townSessionController is Object townUnityObj && townUnityObj == null)
            {
                townSessionController = null;
            }

            if (legacySessionController is Object legacyUnityObj && legacyUnityObj == null)
            {
                legacySessionController = null;
            }

            if (sessionControllerSource != null)
            {
                if (townSessionController == null)
                {
                    townSessionController = sessionControllerSource as ITownSessionController;
                }

                if (legacySessionController == null)
                {
                    legacySessionController = sessionControllerSource as IGameSessionController;
                }

                return;
            }

            if (townSessionController == null)
            {
                ServiceRegistry.TryGet(out townSessionController);
            }

            if (legacySessionController == null)
            {
                ServiceRegistry.TryGet(out legacySessionController);
            }
        }

        private ITownSessionController ResolveTownSession()
        {
            ResolveSessionControllers();
            return townSessionController;
        }

        private IGameSessionController ResolveLegacySession()
        {
            ResolveSessionControllers();
            return legacySessionController;
        }

        private bool IsTownAlleyMode()
        {
            return ResolveTownSession() != null;
        }

        private void NotifyCombatCompleted(bool playerWon)
        {
            ITownSessionController townSession = ResolveTownSession();
            if (townSession != null)
            {
                townSession.CompleteAlleyCombat(playerWon);
                return;
            }

            ResolveLegacySession()?.CompleteBackroomCombat(playerWon);
        }

        private static void PlayAudio(AudioCueType cue)
        {
            if (ServiceRegistry.TryGet(out IAudioService audio))
            {
                audio.PlayCue(cue);
            }
        }
    }
}
