using UnityEngine;

namespace MindGame.Core
{
    [CreateAssetMenu(fileName = "CombatConfig", menuName = "MindGame/Combat Config", order = 3)]
    public sealed class CombatConfigSO : ScriptableObject
    {
        [Header("Backroom Arena Bounds")]
        public float arenaMinX = 8.0f;
        public float arenaMaxX = 18.0f;
        public float arenaMinZ = -4.0f;
        public float arenaMaxZ = 4.0f;

        [Header("Player Combatant")]
        public int playerMaxHp = 100;
        public float playerMoveSpeed = 5.5f;
        public float playerAttackRange = 2.35f;

        [Header("Player Attacks")]
        public int lightDamage = 16;
        public float lightStartup = 0.12f;
        public float lightActive = 0.15f;
        public float lightRecovery = 0.22f;
        public int heavyDamage = 32;
        public float heavyStartup = 0.34f;
        public float heavyActive = 0.20f;
        public float heavyRecovery = 0.42f;

        [Header("Parry & Block")]
        public float parryWindow = 0.28f;
        public float blockDamageMultiplier = 0.25f;
        public float staggerDuration = 1.60f;
        public float staggerDamageMultiplier = 1.50f;

        [Header("Enemy AI & Telegraph")]
        public float enemyMoveSpeed = 3.2f;
        public float enemyAttackRange = 2.20f;
        public float enemyBaseTelegraphDuration = 0.55f;
        public float enemyActiveDuration = 0.18f;
        public float enemyRecoveryDuration = 0.70f;
        [Range(0f, 1f)]
        public float enemyHeavyChance = 0.35f;

        [Header("Tier 3 Mind-Read Combat Buff")]
        public float tier3BonusTelegraphDuration = 0.45f;
        public float tier3FirstHitDamageMultiplier = 2.0f;

        [Header("Back Alley Arena Bounds (Semi-Open-World Town)")]
        public float alleyArenaMinX = 14.0f;
        public float alleyArenaMaxX = 24.0f;
        public float alleyArenaMinZ = -4.2f;
        public float alleyArenaMaxZ = 4.2f;
        public Vector3 alleyPlayerSpawn = new Vector3(16.2f, 0.0f, 0.0f);
        public Vector3 alleyEnemySpawn = new Vector3(21.2f, 0.0f, 0.0f);
    }
}
