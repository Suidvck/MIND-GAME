using System;

namespace MindGame.Core
{
    public static class GameEvents
    {
        public static event Action<GamePhase> OnPhaseChanged;
        public static event Action<GameZone> OnZoneChanged;
        public static event Action<NpcRuntimeSnapshot> OnNpcSpawned;
        public static event Action<NpcRuntimeSnapshot> OnNpcStatsChanged;
        public static event Action<MindReadLogEntry> OnMindReadLogAdded;
        public static event Action<MindReadTier, StealAttemptOutcome, string> OnStealAttemptResolved;
        public static event Action<ShelfItemType> OnHeldShelfItemChanged;
        public static event Action<LureBaitOption[]> OnLureMenuRequested;
        public static event Action OnLureMenuClosed;
        public static event Action<bool, string> OnLureResolved;
        public static event Action<CombatStateSnapshot> OnCombatStateUpdated;
        public static event Action<string> OnCombatBannerMessage;
        public static event Action<bool, GameEndReason, string> OnGameEnded;

        public static event Action<MissionStatusSnapshot> OnMissionStatusChanged;
        public static event Action<InteractionPromptSnapshot> OnInteractionPromptChanged;
        public static event Action<WhisperMessage> OnWhisperMessage;
        public static event Action<DialogueOverlaySnapshot> OnDialogueOverlayUpdated;
        public static event Action<TownNpcSummarySnapshot> OnTownNpcUpdated;
        public static event Action<string, StealthActionType, StealAttemptOutcome, string> OnStealthActionResolved;
        public static event Action OnIntelDossierToggleRequested;

        public static event Action<ChapterDefinitionData> OnChapterStarted;
        public static event Action<CutsceneOverlaySnapshot> OnCutsceneUpdated;
        public static event Action<GamePhase> OnMenuStateChanged;
        public static event Action<bool> OnPlayerCrouchChanged;
        public static event Action<EscortStatusSnapshot> OnEscortStatusChanged;
        public static event Action<PostPluckScrutinySnapshot> OnPostPluckScrutinyUpdated;
        public static event Action<bool> OnPlayerActCasualChanged;
        public static event Action<FakeIntelStageSnapshot> OnFakeIntelStageUpdated;
        public static event Action<string, IntelVerdictTag> OnIntelVerdictTagged;
        public static event Action<TheftQteSnapshot> OnTheftQteUpdated;
        public static event Action<PolicePursuitSnapshot> OnPolicePursuitUpdated;

        public static void RaisePhaseChanged(GamePhase phase) => OnPhaseChanged?.Invoke(phase);
        public static void RaiseZoneChanged(GameZone zone) => OnZoneChanged?.Invoke(zone);
        public static void RaiseNpcSpawned(NpcRuntimeSnapshot snapshot) => OnNpcSpawned?.Invoke(snapshot);
        public static void RaiseNpcStatsChanged(NpcRuntimeSnapshot snapshot) => OnNpcStatsChanged?.Invoke(snapshot);
        public static void RaiseMindReadLogAdded(MindReadLogEntry entry) => OnMindReadLogAdded?.Invoke(entry);
        public static void RaiseStealAttemptResolved(MindReadTier tier, StealAttemptOutcome outcome, string message) => OnStealAttemptResolved?.Invoke(tier, outcome, message);
        public static void RaiseHeldShelfItemChanged(ShelfItemType itemType) => OnHeldShelfItemChanged?.Invoke(itemType);
        public static void RaiseLureMenuRequested(LureBaitOption[] options) => OnLureMenuRequested?.Invoke(options);
        public static void RaiseLureMenuClosed() => OnLureMenuClosed?.Invoke();
        public static void RaiseLureResolved(bool success, string message) => OnLureResolved?.Invoke(success, message);
        public static void RaiseCombatStateUpdated(CombatStateSnapshot snapshot) => OnCombatStateUpdated?.Invoke(snapshot);
        public static void RaiseCombatBannerMessage(string message) => OnCombatBannerMessage?.Invoke(message);
        public static void RaiseGameEnded(bool won, GameEndReason reason, string detail) => OnGameEnded?.Invoke(won, reason, detail);

