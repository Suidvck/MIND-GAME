using MindGame.Core;
using UnityEngine;

namespace MindGame.World
{
    /// <summary>
    /// Renders the Backroom 1v1 combat placeholders (Player weapon/shield, Enemy weapon, directional
    /// Telegraph indicator with 2x Cyan/Yellow Mind-Read boost, hit flashes, and parry stagger wobble).
    /// Strictly zero GC allocations in Update(), UpdateCombatants(), and SetEnemyTelegraph().
    /// </summary>
    public sealed class CombatVisualRig : MonoBehaviour, ICombatVisualController
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Color DefaultPlayerColor = new Color(0.149f, 0.271f, 0.369f, 1f);
        private static readonly Color DefaultEnemyColor = new Color(0.353f, 0.176f, 0.196f, 1f);
        private static readonly Color BoostedCyanColor = new Color(0.0f, 0.96f, 1.0f, 1f);
        private static readonly Color BoostedYellowColor = new Color(1.0f, 0.92f, 0.05f, 1f);
        private static readonly Color NormalTelegraphStartColor = new Color(1.0f, 0.35f, 0.12f, 1f);
        private static readonly Color NormalTelegraphEndColor = new Color(1.0f, 0.12f, 0.08f, 1f);
        private static readonly Color EnemyHitFlashColor = new Color(1.0f, 0.95f, 0.85f, 1f);
        private static readonly Color EnemyParryFlashColor = new Color(0.15f, 0.95f, 1.0f, 1f);
        private static readonly Color PlayerHitFlashColor = new Color(1.0f, 0.2f, 0.18f, 1f);

        private static readonly Vector3 TelegraphPosLeft = new Vector3(-0.90f, 1.35f, 0.55f);
        private static readonly Vector3 TelegraphPosRight = new Vector3(0.90f, 1.35f, 0.55f);
        private static readonly Vector3 TelegraphPosCenter = new Vector3(0.0f, 2.05f, 0.55f);

        private static readonly Vector3 EnemyWeaponPosLeft = new Vector3(-0.44f, 1.05f, 0.22f);
        private static readonly Vector3 EnemyWeaponPosRight = new Vector3(0.44f, 1.05f, 0.22f);
        private static readonly Vector3 EnemyWeaponPosCenter = new Vector3(0.0f, 1.35f, 0.35f);

        private static readonly Quaternion PlayerLightSwingRot = Quaternion.Euler(55f, -20f, 0f);
        private static readonly Quaternion PlayerHeavySwingRot = Quaternion.Euler(78f, -40f, -15f);
        private static readonly Quaternion PlayerShieldBlockRot = Quaternion.Euler(0f, 90f, 0f);
        private static readonly Vector3 PlayerShieldBlockLocalPos = new Vector3(0.0f, 1.12f, 0.56f);

        private static readonly Quaternion EnemyWindupLeftRot = Quaternion.Euler(-25f, -45f, 35f);
        private static readonly Quaternion EnemyWindupRightRot = Quaternion.Euler(-25f, 45f, -35f);
        private static readonly Quaternion EnemyWindupCenterRot = Quaternion.Euler(-55f, 0f, 0f);

        [Header("Player Visual References")]
        [SerializeField] private Transform playerVisualRoot;
        [SerializeField] private Transform playerMeshRoot;
        [SerializeField] private Renderer playerBodyRenderer;
        [SerializeField] private Transform playerWeaponPivot;
        [SerializeField] private Transform playerShieldPivot;
        [SerializeField] private Renderer playerShieldRenderer;

        [Header("Enemy Visual References")]
        [SerializeField] private Transform enemyVisualRoot;
        [SerializeField] private Transform enemyMeshRoot;
        [SerializeField] private Renderer enemyBodyRenderer;
        [SerializeField] private Transform enemyWeaponPivot;

        [Header("Telegraph Visual References")]
        [SerializeField] private Transform telegraphRoot;
        [SerializeField] private Renderer[] telegraphRenderers;

        [Header("Materials")]
        [SerializeField] private Material shieldIdleMaterial;
        [SerializeField] private Material shieldBlockMaterial;
        [SerializeField] private Material telegraphNormalMaterial;
        [SerializeField] private Material telegraphBoostedMaterial;

