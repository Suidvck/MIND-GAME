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
