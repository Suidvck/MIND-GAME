using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Validates behind-the-back geometry and vision cones for Town stealth extractions:
    /// [F] Pluck Hair (Tier 1 Craving Mind-Read) and [R] Pickpocket (Tier 2 Identity -> Tier 3 Weapon Buff).
    /// </summary>
    public sealed class StealthExtractionController : MonoBehaviour
    {
        [SerializeField] private TownMissionSessionController sessionController;

        /// <summary>
        /// Wires the owning Town mission session controller.
        /// </summary>
        public void ConfigureReferences(TownMissionSessionController session)
        {
            sessionController = session;
        }

        /// <summary>
        /// Attempts behind-the-back hair plucking (Tier 1) against the target resident.
        /// </summary>
        public StealAttemptOutcome AttemptPluckHair(
            TownNpcAgent npc,
            Vector3 playerPos,
            Vector3 playerForward,
            float crouchMultiplier,
            NpcQueueConfigSO cfg)
        {
            return AttemptPluckHair(npc, playerPos, playerForward, crouchMultiplier, cfg, out _, out _);
        }

        /// <summary>
        /// Attempts behind-the-back hair plucking (Tier 1) and outputs the created intel entry when successful.
        /// </summary>
        public StealAttemptOutcome AttemptPluckHair(
            TownNpcAgent npc,
            Vector3 playerPos,
            Vector3 playerForward,
            float crouchMultiplier,
            NpcQueueConfigSO cfg,
            out MindReadLogEntry createdEntry,
            out bool entryCreated)
        {
            createdEntry = default;
            entryCreated = false;

            if (npc == null ||
                npc.Profile == null ||
                npc.IsEliminated ||
                npc.BehaviorState == NpcBehaviorState.InCombat ||
                npc.BehaviorState == NpcBehaviorState.WalkingToAlley)
            {
                GameEvents.RaiseStealthActionResolved(
                    npc != null && npc.Profile != null ? npc.Profile.npcId : string.Empty,
                    StealthActionType.PluckHair,
                    StealAttemptOutcome.InvalidState,
                    "Cannot pluck hair right now.");
                return StealAttemptOutcome.InvalidState;
            }

            if (npc.HairPlucked)
            {
                string alreadyMsg = $"Already extracted hair sample from {npc.Profile.displayName}.";
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = "Mind-Read",
                    text = alreadyMsg,
                    isMindRead = false,
                    isWarning = false,
                    durationSeconds = 3.0f
                });
                GameEvents.RaiseStealthActionResolved(
                    npc.Profile.npcId,
                    StealthActionType.PluckHair,
                    StealAttemptOutcome.AlreadyStolen,
                    alreadyMsg);
                return StealAttemptOutcome.AlreadyStolen;
            }

            float reach = cfg != null ? cfg.stealthReachRange : 2.25f;
            bool isBehind = npc.IsPointInBehindStealthArc(playerPos, reach);
            bool inVision = npc.IsPointInVisionCone(playerPos, crouchMultiplier);

            if (!isBehind || inVision)
            {
                int penalty = cfg != null ? cfg.caughtPluckHairSuspicion : 25;
                string caughtMsg = $"{npc.Profile.displayName} caught you reaching! (+{penalty} Suspicion)";

                npc.TriggerAlertToward(playerPos);
                PlayAudio(AudioCueType.SuspicionAlert);
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = npc.Profile.displayName,
                    text = caughtMsg,
                    isMindRead = false,
                    isWarning = true,
                    durationSeconds = 4.0f
                });
                GameEvents.RaiseStealthActionResolved(
                    npc.Profile.npcId,
                    StealthActionType.PluckHair,
                    StealAttemptOutcome.FailedCaughtLooking,
                    caughtMsg);
                npc.ModifyStats(penalty, 0, true, false);
                return StealAttemptOutcome.FailedCaughtLooking;
            }

            string sampleName = !string.IsNullOrEmpty(npc.Profile.hairSampleName)
                ? npc.Profile.hairSampleName
                : (npc.Profile.tier1Item != null ? npc.Profile.tier1Item.itemName : "Hair Strand");
            string mindText = !string.IsNullOrEmpty(npc.Profile.hairMindReadText)
                ? npc.Profile.hairMindReadText
                : (npc.Profile.tier1Item != null ? npc.Profile.tier1Item.mindReadText : string.Empty);

            npc.MarkHairPlucked();
            PlayAudio(AudioCueType.HairPluck);

            createdEntry = new MindReadLogEntry
            {
                npcId = npc.Profile.npcId,
                npcName = npc.Profile.displayName,
                tier = MindReadTier.Tier1Surface,
                itemName = sampleName,
                mindReadText = mindText,
                statusTag = "TIER 1 - CRAVING (HAIR)",
                sourceAction = StealthActionType.PluckHair
            };
            entryCreated = true;

            GameEvents.RaiseMindReadLogAdded(createdEntry);
            GameEvents.RaiseWhisperMessage(new WhisperMessage
            {
                speaker = $"Mind-Read ({npc.Profile.displayName})",
                text = mindText,
                isMindRead = true,
                isWarning = false,
                durationSeconds = 4.5f
            });
            GameEvents.RaiseStealthActionResolved(
                npc.Profile.npcId,
                StealthActionType.PluckHair,
                StealAttemptOutcome.Success,
                $"Plucked {sampleName}");

            return StealAttemptOutcome.Success;
        }

        /// <summary>
        /// Attempts behind-the-back pickpocketing (Tier 2 Identity first, then Tier 3 Weapon Weakness Buff).
        /// </summary>
        public StealAttemptOutcome AttemptPickpocket(
            TownNpcAgent npc,
            Vector3 playerPos,
            Vector3 playerForward,
            float crouchMultiplier,
            NpcQueueConfigSO cfg)
        {
            return AttemptPickpocket(npc, playerPos, playerForward, crouchMultiplier, cfg, out _, out _);
        }

        /// <summary>
        /// Attempts behind-the-back pickpocketing and outputs the created intel entry when successful.
        /// </summary>
        public StealAttemptOutcome AttemptPickpocket(
            TownNpcAgent npc,
            Vector3 playerPos,
            Vector3 playerForward,
            float crouchMultiplier,
            NpcQueueConfigSO cfg,
            out MindReadLogEntry createdEntry,
            out bool entryCreated)
        {
            createdEntry = default;
            entryCreated = false;

            if (npc == null ||
                npc.Profile == null ||
                npc.IsEliminated ||
                npc.BehaviorState == NpcBehaviorState.InCombat ||
                npc.BehaviorState == NpcBehaviorState.WalkingToAlley)
            {
                GameEvents.RaiseStealthActionResolved(
                    npc != null && npc.Profile != null ? npc.Profile.npcId : string.Empty,
                    StealthActionType.Pickpocket,
                    StealAttemptOutcome.InvalidState,
                    "Cannot pickpocket right now.");
                return StealAttemptOutcome.InvalidState;
            }

            if (npc.PocketEvidenceStolen && npc.WeaponIntelStolen)
            {
                string doneMsg = $"All pocket intel already stolen from {npc.Profile.displayName}.";
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = "Pickpocket",
                    text = doneMsg,
                    isMindRead = false,
                    isWarning = false,
                    durationSeconds = 3.0f
                });
                GameEvents.RaiseStealthActionResolved(
                    npc.Profile.npcId,
                    StealthActionType.Pickpocket,
                    StealAttemptOutcome.AlreadyStolen,
                    doneMsg);
                return StealAttemptOutcome.AlreadyStolen;
            }

            float reach = cfg != null ? cfg.stealthReachRange : 2.25f;
            bool isBehind = npc.IsPointInBehindStealthArc(playerPos, reach);
            bool inVision = npc.IsPointInVisionCone(playerPos, crouchMultiplier);

            if (!isBehind || inVision)
            {
                int penalty = cfg != null ? cfg.caughtPickpocketSuspicion : 35;
                string caughtMsg = $"{npc.Profile.displayName} caught your hand! (+{penalty} Suspicion)";

                npc.TriggerAlertToward(playerPos);
                PlayAudio(AudioCueType.SuspicionAlert);
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = npc.Profile.displayName,
                    text = caughtMsg,
                    isMindRead = false,
                    isWarning = true,
                    durationSeconds = 4.0f
                });
                GameEvents.RaiseStealthActionResolved(
                    npc.Profile.npcId,
                    StealthActionType.Pickpocket,
                    StealAttemptOutcome.FailedCaughtLooking,
                    caughtMsg);
                npc.ModifyStats(penalty, 0, true, false);
                return StealAttemptOutcome.FailedCaughtLooking;
            }

            if (!npc.PocketEvidenceStolen)
            {
                if (!npc.CanPickpocketTier2(cfg))
                {
                    int t2Trust = cfg != null ? cfg.tier2TrustThreshold : 30;
                    string lockedMsg = $"Locked: Build Trust >= {t2Trust} or distract {npc.Profile.displayName} with their craving first.";
                    PlayAudio(AudioCueType.ItemGiveReject);
                    GameEvents.RaiseWhisperMessage(new WhisperMessage
                    {
                        speaker = "Pickpocket",
                        text = lockedMsg,
                        isMindRead = false,
                        isWarning = true,
                        durationSeconds = 4.0f
                    });
                    GameEvents.RaiseStealthActionResolved(
                        npc.Profile.npcId,
                        StealthActionType.Pickpocket,
                        StealAttemptOutcome.LockedNeedTrustOrDistraction,
                        lockedMsg);
                    return StealAttemptOutcome.LockedNeedTrustOrDistraction;
                }

                StealableItemData tier2 = npc.Profile.GetItem(MindReadTier.Tier2Personal);
                string itemName = tier2 != null ? tier2.itemName : "Personal Evidence";
                string mindText = tier2 != null ? tier2.mindReadText : string.Empty;
                string statusTag = npc.Profile.role == NpcRole.Spy
                    ? "TIER 2 - CONFIRMED SPY"
                    : "TIER 2 - CONFIRMED CIVILIAN";

                npc.MarkPocketEvidenceStolen();
                PlayAudio(AudioCueType.PickpocketSuccess);

                createdEntry = new MindReadLogEntry
                {
                    npcId = npc.Profile.npcId,
                    npcName = npc.Profile.displayName,
                    tier = MindReadTier.Tier2Personal,
                    itemName = itemName,
                    mindReadText = mindText,
                    statusTag = statusTag,
                    sourceAction = StealthActionType.Pickpocket
                };
                entryCreated = true;

                GameEvents.RaiseMindReadLogAdded(createdEntry);
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = $"Pickpocket ({npc.Profile.displayName})",
                    text = mindText,
                    isMindRead = true,
                    isWarning = false,
                    durationSeconds = 4.5f
                });
                GameEvents.RaiseStealthActionResolved(
                    npc.Profile.npcId,
                    StealthActionType.Pickpocket,
                    StealAttemptOutcome.Success,
                    $"Stole {itemName}");
                return StealAttemptOutcome.Success;
            }

            if (!npc.CanPickpocketTier3(cfg))
            {
                int t3Trust = cfg != null ? cfg.tier3TrustThreshold : 60;
                int t3DistractedTrust = cfg != null ? cfg.tier3DistractedTrustThreshold : 40;
                string lockedMsg = $"Deep Pocket Locked: Needs Trust >= {t3Trust} or (Distracted & Trust >= {t3DistractedTrust}).";
                PlayAudio(AudioCueType.ItemGiveReject);
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = "Pickpocket",
                    text = lockedMsg,
                    isMindRead = false,
                    isWarning = true,
                    durationSeconds = 4.0f
                });
                GameEvents.RaiseStealthActionResolved(
                    npc.Profile.npcId,
                    StealthActionType.Pickpocket,
                    StealAttemptOutcome.LockedNeedTrustOrDistraction,
                    lockedMsg);
                return StealAttemptOutcome.LockedNeedTrustOrDistraction;
            }

            StealableItemData tier3 = npc.Profile.GetItem(MindReadTier.Tier3Core);
            string tier3Name = tier3 != null ? tier3.itemName : "Hidden Weapon Intel";
            string tier3Text = tier3 != null ? tier3.mindReadText : string.Empty;
            string tier3Tag = tier3 != null && !string.IsNullOrEmpty(tier3.combatWeaknessLabel)
                ? $"TIER 3 BUFF - {tier3.combatWeaknessLabel}"
                : "TIER 3 - COMBAT BUFF";

            npc.MarkWeaponIntelStolen();
            PlayAudio(AudioCueType.PickpocketSuccess);

            createdEntry = new MindReadLogEntry
            {
                npcId = npc.Profile.npcId,
                npcName = npc.Profile.displayName,
                tier = MindReadTier.Tier3Core,
                itemName = tier3Name,
                mindReadText = tier3Text,
                statusTag = tier3Tag,
                sourceAction = StealthActionType.Pickpocket
            };
            entryCreated = true;

            GameEvents.RaiseMindReadLogAdded(createdEntry);
            GameEvents.RaiseWhisperMessage(new WhisperMessage
            {
                speaker = $"Combat Intel ({npc.Profile.displayName})",
                text = tier3Text,
                isMindRead = true,
                isWarning = false,
                durationSeconds = 4.5f
            });
            GameEvents.RaiseStealthActionResolved(
                npc.Profile.npcId,
                StealthActionType.Pickpocket,
                StealAttemptOutcome.Success,
                $"Stole {tier3Name}");
            return StealAttemptOutcome.Success;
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