        [Header("Feedback Tuning")]
        [SerializeField] private float hitFlashDuration = 0.22f;
        [SerializeField] private float staggerWobbleDuration = 1.40f;
        [SerializeField] private float recoilDuration = 0.18f;
        [SerializeField] private float telegraphFlashFrequency = 14f;
        [SerializeField] private float boostedScaleMultiplier = 2.0f;

        private MaterialPropertyBlock playerPropertyBlock;
        private MaterialPropertyBlock enemyPropertyBlock;
        private MaterialPropertyBlock telegraphPropertyBlock;

        private Color playerBaseColor = DefaultPlayerColor;
        private Color enemyBaseColor = DefaultEnemyColor;

        private Vector3 playerWeaponDefaultPos;
        private Quaternion playerWeaponDefaultRot = Quaternion.identity;
        private Vector3 playerShieldDefaultPos;
        private Quaternion playerShieldDefaultRot = Quaternion.identity;
        private Vector3 enemyWeaponDefaultPos = EnemyWeaponPosRight;
        private Quaternion enemyWeaponDefaultRot = Quaternion.identity;
        private bool defaultPosesCached;

        private bool cachedPlayerBlocking;
        private CombatActionType cachedPlayerAction = CombatActionType.None;
        private bool cachedTelegraphActive;
        private bool cachedTelegraphBoosted;

        private float playerHitFlashTimer;
        private float enemyHitFlashTimer;
        private float playerRecoilTimer;
        private float enemyRecoilTimer;
        private float enemyStaggerWobbleTimer;

        private bool playerFlashDirty;
        private bool enemyFlashDirty;
        private bool playerPoseDirty;
        private bool enemyPoseDirty;

        private Color playerFlashColor = PlayerHitFlashColor;
        private Color enemyFlashColor = EnemyHitFlashColor;

        public bool IsTelegraphActive => cachedTelegraphActive;
        public bool IsTelegraphBoosted => cachedTelegraphBoosted;
        public Vector3 CurrentTelegraphScale => telegraphRoot != null ? telegraphRoot.localScale : Vector3.zero;
        public bool IsEnemyStaggerWobbling => enemyStaggerWobbleTimer > 0f;

        private void Awake()
        {
            ServiceRegistry.Register<ICombatVisualController>(this);
            EnsurePropertyBlocks();
            CacheDefaultPoses();
            ResetVisuals();
        }

