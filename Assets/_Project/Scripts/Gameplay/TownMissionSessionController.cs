using System;
using System.Collections.Generic;
using MindGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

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
        private static readonly Vector3 AlleyDeadDropPosition = new Vector3(23.0f, 0.0f, 2.8f);
        private const int MaxTrackedVerdicts = 12;
        private const string EscortWhisperSpeaker = "ผู้ถูกชักจูง";
        private const string EscortMilestone50Text = "เดี๋ยวก่อน... ทำไมเราถึงกำลังไปที่ประตูโรงหล่อเก่า?";
        private const string EscortMilestone75Text = "นี่เหมือนกับดัก! รีบเข้าไปในตรอกก่อนที่พวกเขาจะหนี!";
        private const string EscortTooFarText = "อยู่ใกล้เป้าหมายไว้ การเดินนำห่างเกินไปจะเพิ่มความระแวง!";
        private const string FakeIntelPacketTitle = "ปฏิบัติการแบล็กไวร์ — แพ็กเก็ตรหัสลวง";
        private const string FakeIntelPacketDescription = "วางรหัสลวงการเคลื่อนกำลังที่จุดส่งของในตรอกหลัง เพื่อทำให้กองบัญชาการศัตรูเข้าใจผิด";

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
        private readonly string[] verdictNpcIds = new string[MaxTrackedVerdicts];
        private readonly IntelVerdictTag[] verdictTags = new IntelVerdictTag[MaxTrackedVerdicts];
        private int verdictCount;

        private IDoorController doorController;
        private ITownCameraController cameraController;
        private ICinematicCameraController cinematicCamera;
        private ICombatVisualController combatVisual;
        private NpcQueueConfigSO runtimeFallbackTownConfig;
        private CombatConfigSO runtimeFallbackCombatConfig;

        private Action cachedCutsceneCompletedAction;
        private ChapterDefinitionData activeChapter;
        private TownNpcAgent activeCombatNpc;
        private TownNpcAgent activeEscortNpc;
        private string activeDialogueLine = string.Empty;
        private bool spyIdentified;
        private string identifiedSpyName = string.Empty;
        private GamePhase pausedOperationPhase = GamePhase.TownExploration;

        private float escortElapsedSeconds;
        private bool escortMilestone50Sent;
        private bool escortMilestone75Sent;
        private float escortSeparationWhisperCooldown;
        private float escortSnapshotTimer;
        private int lastEscortSuspicion = -1;
        private bool lastEscortTooFar;
        private bool lastEscortShady;
        private EscortStatusSnapshot currentEscortSnapshot;
        private FakeIntelStageSnapshot currentFakeIntelSnapshot;
        private const int PoliceEscapeLimit = 3;
        private const float QteBeatSeconds = 0.8f;
        private const float PoliceEscapeSeconds = 6f;
        private static readonly string[] QteDirections = { "up", "right", "down", "left" };
        private readonly string[] activeQteDirections = new string[3];
        private TownNpcAgent activeQteNpc;
        private float qteTimeRemaining;
        private int qteBeat;
        private bool qteCompleting;
        private bool policePursuitActive;
        private TownNpcAgent policeReportNpc;
        private int successfulEscapes;
        private float pursuitEscapeProgress;
        private float pursuitSnapshotTimer;

        public GamePhase CurrentPhase { get; private set; } = GamePhase.Boot;
        public GameZone CurrentZone { get; private set; } = GameZone.TownDistrict;
        public ShelfItemType HeldPropItem { get; private set; } = ShelfItemType.None;
        public string ActiveDialogueNpcId { get; private set; } = string.Empty;
        public string ActiveEscortNpcId => activeEscortNpc != null && activeEscortNpc.Profile != null
            ? activeEscortNpc.Profile.npcId
            : string.Empty;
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

        private void Update()
        {
            TickSession(Time.deltaTime);
        }

        public void TickSession(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (CurrentPhase == GamePhase.TheftQuickTimeEvent)
            {
                TickTheftQte(deltaTime);
            }
            else if (CurrentPhase == GamePhase.PolicePursuit && policePursuitActive)
            {
                TickPolicePursuit(deltaTime);
            }
            else if (CurrentPhase == GamePhase.LureLeadingToAlley && activeEscortNpc != null)
            {
                TickEscortSession(deltaTime);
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

            RecordPausedOperationPhaseIfApplicable();
            CleanupUiBeforeMenu();
            if (CurrentPhase == GamePhase.IntroCutscene)
            {
                cutsceneDirector?.StopCutsceneSilently();
                HasActiveOperation = false;
                pausedOperationPhase = GamePhase.TownExploration;
            }
            else if (CurrentPhase == GamePhase.GameOverWin || CurrentPhase == GamePhase.GameOverLose)
            {
                HasActiveOperation = false;
                pausedOperationPhase = GamePhase.TownExploration;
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

            RecordPausedOperationPhaseIfApplicable();
            CleanupUiBeforeMenu();
            if (CurrentPhase == GamePhase.IntroCutscene)
            {
                cutsceneDirector?.StopCutsceneSilently();
                HasActiveOperation = false;
                pausedOperationPhase = GamePhase.TownExploration;
            }
            else if (CurrentPhase == GamePhase.GameOverWin || CurrentPhase == GamePhase.GameOverLose)
            {
                HasActiveOperation = false;
                pausedOperationPhase = GamePhase.TownExploration;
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

            if (pausedOperationPhase == GamePhase.PlantingFakeIntel && currentFakeIntelSnapshot.isActive)
            {
                CurrentZone = GameZone.BackAlley;
                if (playerController != null)
                {
                    playerController.SetAlleyGateUnlocked(false);
                    playerController.SetConfinedToBackAlley(true);
                    playerController.SetMovementLocked(false);
                }

                ITownCameraController plantCam = ResolveCameraController();
                if (plantCam != null)
                {
                    if (playerController != null)
                    {
                        plantCam.SetExploreTarget(playerController.PlayerTransform);
                    }

                    plantCam.ExitAlleyCombatFraming();
                    plantCam.SetCameraInputEnabled(true);
                }

                ResolveCinematicCamera()?.ExitCinematicToExplore();

                CurrentPhase = GamePhase.PlantingFakeIntel;
                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseMenuStateChanged(CurrentPhase);
                GameEvents.RaiseFakeIntelStageUpdated(currentFakeIntelSnapshot);
                return;
            }

            if (pausedOperationPhase == GamePhase.LureLeadingToAlley &&
                activeEscortNpc != null &&
                !activeEscortNpc.IsEliminated)
            {
                CurrentZone = GameZone.TownDistrict;
                if (playerController != null)
                {
                    playerController.SetConfinedToBackAlley(false);
                    playerController.SetAlleyGateUnlocked(true);
                    playerController.SetMovementLocked(false);
                }

                ITownCameraController escortCam = ResolveCameraController();
                if (escortCam != null)
                {
                    if (playerController != null)
                    {
                        escortCam.SetExploreTarget(playerController.PlayerTransform);
                    }

                    escortCam.SetCameraInputEnabled(true);
                }

                ResolveCinematicCamera()?.ExitCinematicToExplore();

                CurrentPhase = GamePhase.LureLeadingToAlley;
                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseMenuStateChanged(CurrentPhase);
                GameEvents.RaiseEscortStatusChanged(currentEscortSnapshot);
                return;
            }

            if (pausedOperationPhase == GamePhase.TheftQuickTimeEvent && activeQteNpc != null)
            {
                playerController?.SetMovementLocked(true);
                CurrentPhase = GamePhase.TheftQuickTimeEvent;
                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseMenuStateChanged(CurrentPhase);
                PublishQteSnapshot();
                return;
            }

            if (pausedOperationPhase == GamePhase.PolicePursuit && policePursuitActive)
            {
                playerController?.SetMovementLocked(false);
                CurrentPhase = GamePhase.PolicePursuit;
                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseMenuStateChanged(CurrentPhase);
                PublishPursuitSnapshot(pursuitEscapeProgress, false, float.MaxValue);
                return;
            }

            CurrentZone = GameZone.TownDistrict;
            playerController?.SetConfinedToBackAlley(false);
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
                    : "ลับสุดยอด — ปฏิบัติการนี้ยังไม่ปลดล็อก";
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
            GameEvents.RaisePlayerActCasualChanged(false);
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
                text = $"เก็บ{itemType}แล้ว เข้าใกล้ชาวเมืองแล้วกด [G] เพื่อมอบให้ หรือ [E] เพื่อพูดคุย",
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

            if (playerController != null)
            {
                playerController.SetActingCasual(false);
                playerController.SetMovementLocked(true);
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
                    activeDialogueLine = "คุณยังไม่มีของจากแผงขายของในลานกลางเมือง";
                    GameEvents.RaiseDialogueOverlayUpdated(BuildOpenDialogueSnapshot(npc));
                }
                else
                {
                    GameEvents.RaiseWhisperMessage(new WhisperMessage
                    {
                        speaker = "ผู้ตรวจการณ์",
                        text = "ไปเก็บกาแฟ หนังสือพิมพ์ หรือบุหรี่จากแผงขายของก่อน ([E])",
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

                string matchMsg = $"{npc.Profile.displayName} ชอบ{givenItem}! เบี่ยงเบนความสนใจ {cfg.cravingDistractDuration:F0} วินาที (ความไว้ใจ +{cfg.cravingTrustGain})";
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

            string rejectMsg = $"{npc.Profile.displayName} ไม่ต้องการ{givenItem} (ความระแวง +{cfg.wrongItemSuspicionGain})";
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

                IDoorController door = ResolveDoor();
                door?.SetDoorState(true, false);
                PlayAudio(AudioCueType.DoorOpen);

                if (playerController != null)
                {
                    playerController.SetAlleyGateUnlocked(true);
                    playerController.SetConfinedToBackAlley(false);
                    playerController.SetCrouching(false);
                    playerController.SetActingCasual(false);
                    playerController.SetMovementLocked(false);
                }

                ResolveCameraController()?.SetCameraInputEnabled(true);

                CurrentZone = GameZone.TownDistrict;
                CurrentPhase = GamePhase.LureLeadingToAlley;
                pausedOperationPhase = GamePhase.LureLeadingToAlley;

                activeEscortNpc = npc;
                escortElapsedSeconds = 0f;
                escortMilestone50Sent = false;
                escortMilestone75Sent = false;
                escortSeparationWhisperCooldown = 0f;
                escortSnapshotTimer = 0f;
                lastEscortSuspicion = -1;
                lastEscortTooFar = false;
                lastEscortShady = false;

                npc.BeginEscortWalk();

                NpcQueueConfigSO escortCfg = ResolveTownConfig();
                Vector3 playerPos = playerController != null ? playerController.WorldPosition : npc.WorldPosition;
                float distToGate = ComputeDistanceToAlleyGate(escortCfg, playerPos);
                PublishEscortSnapshot(npc, escortCfg.escortBaseSuspicionRatePerSec, isTooFar: false, isShady: false, distToGate, force: true);

                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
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

            playerController?.SetActingCasual(false);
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
            if (CurrentPhase != GamePhase.TownExploration || CurrentZone != GameZone.TownDistrict ||
                stealthExtractionController == null) return StealAttemptOutcome.InvalidState;
            TownNpcAgent npc = FindNpcAgentById(npcId);
            if (npc == null) return StealAttemptOutcome.InvalidState;

            Vector3 playerPos = playerController != null ? playerController.WorldPosition : Vector3.zero;
            Vector3 playerForward = playerController != null ? playerController.Forward : Vector3.forward;
            float crouchMult = playerController != null ? playerController.VisionRangeMultiplier : 1.0f;
            playerController?.PlayStealthGesture(StealthActionType.Pickpocket);
            StealAttemptOutcome outcome = stealthExtractionController.AttemptPickpocket(
                npc, playerPos, playerForward, crouchMult, ResolveTownConfig(),
                out MindReadLogEntry entry, out bool entryCreated);
            if (entryCreated)
            {
                collectedIntel.Add(entry);
                if (entry.tier == MindReadTier.Tier2Personal && npc.Profile != null && npc.Profile.role == NpcRole.Spy)
                {
                    spyIdentified = true;
                    identifiedSpyName = npc.Profile.displayName ?? string.Empty;
                }
                GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
            }
            if (outcome == StealAttemptOutcome.FailedCaughtLooking) StartCivilianOrSpyResponse(npc);
            return outcome;
        }

        public StealAttemptOutcome RequestPickpocket(string npcId)
        {
            if (CurrentPhase != GamePhase.TownExploration ||
                CurrentZone != GameZone.TownDistrict ||
                stealthExtractionController == null)
            {
                return StealAttemptOutcome.InvalidState;
            }

            TownNpcAgent npc = FindNpcAgentById(npcId);
            if (npc == null) return StealAttemptOutcome.InvalidState;

            Vector3 playerPos = playerController != null ? playerController.WorldPosition : Vector3.zero;
            Vector3 playerForward = playerController != null ? playerController.Forward : Vector3.forward;
            float crouchMult = playerController != null ? playerController.VisionRangeMultiplier : 1.0f;

            if (!IsEligibleForTheftQte(npc, playerPos, crouchMult))
            {
                StealAttemptOutcome directOutcome = stealthExtractionController.AttemptPickpocket(npc, playerPos, playerForward, crouchMult,
                    ResolveTownConfig(), out _, out _);
                if (directOutcome == StealAttemptOutcome.FailedCaughtLooking) StartCivilianOrSpyResponse(npc);
                return directOutcome;
            }

            BeginTheftQte(npc);
            return StealAttemptOutcome.InvalidState;
        }

        private bool IsEligibleForTheftQte(TownNpcAgent npc, Vector3 playerPos, float crouchMult)
        {
            if (npc == null || npc.Profile == null || npc.IsEliminated ||
                npc.BehaviorState == NpcBehaviorState.InCombat || npc.BehaviorState == NpcBehaviorState.WalkingToAlley)
                return false;
            NpcQueueConfigSO cfg = ResolveTownConfig();
            float reach = cfg != null ? cfg.stealthReachRange : 2.25f;
            if (!npc.IsPointInBehindStealthArc(playerPos, reach) || npc.IsPointInVisionCone(playerPos, crouchMult))
                return false;
            return !npc.PocketEvidenceStolen ? npc.CanPickpocketTier2(cfg) : !npc.WeaponIntelStolen && npc.CanPickpocketTier3(cfg);
        }

        private void BeginTheftQte(TownNpcAgent npc)
        {
            activeQteNpc = npc;
            qteBeat = 0;
            qteTimeRemaining = QteBeatSeconds;
            qteCompleting = false;
            int seed = (npc.Profile.npcId != null ? npc.Profile.npcId.GetHashCode() : 0) ^ Time.frameCount;
            for (int i = 0; i < activeQteDirections.Length; i++)
            {
                seed = unchecked(seed * 1103515245 + 12345);
                int index = (int)((uint)seed % 4u);
                if (i > 0 && activeQteDirections[i - 1] == QteDirections[index]) index = (index + 1) % 4;
                activeQteDirections[i] = QteDirections[index];
            }
            playerController?.SetMovementLocked(true);
            CurrentPhase = GamePhase.TheftQuickTimeEvent;
            GameEvents.RaisePhaseChanged(CurrentPhase);
            ResolveCameraController()?.TriggerShake(0.06f, 0.18f);
            PlayAudio(AudioCueType.EnemyTelegraph);
            PublishQteSnapshot();
        }

        private void TickTheftQte(float deltaTime)
        {
            if (activeQteNpc == null || activeQteNpc.Profile == null)
            {
                EndTheftQte(false);
                return;
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                string pressed = null;
                if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame) pressed = "up";
                else if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) pressed = "right";
                else if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) pressed = "down";
                else if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) pressed = "left";
                if (pressed != null)
                {
                    SubmitTheftQteDirection(pressed);
                    return;
                }
            }
            qteTimeRemaining -= deltaTime;
            if (qteTimeRemaining <= 0f) EndTheftQte(false);
            else PublishQteSnapshotValues();
        }

        public bool SubmitTheftQteDirection(string direction)
        {
            if (CurrentPhase != GamePhase.TheftQuickTimeEvent || activeQteNpc == null || string.IsNullOrEmpty(direction))
                return false;
            if (!string.Equals(direction, activeQteDirections[qteBeat], StringComparison.Ordinal))
            {
                EndTheftQte(false);
                return true;
            }
            qteBeat++;
            if (qteBeat >= activeQteDirections.Length) EndTheftQte(true);
            else
            {
                qteTimeRemaining = QteBeatSeconds;
                PublishQteSnapshot();
            }
            return true;
        }

        private void EndTheftQte(bool succeeded)
        {
            if (qteCompleting) return;
            qteCompleting = true;
            TownNpcAgent target = activeQteNpc;
            GameEvents.RaiseTheftQteUpdated(new TheftQteSnapshot
            {
                isActive = false,
                targetNpcId = target != null && target.Profile != null ? target.Profile.npcId : string.Empty,
                targetName = target != null && target.Profile != null ? target.Profile.displayName : string.Empty,
                beatIndex = Mathf.Clamp(qteBeat + (succeeded ? 0 : 1), 1, activeQteDirections.Length),
                beatCount = activeQteDirections.Length,
                expectedDirection = target != null && qteBeat < activeQteDirections.Length ? activeQteDirections[qteBeat] : string.Empty,
                bindingLabel = string.Empty,
                timeRemaining = 0f,
                succeeded = succeeded
            });
            activeQteNpc = null;
            playerController?.SetMovementLocked(false);
            CurrentPhase = GamePhase.TownExploration;
            GameEvents.RaisePhaseChanged(CurrentPhase);
            if (succeeded && target != null && target.Profile != null)
            {
                playerController?.PlayStealthGesture(StealthActionType.Pickpocket);
                StealAttemptOutcome outcome = stealthExtractionController.AttemptPickpocket(
                    target, playerController.WorldPosition, playerController.Forward, playerController.VisionRangeMultiplier,
                    ResolveTownConfig(), out MindReadLogEntry entry, out bool created);
                if (created)
                {
                    collectedIntel.Add(entry);
                    if (entry.tier == MindReadTier.Tier2Personal && target.Profile.role == NpcRole.Spy)
                    {
                        spyIdentified = true;
                        identifiedSpyName = target.Profile.displayName ?? string.Empty;
                    }
                    GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
                }
                if (outcome == StealAttemptOutcome.FailedCaughtLooking) StartCivilianOrSpyResponse(target);
            }
            else if (target != null)
            {
                target.TriggerAlertToward(playerController != null ? playerController.WorldPosition : Vector3.zero);
                StartCivilianOrSpyResponse(target);
            }
        }

        private void PublishQteSnapshot()
        {
            if (activeQteNpc == null) return;
            string direction = activeQteDirections[qteBeat];
            string keyHint = GetQteBindingLabel(direction);
            GameEvents.RaiseWhisperMessage(new WhisperMessage
            {
                speaker = "\u0e08\u0e31\u0e07\u0e2b\u0e27\u0e30\u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32",
                text = $"\u0e01\u0e14 {keyHint} \u0e43\u0e2b\u0e49\u0e15\u0e23\u0e07\u0e08\u0e31\u0e07\u0e2b\u0e27\u0e30 ({qteBeat + 1}/3)",
                isWarning = true,
                durationSeconds = QteBeatSeconds
            });
            PublishQteSnapshotValues();
            ResolveCameraController()?.TriggerShake(0.025f, 0.08f);
        }

        private void PublishQteSnapshotValues()
        {
            if (activeQteNpc == null) return;
            GameEvents.RaiseTheftQteUpdated(new TheftQteSnapshot
            {
                isActive = true, targetNpcId = activeQteNpc.Profile.npcId,
                targetName = activeQteNpc.Profile.displayName, beatIndex = qteBeat + 1,
                beatCount = activeQteDirections.Length, expectedDirection = activeQteDirections[qteBeat],
                bindingLabel = GetQteBindingLabel(activeQteDirections[qteBeat]), timeRemaining = qteTimeRemaining
            });
        }

        private static string GetQteBindingLabel(string direction)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return direction;
            if (direction == "up") return keyboard.wKey.displayName + " / " + keyboard.upArrowKey.displayName;
            if (direction == "right") return keyboard.dKey.displayName + " / " + keyboard.rightArrowKey.displayName;
            if (direction == "down") return keyboard.sKey.displayName + " / " + keyboard.downArrowKey.displayName;
            return keyboard.aKey.displayName + " / " + keyboard.leftArrowKey.displayName;
        }
        private void StartCivilianOrSpyResponse(TownNpcAgent npc)
        {
            if (npc == null || npc.Profile == null) return;
            if (npc.Profile.role == NpcRole.Spy)
            {
                TriggerLoss(GameEndReason.MissionFailed, "\u0e2a\u0e32\u0e22\u0e25\u0e31\u0e1a\u0e08\u0e31\u0e1a\u0e04\u0e38\u0e13\u0e44\u0e14\u0e49 \u0e20\u0e32\u0e23\u0e01\u0e34\u0e08\u0e25\u0e49\u0e21\u0e40\u0e2b\u0e25\u0e27");
                return;
            }
            if (successfulEscapes >= PoliceEscapeLimit)
            {
                TriggerLoss(GameEndReason.MissionFailed, "ตำรวจจับคุณได้หลังจากหนีพ้นครบสามครั้ง ภารกิจล้มเหลว");
                return;
            }
            policeReportNpc = npc;
            policePursuitActive = true;
            pursuitEscapeProgress = pursuitSnapshotTimer = 0f;
            playerController?.SetMovementLocked(false);
            CurrentPhase = GamePhase.PolicePursuit;
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseWhisperMessage(new WhisperMessage
            {
                speaker = "แจ้งเตือน", text = $"{npc.Profile.displayName} แจ้งตำรวจแล้ว! หลบสายตาตำรวจและหนีให้พ้น",
                isWarning = true, durationSeconds = 5f
            });
            PublishPursuitSnapshot(0f, false, float.MaxValue);
        }

        private void TickPolicePursuit(float deltaTime)
        {
            bool seen = false;
            float nearestDistance = float.MaxValue;
            Vector3 playerPos = playerController != null ? playerController.WorldPosition : Vector3.zero;
            float crouch = playerController != null ? playerController.VisionRangeMultiplier : 1f;
            for (int i = 0; i < npcAgents.Length; i++)
            {
                TownNpcAgent officer = npcAgents[i];
                if (officer == null || officer == policeReportNpc || officer.IsEliminated) continue;
                float distance = Vector3.Distance(playerPos, officer.WorldPosition);
                if (distance < nearestDistance) nearestDistance = distance;
                if (officer.IsPointInVisionCone(playerPos, crouch)) seen = true;
                if (distance <= 1.25f)
                {
                    TriggerLoss(GameEndReason.MissionFailed, "ตำรวจจับคุณได้ระหว่างการไล่ล่า ภารกิจล้มเหลว");
                    return;
                }
            }
            pursuitEscapeProgress = seen ? 0f : pursuitEscapeProgress + deltaTime;
            pursuitSnapshotTimer += deltaTime;
            if (pursuitEscapeProgress >= PoliceEscapeSeconds)
            {
                successfulEscapes++;
                GameEvents.RaisePolicePursuitUpdated(new PolicePursuitSnapshot
                {
                    isActive = false,
                    sourceNpcId = policeReportNpc != null && policeReportNpc.Profile != null ? policeReportNpc.Profile.npcId : string.Empty,
                    sourceName = policeReportNpc != null && policeReportNpc.Profile != null ? policeReportNpc.Profile.displayName : string.Empty,
                    successfulEscapes = successfulEscapes,
                    escapeLimit = PoliceEscapeLimit,
                    escapeProgress = PoliceEscapeSeconds,
                    escapeDuration = PoliceEscapeSeconds,
                    nearestOfficerDistance = nearestDistance
                });
                policePursuitActive = false;
                policeReportNpc = null;
                pursuitEscapeProgress = 0f;
                CurrentPhase = GamePhase.TownExploration;
                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = "แจ้งเตือน", text = $"หนีตำรวจสำเร็จ ({successfulEscapes}/{PoliceEscapeLimit}) กลับไปทำภารกิจต่อได้",
                    durationSeconds = 4f
                });
                return;
            }
            if (pursuitSnapshotTimer >= 0.1f)
            {
                pursuitSnapshotTimer = 0f;
                PublishPursuitSnapshot(pursuitEscapeProgress, seen, nearestDistance);
            }
        }

        private void PublishPursuitSnapshot(float progress, bool seen, float nearestDistance)
        {
            GameEvents.RaisePolicePursuitUpdated(new PolicePursuitSnapshot
            {
                isActive = policePursuitActive,
                sourceNpcId = policeReportNpc != null && policeReportNpc.Profile != null ? policeReportNpc.Profile.npcId : string.Empty,
                sourceName = policeReportNpc != null && policeReportNpc.Profile != null ? policeReportNpc.Profile.displayName : string.Empty,
                successfulEscapes = successfulEscapes, escapeLimit = PoliceEscapeLimit,
                escapeProgress = progress, escapeDuration = PoliceEscapeSeconds,
                nearestOfficerDistance = nearestDistance, underOfficerSight = seen
            });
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

            StartCivilianOrSpyResponse(npc);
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
                    $"Wrong target eliminated ({activeCombatNpc.Profile.displayName} was an innocent civilian)! The real enemy spy escaped and transmitted the intelligence!");
                return;
            }

            string eliminatedSpyDisplayName = activeCombatNpc != null && activeCombatNpc.Profile != null
                ? activeCombatNpc.Profile.displayName
                : string.Empty;

            activeCombatNpc?.MarkEliminated();
            activeCombatNpc = null;
            SpiesEliminatedCount++;
            GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());

            if (SpiesEliminatedCount >= Mathf.Max(1, TotalSpiesCount))
            {
                backroomCombatController?.StopCombat();
                ResolveCombatVisual()?.ResetVisuals();
                ResolveDoor()?.SetDoorState(false, true);

                CombatConfigSO combatCfg = ResolveCombatConfig();
                Vector3 playerAlleyPos = alleyPlayerSpawnPoint != null
                    ? alleyPlayerSpawnPoint.position
                    : combatCfg.alleyPlayerSpawn;
                Vector3 toDrop = AlleyDeadDropPosition - playerAlleyPos;
                toDrop.y = 0f;
                float yawToDeadDrop = toDrop.sqrMagnitude > 0.0001f
                    ? Mathf.Atan2(toDrop.x, toDrop.z) * Mathf.Rad2Deg
                    : 90f;

                if (playerController != null)
                {
                    playerController.SetAlleyGateUnlocked(false);
                    playerController.SetConfinedToBackAlley(true);
                    playerController.SetCrouching(false);
                    playerController.SetActingCasual(false);
                    playerController.TeleportTo(playerAlleyPos, yawToDeadDrop);
                    playerController.SetMovementLocked(false);
                }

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

                string spyName = !string.IsNullOrEmpty(eliminatedSpyDisplayName)
                    ? eliminatedSpyDisplayName
                    : (!string.IsNullOrEmpty(identifiedSpyName) ? identifiedSpyName : "Enemy Spy");

                CurrentZone = GameZone.BackAlley;
                CurrentPhase = GamePhase.PlantingFakeIntel;
                pausedOperationPhase = GamePhase.PlantingFakeIntel;
                currentFakeIntelSnapshot = new FakeIntelStageSnapshot
                {
                    isActive = true,
                    eliminatedSpyName = spyName,
                    packetTitle = FakeIntelPacketTitle,
                    packetDescription = FakeIntelPacketDescription,
                    isNearDeadDrop = false
                };

                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseFakeIntelStageUpdated(currentFakeIntelSnapshot);
                GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = "Command",
                    text = "Spy neutralized! Walk to the Back Alley Dead-Drop [E] to plant FAKE intel.",
                    isMindRead = false,
                    isWarning = false,
                    durationSeconds = 4.5f
                });
                return;
            }

            // Return to Town District if additional spies remain in future expansions
            backroomCombatController?.StopCombat();
            policePursuitActive = false;
            policeReportNpc = null;
            activeQteNpc = null;
            pursuitEscapeProgress = 0f;
            GameEvents.RaiseTheftQteUpdated(default);
            GameEvents.RaisePolicePursuitUpdated(default);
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

            if (activeQteNpc != null)
            {
                GameEvents.RaiseTheftQteUpdated(new TheftQteSnapshot
                {
                    isActive = false,
                    targetNpcId = activeQteNpc.Profile != null ? activeQteNpc.Profile.npcId : string.Empty,
                    targetName = activeQteNpc.Profile != null ? activeQteNpc.Profile.displayName : string.Empty,
                    beatIndex = Mathf.Clamp(qteBeat + 1, 1, activeQteDirections.Length),
                    beatCount = activeQteDirections.Length,
                    succeeded = false
                });
                activeQteNpc = null;
            }
            if (policePursuitActive)
            {
                GameEvents.RaisePolicePursuitUpdated(new PolicePursuitSnapshot
                {
                    isActive = false,
                    sourceNpcId = policeReportNpc != null && policeReportNpc.Profile != null ? policeReportNpc.Profile.npcId : string.Empty,
                    sourceName = policeReportNpc != null && policeReportNpc.Profile != null ? policeReportNpc.Profile.displayName : string.Empty,
                    successfulEscapes = successfulEscapes,
                    escapeLimit = PoliceEscapeLimit,
                    escapeProgress = pursuitEscapeProgress,
                    escapeDuration = PoliceEscapeSeconds,
                    nearestOfficerDistance = float.MaxValue
                });
                policePursuitActive = false;
                policeReportNpc = null;
            }

            backroomCombatController?.StopCombat();
            activeEscortNpc = null;
            ClearEscortSnapshotIfActive();
            ClearFakeIntelSnapshotIfActive();
            ClearAllNpcScrutiny();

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

            if (playerController != null)
            {
                playerController.SetActingCasual(false);
                playerController.SetConfinedToBackAlley(false);
                playerController.SetAlleyGateUnlocked(false);
                playerController.SetMovementLocked(true);
            }

            HasActiveOperation = false;
            pausedOperationPhase = GamePhase.TownExploration;
            CurrentPhase = GamePhase.GameOverLose;
            PlayAudio(AudioCueType.Defeat);
            GameEvents.RaisePlayerCrouchChanged(false);
            GameEvents.RaisePlayerActCasualChanged(false);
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
            GameEvents.RaisePlayerActCasualChanged(false);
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
            string chapterPrefix = activeChapter != null ? $"\u0e1a\u0e17\u0e17\u0e35\u0e48 {activeChapter.chapterNumber:00}: " : string.Empty;
            string objective;
            if (CurrentPhase == GamePhase.GameOverWin)
            {
                objective = $"{chapterPrefix}\u0e01\u0e33\u0e08\u0e31\u0e14\u0e2a\u0e32\u0e22\u0e25\u0e31\u0e1a\u0e41\u0e25\u0e30\u0e2a\u0e48\u0e07\u0e02\u0e48\u0e32\u0e27\u0e01\u0e23\u0e2d\u0e07\u0e1b\u0e25\u0e2d\u0e21\u0e41\u0e25\u0e49\u0e27 \u0e40\u0e02\u0e15\u0e1b\u0e25\u0e2d\u0e14\u0e20\u0e31\u0e22";
            }
            else if (CurrentPhase == GamePhase.PlantingFakeIntel)
            {
                objective = $"{chapterPrefix}\u0e44\u0e1b\u0e22\u0e31\u0e07\u0e08\u0e38\u0e14\u0e2a\u0e48\u0e07\u0e02\u0e48\u0e32\u0e27\u0e43\u0e19\u0e15\u0e23\u0e2d\u0e01\u0e2b\u0e25\u0e31\u0e07\u0e1a\u0e49\u0e32\u0e19 [E] \u0e40\u0e1e\u0e37\u0e48\u0e2d\u0e2a\u0e48\u0e07\u0e02\u0e48\u0e32\u0e27\u0e01\u0e23\u0e2d\u0e07\u0e1b\u0e25\u0e2d\u0e21";
            }
            else if (CurrentPhase == GamePhase.LureLeadingToAlley)
            {
                objective = $"{chapterPrefix}\u0e1e\u0e32\u0e1c\u0e39\u0e49\u0e15\u0e49\u0e2d\u0e07\u0e2a\u0e07\u0e2a\u0e31\u0e22\u0e40\u0e14\u0e34\u0e19\u0e44\u0e1b\u0e22\u0e31\u0e07\u0e15\u0e23\u0e2d\u0e01\u0e2b\u0e25\u0e31\u0e07\u0e1a\u0e49\u0e32\u0e19\u0e01\u0e48\u0e2d\u0e19\u0e04\u0e27\u0e32\u0e21\u0e23\u0e30\u0e41\u0e27\u0e07\u0e16\u0e36\u0e07 100";
            }
            else if (CurrentPhase == GamePhase.AlleyCombat)
            {
                objective = $"{chapterPrefix}\u0e40\u0e2d\u0e32\u0e0a\u0e19\u0e30\u0e1c\u0e39\u0e49\u0e15\u0e49\u0e2d\u0e07\u0e2a\u0e07\u0e2a\u0e31\u0e22\u0e43\u0e19\u0e01\u0e32\u0e23\u0e15\u0e48\u0e2d\u0e2a\u0e39\u0e49\u0e15\u0e31\u0e27\u0e15\u0e48\u0e2d\u0e15\u0e31\u0e27\u0e17\u0e35\u0e48\u0e15\u0e23\u0e2d\u0e01\u0e2b\u0e25\u0e31\u0e07\u0e1a\u0e49\u0e32\u0e19";
            }
            else if (spyIdentified)
            {
                objective = $"{chapterPrefix}\u0e23\u0e30\u0e1a\u0e38\u0e15\u0e31\u0e27\u0e2a\u0e32\u0e22\u0e25\u0e31\u0e1a\u0e44\u0e14\u0e49 ({identifiedSpyName}) — \u0e25\u0e48\u0e2d\u0e41\u0e25\u0e30\u0e1e\u0e32\u0e44\u0e1b\u0e22\u0e31\u0e07\u0e15\u0e23\u0e2d\u0e01\u0e2b\u0e25\u0e31\u0e07\u0e1a\u0e49\u0e32\u0e19";
            }
            else
            {
                objective = $"{chapterPrefix}\u0e2a\u0e31\u0e07\u0e40\u0e01\u0e15\u0e0a\u0e32\u0e27\u0e40\u0e21\u0e37\u0e2d\u0e07 \u0e40\u0e01\u0e47\u0e1a\u0e40\u0e2a\u0e49\u0e19\u0e1c\u0e21 [F] \u0e43\u0e0a\u0e49\u0e17\u0e48\u0e32\u0e17\u0e35\u0e40\u0e1b\u0e47\u0e19\u0e18\u0e23\u0e23\u0e21\u0e0a\u0e32\u0e15\u0e34 [Space] \u0e41\u0e25\u0e30\u0e40\u0e1b\u0e34\u0e14\u0e42\u0e1b\u0e07\u0e2a\u0e32\u0e22\u0e25\u0e31\u0e1a";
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

        public EscortStatusSnapshot GetEscortSnapshot()
        {
            return currentEscortSnapshot;
        }

        public PostPluckScrutinySnapshot GetScrutinySnapshot()
        {
            if (npcAgents != null)
            {
                for (int i = 0; i < npcAgents.Length; i++)
                {
                    TownNpcAgent agent = npcAgents[i];
                    if (agent != null && agent.CurrentScrutinySnapshot.isActive)
                    {
                        return agent.CurrentScrutinySnapshot;
                    }
                }
            }

            return default;
        }

        public FakeIntelStageSnapshot GetFakeIntelSnapshot()
        {
            return currentFakeIntelSnapshot;
        }

        public void SetPlayerActingCasual(bool actingCasual)
        {
            playerController?.SetActingCasual(actingCasual);
        }

        public void SetResidentIntelVerdict(string npcId, IntelVerdictTag verdict)
        {
            if (string.IsNullOrEmpty(npcId))
            {
                return;
            }

            for (int i = 0; i < verdictCount; i++)
            {
                if (string.Equals(verdictNpcIds[i], npcId, StringComparison.Ordinal))
                {
                    verdictTags[i] = verdict;
                    GameEvents.RaiseIntelVerdictTagged(npcId, verdict);
                    return;
                }
            }

            if (verdictCount < MaxTrackedVerdicts)
            {
                verdictNpcIds[verdictCount] = npcId;
                verdictTags[verdictCount] = verdict;
                verdictCount++;
                GameEvents.RaiseIntelVerdictTagged(npcId, verdict);
            }
        }

        public IntelVerdictTag GetResidentIntelVerdict(string npcId)
        {
            if (string.IsNullOrEmpty(npcId))
            {
                return IntelVerdictTag.Unverified;
            }

            for (int i = 0; i < verdictCount; i++)
            {
                if (string.Equals(verdictNpcIds[i], npcId, StringComparison.Ordinal))
                {
                    return verdictTags[i];
                }
            }

            return IntelVerdictTag.Unverified;
        }

        public void SetPlayerNearDeadDrop(bool isNear)
        {
            if (CurrentPhase != GamePhase.PlantingFakeIntel || !currentFakeIntelSnapshot.isActive)
            {
                return;
            }

            if (currentFakeIntelSnapshot.isNearDeadDrop == isNear)
            {
                return;
            }

            currentFakeIntelSnapshot.isNearDeadDrop = isNear;
            GameEvents.RaiseFakeIntelStageUpdated(currentFakeIntelSnapshot);
        }

        public void TransmitFakeIntel()
        {
            if (CurrentPhase != GamePhase.PlantingFakeIntel)
            {
                return;
            }

            ClearFakeIntelSnapshotIfActive();

            if (playerController != null)
            {
                playerController.SetActingCasual(false);
                playerController.SetConfinedToBackAlley(false);
                playerController.SetMovementLocked(true);
            }

            PlayAudio(AudioCueType.FakeIntelSent);
            PlayAudio(AudioCueType.Victory);

            HasActiveOperation = false;
            pausedOperationPhase = GamePhase.TownExploration;
            CurrentPhase = GamePhase.GameOverWin;
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseMenuStateChanged(CurrentPhase);
            GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
            GameEvents.RaiseGameEnded(
                true,
                GameEndReason.AllThreatsNeutralized,
                "Mission Complete! Enemy spy neutralized AND fake intelligence planted to enemy command!");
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
            GameEvents.RaisePlayerActCasualChanged(false);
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
            activeEscortNpc = null;
            successfulEscapes = 0;
            policePursuitActive = false;
            policeReportNpc = null;
            activeQteNpc = null;
            pursuitEscapeProgress = 0f;
            GameEvents.RaiseTheftQteUpdated(default);
            GameEvents.RaisePolicePursuitUpdated(default);
            ActiveDialogueNpcId = string.Empty;
            IsShowingLureBaits = false;
            activeDialogueLine = string.Empty;
            HeldPropItem = ShelfItemType.None;
            SpiesEliminatedCount = 0;
            spyIdentified = false;
            identifiedSpyName = string.Empty;
            pausedOperationPhase = GamePhase.TownExploration;

            escortElapsedSeconds = 0f;
            escortMilestone50Sent = false;
            escortMilestone75Sent = false;
            escortSeparationWhisperCooldown = 0f;
            escortSnapshotTimer = 0f;
            lastEscortSuspicion = -1;
            lastEscortTooFar = false;
            lastEscortShady = false;

            ClearEscortSnapshotIfActive();
            ClearFakeIntelSnapshotIfActive();
            ClearAllNpcScrutiny();
            ClearVerdictTags();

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
                playerController.SetConfinedToBackAlley(false);
                playerController.SetAlleyGateUnlocked(false);
                playerController.SetCrouching(false);
                playerController.SetActingCasual(false);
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

        private void RecordPausedOperationPhaseIfApplicable()
        {
            if (CurrentPhase == GamePhase.TheftQuickTimeEvent ||
                CurrentPhase == GamePhase.PolicePursuit ||
                CurrentPhase == GamePhase.LureLeadingToAlley ||
                CurrentPhase == GamePhase.AlleyCombat ||
                CurrentPhase == GamePhase.PlantingFakeIntel)
            {
                pausedOperationPhase = CurrentPhase;
            }
            else if (CurrentPhase == GamePhase.TownExploration ||
                     CurrentPhase == GamePhase.DialogueOverlay)
            {
                pausedOperationPhase = GamePhase.TownExploration;
            }
        }

        private void TickEscortSession(float deltaTime)
        {
            TownNpcAgent npc = activeEscortNpc;
            if (npc == null || npc.Profile == null || npc.IsEliminated)
            {
                ClearEscortSnapshotIfActive();
                activeEscortNpc = null;
                return;
            }

            NpcQueueConfigSO cfg = ResolveTownConfig();
            escortElapsedSeconds += deltaTime;
            escortSnapshotTimer += deltaTime;
            if (escortSeparationWhisperCooldown > 0f)
            {
                escortSeparationWhisperCooldown = Mathf.Max(0f, escortSeparationWhisperCooldown - deltaTime);
            }

            float rate = cfg.escortBaseSuspicionRatePerSec + cfg.escortSuspicionAccelPerSec * escortElapsedSeconds;
            Vector3 playerPos = playerController != null ? playerController.WorldPosition : npc.WorldPosition;
            Vector3 npcPos = npc.WorldPosition;
            float dx = playerPos.x - npcPos.x;
            float dz = playerPos.z - npcPos.z;
            float distSq = dx * dx + dz * dz;
            float maxSep = cfg.escortMaxSeparationDistance > 0f ? cfg.escortMaxSeparationDistance : 5.5f;
            bool isTooFar = distSq > maxSep * maxSep;
            bool isShady = playerController != null && playerController.IsCrouching;
            if (isTooFar || isShady)
            {
                rate *= cfg.escortSeparatedSuspicionMultiplier;
            }

            npc.AddContinuousSuspicion(rate * deltaTime, triggerSuspicionMaxed: true);
            if (CurrentPhase != GamePhase.LureLeadingToAlley || activeEscortNpc == null)
            {
                return;
            }

            if (!escortMilestone75Sent && npc.Suspicion >= 75)
            {
                escortMilestone75Sent = true;
                escortMilestone50Sent = true;
                PlayAudio(AudioCueType.SuspicionAlert);
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = npc.Profile.displayName,
                    text = EscortMilestone75Text,
                    isMindRead = false,
                    isWarning = true,
                    durationSeconds = 3.8f
                });
            }
            else if (!escortMilestone50Sent && npc.Suspicion >= 50)
            {
                escortMilestone50Sent = true;
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = npc.Profile.displayName,
                    text = EscortMilestone50Text,
                    isMindRead = false,
                    isWarning = true,
                    durationSeconds = 3.5f
                });
            }

            if (isTooFar && escortSeparationWhisperCooldown <= 0f)
            {
                escortSeparationWhisperCooldown = 3.5f;
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = EscortWhisperSpeaker,
                    text = EscortTooFarText,
                    isMindRead = false,
                    isWarning = true,
                    durationSeconds = 3.2f
                });
            }

            float entryPlayerX = cfg.alleyEntryPlayerX > 0f ? cfg.alleyEntryPlayerX : 13.8f;
            float entryNpcX = cfg.alleyEntryNpcX > 0f ? cfg.alleyEntryNpcX : 13.6f;
            if (playerPos.x >= entryPlayerX && npcPos.x >= entryNpcX)
            {
                CompleteEscortAndEnterAlleyCombat();
                return;
            }

            float distToGate = ComputeDistanceToAlleyGate(cfg, playerPos);
            PublishEscortSnapshot(npc, rate, isTooFar, isShady, distToGate, force: false);
        }

        private void CompleteEscortAndEnterAlleyCombat()
        {
            TownNpcAgent npc = activeEscortNpc;
            activeEscortNpc = null;
            ClearEscortSnapshotIfActive();

            if (npc == null || npc.Profile == null)
            {
                return;
            }

            IDoorController door = ResolveDoor();
            door?.SetDoorState(false, true);
            PlayAudio(AudioCueType.DoorLock);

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
                playerController.SetActingCasual(false);
                playerController.SetConfinedToBackAlley(false);
                playerController.SetAlleyGateUnlocked(true);
                playerController.TeleportTo(playerAlleyPos, 90f);
                playerController.SetAlleyGateUnlocked(false);
                playerController.SetMovementLocked(true);
            }

            activeCombatNpc = npc;
            npc.EnterAlleyCombat(enemyAlleyPos);
            backroomCombatController?.PositionCombatantsAtSpawns(playerAlleyPos, enemyAlleyPos);

            CurrentZone = GameZone.BackAlley;
            GameEvents.RaiseZoneChanged(CurrentZone);

            ResolveCameraController()?.EnterAlleyCombatFraming();

            CurrentPhase = GamePhase.AlleyCombat;
            pausedOperationPhase = GamePhase.AlleyCombat;
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseMissionStatusChanged(GetMissionSnapshot());
            backroomCombatController?.StartCombat(npc.Profile, npc.HasTier3CombatBuff);
        }

        private void PublishEscortSnapshot(
            TownNpcAgent npc,
            float rate,
            bool isTooFar,
            bool isShady,
            float distToGate,
            bool force)
        {
            if (!force &&
                currentEscortSnapshot.isActive &&
                lastEscortSuspicion == npc.Suspicion &&
                lastEscortTooFar == isTooFar &&
                lastEscortShady == isShady &&
                escortSnapshotTimer < 0.1f)
            {
                return;
            }

            escortSnapshotTimer = 0f;
            lastEscortSuspicion = npc.Suspicion;
            lastEscortTooFar = isTooFar;
            lastEscortShady = isShady;

            currentEscortSnapshot = new EscortStatusSnapshot
            {
                isActive = true,
                npcId = npc.Profile != null ? npc.Profile.npcId : string.Empty,
                npcName = npc.Profile != null ? npc.Profile.displayName : string.Empty,
                suspicion = npc.Suspicion,
                elapsedSeconds = escortElapsedSeconds,
                currentRatePerSec = rate,
                isTooFar = isTooFar,
                isPlayerActingShady = isShady,
                distanceToGate = distToGate
            };

            GameEvents.RaiseEscortStatusChanged(currentEscortSnapshot);
        }

        private void ClearEscortSnapshotIfActive()
        {
            if (currentEscortSnapshot.isActive)
            {
                currentEscortSnapshot = default;
                GameEvents.RaiseEscortStatusChanged(currentEscortSnapshot);
            }
        }

        private void ClearFakeIntelSnapshotIfActive()
        {
            if (currentFakeIntelSnapshot.isActive)
            {
                currentFakeIntelSnapshot = default;
                GameEvents.RaiseFakeIntelStageUpdated(currentFakeIntelSnapshot);
            }
        }

        private void ClearAllNpcScrutiny()
        {
            if (npcAgents == null)
            {
                return;
            }

            for (int i = 0; i < npcAgents.Length; i++)
            {
                npcAgents[i]?.ClearPostPluckScrutinyIfActive();
            }
        }

        private void ClearVerdictTags()
        {
            for (int i = 0; i < verdictCount; i++)
            {
                string clearedId = verdictNpcIds[i];
                verdictNpcIds[i] = null;
                verdictTags[i] = IntelVerdictTag.Unverified;
                if (!string.IsNullOrEmpty(clearedId))
                {
                    GameEvents.RaiseIntelVerdictTagged(clearedId, IntelVerdictTag.Unverified);
                }
            }

            verdictCount = 0;
        }

        private static float ComputeDistanceToAlleyGate(NpcQueueConfigSO cfg, Vector3 playerPos)
        {
            float entryX = cfg != null && cfg.alleyEntryPlayerX > 0f ? cfg.alleyEntryPlayerX : 13.8f;
            if (playerPos.x >= entryX)
            {
                return Mathf.Abs(playerPos.z);
            }

            float gx = entryX - playerPos.x;
            float gz = -playerPos.z;
            return Mathf.Sqrt(gx * gx + gz * gz);
        }

        private void RaiseBriefingWhisperForActiveChapter()
        {
            string text = activeChapter != null && string.Equals(activeChapter.chapterId, "ch2_winter_courier", StringComparison.Ordinal)
                ? "บทส่งสารฤดูหนาว: วิกเตอร์พ้นข้อสงสัยแล้ว ระวังมุมมองที่กว้างขึ้นและเปิดโปงสายลับคนใหม่ด้วย [F] ถอนผม / [R] ล้วงกระเป๋า"
                : "สำรวจลานกลางเมือง พูดคุยกับชาวเมือง และย่องไปด้านหลัง ([F] ถอนผม / [R] ล้วงกระเป๋า) เพื่อเปิดโปงสายลับ";

            GameEvents.RaiseWhisperMessage(new WhisperMessage
            {
                speaker = activeChapter != null ? activeChapter.title : "สรุปภารกิจ",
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
