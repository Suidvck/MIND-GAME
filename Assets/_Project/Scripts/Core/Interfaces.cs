using System.Collections.Generic;
using UnityEngine;

namespace MindGame.Core
{
    public interface IGameSessionController
    {
        GamePhase CurrentPhase { get; }
        GameZone CurrentZone { get; }
        ShelfItemType HeldShelfItem { get; }
        INpcActorController ActiveNpc { get; }
        int CiviliansApprovedCount { get; }
        int SpiesEliminatedCount { get; }

        void SelectShelfItem(ShelfItemType itemType);
        void GiveHeldItemToActiveNpc();
        void GiveShelfItemDirectly(ShelfItemType itemType);
        StealAttemptOutcome AttemptSteal(MindReadTier tier);
        void ApproveCurrentNpc();
        void RequestLureMenu();
        void CancelLureMenu();
        void SelectLureBait(int optionIndex);
        void HandlePublicCombatViolation();
        void CompleteBackroomCombat(bool playerWon);
        void TriggerLoss(GameEndReason reason, string detail);
        void RestartGame();
    }

    public interface INpcActorController
    {
        NpcProfileData Profile { get; }
        int Suspicion { get; }
        int Trust { get; }
        AttentionState Attention { get; }
        float DistractedTimeRemaining { get; }
        bool HasTier3CombatBuff { get; }

        bool IsTierStolen(MindReadTier tier);
        bool CanAccessTier(MindReadTier tier, NpcQueueConfigSO config);
        NpcRuntimeSnapshot BuildSnapshot(int queueIndex, int queueTotal);
    }

    public interface INpcVisualController
    {
        void ApplyProfileAppearance(NpcProfileData profile);
        void SetAttentionVisual(AttentionState state);
        void PlayReactionFlash(bool positive);
    }

    public interface IDoorController
    {
        bool IsLocked { get; }
        bool IsOpen { get; }
        void SetDoorState(bool open, bool locked);
    }

    public interface ICombatVisualController
    {
        void ConfigureEnemyAppearance(NpcProfileData profile);
        void UpdateCombatants(
            Vector3 playerPos,
            Vector3 playerForward,
            Vector3 enemyPos,
            Vector3 enemyForward,
            bool playerBlocking,
            CombatActionType playerAction);
        void SetEnemyTelegraph(
            bool active,
            AttackSide side,
            bool boostedByMindRead,
            float progress,
            bool isHeavy);
        void TriggerHitFeedback(bool targetIsEnemy, bool wasParryOrStagger);
        void ResetVisuals();
    }

    public interface ICameraRigController
    {
        void SnapToZone(GameZone zone);
        void TransitionToZone(GameZone zone);
        void TriggerShake(float intensity, float duration);
    }

    public interface IAudioService
    {
        void PlayCue(AudioCueType cue);
    }

    public interface IShelfInteractable
    {
        ShelfItemType ItemType { get; }
        void SetSelected(bool selected);
    }

    public interface IBackroomCombatController
    {
        bool IsCombatActive { get; }
        void StartCombat(NpcProfileData enemyProfile, bool hasTier3Buff);
        void StopCombat();
        void SubmitPlayerAction(CombatActionType action);
        void SetPlayerBlockHeld(bool held);
        void SetPlayerMoveInput(Vector2 moveInput);
        CombatStateSnapshot GetSnapshot();
    }

    public interface ITownSessionController
    {
        GamePhase CurrentPhase { get; }
        GameZone CurrentZone { get; }
        ShelfItemType HeldPropItem { get; }
        string ActiveDialogueNpcId { get; }
        string ActiveEscortNpcId { get; }
        int SpiesEliminatedCount { get; }
        int TotalSpiesCount { get; }
        IReadOnlyList<ITownNpcController> TownNpcs { get; }