        private void OnDestroy()
        {
            ServiceRegistry.Unregister<ICombatVisualController>(this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (playerHitFlashTimer > 0f)
            {
                playerHitFlashTimer = Mathf.Max(0f, playerHitFlashTimer - dt);
                float t = playerHitFlashTimer / Mathf.Max(0.01f, hitFlashDuration);
                ApplyRendererColor(
                    playerBodyRenderer,
                    playerPropertyBlock,
                    Color.Lerp(playerBaseColor, playerFlashColor, t * 0.78f),
                    playerFlashColor * (t * 1.5f));
            }
            else if (playerFlashDirty)
            {
                ApplyRendererColor(playerBodyRenderer, playerPropertyBlock, playerBaseColor, Color.black);
                playerFlashDirty = false;
            }

            if (enemyHitFlashTimer > 0f)
            {
                enemyHitFlashTimer = Mathf.Max(0f, enemyHitFlashTimer - dt);
                float t = enemyHitFlashTimer / Mathf.Max(0.01f, hitFlashDuration);
                ApplyRendererColor(
                    enemyBodyRenderer,
                    enemyPropertyBlock,
                    Color.Lerp(enemyBaseColor, enemyFlashColor, t * 0.78f),
                    enemyFlashColor * (t * 1.5f));
            }
            else if (enemyFlashDirty)
            {
                ApplyRendererColor(enemyBodyRenderer, enemyPropertyBlock, enemyBaseColor, Color.black);
                enemyFlashDirty = false;
            }

            if (playerMeshRoot != null)
            {
                if (playerRecoilTimer > 0f)
                {
                    playerRecoilTimer = Mathf.Max(0f, playerRecoilTimer - dt);
                    float norm = playerRecoilTimer / Mathf.Max(0.01f, recoilDuration);
                    playerMeshRoot.localRotation = Quaternion.Euler(-10f * norm, 0f, 0f);
                    playerMeshRoot.localPosition = new Vector3(0f, 0f, -0.07f * norm);
                    playerPoseDirty = true;
                }
                else if (playerPoseDirty)
                {
                    playerMeshRoot.localPosition = Vector3.zero;
                    playerMeshRoot.localRotation = Quaternion.identity;
                    playerPoseDirty = false;
                }
            }

            if (enemyMeshRoot != null)
            {
                if (enemyStaggerWobbleTimer > 0f)
                {
                    enemyStaggerWobbleTimer = Mathf.Max(0f, enemyStaggerWobbleTimer - dt);
                    float safeDuration = Mathf.Max(0.01f, staggerWobbleDuration);
                    float norm = enemyStaggerWobbleTimer / safeDuration;
                    float elapsed = safeDuration - enemyStaggerWobbleTimer;
                    float wobbleWave = Mathf.Sin(elapsed * 26f);

                    enemyMeshRoot.localRotation = Quaternion.Euler(-12f * norm, 0f, wobbleWave * 18f * norm);
                    enemyMeshRoot.localPosition = new Vector3(wobbleWave * 0.08f * norm, 0f, -0.10f * norm);
                    enemyPoseDirty = true;
                }
                else if (enemyRecoilTimer > 0f)
                {
                    enemyRecoilTimer = Mathf.Max(0f, enemyRecoilTimer - dt);
                    float norm = enemyRecoilTimer / Mathf.Max(0.01f, recoilDuration);
                    enemyMeshRoot.localRotation = Quaternion.Euler(-10f * norm, 0f, 0f);
                    enemyMeshRoot.localPosition = new Vector3(0f, 0f, -0.08f * norm);
                    enemyPoseDirty = true;
                }
                else if (enemyPoseDirty)
                {
                    enemyMeshRoot.localPosition = Vector3.zero;
                    enemyMeshRoot.localRotation = Quaternion.identity;
                    enemyPoseDirty = false;
                }
            }
        }

        /// <summary>
        /// Wires all Backroom combatant visual pivots, renderers, and materials from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            Transform playerRoot,
            Transform playerMesh,
            Renderer playerBody,
            Transform playerWeapon,
            Transform playerShield,
            Renderer shieldRenderer,
            Transform enemyRoot,
            Transform enemyMesh,
            Renderer enemyBody,
            Transform enemyWeapon,
            Transform telegraphContainer,
            Renderer[] telegraphMeshRenderers,
            Material shieldIdleMat,
            Material shieldBlockMat,
            Material normalTelegraphMat,
            Material boostedTelegraphMat)
        {
            playerVisualRoot = playerRoot;
            playerMeshRoot = playerMesh;
            playerBodyRenderer = playerBody;
            playerWeaponPivot = playerWeapon;
            playerShieldPivot = playerShield;
            playerShieldRenderer = shieldRenderer;
            enemyVisualRoot = enemyRoot;
            enemyMeshRoot = enemyMesh;
            enemyBodyRenderer = enemyBody;
            enemyWeaponPivot = enemyWeapon;
            telegraphRoot = telegraphContainer;
            telegraphRenderers = telegraphMeshRenderers;
            shieldIdleMaterial = shieldIdleMat;
            shieldBlockMaterial = shieldBlockMat;
            telegraphNormalMaterial = normalTelegraphMat;
            telegraphBoostedMaterial = boostedTelegraphMat;

            EnsurePropertyBlocks();
            defaultPosesCached = false;
            CacheDefaultPoses();
            ResetVisuals();
            ServiceRegistry.Register<ICombatVisualController>(this);
        }

        /// <summary>
        /// Configures enemy placeholder coat color and weapon mount side from the NPC profile.
        /// </summary>
        public void ConfigureEnemyAppearance(NpcProfileData profile)
        {
            enemyBaseColor = profile != null ? profile.placeholderCoatColor : DefaultEnemyColor;
            ApplyRendererColor(enemyBodyRenderer, enemyPropertyBlock, enemyBaseColor, Color.black);

            if (enemyWeaponPivot != null)
            {
                AttackSide side = profile != null ? profile.primaryAttackSide : AttackSide.Right;
                enemyWeaponPivot.localPosition = GetEnemyWeaponPosition(side);
                enemyWeaponPivot.localRotation = enemyWeaponDefaultRot;
            }
        }

