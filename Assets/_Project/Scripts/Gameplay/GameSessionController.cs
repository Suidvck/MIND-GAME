using System.Collections.Generic;
using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Central orchestrator for MIND GAME session flow, queue progression,
    /// Win/Lose triggers, and full session restarts.
    /// </summary>
    public sealed class GameSessionController : MonoBehaviour, IGameSessionController
    {
        [Header("Configuration Assets")]
        [SerializeField] private NpcQueueConfigSO queueConfig;
        [SerializeField] private CombatConfigSO combatConfig;

        [Header("Gameplay Controllers")]
        [SerializeField] private NpcActorController npcActor;
        [SerializeField] private StealMindReadController stealController;
        [SerializeField] private ManipulationController manipulationController;
        [SerializeField] private DecisionLureController decisionLureController;
        [SerializeField] private BackroomCombatController backroomCombatController;

        [Header("Optional Scene Service Sources")]
        [SerializeField] private MonoBehaviour doorControllerSource;
        [SerializeField] private MonoBehaviour cameraRigSource;
        [SerializeField] private MonoBehaviour combatVisualSource;

        [Header("Boot Options")]
        [SerializeField] private bool autoStartOnStart = true;

        private readonly List<NpcProfileData> activeQueue = new List<NpcProfileData>(4);
        private int currentQueueIndex;

        private IDoorController doorController;
        private ICameraRigController cameraRig;
        private ICombatVisualController combatVisual;
        private NpcQueueConfigSO runtimeFallbackQueueConfig;

        public GamePhase CurrentPhase { get; private set; } = GamePhase.Boot;
        public GameZone CurrentZone { get; private set; } = GameZone.Checkpoint;
        public ShelfItemType HeldShelfItem => manipulationController != null ? manipulationController.HeldItem : ShelfItemType.None;
        public INpcActorController ActiveNpc => npcActor;
        public int CiviliansApprovedCount { get; private set; }
        public int SpiesEliminatedCount { get; private set; }

        public NpcQueueConfigSO QueueConfig => ResolveQueueConfig();
        public CombatConfigSO CombatConfig => combatConfig;
        public int CurrentQueueIndex => currentQueueIndex;
        public int QueueCount => activeQueue.Count;

        private void Awake()
        {
            ServiceRegistry.Register<IGameSessionController>(this);
            ResolveDoor();
            ResolveCameraRig();
            ResolveCombatVisual();
        }

        private void Start()
        {
            if (autoStartOnStart && CurrentPhase == GamePhase.Boot)
            {
                RestartGame();
            }
        }

        private void OnDestroy()
        {
            ServiceRegistry.Unregister<IGameSessionController>(this);
            if (runtimeFallbackQueueConfig != null)
            {
                DestroyImmediate(runtimeFallbackQueueConfig);
                runtimeFallbackQueueConfig = null;
            }
        }

        /// <summary>
        /// Wires all session configuration assets, gameplay controllers, and scene interfaces.
        /// </summary>
        public void ConfigureReferences(
            NpcQueueConfigSO npcQueueCfg,
            CombatConfigSO combatCfg,
            NpcActorController actor,
            StealMindReadController steal,
            ManipulationController manipulation,
            DecisionLureController decisionLure,
            BackroomCombatController combat,
            MonoBehaviour doorControllerComponent = null,
            MonoBehaviour cameraRigComponent = null,
            MonoBehaviour combatVisualComponent = null,
            bool startAutomatically = true)
        {
            queueConfig = npcQueueCfg;
            combatConfig = combatCfg;
            npcActor = actor;
            stealController = steal;
            manipulationController = manipulation;
            decisionLureController = decisionLure;
            backroomCombatController = combat;
            doorControllerSource = doorControllerComponent;
            cameraRigSource = cameraRigComponent;
            combatVisualSource = combatVisualComponent;
            doorController = doorControllerComponent as IDoorController;
            cameraRig = cameraRigComponent as ICameraRigController;
            combatVisual = combatVisualComponent as ICombatVisualController;
            autoStartOnStart = startAutomatically;

            if (npcActor != null)
            {
                npcActor.SetSessionController(this);
            }

            ServiceRegistry.Register<IGameSessionController>(this);
        }

        public void SetDoorController(IDoorController door)
        {
            doorController = door;
            doorControllerSource = door as MonoBehaviour;
        }

        public void SetCameraRig(ICameraRigController rig)
        {
            cameraRig = rig;
            cameraRigSource = rig as MonoBehaviour;
        }

        public void SetCombatVisual(ICombatVisualController visual)
        {
            combatVisual = visual;
            combatVisualSource = visual as MonoBehaviour;
        }

        public void SelectShelfItem(ShelfItemType itemType)
        {
            manipulationController?.SelectShelfItem(itemType);
        }

        public void GiveHeldItemToActiveNpc()
        {
            manipulationController?.GiveHeldItemToActiveNpc();
        }

        public void GiveShelfItemDirectly(ShelfItemType itemType)
        {
            manipulationController?.GiveShelfItemDirectly(itemType);
        }

        public StealAttemptOutcome AttemptSteal(MindReadTier tier)
        {
            if (stealController == null)
            {
                return StealAttemptOutcome.InvalidState;
            }

            return stealController.AttemptSteal(tier);
        }

        public void ApproveCurrentNpc()
        {
            decisionLureController?.ApproveCurrentNpc();
        }

        public void RequestLureMenu()
        {
            decisionLureController?.RequestLureMenu();
        }

        public void CancelLureMenu()
        {
            decisionLureController?.CancelLureMenu();
        }

        public void SelectLureBait(int optionIndex)
        {
            decisionLureController?.SelectLureBait(optionIndex);
        }

        public void HandlePublicCombatViolation()
        {
            if (CurrentPhase == GamePhase.GameOverWin || CurrentPhase == GamePhase.GameOverLose)
            {
                return;
            }

            if (CurrentZone == GameZone.Checkpoint)
            {
                TriggerLoss(
                    GameEndReason.PublicCombatViolation,
                    "Public Combat Violation! Drawing weapons at the Checkpoint blows your cover.");
            }
        }

        public void CompleteBackroomCombat(bool playerWon)
        {
            if (CurrentPhase != GamePhase.BackroomCombat)
            {
                return;
            }

            if (!playerWon)
            {
                TriggerLoss(
                    GameEndReason.PlayerDefeated,
                    "You were defeated in Backroom close-quarters combat.");
                return;
            }

            if (npcActor != null &&
                npcActor.Profile != null &&
                npcActor.Profile.role == NpcRole.Civilian)
            {
                TriggerLoss(
                    GameEndReason.KilledCivilian,
                    $"You killed an innocent civilian ({npcActor.Profile.displayName}) in the Backroom!");
                return;
            }

            SpiesEliminatedCount++;
            AdvanceQueueOrWin();
        }

        public void TriggerLoss(GameEndReason reason, string detail)
        {
            if (CurrentPhase == GamePhase.GameOverWin || CurrentPhase == GamePhase.GameOverLose)
            {
                return;
            }

            backroomCombatController?.StopCombat();
            manipulationController?.ClearHeldItem();
            GameEvents.RaiseLureMenuClosed();

            CurrentPhase = GamePhase.GameOverLose;
            PlayAudio(AudioCueType.Defeat);
            GameEvents.RaisePhaseChanged(CurrentPhase);
            GameEvents.RaiseGameEnded(false, reason, detail);
        }

        public void RestartGame()
        {
            RestartGameInternal(false);
        }

        /// <summary>
        /// Restarts the session and optionally snaps the first NPC directly to the desk (for unit tests).
        /// </summary>
        public void RestartGameInternal(bool snapFirstNpcToDesk)
        {
            ServiceRegistry.Register<IGameSessionController>(this);

            backroomCombatController?.StopCombat();
            backroomCombatController?.ResetPlayerForRestart();
            ResolveCombatVisual()?.ResetVisuals();

            ResolveDoor()?.SetDoorState(false, false);

            manipulationController?.ClearHeldItem();
            GameEvents.RaiseLureMenuClosed();

            CiviliansApprovedCount = 0;
            SpiesEliminatedCount = 0;
            CurrentZone = GameZone.Checkpoint;
            CurrentPhase = GamePhase.CheckpointInvestigation;

            ResolveCameraRig()?.SnapToZone(GameZone.Checkpoint);

            RebuildActiveQueue();
            currentQueueIndex = 0;

            GameEvents.RaiseZoneChanged(CurrentZone);
            GameEvents.RaisePhaseChanged(CurrentPhase);

            SpawnCurrentNpc(snapFirstNpcToDesk);
        }

        internal void SetPhaseInternal(GamePhase phase)
        {
            if (CurrentPhase == phase)
            {
                return;
            }

            CurrentPhase = phase;
            GameEvents.RaisePhaseChanged(CurrentPhase);
        }

        internal void SetZoneInternal(GameZone zone)
        {
            if (CurrentZone == zone)
            {
                return;
            }

            CurrentZone = zone;
            GameEvents.RaiseZoneChanged(CurrentZone);
        }

        internal void ClearHeldItemInternal()
        {
            manipulationController?.ClearHeldItem();
        }

        internal void IncrementCiviliansApproved()
        {
            CiviliansApprovedCount++;
        }

        internal void AdvanceQueueOrWin()
        {
            if (CurrentPhase == GamePhase.GameOverWin || CurrentPhase == GamePhase.GameOverLose)
            {
                return;
            }

            currentQueueIndex++;
            if (currentQueueIndex >= activeQueue.Count)
            {
                backroomCombatController?.StopCombat();
                CurrentPhase = GamePhase.GameOverWin;
                PlayAudio(AudioCueType.Victory);
                GameEvents.RaisePhaseChanged(CurrentPhase);
                GameEvents.RaiseGameEnded(
                    true,
                    GameEndReason.AllThreatsNeutralized,
                    $"Mission Complete! Approved {CiviliansApprovedCount} civilian(s) and neutralized {SpiesEliminatedCount} spy threat(s).");
                return;
            }

            if (CurrentZone != GameZone.Checkpoint)
            {
                backroomCombatController?.StopCombat();
                ResolveCombatVisual()?.ResetVisuals();
                ResolveDoor()?.SetDoorState(false, false);
                SetZoneInternal(GameZone.Checkpoint);
                ResolveCameraRig()?.TransitionToZone(GameZone.Checkpoint);
            }

            SetPhaseInternal(GamePhase.CheckpointInvestigation);
            SpawnCurrentNpc(false);
        }

        private void SpawnCurrentNpc(bool snapToDesk)
        {
            if (npcActor == null || currentQueueIndex < 0 || currentQueueIndex >= activeQueue.Count)
            {
                return;
            }

            npcActor.SpawnNpc(
                activeQueue[currentQueueIndex],
                ResolveQueueConfig(),
                currentQueueIndex,
                activeQueue.Count,
                snapToDesk);
        }

        private void RebuildActiveQueue()
        {
            activeQueue.Clear();
            NpcQueueConfigSO cfg = ResolveQueueConfig();
            if (cfg != null && cfg.npcProfiles != null)
            {
                for (int i = 0; i < cfg.npcProfiles.Count; i++)
                {
                    NpcProfileSO profileSo = cfg.npcProfiles[i];
                    if (profileSo != null)
                    {
                        activeQueue.Add(profileSo.ToRuntimeData());
                    }
                }
            }

            if (activeQueue.Count == 0)
            {
                List<NpcProfileData> defaults = DefaultSampleNpcFactory.CreateDefaultNpcList();
                for (int i = 0; i < defaults.Count; i++)
                {
                    activeQueue.Add(defaults[i]);
                }
            }
        }

        private NpcQueueConfigSO ResolveQueueConfig()
        {
            if (queueConfig != null)
            {
                return queueConfig;
            }

            if (runtimeFallbackQueueConfig == null)
            {
                runtimeFallbackQueueConfig = ScriptableObject.CreateInstance<NpcQueueConfigSO>();
                DefaultSampleNpcFactory.ApplyDefaultQueueTuning(runtimeFallbackQueueConfig);
            }

            return runtimeFallbackQueueConfig;
        }

        private IDoorController ResolveDoor()
        {
            if (doorController is Object unityObj && unityObj == null)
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

        private ICameraRigController ResolveCameraRig()
        {
            if (cameraRig is Object unityObj && unityObj == null)
            {
                cameraRig = null;
            }

            if (cameraRig == null && cameraRigSource != null)
            {
                cameraRig = cameraRigSource as ICameraRigController;
            }

            if (cameraRig == null)
            {
                ServiceRegistry.TryGet(out cameraRig);
            }

            return cameraRig;
        }

        private ICombatVisualController ResolveCombatVisual()
        {
            if (combatVisual is Object unityObj && unityObj == null)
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