        ITownNpcController GetNpcById(string npcId);
        void PickUpTownProp(ShelfItemType itemType);
        void OpenDialogueWithNpc(string npcId);
        void CloseDialogue();
        void RequestSmallTalkObservation();
        void GiveHeldItemToNpc(string npcId);
        void OpenLureSelectionInDialogue();
        void BackFromLureSelection();
        void SelectLureBaitForActiveNpc(int optionIndex);
        StealAttemptOutcome AttemptPluckHair(string npcId);
        StealAttemptOutcome AttemptPickpocket(string npcId);
        StealAttemptOutcome RequestPickpocket(string npcId);
        void HandlePublicCombatViolation();
        void CompleteAlleyCombat(bool playerWon);
        void TriggerLoss(GameEndReason reason, string detail);
        void RestartGame();
        MissionStatusSnapshot GetMissionSnapshot();
        IReadOnlyList<MindReadLogEntry> GetCollectedIntel();
        EscortStatusSnapshot GetEscortSnapshot();
        PostPluckScrutinySnapshot GetScrutinySnapshot();
        FakeIntelStageSnapshot GetFakeIntelSnapshot();
        void SetPlayerActingCasual(bool actingCasual);
        void SetResidentIntelVerdict(string npcId, IntelVerdictTag verdict);
        IntelVerdictTag GetResidentIntelVerdict(string npcId);
        void TransmitFakeIntel();
    }

    public interface ITownNpcController
    {
        NpcProfileData Profile { get; }
        Transform ActorTransform { get; }
        Vector3 WorldPosition { get; }
        Vector3 Forward { get; }
        int Suspicion { get; }
        int Trust { get; }
        AttentionState Attention { get; }
        NpcBehaviorState BehaviorState { get; }
        float DistractedTimeRemaining { get; }
        bool HairPlucked { get; }
        bool PocketEvidenceStolen { get; }
        bool WeaponIntelStolen { get; }
        bool HasTier3CombatBuff { get; }
        bool IsEliminated { get; }

        bool IsPointInVisionCone(Vector3 worldPoint, float crouchMultiplier);
        bool IsPointInBehindStealthArc(Vector3 worldPoint, float maxDistance);
        TownNpcSummarySnapshot BuildTownSnapshot();
    }

    public interface ITownPlayerController
    {
        Transform PlayerTransform { get; }
        Vector3 WorldPosition { get; }
        Vector3 Forward { get; }
        bool IsCrouching { get; }
        bool IsActingCasual { get; }
        bool IsMovementLocked { get; }

        void SetMovementLocked(bool locked);
        void SetActingCasual(bool actingCasual);
        void TeleportTo(Vector3 position, float yawDegrees);
        void SetHeldPropVisual(ShelfItemType itemType);
        void PlayStealthGesture(StealthActionType action);
    }

    public interface ITownNpcVisualController
    {
        void ApplyProfileAppearance(NpcProfileData profile);
        void UpdateDiegeticState(NpcBehaviorState behavior, AttentionState attention, int suspicion, bool behindStealthReady, bool isEliminated);
        void UpdateVisionConeGeometry(float range, float halfAngleDegrees);
        void PlayReactionFlash(bool positive);
    }

    public interface ITownPropInteractable
    {
        ShelfItemType ItemType { get; }
        string PropLabel { get; }
        Vector3 WorldPosition { get; }
        void SetHighlighted(bool highlighted);

        /// <summary>False while a picked-up prop waits to respawn (default: always available).</summary>
        bool IsAvailable => true;

        /// <summary>Called after the player took the prop (default: nothing).</summary>
        void Consume() { }
    }

    public interface ITownCameraController
    {
        Transform CameraTransform { get; }
        float CurrentYaw { get; }

        void SetExploreTarget(Transform followTarget);
        void EnterAlleyCombatFraming();
        void ExitAlleyCombatFraming();
        void SetCameraInputEnabled(bool enabled);
        void TriggerShake(float intensity, float duration);
    }

    public interface ICampaignFlowController
    {
        string ActiveChapterId { get; }
        bool HasActiveOperation { get; }
        IReadOnlyList<ChapterDefinitionData> Chapters { get; }

        void OpenMainMenu();
        void OpenChapterSelect();
        void ResumeActiveOperation();
        void StartChapter(string chapterId, bool playCutscene = true);
        void AdvanceCutsceneBeat();
        void SkipCutscene();
        void QuitApplication();
        CutsceneOverlaySnapshot GetCutsceneSnapshot();
    }

    public interface ICinematicCameraController
    {
        void EnterMenuOrbit();
        void SetCinematicShot(Vector3 position, Vector3 lookAtPoint, float fov, bool instant);
        void ExitCinematicToExplore();
    }
}
