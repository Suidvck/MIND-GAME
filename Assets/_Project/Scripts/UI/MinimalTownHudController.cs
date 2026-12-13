using System;
using MindGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>
    /// Ultra-minimal / diegetic-first Town HUD controller.
    /// Keeps default exploration UI footprint under 10% (MissionBriefBar only),
    /// while dynamically showing HeldPropChip, WorldPromptPill, and auto-fading WhisperSubtitleBar
    /// using dirty checks and zero per-frame allocations.
    /// </summary>
    public sealed class MinimalTownHudController : MonoBehaviour
    {
        private const float DefaultWhisperDuration = 4.5f;
        private const float FadeOutDuration = 0.6f;

        private const string DefaultObjectiveLine = "สำรวจลาน สังเกตชาวเมือง แล้วลอบเข้าไปด้านหลังเพื่อเปิดโปงสายลับ";
        private const string DefaultControlsLegend = "WASD เดิน  C ย่อตัว  Space ทำตัวปกติ  Tab แฟ้มข้อมูล";
        private static readonly string[] PercentStrings = BuildPercentStrings();
        private static readonly string[] EscortDetailStrings = BuildEscortDetailStrings();
        private static readonly Color SuspicionAmber = new Color(0.90f, 0.62f, 0.18f, 1f);
        private static readonly Color SuspicionCrimson = new Color(0.82f, 0.12f, 0.16f, 1f);

        private const string HeldCoffeeLabel = "กำลังถือ: กาแฟร้อน";
        private const string HeldCigaretteLabel = "กำลังถือ: บุหรี่";
        private const string HeldNewspaperLabel = "กำลังถือ: หนังสือพิมพ์";

        private static readonly Color AccentCoffeeColor = new Color(0.58f, 0.36f, 0.18f, 1f);
        private static readonly Color AccentCigaretteColor = new Color(0.76f, 0.54f, 0.24f, 1f);
        private static readonly Color AccentNewspaperColor = new Color(0.54f, 0.66f, 0.72f, 1f);

        private static readonly Color PromptNormalBgColor = new Color(0.08f, 0.10f, 0.14f, 0.90f);
        private static readonly Color PromptStealthBgColor = new Color(0.06f, 0.22f, 0.28f, 0.94f);

        private static readonly Color WhisperNormalBgColor = new Color(0.06f, 0.08f, 0.12f, 0.88f);
        private static readonly Color WhisperMindReadBgColor = new Color(0.05f, 0.20f, 0.26f, 0.92f);
        private static readonly Color WhisperWarningBgColor = new Color(0.28f, 0.09f, 0.09f, 0.92f);

        private static readonly Color SpeakerNormalColor = new Color(0.84f, 0.90f, 0.96f, 1f);
        private static readonly Color SpeakerMindReadColor = new Color(0.42f, 0.92f, 0.96f, 1f);
        private static readonly Color SpeakerWarningColor = new Color(1.0f, 0.62f, 0.42f, 1f);

        [Header("Mission Brief Bar (Top-Left)")]
        [SerializeField] private GameObject missionBriefRoot;
        [SerializeField] private Text missionObjectiveText;
        [SerializeField] private Text controlsLegendText;
        [SerializeField] private GameObject crouchIndicatorRoot;
        [SerializeField] private GameObject actingCasualIndicatorRoot;
        [SerializeField] private GameObject escortStatusRoot;
        [SerializeField] private Text escortStatusTitleText;
        [SerializeField] private Text escortStatusDetailText;
        [SerializeField] private RectTransform escortSuspicionFill;
        [SerializeField] private Image escortSuspicionFillImage;
        [SerializeField] private GameObject scrutinyPromptRoot;
        [SerializeField] private Text scrutinyTitleText;
        [SerializeField] private Text scrutinyHintText;
        [SerializeField] private RectTransform scrutinyCountdownFill;
        [SerializeField] private GameObject fakeIntelPanelRoot;
        [SerializeField] private Button transmitFakeIntelButton;

        [Header("Held Prop Chip (Bottom-Left)")]
        [SerializeField] private GameObject heldPropChipRoot;
        [SerializeField] private Image heldPropAccentImage;
        [SerializeField] private RawImage heldPropIcon;
        [SerializeField] private Text heldPropText;

        [Header("World Context Prompt Pill (Lower-Center)")]
        [SerializeField] private GameObject worldPromptRoot;
        [SerializeField] private Image worldPromptBackground;
        [SerializeField] private Text primaryPromptText;
        [SerializeField] private Text secondaryPromptText;

        [Header("Whisper Subtitle Bar (Bottom-Center)")]
        [SerializeField] private GameObject whisperRoot;
        [SerializeField] private CanvasGroup whisperCanvasGroup;
        [SerializeField] private Image whisperBackground;
        [SerializeField] private Text whisperSpeakerText;
        [SerializeField] private Text whisperBodyText;

        private bool hasSyncedPhase;
        private GamePhase lastPhase = GamePhase.TownExploration;
        private bool hasSyncedHeldItem;
        private ShelfItemType lastHeldItem = ShelfItemType.None;
        private string lastObjectiveLine = string.Empty;
        private string lastPrimaryPrompt = string.Empty;
        private string lastSecondaryPrompt = string.Empty;
        private bool lastPromptBehindState;
        private float whisperRemaining;
        private GamePhase currentPhase = GamePhase.TownExploration;
        private EscortStatusSnapshot escortSnapshot;
        private PostPluckScrutinySnapshot scrutinySnapshot;
        private FakeIntelStageSnapshot fakeIntelSnapshot;
        private string lastEscortName;
        private int lastEscortSuspicion=-1;
        private int lastEscortWarning=-1;
        private int lastScrutinyTextState=-1;
        private bool transmitListenerBound;

        public GameObject MissionBriefRoot => missionBriefRoot;
        public Text MissionObjectiveText => missionObjectiveText;
        public Text ControlsLegendText => controlsLegendText;
        public GameObject HeldPropChipRoot => heldPropChipRoot;
        public Text HeldPropText => heldPropText;
        public bool IsHeldPropVisible => heldPropChipRoot != null && heldPropChipRoot.activeSelf;
        public GameObject WorldPromptRoot => worldPromptRoot;
        public Text PrimaryPromptText => primaryPromptText;
        public Text SecondaryPromptText => secondaryPromptText;
        public bool IsWorldPromptVisible => worldPromptRoot != null && worldPromptRoot.activeSelf;
        public GameObject WhisperRoot => whisperRoot;
        public Text WhisperSpeakerText => whisperSpeakerText;
        public Text WhisperBodyText => whisperBodyText;
        public bool IsWhisperVisible => whisperRoot != null && whisperRoot.activeSelf;
        public GameObject EscortStatusRoot => escortStatusRoot;
        public bool IsEscortStatusVisible => escortStatusRoot != null && escortStatusRoot.activeSelf;
        public Text EscortStatusTitleText => escortStatusTitleText;
        public Text EscortStatusDetailText => escortStatusDetailText;
        public GameObject ScrutinyPromptRoot => scrutinyPromptRoot;
        public bool IsScrutinyPromptVisible => scrutinyPromptRoot != null && scrutinyPromptRoot.activeSelf;
        public Text ScrutinyTitleText => scrutinyTitleText;
        public Text ScrutinyHintText => scrutinyHintText;
        public GameObject FakeIntelPanelRoot => fakeIntelPanelRoot;
        public bool IsFakeIntelPanelVisible => fakeIntelPanelRoot != null && fakeIntelPanelRoot.activeSelf;
        public Button TransmitFakeIntelButton => transmitFakeIntelButton;

        /// <summary>
        /// Wires all minimal Town HUD UI references from UISceneBuilder or tests.
        /// </summary>
        public void ConfigureReferences(
            GameObject briefRoot,
            Text objectiveTxt,
            Text controlsTxt,
            GameObject propChipRoot,
            Image propAccentImg,
            Text propTxt,
            GameObject promptRoot,
            Image promptBg,
            Text primaryTxt,
            Text secondaryTxt,
            GameObject whisperBarRoot,
            CanvasGroup whisperGroup,
            Image whisperBg,
            Text speakerTxt,
            Text bodyTxt)
        {
            missionBriefRoot = briefRoot;
            missionObjectiveText = objectiveTxt;
            controlsLegendText = controlsTxt;
            heldPropChipRoot = propChipRoot;
            heldPropAccentImage = propAccentImg;
            heldPropText = propTxt;
            worldPromptRoot = promptRoot;
            worldPromptBackground = promptBg;
            primaryPromptText = primaryTxt;
            secondaryPromptText = secondaryTxt;
            whisperRoot = whisperBarRoot;
            whisperCanvasGroup = whisperGroup;
            whisperBackground = whisperBg;
            whisperSpeakerText = speakerTxt;
            whisperBodyText = bodyTxt;
        }

        public void ConfigureCrouchIndicator(GameObject indicator, RawImage propIcon = null) { crouchIndicatorRoot = indicator; heldPropIcon=propIcon; }
        public void ConfigureV4Panels(GameObject casualIndicator, GameObject escortRoot, Text escortTitle, Text escortDetail, RectTransform escortFill, Image escortFillGraphic,
            GameObject scrutinyRoot, Text scrutinyTitle, Text scrutinyHint, RectTransform scrutinyFill,
            GameObject fakeRoot, Button transmitButton)
        {
            actingCasualIndicatorRoot=casualIndicator; escortStatusRoot=escortRoot; escortStatusTitleText=escortTitle;
            escortStatusDetailText=escortDetail; escortSuspicionFill=escortFill; escortSuspicionFillImage=escortFillGraphic; scrutinyPromptRoot=scrutinyRoot;
            scrutinyTitleText=scrutinyTitle; scrutinyHintText=scrutinyHint; scrutinyCountdownFill=scrutinyFill;
            fakeIntelPanelRoot=fakeRoot; transmitFakeIntelButton=transmitButton;
        }

        private void Awake(){BindTransmitListener();}
        private void BindTransmitListener(){if(transmitListenerBound||transmitFakeIntelButton==null)return;transmitFakeIntelButton.onClick.AddListener(TransmitFakeIntel);transmitListenerBound=true;}

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnMissionStatusChanged += HandleMissionStatusChanged;
            GameEvents.OnHeldShelfItemChanged += HandleHeldItemChanged;
            GameEvents.OnInteractionPromptChanged += HandleInteractionPromptChanged;
            GameEvents.OnWhisperMessage += HandleWhisperMessage;
            GameEvents.OnGameEnded += HandleGameEnded;
            GameEvents.OnPlayerCrouchChanged += HandleCrouchChanged;
            GameEvents.OnPlayerActCasualChanged += HandleActCasualChanged;
            GameEvents.OnEscortStatusChanged += HandleEscortStatusChanged;
            GameEvents.OnPostPluckScrutinyUpdated += HandleScrutinyUpdated;
            GameEvents.OnFakeIntelStageUpdated += HandleFakeIntelUpdated;
        }

        private void OnDisable()
        {
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnMissionStatusChanged -= HandleMissionStatusChanged;
            GameEvents.OnHeldShelfItemChanged -= HandleHeldItemChanged;
            GameEvents.OnInteractionPromptChanged -= HandleInteractionPromptChanged;
            GameEvents.OnWhisperMessage -= HandleWhisperMessage;
            GameEvents.OnGameEnded -= HandleGameEnded;
            GameEvents.OnPlayerCrouchChanged -= HandleCrouchChanged;
            GameEvents.OnPlayerActCasualChanged -= HandleActCasualChanged;
            GameEvents.OnEscortStatusChanged -= HandleEscortStatusChanged;
            GameEvents.OnPostPluckScrutinyUpdated -= HandleScrutinyUpdated;
            GameEvents.OnFakeIntelStageUpdated -= HandleFakeIntelUpdated;
        }

        private void Start()
        {
            Font hudFont = controlsLegendText != null ? controlsLegendText.font : null;
            SkillHintHud.Attach(gameObject, hudFont);
            NpcMindReadBillboard.Attach(gameObject, hudFont);
            ApplyCampaignStyle();
            if (controlsLegendText != null)
            {
                controlsLegendText.text = DefaultControlsLegend;
            }

            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                HandlePhaseChanged(session.CurrentPhase);
                HandleMissionStatusChanged(session.GetMissionSnapshot());
                HandleHeldItemChanged(session.HeldPropItem);
                HandleEscortStatusChanged(session.GetEscortSnapshot());
                HandleScrutinyUpdated(session.GetScrutinySnapshot());
                HandleFakeIntelUpdated(session.GetFakeIntelSnapshot());
            }
            else
            {
                SetActiveIfChanged(missionBriefRoot, true);
                if (missionObjectiveText != null && string.IsNullOrEmpty(missionObjectiveText.text))
                {
                    lastObjectiveLine = DefaultObjectiveLine;
                    missionObjectiveText.text = DefaultObjectiveLine;
                }

                SetActiveIfChanged(heldPropChipRoot, false);
                SetActiveIfChanged(worldPromptRoot, false);
                SetActiveIfChanged(crouchIndicatorRoot,false);
                SetActiveIfChanged(actingCasualIndicatorRoot,false);
                SetActiveIfChanged(escortStatusRoot,false);
                SetActiveIfChanged(scrutinyPromptRoot,false);
                SetActiveIfChanged(fakeIntelPanelRoot,false);
                ClearWhisper();
            }
        }

        private void ApplyCampaignStyle()
        {
            UiCinematicSkin.ApplyPanel(missionBriefRoot);
            UiCinematicSkin.ApplyPanel(heldPropChipRoot);
            HideWorldPromptFrame();
            HideWhisperFrame();
            UiCinematicSkin.ApplyPanel(escortStatusRoot, true);
            UiCinematicSkin.ApplyPanel(scrutinyPromptRoot, true);
            UiCinematicSkin.ApplyPanel(fakeIntelPanelRoot, true);
        }

        private void Update()
        {
            if (whisperRemaining <= 0f)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            whisperRemaining -= dt;
            if (whisperRemaining <= 0f)
            {
                ClearWhisper();
                return;
            }

            if (whisperRemaining < FadeOutDuration && whisperCanvasGroup != null)
            {
                whisperCanvasGroup.alpha = Mathf.Clamp01(whisperRemaining / FadeOutDuration);
            }
        }

        private void HideWorldPromptFrame()
        {
            if (worldPromptBackground != null)
            {
                worldPromptBackground.sprite = null;
                worldPromptBackground.color = new Color(0f, 0f, 0f, 0f);
                worldPromptBackground.enabled = false;
                Outline[] frames = worldPromptBackground.GetComponents<Outline>();
                for (int i = 0; i < frames.Length; i++) { frames[i].enabled = false; }
            }

            StyleFramelessPromptText(primaryPromptText);
            StyleFramelessPromptText(secondaryPromptText);
        }

        private static void StyleFramelessPromptText(Text target)
        {
            if (target == null)
            {
                return;
            }

            target.verticalOverflow = VerticalWrapMode.Overflow;
            if (target.GetComponent<Shadow>() == null)
            {
                Shadow s = target.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.92f);
                s.effectDistance = new Vector2(1.5f, -1.5f);
            }
        }

        /// <summary>
        /// Immediately hides and clears any active whisper subtitle. Zero GC.
        /// </summary>
        private void HideWhisperFrame()
        {
            if (whisperBackground != null)
            {
                whisperBackground.sprite = null;
                whisperBackground.color = new Color(0f, 0f, 0f, 0f);
                Outline[] frames = whisperBackground.GetComponents<Outline>();
                for (int i = 0; i < frames.Length; i++) { frames[i].enabled = false; }
            }

            if (whisperBodyText != null && whisperBodyText.GetComponent<Shadow>() == null)
            {
                Shadow s = whisperBodyText.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.9f);
                s.effectDistance = new Vector2(2f, -2f);
            }
        }

        public void ClearWhisper()
        {
            whisperRemaining = 0f;
            if (whisperCanvasGroup != null)
            {
                whisperCanvasGroup.alpha = 0f;
            }

            SetActiveIfChanged(whisperRoot, false);
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (hasSyncedPhase && lastPhase == phase)
            {
                return;
            }

            hasSyncedPhase = true;
            lastPhase = phase;
            currentPhase = phase;

            bool showMissionBrief = phase == GamePhase.TownExploration || phase == GamePhase.LureLeadingToAlley || phase == GamePhase.PlantingFakeIntel;
            SetActiveIfChanged(missionBriefRoot, showMissionBrief);
            bool crouchBadgePhase=phase==GamePhase.TownExploration||phase==GamePhase.LureLeadingToAlley;
            SetActiveIfChanged(crouchIndicatorRoot, crouchBadgePhase && IsPlayerCrouching);
            SetActiveIfChanged(worldPromptRoot, false);
            SetActiveIfChanged(actingCasualIndicatorRoot, showMissionBrief && IsActingCasual && (phase==GamePhase.TownExploration || phase==GamePhase.LureLeadingToAlley));
            RefreshV4PanelVisibility();

            if (phase != GamePhase.TownExploration && phase != GamePhase.LureLeadingToAlley && phase != GamePhase.PlantingFakeIntel)
            {
                SetActiveIfChanged(worldPromptRoot, false);
                ClearWhisper();
            }

            bool allowHeldChip = phase == GamePhase.TownExploration || phase == GamePhase.LureLeadingToAlley || phase == GamePhase.PlantingFakeIntel;
            if (!allowHeldChip)
            {
                SetActiveIfChanged(heldPropChipRoot, false);
            }
            else if (hasSyncedHeldItem)
            {
                SetActiveIfChanged(heldPropChipRoot, lastHeldItem != ShelfItemType.None);
            }
        }

        private bool IsPlayerCrouching { get; set; }
        private bool IsActingCasual { get; set; }
        private void HandleCrouchChanged(bool crouching)
        {
            IsPlayerCrouching = crouching;
            SetActiveIfChanged(crouchIndicatorRoot, hasSyncedPhase && (lastPhase == GamePhase.TownExploration || lastPhase == GamePhase.LureLeadingToAlley) && crouching);
        }

        private void HandleActCasualChanged(bool acting)
        {
            IsActingCasual=acting;
            SetActiveIfChanged(actingCasualIndicatorRoot, acting && (currentPhase==GamePhase.TownExploration || currentPhase==GamePhase.LureLeadingToAlley));
        }

        private void HandleEscortStatusChanged(EscortStatusSnapshot snapshot)
        {
            escortSnapshot=snapshot;
            if(!snapshot.isActive){RefreshV4PanelVisibility();return;}
            string npcName=snapshot.npcName??string.Empty;
            if(escortStatusTitleText!=null&&!string.Equals(lastEscortName,npcName,StringComparison.Ordinal)){lastEscortName=npcName;escortStatusTitleText.text="พา "+npcName+" ไปยังตรอกหลังโรงหล่อ";}
            int suspicion=Mathf.Clamp(snapshot.suspicion,0,100);
            int warning=snapshot.isPlayerActingShady?2:snapshot.isTooFar?1:0;
            if(escortStatusDetailText!=null&&(lastEscortSuspicion!=suspicion||lastEscortWarning!=warning))
            {
                escortStatusDetailText.text=EscortDetailStrings[warning*101+suspicion];
                lastEscortSuspicion=suspicion;lastEscortWarning=warning;
            }
            if(escortSuspicionFill!=null){Vector3 s=escortSuspicionFill.localScale;s.x=suspicion/100f;escortSuspicionFill.localScale=s;}
            if(escortSuspicionFillImage!=null)escortSuspicionFillImage.color=Color.Lerp(SuspicionAmber,SuspicionCrimson,suspicion/100f);
            RefreshV4PanelVisibility();
        }

        private void HandleScrutinyUpdated(PostPluckScrutinySnapshot snapshot)
        {
            scrutinySnapshot=snapshot;
            int state=snapshot.isBreached?2:snapshot.isPlayerActingCasual?1:0;
            if(state!=lastScrutinyTextState)
            {
                if(scrutinyTitleText!=null) scrutinyTitleText.text=state==2?"เริ่มสงสัยแล้ว!":state==1?"ทำตัวให้เป็นปกติ — อย่ามีพิรุธ":"เป้าหมายหันกลับมาแล้ว!";
                if(scrutinyHintText!=null) scrutinyHintText.text=state==2?"กด [เว้นวรรค] ทันที!":state==1?"กลมกลืนไปจนกว่าเป้าหมายจะหันไปทางอื่น…":"กด [เว้นวรรค] เพื่อทำตัวให้เป็นปกติ!";
                lastScrutinyTextState=state;
            }
            if(scrutinyCountdownFill!=null){Vector3 s=scrutinyCountdownFill.localScale;s.x=snapshot.totalDuration>0f?Mathf.Clamp01(snapshot.timeRemaining/snapshot.totalDuration):0f;scrutinyCountdownFill.localScale=s;}
            RefreshV4PanelVisibility();
        }

        private void HandleFakeIntelUpdated(FakeIntelStageSnapshot snapshot){fakeIntelSnapshot=snapshot;RefreshV4PanelVisibility();}

        private void RefreshV4PanelVisibility()
        {
            SetActiveIfChanged(escortStatusRoot,currentPhase==GamePhase.LureLeadingToAlley&&escortSnapshot.isActive);
            SetActiveIfChanged(scrutinyPromptRoot,currentPhase==GamePhase.TownExploration&&scrutinySnapshot.isActive);
            SetActiveIfChanged(fakeIntelPanelRoot,currentPhase==GamePhase.PlantingFakeIntel&&fakeIntelSnapshot.isActive);
        }

        private void TransmitFakeIntel(){if(ServiceRegistry.TryGet(out ITownSessionController session))session.TransmitFakeIntel();}
        private static string[] BuildPercentStrings(){string[] result=new string[101];for(int i=0;i<result.Length;i++)result[i]=i.ToString(System.Globalization.CultureInfo.InvariantCulture)+"%";return result;}
        private static string[] BuildEscortDetailStrings(){string[] result=new string[303];string[] warnings={"ความระแวงเพิ่มขึ้น — เดินไปที่ประตูตะวันออก","อยู่ห่างเกินไป — เดินไปพร้อมเป้าหมาย!","ยืนขึ้น — หยุดย่อตัว!"};for(int w=0;w<3;w++)for(int i=0;i<101;i++)result[w*101+i]=PercentStrings[i]+"  ·  "+warnings[w];return result;}

        private void HandleMissionStatusChanged(MissionStatusSnapshot snapshot)
        {
            string line = !string.IsNullOrEmpty(snapshot.objectiveLine)
                ? snapshot.objectiveLine
                : DefaultObjectiveLine;

            if (string.Equals(line, lastObjectiveLine, StringComparison.Ordinal))
            {
                return;
            }

            lastObjectiveLine = line;
            if (missionObjectiveText != null)
            {
                missionObjectiveText.text = line;
            }
        }

        private void HandleHeldItemChanged(ShelfItemType itemType)
        {
            bool phaseBlocksChip = hasSyncedPhase && lastPhase != GamePhase.TownExploration && lastPhase != GamePhase.LureLeadingToAlley && lastPhase != GamePhase.PlantingFakeIntel;

            if (hasSyncedHeldItem && lastHeldItem == itemType)
            {
                SetActiveIfChanged(heldPropChipRoot, !phaseBlocksChip && itemType != ShelfItemType.None);
                return;
            }

            hasSyncedHeldItem = true;
            lastHeldItem = itemType;

            if (itemType == ShelfItemType.None)
            {
                SetActiveIfChanged(heldPropChipRoot, false);
                return;
            }

            if (heldPropText != null)
            {
                switch (itemType)
                {
                    case ShelfItemType.Coffee:
                        heldPropText.text = HeldCoffeeLabel;
                        break;
                    case ShelfItemType.Cigarette:
                        heldPropText.text = HeldCigaretteLabel;
                        break;
                    case ShelfItemType.Newspaper:
                        heldPropText.text = HeldNewspaperLabel;
                        break;
                    default:
                        heldPropText.text = string.Empty;
                        break;
                }
            }

            if (heldPropAccentImage != null)
            {
                switch (itemType)
                {
                    case ShelfItemType.Coffee:
                        heldPropAccentImage.color = AccentCoffeeColor;
                        break;
                    case ShelfItemType.Cigarette:
                        heldPropAccentImage.color = AccentCigaretteColor;
                        break;
                    case ShelfItemType.Newspaper:
                        heldPropAccentImage.color = AccentNewspaperColor;
                        break;
                }
            }

            if(heldPropIcon!=null){string path=itemType==ShelfItemType.Coffee?"Art/Icons/Icon_Coffee":itemType==ShelfItemType.Cigarette?"Art/Icons/Icon_Cigarette":"Art/Icons/Icon_Newspaper";Texture2D icon=Resources.Load<Texture2D>(path);heldPropIcon.texture=icon;heldPropIcon.enabled=icon!=null;}

            SetActiveIfChanged(heldPropChipRoot, !phaseBlocksChip);
        }

        private void HandleInteractionPromptChanged(InteractionPromptSnapshot snapshot)
        {
            bool allowedPhase=currentPhase==GamePhase.TownExploration||currentPhase==GamePhase.PlantingFakeIntel;
            if (!snapshot.hasPrompt || !allowedPhase)
            {
                SetActiveIfChanged(worldPromptRoot, false);
                return;
            }

            string primary = snapshot.primaryPrompt ?? string.Empty;
            string secondary = !string.IsNullOrEmpty(snapshot.secondaryPrompt)
                ? snapshot.secondaryPrompt
                : (snapshot.blockedReason ?? string.Empty);

            if (string.IsNullOrWhiteSpace(primary) && string.IsNullOrWhiteSpace(secondary))
            {
                SetActiveIfChanged(worldPromptRoot, false);
                return;
            }

            bool wasActive = IsWorldPromptVisible;
            SetActiveIfChanged(worldPromptRoot, true);

            if (!wasActive || !string.Equals(primary, lastPrimaryPrompt, StringComparison.Ordinal))
            {
                lastPrimaryPrompt = primary;
                if (primaryPromptText != null)
                {
                    primaryPromptText.text = primary;
                    primaryPromptText.gameObject.SetActive(!string.IsNullOrWhiteSpace(primary));
                }
            }

            if (!wasActive || !string.Equals(secondary, lastSecondaryPrompt, StringComparison.Ordinal))
            {
                lastSecondaryPrompt = secondary;
                if (secondaryPromptText != null)
                {
                    secondaryPromptText.text = secondary;
                    secondaryPromptText.gameObject.SetActive(!string.IsNullOrWhiteSpace(secondary));
                }
            }

            if (!wasActive || snapshot.isBehindTarget != lastPromptBehindState)
            {
                lastPromptBehindState = snapshot.isBehindTarget;
                if (worldPromptBackground != null && worldPromptBackground.enabled)
                {
                    worldPromptBackground.enabled = false;
                }
            }
        }

        private void HandleWhisperMessage(WhisperMessage msg)
        {
            if (string.IsNullOrEmpty(msg.text))
            {
                return;
            }

            if (hasSyncedPhase && lastPhase != GamePhase.TownExploration && lastPhase != GamePhase.LureLeadingToAlley && lastPhase != GamePhase.PlantingFakeIntel)
            {
                return;
            }

            if (whisperSpeakerText != null)
            {
                whisperSpeakerText.text = msg.speaker ?? string.Empty;
                whisperSpeakerText.color = msg.isWarning
                    ? SpeakerWarningColor
                    : (msg.isMindRead ? SpeakerMindReadColor : SpeakerNormalColor);
            }

            if (whisperBodyText != null)
            {
                whisperBodyText.text = msg.text;
            }

            HideWhisperFrame();

            float baseDuration = msg.durationSeconds > 0.1f ? msg.durationSeconds : DefaultWhisperDuration;
            float readable = 3f + msg.text.Length * 0.09f;
            if (msg.isMindRead) { readable = Mathf.Max(readable, 9f); }
            whisperRemaining = Mathf.Max(baseDuration, readable);
            if (whisperCanvasGroup != null)
            {
                whisperCanvasGroup.alpha = 1f;
            }

            SetActiveIfChanged(whisperRoot, true);
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            SetActiveIfChanged(missionBriefRoot, false);
            SetActiveIfChanged(heldPropChipRoot, false);
            SetActiveIfChanged(worldPromptRoot, false);
            SetActiveIfChanged(escortStatusRoot,false);
            SetActiveIfChanged(scrutinyPromptRoot,false);
            SetActiveIfChanged(fakeIntelPanelRoot,false);
            ClearWhisper();
        }

        private static void SetActiveIfChanged(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }
    }
}