        /// <summary>
        /// Synchronizes player/enemy visual transforms, shield block pose, and attack swing poses with zero GC.
        /// </summary>
        public void UpdateCombatants(
            Vector3 playerPos,
            Vector3 playerForward,
            Vector3 enemyPos,
            Vector3 enemyForward,
            bool playerBlocking,
            CombatActionType playerAction)
        {
            if (playerVisualRoot != null)
            {
                if (!playerVisualRoot.gameObject.activeSelf)
                {
                    playerVisualRoot.gameObject.SetActive(true);
                }

                playerVisualRoot.SetPositionAndRotation(playerPos, FlatLookRotation(playerForward, Vector3.right));
            }

            if (enemyVisualRoot != null)
            {
                if (!enemyVisualRoot.gameObject.activeSelf)
                {
                    enemyVisualRoot.gameObject.SetActive(true);
                }

                enemyVisualRoot.SetPositionAndRotation(enemyPos, FlatLookRotation(enemyForward, Vector3.left));
            }

            // Auto-draw weapons & shield visibly during combat
            SetTransformActiveIfChanged(playerWeaponPivot, true);
            SetTransformActiveIfChanged(playerShieldPivot, true);
            SetTransformActiveIfChanged(enemyWeaponPivot, true);

            if (playerBlocking != cachedPlayerBlocking)
            {
                cachedPlayerBlocking = playerBlocking;
                ApplyShieldVisualState(playerBlocking);
            }

            if (playerAction != cachedPlayerAction)
            {
                cachedPlayerAction = playerAction;
                ApplyPlayerWeaponPose(playerAction);
            }
        }

        /// <summary>
        /// Displays or hides the enemy directional telegraph cube/diamond, doubling scale and flashing
        /// bright cyan/yellow when boostedByMindRead is true. Zero GC allocations.
        /// </summary>
        public void SetEnemyTelegraph(
            bool active,
            AttackSide side,
            bool boostedByMindRead,
            float progress,
            bool isHeavy)
        {
            if (telegraphRoot == null)
            {
                return;
            }

            if (active != cachedTelegraphActive || telegraphRoot.gameObject.activeSelf != active)
            {
                telegraphRoot.gameObject.SetActive(active);
            }

            cachedTelegraphActive = active;
            cachedTelegraphBoosted = active && boostedByMindRead;

            if (!active)
            {
                if (enemyWeaponPivot != null)
                {
                    enemyWeaponPivot.localRotation = enemyWeaponDefaultRot;
                }
                return;
            }

            Vector3 telegraphPos;
            Quaternion weaponWindupRot;
            switch (side)
            {
                case AttackSide.Left:
                    telegraphPos = TelegraphPosLeft;
                    weaponWindupRot = EnemyWindupLeftRot;
                    break;
                case AttackSide.Right:
                    telegraphPos = TelegraphPosRight;
                    weaponWindupRot = EnemyWindupRightRot;
                    break;
                default:
                    telegraphPos = TelegraphPosCenter;
                    weaponWindupRot = EnemyWindupCenterRot;
                    break;
            }

            telegraphRoot.localPosition = telegraphPos;

            if (enemyWeaponPivot != null)
            {
                enemyWeaponPivot.localRotation = weaponWindupRot;
            }

            float heavyFactor = isHeavy ? 1.2f : 1.0f;
            float boostFactor = boostedByMindRead ? boostedScaleMultiplier : 1.0f;
            float pulse = 1.0f + 0.08f * Mathf.Sin(progress * Mathf.PI * 4f);
            float uniformScale = heavyFactor * boostFactor * pulse;
            telegraphRoot.localScale = new Vector3(uniformScale, uniformScale, uniformScale);

            Material targetMat = boostedByMindRead ? telegraphBoostedMaterial : telegraphNormalMaterial;
            EnsurePropertyBlocks();

            Color telegraphColor;
            Color telegraphEmission;
            if (boostedByMindRead)
            {
                float flash = 0.5f + 0.5f * Mathf.Sin(Time.time * telegraphFlashFrequency + progress * 10f);
                telegraphColor = Color.Lerp(BoostedCyanColor, BoostedYellowColor, flash);
                telegraphEmission = telegraphColor * 2.4f;
            }
            else
            {
                telegraphColor = Color.Lerp(NormalTelegraphStartColor, NormalTelegraphEndColor, Mathf.Clamp01(progress));
                telegraphEmission = telegraphColor * (1.3f + 0.9f * Mathf.Clamp01(progress));
            }

            telegraphPropertyBlock.SetColor(BaseColorId, telegraphColor);
            telegraphPropertyBlock.SetColor(EmissionColorId, telegraphEmission);

            if (telegraphRenderers != null)
            {
                for (int i = 0; i < telegraphRenderers.Length; i++)
                {
                    Renderer rend = telegraphRenderers[i];
                    if (rend == null)
                    {
                        continue;
                    }

                    if (targetMat != null && rend.sharedMaterial != targetMat)
                    {
                        rend.sharedMaterial = targetMat;
                    }

                    rend.SetPropertyBlock(telegraphPropertyBlock);
                }
            }
        }

