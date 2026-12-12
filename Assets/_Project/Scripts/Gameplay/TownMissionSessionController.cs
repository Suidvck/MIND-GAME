using System;
using System.Collections.Generic;
using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Orchestrates the Semi-Open-World Cold War Town District campaign & mission loop:
    /// MainMenu, ChapterSelect (Ch.1/Ch.2/locked Ch.3), IntroCutscene, 6 simultaneous residents,
    /// world prop gathering, dialogue observation, stealth extractions, Back Alley combat, and Restart.
    /// </summary>
    public sealed class TownMissionSessionController : MonoBehaviour, ITownSessionController, ICampaignFlowController
    {
        private static readonly Vector3 DefaultPlayerSpawn = new Vector3(0.0f, 0.0f, -11.5f);

        [Header("Configuration Assets")]
        [SerializeField] private NpcQueueConfigSO townDistrictConfig;
        [SerializeField] private CombatConfigSO combatConfig;
        [SerializeField] private ChapterCatalogSO chapterCatalog;

        [Header("Town Gameplay Controllers")]
        [SerializeField] private TownPlayerController playerController;
        [SerializeField] private TownInteractionController interactionController;
        [SerializeField] private StealthExtractionController stealthExtractionController;
        [SerializeField] private CutsceneDirectorController cutsceneDirector;
        [SerializeField] private BackroomCombatController backroomCombatController;
        [SerializeField] private TownNpcAgent[] npcAgents = Array.Empty<TownNpcAgent>();

        [Header("Spawn Anchors")]
        [SerializeField] private Transform playerSpawnPoint;
        [SerializeField] private Transform alleyPlayerSpawnPoint;
        [SerializeField] private Transform alleyEnemySpawnPoint;

        [Header("Optional Scene Service Sources")]
        [SerializeField] private MonoBehaviour doorControllerSource;
        [SerializeField] private MonoBehaviour cameraControllerSource;
        [SerializeField] private MonoBehaviour combatVisualSource;

        [Header("Boot Options")]
        [SerializeField] private bool autoStartOnStart = true;

        private readonly List<ITownNpcController> townNpcInterfaces = new List<ITownNpcController>(6);
        private readonly List<MindReadLogEntry> collectedIntel = new List<MindReadLogEntry>(24);
        private readonly List<ChapterDefinitionData> resolvedChapters = new List<ChapterDefinitionData>(4);

        private IDoorController doorController;
        private ITownCameraController cameraController;
        private ICinematicCameraController cinematicCamera;
        private ICombatVisualController combatVisual;
        private NpcQueueConfigSO runtimeFallbackTownConfig;
        private CombatConfigSO runtimeFallbackCombatConfig;

        private Action cachedCutsceneCompletedAction;
        private ChapterDefinitionData activeChapter;
        private TownNpcAgent activeCombatNpc;
        private string activeDialogueLine = string.Empty;
        private bool spyIdentified;
        private string identifiedSpyName = string.Empty;

        public GamePhase CurrentPhase { get; private set; } = GamePhase.Boot;
        public GameZone CurrentZone { get; private set; } = GameZone.TownDistrict;
        public ShelfItemType HeldPropItem { get; private set; } = ShelfItemType.None;
        public string ActiveDialogueNpcId { get; private set; } = string.Empty;
        public bool IsShowingLureBaits { get; private set; }
        public int SpiesEliminatedCount { get; private set; }
        public int TotalSpiesCount { get; private set; }
        public IReadOnlyList<ITownNpcController> TownNpcs => townNpcInterfaces;
        public NpcQueueConfigSO ActiveConfig => ResolveTownConfig();
        public CombatConfigSO ActiveCombatConfig => ResolveCombatConfig();
        public TownPlayerController PlayerController => playerController;
        public ChapterDefinitionData ActiveChapter => activeChapter;

        public string ActiveChapterId => activeChapter != null ? (activeChapter.chapterId ?? string.Empty) : string.Empty;
        public bool HasActiveOperation { get; private set; }
        public IReadOnlyList<ChapterDefinitionData> Chapters
        {
            get
            {
                EnsureChaptersLoaded();
                return resolvedChapters;
            }
        }

        private void Awake()
        {
            ServiceRegistry.Register<ITownSessionController>(this);
            ServiceRegistry.Register<ICampaignFlowController>(this);
            cachedCutsceneCompletedAction = HandleIntroCutsceneCompleted;
            ResolveDoor();
            ResolveCameraController();
            ResolveCinematicCamera();
            ResolveCombatVisual();
        }

        private void Start()
        {
            if (autoStartOnStart && CurrentPhase == GamePhase.Boot)
            {
                EnterBootMainMenu();
            }
        }

        private void OnDestroy()
        {
            ServiceRegistry.Unregister<ITownSessionController>(this);
            ServiceRegistry.Unregister<ICampaignFlowController>(this);
            if (runtimeFallbackTownConfig != null)
            {
                DestroyImmediate(runtimeFallbackTownConfig);
                runtimeFallbackTownConfig = null;
            }

            if (runtimeFallbackCombatConfig != null)
            {
                DestroyImmediate(runtimeFallbackCombatConfig);
                runtimeFallbackCombatConfig = null;
            }
        }

        /// <summary>
        /// Wires all Town District session configs, gameplay controllers, spawns, and scene service interfaces.
        /// </summary>
        public void ConfigureReferences(
            NpcQueueConfigSO townCfg,
            CombatConfigSO combatCfg,
            TownPlayerController player,
            TownInteractionController interaction,
            StealthExtractionController stealth,
            BackroomCombatController combat,
            TownNpcAgent[] npcs,
            Transform townPlayerSpawn,
            Transform alleyPlayerSpawn,
            Transform alleyEnemySpawn,
            MonoBehaviour doorComponent = null,
            MonoBehaviour townCameraComponent = null,
            MonoBehaviour combatVisualComponent = null,
            bool startAutomatically = true,
            ChapterCatalogSO chapterCatalogAsset = null,
            CutsceneDirectorController cutsceneDirectorComponent = null)
        {
            townDistrictConfig = townCfg;
            combatConfig = combatCfg;
            playerController = player;
            interactionController = interaction;
            stealthExtractionController = stealth;
            backroomCombatController = combat;
            npcAgents = npcs ?? Array.Empty<TownNpcAgent>();
            playerSpawnPoint = townPlayerSpawn;
            alleyPlayerSpawnPoint = alleyPlayerSpawn;
            alleyEnemySpawnPoint = alleyEnemySpawn;
            doorControllerSource = doorComponent;
            cameraControllerSource = townCameraComponent;
            combatVisualSource = combatVisualComponent;
            doorController = doorComponent as IDoorController;
            cameraController = townCameraComponent as ITownCameraController;
            cinematicCamera = townCameraComponent as ICinematicCameraController;
            combatVisual = combatVisualComponent as ICombatVisualController;
            autoStartOnStart = startAutomatically;

            if (chapterCatalogAsset != null)
            {
                chapterCatalog = chapterCatalogAsset;
            }

            if (cutsceneDirectorComponent != null)
            {
                cutsceneDirector = cutsceneDirectorComponent;
            }

            if (cachedCutsceneCompletedAction == null)
            {
                cachedCutsceneCompletedAction = HandleIntroCutsceneCompleted;
            }

            for (int i = 0; i < npcAgents.Length; i++)
            {
                if (npcAgents[i] != null)
                {
                    npcAgents[i].SetSessionController(this);
                }
            }

            ServiceRegistry.Register<ITownSessionController>(this);
            ServiceRegistry.Register<ICampaignFlowController>(this);
        }

        /// <summary>
        /// Wires the v3 Campaign catalog and Intro Cutscene director separately when using legacy ConfigureReferences.
        /// </summary>
        public void ConfigureCampaignReferences(ChapterCatalogSO catalog, CutsceneDirectorController director)
        {
            chapterCatalog = catalog;
            cutsceneDirector = director;
            resolvedChapters.Clear();
            EnsureChaptersLoaded();
            ServiceRegistry.Register<ICampaignFlowController>(this);
        }

        public void OpenMainMenu()
        {
            if (CurrentPhase == GamePhase.Boot)
            {
                EnterBootMainMenu();
                return;
            }

            CleanupUiBeforeMenu();
            if (CurrentPhase == GamePhase.IntroCutscene)
            {
                cutsceneDirector?.StopCutsceneSilently();
                HasActiveOperation = false;
            }
            else if (CurrentPhase == GamePhase.GameOverWin || CurrentPhase == GamePhase.GameOverLose)
            {
                HasActiveOperation = false;
            }

            playerController?.SetMovementLocked(true);
            ResolveCinematicCamera()?.EnterMenuOrbit();

            CurrentPhase = GamePhase.MainMenu;
            PlayAudio(AudioCueType.UiClick);
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseMenuStateChanged(CurrentPhase);
        }

        public void OpenChapterSelect()
        {
            if (CurrentPhase == GamePhase.Boot)
            {
                EnterBootMainMenu();
            }

            CleanupUiBeforeMenu();
            if (CurrentPhase == GamePhase.IntroCutscene)
            {
                cutsceneDirector?.StopCutsceneSilently();
                HasActiveOperation = false;
            }
            else if (CurrentPhase == GamePhase.GameOverWin || CurrentPhase == GamePhase.GameOverLose)
            {
                HasActiveOperation = false;
            }

            EnsureChaptersLoaded();
            playerController?.SetMovementLocked(true);
            ResolveCinematicCamera()?.EnterMenuOrbit();

            CurrentPhase = GamePhase.ChapterSelect;
            PlayAudio(AudioCueType.UiClick);
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseMenuStateChanged(CurrentPhase);
        }

        public void ResumeActiveOperation()
        {
            if (!HasActiveOperation)
            {
                return;
            }

            if (CurrentPhase != GamePhase.MainMenu && CurrentPhase != GamePhase.ChapterSelect)
            {
                return;
            }

            PlayAudio(AudioCueType.MenuConfirm);

            if (CurrentZone == GameZone.BackAlley &&
                backroomCombatController != null &&
                backroomCombatController.IsCombatActive)
            {
                ResolveCameraController()?.EnterAlleyCombatFraming();
                CurrentPhase = GamePhase.AlleyCombat;
                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseMenuStateChanged(CurrentPhase);
                return;
            }

            CurrentZone = GameZone.TownDistrict;
            playerController?.SetMovementLocked(false);

            ITownCameraController cam = ResolveCameraController();
            if (cam != null)
            {
                if (playerController != null)
                {
                    cam.SetExploreTarget(playerController.PlayerTransform);
                }

                cam.SetCameraInputEnabled(true);
            }

            ResolveCinematicCamera()?.ExitCinematicToExplore();

            CurrentPhase = GamePhase.TownExploration;
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseMenuStateChanged(CurrentPhase);
        }

        public void StartChapter(string chapterId, bool playCutscene = true)
        {
            EnsureChaptersLoaded();
            ChapterDefinitionData targetChapter = FindChapterOrDefault(chapterId);
            if (targetChapter == null)
            {
                return;
            }

            if (targetChapter.isLocked)
            {
                PlayAudio(AudioCueType.ItemGiveReject);
                string lockedText = !string.IsNullOrEmpty(targetChapter.lockedReason)
                    ? targetChapter.lockedReason
                    : "CLASSIFIED — THIS OPERATION IS LOCKED.";
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = "Command",
                    text = lockedText,
                    isMindRead = false,
                    isWarning = true,
                    durationSeconds = 3.5f
                });
                return;
            }

            cutsceneDirector?.StopCutsceneSilently();

            activeChapter = targetChapter;
            HasActiveOperation = true;

            bool hasCutsceneBeats = playCutscene &&
                                    cutsceneDirector != null &&
                                    activeChapter.cutsceneBeats != null &&
                                    activeChapter.cutsceneBeats.Length > 0;

            PrepareTownWorldForChapter(activeChapter, lockPlayer: hasCutsceneBeats, enterExploreCamera: !hasCutsceneBeats);

            PlayAudio(AudioCueType.MenuConfirm);
            GameEvents.RaiseChapterStarted(activeChapter);
            GameEvents.RaiseHeldShelfItemChanged(ShelfItemType.None);
            GameEvents.RaisePlayerCrouchChanged(false);
            GameEvents.RaiseDialogueOverlayUpdated(BuildClosedDialogueSnapshot());
            GameEvents.RaiseZoneChanged(CurrentZone);

            if (hasCutsceneBeats)
            {
                CurrentPhase = GamePhase.IntroCutscene;
                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseMenuStateChanged(CurrentPhase);
                GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());

                if (cachedCutsceneCompletedAction == null)
                {
                    cachedCutsceneCompletedAction = HandleIntroCutsceneCompleted;
                }

                cutsceneDirector.StartCutscene(activeChapter, cachedCutsceneCompletedAction);
                return;
            }

            CurrentPhase = GamePhase.TownExploration;
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseMenuStateChanged(CurrentPhase);
            GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
            RaiseBriefingWhisperForActiveChapter();
        }

        public void AdvanceCutsceneBeat()
        {
            if (CurrentPhase == GamePhase.IntroCutscene)
            {
                cutsceneDirector?.AdvanceBeat();
            }
        }

        public void SkipCutscene()
        {
            if (CurrentPhase == GamePhase.IntroCutscene)
            {
                cutsceneDirector?.Skip();
            }
        }

        public void QuitApplication()
        {
            PlayAudio(AudioCueType.UiClick);
            if (!Application.isEditor && !Application.isBatchMode)
            {
                Application.Quit();
            }
        }

        public CutsceneOverlaySnapshot GetCutsceneSnapshot()
        {
            return cutsceneDirector != null ? cutsceneDirector.GetSnapshot() : default;
        }

        public ITownNpcController GetNpcById(string npcId)
        {
            return FindNpcAgentById(npcId);
        }

        public TownNpcAgent FindNpcAgentById(string npcId)
        {
            if (string.IsNullOrEmpty(npcId) || npcAgents == null)
            {
                return null;
            }

            for (int i = 0; i < npcAgents.Length; i++)
            {
                TownNpcAgent npc = npcAgents[i];
                if (npc != null &&
                    npc.Profile != null &&
                    string.Equals(npc.Profile.npcId, npcId, StringComparison.Ordinal))
                {
                    return npc;
                }
            }

            return null;
        }

        public void PickUpTownProp(ShelfItemType itemType)
        {
            if (CurrentPhase != GamePhase.TownExploration || CurrentZone != GameZone.TownDistrict)
            {
                return;
            }

            if (itemType == ShelfItemType.None)
            {
                HeldPropItem = ShelfItemType.None;
                playerController?.SetHeldPropVisual(ShelfItemType.None);
                GameEvents.RaiseHeldShelfItemChanged(ShelfItemType.None);
                return;
            }

            HeldPropItem = itemType;
            playerController?.SetHeldPropVisual(itemType);
            PlayAudio(AudioCueType.ShelfPickup);
            GameEvents.RaiseHeldShelfItemChanged(HeldPropItem);
            GameEvents.RaiseWhisperMessage(new WhisperMessage
            {
                speaker = "Pocket",
                text = $"Picked up {itemType}. Walk up to a resident and press [G] to give or [E] to talk.",
                isMindRead = false,
                isWarning = false,
                durationSeconds = 3.5f
            });
        }

        public void OpenDialogueWithNpc(string npcId)
        {
            if (CurrentPhase != GamePhase.TownExploration || CurrentZone != GameZone.TownDistrict)
            {
                return;
            }

            TownNpcAgent npc = FindNpcAgentById(npcId);
            if (npc == null ||
                npc.Profile == null ||
                npc.IsEliminated ||
                npc.BehaviorState == NpcBehaviorState.InCombat ||
                npc.BehaviorState == NpcBehaviorState.WalkingToAlley)
            {
                return;
            }

            ActiveDialogueNpcId = npc.Profile.npcId;
            IsShowingLureBaits = false;
            activeDialogueLine = npc.Profile.greetingLine ?? string.Empty;

            playerController?.SetMovementLocked(true);
            if (playerController != null)
            {
                npc.EnterConversation(playerController.WorldPosition);
            }

            CurrentPhase = GamePhase.DialogueOverlay;
            PlayAudio(AudioCueType.DialogueBlip);
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseDialogueOverlayUpdated(BuildOpenDialogueSnapshot(npc));
        }

        public void CloseDialogue()
        {
            if (CurrentPhase != GamePhase.DialogueOverlay)
            {
                return;
            }

            TownNpcAgent npc = FindNpcAgentById(ActiveDialogueNpcId);
            npc?.ExitConversation();

            ActiveDialogueNpcId = string.Empty;
            IsShowingLureBaits = false;
            activeDialogueLine = string.Empty;

            playerController?.SetMovementLocked(false);
            CurrentPhase = GamePhase.TownExploration;
            PlayAudio(AudioCueType.UiClick);
            GameEvents.RaiseDialogueOverlayUpdated(BuildClosedDialogueSnapshot());
            GameEvents.RaisePhaseChanged(CurrentPhase);
        }

        public void RequestSmallTalkObservation()
        {
            if (CurrentPhase != GamePhase.DialogueOverlay)
            {
                return;
            }

            TownNpcAgent npc = FindNpcAgentById(ActiveDialogueNpcId);
            if (npc == null)
            {
                return;
            }

            IsShowingLureBaits = false;
            activeDialogueLine = npc.GetNextObservationLine();
            PlayAudio(AudioCueType.DialogueBlip);
            GameEvents.RaiseDialogueOverlayUpdated(BuildOpenDialogueSnapshot(npc));
        }

        public void GiveHeldItemToNpc(string npcId)
        {
            if (CurrentZone != GameZone.TownDistrict ||
                (CurrentPhase != GamePhase.TownExploration && CurrentPhase != GamePhase.DialogueOverlay))
            {
                return;
            }

            TownNpcAgent npc = FindNpcAgentById(npcId);
            if (npc == null ||
                npc.Profile == null ||
                npc.IsEliminated ||
                npc.BehaviorState == NpcBehaviorState.InCombat ||
                npc.BehaviorState == NpcBehaviorState.WalkingToAlley)
            {
                return;
            }

            if (HeldPropItem == ShelfItemType.None)
            {
                if (CurrentPhase == GamePhase.DialogueOverlay)
                {
                    activeDialogueLine = "You are not carrying any item from the plaza stalls.";
                    GameEvents.RaiseDialogueOverlayUpdated(BuildOpenDialogueSnapshot(npc));
                }
                else
                {
                    GameEvents.RaiseWhisperMessage(new WhisperMessage
                    {
                        speaker = "Inspector",
                        text = "Pick up Coffee, Newspaper, or Cigarette from a plaza stall first ([E]).",
                        isMindRead = false,
                        isWarning = false,
                        durationSeconds = 3.0f
                    });
                }

                return;
            }

            ShelfItemType givenItem = HeldPropItem;
            HeldPropItem = ShelfItemType.None;
            playerController?.SetHeldPropVisual(ShelfItemType.None);
            GameEvents.RaiseHeldShelfItemChanged(ShelfItemType.None);

            NpcQueueConfigSO cfg = ResolveTownConfig();
            if (npc.Profile.cravingItem == givenItem)
            {
                PlayAudio(AudioCueType.ItemGiveMatch);
                npc.ApplyDistraction(cfg.cravingDistractDuration);
                npc.ModifyStats(-cfg.cravingSuspicionDrop, cfg.cravingTrustGain, true, true);

                string matchMsg = $"{npc.Profile.displayName} loves the {givenItem}! Distracted for {cfg.cravingDistractDuration:F0}s (Trust +{cfg.cravingTrustGain}).";
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = npc.Profile.displayName,
                    text = matchMsg,
                    isMindRead = false,
                    isWarning = false,
                    durationSeconds = 4.2f
                });

                if (CurrentPhase == GamePhase.DialogueOverlay &&
                    string.Equals(ActiveDialogueNpcId, npc.Profile.npcId, StringComparison.Ordinal))
                {
                    activeDialogueLine = $"Thank you — this {givenItem} is exactly what I needed!";
                    GameEvents.RaiseDialogueOverlayUpdated(BuildOpenDialogueSnapshot(npc));
                }

                return;
            }

            PlayAudio(AudioCueType.ItemGiveReject);
            npc.ModifyStats(cfg.wrongItemSuspicionGain, 0, true, false);
            if (CurrentPhase == GamePhase.GameOverLose)
            {
                return;
            }

            string rejectMsg = $"{npc.Profile.displayName} does not want {givenItem}. (+{cfg.wrongItemSuspicionGain} Suspicion)";
            GameEvents.RaiseWhisperMessage(new WhisperMessage
            {
                speaker = npc.Profile.displayName,
                text = rejectMsg,
                isMindRead = false,
                isWarning = true,
                durationSeconds = 3.8f
            });

            if (CurrentPhase == GamePhase.DialogueOverlay &&
                string.Equals(ActiveDialogueNpcId, npc.Profile.npcId, StringComparison.Ordinal))
            {
                activeDialogueLine = $"Keep your {givenItem}. What game are you playing?";
                GameEvents.RaiseDialogueOverlayUpdated(BuildOpenDialogueSnapshot(npc));
            }
        }

        public void OpenLureSelectionInDialogue()
        {
            if (CurrentPhase != GamePhase.DialogueOverlay)
            {
                return;
            }

            TownNpcAgent npc = FindNpcAgentById(ActiveDialogueNpcId);
            if (npc == null)
            {
                return;
            }

            IsShowingLureBaits = true;
            PlayAudio(AudioCueType.UiClick);
            GameEvents.RaiseDialogueOverlayUpdated(BuildOpenDialogueSnapshot(npc));
        }

        public void BackFromLureSelection()
        {
            if (CurrentPhase != GamePhase.DialogueOverlay)
            {
                return;
            }

            TownNpcAgent npc = FindNpcAgentById(ActiveDialogueNpcId);
            if (npc == null)
            {
                return;
            }

            IsShowingLureBaits = false;
            PlayAudio(AudioCueType.UiClick);
            GameEvents.RaiseDialogueOverlayUpdated(BuildOpenDialogueSnapshot(npc));
        }

        public void SelectLureBaitForActiveNpc(int optionIndex)
        {
            if (CurrentPhase != GamePhase.DialogueOverlay || CurrentZone != GameZone.TownDistrict)
            {
                return;
            }

            TownNpcAgent npc = FindNpcAgentById(ActiveDialogueNpcId);
            if (npc == null || npc.Profile == null)
            {
                return;
            }

            LureBaitOption[] baits = npc.Profile.lureBaits;
            if (baits == null || optionIndex < 0 || optionIndex >= baits.Length || baits[optionIndex] == null)
            {
                return;
            }

            LureBaitOption chosen = baits[optionIndex];
            IsShowingLureBaits = false;

            if (chosen.isCorrectMatch)
            {
                ActiveDialogueNpcId = string.Empty;
                activeDialogueLine = string.Empty;
                GameEvents.RaiseDialogueOverlayUpdated(BuildClosedDialogueSnapshot());

                if (HeldPropItem != ShelfItemType.None)
                {
                    HeldPropItem = ShelfItemType.None;
                    playerController?.SetHeldPropVisual(ShelfItemType.None);
                    GameEvents.RaiseHeldShelfItemChanged(ShelfItemType.None);
                }

                GameEvents.RaiseLureResolved(true, chosen.reactionDialogue);
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = npc.Profile.displayName,
                    text = chosen.reactionDialogue,
                    isMindRead = false,
                    isWarning = false,
                    durationSeconds = 3.8f
                });

                CurrentPhase = GamePhase.LureLeadingToAlley;
                GameEvents.RaisePhaseChanged(CurrentPhase);

                IDoorController door = ResolveDoor();
                door?.SetDoorState(true, false);
                PlayAudio(AudioCueType.DoorOpen);

                CombatConfigSO combatCfg = ResolveCombatConfig();
                Vector3 playerAlleyPos = alleyPlayerSpawnPoint != null
                    ? alleyPlayerSpawnPoint.position
                    : combatCfg.alleyPlayerSpawn;
                Vector3 enemyAlleyPos = alleyEnemySpawnPoint != null
                    ? alleyEnemySpawnPoint.position
                    : combatCfg.alleyEnemySpawn;

                if (playerController != null)
                {
                    playerController.SetCrouching(false);
                    playerController.SetAlleyGateUnlocked(true);
                    playerController.TeleportTo(playerAlleyPos, 90f);
                    playerController.SetMovementLocked(true);
                }

                activeCombatNpc = npc;
                npc.EnterAlleyCombat(enemyAlleyPos);

                door?.SetDoorState(false, true);
                PlayAudio(AudioCueType.DoorLock);

                backroomCombatController?.PositionCombatantsAtSpawns(playerAlleyPos, enemyAlleyPos);

                CurrentZone = GameZone.BackAlley;
                GameEvents.RaiseZoneChanged(CurrentZone);

                ResolveCameraController()?.EnterAlleyCombatFraming();

                CurrentPhase = GamePhase.AlleyCombat;
                GameEvents.RaisePhaseChanged(CurrentPhase);
                backroomCombatController?.StartCombat(npc.Profile, npc.HasTier3CombatBuff);
                return;
            }

            PlayAudio(AudioCueType.ItemGiveReject);
            GameEvents.RaiseLureResolved(false, chosen.reactionDialogue);
            GameEvents.RaiseWhisperMessage(new WhisperMessage
            {
                speaker = npc.Profile.displayName,
                text = chosen.reactionDialogue,
                isMindRead = false,
                isWarning = true,
                durationSeconds = 4.0f
            });

            NpcQueueConfigSO cfg = ResolveTownConfig();
            npc.ModifyStats(cfg.wrongBaitSuspicionGain, 0, true, false);
            if (CurrentPhase == GamePhase.DialogueOverlay)
            {
                activeDialogueLine = chosen.reactionDialogue ?? string.Empty;
                GameEvents.RaiseDialogueOverlayUpdated(BuildOpenDialogueSnapshot(npc));
            }
        }

        public StealAttemptOutcome AttemptPluckHair(string npcId)
        {
            if (CurrentPhase != GamePhase.TownExploration ||
                CurrentZone != GameZone.TownDistrict ||
                stealthExtractionController == null)
            {
                return StealAttemptOutcome.InvalidState;
            }

            TownNpcAgent npc = FindNpcAgentById(npcId);
            if (npc == null)
            {
                return StealAttemptOutcome.InvalidState;
            }

            Vector3 playerPos = playerController != null ? playerController.WorldPosition : Vector3.zero;
            Vector3 playerForward = playerController != null ? playerController.Forward : Vector3.forward;
            float crouchMult = playerController != null ? playerController.VisionRangeMultiplier : 1.0f;

            playerController?.PlayStealthGesture(StealthActionType.PluckHair);

            StealAttemptOutcome outcome = stealthExtractionController.AttemptPluckHair(
                npc,
                playerPos,
                playerForward,
                crouchMult,
                ResolveTownConfig(),
                out MindReadLogEntry entry,
                out bool entryCreated);

            if (entryCreated)
            {
                collectedIntel.Add(entry);
                GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
            }

            return outcome;
        }

        public StealAttemptOutcome AttemptPickpocket(string npcId)
        {
            if (CurrentPhase != GamePhase.TownExploration ||
                CurrentZone != GameZone.TownDistrict ||
                stealthExtractionController == null)
            {
                return StealAttemptOutcome.InvalidState;
            }

            TownNpcAgent npc = FindNpcAgentById(npcId);
            if (npc == null)
            {
                return StealAttemptOutcome.InvalidState;
            }

            Vector3 playerPos = playerController != null ? playerController.WorldPosition : Vector3.zero;
            Vector3 playerForward = playerController != null ? playerController.Forward : Vector3.forward;
            float crouchMult = playerController != null ? playerController.VisionRangeMultiplier : 1.0f;

            playerController?.PlayStealthGesture(StealthActionType.Pickpocket);

            StealAttemptOutcome outcome = stealthExtractionController.AttemptPickpocket(
                npc,
                playerPos,
                playerForward,
                crouchMult,
                ResolveTownConfig(),
                out MindReadLogEntry entry,
                out bool entryCreated);

            if (entryCreated)
            {
                collectedIntel.Add(entry);
                if (entry.tier == MindReadTier.Tier2Personal &&
                    npc.Profile != null &&
                    npc.Profile.role == NpcRole.Spy)
                {
                    spyIdentified = true;
                    identifiedSpyName = npc.Profile.displayName ?? string.Empty;
                }

                GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
            }

            return outcome;
        }

        public void HandlePublicCombatViolation()
        {
            if (CurrentPhase == GamePhase.GameOverWin || CurrentPhase == GamePhase.GameOverLose)
            {
                return;
            }

            if (CurrentZone == GameZone.TownDistrict)
            {
                TriggerLoss(
                    GameEndReason.PublicCombatViolation,
                    "Public Combat Violation! Drawing weapons in the Town District blows your cover.");
            }
        }

        public void HandleNpcSuspicionMaxed(TownNpcAgent npc)
        {
            if (CurrentPhase == GamePhase.GameOverWin || CurrentPhase == GamePhase.GameOverLose)
            {
                return;
            }

            if (CurrentZone != GameZone.TownDistrict)
            {
                return;
            }

            string who = npc != null && npc.Profile != null ? npc.Profile.displayName : "A resident";
            TriggerLoss(
                GameEndReason.SuspicionMaxed,
                $"{who} reached 100% Suspicion! Security alert triggered.");
        }

        public void CompleteAlleyCombat(bool playerWon)
        {
            if (CurrentPhase != GamePhase.AlleyCombat)
            {
                return;
            }

            if (!playerWon)
            {
                TriggerLoss(
                    GameEndReason.PlayerDefeated,
                    "You were defeated in Back Alley close-quarters combat.");
                return;
            }

            if (activeCombatNpc != null &&
                activeCombatNpc.Profile != null &&
                activeCombatNpc.Profile.role == NpcRole.Civilian)
            {
                TriggerLoss(
                    GameEndReason.KilledCivilian,
                    $"You killed an innocent civilian ({activeCombatNpc.Profile.displayName}) in the Back Alley!");
                return;
            }

            activeCombatNpc?.MarkEliminated();
            activeCombatNpc = null;
            SpiesEliminatedCount++;
            GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());

            if (SpiesEliminatedCount >= Mathf.Max(1, TotalSpiesCount))
            {
                backroomCombatController?.StopCombat();
                HasActiveOperation = false;
                CurrentPhase = GamePhase.GameOverWin;
                PlayAudio(AudioCueType.Victory);
                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseMenuStateChanged(CurrentPhase);
                GameEvents.RaiseGameEnded(
                    true,
                    GameEndReason.AllThreatsNeutralized,
                    $"Mission Complete! Neutralized {SpiesEliminatedCount} spy threat(s) in the Back Alley without harming civilians.");
                return;
            }

            // Return to Town District if additional spies remain in future expansions
            backroomCombatController?.StopCombat();
            ResolveCombatVisual()?.ResetVisuals();
            ResolveDoor()?.SetDoorState(false, true);

            if (playerController != null)
            {
                playerController.SetAlleyGateUnlocked(false);
                playerController.SetMovementLocked(false);
                Vector3 townReturnPos = playerSpawnPoint != null ? playerSpawnPoint.position : DefaultPlayerSpawn;
                float townReturnYaw = playerSpawnPoint != null ? playerSpawnPoint.eulerAngles.y : 0f;
                playerController.TeleportTo(townReturnPos, townReturnYaw);
            }

            CurrentZone = GameZone.TownDistrict;
            GameEvents.RaiseZoneChanged(CurrentZone);
            ResolveCameraController()?.ExitAlleyCombatFraming();
            CurrentPhase = GamePhase.TownExploration;
            GameEvents.RaisePhaseChanged(CurrentPhase);
        }

        public void TriggerLoss(GameEndReason reason, string detail)
        {
            if (CurrentPhase == GamePhase.GameOverWin || CurrentPhase == GamePhase.GameOverLose)
            {
                return;
            }

            backroomCombatController?.StopCombat();

            if (!string.IsNullOrEmpty(ActiveDialogueNpcId))
            {
                FindNpcAgentById(ActiveDialogueNpcId)?.ExitConversation();
            }

            ActiveDialogueNpcId = string.Empty;
            IsShowingLureBaits = false;
            activeDialogueLine = string.Empty;

            if (HeldPropItem != ShelfItemType.None)
            {
                HeldPropItem = ShelfItemType.None;
                playerController?.SetHeldPropVisual(ShelfItemType.None);
                GameEvents.RaiseHeldShelfItemChanged(ShelfItemType.None);
            }

            playerController?.SetMovementLocked(true);
            HasActiveOperation = false;
            CurrentPhase = GamePhase.GameOverLose;
            PlayAudio(AudioCueType.Defeat);
            GameEvents.RaiseDialogueOverlayUpdated(BuildClosedDialogueSnapshot());
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseMenuStateChanged(CurrentPhase);
            GameEvents.RaiseGameEnded(false, reason, detail);
        }

        public void RestartGame()
        {
            EnsureChaptersLoaded();
            if (activeChapter == null || activeChapter.isLocked)
            {
                activeChapter = FindChapterOrDefault(string.Empty);
            }

            cutsceneDirector?.StopCutsceneSilently();
            PrepareTownWorldForChapter(activeChapter, lockPlayer: false, enterExploreCamera: true);
            HasActiveOperation = true;
            CurrentZone = GameZone.TownDistrict;
            CurrentPhase = GamePhase.TownExploration;

            if (activeChapter != null)
            {
                GameEvents.RaiseChapterStarted(activeChapter);
            }

            GameEvents.RaiseHeldShelfItemChanged(ShelfItemType.None);
            GameEvents.RaisePlayerCrouchChanged(false);
            GameEvents.RaiseDialogueOverlayUpdated(BuildClosedDialogueSnapshot());
            GameEvents.RaiseZoneChanged(CurrentZone);
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseMenuStateChanged(CurrentPhase);
            GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
            RaiseBriefingWhisperForActiveChapter();
        }

        public MissionStatusSnapshot GetMissionSnapshot()
        {
            int remaining = Mathf.Max(0, TotalSpiesCount - SpiesEliminatedCount);
            string chapterPrefix = activeChapter != null ? $"CH.0{activeChapter.chapterNumber}: " : string.Empty;
            string objective;
            if (CurrentPhase == GamePhase.GameOverWin)
            {
                objective = $"{chapterPrefix}Spy neutralized — District secure.";
            }
            else if (CurrentPhase == GamePhase.AlleyCombat)
            {
                objective = $"{chapterPrefix}Neutralize the suspect in Back Alley 1v1 combat.";
            }
            else if (spyIdentified)
            {
                objective = $"{chapterPrefix}Spy identified ({identifiedSpyName}) — Lure into the Back Alley.";
            }
            else
            {
                objective = $"{chapterPrefix}Observe crowd & sneak behind ([F]/[R]) to expose the Spy.";
            }

            return new MissionStatusSnapshot
            {
                objectiveLine = objective,
                spiesRemaining = remaining,
                totalSpies = TotalSpiesCount,
                discoveredClueCount = collectedIntel.Count,
                spyIdentified = spyIdentified,
                identifiedSpyName = identifiedSpyName
            };
        }

        public IReadOnlyList<MindReadLogEntry> GetCollectedIntel()
        {
            return collectedIntel;
        }

        private void EnterBootMainMenu()
        {
            EnsureChaptersLoaded();
            activeChapter = FindChapterOrDefault(string.Empty);
            cutsceneDirector?.StopCutsceneSilently();

            PrepareTownWorldForChapter(activeChapter, lockPlayer: true, enterExploreCamera: false);
            HasActiveOperation = false;
            CurrentZone = GameZone.TownDistrict;
            CurrentPhase = GamePhase.MainMenu;

            ResolveCinematicCamera()?.EnterMenuOrbit();

            if (activeChapter != null)
            {
                GameEvents.RaiseChapterStarted(activeChapter);
            }

            GameEvents.RaiseHeldShelfItemChanged(ShelfItemType.None);
            GameEvents.RaisePlayerCrouchChanged(false);
            GameEvents.RaiseDialogueOverlayUpdated(BuildClosedDialogueSnapshot());
            GameEvents.RaiseZoneChanged(CurrentZone);
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseMenuStateChanged(CurrentPhase);
            GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
        }

        private void PrepareTownWorldForChapter(ChapterDefinitionData chapter, bool lockPlayer, bool enterExploreCamera)
        {
            ServiceRegistry.Register<ITownSessionController>(this);
            ServiceRegistry.Register<ICampaignFlowController>(this);

            backroomCombatController?.StopCombat();
            backroomCombatController?.ResetPlayerForRestart();
            ResolveCombatVisual()?.ResetVisuals();
            ResolveDoor()?.SetDoorState(false, true);

            collectedIntel.Clear();
            townNpcInterfaces.Clear();
            activeCombatNpc = null;
            ActiveDialogueNpcId = string.Empty;
            IsShowingLureBaits = false;
            activeDialogueLine = string.Empty;
            HeldPropItem = ShelfItemType.None;
            SpiesEliminatedCount = 0;
            spyIdentified = false;
            identifiedSpyName = string.Empty;

            NpcQueueConfigSO townCfg = ResolveTownConfig();
            List<NpcProfileData> profiles = ResolveTownProfilesForChapter(townCfg, chapter);

            int spyCount = 0;
            for (int i = 0; i < profiles.Count; i++)
            {
                if (profiles[i] != null && profiles[i].role == NpcRole.Spy)
                {
                    spyCount++;
                }
            }
            TotalSpiesCount = Mathf.Max(1, spyCount);

            float rangeOverride = chapter != null ? chapter.visionRangeOverride : 0f;
            float angleOverride = chapter != null ? chapter.visionHalfAngleOverride : 0f;

            if (npcAgents != null)
            {
                for (int i = 0; i < npcAgents.Length; i++)
                {
                    TownNpcAgent agent = npcAgents[i];
                    if (agent == null)
                    {
                        continue;
                    }

                    NpcProfileData profile = i < profiles.Count ? profiles[i] : null;
                    if (profile == null)
                    {
                        continue;
                    }

                    agent.SetSessionController(this);
                    agent.Initialize(profile, townCfg);
                    if (rangeOverride > 0f || angleOverride > 0f)
                    {
                        agent.SetVisionOverride(rangeOverride, angleOverride);
                    }

                    townNpcInterfaces.Add(agent);
                }
            }

            if (playerController != null)
            {
                Vector3 spawnPos = playerSpawnPoint != null ? playerSpawnPoint.position : DefaultPlayerSpawn;
                float spawnYaw = playerSpawnPoint != null ? playerSpawnPoint.eulerAngles.y : 0f;
                playerController.SetAlleyGateUnlocked(false);
                playerController.SetCrouching(false);
                playerController.SetHeldPropVisual(ShelfItemType.None);
                playerController.TeleportTo(spawnPos, spawnYaw);
                playerController.SetMovementLocked(lockPlayer);
            }

            ITownCameraController cam = ResolveCameraController();
            if (cam != null && playerController != null)
            {
                cam.SetExploreTarget(playerController.PlayerTransform);
            }

            if (enterExploreCamera)
            {
                if (cam != null)
                {
                    cam.ExitAlleyCombatFraming();
                    cam.SetCameraInputEnabled(true);
                    if (cam is ICameraRigController rig)
                    {
                        rig.SnapToZone(GameZone.TownDistrict);
                    }
                }

                ResolveCinematicCamera()?.ExitCinematicToExplore();
            }

            CurrentZone = GameZone.TownDistrict;
            interactionController?.RefreshPromptCaches();
        }

        private void HandleIntroCutsceneCompleted()
        {
            if (CurrentPhase != GamePhase.IntroCutscene)
            {
                return;
            }

            playerController?.SetMovementLocked(false);

            ITownCameraController cam = ResolveCameraController();
            if (cam != null)
            {
                if (playerController != null)
                {
                    cam.SetExploreTarget(playerController.PlayerTransform);
                }

                cam.ExitAlleyCombatFraming();
                cam.SetCameraInputEnabled(true);
            }

            ResolveCinematicCamera()?.ExitCinematicToExplore();

            CurrentPhase = GamePhase.TownExploration;
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseMenuStateChanged(CurrentPhase);
            GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
            RaiseBriefingWhisperForActiveChapter();
        }

        private void CleanupUiBeforeMenu()
        {
            if (!string.IsNullOrEmpty(ActiveDialogueNpcId))
            {
                FindNpcAgentById(ActiveDialogueNpcId)?.ExitConversation();
                ActiveDialogueNpcId = string.Empty;
                IsShowingLureBaits = false;
                activeDialogueLine = string.Empty;
                GameEvents.RaiseDialogueOverlayUpdated(BuildClosedDialogueSnapshot());
            }
        }

        private void RaiseBriefingWhisperForActiveChapter()
        {
            string text = activeChapter != null && string.Equals(activeChapter.chapterId, "ch2_winter_courier", StringComparison.Ordinal)
                ? "Winter Courier: Viktor is cleared. Watch wider sightlines and expose the new spy with [F] Hair / [R] Pickpocket."
                : "Roam the plaza, talk to residents, and sneak behind them ([F] Hair / [R] Pickpocket) to expose the Spy.";

            GameEvents.RaiseWhisperMessage(new WhisperMessage
            {
                speaker = activeChapter != null ? activeChapter.title : "Briefing",
                text = text,
                isMindRead = false,
                isWarning = false,
                durationSeconds = 4.5f
            });
        }

        private void EnsureChaptersLoaded()
        {
            if (resolvedChapters.Count > 0)
            {
                return;
            }

            if (chapterCatalog != null && chapterCatalog.chapters != null && chapterCatalog.chapters.Count > 0)
            {
                for (int i = 0; i < chapterCatalog.chapters.Count; i++)
                {
                    ChapterDefinitionData src = chapterCatalog.chapters[i];
                    if (src != null)
                    {
                        resolvedChapters.Add(src.Clone());
                    }
                }
            }

            if (resolvedChapters.Count == 0)
            {
                List<ChapterDefinitionData> defaults = DefaultSampleNpcFactory.CreateDefaultChapterCatalog();
                for (int i = 0; i < defaults.Count; i++)
                {
                    resolvedChapters.Add(defaults[i]);
                }
            }
        }

        private ChapterDefinitionData FindChapterOrDefault(string chapterId)
        {
            EnsureChaptersLoaded();

            if (!string.IsNullOrEmpty(chapterId))
            {
                for (int i = 0; i < resolvedChapters.Count; i++)
                {
                    ChapterDefinitionData ch = resolvedChapters[i];
                    if (ch != null && string.Equals(ch.chapterId, chapterId, StringComparison.Ordinal))
                    {
                        return ch;
                    }
                }

                return null;
            }

            for (int i = 0; i < resolvedChapters.Count; i++)
            {
                ChapterDefinitionData ch = resolvedChapters[i];
                if (ch != null && !ch.isLocked)
                {
                    return ch;
                }
            }

            return resolvedChapters.Count > 0 ? resolvedChapters[0] : null;
        }

        private List<NpcProfileData> ResolveTownProfilesForChapter(NpcQueueConfigSO townCfg, ChapterDefinitionData chapter)
        {
            List<NpcProfileData> resolved = new List<NpcProfileData>(6);
            if (townCfg != null && townCfg.npcProfiles != null)
            {
                for (int i = 0; i < townCfg.npcProfiles.Count; i++)
                {
                    NpcProfileSO so = townCfg.npcProfiles[i];
                    if (so != null)
                    {
                        resolved.Add(so.ToRuntimeData());
                    }
                }
            }

            if (resolved.Count == 0)
            {
                resolved = DefaultSampleNpcFactory.CreateDefaultTownNpcList();
            }

            bool isChapter2 = chapter != null &&
                              string.Equals(chapter.chapterId, "ch2_winter_courier", StringComparison.Ordinal);

            if (isChapter2)
            {
                for (int i = 0; i < resolved.Count; i++)
                {
                    NpcProfileData profile = resolved[i];
                    if (profile == null)
                    {
                        continue;
                    }

                    if (string.Equals(profile.npcId, "npc_civilian_elena", StringComparison.Ordinal))
                    {
                        resolved[i] = DefaultSampleNpcFactory.CreateSpyElenaChapter2();
                    }
                    else if (string.Equals(profile.npcId, "npc_spy_viktor", StringComparison.Ordinal))
                    {
                        resolved[i] = DefaultSampleNpcFactory.CreateCivilianViktorChapter2();
                    }
                }
            }

            return resolved;
        }

        private DialogueOverlaySnapshot BuildOpenDialogueSnapshot(TownNpcAgent npc)
        {
            return new DialogueOverlaySnapshot
            {
                isOpen = true,
                npcId = npc.Profile.npcId,
                npcName = npc.Profile.displayName,
                coverStory = npc.Profile.coverStory,
                currentLine = activeDialogueLine,
                heldItem = HeldPropItem,
                showingLureBaits = IsShowingLureBaits,
                lureBaits = npc.Profile.lureBaits
            };
        }

        private static DialogueOverlaySnapshot BuildClosedDialogueSnapshot()
        {
            return new DialogueOverlaySnapshot
            {
                isOpen = false,
                npcId = string.Empty,
                npcName = string.Empty,
                coverStory = string.Empty,
                currentLine = string.Empty,
                heldItem = ShelfItemType.None,
                showingLureBaits = false,
                lureBaits = Array.Empty<LureBaitOption>()
            };
        }

        private NpcQueueConfigSO ResolveTownConfig()
        {
            if (townDistrictConfig != null)
            {
                return townDistrictConfig;
            }

            if (runtimeFallbackTownConfig == null)
            {
                runtimeFallbackTownConfig = ScriptableObject.CreateInstance<NpcQueueConfigSO>();
                DefaultSampleNpcFactory.ApplyDefaultTownDistrictTuning(runtimeFallbackTownConfig);
            }

            return runtimeFallbackTownConfig;
        }

        private CombatConfigSO ResolveCombatConfig()
        {
            if (combatConfig != null)
            {
                return combatConfig;
            }

            if (runtimeFallbackCombatConfig == null)
            {
                runtimeFallbackCombatConfig = ScriptableObject.CreateInstance<CombatConfigSO>();
                DefaultSampleNpcFactory.ApplyDefaultCombatTuning(runtimeFallbackCombatConfig);
            }

            return runtimeFallbackCombatConfig;
        }

        private IDoorController ResolveDoor()
        {
            if (doorController is UnityEngine.Object unityObj && unityObj == null)
            {
                doorController = null;
            }

            if (doorController == null && doorControllerSource != null)
            {
                doorController = doorControllerSource as IDoorController;
            }

            if (doorController == null)
            {
                ServiceRegistry.TryGet(out doorController);
            }

            return doorController;
        }

        private ITownCameraController ResolveCameraController()
        {
            if (cameraController is UnityEngine.Object unityObj && unityObj == null)
            {
                cameraController = null;
            }

            if (cameraController == null && cameraControllerSource != null)
            {
                cameraController = cameraControllerSource as ITownCameraController;
            }

            if (cameraController == null)
            {
                ServiceRegistry.TryGet(out cameraController);
            }

            return cameraController;
        }

        private ICinematicCameraController ResolveCinematicCamera()
        {
            if (cinematicCamera is UnityEngine.Object unityObj && unityObj == null)
            {
                cinematicCamera = null;
            }

            if (cinematicCamera == null && cameraControllerSource != null)
            {
                cinematicCamera = cameraControllerSource as ICinematicCameraController;
            }

            if (cinematicCamera == null)
            {
                ServiceRegistry.TryGet(out cinematicCamera);
            }

            return cinematicCamera;
        }

        private ICombatVisualController ResolveCombatVisual()
        {
            if (combatVisual is UnityEngine.Object unityObj && unityObj == null)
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

        private static void PlayAudio(AudioCueType cue)
        {
            if (ServiceRegistry.TryGet(out IAudioService audio))
            {
                audio.PlayCue(cue);
            }
        }
    }
}
