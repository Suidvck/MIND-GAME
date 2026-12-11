using System;
using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Handles Approve (border crossing) and Lure-to-Backroom bait resolution,
    /// coordinating lockable door transitions, camera movement, and Backroom combat start.
    /// </summary>
    public sealed class DecisionLureController : MonoBehaviour
    {
        private static readonly Vector3 DefaultBackroomPlayerSpawn = new Vector3(10.5f, 0.0f, 0.0f);
        private static readonly Vector3 DefaultBackroomEnemySpawn = new Vector3(14.5f, 0.0f, 0.0f);

        [Header("Gameplay References")]
        [SerializeField] private GameSessionController sessionController;
        [SerializeField] private NpcActorController npcActor;
        [SerializeField] private BackroomCombatController combatController;

        [Header("Backroom Spawn Anchors")]
        [SerializeField] private Transform backroomPlayerSpawn;
        [SerializeField] private Transform backroomEnemySpawn;

        [Header("Optional Door & Camera References")]
        [SerializeField] private MonoBehaviour doorControllerSource;
        [SerializeField] private MonoBehaviour cameraRigSource;

        private IDoorController doorController;
        private ICameraRigController cameraRig;
        private Action cachedExitCompletedAction;

        private void Awake()
        {
            cachedExitCompletedAction = HandleCivilianExitCompleted;
            ResolveDoor();
            ResolveCameraRig();
        }

        /// <summary>
        /// Wires all decision/lure dependencies from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            GameSessionController session,
            NpcActorController actor,
            BackroomCombatController combat,
            Transform playerSpawn,
            Transform enemySpawn,
            MonoBehaviour doorControllerComponent = null,
            MonoBehaviour cameraRigComponent = null)
        {
            sessionController = session;
            npcActor = actor;
            combatController = combat;
            backroomPlayerSpawn = playerSpawn;
            backroomEnemySpawn = enemySpawn;
            doorControllerSource = doorControllerComponent;
            cameraRigSource = cameraRigComponent;
            doorController = doorControllerComponent as IDoorController;
            cameraRig = cameraRigComponent as ICameraRigController;

            if (cachedExitCompletedAction == null)
            {
                cachedExitCompletedAction = HandleCivilianExitCompleted;
            }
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

        /// <summary>
        /// Approves the active NPC to cross the border. Approving a Spy triggers immediate Lose.
        /// </summary>
        public void ApproveCurrentNpc()
        {
            if (!IsCheckpointReadyForDecision())
            {
                return;
            }

            sessionController.ClearHeldItemInternal();

            if (npcActor.Profile.role == NpcRole.Spy)
            {
                sessionController.TriggerLoss(
                    GameEndReason.SpyAllowedToPass,
                    $"You approved Spy {npcActor.Profile.displayName} to cross the border!");
                return;
            }

            PlayAudio(AudioCueType.UiClick);
            sessionController.IncrementCiviliansApproved();

            if (cachedExitCompletedAction == null)
            {
                cachedExitCompletedAction = HandleCivilianExitCompleted;
            }

            npcActor.BeginExit(cachedExitCompletedAction);
        }

        /// <summary>
        /// Opens the 3-option Lure Bait modal for the active NPC.
        /// </summary>
        public void RequestLureMenu()
        {
            if (!IsCheckpointReadyForDecision())
            {
                return;
            }

            PlayAudio(AudioCueType.UiClick);
            sessionController.SetPhaseInternal(GamePhase.LureSelection);
            GameEvents.RaiseLureMenuRequested(npcActor.Profile.lureBaits);
        }

        /// <summary>
        /// Cancels the Lure Bait modal and returns to CheckpointInvestigation.
        /// </summary>
        public void CancelLureMenu()
        {
            if (sessionController == null || sessionController.CurrentPhase != GamePhase.LureSelection)
            {
                return;
            }

            PlayAudio(AudioCueType.UiClick);
            GameEvents.RaiseLureMenuClosed();
            sessionController.SetPhaseInternal(GamePhase.CheckpointInvestigation);
        }

        /// <summary>
        /// Evaluates the chosen Lure bait option; matches move to Backroom combat while wrong options spike Suspicion.
        /// </summary>
        public void SelectLureBait(int optionIndex)
        {
            if (sessionController == null ||
                (sessionController.CurrentPhase != GamePhase.LureSelection &&
                 sessionController.CurrentPhase != GamePhase.CheckpointInvestigation) ||
                sessionController.CurrentZone != GameZone.Checkpoint ||
                npcActor == null ||
                npcActor.Profile == null ||
                !npcActor.IsActiveInCheckpoint ||
                npcActor.IsExiting)
            {
                return;
            }

            LureBaitOption[] baits = npcActor.Profile.lureBaits;
            if (baits == null || optionIndex < 0 || optionIndex >= baits.Length || baits[optionIndex] == null)
            {
                return;
            }

            LureBaitOption chosen = baits[optionIndex];
            GameEvents.RaiseLureMenuClosed();

            if (chosen.isCorrectMatch)
            {
                GameEvents.RaiseLureResolved(true, chosen.reactionDialogue);
                sessionController.ClearHeldItemInternal();
                sessionController.SetPhaseInternal(GamePhase.TransitioningToBackroom);

                IDoorController door = ResolveDoor();
                door?.SetDoorState(true, false);
                PlayAudio(AudioCueType.DoorOpen);

                Vector3 playerSpawnPos = backroomPlayerSpawn != null
                    ? backroomPlayerSpawn.position
                    : DefaultBackroomPlayerSpawn;
                Vector3 enemySpawnPos = backroomEnemySpawn != null
                    ? backroomEnemySpawn.position
                    : DefaultBackroomEnemySpawn;

                npcActor.RelocateToBackroom(enemySpawnPos);
                combatController?.PositionCombatantsAtSpawns(playerSpawnPos, enemySpawnPos);

                door?.SetDoorState(false, true);
                PlayAudio(AudioCueType.DoorLock);

                sessionController.SetZoneInternal(GameZone.Backroom);
                ResolveCameraRig()?.TransitionToZone(GameZone.Backroom);
                sessionController.SetPhaseInternal(GamePhase.BackroomCombat);
                combatController?.StartCombat(npcActor.Profile, npcActor.HasTier3CombatBuff);
                return;
            }

            sessionController.SetPhaseInternal(GamePhase.CheckpointInvestigation);
            PlayAudio(AudioCueType.ItemGiveReject);
            GameEvents.RaiseLureResolved(false, chosen.reactionDialogue);

            int penalty = sessionController.QueueConfig != null
                ? sessionController.QueueConfig.wrongBaitSuspicionGain
                : 30;
            npcActor.ModifyStats(penalty, 0, true, false);
        }

        private bool IsCheckpointReadyForDecision()
        {
            return sessionController != null &&
                   sessionController.CurrentPhase == GamePhase.CheckpointInvestigation &&
                   sessionController.CurrentZone == GameZone.Checkpoint &&
                   npcActor != null &&
                   npcActor.Profile != null &&
                   npcActor.IsActiveInCheckpoint &&
                   !npcActor.IsExiting;
        }

        private void HandleCivilianExitCompleted()
        {
            if (sessionController != null &&
                sessionController.CurrentPhase == GamePhase.CheckpointInvestigation)
            {
                sessionController.AdvanceQueueOrWin();
            }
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

        private ICameraRigController ResolveCameraRig()
        {
            if (cameraRig is UnityEngine.Object unityObj && unityObj == null)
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

        private static void PlayAudio(AudioCueType cue)
        {
            if (ServiceRegistry.TryGet(out IAudioService audio))
            {
                audio.PlayCue(cue);
            }
        }
    }
}
