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
}