        public static void RaiseMissionStatusChanged(MissionStatusSnapshot snapshot) => OnMissionStatusChanged?.Invoke(snapshot);
        public static void RaiseInteractionPromptChanged(InteractionPromptSnapshot snapshot) => OnInteractionPromptChanged?.Invoke(snapshot);
        public static void RaiseWhisperMessage(WhisperMessage message) => OnWhisperMessage?.Invoke(message);
        public static void RaiseDialogueOverlayUpdated(DialogueOverlaySnapshot snapshot) => OnDialogueOverlayUpdated?.Invoke(snapshot);
        public static void RaiseTownNpcUpdated(TownNpcSummarySnapshot snapshot) => OnTownNpcUpdated?.Invoke(snapshot);
        public static void RaiseStealthActionResolved(string npcId, StealthActionType action, StealAttemptOutcome outcome, string message) =>
            OnStealthActionResolved?.Invoke(npcId, action, outcome, message);
        public static void RaiseIntelDossierToggleRequested() => OnIntelDossierToggleRequested?.Invoke();
        public static void RaiseChapterStarted(ChapterDefinitionData chapter) => OnChapterStarted?.Invoke(chapter);
        public static void RaiseCutsceneUpdated(CutsceneOverlaySnapshot snapshot) => OnCutsceneUpdated?.Invoke(snapshot);
        public static void RaiseMenuStateChanged(GamePhase phase) => OnMenuStateChanged?.Invoke(phase);
        public static void RaisePlayerCrouchChanged(bool isCrouching) => OnPlayerCrouchChanged?.Invoke(isCrouching);
        public static void RaiseEscortStatusChanged(EscortStatusSnapshot snapshot) => OnEscortStatusChanged?.Invoke(snapshot);
        public static void RaisePostPluckScrutinyUpdated(PostPluckScrutinySnapshot snapshot) => OnPostPluckScrutinyUpdated?.Invoke(snapshot);
        public static void RaisePlayerActCasualChanged(bool isActingCasual) => OnPlayerActCasualChanged?.Invoke(isActingCasual);
        public static void RaiseFakeIntelStageUpdated(FakeIntelStageSnapshot snapshot) => OnFakeIntelStageUpdated?.Invoke(snapshot);
        public static void RaiseIntelVerdictTagged(string npcId, IntelVerdictTag verdict) => OnIntelVerdictTagged?.Invoke(npcId, verdict);
        public static void RaiseTheftQteUpdated(TheftQteSnapshot snapshot) => OnTheftQteUpdated?.Invoke(snapshot);
        public static void RaisePolicePursuitUpdated(PolicePursuitSnapshot snapshot) => OnPolicePursuitUpdated?.Invoke(snapshot);

        public static void ClearAllListeners()
        {
            OnPhaseChanged = null;
            OnZoneChanged = null;
            OnNpcSpawned = null;
            OnNpcStatsChanged = null;
            OnMindReadLogAdded = null;
            OnStealAttemptResolved = null;
            OnHeldShelfItemChanged = null;
            OnLureMenuRequested = null;
            OnLureMenuClosed = null;
            OnLureResolved = null;
            OnCombatStateUpdated = null;
            OnCombatBannerMessage = null;
            OnGameEnded = null;
            OnMissionStatusChanged = null;
            OnInteractionPromptChanged = null;
            OnWhisperMessage = null;
            OnDialogueOverlayUpdated = null;
            OnTownNpcUpdated = null;
            OnStealthActionResolved = null;
            OnIntelDossierToggleRequested = null;
            OnChapterStarted = null;
            OnCutsceneUpdated = null;
            OnMenuStateChanged = null;
            OnPlayerCrouchChanged = null;
            OnEscortStatusChanged = null;
            OnPostPluckScrutinyUpdated = null;
            OnPlayerActCasualChanged = null;
            OnFakeIntelStageUpdated = null;
            OnIntelVerdictTagged = null;
            OnTheftQteUpdated = null;
            OnPolicePursuitUpdated = null;
        }
    }
}