        /// <summary>
        /// Triggers hit flash, recoil tilt, or parry stagger wobble on the targeted combatant.
        /// </summary>
        public void TriggerHitFeedback(bool targetIsEnemy, bool wasParryOrStagger)
        {
            EnsurePropertyBlocks();

            if (targetIsEnemy)
            {
                enemyHitFlashTimer = hitFlashDuration;
                enemyFlashColor = wasParryOrStagger ? EnemyParryFlashColor : EnemyHitFlashColor;
                enemyFlashDirty = true;
                ApplyRendererColor(
                    enemyBodyRenderer,
                    enemyPropertyBlock,
                    Color.Lerp(enemyBaseColor, enemyFlashColor, 0.78f),
                    enemyFlashColor * 1.5f);

                if (wasParryOrStagger)
                {
                    enemyStaggerWobbleTimer = staggerWobbleDuration;
                }
                else
                {
                    enemyRecoilTimer = recoilDuration;
                }

                return;
            }

            playerHitFlashTimer = hitFlashDuration;
            playerFlashColor = PlayerHitFlashColor;
            playerFlashDirty = true;
            playerRecoilTimer = recoilDuration;
            ApplyRendererColor(
                playerBodyRenderer,
                playerPropertyBlock,
                Color.Lerp(playerBaseColor, playerFlashColor, 0.78f),
                playerFlashColor * 1.5f);
        }

        /// <summary>
        /// Resets all combat visual states, hit flashes, telegraph indicators, and mesh root poses.
        /// </summary>
        public void ResetVisuals()
        {
            EnsurePropertyBlocks();
            CacheDefaultPoses();

            playerHitFlashTimer = 0f;
            enemyHitFlashTimer = 0f;
            playerRecoilTimer = 0f;
            enemyRecoilTimer = 0f;
            enemyStaggerWobbleTimer = 0f;
            playerFlashDirty = false;
            enemyFlashDirty = false;
            playerPoseDirty = false;
            enemyPoseDirty = false;

            cachedPlayerBlocking = false;
            cachedPlayerAction = CombatActionType.None;
            cachedTelegraphActive = false;
            cachedTelegraphBoosted = false;

            if (telegraphRoot != null)
            {
                telegraphRoot.localScale = Vector3.one;
                telegraphRoot.gameObject.SetActive(false);
            }

            if (playerMeshRoot != null)
            {
                playerMeshRoot.localPosition = Vector3.zero;
                playerMeshRoot.localRotation = Quaternion.identity;
            }

            if (enemyMeshRoot != null)
            {
                enemyMeshRoot.localPosition = Vector3.zero;
                enemyMeshRoot.localRotation = Quaternion.identity;
            }

            if (playerWeaponPivot != null && defaultPosesCached)
            {
                playerWeaponPivot.localPosition = playerWeaponDefaultPos;
                playerWeaponPivot.localRotation = playerWeaponDefaultRot;
            }

            if (playerShieldPivot != null && defaultPosesCached)
            {
                playerShieldPivot.localPosition = playerShieldDefaultPos;
                playerShieldPivot.localRotation = playerShieldDefaultRot;
            }

            if (enemyWeaponPivot != null && defaultPosesCached)
            {
                enemyWeaponPivot.localPosition = enemyWeaponDefaultPos;
                enemyWeaponPivot.localRotation = enemyWeaponDefaultRot;
            }

            if (playerShieldRenderer != null && shieldIdleMaterial != null && playerShieldRenderer.sharedMaterial != shieldIdleMaterial)
            {
                playerShieldRenderer.sharedMaterial = shieldIdleMaterial;
            }

            // Stow weapons & hide combatant rigs when outside active combat
            SetTransformActiveIfChanged(playerWeaponPivot, false);
            SetTransformActiveIfChanged(playerShieldPivot, false);
            SetTransformActiveIfChanged(enemyWeaponPivot, false);
            SetTransformActiveIfChanged(playerVisualRoot, false);
            SetTransformActiveIfChanged(enemyVisualRoot, false);

            ApplyRendererColor(playerBodyRenderer, playerPropertyBlock, playerBaseColor, Color.black);
            ApplyRendererColor(enemyBodyRenderer, enemyPropertyBlock, enemyBaseColor, Color.black);
        }

