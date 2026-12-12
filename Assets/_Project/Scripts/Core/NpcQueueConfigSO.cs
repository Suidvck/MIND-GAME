using System.Collections.Generic;
using UnityEngine;

namespace MindGame.Core
{
    [CreateAssetMenu(fileName = "NpcQueueConfig", menuName = "MindGame/NPC Queue Config", order = 2)]
    public sealed class NpcQueueConfigSO : ScriptableObject
    {
        [Header("Incoming Checkpoint Queue")]
        public List<NpcProfileSO> npcProfiles = new List<NpcProfileSO>();

        [Header("Manipulation & Craving Tuning")]
        public int cravingTrustGain = 35;
        public int cravingSuspicionDrop = 20;
        public float cravingDistractDuration = 7.0f;
        public int wrongItemSuspicionGain = 10;

        [Header("Steal & Mind-Read Tuning")]
        public int caughtStealSuspicionT1 = 25;
        public int caughtStealSuspicionT2 = 30;
        public int caughtStealSuspicionT3 = 35;
        public int tier2TrustThreshold = 30;
        public int tier3TrustThreshold = 60;
        public int tier3DistractedTrustThreshold = 40;

        [Header("Lure Tuning")]
        public int wrongBaitSuspicionGain = 30;

        [Header("Attention Cycle Tuning (Seconds)")]
        public float lookAtDurationMin = 3.5f;
        public float lookAtDurationMax = 5.0f;
        public float lookAwayDurationMin = 2.5f;
        public float lookAwayDurationMax = 3.5f;

        [Header("Semi-Open-World Town Stealth & Vision Tuning")]
        public float interactRange = 2.6f;
        public float stealthReachRange = 2.25f;
        public float behindArcMaxDot = -0.25f;
        public float npcVisionRange = 10.5f;
        public float npcVisionHalfAngleDeg = 68f;
        public float distractedVisionRange = 2.8f;
        public float distractedVisionHalfAngleDeg = 38f;
        public float crouchVisionRangeMultiplier = 0.68f;
        public float npcPatrolSpeed = 1.65f;
        public float npcWalkToAlleySpeed = 3.8f;
        public int caughtPluckHairSuspicion = 25;
        public int caughtPickpocketSuspicion = 35;
        public float playerWalkSpeed = 4.6f;
        public float playerCrouchSpeed = 2.4f;
        public float playerSprintSpeed = 6.4f;

        [Header("Suspicion Decay Over Time")]
        public float suspicionDecayDelaySeconds = 4.0f;
        public float suspicionDecayRatePerSecond = 2.5f;
        public int suspicionMinFloor = 0;

        [Header("Escort Walk-Along & Time-Escalating Suspicion")]
        public float escortFollowStopDistance = 1.75f;
        public float escortMaxSeparationDistance = 5.5f;
        public float escortBaseSuspicionRatePerSec = 2.8f;
        public float escortSuspicionAccelPerSec = 0.45f;
        public float escortSeparatedSuspicionMultiplier = 1.85f;
        public float alleyEntryPlayerX = 13.8f;
        public float alleyEntryNpcX = 13.6f;

        [Header("Staring / Tailing Suspicion (TownExploration)")]
        public float stareDetectionRange = 7.5f;
        public float stareGraceSeconds = 2.2f;
        public float stareSuspicionRatePerSec = 5.0f;
        public float stareCrouchMultiplier = 1.6f;

        [Header("Post-Pluck Instant Turnaround & Act Casual")]
        public float postPluckScrutinyDuration = 3.2f;
        public float actCasualReactionGraceSeconds = 1.1f;
        public float postPluckFailSuspicionRatePerSec = 22.0f;
        public float playerCasualWalkSpeed = 2.0f;

        public int GetCaughtSuspicionPenalty(MindReadTier tier)
        {
            switch (tier)
            {
                case MindReadTier.Tier1Surface:
                    return caughtStealSuspicionT1;
                case MindReadTier.Tier2Personal:
                    return caughtStealSuspicionT2;
                case MindReadTier.Tier3Core:
                    return caughtStealSuspicionT3;
                default:
                    return caughtStealSuspicionT1;
            }
        }
    }
}
