using System;
using UnityEngine;

namespace MindGame.Core
{
    [Serializable]
    public sealed class StealableItemData
    {
        public MindReadTier tier = MindReadTier.Tier1Surface;
        public string itemName = string.Empty;
        [TextArea(2, 4)]
        public string mindReadText = string.Empty;
        public int requiredTrust;
        public bool allowWhenDistractedBypass = true;
        public AttackSide revealedAttackSide = AttackSide.Center;
        public string combatWeaknessLabel = string.Empty;

        public StealableItemData Clone()
        {
            return new StealableItemData
            {
                tier = tier,
                itemName = itemName,
                mindReadText = mindReadText,
                requiredTrust = requiredTrust,
                allowWhenDistractedBypass = allowWhenDistractedBypass,
                revealedAttackSide = revealedAttackSide,
                combatWeaknessLabel = combatWeaknessLabel
            };
        }
    }

    [Serializable]
    public sealed class LureBaitOption
    {
        [TextArea(1, 3)]
        public string optionText = string.Empty;
        public bool isCorrectMatch;
        [TextArea(1, 3)]
        public string reactionDialogue = string.Empty;

        public LureBaitOption Clone()
        {
            return new LureBaitOption
            {
                optionText = optionText,
                isCorrectMatch = isCorrectMatch,
                reactionDialogue = reactionDialogue
            };
        }
    }

    [Serializable]
    public sealed class NpcProfileData
    {
        public string npcId = string.Empty;
        public string displayName = string.Empty;
        public NpcRole role = NpcRole.Civilian;
        public string coverStory = string.Empty;
        public Color placeholderCoatColor = new Color(0.29f, 0.42f, 0.54f, 1f);
        [Range(0, 100)]
        public int initialSuspicion = 10;
        [Range(0, 100)]
        public int initialTrust = 15;
        public ShelfItemType cravingItem = ShelfItemType.Coffee;
        [TextArea(1, 3)]
        public string greetingLine = string.Empty;
        [TextArea(1, 3)]
        public string approveLine = string.Empty;
        public StealableItemData tier1Item = new StealableItemData();
        public StealableItemData tier2Item = new StealableItemData();
        public StealableItemData tier3Item = new StealableItemData();
        public LureBaitOption[] lureBaits = new LureBaitOption[3];
        public int maxHp = 80;
        public int lightDamage = 12;
        public int heavyDamage = 22;
        public AttackSide primaryAttackSide = AttackSide.Right;

        [Header("Semi-Open-World Town District Data")]
        public string townLocationLabel = string.Empty;
        public Vector3 spawnPosition;
        public float spawnYaw;
        public Vector3[] patrolWaypoints = Array.Empty<Vector3>();
        public float[] scanYawOffsets = new[] { -45f, 45f };
        public string[] observationDialogueLines = Array.Empty<string>();
        public string hairSampleName = string.Empty;
        [TextArea(2, 4)]
        public string hairMindReadText = string.Empty;
        public string portraitResourcePath = string.Empty;

        public StealableItemData GetItem(MindReadTier tier)
        {
            switch (tier)
            {
                case MindReadTier.Tier1Surface:
                    return tier1Item;
                case MindReadTier.Tier2Personal:
                    return tier2Item;
                case MindReadTier.Tier3Core:
                    return tier3Item;
                default:
                    return tier1Item;
            }
        }

