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

        private const string DefaultObjectiveLine = "Roam plaza: observe residents & sneak behind to expose the Spy.";
        private const string DefaultControlsLegend = "WASD  C Crouch  Tab Notes";

        private const string HeldCoffeeLabel = "Holding: Hot Coffee";
        private const string HeldCigaretteLabel = "Holding: Cigarette";
        private const string HeldNewspaperLabel = "Holding: Newspaper";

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

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnMissionStatusChanged += HandleMissionStatusChanged;
            GameEvents.OnHeldShelfItemChanged += HandleHeldItemChanged;
            GameEvents.OnInteractionPromptChanged += HandleInteractionPromptChanged;
            GameEvents.OnWhisperMessage += HandleWhisperMessage;
            GameEvents.OnGameEnded += HandleGameEnded;
            GameEvents.OnPlayerCrouchChanged += HandleCrouchChanged;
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
        }

        private void Start()
        {
            if (controlsLegendText != null)
            {
                controlsLegendText.text = DefaultControlsLegend;
            }

            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                HandlePhaseChanged(session.CurrentPhase);
                HandleMissionStatusChanged(session.GetMissionSnapshot());
                HandleHeldItemChanged(session.HeldPropItem);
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
                ClearWhisper();
            }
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

        /// <summary>
        /// Immediately hides and clears any active whisper subtitle. Zero GC.
        /// </summary>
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

            bool showMissionBrief = phase == GamePhase.TownExploration;
            SetActiveIfChanged(missionBriefRoot, showMissionBrief);
            SetActiveIfChanged(crouchIndicatorRoot, showMissionBrief && IsPlayerCrouching);

            if (phase != GamePhase.TownExploration)
            {
                SetActiveIfChanged(worldPromptRoot, false);
                ClearWhisper();
            }

            bool allowHeldChip = phase == GamePhase.TownExploration;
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
        private void HandleCrouchChanged(bool crouching)
        {
            IsPlayerCrouching = crouching;
            SetActiveIfChanged(crouchIndicatorRoot, hasSyncedPhase && lastPhase == GamePhase.TownExploration && crouching);
        }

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
            bool phaseBlocksChip = hasSyncedPhase && lastPhase != GamePhase.TownExploration;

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
            if (!snapshot.hasPrompt || (hasSyncedPhase && lastPhase != GamePhase.TownExploration))
            {
                SetActiveIfChanged(worldPromptRoot, false);
                return;
            }

            string primary = snapshot.primaryPrompt ?? string.Empty;
            string secondary = !string.IsNullOrEmpty(snapshot.secondaryPrompt)
                ? snapshot.secondaryPrompt
                : (snapshot.blockedReason ?? string.Empty);

            bool wasActive = IsWorldPromptVisible;
            SetActiveIfChanged(worldPromptRoot, true);

            if (!wasActive || !string.Equals(primary, lastPrimaryPrompt, StringComparison.Ordinal))
            {
                lastPrimaryPrompt = primary;
                if (primaryPromptText != null)
                {
                    primaryPromptText.text = primary;
                }
            }

            if (!wasActive || !string.Equals(secondary, lastSecondaryPrompt, StringComparison.Ordinal))
            {
                lastSecondaryPrompt = secondary;
                if (secondaryPromptText != null)
                {
                    secondaryPromptText.text = secondary;
                    secondaryPromptText.gameObject.SetActive(!string.IsNullOrEmpty(secondary));
                }
            }

            if (!wasActive || snapshot.isBehindTarget != lastPromptBehindState)
            {
                lastPromptBehindState = snapshot.isBehindTarget;
                if (worldPromptBackground != null)
                {
                    worldPromptBackground.color = snapshot.isBehindTarget
                        ? PromptStealthBgColor
                        : PromptNormalBgColor;
                }
            }
        }

        private void HandleWhisperMessage(WhisperMessage msg)
        {
            if (string.IsNullOrEmpty(msg.text))
            {
                return;
            }

            if (hasSyncedPhase && lastPhase != GamePhase.TownExploration)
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

            if (whisperBackground != null)
            {
                whisperBackground.color = msg.isWarning
                    ? WhisperWarningBgColor
                    : (msg.isMindRead ? WhisperMindReadBgColor : WhisperNormalBgColor);
            }

            whisperRemaining = msg.durationSeconds > 0.1f ? msg.durationSeconds : DefaultWhisperDuration;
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
