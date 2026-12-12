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
                    "\u0e22\u0e31\u0e07\u0e40\u0e01\u0e47\u0e1a\u0e15\u0e31\u0e27\u0e2d\u0e22\u0e48\u0e32\u0e07\u0e40\u0e2a\u0e49\u0e19\u0e1c\u0e21\u0e15\u0e2d\u0e19\u0e19\u0e35\u0e49\u0e44\u0e21\u0e48\u0e44\u0e14\u0e49");
                return StealAttemptOutcome.InvalidState;
            }

            if (npc.HairPlucked)
            {
                string alreadyMsg = $"\u0e40\u0e01\u0e47\u0e1a\u0e15\u0e31\u0e27\u0e2d\u0e22\u0e48\u0e32\u0e07\u0e40\u0e2a\u0e49\u0e19\u0e1c\u0e21\u0e08\u0e32\u0e01 {npc.Profile.displayName} \u0e41\u0e25\u0e49\u0e27";
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                    speaker = "\u0e2d\u0e48\u0e32\u0e19\u0e43\u0e08",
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

            if (sessionController != null && sessionController.PlayerController != null)
            {
                sessionController.PlayerController.SetActingCasual(false);
            }

            float reach = cfg != null ? cfg.stealthReachRange : 2.25f;
            bool isBehind = npc.IsPointInBehindStealthArc(playerPos, reach);
            bool inVision = npc.IsPointInVisionCone(playerPos, crouchMultiplier);

            if (!isBehind || inVision)
            {
                int penalty = cfg != null ? cfg.caughtPluckHairSuspicion : 25;
                string caughtMsg = $"{npc.Profile.displayName} \u0e08\u0e31\u0e1a\u0e44\u0e14\u0e49\u0e27\u0e48\u0e32\u0e04\u0e38\u0e13\u0e40\u0e2d\u0e37\u0e49\u0e2d\u0e21\u0e21\u0e37\u0e2d\u0e44\u0e1b\u0e2b\u0e32! (+{penalty} \u0e23\u0e30\u0e41\u0e27\u0e07)";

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
                : (npc.Profile.tier1Item != null ? npc.Profile.tier1Item.itemName : "\u0e40\u0e2a\u0e49\u0e19\u0e1c\u0e21");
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
                statusTag = "\u0e23\u0e30\u0e14\u0e31\u0e1a 1 - \u0e04\u0e27\u0e32\u0e21\u0e15\u0e49\u0e2d\u0e07\u0e01\u0e32\u0e23 (\u0e40\u0e2a\u0e49\u0e19\u0e1c\u0e21)",
                sourceAction = StealthActionType.PluckHair
            };
            entryCreated = true;

            GameEvents.RaiseMindReadLogAdded(createdEntry);
            GameEvents.RaiseWhisperMessage(new WhisperMessage
            {
                speaker = $"\u0e2d\u0e48\u0e32\u0e19\u0e43\u0e08 ({npc.Profile.displayName})",
                text = mindText,
                isMindRead = true,
                isWarning = false,
                durationSeconds = 4.5f
            });
            GameEvents.RaiseStealthActionResolved(
                npc.Profile.npcId,
                StealthActionType.PluckHair,
                StealAttemptOutcome.Success,
                $"เก็บตัวอย่าง {sampleName} แล้ว");

            float scrutinyDuration = cfg != null && cfg.postPluckScrutinyDuration > 0f
                ? cfg.postPluckScrutinyDuration
                : 3.2f;
            npc.TriggerPostPluckTurnAround(playerPos, scrutinyDuration);
            PlayAudio(AudioCueType.NpcStartledTurn);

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
                    "\u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32\u0e15\u0e2d\u0e19\u0e19\u0e35\u0e49\u0e44\u0e21\u0e48\u0e44\u0e14\u0e49");
                return StealAttemptOutcome.InvalidState;
            }

            if (npc.PocketEvidenceStolen && npc.WeaponIntelStolen)
            {
                string doneMsg = $"\u0e02\u0e42\u0e21\u0e22\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e43\u0e19\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32\u0e02\u0e2d\u0e07 {npc.Profile.displayName} \u0e04\u0e23\u0e1a\u0e41\u0e25\u0e49\u0e27";
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                        speaker = "\u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32",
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

            if (sessionController != null && sessionController.PlayerController != null)
            {
                sessionController.PlayerController.SetActingCasual(false);
            }

            float reach = cfg != null ? cfg.stealthReachRange : 2.25f;
            bool isBehind = npc.IsPointInBehindStealthArc(playerPos, reach);
            bool inVision = npc.IsPointInVisionCone(playerPos, crouchMultiplier);

            if (!isBehind || inVision)
            {
                int penalty = cfg != null ? cfg.caughtPickpocketSuspicion : 35;
                string caughtMsg = $"{npc.Profile.displayName} \u0e08\u0e31\u0e1a\u0e21\u0e37\u0e2d\u0e04\u0e38\u0e13\u0e44\u0e14\u0e49! (+{penalty} \u0e23\u0e30\u0e41\u0e27\u0e07)";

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
                    string lockedMsg = $"\u0e22\u0e31\u0e07\u0e25\u0e47\u0e2d\u0e01\u0e2d\u0e22\u0e39\u0e48: \u0e40\u0e1e\u0e34\u0e48\u0e21\u0e04\u0e27\u0e32\u0e21\u0e44\u0e27\u0e49\u0e43\u0e08\u0e43\u0e2b\u0e49\u0e16\u0e36\u0e07 {t2Trust} \u0e2b\u0e23\u0e37\u0e2d\u0e40\u0e1a\u0e35\u0e48\u0e22\u0e07\u0e40\u0e1a\u0e19\u0e04\u0e27\u0e32\u0e21\u0e2a\u0e19\u0e43\u0e08\u0e02\u0e2d\u0e07 {npc.Profile.displayName} \u0e01\u0e48\u0e2d\u0e19";
                    PlayAudio(AudioCueType.ItemGiveReject);
                    GameEvents.RaiseWhisperMessage(new WhisperMessage
                    {
                        speaker = "\u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32",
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
                string itemName = tier2 != null ? tier2.itemName : "\u0e2b\u0e25\u0e31\u0e01\u0e10\u0e32\u0e19\u0e2a\u0e48\u0e27\u0e19\u0e15\u0e31\u0e27";
                string mindText = tier2 != null ? tier2.mindReadText : string.Empty;
                string statusTag = npc.Profile.role == NpcRole.Spy
                    ? "\u0e23\u0e30\u0e14\u0e31\u0e1a 2 - \u0e22\u0e37\u0e19\u0e22\u0e31\u0e19\u0e27\u0e48\u0e32\u0e40\u0e1b\u0e47\u0e19\u0e2a\u0e32\u0e22\u0e25\u0e31\u0e1a"
                    : "\u0e23\u0e30\u0e14\u0e31\u0e1a 2 - \u0e22\u0e37\u0e19\u0e22\u0e31\u0e19\u0e27\u0e48\u0e32\u0e40\u0e1b\u0e47\u0e19\u0e1e\u0e25\u0e40\u0e21\u0e37\u0e2d\u0e07";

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
                    speaker = $"\u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32 ({npc.Profile.displayName})",
                    text = mindText,
                    isMindRead = true,
                    isWarning = false,
                    durationSeconds = 4.5f
                });
                GameEvents.RaiseStealthActionResolved(
                    npc.Profile.npcId,
                    StealthActionType.Pickpocket,
                    StealAttemptOutcome.Success,
                    $"ขโมย {itemName} แล้ว");
                return StealAttemptOutcome.Success;
            }

            if (!npc.CanPickpocketTier3(cfg))
            {
                int t3Trust = cfg != null ? cfg.tier3TrustThreshold : 60;
                int t3DistractedTrust = cfg != null ? cfg.tier3DistractedTrustThreshold : 40;
                string lockedMsg = $"\u0e0a\u0e48\u0e2d\u0e07\u0e25\u0e31\u0e1a\u0e22\u0e31\u0e07\u0e25\u0e47\u0e2d\u0e01\u0e2d\u0e22\u0e39\u0e48: \u0e15\u0e49\u0e2d\u0e07\u0e21\u0e35\u0e04\u0e27\u0e32\u0e21\u0e44\u0e27\u0e49\u0e43\u0e08 {t3Trust} \u0e02\u0e36\u0e49\u0e19\u0e44\u0e1b \u0e2b\u0e23\u0e37\u0e2d\u0e01\u0e33\u0e25\u0e31\u0e07\u0e40\u0e2a\u0e35\u0e22\u0e2a\u0e21\u0e32\u0e18\u0e34\u0e41\u0e25\u0e30\u0e44\u0e27\u0e49\u0e43\u0e08 {t3DistractedTrust} \u0e02\u0e36\u0e49\u0e19\u0e44\u0e1b";
                PlayAudio(AudioCueType.ItemGiveReject);
                GameEvents.RaiseWhisperMessage(new WhisperMessage
                {
                        speaker = "\u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32",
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
            string tier3Name = tier3 != null ? tier3.itemName : "\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e2d\u0e32\u0e27\u0e38\u0e18\u0e17\u0e35\u0e48\u0e0b\u0e48\u0e2d\u0e19\u0e44\u0e27\u0e49";
            string tier3Text = tier3 != null ? tier3.mindReadText : string.Empty;
            string tier3Tag = tier3 != null && !string.IsNullOrEmpty(tier3.combatWeaknessLabel)
                ? $"ระดับ 3 เพิ่มความได้เปรียบในการต่อสู้ - {tier3.combatWeaknessLabel}"
                : "\u0e23\u0e30\u0e14\u0e31\u0e1a 3 - \u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e0a\u0e48\u0e27\u0e22\u0e15\u0e48\u0e2d\u0e2a\u0e39\u0e49";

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
                speaker = $"\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e15\u0e48\u0e2d\u0e2a\u0e39\u0e49 ({npc.Profile.displayName})",
                text = tier3Text,
                isMindRead = true,
                isWarning = false,
                durationSeconds = 4.5f
            });
            GameEvents.RaiseStealthActionResolved(
                npc.Profile.npcId,
                StealthActionType.Pickpocket,
                StealAttemptOutcome.Success,
                $"ขโมย {tier3Name} แล้ว");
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