        public NpcProfileData Clone()
        {
            LureBaitOption[] copiedBaits = new LureBaitOption[lureBaits != null ? lureBaits.Length : 0];
            for (int i = 0; i < copiedBaits.Length; i++)
            {
                copiedBaits[i] = lureBaits[i] != null ? lureBaits[i].Clone() : new LureBaitOption();
            }

            Vector3[] copiedWaypoints = patrolWaypoints != null ? new Vector3[patrolWaypoints.Length] : Array.Empty<Vector3>();
            if (patrolWaypoints != null)
            {
                Array.Copy(patrolWaypoints, copiedWaypoints, patrolWaypoints.Length);
            }

            float[] copiedScanOffsets = scanYawOffsets != null ? new float[scanYawOffsets.Length] : Array.Empty<float>();
            if (scanYawOffsets != null)
            {
                Array.Copy(scanYawOffsets, copiedScanOffsets, scanYawOffsets.Length);
            }

            string[] copiedDialogueLines = observationDialogueLines != null ? new string[observationDialogueLines.Length] : Array.Empty<string>();
            if (observationDialogueLines != null)
            {
                Array.Copy(observationDialogueLines, copiedDialogueLines, observationDialogueLines.Length);
            }

            return new NpcProfileData
            {
                npcId = npcId,
                displayName = displayName,
                role = role,
                coverStory = coverStory,
                placeholderCoatColor = placeholderCoatColor,
                initialSuspicion = initialSuspicion,
                initialTrust = initialTrust,
                cravingItem = cravingItem,
                greetingLine = greetingLine,
                approveLine = approveLine,
                tier1Item = tier1Item != null ? tier1Item.Clone() : new StealableItemData(),
                tier2Item = tier2Item != null ? tier2Item.Clone() : new StealableItemData(),
                tier3Item = tier3Item != null ? tier3Item.Clone() : new StealableItemData(),
                lureBaits = copiedBaits,
                maxHp = maxHp,
                lightDamage = lightDamage,
                heavyDamage = heavyDamage,
                primaryAttackSide = primaryAttackSide,
                townLocationLabel = townLocationLabel,
                spawnPosition = spawnPosition,
                spawnYaw = spawnYaw,
                patrolWaypoints = copiedWaypoints,
                scanYawOffsets = copiedScanOffsets,
                observationDialogueLines = copiedDialogueLines,
                hairSampleName = hairSampleName,
                hairMindReadText = hairMindReadText,
                portraitResourcePath = portraitResourcePath
            };
        }
    }

    [Serializable]
    public struct MindReadLogEntry
    {
        public string npcId;
        public string npcName;
        public MindReadTier tier;
        public string itemName;
        public string mindReadText;
        public string statusTag;
        public StealthActionType sourceAction;
    }

    [Serializable]
    public struct NpcRuntimeSnapshot
    {
        public string npcId;
        public string displayName;
        public string coverStory;
        public NpcRole role;
        public int suspicion;
        public int trust;
        public AttentionState attentionState;
        public float distractedTimeRemaining;
        public bool tier1Stolen;
        public bool tier2Stolen;
        public bool tier3Stolen;
        public bool hasTier3CombatBuff;
        public int queueIndex;
        public int queueTotal;
    }

    [Serializable]
    public struct CombatStateSnapshot
    {
        public bool isActive;
        public string enemyName;
        public int playerHp;
        public int playerMaxHp;
        public int enemyHp;
        public int enemyMaxHp;
        public EnemyCombatState enemyState;
        public AttackSide currentAttackSide;
        public float enemyTelegraphProgress;
        public bool isHeavyEnemyAttack;
        public bool hasTier3CombatBuff;
        public bool firstHitBonusAvailable;
        public string weaknessLabel;
        public bool isPlayerBlocking;
        public bool isParryWindowActive;
    }

    [Serializable]
    public struct InteractionPromptSnapshot
    {
        public bool hasPrompt;
        public InteractableKind kind;
        public string targetId;
        public string targetLabel;
        public string primaryPrompt;
        public string secondaryPrompt;
        public bool canPluckHair;
        public bool canPickpocket;
        public bool isBehindTarget;
        public string blockedReason;
    }

    [Serializable]
    public struct DialogueOverlaySnapshot
    {
        public bool isOpen;
        public string npcId;
        public string npcName;
        public string coverStory;
        public string currentLine;
        public ShelfItemType heldItem;
        public bool showingLureBaits;
        public LureBaitOption[] lureBaits;
    }

    [Serializable]
    public struct TownNpcSummarySnapshot
    {
        public string npcId;
        public string displayName;
        public string townLocationLabel;
        public NpcRole role;
        public int suspicion;
        public int trust;
        public AttentionState attention;
        public NpcBehaviorState behaviorState;
        public float distractedTimeRemaining;
        public bool hairPlucked;
        public bool pocketEvidenceStolen;
        public bool weaponIntelStolen;
        public bool hasTier3CombatBuff;
        public bool isEliminated;
        public Vector3 worldPosition;
        public Vector3 forward;
    }

    [Serializable]
    public struct MissionStatusSnapshot
    {
        public string objectiveLine;
        public int spiesRemaining;
        public int totalSpies;
        public int discoveredClueCount;
        public bool spyIdentified;
        public string identifiedSpyName;
    }

    [Serializable]
    public struct WhisperMessage
    {
        public string speaker;
        public string text;
        public bool isMindRead;
        public bool isWarning;
        public float durationSeconds;
    }

