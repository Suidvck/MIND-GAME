using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Manages the player's Backroom 1v1 combat state: HP, movement within arena bounds,
    /// Light/Heavy attack frame phases, and Parry/Block timing windows.
    /// </summary>
    public sealed class PlayerCombatant : MonoBehaviour
    {
        public enum AttackPhase
        {
            Idle = 0,
            Startup = 1,
            Active = 2,
            Recovery = 3
        }

        [SerializeField] private Collider hurtboxCollider;

        private bool externalBlockHeld;
        private float parryWindowRemaining;
        private float tapBlockRemaining;

        private float phaseTimer;
        private float activeDuration;
        private float recoveryDuration;

        public int MaxHp { get; private set; } = 100;
        public int CurrentHp { get; private set; } = 100;
        public bool IsDead => CurrentHp <= 0;
        public bool IsBlocking => !IsDead && CurrentAttackPhase == AttackPhase.Idle && (externalBlockHeld || tapBlockRemaining > 0f);
        public bool IsParryWindowActive => IsBlocking && parryWindowRemaining > 0f;

        public CombatActionType ActiveAction { get; private set; } = CombatActionType.None;
        public AttackPhase CurrentAttackPhase { get; private set; } = AttackPhase.Idle;
        public bool HasHitCurrentSwing { get; private set; }
        public int CurrentAttackDamage { get; private set; }
        public float CurrentAttackRange { get; private set; }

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
        /// Wires the player's hurtbox collider reference from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(Collider hurtbox = null)
        {
            hurtboxCollider = hurtbox != null ? hurtbox : GetComponentInChildren<Collider>();
        }

        /// <summary>
        /// Resets HP, timers, and transform pose for a new Backroom combat encounter or restart.
        /// </summary>
        public void Initialize(int maxHp, Vector3 spawnPos, Quaternion spawnRot)
        {
            MaxHp = Mathf.Max(1, maxHp);
            CurrentHp = MaxHp;
            externalBlockHeld = false;
            parryWindowRemaining = 0f;
            tapBlockRemaining = 0f;
            ActiveAction = CombatActionType.None;
            CurrentAttackPhase = AttackPhase.Idle;
            HasHitCurrentSwing = false;
            CurrentAttackDamage = 0;
            CurrentAttackRange = 0f;
            phaseTimer = 0f;
            activeDuration = 0f;
            recoveryDuration = 0f;

            transform.SetPositionAndRotation(spawnPos, spawnRot);
        }

        /// <summary>
        /// Sets held block state; rising edge opens a fresh Parry timing window.
        /// </summary>
        public void SetBlockHeld(bool held, float parryWindowDuration)
        {
            if (IsDead)
            {
                externalBlockHeld = false;
                parryWindowRemaining = 0f;
                tapBlockRemaining = 0f;
                return;
            }

            if (held && !externalBlockHeld)
            {
                externalBlockHeld = true;
                tapBlockRemaining = 0f;
                if (CurrentAttackPhase == AttackPhase.Idle)
                {
                    parryWindowRemaining = Mathf.Max(0f, parryWindowDuration);
                }
            }
            else if (!held && externalBlockHeld)
            {
                externalBlockHeld = false;
                parryWindowRemaining = 0f;
            }
        }

        /// <summary>
        /// Triggers a timed parry/block tap (used for HUD button or discrete Parry action).
        /// </summary>
        public void TriggerParryTap(float parryWindowDuration)
        {
            if (IsDead || CurrentAttackPhase != AttackPhase.Idle)
            {
                return;
            }

            float duration = Mathf.Max(0.01f, parryWindowDuration);
            parryWindowRemaining = duration;
            tapBlockRemaining = duration;
        }

        /// <summary>
        /// Attempts to start a Light or Heavy attack when Idle and alive.
        /// </summary>
        public bool TryStartAttack(CombatActionType action, CombatConfigSO config)
        {
            if (IsDead || CurrentAttackPhase != AttackPhase.Idle)
            {
                return false;
            }

            if (action != CombatActionType.LightAttack && action != CombatActionType.HeavyAttack)
            {
                return false;
            }

            externalBlockHeld = false;
            parryWindowRemaining = 0f;
            tapBlockRemaining = 0f;

            float baseRange = config != null ? config.playerAttackRange : 2.35f;

            if (action == CombatActionType.LightAttack)
            {
                CurrentAttackDamage = config != null ? config.lightDamage : 16;
                phaseTimer = config != null ? config.lightStartup : 0.12f;
                activeDuration = config != null ? config.lightActive : 0.15f;
                recoveryDuration = config != null ? config.lightRecovery : 0.22f;
                CurrentAttackRange = baseRange;
            }
            else
            {
                CurrentAttackDamage = config != null ? config.heavyDamage : 32;
                phaseTimer = config != null ? config.heavyStartup : 0.34f;
                activeDuration = config != null ? config.heavyActive : 0.20f;
                recoveryDuration = config != null ? config.heavyRecovery : 0.42f;
                CurrentAttackRange = baseRange + 0.15f;
            }

            ActiveAction = action;
            CurrentAttackPhase = AttackPhase.Startup;
            HasHitCurrentSwing = false;
            return true;
        }

        /// <summary>
        /// Moves the player within Backroom or Back Alley bounds and auto-faces the enemy on the XZ plane.
        /// </summary>
        public void TickMovement(
            Vector2 moveInput,
            Vector3 enemyPosition,
            CombatConfigSO config,
            float deltaTime,
            bool useAlleyBounds = false)
        {
            if (IsDead || deltaTime <= 0f)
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
            float moveSpeed = config != null ? config.playerMoveSpeed : 5.5f;

            if (CurrentAttackPhase != AttackPhase.Idle || IsBlocking)
            {
                moveSpeed *= 0.45f;
            }

            Vector3 pos = transform.position;
            if (moveInput.sqrMagnitude > 0.0001f)
            {
                Vector2 normalized = moveInput.sqrMagnitude > 1f ? moveInput.normalized : moveInput;
                pos.x += normalized.x * moveSpeed * deltaTime;
                pos.z += normalized.y * moveSpeed * deltaTime;
            }

            pos.x = Mathf.Clamp(pos.x, minX, maxX);
            pos.z = Mathf.Clamp(pos.z, minZ, maxZ);
            transform.position = pos;

            Vector3 lookDir = enemyPosition - pos;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            }
        }

        /// <summary>
        /// Advances parry/block timers and attack state machine phases with zero allocations.
        /// </summary>
        public void TickTimers(float deltaTime)
        {
            if (deltaTime <= 0f || IsDead)
            {
                return;
            }

            if (parryWindowRemaining > 0f)
            {
                parryWindowRemaining = Mathf.Max(0f, parryWindowRemaining - deltaTime);
            }

            if (tapBlockRemaining > 0f)
            {
                tapBlockRemaining = Mathf.Max(0f, tapBlockRemaining - deltaTime);
            }

            if (CurrentAttackPhase == AttackPhase.Idle)
            {
                return;
            }

            phaseTimer -= deltaTime;
            if (phaseTimer > 0f)
            {
                return;
            }

            float overflow = -phaseTimer;
            switch (CurrentAttackPhase)
            {
                case AttackPhase.Startup:
                    CurrentAttackPhase = AttackPhase.Active;
                    phaseTimer = Mathf.Max(0.001f, activeDuration - overflow);
                    break;

                case AttackPhase.Active:
                    CurrentAttackPhase = AttackPhase.Recovery;
                    phaseTimer = Mathf.Max(0.001f, recoveryDuration - overflow);
                    break;

                case AttackPhase.Recovery:
                    CurrentAttackPhase = AttackPhase.Idle;
                    ActiveAction = CombatActionType.None;
                    HasHitCurrentSwing = false;
                    CurrentAttackDamage = 0;
                    CurrentAttackRange = 0f;
                    phaseTimer = 0f;
                    break;
            }
        }

        /// <summary>
        /// Marks the active swing as having connected so it hits at most once per swing.
        /// </summary>
        public void MarkCurrentSwingHit()
        {
            HasHitCurrentSwing = true;
        }

        /// <summary>
        /// Resolves incoming enemy strike damage against Parry, Block, or open hit.
        /// </summary>
        public void ReceiveHit(
            int rawDamage,
            float blockMultiplier,
            out bool wasParried,
            out bool wasBlocked,
            out int appliedDamage)
        {
            wasParried = false;
            wasBlocked = false;
            appliedDamage = 0;

            if (IsDead)
            {
                return;
            }

            if (IsParryWindowActive)
            {
                wasParried = true;
                parryWindowRemaining = 0f;
                tapBlockRemaining = 0f;
                return;
            }

            int safeDamage = Mathf.Max(1, rawDamage);
            if (IsBlocking)
            {
                wasBlocked = true;
                appliedDamage = Mathf.Max(1, Mathf.RoundToInt(safeDamage * Mathf.Clamp01(blockMultiplier)));
            }
            else
            {
                appliedDamage = safeDamage;
            }

            CurrentHp = Mathf.Max(0, CurrentHp - appliedDamage);
            if (IsDead)
            {
                externalBlockHeld = false;
                parryWindowRemaining = 0f;
                tapBlockRemaining = 0f;
                CurrentAttackPhase = AttackPhase.Idle;
                ActiveAction = CombatActionType.None;
            }
        }
    }
}
