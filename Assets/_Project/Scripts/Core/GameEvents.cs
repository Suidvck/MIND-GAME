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
        }
    }
}