    [Serializable]
    public sealed class CutsceneBeatData
    {
        public string locationStamp = string.Empty;
        [TextArea(2, 4)]
        public string narrationText = string.Empty;
        public float durationSeconds = 4.0f;
        public Vector3 cameraPosition;
        public Vector3 cameraLookAt;
        public float cameraFov = 50f;
        public string optionalArtResourcePath = string.Empty;

        public CutsceneBeatData Clone()
        {
            return new CutsceneBeatData
            {
                locationStamp = locationStamp,
                narrationText = narrationText,
                durationSeconds = durationSeconds,
                cameraPosition = cameraPosition,
                cameraLookAt = cameraLookAt,
                cameraFov = cameraFov,
                optionalArtResourcePath = optionalArtResourcePath
            };
        }
    }

    [Serializable]
    public sealed class ChapterDefinitionData
    {
        public string chapterId = string.Empty;
        public int chapterNumber = 1;
        public string title = string.Empty;
        public string subtitle = string.Empty;
        public string locationHeader = string.Empty;
        [TextArea(2, 4)]
        public string briefingSummary = string.Empty;
        public string difficultyLabel = string.Empty;
        public bool isLocked;
        public string lockedReason = string.Empty;
        public string bannerArtResourcePath = string.Empty;
        public string spyNpcIdOverride = string.Empty;
        public float visionRangeOverride;
        public float visionHalfAngleOverride;
        public CutsceneBeatData[] cutsceneBeats = Array.Empty<CutsceneBeatData>();

        public ChapterDefinitionData Clone()
        {
            CutsceneBeatData[] copiedBeats = new CutsceneBeatData[cutsceneBeats != null ? cutsceneBeats.Length : 0];
            for (int i = 0; i < copiedBeats.Length; i++)
            {
                copiedBeats[i] = cutsceneBeats[i] != null ? cutsceneBeats[i].Clone() : new CutsceneBeatData();
            }

            return new ChapterDefinitionData
            {
                chapterId = chapterId,
                chapterNumber = chapterNumber,
                title = title,
                subtitle = subtitle,
                locationHeader = locationHeader,
                briefingSummary = briefingSummary,
                difficultyLabel = difficultyLabel,
                isLocked = isLocked,
                lockedReason = lockedReason,
                bannerArtResourcePath = bannerArtResourcePath,
                spyNpcIdOverride = spyNpcIdOverride,
                visionRangeOverride = visionRangeOverride,
                visionHalfAngleOverride = visionHalfAngleOverride,
                cutsceneBeats = copiedBeats
            };
        }
    }

    [Serializable]
    public struct CutsceneOverlaySnapshot
    {
        public bool isPlaying;
        public string chapterTitle;
        public string locationStamp;
        public string narrationText;
        public int beatIndex;
        public int totalBeats;
        public float beatProgress01;
        public string artResourcePath;
        /// <summary>Relative path under StreamingAssets of a full-screen video that replaces the beat cards; empty when none.</summary>
        public string videoStreamingPath;
    }

    [Serializable]
    public struct ChapterSelectSnapshot
    {
        public bool isOpen;
        public int selectedChapterIndex;
        public ChapterDefinitionData[] chapters;
    }

    [Serializable]
    public struct EscortStatusSnapshot
    {
        public bool isActive;
        public string npcId;
        public string npcName;
        public int suspicion;
        public float elapsedSeconds;
        public float currentRatePerSec;
        public bool isTooFar;
        public bool isPlayerActingShady;
        public float distanceToGate;
    }

    [Serializable]
    public struct PostPluckScrutinySnapshot
    {
        public bool isActive;
        public string npcId;
        public string npcName;
        public float timeRemaining;
        public float totalDuration;
        public float graceRemaining;
        public bool isPlayerActingCasual;
        public bool isBreached;
        public int suspicion;
    }

    [Serializable]
    public struct FakeIntelStageSnapshot
    {
        public bool isActive;
        public string eliminatedSpyName;
        public string packetTitle;
        public string packetDescription;
        public bool isNearDeadDrop;
    }

    [Serializable]
    public struct TheftQteSnapshot
    {
        public bool isActive;
        public string targetNpcId;
        public string targetName;
        public int beatIndex;
        public int beatCount;
        public string expectedDirection;
        public string bindingLabel;
        public float timeRemaining;
        public bool succeeded;
    }

    [Serializable]
    public struct PolicePursuitSnapshot
    {
        public bool isActive;
        public string sourceNpcId;
        public string sourceName;
        public int successfulEscapes;
        public int escapeLimit;
        public float escapeProgress;
        public float escapeDuration;
        public float nearestOfficerDistance;
        public bool underOfficerSight;
    }
}
