using System.Collections.Generic;
using UnityEngine;

namespace MindGame.Core
{
    public static class DefaultSampleNpcFactory
    {
        public static NpcProfileData CreateCivilianIvan()
        {
            return new NpcProfileData
            {
                npcId = "npc_civilian_ivan",
                displayName = "Ivan Petrov",
                role = NpcRole.Civilian,
                coverStory = "Turbine Mechanic — Sector 4",
                placeholderCoatColor = new Color(0.290f, 0.420f, 0.541f, 1f),
                initialSuspicion = 10,
                initialTrust = 15,
                cravingItem = ShelfItemType.Coffee,
                greetingLine = "Papers are in order, Comrade Inspector. Cold wind tonight...",
                approveLine = "Thank you. My daughter needs that medicine before dawn.",
                tier1Item = new StealableItemData
                {
                    tier = MindReadTier.Tier1Surface,
                    itemName = "Frostbitten Thermos Lid",
                    mindReadText = "Freezing out here... my hands are shaking, I desperately need hot coffee.",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "Folded Family Photo",
                    mindReadText = "Just a tired turbine mechanic from Sector 4. My daughter's medicine is waiting on the east side — no politics, no secrets.",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "Heavy Steel Wrench",
                    mindReadText = "Carries an old wrench in left coat pocket for self-defense; swings clumsily from the left.",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Left,
                    combatWeaknessLabel = "Clumsy Left Wrench Swing"
                },
                lureBaits = new[]
                {
                    new LureBaitOption
                    {
                        optionText = "Your Sector 4 factory pass has a discrepancy — step into the backroom.",
                        isCorrectMatch = true,
                        reactionDialogue = "Wait—my Sector 4 pass was stamped this morning! Fine, check it inside."
                    },
                    new LureBaitOption
                    {
                        optionText = "Border command flagged your diplomatic pouch — come with me.",
                        isCorrectMatch = false,
                        reactionDialogue = "Diplomatic pouch?! I am a mechanic, why are you inventing charges?!"
                    },
                    new LureBaitOption
                    {
                        optionText = "You match an informant from the radio tower — backroom, now.",
                        isCorrectMatch = false,
                        reactionDialogue = "Radio tower? You have the wrong man! Watch yourself!"
                    }
                },
                maxHp = 75,
                lightDamage = 10,
                heavyDamage = 18,
                primaryAttackSide = AttackSide.Left
            };
        }

        public static NpcProfileData CreateSpyViktor()
        {
            return new NpcProfileData
            {
                npcId = "npc_spy_viktor",
                displayName = "Viktor Volkov",
                role = NpcRole.Spy,
                coverStory = "Envoy — Ministry of Timber",
                placeholderCoatColor = new Color(0.353f, 0.176f, 0.196f, 1f),
                initialSuspicion = 20,
                initialTrust = 10,
                cravingItem = ShelfItemType.Cigarette,
                greetingLine = "Evening, Inspector. Ministry of Timber priority clearance.",
                approveLine = "Wise decision. You never saw me cross.",
                tier1Item = new StealableItemData
                {
                    tier = MindReadTier.Tier1Surface,
                    itemName = "Empty Matchbook",
                    mindReadText = "Nerves are frayed... I'm shaking, I desperately need a cigarette to steady my hands.",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "Ciphered Microfilm Tin",
                    mindReadText = "CONFIRMED SPY — Fake 'Ministry of Timber' envoy! Real mission: smuggle encrypted rail blueprints to the safehouse behind the Old Foundry.",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "Hidden Boot Sheath",
                    mindReadText = "Knife hidden in right boot — always lunges and strikes from the RIGHT side after a brief shoulder drop.",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Right,
                    combatWeaknessLabel = "Right-Side Boot Knife"
                },
                lureBaits = new[]
                {
                    new LureBaitOption
                    {
                        optionText = "Your Sector 4 factory quota is overdue — step inside.",
                        isCorrectMatch = false,
                        reactionDialogue = "I work for the Ministry of Timber, not a factory. Watch your tone."
                    },
                    new LureBaitOption
                    {
                        optionText = "Ministry of Timber? Your Old Foundry transit seal needs private inspection in the backroom.",
                        isCorrectMatch = true,
                        reactionDialogue = "...How do you know about the Old Foundry seal? Keep your voice down. Lead the way."
                    },
                    new LureBaitOption
                    {
                        optionText = "We found unpaid train tickets under your name — follow me.",
                        isCorrectMatch = false,
                        reactionDialogue = "Cheap fabrication. Do you think you can trap a state envoy with petty tickets?"
                    }
                },
                maxHp = 100,
                lightDamage = 14,
                heavyDamage = 26,
                primaryAttackSide = AttackSide.Right
            };
        }

        public static List<NpcProfileData> CreateDefaultNpcList()
        {
            return new List<NpcProfileData>(2)
            {
                CreateCivilianIvan(),
                CreateSpyViktor()
            };
        }

        public static void ApplyDefaultQueueTuning(NpcQueueConfigSO config)
        {
            if (config == null)
            {
                return;
            }

            config.cravingTrustGain = 35;
            config.cravingSuspicionDrop = 20;
            config.cravingDistractDuration = 7.0f;
            config.wrongItemSuspicionGain = 10;
            config.caughtStealSuspicionT1 = 25;
            config.caughtStealSuspicionT2 = 30;
            config.caughtStealSuspicionT3 = 35;
            config.tier2TrustThreshold = 30;
            config.tier3TrustThreshold = 60;
            config.tier3DistractedTrustThreshold = 40;
            config.wrongBaitSuspicionGain = 30;
            config.lookAtDurationMin = 3.5f;
            config.lookAtDurationMax = 5.0f;
            config.lookAwayDurationMin = 2.5f;
            config.lookAwayDurationMax = 3.5f;
        }

        public static void ApplyDefaultCombatTuning(CombatConfigSO config)
        {
            if (config == null)
            {
                return;
            }

            config.arenaMinX = 8.0f;
            config.arenaMaxX = 18.0f;
            config.arenaMinZ = -4.0f;
            config.arenaMaxZ = 4.0f;
            config.playerMaxHp = 100;
            config.playerMoveSpeed = 5.5f;
            config.playerAttackRange = 2.35f;
            config.lightDamage = 16;
            config.lightStartup = 0.12f;
            config.lightActive = 0.15f;
            config.lightRecovery = 0.22f;
            config.heavyDamage = 32;
            config.heavyStartup = 0.34f;
            config.heavyActive = 0.20f;
            config.heavyRecovery = 0.42f;
            config.parryWindow = 0.28f;
            config.blockDamageMultiplier = 0.25f;
            config.staggerDuration = 1.60f;
            config.staggerDamageMultiplier = 1.50f;
            config.enemyMoveSpeed = 3.2f;
            config.enemyAttackRange = 2.20f;
            config.enemyBaseTelegraphDuration = 0.55f;
            config.enemyActiveDuration = 0.18f;
            config.enemyRecoveryDuration = 0.70f;
            config.enemyHeavyChance = 0.35f;
            config.tier3BonusTelegraphDuration = 0.45f;
            config.tier3FirstHitDamageMultiplier = 2.0f;
        }
    }
}
