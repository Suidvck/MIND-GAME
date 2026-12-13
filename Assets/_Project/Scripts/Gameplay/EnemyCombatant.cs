using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Controls the Backroom 1v1 enemy combatant AI loop:
    /// Approaching -> Telegraphing (extended by Tier 3 Mind-Read Buff) -> ActiveStrike -> Recovering / Staggered.
    /// </summary>
    public sealed class EnemyCombatant : MonoBehaviour
    {
        [SerializeField] private Collider hurtboxCollider;

        private bool hasTier3MindReadBuff;
        private float stateTimer;
        private bool? forcedHeavyOverride;

        public NpcProfileData Profile { get; private set; }
        public int MaxHp { get; private set; } = 100;
        public int CurrentHp { get; private set; } = 100;
        public bool IsDead => CurrentHp <= 0 || CurrentState == EnemyCombatState.Defeated;

        public EnemyCombatState CurrentState { get; private set; } = EnemyCombatState.Idle;
        public AttackSide CurrentAttackSide { get; private set; } = AttackSide.Right;
        public bool IsHeavyAttack { get; private set; }
        public float TelegraphProgress { get; private set; }
        public float CurrentTelegraphDuration { get; private set; }
        public bool HasHitCurrentStrike { get; private set; }

        public Collider HurtboxCollider => hurtboxCollider;
        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;

        private void Awake()
        {
            if (hurtboxCollider == null)
            {
                hurtboxCollider = GetComponentInChildren<Collider>();
            }
        }

        /// <summary>
        /// Wires the enemy's hurtbox collider reference from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(Collider hurtbox = null)
        {
            hurtboxCollider = hurtbox != null ? hurtbox : GetComponentInChildren<Collider>();
        }

        /// <summary>
        /// Initializes enemy combat stats, Tier 3 Mind-Read buff flag, and starting spawn pose.
        /// </summary>
        public void Initialize(NpcProfileData profile, Vector3 spawnPos, Quaternion spawnRot, bool hasTier3Buff)
        {
            Profile = profile != null ? profile.Clone() : DefaultSampleNpcFactory.CreateSpyViktor();
            MaxHp = Mathf.Max(1, Profile.maxHp);
            CurrentHp = MaxHp;
            hasTier3MindReadBuff = hasTier3Buff;
            forcedHeavyOverride = null;

            CurrentState = EnemyCombatState.Approaching;
            CurrentAttackSide = Profile.primaryAttackSide;
            IsHeavyAttack = false;
            TelegraphProgress = 0f;
            CurrentTelegraphDuration = 0f;
            HasHitCurrentStrike = false;
            stateTimer = 0f;

            transform.SetPositionAndRotation(spawnPos, spawnRot);
        }

        /// <summary>
        /// Optionally forces light or heavy attack selection for deterministic tests.
        /// </summary>
        public void SetForcedHeavyOverride(bool? forcedHeavy)
        {
            forcedHeavyOverride = forcedHeavy;
        }

        /// <summary>
        /// Advances enemy movement, telegraph wind-up, active lunge, recovery, and stagger state.
        /// </summary>
        public void TickAI(
            Vector3 playerPosition,
            CombatConfigSO config,
            float deltaTime,
            out bool enteredTelegraph,
            out bool enteredActiveStrike,
            bool useAlleyBounds = false)
        {
            enteredTelegraph = false;
            enteredActiveStrike = false;

            if (deltaTime <= 0f || IsDead || CurrentState == EnemyCombatState.Idle)
            {
                return;
            }

            bool v3Alley = useAlleyBounds && WorldLayoutState.LondonV3Active;
            float minX = v3Alley
                ? 18.5f
                : (useAlleyBounds
                    ? (config != null ? config.alleyArenaMinX : 14.0f)
                    : (config != null ? config.arenaMinX : 8.0f));
            float maxX = v3Alley
                ? 26.8f
                : (useAlleyBounds
                    ? (config != null ? config.alleyArenaMaxX : 24.0f)
                    : (config != null ? config.arenaMaxX : 18.0f));
            float minZ = v3Alley
                ? -0.2f
                : (useAlleyBounds
                    ? (config != null ? config.alleyArenaMinZ : -4.2f)
                    : (config != null ? config.arenaMinZ : -4.0f));
            float maxZ = v3Alley
                ? 5.8f
                : (useAlleyBounds
                    ? (config != null ? config.alleyArenaMaxZ : 4.2f)
                    : (config != null ? config.arenaMaxZ : 4.0f));
            float moveSpeed = config != null ? config.enemyMoveSpeed : 3.2f;
            float attackRange = config != null ? config.enemyAttackRange : 2.20f;
            float baseTelegraph = config != null ? config.enemyBaseTelegraphDuration : 0.55f;
            float tier3Bonus = config != null ? config.tier3BonusTelegraphDuration : 0.45f;
            float activeDuration = config != null ? config.enemyActiveDuration : 0.18f;
            float recoveryDuration = config != null ? config.enemyRecoveryDuration : 0.70f;
            float heavyChance = config != null ? config.enemyHeavyChance : 0.35f;

            if (CurrentState != EnemyCombatState.Staggered)
            {
                FaceTargetXZ(playerPosition);
            }

            switch (CurrentState)
            {
                case EnemyCombatState.Approaching:
                {
                    Vector3 pos = transform.position;
                    Vector3 toPlayer = playerPosition - pos;
                    toPlayer.y = 0f;
                    float dist = toPlayer.magnitude;

                    if (dist <= attackRange)
                    {
                        EnterTelegraph(baseTelegraph, tier3Bonus, heavyChance);
                        enteredTelegraph = true;
                        break;
                    }

                    Vector3 next = Vector3.MoveTowards(pos, new Vector3(playerPosition.x, pos.y, playerPosition.z), moveSpeed * deltaTime);
                    next.x = Mathf.Clamp(next.x, minX, maxX);
                    next.z = Mathf.Clamp(next.z, minZ, maxZ);
                    transform.position = next;

                    Vector3 postDir = playerPosition - next;
                    postDir.y = 0f;
                    if (postDir.magnitude <= attackRange)
                    {
                        EnterTelegraph(baseTelegraph, tier3Bonus, heavyChance);
                        enteredTelegraph = true;
                    }

                    break;
                }

                case EnemyCombatState.Telegraphing:
                {
                    stateTimer += deltaTime;
                    float safeDuration = Mathf.Max(0.05f, CurrentTelegraphDuration);
                    TelegraphProgress = Mathf.Clamp01(stateTimer / safeDuration);

                    if (stateTimer >= safeDuration)
                    {
                        CurrentState = EnemyCombatState.ActiveStrike;
                        stateTimer = activeDuration;
                        TelegraphProgress = 1f;
                        HasHitCurrentStrike = false;
                        enteredActiveStrike = true;
                    }

                    break;
                }

                case EnemyCombatState.ActiveStrike:
                {
                    Vector3 pos = transform.position;
                    Vector3 toPlayer = playerPosition - pos;
                    toPlayer.y = 0f;
                    float dist = toPlayer.magnitude;
                    if (dist > 1.15f)
                    {
                        Vector3 lunge = pos + (toPlayer / dist) * (moveSpeed * 1.1f * deltaTime);
                        lunge.x = Mathf.Clamp(lunge.x, minX, maxX);
                        lunge.z = Mathf.Clamp(lunge.z, minZ, maxZ);
                        transform.position = lunge;
                    }

                    stateTimer -= deltaTime;
                    if (stateTimer <= 0f)
                    {
                        CurrentState = EnemyCombatState.Recovering;
                        stateTimer = recoveryDuration;
                        TelegraphProgress = 0f;
                    }

                    break;
                }

                case EnemyCombatState.Recovering:
                {
                    stateTimer -= deltaTime;
                    if (stateTimer <= 0f)
                    {
                        CurrentState = EnemyCombatState.Approaching;
                        stateTimer = 0f;
                    }

                    break;
                }

                case EnemyCombatState.Staggered:
                {
                    stateTimer -= deltaTime;
                    if (stateTimer <= 0f)
                    {
                        CurrentState = EnemyCombatState.Approaching;
                        stateTimer = 0f;
                    }

                    break;
                }
            }
        }

        /// <summary>
        /// Places the enemy into Staggered state after a Perfect Parry and cancels the active strike.
        /// </summary>
        public void ApplyStagger(float duration)
        {
            if (IsDead)
            {
                return;
            }

            CurrentState = EnemyCombatState.Staggered;
            stateTimer = Mathf.Max(0.1f, duration);
            TelegraphProgress = 0f;
            HasHitCurrentStrike = true;
        }

        /// <summary>
        /// Marks the active enemy strike as resolved so it hits at most once.
        /// </summary>
        public void MarkCurrentStrikeHit()
        {
            HasHitCurrentStrike = true;
        }

        /// <summary>
        /// Returns Light or Heavy damage for the current strike based on Profile.
        /// </summary>
        public int GetCurrentStrikeDamage()
        {
            if (Profile == null)
            {
                return IsHeavyAttack ? 24 : 12;
            }

            return IsHeavyAttack ? Profile.heavyDamage : Profile.lightDamage;
        }

        /// <summary>
        /// Applies damage to the enemy and transitions to Defeated if HP drops to 0.
        /// </summary>
        public void ApplyDamage(int amount)
        {
            if (IsDead)
            {
                return;
            }

            CurrentHp = Mathf.Max(0, CurrentHp - Mathf.Max(0, amount));
            if (CurrentHp <= 0)
            {
                CurrentState = EnemyCombatState.Defeated;
                TelegraphProgress = 0f;
                HasHitCurrentStrike = true;
            }
        }

        private void EnterTelegraph(float baseDuration, float tier3Bonus, float heavyChance)
        {
            CurrentState = EnemyCombatState.Telegraphing;
            CurrentTelegraphDuration = baseDuration + (hasTier3MindReadBuff ? tier3Bonus : 0f);
            CurrentAttackSide = Profile != null ? Profile.primaryAttackSide : AttackSide.Right;
            IsHeavyAttack = forcedHeavyOverride.HasValue
                ? forcedHeavyOverride.Value
                : UnityEngine.Random.value < heavyChance;
            stateTimer = 0f;
            TelegraphProgress = 0f;
            HasHitCurrentStrike = false;
        }

        private void FaceTargetXZ(Vector3 targetPos)
        {
            Vector3 lookDir = targetPos - transform.position;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            }
        }
    }
}
