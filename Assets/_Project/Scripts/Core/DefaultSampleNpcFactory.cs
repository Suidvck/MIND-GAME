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
                    itemName = "ฝาเทอร์โมสเย็นจัด",
                    mindReadText = "ข้างนอกหนาวจนมือสั่นไปหมด... อยากได้กาแฟร้อนๆ สักแก้วจริงๆ",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "รูปถ่ายครอบครัวพับไว้",
                    mindReadText = "ยืนยันว่าเป็นพลเมือง — ช่างซ่อมกังหันจากเขต 4 ที่เหนื่อยล้า รอรับยาให้ลูกสาวที่ฝั่งตะวันออก ไม่มีความลับทางการเมือง",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "ประแจเหล็กหนัก",
                    mindReadText = "พกประแจเก่าไว้ในกระเป๋าเสื้อโค้ทข้างซ้ายเพื่อป้องกันตัว มักเหวี่ยงจากฝั่งซ้ายแบบเก้งก้าง",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Left,
                    combatWeaknessLabel = "เหวี่ยงประแจจากซ้าย"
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
                hairSampleName = "เส้นผมเย็นเฉียบมีน้ำค้างแข็ง",
                hairMindReadText = "ข้างนอกหนาวจนมือสั่นไปหมด... อยากได้กาแฟร้อนๆ สักแก้วจริงๆ",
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
                    itemName = "เส้นผมกลิ่นหมึกพิมพ์",
                    mindReadText = "อยู่เวรห้องเอกสารใต้ดินมานาน... อยากได้หนังสือพิมพ์วันนี้มาดูประกาศเทศบาลจัง",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "บัตรเจ้าหน้าที่หอจดหมายเหตุ",
                    mindReadText = "ยืนยันว่าเป็นพลเมือง — นักจดหมายเหตุตัวจริงของศาลากลาง พกแค่ใบเบิกบัญชีห้องสมุดกับกุญแจบ้าน",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "นกหวีดทองเหลืองสายคล้องซ้าย",
                    mindReadText = "คล้องนกหวีดทองเหลืองหนักไว้ข้างซ้าย ถ้าจนมุมจะเหวี่ยงฟาดจากฝั่งซ้ายแบบไร้ทิศทาง",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Left,
                    combatWeaknessLabel = "เหวี่ยงนกหวีดจากซ้าย"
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
                hairSampleName = "เส้นผมกลิ่นหมึกพิมพ์",
                hairMindReadText = "อยู่เวรห้องเอกสารใต้ดินมานาน... อยากได้หนังสือพิมพ์วันนี้มาดูประกาศเทศบาลจัง",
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
                    itemName = "กล่องไม้ขีดเปล่า",
                    mindReadText = "ประสาทตึงไปหมด... มือสั่นไม่หยุดเลย อยากได้บุหรี่สักมวนให้ใจสงบลง",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "ตลับไมโครฟิล์มเข้ารหัส",
                    mindReadText = "ยืนยันว่าเป็นสายลับ — ทูตกระทรวงป่าไม้ตัวปลอม! ภารกิจจริงคือลักลอบส่งพิมพ์เขียวทางรถไฟเข้ารหัสไปยังเซฟเฮาส์หลังโรงหล่อเก่า",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "ซองมีดซ่อนในรองเท้าบูท",
                    mindReadText = "ซ่อนมีดไว้ในรองเท้าบูทข้างขวา — มักพุ่งแทงจากทางขวาหลังจากยักไหล่ลงเล็กน้อย",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Right,
                    combatWeaknessLabel = "มีดซ่อนบูทข้างขวา"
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
                hairSampleName = "เส้นผมติดกลิ่นควันบุหรี่",
                hairMindReadText = "ประสาทตึงไปหมด... มือสั่นไม่หยุดเลย อยากได้บุหรี่สักมวนให้ใจสงบลง",
                portraitResourcePath = "Art/Portraits/Portrait_Viktor"
            };
        }

        public static NpcProfileData CreateCivilianViktorChapter2()
        {
            NpcProfileData viktor = CreateSpyViktor();
            viktor.role = NpcRole.Civilian;
            viktor.initialSuspicion = 15;
            viktor.initialTrust = 20;
            viktor.tier2Item.itemName = "ใบรับรองการตรวจสอบการค้าไม้";
            viktor.tier2Item.mindReadText = "ยืนยันว่าเป็นพลเมือง — ผู้แทนการค้าของกระทรวงที่ผ่านการตรวจจากหน่วยต่อต้านข่าวกรองเขต 9 เมื่อหัวค่ำ";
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
                    itemName = "เส้นผมเปื้อนเขม่า",
                    mindReadText = "เดินตรวจเวรกลางลมหนาวมานาน... ถ้าได้กาแฟร้อนอีกแก้วคงช่วยให้ตาสว่างจนจบกะ",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "บัตรตอกเวลาเวรยามเทศบาล",
                    mindReadText = "ยืนยันว่าเป็นพลเมือง — ยามกะดึกตัวจริงของเขต 9 เดินตรวจโคมไฟถนนและตราปิดประตู",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "กระบองโคมไฟเหล็ก",
                    mindReadText = "มักเหวี่ยงกระบองโคมไฟเหล็กหนักเป็นวงกว้างจากมือซ้าย",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Left,
                    combatWeaknessLabel = "เหวี่ยงกระบองโคมจากซ้าย"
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
                hairSampleName = "เส้นผมเปื้อนเขม่า",
                hairMindReadText = "เดินตรวจเวรกลางลมหนาวมานาน... ถ้าได้กาแฟร้อนอีกแก้วคงช่วยให้ตาสว่างจนจบกะ",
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
                    itemName = "เส้นผมหอมกลิ่นน้ำหอม",
                    mindReadText = "รอใบอนุญาตส่งเอกสารการทูตอยู่... อยากได้หนังสือพิมพ์วันนี้มาดูประกาศชายแดน",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "แฟ้มรับรองสื่อมวลชน",
                    mindReadText = "ยืนยันว่าเป็นพลเมือง — ผู้ส่งสารสื่อต่างประเทศที่ลงทะเบียนถูกต้อง พกแค่ตารางละครเวทีและตราเดินทาง",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "ปิ่นแหลมซ่อนรูป",
                    mindReadText = "ฝึกพุ่งแทงอย่างรวดเร็วด้วยมือขวาโดยใช้ปิ่นแหลมที่ซ่อนไว้ในผม",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Right,
                    combatWeaknessLabel = "พุ่งแทงปิ่นจากขวา"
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
                hairSampleName = "เส้นผมหอมกลิ่นน้ำหอม",
                hairMindReadText = "รอใบอนุญาตส่งเอกสารการทูตอยู่... อยากได้หนังสือพิมพ์วันนี้มาดูประกาศชายแดน",
                portraitResourcePath = "Art/Portraits/Portrait_Elena"
            };
        }

        public static NpcProfileData CreateSpyElenaChapter2()
        {
            NpcProfileData elena = CreateCivilianElena();
            elena.role = NpcRole.Spy;
            elena.initialSuspicion = 22;
            elena.initialTrust = 10;
            elena.tier2Item.itemName = "แถบรหัสเข้ารหัสลับ";
            elena.tier2Item.mindReadText = "ยืนยันว่าเป็นสายลับ — สายลับแฝงตัวที่ใช้บัตรนักการทูตสื่อมวลชนเพื่อลักลอบส่งรหัสรถไฟฤดูหนาวเข้าโรงหล่อเก่า!";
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
                    itemName = "เส้นผมเปื้อนคราบน้ำมัน",
                    mindReadText = "รถรางเที่ยวสุดท้ายจะออกในอีกยี่สิบนาที... ขอสูบบุหรี่สักมวนก่อนขับฝ่าลมหนาวคงดี",
                    requiredTrust = 0,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier2Item = new StealableItemData
                {
                    tier = MindReadTier.Tier2Personal,
                    itemName = "ม้วนตั๋วรถรางสาย 7",
                    mindReadText = "ยืนยันว่าเป็นพลเมือง — พนักงานเก็บตั๋วรถรางสาย 7 กะดึกตัวจริง พกหางตั๋วที่เจาะแล้วกับตารางเวร",
                    requiredTrust = 30,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Center,
                    combatWeaknessLabel = string.Empty
                },
                tier3Item = new StealableItemData
                {
                    tier = MindReadTier.Tier3Core,
                    itemName = "คีมเจาะตั๋วทองเหลือง",
                    mindReadText = "เก็บคีมเจาะตั๋วทองเหลืองหนักไว้ในกระเป๋าซ้ายสำหรับเหวี่ยงสวนระยะประชิด",
                    requiredTrust = 60,
                    allowWhenDistractedBypass = true,
                    revealedAttackSide = AttackSide.Left,
                    combatWeaknessLabel = "ฮุกคีมเจาะตั๋วจากซ้าย"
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
                hairSampleName = "เส้นผมเปื้อนคราบน้ำมัน",
                hairMindReadText = "รถรางเที่ยวสุดท้ายจะออกในอีกยี่สิบนาที... ขอสูบบุหรี่สักมวนก่อนขับฝ่าลมหนาวคงดี",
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
                    title = "เสียงกระซิบจากโรงหล่อ",
                    subtitle = "บท 01 · เฝ้าระวังฤดูใบไม้ร่วง",
                    locationHeader = "เขต 9 · ลานเขตตะวันออก · 21:40",
                    briefingSummary = "หาตัวสายลับในลานเขต 9 ด้วยการสังเกต ล้วงหลักฐาน และล่อไปยังตรอกหลังโรงหล่อ",
                    difficultyLabel = "มาตรฐาน",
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
                            locationStamp = "เขต 9 · ลานเขตตะวันออก · 21:40",
                            narrationText = "กองบัญชาการสืบพบรหัสลับรั่วไหลมายังลานเขต 9 คืนนี้มีชาวเมืองคนหนึ่งครอบครองพิมพ์เขียวทางรถไฟที่ถูกขโมยไป",
                            durationSeconds = 4.0f,
                            cameraPosition = new Vector3(-9.5f, 8.2f, -12.0f),
                            cameraLookAt = new Vector3(0.0f, 1.0f, 0.5f),
                            cameraFov = 50f,
                            optionalArtResourcePath = "Art/Cutscene/Cutscene_01_Square"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "ลานสาธารณะ · เขตห้ามพกอาวุธปืน",
                            narrationText = "ชาวเมืองหกคนเดินอยู่ในลานที่มีคนจับตา อย่าจ้องหรือสะกดรอยในระยะสายตานานเกินไป หลังเด็ดเส้นผม [F] ให้กด [Space] ทำทีเป็นปกติก่อนเป้าหมายจะหันกลับมา",
                            durationSeconds = 4.0f,
                            cameraPosition = new Vector3(7.5f, 4.2f, -9.5f),
                            cameraLookAt = new Vector3(-2.0f, 1.2f, 2.5f),
                            cameraFov = 48f,
                            optionalArtResourcePath = "Art/Cutscene/Cutscene_02_Crowd"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "โรงหล่อเก่า · ประตูเหล็กตะวันออก",
                            narrationText = "วิเคราะห์เบาะแสด้วย [Tab] (จริง/ปลอม) ล่อสายลับและพาเข้าไปในตรอกหลัง ก่อนความระแวงถึงขีดสุด กำจัดสายลับแล้ววางข่าวกรองปลอมไว้ที่จุดส่งของลับ",
                            durationSeconds = 4.0f,
                            cameraPosition = new Vector3(8.5f, 3.0f, 3.8f),
                            cameraLookAt = new Vector3(13.5f, 1.4f, 0.0f),
                            cameraFov = 46f,
                            optionalArtResourcePath = "Art/Cutscene/Cutscene_03_AlleyGate"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "ประตูใต้ · จุดเริ่มแฝงตัว",
                            narrationText = "กลมกลืนไปกับฝูงชน รักษาตัวตนลับไว้ และหาตัวหนอนบ่อนไส้ให้พบก่อนเที่ยงคืน",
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
                    title = "ผู้ส่งสารฤดูหนาว",
                    subtitle = "บท 02 · ยกระดับเฝ้าระวัง",
                    locationHeader = "เขต 9 · ลานเขตตะวันออก · 01:15",
                    briefingSummary = "ระบุตัวผู้ส่งสารที่ปลอมเป็นนักการทูต ก่อนรถไฟเที่ยวดึกออกจากเขต 9",
                    difficultyLabel = "ชำนาญ",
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
                            locationStamp = "เขต 9 · เคอร์ฟิวฤดูหนาว · 01:15",
                            narrationText = "สามชั่วโมงหลังประกาศปิดเมือง วิทยุชายแดนดักรหัสของผู้ส่งสารรายใหม่ได้ในเขต 9 วิกเตอร์ โวลคอฟพ้นข้อสงสัยแล้ว หนอนบ่อนไส้เปลี่ยนตัวตน",
                            durationSeconds = 4.0f,
                            cameraPosition = new Vector3(9.5f, 7.6f, 11.0f),
                            cameraLookAt = new Vector3(2.0f, 1.0f, 1.0f),
                            cameraFov = 50f,
                            optionalArtResourcePath = "Art/Chapters/Ch2_WinterCourier"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "ลานตะวันออกเฉียงเหนือ · เฝ้าระวังเข้มงวด",
                            narrationText = "หน่วยลาดตระเวนกวาดสายตาไกลขึ้นและสังเกตการจ้องหรือสะกดรอยที่นานเกินไป เด็ดเส้นผม [F] แล้วกด [Space] ทำทีเป็นปกติทันทีเมื่อเป้าหมายหันมา ลดความระแวงในจุดลับตา",
                            durationSeconds = 4.0f,
                            cameraPosition = new Vector3(3.0f, 3.6f, 11.5f),
                            cameraLookAt = new Vector3(8.5f, 1.3f, 6.5f),
                            cameraFov = 48f,
                            optionalArtResourcePath = "Art/Cutscene/Cutscene_02_Crowd"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "โรงหล่อเก่า · นัดส่งของลับ",
                            narrationText = "ระบุข่าวกรองจริง/ปลอมด้วย [Tab] พาผู้ส่งสารผ่านประตูตะวันออกโดยไม่ชักช้า กำจัดภัยคุกคามแล้วส่งข้อมูลลวง",
                            durationSeconds = 3.5f,
                            cameraPosition = new Vector3(7.0f, 3.2f, -4.5f),
                            cameraLookAt = new Vector3(13.0f, 1.4f, 0.0f),
                            cameraFov = 46f,
                            optionalArtResourcePath = "Art/Cutscene/Cutscene_03_AlleyGate"
                        },
                        new CutsceneBeatData
                        {
                            locationStamp = "ประตูใต้ · ปฏิบัติการผู้ส่งสารฤดูหนาว",
                            narrationText = "จับตาย่านการทูตให้ดี รถไฟเที่ยวดึกจะออกในอีกไม่กี่นาที",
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
                    title = "เครือข่ายสายลับเบอร์ลิน",
                    subtitle = "บท 03 · ปฏิบัติการลับสุดยอด",
                    locationHeader = "ด่านชาร์ลี · เขต 1 · ลับสุดยอด",
                    briefingSummary = "สกัดเครือข่ายสายลับสองหน้าที่ชายแดน",
                    difficultyLabel = "ลับสุดยอด",
                    isLocked = true,
                    lockedReason = "ลับสุดยอด — เร็ว ๆ นี้",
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