        private static void SetTransformActiveIfChanged(Transform target, bool active)
        {
            if (target != null && target.gameObject.activeSelf != active)
            {
                target.gameObject.SetActive(active);
            }
        }

        private void ApplyShieldVisualState(bool blocking)
        {
            if (playerShieldPivot != null && defaultPosesCached)
            {
                if (blocking)
                {
                    playerShieldPivot.localPosition = PlayerShieldBlockLocalPos;
                    playerShieldPivot.localRotation = PlayerShieldBlockRot;
                }
                else
                {
                    playerShieldPivot.localPosition = playerShieldDefaultPos;
                    playerShieldPivot.localRotation = playerShieldDefaultRot;
                }
            }

            if (playerShieldRenderer != null)
            {
                Material mat = blocking ? shieldBlockMaterial : shieldIdleMaterial;
                if (mat != null && playerShieldRenderer.sharedMaterial != mat)
                {
                    playerShieldRenderer.sharedMaterial = mat;
                }
            }
        }

        private void ApplyPlayerWeaponPose(CombatActionType action)
        {
            if (playerWeaponPivot == null || !defaultPosesCached)
            {
                return;
            }

            switch (action)
            {
                case CombatActionType.LightAttack:
                    playerWeaponPivot.localPosition = playerWeaponDefaultPos + new Vector3(-0.08f, 0.04f, 0.24f);
                    playerWeaponPivot.localRotation = PlayerLightSwingRot;
                    break;

                case CombatActionType.HeavyAttack:
                    playerWeaponPivot.localPosition = playerWeaponDefaultPos + new Vector3(-0.14f, 0.08f, 0.34f);
                    playerWeaponPivot.localRotation = PlayerHeavySwingRot;
                    break;

                default:
                    playerWeaponPivot.localPosition = playerWeaponDefaultPos;
                    playerWeaponPivot.localRotation = playerWeaponDefaultRot;
                    break;
            }
        }

        private void CacheDefaultPoses()
        {
            if (defaultPosesCached)
            {
                return;
            }

            if (playerWeaponPivot != null)
            {
                playerWeaponDefaultPos = playerWeaponPivot.localPosition;
                playerWeaponDefaultRot = playerWeaponPivot.localRotation;
            }

            if (playerShieldPivot != null)
            {
                playerShieldDefaultPos = playerShieldPivot.localPosition;
                playerShieldDefaultRot = playerShieldPivot.localRotation;
            }

            if (enemyWeaponPivot != null)
            {
                enemyWeaponDefaultPos = enemyWeaponPivot.localPosition;
                enemyWeaponDefaultRot = enemyWeaponPivot.localRotation;
            }

            defaultPosesCached = true;
        }

        private void EnsurePropertyBlocks()
        {
            if (playerPropertyBlock == null)
            {
                playerPropertyBlock = new MaterialPropertyBlock();
            }

            if (enemyPropertyBlock == null)
            {
                enemyPropertyBlock = new MaterialPropertyBlock();
            }

            if (telegraphPropertyBlock == null)
            {
                telegraphPropertyBlock = new MaterialPropertyBlock();
            }
        }

        private static void ApplyRendererColor(
            Renderer rend,
            MaterialPropertyBlock block,
            Color baseColor,
            Color emissionColor)
        {
            if (rend == null || block == null)
            {
                return;
            }

            block.SetColor(BaseColorId, baseColor);
            block.SetColor(EmissionColorId, emissionColor);
            rend.SetPropertyBlock(block);
        }

        private static Vector3 GetEnemyWeaponPosition(AttackSide side)
        {
            switch (side)
            {
                case AttackSide.Left:
                    return EnemyWeaponPosLeft;
                case AttackSide.Center:
                    return EnemyWeaponPosCenter;
                default:
                    return EnemyWeaponPosRight;
            }
        }

        private static Quaternion FlatLookRotation(Vector3 forward, Vector3 fallback)
        {
            Vector3 flat = forward;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.0001f)
            {
                return Quaternion.LookRotation(flat.normalized, Vector3.up);
            }

            return Quaternion.LookRotation(fallback, Vector3.up);
        }
    }
}
