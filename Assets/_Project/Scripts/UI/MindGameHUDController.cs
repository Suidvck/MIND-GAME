using System;
using MindGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>
    /// Event-driven Checkpoint HUD & Top Status Bar controller.
    /// Zero Update()/LateUpdate() and zero per-frame allocations.
    /// </summary>
    public sealed class MindGameHUDController : MonoBehaviour
    {
        private const string ZoneCheckpointLabel = "เขต: ด่านตรวจ";
        private const string ZoneBackroomLabel = "เขต: ห้องหลัง";

        private const string AttentionLookingAtLabel = "กำลังมองผู้เล่น";
        private const string AttentionLookingAwayLabel = "กำลังมองไปทางอื่น";
        private const string AttentionDistractedBaseLabel = "กำลังเสียสมาธิ";

        private const string HeldNoneLabel = "ของที่ถือ: ไม่มี";
        private const string HeldCoffeeLabel = "ของที่ถือ: กาแฟ";
        private const string HeldCigaretteLabel = "ของที่ถือ: บุหรี่";
        private const string HeldNewspaperLabel = "ของที่ถือ: หนังสือพิมพ์";

        private const string Tier1LockedLabel = "ขโมยข้อมูลระดับ 1 (เบาะแสผิวเผิน) [ล็อก]";
        private const string Tier1ReadyLabel = "ขโมยข้อมูลระดับ 1 (เบาะแสผิวเผิน) [พร้อม]";
        private const string Tier1StolenLabel = "ขโมยข้อมูลระดับ 1 (เบาะแสผิวเผิน) [ได้แล้ว]";

        private const string Tier2LockedLabel = "ขโมยข้อมูลระดับ 2 (ข้อมูลส่วนตัว) [ล็อก]";
        private const string Tier2ReadyLabel = "ขโมยข้อมูลระดับ 2 (ข้อมูลส่วนตัว) [พร้อม]";
        private const string Tier2StolenLabel = "ขโมยข้อมูลระดับ 2 (ข้อมูลส่วนตัว) [ได้แล้ว]";

        private const string Tier3LockedLabel = "ขโมยข้อมูลระดับ 3 (ข้อมูลสำคัญ) [ล็อก]";
        private const string Tier3ReadyLabel = "ขโมยข้อมูลระดับ 3 (ข้อมูลสำคัญ) [พร้อม]";
        private const string Tier3StolenLabel = "ขโมยข้อมูลระดับ 3 (ข้อมูลสำคัญ) [ได้แล้ว]";

        private static readonly Color ZoneCheckpointColor = new Color(0.14f, 0.34f, 0.48f, 0.96f);
        private static readonly Color ZoneBackroomColor = new Color(0.46f, 0.17f, 0.17f, 0.96f);

        private static readonly Color AttentionRedColor = new Color(0.78f, 0.16f, 0.16f, 0.96f);
        private static readonly Color AttentionAmberColor = new Color(0.82f, 0.56f, 0.10f, 0.96f);
        private static readonly Color AttentionGreenColor = new Color(0.15f, 0.64f, 0.28f, 0.96f);

        private static readonly Color TierLockedColor = new Color(0.28f, 0.29f, 0.34f, 0.95f);
        private static readonly Color TierReadyColor = new Color(0.14f, 0.45f, 0.52f, 0.98f);
        private static readonly Color TierStolenColor = new Color(0.16f, 0.42f, 0.24f, 0.90f);

        private static readonly string[] StatOutOf100Strings = BuildStatStrings();
        private static readonly string[] DistractedTenthsStrings = BuildDistractedStrings();

        [Header("Config")]
        [SerializeField] private NpcQueueConfigSO queueConfig;

        [Header("Top Status Bar")]
        [SerializeField] private GameObject topBarRoot;
        [SerializeField] private Image zoneBadgeBackground;
        [SerializeField] private Text zoneBadgeText;
        [SerializeField] private Text npcQueueAndNameText;
        [SerializeField] private Text npcCoverStoryText;
        [SerializeField] private Slider suspicionSlider;
        [SerializeField] private Text suspicionValueText;
        [SerializeField] private Slider trustSlider;
        [SerializeField] private Text trustValueText;
        [SerializeField] private Image attentionBadgeBackground;
        [SerializeField] private Text attentionBadgeText;

        [Header("Checkpoint Action Panel")]
        [SerializeField] private GameObject checkpointActionPanelRoot;
        [SerializeField] private Text heldItemStatusText;
        [SerializeField] private Button giveHeldItemButton;
        [SerializeField] private Button giveCoffeeButton;
        [SerializeField] private Button giveCigaretteButton;
        [SerializeField] private Button giveNewspaperButton;
        [SerializeField] private Button stealTier1Button;
        [SerializeField] private Text stealTier1ButtonText;
        [SerializeField] private Image stealTier1ButtonImage;
        [SerializeField] private Button stealTier2Button;
        [SerializeField] private Text stealTier2ButtonText;
        [SerializeField] private Image stealTier2ButtonImage;
        [SerializeField] private Button stealTier3Button;
        [SerializeField] private Text stealTier3ButtonText;
        [SerializeField] private Image stealTier3ButtonImage;
        [SerializeField] private Button approveButton;
        [SerializeField] private Button lureButton;
        [SerializeField] private Button attackPublicButton;

        private bool hasSyncedZone;
        private GameZone lastZone;
        private bool hasSyncedPhase;
        private GamePhase lastPhase;
        private bool hasSyncedHeldItem;
        private ShelfItemType lastHeldItem;

        private bool hasSyncedNpc;
        private string lastNpcId = string.Empty;
        private string lastDisplayName = string.Empty;
        private string lastCoverStory = string.Empty;
        private int lastQueueIndex = -1;
        private int lastQueueTotal = -1;
        private int lastSuspicion = -1;
        private int lastTrust = -1;
        private AttentionState lastAttention = (AttentionState)(-1);
        private int lastDistractedTenths = -1;
        private int lastTier1State = -1;
        private int lastTier2State = -1;
        private int lastTier3State = -1;

        public GameObject TopBarRoot => topBarRoot;
        public GameObject CheckpointActionPanelRoot => checkpointActionPanelRoot;
        public Button GiveHeldItemButton => giveHeldItemButton;
        public Button GiveCoffeeButton => giveCoffeeButton;
        public Button GiveCigaretteButton => giveCigaretteButton;
        public Button GiveNewspaperButton => giveNewspaperButton;
        public Button StealTier1Button => stealTier1Button;
        public Button StealTier2Button => stealTier2Button;
        public Button StealTier3Button => stealTier3Button;
        public Button ApproveButton => approveButton;
        public Button LureButton => lureButton;
        public Button AttackPublicButton => attackPublicButton;
        public Text ZoneBadgeText => zoneBadgeText;
        public Text NpcQueueAndNameText => npcQueueAndNameText;
        public Text NpcCoverStoryText => npcCoverStoryText;
        public Text SuspicionValueText => suspicionValueText;
        public Text TrustValueText => trustValueText;
        public Text AttentionBadgeText => attentionBadgeText;
        public Text HeldItemStatusText => heldItemStatusText;
        public Slider SuspicionSlider => suspicionSlider;
        public Slider TrustSlider => trustSlider;

        /// <summary>
        /// Wires all UI and config references from UISceneBuilder or tests.
        /// </summary>
        public void ConfigureReferences(
            NpcQueueConfigSO config,
            GameObject topBar,
            Image zoneBg,
            Text zoneTxt,
            Text queueAndNameTxt,
            Text coverTxt,
            Slider suspSlider,
            Text suspValueTxt,
            Slider trSlider,
            Text trValueTxt,
            Image attBg,
            Text attTxt,
            GameObject checkpointPanel,
            Text heldTxt,
            Button giveHeldBtn,
            Button coffeeBtn,
            Button cigaretteBtn,
            Button newspaperBtn,
            Button steal1Btn,
            Text steal1Txt,
            Image steal1Img,
            Button steal2Btn,
            Text steal2Txt,
            Image steal2Img,
            Button steal3Btn,
            Text steal3Txt,
            Image steal3Img,
            Button approveBtn,
            Button lureBtn,
            Button attackBtn)
        {
            queueConfig = config;
            topBarRoot = topBar;
            zoneBadgeBackground = zoneBg;
            zoneBadgeText = zoneTxt;
            npcQueueAndNameText = queueAndNameTxt;
            npcCoverStoryText = coverTxt;
            suspicionSlider = suspSlider;
            suspicionValueText = suspValueTxt;
            trustSlider = trSlider;
            trustValueText = trValueTxt;
            attentionBadgeBackground = attBg;
            attentionBadgeText = attTxt;
            checkpointActionPanelRoot = checkpointPanel;
            heldItemStatusText = heldTxt;
            giveHeldItemButton = giveHeldBtn;
            giveCoffeeButton = coffeeBtn;
            giveCigaretteButton = cigaretteBtn;
            giveNewspaperButton = newspaperBtn;
            stealTier1Button = steal1Btn;
            stealTier1ButtonText = steal1Txt;
            stealTier1ButtonImage = steal1Img;
            stealTier2Button = steal2Btn;
            stealTier2ButtonText = steal2Txt;
            stealTier2ButtonImage = steal2Img;
            stealTier3Button = steal3Btn;
            stealTier3ButtonText = steal3Txt;
            stealTier3ButtonImage = steal3Img;
            approveButton = approveBtn;
            lureButton = lureBtn;
            attackPublicButton = attackBtn;
        }

        private void Awake()
        {
            BindButton(giveHeldItemButton, OnClickGiveHeldItem);
            BindButton(giveCoffeeButton, OnClickGiveCoffee);
            BindButton(giveCigaretteButton, OnClickGiveCigarette);
            BindButton(giveNewspaperButton, OnClickGiveNewspaper);
            BindButton(stealTier1Button, OnClickStealTier1);
            BindButton(stealTier2Button, OnClickStealTier2);
            BindButton(stealTier3Button, OnClickStealTier3);
            BindButton(approveButton, OnClickApprove);
            BindButton(lureButton, OnClickLure);
            BindButton(attackPublicButton, OnClickAttackPublic);
        }

        private void OnEnable()
        {
            GameEvents.OnZoneChanged += HandleZoneChanged;
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnNpcSpawned += HandleNpcSpawned;
            GameEvents.OnNpcStatsChanged += HandleNpcStatsChanged;
            GameEvents.OnHeldShelfItemChanged += HandleHeldShelfItemChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnZoneChanged -= HandleZoneChanged;
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnNpcSpawned -= HandleNpcSpawned;
            GameEvents.OnNpcStatsChanged -= HandleNpcStatsChanged;
            GameEvents.OnHeldShelfItemChanged -= HandleHeldShelfItemChanged;
        }

        private void Start()
        {
            SyncFromSessionIfAvailable();
        }

        private void SyncFromSessionIfAvailable()
        {
            if (!ServiceRegistry.TryGet(out IGameSessionController session))
            {
                return;
            }

            HandleZoneChanged(session.CurrentZone);
            HandlePhaseChanged(session.CurrentPhase);
            HandleHeldShelfItemChanged(session.HeldShelfItem);

            if (!hasSyncedNpc && session.ActiveNpc != null && session.ActiveNpc.Profile != null)
            {
                int index = 0;
                int total = queueConfig != null && queueConfig.npcProfiles != null && queueConfig.npcProfiles.Count > 0
                    ? queueConfig.npcProfiles.Count
                    : 2;
                ApplyNpcSnapshot(session.ActiveNpc.BuildSnapshot(index, total));
            }
        }

        private void HandleZoneChanged(GameZone zone)
        {
            if (hasSyncedZone && lastZone == zone)
            {
                return;
            }

            hasSyncedZone = true;
            lastZone = zone;

            if (zoneBadgeText != null)
            {
                zoneBadgeText.text = zone == GameZone.Backroom ? ZoneBackroomLabel : ZoneCheckpointLabel;
            }

            if (zoneBadgeBackground != null)
            {
                zoneBadgeBackground.color = zone == GameZone.Backroom ? ZoneBackroomColor : ZoneCheckpointColor;
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (hasSyncedPhase && lastPhase == phase)
            {
                return;
            }

            hasSyncedPhase = true;
            lastPhase = phase;

            if (topBarRoot != null)
            {
                topBarRoot.SetActive(phase != GamePhase.Boot);
            }

            bool showCheckpointPanel = phase == GamePhase.CheckpointInvestigation || phase == GamePhase.LureSelection;
            if (checkpointActionPanelRoot != null)
            {
                checkpointActionPanelRoot.SetActive(showCheckpointPanel);
            }

            RefreshCheckpointButtonInteractability();
        }

        private void HandleHeldShelfItemChanged(ShelfItemType itemType)
        {
            if (hasSyncedHeldItem && lastHeldItem == itemType)
            {
                return;
            }

            hasSyncedHeldItem = true;
            lastHeldItem = itemType;

            if (heldItemStatusText != null)
            {
                switch (itemType)
                {
                    case ShelfItemType.Coffee:
                        heldItemStatusText.text = HeldCoffeeLabel;
                        break;
                    case ShelfItemType.Cigarette:
                        heldItemStatusText.text = HeldCigaretteLabel;
                        break;
                    case ShelfItemType.Newspaper:
                        heldItemStatusText.text = HeldNewspaperLabel;
                        break;
                    default:
                        heldItemStatusText.text = HeldNoneLabel;
                        break;
                }
            }

            RefreshCheckpointButtonInteractability();
        }

        private void HandleNpcSpawned(NpcRuntimeSnapshot snapshot)
        {
            ApplyNpcSnapshot(snapshot);
        }

        private void HandleNpcStatsChanged(NpcRuntimeSnapshot snapshot)
        {
            ApplyNpcSnapshot(snapshot);
        }

        private void ApplyNpcSnapshot(NpcRuntimeSnapshot snapshot)
        {
            bool identityChanged = !hasSyncedNpc ||
                snapshot.queueIndex != lastQueueIndex ||
                snapshot.queueTotal != lastQueueTotal ||
                !string.Equals(snapshot.npcId, lastNpcId, StringComparison.Ordinal) ||
                !string.Equals(snapshot.displayName, lastDisplayName, StringComparison.Ordinal);

            if (identityChanged)
            {
                lastQueueIndex = snapshot.queueIndex;
                lastQueueTotal = snapshot.queueTotal;
                lastNpcId = snapshot.npcId ?? string.Empty;
                lastDisplayName = snapshot.displayName ?? string.Empty;

                if (npcQueueAndNameText != null)
                {
                    int displayIndex = Mathf.Max(1, snapshot.queueIndex + 1);
                    int displayTotal = Mathf.Max(displayIndex, snapshot.queueTotal);
                    npcQueueAndNameText.text = $"ชาวเมือง {displayIndex}/{displayTotal} — {lastDisplayName}";
                }
            }

            if (!hasSyncedNpc || !string.Equals(snapshot.coverStory, lastCoverStory, StringComparison.Ordinal))
            {
                lastCoverStory = snapshot.coverStory ?? string.Empty;
                if (npcCoverStoryText != null)
                {
                    npcCoverStoryText.text = lastCoverStory;
                }
            }

            int clampedSuspicion = Mathf.Clamp(snapshot.suspicion, 0, 100);
            if (!hasSyncedNpc || clampedSuspicion != lastSuspicion)
            {
                lastSuspicion = clampedSuspicion;
                if (suspicionSlider != null)
                {
                    suspicionSlider.value = clampedSuspicion;
                }

                if (suspicionValueText != null)
                {
                    suspicionValueText.text = StatOutOf100Strings[clampedSuspicion];
                }
            }

            int clampedTrust = Mathf.Clamp(snapshot.trust, 0, 100);
            if (!hasSyncedNpc || clampedTrust != lastTrust)
            {
                lastTrust = clampedTrust;
                if (trustSlider != null)
                {
                    trustSlider.value = clampedTrust;
                }

                if (trustValueText != null)
                {
                    trustValueText.text = StatOutOf100Strings[clampedTrust];
                }
            }

            int distractedTenths = snapshot.attentionState == AttentionState.Distracted
                ? Mathf.Clamp(Mathf.CeilToInt(snapshot.distractedTimeRemaining * 10f), 0, 120)
                : -1;

            if (!hasSyncedNpc || snapshot.attentionState != lastAttention || distractedTenths != lastDistractedTenths)
            {
                lastAttention = snapshot.attentionState;
                lastDistractedTenths = distractedTenths;
                UpdateAttentionBadge(snapshot.attentionState, distractedTenths);
            }

            UpdateTierButtons(snapshot, clampedTrust);
            hasSyncedNpc = true;
        }

        private void UpdateAttentionBadge(AttentionState state, int distractedTenths)
        {
            switch (state)
            {
                case AttentionState.LookingAtPlayer:
                    if (attentionBadgeBackground != null) attentionBadgeBackground.color = AttentionRedColor;
                    if (attentionBadgeText != null) attentionBadgeText.text = AttentionLookingAtLabel;
                    break;

                case AttentionState.LookingAway:
                    if (attentionBadgeBackground != null) attentionBadgeBackground.color = AttentionAmberColor;
                    if (attentionBadgeText != null) attentionBadgeText.text = AttentionLookingAwayLabel;
                    break;

                case AttentionState.Distracted:
                    if (attentionBadgeBackground != null) attentionBadgeBackground.color = AttentionGreenColor;
                    if (attentionBadgeText != null)
                    {
                        attentionBadgeText.text = distractedTenths >= 0 && distractedTenths < DistractedTenthsStrings.Length
                            ? DistractedTenthsStrings[distractedTenths]
                            : AttentionDistractedBaseLabel;
                    }
                    break;
            }
        }

        private void UpdateTierButtons(NpcRuntimeSnapshot snapshot, int clampedTrust)
        {
            bool hasActiveSession = ServiceRegistry.TryGet(out IGameSessionController session);
            bool inCheckpointInvestigation = hasSyncedPhase && lastPhase == GamePhase.CheckpointInvestigation;

            int t1State = snapshot.tier1Stolen ? 2 : 1;
            if (!hasSyncedNpc || t1State != lastTier1State)
            {
                lastTier1State = t1State;
                ApplyTierButtonVisual(
                    stealTier1Button,
                    stealTier1ButtonText,
                    stealTier1ButtonImage,
                    t1State,
                    Tier1LockedLabel,
                    Tier1ReadyLabel,
                    Tier1StolenLabel,
                    inCheckpointInvestigation);
            }
            else if (stealTier1Button != null)
            {
                stealTier1Button.interactable = inCheckpointInvestigation && t1State != 2;
            }

            bool t2Access = hasActiveSession && session.ActiveNpc != null
                ? session.ActiveNpc.CanAccessTier(MindReadTier.Tier2Personal, queueConfig)
                : CanAccessTierFallback(MindReadTier.Tier2Personal, clampedTrust, snapshot.attentionState);
            int t2State = snapshot.tier2Stolen ? 2 : (t2Access ? 1 : 0);
            if (!hasSyncedNpc || t2State != lastTier2State)
            {
                lastTier2State = t2State;
                ApplyTierButtonVisual(
                    stealTier2Button,
                    stealTier2ButtonText,
                    stealTier2ButtonImage,
                    t2State,
                    Tier2LockedLabel,
                    Tier2ReadyLabel,
                    Tier2StolenLabel,
                    inCheckpointInvestigation);
            }
            else if (stealTier2Button != null)
            {
                stealTier2Button.interactable = inCheckpointInvestigation && t2State != 2;
            }

            bool t3Access = hasActiveSession && session.ActiveNpc != null
                ? session.ActiveNpc.CanAccessTier(MindReadTier.Tier3Core, queueConfig)
                : CanAccessTierFallback(MindReadTier.Tier3Core, clampedTrust, snapshot.attentionState);
            int t3State = snapshot.tier3Stolen ? 2 : (t3Access ? 1 : 0);
            if (!hasSyncedNpc || t3State != lastTier3State)
            {
                lastTier3State = t3State;
                ApplyTierButtonVisual(
                    stealTier3Button,
                    stealTier3ButtonText,
                    stealTier3ButtonImage,
                    t3State,
                    Tier3LockedLabel,
                    Tier3ReadyLabel,
                    Tier3StolenLabel,
                    inCheckpointInvestigation);
            }
            else if (stealTier3Button != null)
            {
                stealTier3Button.interactable = inCheckpointInvestigation && t3State != 2;
            }
        }

        private bool CanAccessTierFallback(MindReadTier tier, int trust, AttentionState attention)
        {
            if (tier == MindReadTier.Tier2Personal)
            {
                int threshold = queueConfig != null ? queueConfig.tier2TrustThreshold : 30;
                return trust >= threshold || attention == AttentionState.Distracted;
            }

            if (tier == MindReadTier.Tier3Core)
            {
                int trustThreshold = queueConfig != null ? queueConfig.tier3TrustThreshold : 60;
                int distractedTrust = queueConfig != null ? queueConfig.tier3DistractedTrustThreshold : 40;
                return trust >= trustThreshold || (attention == AttentionState.Distracted && trust >= distractedTrust);
            }

            return true;
        }

        private static void ApplyTierButtonVisual(
            Button button,
            Text label,
            Image background,
            int state,
            string lockedText,
            string readyText,
            string stolenText,
            bool inCheckpointInvestigation)
        {
            if (label != null)
            {
                label.text = state == 2 ? stolenText : (state == 1 ? readyText : lockedText);
            }

            if (background != null)
            {
                background.color = state == 2 ? TierStolenColor : (state == 1 ? TierReadyColor : TierLockedColor);
            }

            if (button != null)
            {
                button.interactable = inCheckpointInvestigation && state != 2;
            }
        }

        private void RefreshCheckpointButtonInteractability()
        {
            bool interactable = hasSyncedPhase && lastPhase == GamePhase.CheckpointInvestigation;

            if (giveHeldItemButton != null)
            {
                giveHeldItemButton.interactable = interactable && hasSyncedHeldItem && lastHeldItem != ShelfItemType.None;
            }

            if (giveCoffeeButton != null) giveCoffeeButton.interactable = interactable;
            if (giveCigaretteButton != null) giveCigaretteButton.interactable = interactable;
            if (giveNewspaperButton != null) giveNewspaperButton.interactable = interactable;

            if (stealTier1Button != null) stealTier1Button.interactable = interactable && lastTier1State != 2;
            if (stealTier2Button != null) stealTier2Button.interactable = interactable && lastTier2State != 2;
            if (stealTier3Button != null) stealTier3Button.interactable = interactable && lastTier3State != 2;

            if (approveButton != null) approveButton.interactable = interactable;
            if (lureButton != null) lureButton.interactable = interactable;
            if (attackPublicButton != null) attackPublicButton.interactable = interactable;
        }

        private void OnClickGiveHeldItem()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.GiveHeldItemToActiveNpc();
            }
        }

        private void OnClickGiveCoffee()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.GiveShelfItemDirectly(ShelfItemType.Coffee);
            }
        }

        private void OnClickGiveCigarette()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.GiveShelfItemDirectly(ShelfItemType.Cigarette);
            }
        }

        private void OnClickGiveNewspaper()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.GiveShelfItemDirectly(ShelfItemType.Newspaper);
            }
        }

        private void OnClickStealTier1()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.AttemptSteal(MindReadTier.Tier1Surface);
            }
        }

        private void OnClickStealTier2()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.AttemptSteal(MindReadTier.Tier2Personal);
            }
        }

        private void OnClickStealTier3()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.AttemptSteal(MindReadTier.Tier3Core);
            }
        }

        private void OnClickApprove()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.ApproveCurrentNpc();
            }
        }

        private void OnClickLure()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.RequestLureMenu();
            }
        }

        private void OnClickAttackPublic()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.HandlePublicCombatViolation();
            }
        }

        private static void BindButton(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void ClearUiSelection()
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private static string[] BuildStatStrings()
        {
            string[] values = new string[101];
            for (int i = 0; i <= 100; i++)
            {
                values[i] = $"{i} / 100";
            }

            return values;
        }

        private static string[] BuildDistractedStrings()
        {
            string[] values = new string[121];
            for (int i = 0; i <= 120; i++)
            {
                int whole = i / 10;
                int tenth = i % 10;
                values[i] = $"เสียสมาธิ ({whole}.{tenth} วินาที)";
            }

            return values;
        }
    }
}
