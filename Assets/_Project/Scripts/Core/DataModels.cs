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
                primaryAttackSide = primaryAttackSide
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
}
