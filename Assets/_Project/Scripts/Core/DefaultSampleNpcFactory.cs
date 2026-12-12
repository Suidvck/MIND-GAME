using System;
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
                primaryAttackSide = AttackSide.Left,
                townLocationLabel = "West Kafe Zarya Patio",
                spawnPosition = new Vector3(-7.2f, 0.0f, 1.2f),
                spawnYaw = 90.0f,
                patrolWaypoints = new[]
                {
                    new Vector3(-7.2f, 0.0f, 1.2f),
                    new Vector3(-6.5f, 0.0f, -2.2f),
                    new Vector3(-7.8f, 0.0f, 3.2f)
                },
                scanYawOffsets = new[] { -45f, 45f },
                observationDialogueLines = new[]
                {
                    "Papers are in order, Comrade Inspector. Cold wind tonight...",
                    "My shift at Sector 4 ended an hour ago. Just waiting for the tram with a hot drink.",
                    "Strange evening... that tall envoy near the fountain keeps staring at the eastern foundry gate."
                },
                hairSampleName = "Frostbitten Hair Strand",
                hairMindReadText = "Freezing out here... my hands are shaking, I desperately need hot coffee.",
                portraitResourcePath = "Art/Portraits/Portrait_Ivan"
            };
        }

        public static NpcProfileData CreateCivilianNadia()
        {
            return new NpcProfileData
            {
                npcId = "npc_civilian_nadia",
                displayName = "Nadia Morozova",
                role = NpcRole.Civilian,
                coverStory = "City Archivist — North District",
                placeholderCoatColor = new Color(0.243f, 0.384f, 0.329f, 1f),
                initialSuspicion = 10,
                initialTrust = 15,
                cravingItem = ShelfItemType.Newspaper,
                greetingLine = "Good evening. I catalog municipal rail timetables — nothing glamorous.",
                approveLine = "Thank you. Those archive ledgers cannot wait until morning.",
                tier1Item = new StealableItemData
                {
                    tier = MindReadTier.Tier1Surface,
                    itemName = "Ink-Scented Hair Strand",
                    mindReadText = "Long shift in the basement stacks... I badly want today's newspaper to check the municipal notices.",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "Municipal Archive Badge",
                    mindReadText = "CONFIRMED CIVILIAN — Genuine City Hall archivist. Only carrying library ledger slips and house keys.",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "Brass Security Whistle",
                    mindReadText = "Keeps a heavy brass whistle on a left lanyard; swings wildly from the left if cornered.",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Left,
                    combatWeaknessLabel = "Wild Left Whistle Swing"
                },
                lureBaits = new[]
                {
                    new LureBaitOption
                    {
                        optionText = "Your Sector 4 boiler inspection log is forged — step into the alley.",
                        isCorrectMatch = false,
                        reactionDialogue = "Boiler inspection? I work in City Archives, not Sector 4!"
                    },
                    new LureBaitOption
                    {
                        optionText = "We found encrypted timber permits in the kiosk — follow me.",
                        isCorrectMatch = false,
                        reactionDialogue = "Timber permits have nothing to do with municipal archives!"
                    },
                    new LureBaitOption
                    {
                        optionText = "There is an uncataloged archive crate behind the Old Foundry alley — verify your ledger.",
                        isCorrectMatch = true,
                        reactionDialogue = "An uncataloged archive crate? Lead the way, I had better inspect the serial stamp."
                    }
                },
                maxHp = 70,
                lightDamage = 9,
                heavyDamage = 16,
                primaryAttackSide = AttackSide.Left,
                townLocationLabel = "North Newsstand & Park Bench",
                spawnPosition = new Vector3(1.8f, 0.0f, 8.2f),
                spawnYaw = 180.0f,
                patrolWaypoints = new[]
                {
                    new Vector3(1.8f, 0.0f, 8.2f),
                    new Vector3(-3.6f, 0.0f, 8.6f),
                    new Vector3(4.5f, 0.0f, 8.4f)
                },
                scanYawOffsets = new[] { -40f, 40f },
                observationDialogueLines = new[]
                {
                    "Good evening. I catalog municipal rail timetables — nothing glamorous.",
                    "If you ask me, watch the tall man by the fountain. He claims Timber Ministry, yet he keeps glancing toward the Old Foundry gate.",
                    "Evenings in this square used to be quiet until the midnight freight started passing."
                },
                hairSampleName = "Ink-Scented Hair Strand",
                hairMindReadText = "Long shift in the basement stacks... I badly want today's newspaper to check the municipal notices.",
                portraitResourcePath = "Art/Portraits/Portrait_Nadia"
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
                primaryAttackSide = AttackSide.Right,
                townLocationLabel = "East Fountain & Alley Archway",
                spawnPosition = new Vector3(5.8f, 0.0f, 0.5f),
                spawnYaw = -135.0f,
                patrolWaypoints = new[]
                {
                    new Vector3(5.8f, 0.0f, 0.5f),
                    new Vector3(3.8f, 0.0f, -4.0f),
                    new Vector3(8.2f, 0.0f, 2.8f)
                },
                scanYawOffsets = new[] { -55f, 55f },
                observationDialogueLines = new[]
                {
                    "Evening, Inspector. Ministry of Timber priority clearance.",
                    "Timber shipments are strictly confidential. Keep your eyes on your own district.",
                    "Why are you loitering near the eastern archway? Nothing behind there concerns you."
                },
                hairSampleName = "Smoke-Tainted Hair Strand",
                hairMindReadText = "Nerves are frayed... I'm shaking, I desperately need a cigarette to steady my hands.",
                portraitResourcePath = "Art/Portraits/Portrait_Viktor"
            };
        }

        public static NpcProfileData CreateCivilianViktorChapter2()
        {
            NpcProfileData viktor = CreateSpyViktor();
            viktor.role = NpcRole.Civilian;
            viktor.initialSuspicion = 15;
            viktor.initialTrust = 20;
            viktor.tier2Item.itemName = "Timber Clearance Audit Slip";
            viktor.tier2Item.mindReadText = "CONFIRMED CIVILIAN — Ministry trade delegate cleared by Sector 9 counter-intelligence earlier tonight.";
            viktor.observationDialogueLines = new[]
            {
                "Cold night, Inspector. My trade manifests passed inspection hours ago.",
                "Watch the Diplomatic Courier near the North-East plaza — her press credentials look newly forged.",
                "Stay out of the foundry alley unless you want frostbite."
            };
            return viktor;
        }

        public static NpcProfileData CreateCivilianBoris()
        {
            return new NpcProfileData
            {
                npcId = "npc_civilian_boris",
                displayName = "Boris Kalinin",
                role = NpcRole.Civilian,
                coverStory = "Night Watchman — District Grid",
                placeholderCoatColor = new Color(0.369f, 0.294f, 0.235f, 1f),
                initialSuspicion = 10,
                initialTrust = 15,
                cravingItem = ShelfItemType.Coffee,
                greetingLine = "Evening, Inspector. Checking lamp relays along the south promenade.",
                approveLine = "Stay sharp out there. Half the lamps flicker after midnight.",
                tier1Item = new StealableItemData
                {
                    tier = MindReadTier.Tier1Surface,
                    itemName = "Soot-Dusted Hair Strand",
                    mindReadText = "Long patrol in the freezing wind... another hot coffee would keep me awake on night watch.",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "Municipal Watch Punchcard",
                    mindReadText = "CONFIRMED CIVILIAN — Genuine Sector 9 night watchman logging streetlamp checks and gate seals.",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "Iron Lantern Baton",
                    mindReadText = "Swings a heavy lantern baton in wide arcs from the LEFT hand.",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Left,
                    combatWeaknessLabel = "Wide Left Lantern Swing"
                },
                lureBaits = new[]
                {
                    new LureBaitOption
                    {
                        optionText = "The power relay box behind the Old Foundry alley tripped — come check the seal.",
                        isCorrectMatch = true,
                        reactionDialogue = "Again? That old junction box always shorts in winter fog. Lead the way."
                    },
                    new LureBaitOption
                    {
                        optionText = "Your diplomatic visa expired at midnight — step inside.",
                        isCorrectMatch = false,
                        reactionDialogue = "Diplomatic visa? I guard streetlamps, Inspector!"
                    },
                    new LureBaitOption
                    {
                        optionText = "Tram Line 7 reported an unpunched manifest — follow me.",
                        isCorrectMatch = false,
                        reactionDialogue = "Take tram complaints to Dmitri on the west side, not me."
                    }
                },
                maxHp = 85,
                lightDamage = 11,
                heavyDamage = 19,
                primaryAttackSide = AttackSide.Left,
                townLocationLabel = "South-East Promenade",
                spawnPosition = new Vector3(4.5f, 0.0f, -8.5f),
                spawnYaw = -45.0f,
                patrolWaypoints = new[]
                {
                    new Vector3(4.5f, 0.0f, -8.5f),
                    new Vector3(9.2f, 0.0f, -6.5f),
                    new Vector3(2.2f, 0.0f, -6.0f)
                },
                scanYawOffsets = new[] { -45f, 45f },
                observationDialogueLines = new[]
                {
                    "Evening, Inspector. Checking lamp relays along the south promenade.",
                    "Someone tested the iron alley gate latch twice tonight — watch the eastern side.",
                    "Wind off the river cuts straight through wool by midnight."
                },
                hairSampleName = "Soot-Dusted Hair Strand",
                hairMindReadText = "Long patrol in the freezing wind... another hot coffee would keep me awake on night watch.",
                portraitResourcePath = "Art/Portraits/Portrait_Boris"
            };
        }

        public static NpcProfileData CreateCivilianElena()
        {
            return new NpcProfileData
            {
                npcId = "npc_civilian_elena",
                displayName = "Elena Krylova",
                role = NpcRole.Civilian,
                coverStory = "Diplomatic Courier — Press Attaché",
                placeholderCoatColor = new Color(0.310f, 0.192f, 0.282f, 1f),
                initialSuspicion = 15,
                initialTrust = 15,
                cravingItem = ShelfItemType.Newspaper,
                greetingLine = "Good evening, Inspector. Press courier business is strictly punctual.",
                approveLine = "Thank you. My diplomatic pouch leaves on the morning train.",
                tier1Item = new StealableItemData
                {
                    tier = MindReadTier.Tier1Surface,
                    itemName = "Perfumed Hair Strand",
                    mindReadText = "Waiting on diplomatic dispatch clearances... I need today's newspaper to check the border bulletin.",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "Press Accreditation Folio",
                    mindReadText = "CONFIRMED CIVILIAN — Registered foreign press courier carrying approved theater schedules and travel stamps.",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "Concealed Stiletto Pin",
                    mindReadText = "Trained in rapid RIGHT-hand lunges using a concealed stiletto hairpin.",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Right,
                    combatWeaknessLabel = "Fast Right Stiletto Lunge"
                },
                lureBaits = new[]
                {
                    new LureBaitOption
                    {
                        optionText = "Your Sector 4 boiler inspection log is missing — step inside.",
                        isCorrectMatch = false,
                        reactionDialogue = "I am a diplomatic press courier, not a boiler technician."
                    },
                    new LureBaitOption
                    {
                        optionText = "We caught you stealing tram tickets — into the alley.",
                        isCorrectMatch = false,
                        reactionDialogue = "Absurd accusation. Check my diplomatic seal before wasting my time."
                    },
                    new LureBaitOption
                    {
                        optionText = "Your diplomatic courier pouch needs customs verification inside the Old Foundry alley.",
                        isCorrectMatch = true,
                        reactionDialogue = "...Customs inspection inside an alley? Very well, verify the wax seal quickly."
                    }
                },
                maxHp = 95,
                lightDamage = 13,
                heavyDamage = 24,
                primaryAttackSide = AttackSide.Right,
                townLocationLabel = "North-East Plaza",
                spawnPosition = new Vector3(8.6f, 0.0f, 7.4f),
                spawnYaw = -145.0f,
                patrolWaypoints = new[]
                {
                    new Vector3(8.6f, 0.0f, 7.4f),
                    new Vector3(5.2f, 0.0f, 5.2f),
                    new Vector3(10.2f, 0.0f, 4.2f)
                },
                scanYawOffsets = new[] { -50f, 50f },
                observationDialogueLines = new[]
                {
                    "Good evening, Inspector. Press courier business is strictly punctual.",
                    "Everyone in this square stares too much when fog rolls in.",
                    "I avoid the eastern foundry gate — too many shadows behind it."
                },
                hairSampleName = "Perfumed Hair Strand",
                hairMindReadText = "Waiting on diplomatic dispatch clearances... I need today's newspaper to check the border bulletin.",
                portraitResourcePath = "Art/Portraits/Portrait_Elena"
            };
        }

        public static NpcProfileData CreateSpyElenaChapter2()
        {
            NpcProfileData elena = CreateCivilianElena();
            elena.role = NpcRole.Spy;
            elena.initialSuspicion = 22;
            elena.initialTrust = 10;
            elena.tier2Item.itemName = "Encrypted Cipher Ribbon";
            elena.tier2Item.mindReadText = "CONFIRMED SPY — Covert operative using Diplomatic Press credentials to smuggle winter rail codes into the Old Foundry!";
            elena.observationDialogueLines = new[]
            {
                "Careful, Inspector. Diplomatic couriers do not appreciate idle questioning past 1 AM.",
                "The winter train leaves in an hour — I suggest you inspect someone else.",
                "Why keep glancing at the eastern alley gate? Nothing inside concerns border security."
            };
            elena.maxHp = 105;
            elena.lightDamage = 15;
            elena.heavyDamage = 27;
            return elena;
        }

        public static NpcProfileData CreateCivilianDmitri()
        {
            return new NpcProfileData
            {
                npcId = "npc_civilian_dmitri",
                displayName = "Dmitri Sokolov",
                role = NpcRole.Civilian,
                coverStory = "Night Tram Conductor — Line 7",
                placeholderCoatColor = new Color(0.184f, 0.243f, 0.306f, 1f),
                initialSuspicion = 10,
                initialTrust = 15,
                cravingItem = ShelfItemType.Cigarette,
                greetingLine = "Line 7 stops for nobody, Inspector — just catching my breath before the last run.",
                approveLine = "Thank you. Last bell rings at quarter past.",
                tier1Item = new StealableItemData
                {
                    tier = MindReadTier.Tier1Surface,
                    itemName = "Grease-Tinted Hair Strand",
                    mindReadText = "Final tram departs in twenty minutes... could really use a cigarette before the freezing run.",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "Tram Line 7 Ticket Roll",
                    mindReadText = "CONFIRMED CIVILIAN — Authentic Night Line 7 tram conductor carrying punched fare stubs and shift schedules.",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "Brass Ticket Punch",
                    mindReadText = "Holds a heavy brass ticket punch in his LEFT pocket for quick close hooks.",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Left,
                    combatWeaknessLabel = "Short Left Punch Hook"
                },
                lureBaits = new[]
                {
                    new LureBaitOption
                    {
                        optionText = "Your diplomatic satchel lacks customs ink — come inside.",
                        isCorrectMatch = false,
                        reactionDialogue = "Diplomatic satchel? I punch tram fares in the dark!"
                    },
                    new LureBaitOption
                    {
                        optionText = "Line 7 night-depot manifest is missing — verify your logbook behind the Old Foundry gate.",
                        isCorrectMatch = true,
                        reactionDialogue = "Missing manifest? Better check that depot sheet before dispatch hears."
                    },
                    new LureBaitOption
                    {
                        optionText = "Your Sector 4 turbine wrench failed inspection — follow me.",
                        isCorrectMatch = false,
                        reactionDialogue = "I drive Line 7 trams, ask Ivan about Sector 4 turbines!"
                    }
                },
                maxHp = 75,
                lightDamage = 10,
                heavyDamage = 17,
                primaryAttackSide = AttackSide.Left,
                townLocationLabel = "South-West Plaza",
                spawnPosition = new Vector3(-4.8f, 0.0f, -7.8f),
                spawnYaw = 35.0f,
                patrolWaypoints = new[]
                {
                    new Vector3(-4.8f, 0.0f, -7.8f),
                    new Vector3(-7.0f, 0.0f, -5.5f),
                    new Vector3(-2.4f, 0.0f, -9.2f)
                },
                scanYawOffsets = new[] { -45f, 45f },
                observationDialogueLines = new[]
                {
                    "Line 7 stops for nobody, Inspector — just catching my breath before the last run.",
                    "A figure in a dark coat slipped past the fountain right before you walked in.",
                    "Tobacco kiosk on the corner still has smokes left if you need a bribe."
                },
                hairSampleName = "Grease-Tinted Hair Strand",
                hairMindReadText = "Final tram departs in twenty minutes... could really use a cigarette before the freezing run.",
                portraitResourcePath = "Art/Portraits/Portrait_Dmitri"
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

        public static List<NpcProfileData> CreateDefaultTownNpcList()
        {
            return new List<NpcProfileData>(6)
            {
                CreateCivilianIvan(),
                CreateCivilianNadia(),
                CreateSpyViktor(),
                CreateCivilianBoris(),
                CreateCivilianElena(),
                CreateCivilianDmitri()
            };
        }

        public static List<ChapterDefinitionData> CreateDefaultChapterCatalog()
        {
            return new List<ChapterDefinitionData>(3)
            {
                new ChapterDefinitionData
                {
                    chapterId = "ch1_foundry_whisper",
                    chapterNumber = 1,
                    title = "THE FOUNDRY WHISPER",
                    subtitle = "CH. 01 · AUTUMN SURVEILLANCE",
                    locationHeader = "SECTOR 9 · EAST DISTRICT SQUARE · 21:40",
                    briefingSummary = "An enemy operative has infiltrated Sector 9 Square carrying encrypted rail blueprints bound for the Old Foundry. Observe the crowd, slip behind suspects to pluck hair and pickpocket proof, and lure the spy into the alley.",
                    difficultyLabel = "STANDARD",
                    isLocked = false,
                    lockedReason = string.Empty,
                    bannerArtResourcePath = "Art/Chapters/Ch1_FoundryWhisper",
                    spyNpcIdOverride = "npc_spy_viktor",
                    visionRangeOverride = 10.5f,
                    visionHalfAngleOverride = 68f,
                    cutsceneBeats = new[]
                    {
                        new CutsceneBeatData
                        {
                            locationStamp = "SECTOR 9 · EAST DISTRICT SQUARE · 21:40",
                            narrationText = "High command traced a cipher leak to Sector 9 Square. One resident among tonight's crowd carries stolen rail blueprints.",
                            durationSeconds = 4.0f,
                            cameraPosition = new Vector3(-9.5f, 8.2f, -12.0f),
                            cameraLookAt = new Vector3(0.0f, 1.0f, 0.5f),
                            cameraFov = 50f,
                            optionalArtResourcePath = "Art/Cutscene/Cutscene_01_Square"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "PUBLIC PLAZA · STRICT NO-FIREARM ZONE",
                            narrationText = "Six citizens walk the square under watchful eyes. Do not stare or tail inside sightlines for too long — and after plucking hair [F], press [Space] to act casual before they turn.",
                            durationSeconds = 4.0f,
                            cameraPosition = new Vector3(7.5f, 4.2f, -9.5f),
                            cameraLookAt = new Vector3(-2.0f, 1.2f, 2.5f),
                            cameraFov = 48f,
                            optionalArtResourcePath = "Art/Cutscene/Cutscene_02_Crowd"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "OLD FOUNDRY · EASTERN IRON GATE",
                            narrationText = "Analyze clues in [Tab] (REAL/FAKE), lure the spy, and walk together into the Back Alley before suspicion peaks — defeat them and plant FAKE intel at the dead-drop.",
                            durationSeconds = 4.0f,
                            cameraPosition = new Vector3(8.5f, 3.0f, 3.8f),
                            cameraLookAt = new Vector3(13.5f, 1.4f, 0.0f),
                            cameraFov = 46f,
                            optionalArtResourcePath = "Art/Cutscene/Cutscene_03_AlleyGate"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "SOUTH GATE · INFILTRATION START",
                            narrationText = "Blend into the crowd. Keep your cover intact. Find the mole before midnight.",
                            durationSeconds = 3.0f,
                            cameraPosition = new Vector3(0.0f, 3.4f, -15.5f),
                            cameraLookAt = new Vector3(0.0f, 1.4f, -8.5f),
                            cameraFov = 52f,
                            optionalArtResourcePath = string.Empty
                        }
                    }
                },
                new ChapterDefinitionData
                {
                    chapterId = "ch2_winter_courier",
                    chapterNumber = 2,
                    title = "WINTER COURIER",
                    subtitle = "CH. 02 · HEIGHTENED ALERT",
                    locationHeader = "SECTOR 9 · EAST DISTRICT SQUARE · 01:15",
                    briefingSummary = "Following the autumn sweep, a second sleeper courier arrived past midnight. Residents are on edge with wider sightlines — identify who wears a false diplomatic cover before the night train departs.",
                    difficultyLabel = "VETERAN",
                    isLocked = false,
                    lockedReason = string.Empty,
                    bannerArtResourcePath = "Art/Chapters/Ch2_WinterCourier",
                    spyNpcIdOverride = "npc_civilian_elena",
                    visionRangeOverride = 11.5f,
                    visionHalfAngleOverride = 72f,
                    cutsceneBeats = new[]
                    {
                        new CutsceneBeatData
                        {
                            locationStamp = "SECTOR 9 · WINTER CURFEW · 01:15",
                            narrationText = "Three hours after lockdown, border radio intercepted a fresh courier cipher inside Sector 9. Viktor Volkov has been cleared — the mole has changed faces.",
                            durationSeconds = 4.0f,
                            cameraPosition = new Vector3(9.5f, 7.6f, 11.0f),
                            cameraLookAt = new Vector3(2.0f, 1.0f, 1.0f),
                            cameraFov = 50f,
                            optionalArtResourcePath = "Art/Chapters/Ch2_WinterCourier"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "NORTH-EAST PLAZA · HEIGHTENED VIGILANCE",
                            narrationText = "Patrols scan wider and notice prolonged staring or tailing. Pluck hair [F], immediately press [Space] to act casual on turnaround, and cool suspicion out of sight.",
                            durationSeconds = 4.0f,
                            cameraPosition = new Vector3(3.0f, 3.6f, 11.5f),
                            cameraLookAt = new Vector3(8.5f, 1.3f, 6.5f),
                            cameraFov = 48f,
                            optionalArtResourcePath = "Art/Cutscene/Cutscene_02_Crowd"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "OLD FOUNDRY · DEAD-DROP RENDEZVOUS",
                            narrationText = "Stamp REAL/FAKE intel in [Tab], walk the courier through the eastern gate without stalling, neutralize the threat, and transmit FAKE disinformation.",
                            durationSeconds = 3.5f,
                            cameraPosition = new Vector3(7.0f, 3.2f, -4.5f),
                            cameraLookAt = new Vector3(13.0f, 1.4f, 0.0f),
                            cameraFov = 46f,
                            optionalArtResourcePath = "Art/Cutscene/Cutscene_03_AlleyGate"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "SOUTH GATE · OPERATION WINTER COURIER",
                            narrationText = "Watch the diplomatic quarter carefully. The night train leaves in minutes.",
                            durationSeconds = 3.0f,
                            cameraPosition = new Vector3(0.0f, 3.4f, -15.5f),
                            cameraLookAt = new Vector3(0.0f, 1.4f, -8.5f),
                            cameraFov = 52f,
                            optionalArtResourcePath = string.Empty
                        }
                    }
                },
                new ChapterDefinitionData
                {
                    chapterId = "ch3_berlin_wire",
                    chapterNumber = 3,
                    title = "THE BERLIN WIRE",
                    subtitle = "CH. 03 · CLASSIFIED OPERATION",
                    locationHeader = "CHECKPOINT CHARLIE · SECTOR 1 · CLASSIFIED",
                    briefingSummary = "Intercept a double-agent ring beneath the divided border wire before counter-intelligence command pulls the plug.",
                    difficultyLabel = "CLASSIFIED",
                    isLocked = true,
                    lockedReason = "CLASSIFIED — COMING SOON",
                    bannerArtResourcePath = "Art/Chapters/Ch3_BerlinWire",
                    spyNpcIdOverride = string.Empty,
                    visionRangeOverride = 12.0f,
                    visionHalfAngleOverride = 75f,
                    cutsceneBeats = Array.Empty<CutsceneBeatData>()
                }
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
            config.suspicionDecayRatePerSecond = 0f;
            config.stareSuspicionRatePerSec = 0f;
        }

        public static void ApplyDefaultTownDistrictTuning(NpcQueueConfigSO config)
        {
            if (config == null)
            {
                return;
            }

            ApplyDefaultQueueTuning(config);
            config.cravingDistractDuration = 10.0f;
            config.interactRange = 2.6f;
            config.stealthReachRange = 2.25f;
            config.behindArcMaxDot = -0.25f;
            config.npcVisionRange = 10.5f;
            config.npcVisionHalfAngleDeg = 68f;
            config.distractedVisionRange = 2.8f;
            config.distractedVisionHalfAngleDeg = 38f;
            config.crouchVisionRangeMultiplier = 0.68f;
            config.npcPatrolSpeed = 1.65f;
            config.npcWalkToAlleySpeed = 3.8f;
            config.caughtPluckHairSuspicion = 25;
            config.caughtPickpocketSuspicion = 35;
            config.playerWalkSpeed = 4.6f;
            config.playerCrouchSpeed = 2.4f;
            config.playerSprintSpeed = 6.4f;
            config.suspicionDecayDelaySeconds = 4.0f;
            config.suspicionDecayRatePerSecond = 2.5f;
            config.suspicionMinFloor = 0;

            config.escortFollowStopDistance = 1.75f;
            config.escortMaxSeparationDistance = 5.5f;
            config.escortBaseSuspicionRatePerSec = 2.8f;
            config.escortSuspicionAccelPerSec = 0.45f;
            config.escortSeparatedSuspicionMultiplier = 1.85f;
            config.alleyEntryPlayerX = 13.8f;
            config.alleyEntryNpcX = 13.6f;

            config.stareDetectionRange = 7.5f;
            config.stareGraceSeconds = 2.2f;
            config.stareSuspicionRatePerSec = 5.0f;
            config.stareCrouchMultiplier = 1.6f;

            config.postPluckScrutinyDuration = 3.2f;
            config.actCasualReactionGraceSeconds = 1.1f;
            config.postPluckFailSuspicionRatePerSec = 22.0f;
            config.playerCasualWalkSpeed = 2.0f;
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
            config.alleyArenaMinX = 14.0f;
            config.alleyArenaMaxX = 24.0f;
            config.alleyArenaMinZ = -4.2f;
            config.alleyArenaMaxZ = 4.2f;
            config.alleyPlayerSpawn = new Vector3(16.2f, 0.0f, 0.0f);
            config.alleyEnemySpawn = new Vector3(21.2f, 0.0f, 0.0f);
        }
    }
}
