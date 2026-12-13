using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Executes pickpocket / mind-read attempts against the active Checkpoint NPC
    /// enforcing AttentionState, Trust/Distraction tier gates, and Suspicion penalties.
    /// </summary>
    public sealed class StealMindReadController : MonoBehaviour
    {
        [SerializeField] private GameSessionController sessionController;
        [SerializeField] private NpcActorController npcActor;

        /// <summary>
        /// Wires session and active NPC actor references from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(GameSessionController session, NpcActorController actor)
        {
            sessionController = session;
            npcActor = actor;
        }

        /// <summary>
        /// Attempts to steal the item for the requested tier and emits Mind-Read log / steal feedback events.
        /// </summary>
        public StealAttemptOutcome AttemptSteal(MindReadTier tier)
        {
            if (sessionController == null ||
                sessionController.CurrentPhase != GamePhase.CheckpointInvestigation ||
                sessionController.CurrentZone != GameZone.Checkpoint ||
                npcActor == null ||
                npcActor.Profile == null ||
                !npcActor.IsActiveInCheckpoint ||
                npcActor.IsExiting)
            {
                GameEvents.RaiseStealAttemptResolved(
                    tier,
                    StealAttemptOutcome.InvalidState,
                    "ไม่สามารถอ่านใจนอกช่วงการสอบสวนที่ด่านตรวจได้");
                return StealAttemptOutcome.InvalidState;
            }

            if (npcActor.IsTierStolen(tier))
            {
                GameEvents.RaiseStealAttemptResolved(
                    tier,
                    StealAttemptOutcome.AlreadyStolen,
                    "เก็บข้อมูลชิ้นนี้ไปแล้ว");
                return StealAttemptOutcome.AlreadyStolen;
            }

            NpcQueueConfigSO config = sessionController.QueueConfig;

            if (npcActor.Attention == AttentionState.LookingAtPlayer)
            {
                int penalty = config != null
                    ? config.GetCaughtSuspicionPenalty(tier)
                    : GetFallbackCaughtPenalty(tier);

                PlayAudio(AudioCueType.StealCaught);
                GameEvents.RaiseStealAttemptResolved(
                    tier,
                    StealAttemptOutcome.FailedCaughtLooking,
                    $"ถูกจับได้ว่าแอบมอง! ความระแวง +{penalty}");
                npcActor.ModifyStats(penalty, 0, true, false);
                return StealAttemptOutcome.FailedCaughtLooking;
            }

            if (!npcActor.CanAccessTier(tier, config))
            {
                PlayAudio(AudioCueType.ItemGiveReject);
                GameEvents.RaiseStealAttemptResolved(
                    tier,
                    StealAttemptOutcome.LockedNeedTrustOrDistraction,
                    BuildLockedMessage(tier, config));
                return StealAttemptOutcome.LockedNeedTrustOrDistraction;
            }

            StealableItemData item = npcActor.Profile.GetItem(tier);
            npcActor.MarkTierStolen(tier);
            npcActor.TriggerVisualReaction(true);
            PlayAudio(AudioCueType.StealSuccess);

            MindReadLogEntry entry = new MindReadLogEntry
            {
                npcId = npcActor.Profile.npcId,
                npcName = npcActor.Profile.displayName,
                tier = tier,
                itemName = item != null ? item.itemName : tier.ToString(),
                mindReadText = item != null ? item.mindReadText : string.Empty,
                statusTag = BuildStatusTag(tier, npcActor.Profile, item)
            };

            GameEvents.RaiseMindReadLogAdded(entry);
            GameEvents.RaiseStealAttemptResolved(
                tier,
                StealAttemptOutcome.Success,
                $"ดึงข้อมูล {entry.itemName} สำเร็จ");

            return StealAttemptOutcome.Success;
        }

        private static int GetFallbackCaughtPenalty(MindReadTier tier)
        {
            switch (tier)
            {
                case MindReadTier.Tier1Surface:
                    return 25;
                case MindReadTier.Tier2Personal:
                    return 30;
                case MindReadTier.Tier3Core:
                    return 35;
                default:
                    return 25;
            }
        }

        private static string BuildLockedMessage(MindReadTier tier, NpcQueueConfigSO config)
        {
            if (tier == MindReadTier.Tier2Personal)
            {
                int threshold = config != null ? config.tier2TrustThreshold : 30;
                return $"ยังล็อกอยู่: ต้องมีความไว้ใจอย่างน้อย {threshold} หรือทำให้เป้าหมายเสียสมาธิก่อน";
            }

            if (tier == MindReadTier.Tier3Core)
            {
                int trustThreshold = config != null ? config.tier3TrustThreshold : 60;
                int distractedTrust = config != null ? config.tier3DistractedTrustThreshold : 40;
                return $"ยังล็อกอยู่: ต้องมีความไว้ใจอย่างน้อย {trustThreshold} หรือ (เสียสมาธิและไว้ใจอย่างน้อย {distractedTrust})";
            }

            return "ยังล็อกอยู่";
        }

        private static string BuildStatusTag(MindReadTier tier, NpcProfileData profile, StealableItemData item)
        {
            switch (tier)
            {
                case MindReadTier.Tier1Surface:
                    return "ระดับ 1 - ความต้องการ";
                case MindReadTier.Tier2Personal:
                    return profile.role == NpcRole.Spy ? "ระดับ 2 - ข้อมูลสายลับ" : "ระดับ 2 - ยืนยันพลเมือง";
                case MindReadTier.Tier3Core:
                    return !string.IsNullOrEmpty(item?.combatWeaknessLabel)
                        ? $"ระดับ 3 บัฟต่อสู้ - {item.combatWeaknessLabel}"
                        : "ระดับ 3 - ข้อมูลช่วยต่อสู้";
                default:
                    return tier.ToString();
            }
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
