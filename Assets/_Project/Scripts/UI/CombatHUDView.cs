using System;
using MindGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>
    /// Backroom 1v1 Combat HUD controller.
    /// Uses dirty checks and pre-allocated strings for strictly zero per-frame GC allocations.
    /// </summary>
    public sealed class CombatHUDView : MonoBehaviour
    {
        private const string ParryIdleText = "ปัดป้อง / ตั้งรับ (เว้นวรรค)";
        private const string ParryWindowText = "จังหวะปัดป้องมาแล้ว!";
        private const string BlockingHeldText = "กำลังตั้งรับ (ลดความเสียหาย 75%)";

        private const string StateIdleText = "ศัตรูพร้อมแล้ว";
        private const string StateApproachingText = "ศัตรูกำลังเข้าประชิด — ระวังระยะ!";
        private const string StateActiveStrikeText = "ศัตรูกำลังโจมตี!";
        private const string StateRecoveringText = "ศัตรูกำลังฟื้นตัว — สวนกลับเลย!";
        private const string StateStaggeredText = "ศัตรูเสียหลัก (ความเสียหาย x1.5)!";
        private const string StateDefeatedText = "จัดการศัตรูแล้ว";

        private const string TelegraphLightLeftNormal = "สัญญาณ: โจมตีเบาจากซ้าย";
        private const string TelegraphLightRightNormal = "สัญญาณ: โจมตีเบาจากขวา";
        private const string TelegraphLightCenterNormal = "สัญญาณ: โจมตีเบาตรงกลาง";
        private const string TelegraphHeavyLeftNormal = "สัญญาณ: โจมตีหนักจากซ้าย";
        private const string TelegraphHeavyRightNormal = "สัญญาณ: โจมตีหนักจากขวา";
        private const string TelegraphHeavyCenterNormal = "สัญญาณ: โจมตีหนักตรงกลาง";

        private const string TelegraphLightLeftBoosted = "อ่านใจเตือน: โจมตีเบาจากซ้าย — ปัดป้องเดี๋ยวนี้!";
        private const string TelegraphLightRightBoosted = "อ่านใจเตือน: โจมตีเบาจากขวา — ปัดป้องเดี๋ยวนี้!";
        private const string TelegraphLightCenterBoosted = "อ่านใจเตือน: โจมตีเบาตรงกลาง — ปัดป้องเดี๋ยวนี้!";
        private const string TelegraphHeavyLeftBoosted = "อ่านใจเตือน: โจมตีหนักจากซ้าย — ปัดป้องเดี๋ยวนี้!";
        private const string TelegraphHeavyRightBoosted = "อ่านใจเตือน: โจมตีหนักจากขวา — ปัดป้องเดี๋ยวนี้!";
        private const string TelegraphHeavyCenterBoosted = "อ่านใจเตือน: โจมตีหนักตรงกลาง — ปัดป้องเดี๋ยวนี้!";

        private static readonly Color TelegraphIdleColor = new Color(0.14f, 0.16f, 0.21f, 0.94f);
        private static readonly Color TelegraphNormalWarnColor = new Color(0.76f, 0.26f, 0.10f, 0.98f);
        private static readonly Color TelegraphBoostedWarnColor = new Color(0.06f, 0.56f, 0.68f, 0.98f);
        private static readonly Color TelegraphStrikeColor = new Color(0.86f, 0.14f, 0.14f, 0.98f);
        private static readonly Color TelegraphStaggerColor = new Color(0.16f, 0.56f, 0.24f, 0.98f);

        private static readonly Color ParryIdleColor = new Color(0.20f, 0.34f, 0.48f, 0.98f);
        private static readonly Color ParryActiveColor = new Color(0.12f, 0.72f, 0.80f, 0.98f);
        private static readonly Color BlockingActiveColor = new Color(0.22f, 0.50f, 0.68f, 0.98f);

        [Header("Root & Vital Bars")]
        [SerializeField] private GameObject combatHudRoot;
        [SerializeField] private Slider playerHpSlider;
        [SerializeField] private Text playerHpText;
        [SerializeField] private Slider enemyHpSlider;
        [SerializeField] private Text enemyHpText;
        [SerializeField] private Text enemyNameText;

        [Header("Telegraph & Banners")]
        [SerializeField] private Image telegraphBannerBackground;
        [SerializeField] private Text enemyStateTelegraphText;
        [SerializeField] private Slider telegraphProgressSlider;
        [SerializeField] private Text combatEventBannerText;

        [Header("Tier 3 Mind-Read Buff Badge")]
        [SerializeField] private GameObject mindReadBuffBadgeRoot;
        [SerializeField] private Text mindReadBuffText;

        [Header("Combat Action Buttons")]
        [SerializeField] private Button lightAttackButton;
        [SerializeField] private Button heavyAttackButton;
        [SerializeField] private Button parryBlockButton;
        [SerializeField] private Text parryBlockButtonText;
        [SerializeField] private Image parryBlockButtonImage;
        [SerializeField] private ParryBlockButtonHandler parryBlockHandler;
        [SerializeField] private Text combatControlsHintText;

        private bool hasSyncedSnapshot;
        private int lastPlayerHp = -1;
        private int lastPlayerMaxHp = -1;
        private int lastEnemyHp = -1;
        private int lastEnemyMaxHp = -1;
        private string lastEnemyName = string.Empty;
        private EnemyCombatState lastEnemyState = (EnemyCombatState)(-1);
        private AttackSide lastAttackSide = (AttackSide)(-1);
        private bool lastIsHeavy;
        private bool lastHasTier3Buff;
        private bool lastFirstHitAvailable;
        private string lastWeaknessLabel = string.Empty;
        private bool lastBlocking;
        private bool lastParryActive;
        private bool uiBlockHoldRequested;

        public bool IsCombatHudVisible => combatHudRoot != null && combatHudRoot.activeSelf;
        public GameObject CombatHudRoot => combatHudRoot;
        public Button LightAttackButton => lightAttackButton;
        public Button HeavyAttackButton => heavyAttackButton;
        public Button ParryBlockButton => parryBlockButton;
        public Slider PlayerHpSlider => playerHpSlider;
        public Slider EnemyHpSlider => enemyHpSlider;
        public Text PlayerHpText => playerHpText;
        public Text EnemyHpText => enemyHpText;
        public Text EnemyStateTelegraphText => enemyStateTelegraphText;
        public GameObject MindReadBuffBadgeRoot => mindReadBuffBadgeRoot;
        public Text MindReadBuffText => mindReadBuffText;
        public Text CombatEventBannerText => combatEventBannerText;
        public Text CombatControlsHintText => combatControlsHintText;

        /// <summary>
        /// Wires all Combat HUD UI references from UISceneBuilder or tests.
        /// </summary>
        public void ConfigureReferences(
            GameObject root,
            Slider pHpSlider,
            Text pHpTxt,
            Slider eHpSlider,
            Text eHpTxt,
            Text eNameTxt,
            Image teleBg,
            Text teleTxt,
            Slider teleSlider,
            Text eventBannerTxt,
            GameObject buffRoot,
            Text buffTxt,
            Button lightBtn,
            Button heavyBtn,
            Button parryBtn,
            Text parryTxt,
            Image parryImg,
            ParryBlockButtonHandler parryHandler,
            Text controlsHintTxt = null)
        {
            combatHudRoot = root;
            playerHpSlider = pHpSlider;
            playerHpText = pHpTxt;
            enemyHpSlider = eHpSlider;
            enemyHpText = eHpTxt;
            enemyNameText = eNameTxt;
            telegraphBannerBackground = teleBg;
            enemyStateTelegraphText = teleTxt;
            telegraphProgressSlider = teleSlider;
            combatEventBannerText = eventBannerTxt;
            mindReadBuffBadgeRoot = buffRoot;
            mindReadBuffText = buffTxt;
            lightAttackButton = lightBtn;
            heavyAttackButton = heavyBtn;
            parryBlockButton = parryBtn;
            parryBlockButtonText = parryTxt;
            parryBlockButtonImage = parryImg;
            parryBlockHandler = parryHandler;
            combatControlsHintText = controlsHintTxt;
        }

        private void Awake()
        {
            if (lightAttackButton != null)
            {
                lightAttackButton.onClick.AddListener(OnClickLightAttack);
            }

            if (heavyAttackButton != null)
            {
                heavyAttackButton.onClick.AddListener(OnClickHeavyAttack);
            }

            if (parryBlockButton != null)
            {
                parryBlockButton.onClick.AddListener(OnClickParryBlock);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnCombatStateUpdated += HandleCombatStateUpdated;
            GameEvents.OnCombatBannerMessage += HandleCombatBannerMessage;
        }

        private void OnDisable()
        {
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnCombatStateUpdated -= HandleCombatStateUpdated;
            GameEvents.OnCombatBannerMessage -= HandleCombatBannerMessage;
            ReleaseHeldBlockIfNeeded();
        }

        private void Start()
        {
            ApplyCampaignStyle();
            if (ServiceRegistry.TryGet(out ITownSessionController townSession))
            {
                HandlePhaseChanged(townSession.CurrentPhase);
                if ((townSession.CurrentPhase == GamePhase.AlleyCombat || townSession.CurrentPhase == GamePhase.BackroomCombat) &&
                    ServiceRegistry.TryGet(out IBackroomCombatController combat))
                {
                    HandleCombatStateUpdated(combat.GetSnapshot());
                }
            }
            else if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                HandlePhaseChanged(session.CurrentPhase);
                if ((session.CurrentPhase == GamePhase.AlleyCombat || session.CurrentPhase == GamePhase.BackroomCombat) &&
                    ServiceRegistry.TryGet(out IBackroomCombatController combat))
                {
                    HandleCombatStateUpdated(combat.GetSnapshot());
                }
            }
            else if (combatHudRoot != null)
            {
                combatHudRoot.SetActive(false);
            }
        }

        private void ApplyCampaignStyle()
        {
            UiCinematicSkin.ApplyPanel(telegraphBannerBackground, true);
            UiCinematicSkin.ApplyPanel(mindReadBuffBadgeRoot);
            if (combatHudRoot != null) UiCinematicSkin.ApplyButtons(combatHudRoot.transform, lightAttackButton);
        }

        internal void NotifyParryButtonPointerDown()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IBackroomCombatController combat) && combat.IsCombatActive)
            {
                uiBlockHoldRequested = true;
                combat.SetPlayerBlockHeld(true);
            }
        }

        internal void NotifyParryButtonPointerUp(bool wasQuickTap)
        {
            ClearUiSelection();
            if (!uiBlockHoldRequested)
            {
                return;
            }

            uiBlockHoldRequested = false;
            if (ServiceRegistry.TryGet(out IBackroomCombatController combat))
            {
                combat.SetPlayerBlockHeld(false);
                if (wasQuickTap && combat.IsCombatActive)
                {
                    combat.SubmitPlayerAction(CombatActionType.ParryOrBlock);
                }
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            bool showCombat = phase == GamePhase.AlleyCombat || phase == GamePhase.BackroomCombat;
            if (combatHudRoot != null)
            {
                combatHudRoot.SetActive(showCombat);
            }

            if (!showCombat)
            {
                ReleaseHeldBlockIfNeeded();
                hasSyncedSnapshot = false;
                if (combatEventBannerText != null)
                {
                    combatEventBannerText.text = string.Empty;
                }
            }
        }

        private void HandleCombatBannerMessage(string message)
        {
            if (combatEventBannerText != null)
            {
                combatEventBannerText.text = message ?? string.Empty;
            }
        }

        private void HandleCombatStateUpdated(CombatStateSnapshot snapshot)
        {
            if (telegraphProgressSlider != null)
            {
                telegraphProgressSlider.value = snapshot.enemyState == EnemyCombatState.Telegraphing
                    ? snapshot.enemyTelegraphProgress
                    : 0f;
            }

            if (!hasSyncedSnapshot || snapshot.playerHp != lastPlayerHp || snapshot.playerMaxHp != lastPlayerMaxHp)
            {
                lastPlayerHp = snapshot.playerHp;
                lastPlayerMaxHp = Mathf.Max(1, snapshot.playerMaxHp);
                if (playerHpSlider != null)
                {
                    playerHpSlider.maxValue = lastPlayerMaxHp;
                    playerHpSlider.value = Mathf.Clamp(lastPlayerHp, 0, lastPlayerMaxHp);
                }

                if (playerHpText != null)
                {
                    playerHpText.text = $"พลังชีวิตผู้เล่น: {lastPlayerHp} / {lastPlayerMaxHp}";
                }
            }

            if (!hasSyncedSnapshot || snapshot.enemyHp != lastEnemyHp || snapshot.enemyMaxHp != lastEnemyMaxHp)
            {
                lastEnemyHp = snapshot.enemyHp;
                lastEnemyMaxHp = Mathf.Max(1, snapshot.enemyMaxHp);
                if (enemyHpSlider != null)
                {
                    enemyHpSlider.maxValue = lastEnemyMaxHp;
                    enemyHpSlider.value = Mathf.Clamp(lastEnemyHp, 0, lastEnemyMaxHp);
                }

                if (enemyHpText != null)
                {
                    enemyHpText.text = $"พลังชีวิตศัตรู: {lastEnemyHp} / {lastEnemyMaxHp}";
                }
            }

            string incomingName = snapshot.enemyName ?? string.Empty;
            if (!hasSyncedSnapshot || !string.Equals(incomingName, lastEnemyName, StringComparison.Ordinal))
            {
                lastEnemyName = incomingName;
                if (enemyNameText != null)
                {
                    enemyNameText.text = incomingName;
                }
            }

            if (!hasSyncedSnapshot ||
                snapshot.enemyState != lastEnemyState ||
                snapshot.currentAttackSide != lastAttackSide ||
                snapshot.isHeavyEnemyAttack != lastIsHeavy ||
                snapshot.hasTier3CombatBuff != lastHasTier3Buff)
            {
                lastEnemyState = snapshot.enemyState;
                lastAttackSide = snapshot.currentAttackSide;
                lastIsHeavy = snapshot.isHeavyEnemyAttack;

                if (enemyStateTelegraphText != null)
                {
                    enemyStateTelegraphText.text = ResolveTelegraphText(
                        snapshot.enemyState,
                        snapshot.currentAttackSide,
                        snapshot.isHeavyEnemyAttack,
                        snapshot.hasTier3CombatBuff);
                }

                if (telegraphBannerBackground != null)
                {
                    telegraphBannerBackground.color = ResolveTelegraphColor(
                        snapshot.enemyState,
                        snapshot.hasTier3CombatBuff);
                }
            }

            string incomingWeakness = snapshot.weaknessLabel ?? string.Empty;
            if (!hasSyncedSnapshot ||
                snapshot.hasTier3CombatBuff != lastHasTier3Buff ||
                snapshot.firstHitBonusAvailable != lastFirstHitAvailable ||
                !string.Equals(incomingWeakness, lastWeaknessLabel, StringComparison.Ordinal))
            {
                lastHasTier3Buff = snapshot.hasTier3CombatBuff;
                lastFirstHitAvailable = snapshot.firstHitBonusAvailable;
                lastWeaknessLabel = incomingWeakness;

                if (mindReadBuffBadgeRoot != null)
                {
                    mindReadBuffBadgeRoot.SetActive(snapshot.hasTier3CombatBuff);
                }

                if (mindReadBuffText != null && snapshot.hasTier3CombatBuff)
                {
                    string weakness = string.IsNullOrEmpty(incomingWeakness)
                        ? "ข่าวกรองระดับ 3"
                        : incomingWeakness;
                    mindReadBuffText.text = snapshot.firstHitBonusAvailable
                        ? $"อ่านใจทำงาน | {weakness} | โจมตีแรก x2.0 พร้อมใช้"
                        : $"อ่านใจทำงาน | {weakness} | เพิ่มเวลาสัญญาณ +0.45 วินาที (ใช้การโจมตีแรกแล้ว)";
                }
            }

            if (!hasSyncedSnapshot ||
                snapshot.isPlayerBlocking != lastBlocking ||
                snapshot.isParryWindowActive != lastParryActive)
            {
                lastBlocking = snapshot.isPlayerBlocking;
                lastParryActive = snapshot.isParryWindowActive;

                if (parryBlockButtonText != null)
                {
                    parryBlockButtonText.text = snapshot.isParryWindowActive
                        ? ParryWindowText
                        : (snapshot.isPlayerBlocking ? BlockingHeldText : ParryIdleText);
                }

                if (parryBlockButtonImage != null)
                {
                    parryBlockButtonImage.color = snapshot.isParryWindowActive
                        ? ParryActiveColor
                        : (snapshot.isPlayerBlocking ? BlockingActiveColor : ParryIdleColor);
                }
            }

            hasSyncedSnapshot = true;
        }

        private static string ResolveTelegraphText(
            EnemyCombatState state,
            AttackSide side,
            bool isHeavy,
            bool hasTier3Buff)
        {
            switch (state)
            {
                case EnemyCombatState.Approaching:
                    return StateApproachingText;
                case EnemyCombatState.ActiveStrike:
                    return StateActiveStrikeText;
                case EnemyCombatState.Recovering:
                    return StateRecoveringText;
                case EnemyCombatState.Staggered:
                    return StateStaggeredText;
                case EnemyCombatState.Defeated:
                    return StateDefeatedText;
                case EnemyCombatState.Telegraphing:
                    return ResolveTelegraphStrikeLabel(side, isHeavy, hasTier3Buff);
                default:
                    return StateIdleText;
            }
        }

        private static string ResolveTelegraphStrikeLabel(AttackSide side, bool isHeavy, bool hasTier3Buff)
        {
            if (hasTier3Buff)
            {
                if (isHeavy)
                {
                    switch (side)
                    {
                        case AttackSide.Left: return TelegraphHeavyLeftBoosted;
                        case AttackSide.Right: return TelegraphHeavyRightBoosted;
                        default: return TelegraphHeavyCenterBoosted;
                    }
                }

                switch (side)
                {
                    case AttackSide.Left: return TelegraphLightLeftBoosted;
                    case AttackSide.Right: return TelegraphLightRightBoosted;
                    default: return TelegraphLightCenterBoosted;
                }
            }

            if (isHeavy)
            {
                switch (side)
                {
                    case AttackSide.Left: return TelegraphHeavyLeftNormal;
                    case AttackSide.Right: return TelegraphHeavyRightNormal;
                    default: return TelegraphHeavyCenterNormal;
                }
            }

            switch (side)
            {
                case AttackSide.Left: return TelegraphLightLeftNormal;
                case AttackSide.Right: return TelegraphLightRightNormal;
                default: return TelegraphLightCenterNormal;
            }
        }

        private static Color ResolveTelegraphColor(EnemyCombatState state, bool hasTier3Buff)
        {
            switch (state)
            {
                case EnemyCombatState.Telegraphing:
                    return hasTier3Buff ? TelegraphBoostedWarnColor : TelegraphNormalWarnColor;
                case EnemyCombatState.ActiveStrike:
                    return TelegraphStrikeColor;
                case EnemyCombatState.Staggered:
                case EnemyCombatState.Recovering:
                    return TelegraphStaggerColor;
                default:
                    return TelegraphIdleColor;
            }
        }

        private void ReleaseHeldBlockIfNeeded()
        {
            if (!uiBlockHoldRequested)
            {
                return;
            }

            uiBlockHoldRequested = false;
            if (ServiceRegistry.TryGet(out IBackroomCombatController combat))
            {
                combat.SetPlayerBlockHeld(false);
            }
        }

        private void OnClickLightAttack()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IBackroomCombatController combat))
            {
                combat.SubmitPlayerAction(CombatActionType.LightAttack);
            }
        }

        private void OnClickHeavyAttack()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IBackroomCombatController combat))
            {
                combat.SubmitPlayerAction(CombatActionType.HeavyAttack);
            }
        }

        private void OnClickParryBlock()
        {
            ClearUiSelection();
            if (parryBlockHandler != null && parryBlockHandler.ConsumePointerHandledFlag())
            {
                return;
            }

            if (ServiceRegistry.TryGet(out IBackroomCombatController combat))
            {
                combat.SubmitPlayerAction(CombatActionType.ParryOrBlock);
            }
        }

        private static void ClearUiSelection()
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
