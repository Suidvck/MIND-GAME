using System;
using System.Collections;
using System.Collections.Generic;
using MindGame.Core;
using MindGame.Gameplay;
using MindGame.UI;
using MindGame.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MindGame.Tests.PlayMode
{
    public sealed class FullCoreLoopPlayModeTests
    {
        private readonly List<string> capturedConsoleErrors = new List<string>();

        private GameSessionController session;
        private NpcActorController npcActor;
        private BackroomCombatController combat;
        private PlayerCombatant playerCombatant;
        private EnemyCombatant enemyCombatant;
        private CameraRigController cameraRig;
        private CheckpointInputInteractor inputInteractor;

        private LockableDoorController door;
        private NpcVisualRig npcVisualRig;
        private CombatVisualRig combatVisualRig;
        private ZoneLightingController zoneLighting;
        private CheckpointShelfItem[] shelfItems;

        private MindGameHUDController hud;
        private MindReadLogPanel logPanel;
        private LureBaitModalView lureModal;
        private CombatHUDView combatHud;
        private EndStateOverlayView endOverlay;
        private PlaceholderAudioService audioService;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            capturedConsoleErrors.Clear();
            Application.logMessageReceived += HandleLogMessage;

            AsyncOperation loadOp = SceneManager.LoadSceneAsync("MindGame", LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, "Failed to initiate async load of MindGame scene.");
            while (!loadOp.isDone)
            {
                yield return null;
            }

            yield return null;
            yield return null;

            CacheSceneReferences();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Application.logMessageReceived -= HandleLogMessage;

            if (capturedConsoleErrors.Count > 0)
            {
                string joined = string.Join("\n", capturedConsoleErrors);
                capturedConsoleErrors.Clear();
                Assert.Fail($"Console errors/exceptions occurred during PlayMode test:\n{joined}");
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator BootAndNpcQueue_TwoHardcodedSampleNpcs_IvanAndViktor_WithThreeTiersEach_AndHudSync()
        {
            Assert.AreEqual(GamePhase.CheckpointInvestigation, session.CurrentPhase);
            Assert.AreEqual(GameZone.Checkpoint, session.CurrentZone);
            Assert.AreEqual(2, session.QueueCount);
            Assert.IsTrue(ServiceRegistry.TryGet(out IAudioService registeredAudio));
            Assert.AreSame(audioService, registeredAudio);

            // Verify Sample NPC #1: Ivan Petrov (Civilian)
            NpcProfileData ivan = npcActor.Profile;
            Assert.IsNotNull(ivan);
            Assert.AreEqual("npc_civilian_ivan", ivan.npcId);
            Assert.AreEqual("Ivan Petrov", ivan.displayName);
            Assert.AreEqual(NpcRole.Civilian, ivan.role);
            Assert.AreEqual(ShelfItemType.Coffee, ivan.cravingItem);
            Assert.AreEqual(10, npcActor.Suspicion);
            Assert.AreEqual(15, npcActor.Trust);
            Assert.AreEqual("Frostbitten Thermos Lid", ivan.tier1Item.itemName);
            Assert.AreEqual("Folded Family Photo", ivan.tier2Item.itemName);
            Assert.AreEqual("Heavy Steel Wrench", ivan.tier3Item.itemName);
            Assert.AreEqual(3, ivan.lureBaits.Length);
            Assert.IsTrue(ivan.lureBaits[0].isCorrectMatch);

            // Verify initial UI state
            Assert.IsTrue(hud.TopBarRoot.activeSelf);
            Assert.IsTrue(hud.CheckpointActionPanelRoot.activeSelf);
            Assert.AreEqual("ZONE: CHECKPOINT", hud.ZoneBadgeText.text);
            StringAssert.Contains("NPC 1/2", hud.NpcQueueAndNameText.text);
            StringAssert.Contains("Ivan Petrov", hud.NpcQueueAndNameText.text);
            Assert.AreEqual("10 / 100", hud.SuspicionValueText.text);
            Assert.AreEqual("15 / 100", hud.TrustValueText.text);
            Assert.AreEqual("LOOKING AT PLAYER", hud.AttentionBadgeText.text);
            Assert.IsFalse(combatHud.IsCombatHudVisible);
            Assert.IsFalse(lureModal.IsModalVisible);
            Assert.IsFalse(endOverlay.IsOverlayVisible);
            Assert.GreaterOrEqual(logPanel.EntryCount, 1);

            // Approve Civilian Ivan via real UI button and verify queue advances to Viktor
            yield return ApproveIvanAndWaitForViktor();

            NpcProfileData viktor = npcActor.Profile;
            Assert.IsNotNull(viktor);
            Assert.AreEqual("npc_spy_viktor", viktor.npcId);
            Assert.AreEqual("Viktor Volkov", viktor.displayName);
            Assert.AreEqual(NpcRole.Spy, viktor.role);
            Assert.AreEqual(ShelfItemType.Cigarette, viktor.cravingItem);
            Assert.AreEqual(20, npcActor.Suspicion);
            Assert.AreEqual(10, npcActor.Trust);
            Assert.AreEqual(100, viktor.maxHp);
            Assert.AreEqual(AttackSide.Right, viktor.primaryAttackSide);
            Assert.AreEqual("Empty Matchbook", viktor.tier1Item.itemName);
            Assert.AreEqual("Ciphered Microfilm Tin", viktor.tier2Item.itemName);
            Assert.AreEqual("Hidden Boot Sheath", viktor.tier3Item.itemName);
            Assert.AreEqual(3, viktor.lureBaits.Length);
            Assert.IsTrue(viktor.lureBaits[1].isCorrectMatch);

            StringAssert.Contains("NPC 2/2", hud.NpcQueueAndNameText.text);
            StringAssert.Contains("Viktor Volkov", hud.NpcQueueAndNameText.text);
            Assert.AreEqual("20 / 100", hud.SuspicionValueText.text);
            Assert.AreEqual("10 / 100", hud.TrustValueText.text);
        }

        [UnityTest]
        public IEnumerator StealAndMindRead_CaughtOnLookingAt_SucceedsOnLookingAwayAndDistracted_EnforcesTierGates_AndRecordsLogUI()
        {
            npcActor.SetAttentionState(AttentionState.LookingAtPlayer, 10f);
            yield return null;

            // Caught while LookingAtPlayer on Tier 1 (+25 -> 35)
            hud.StealTier1Button.onClick.Invoke();
            yield return null;
            Assert.AreEqual(35, npcActor.Suspicion);
            Assert.IsFalse(npcActor.IsTierStolen(MindReadTier.Tier1Surface));
            StringAssert.Contains("[CAUGHT]", logPanel.GetFullLogText());

            // Caught while LookingAtPlayer on Tier 2 (+30 -> 65)
            hud.StealTier2Button.onClick.Invoke();
            yield return null;
            Assert.AreEqual(65, npcActor.Suspicion);
            Assert.IsFalse(npcActor.IsTierStolen(MindReadTier.Tier2Personal));

            // Switch to LookingAway -> Tier 2 & 3 must enforce trust gate (Trust=15 < 30 / 60)
            npcActor.SetAttentionState(AttentionState.LookingAway, 10f);
            yield return null;
            Assert.AreEqual("LOOKING AWAY", hud.AttentionBadgeText.text);

            hud.StealTier2Button.onClick.Invoke();
            hud.StealTier3Button.onClick.Invoke();
            yield return null;
            Assert.IsFalse(npcActor.IsTierStolen(MindReadTier.Tier2Personal));
            Assert.IsFalse(npcActor.IsTierStolen(MindReadTier.Tier3Core));
            StringAssert.Contains("[LOCKED]", logPanel.GetFullLogText());

            // Tier 1 succeeds on LookingAway and records item + quote in MindReadLogPanel
            hud.StealTier1Button.onClick.Invoke();
            yield return null;
            Assert.IsTrue(npcActor.IsTierStolen(MindReadTier.Tier1Surface));
            Assert.IsFalse(hud.StealTier1Button.interactable);
            StringAssert.Contains("Frostbitten Thermos Lid", logPanel.GetFullLogText());
            StringAssert.Contains("hot coffee", logPanel.GetFullLogText());

            // Give Coffee -> Trust 15 -> 50, Suspicion 65 -> 45, Distracted
            hud.GiveCoffeeButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(AttentionState.Distracted, npcActor.Attention);
            Assert.AreEqual(50, npcActor.Trust);
            Assert.AreEqual(45, npcActor.Suspicion);

            // Distracted + Trust=50 unlocks both Tier 2 and Tier 3
            hud.StealTier2Button.onClick.Invoke();
            hud.StealTier3Button.onClick.Invoke();
            yield return null;

            Assert.IsTrue(npcActor.IsTierStolen(MindReadTier.Tier2Personal));
            Assert.IsTrue(npcActor.IsTierStolen(MindReadTier.Tier3Core));
            Assert.IsTrue(npcActor.HasTier3CombatBuff);
            StringAssert.Contains("Folded Family Photo", logPanel.GetFullLogText());
            StringAssert.Contains("Heavy Steel Wrench", logPanel.GetFullLogText());
        }

        [UnityTest]
        public IEnumerator ShelfManipulation_CoffeeSatisfiesIvan_WrongItemRaisesSuspicion_AndHeldItemFlow()
        {
            npcActor.SetAttentionState(AttentionState.LookingAtPlayer, 10f);
            yield return null;

            // Wrong item (Newspaper) raises Suspicion 10 -> 20 without Trust/Distraction
            hud.GiveNewspaperButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(20, npcActor.Suspicion);
            Assert.AreEqual(15, npcActor.Trust);
            Assert.AreNotEqual(AttentionState.Distracted, npcActor.Attention);
            StringAssert.Contains("[WRONG ITEM]", logPanel.GetFullLogText());

            // Select Coffee from shelf & verify world highlight + HUD held item state
            CheckpointShelfItem coffeeShelf = FindShelfItem(ShelfItemType.Coffee);
            Assert.IsNotNull(coffeeShelf);
            inputInteractor.ProcessShelfInteractableHit(coffeeShelf);
            yield return null;

            Assert.AreEqual(ShelfItemType.Coffee, session.HeldShelfItem);
            Assert.IsTrue(coffeeShelf.IsSelected);
            Assert.AreEqual("Held Item: Coffee", hud.HeldItemStatusText.text);
            Assert.IsTrue(hud.GiveHeldItemButton.interactable);

            // Give held Coffee via HUD button -> Suspicion drops 20 -> 0, Trust +35 (15 -> 50), Distracted 7s
            hud.GiveHeldItemButton.onClick.Invoke();
            yield return null;

            Assert.AreEqual(ShelfItemType.None, session.HeldShelfItem);
            Assert.IsFalse(coffeeShelf.IsSelected);
            Assert.AreEqual("Held Item: None", hud.HeldItemStatusText.text);
            Assert.AreEqual(0, npcActor.Suspicion);
            Assert.AreEqual(50, npcActor.Trust);
            Assert.AreEqual(AttentionState.Distracted, npcActor.Attention);
            Assert.Greater(npcActor.DistractedTimeRemaining, 6.0f);
            Assert.AreEqual(AttentionState.Distracted, npcVisualRig.CurrentAttention);
            StringAssert.StartsWith("DISTRACTED", hud.AttentionBadgeText.text);
            StringAssert.Contains("[CRAVING MATCH]", logPanel.GetFullLogText());
        }

        [UnityTest]
        public IEnumerator DecisionAndLure_ApproveSpyLose_WrongBaitSpikesSuspicionMaxed_CancelLure_AndCorrectBaitTransitionsToBackroom()
        {
            // 1. Open Lure modal & cancel
            hud.LureButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GamePhase.LureSelection, session.CurrentPhase);
            Assert.IsTrue(lureModal.IsModalVisible);
            Assert.IsTrue(lureModal.BaitButtons[0].gameObject.activeSelf);
            Assert.IsTrue(lureModal.BaitButtons[1].gameObject.activeSelf);
            Assert.IsTrue(lureModal.BaitButtons[2].gameObject.activeSelf);

            lureModal.CancelButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(lureModal.IsModalVisible);
            Assert.AreEqual(GamePhase.CheckpointInvestigation, session.CurrentPhase);

            // 2. Wrong bait x3 on Ivan (Suspicion 10 -> 40 -> 70 -> 100) triggers SuspicionMaxed Lose
            for (int i = 0; i < 3; i++)
            {
                hud.LureButton.onClick.Invoke();
                yield return null;
                lureModal.BaitButtons[1].onClick.Invoke();
                yield return null;
            }

            Assert.AreEqual(100, npcActor.Suspicion);
            Assert.AreEqual(GamePhase.GameOverLose, session.CurrentPhase);
            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("SuspicionMaxed", endOverlay.ReasonText.text);

            // 3. Restart -> Approve Ivan -> Approve Spy Viktor triggers SpyAllowedToPass Lose
            endOverlay.RestartButton.onClick.Invoke();
            yield return null;
            yield return ApproveIvanAndWaitForViktor();

            hud.ApproveButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GamePhase.GameOverLose, session.CurrentPhase);
            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("SpyAllowedToPass", endOverlay.ReasonText.text);

            // 4. Restart -> Approve Ivan -> Correct Bait on Viktor opens/locks door, relocates to Backroom, shifts camera/lighting
            endOverlay.RestartButton.onClick.Invoke();
            yield return null;
            yield return ApproveIvanAndWaitForViktor();

            hud.LureButton.onClick.Invoke();
            yield return null;
            lureModal.BaitButtons[1].onClick.Invoke();
            yield return null;

            Assert.IsFalse(lureModal.IsModalVisible);
            Assert.IsFalse(door.IsOpen);
            Assert.IsTrue(door.IsLocked);
            Assert.AreEqual(GameZone.Backroom, session.CurrentZone);
            Assert.AreEqual(GamePhase.BackroomCombat, session.CurrentPhase);
            Assert.IsTrue(combat.IsCombatActive);
            Assert.Less(Vector3.Distance(playerCombatant.Position, new Vector3(10.5f, 0f, 0f)), 0.25f);
            Assert.Less(Vector3.Distance(enemyCombatant.Position, new Vector3(14.5f, 0f, 0f)), 0.25f);
            Assert.IsTrue(combatHud.IsCombatHudVisible);
            Assert.IsFalse(hud.CheckpointActionPanelRoot.activeSelf);
            Assert.AreEqual("ZONE: BACKROOM", hud.ZoneBadgeText.text);
            Assert.AreEqual(GameZone.Backroom, zoneLighting.ActiveZone);

            yield return WaitUntilCondition(
                () => cameraRig.transform.position.x > 10.0f,
                150,
                $"Main Camera failed to transition toward Backroom anchor (pos={cameraRig.transform.position}).");
        }

        [UnityTest]
        public IEnumerator PublicCombatViolation_InCheckpoint_TriggersLose()
        {
            // Trigger via HUD button
            hud.AttackPublicButton.onClick.Invoke();
            yield return null;

            Assert.AreEqual(GamePhase.GameOverLose, session.CurrentPhase);
            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("PublicCombatViolation", endOverlay.ReasonText.text);

            // Restart and trigger via CheckpointInputInteractor combat input path
            endOverlay.RestartButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GamePhase.CheckpointInvestigation, session.CurrentPhase);

            inputInteractor.ProcessAttackInputInCurrentZone(CombatActionType.HeavyAttack);
            yield return null;

            Assert.AreEqual(GamePhase.GameOverLose, session.CurrentPhase);
            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("PublicCombatViolation", endOverlay.ReasonText.text);
        }

        [UnityTest]
        public IEnumerator BackroomCombat_Tier3Buff_ParryStagger_BlockReduction_LightHeavy_AndKillSpyWin()
        {
            yield return ApproveIvanAndWaitForViktor();

            // Give Viktor Cigarette -> Trust 45, Distracted -> Steal Tier 3 for combat buff
            hud.GiveCigaretteButton.onClick.Invoke();
            yield return null;
            hud.StealTier3Button.onClick.Invoke();
            yield return null;
            Assert.IsTrue(npcActor.HasTier3CombatBuff);

            // Lure Viktor into Backroom
            hud.LureButton.onClick.Invoke();
            yield return null;
            lureModal.BaitButtons[1].onClick.Invoke();
            yield return null;

            Assert.AreEqual(GamePhase.BackroomCombat, session.CurrentPhase);
            Assert.IsTrue(combatHud.MindReadBuffBadgeRoot.activeSelf);
            StringAssert.Contains("Right-Side Boot Knife", combatHud.MindReadBuffText.text);
            StringAssert.Contains("FIRST HIT 2.0x READY", combatHud.MindReadBuffText.text);

            // Force light enemy strikes (14 dmg) so blocked damage = Round(14 * 0.25) = 4
            enemyCombatant.SetForcedHeavyOverride(false);

            // Wait until Viktor enters Telegraphing with Tier 3 extended duration (0.55 + 0.45 = 1.00s) + boosted visual
            yield return WaitUntilCondition(
                () => enemyCombatant.CurrentState == EnemyCombatState.Telegraphing,
                200,
                "Viktor never entered Telegraphing state.");

            Assert.AreEqual(1.00f, enemyCombatant.CurrentTelegraphDuration, 0.02f);
            Assert.IsTrue(combatVisualRig.IsTelegraphActive);
            Assert.IsTrue(combatVisualRig.IsTelegraphBoosted);
            Assert.GreaterOrEqual(combatVisualRig.CurrentTelegraphScale.x, 1.8f);
            StringAssert.Contains("MIND-READ WARNING", combatHud.EnemyStateTelegraphText.text);
            StringAssert.Contains("RIGHT", combatHud.EnemyStateTelegraphText.text);

            // Wait until near end of telegraph (within 0.28s parry window) then tap Parry button
            yield return WaitUntilCondition(
                () => enemyCombatant.TelegraphProgress >= 0.80f || enemyCombatant.CurrentState != EnemyCombatState.Telegraphing,
                200,
                "Viktor telegraph never reached parry timing window.");

            combatHud.ParryBlockButton.onClick.Invoke();

            yield return WaitUntilCondition(
                () => enemyCombatant.CurrentState == EnemyCombatState.Staggered,
                100,
                "Perfect Parry failed to Stagger Viktor.");

            Assert.AreEqual(100, playerCombatant.CurrentHp, "Perfect Parry must negate 100% incoming damage.");
            Assert.IsTrue(combatVisualRig.IsEnemyStaggerWobbling);

            // Land Light Attack while Staggered with Tier 3 First Hit 2.0x -> 16 * 1.5 * 2.0 = 48 dmg (100 -> 52)
            combatHud.LightAttackButton.onClick.Invoke();
            yield return WaitUntilCondition(
                () => playerCombatant.CurrentAttackPhase == PlayerCombatant.AttackPhase.Idle && enemyCombatant.CurrentHp < 100,
                120,
                "First Light Attack against staggered Viktor did not complete.");

            Assert.AreEqual(52, enemyCombatant.CurrentHp);
            Assert.IsFalse(combat.GetSnapshot().firstHitBonusAvailable);
            StringAssert.Contains("FIRST HIT USED", combatHud.MindReadBuffText.text);

            // Wait for Stagger to expire, then test normal Light Attack (16 dmg -> 52 -> 36)
            yield return WaitUntilCondition(
                () => enemyCombatant.CurrentState != EnemyCombatState.Staggered,
                250,
                "Viktor did not exit Staggered state.");

            combatHud.LightAttackButton.onClick.Invoke();
            yield return WaitUntilCondition(
                () => playerCombatant.CurrentAttackPhase == PlayerCombatant.AttackPhase.Idle && enemyCombatant.CurrentHp < 52,
                120,
                "Second normal Light Attack did not land.");

            Assert.AreEqual(36, enemyCombatant.CurrentHp);

            // Wait for Viktor's next Telegraph, then hold Block EARLY so parry window (0.28s) expires before impact -> 0.25x block dmg (4 dmg)
            yield return WaitUntilCondition(
                () => enemyCombatant.CurrentState == EnemyCombatState.Telegraphing,
                250,
                "Viktor did not enter second Telegraph for block test.");

            combat.SetPlayerBlockHeld(true);
            yield return WaitUntilCondition(
                () => playerCombatant.CurrentHp < 100,
                250,
                "Held Block did not resolve enemy strike damage.");

            combat.SetPlayerBlockHeld(false);
            Assert.AreEqual(96, playerCombatant.CurrentHp, "Block hold should reduce 14 dmg by 75% to 4 dmg (100 -> 96).");
            Assert.AreNotEqual(EnemyCombatState.Staggered, enemyCombatant.CurrentState);

            // Heavy Attack (32 dmg -> 36 -> 4) + Light Attack to kill Viktor -> WIN AllThreatsNeutralized
            combatHud.HeavyAttackButton.onClick.Invoke();
            yield return WaitUntilCondition(
                () => playerCombatant.CurrentAttackPhase == PlayerCombatant.AttackPhase.Idle && enemyCombatant.CurrentHp < 36,
                150,
                "Heavy Attack against Viktor did not land.");

            Assert.AreEqual(4, enemyCombatant.CurrentHp);

            combatHud.LightAttackButton.onClick.Invoke();
            yield return WaitUntilCondition(
                () => session.CurrentPhase == GamePhase.GameOverWin,
                150,
                "Killing Spy Viktor did not transition session to GameOverWin.");

            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("WIN", endOverlay.HeaderText.text);
            StringAssert.Contains("AllThreatsNeutralized", endOverlay.ReasonText.text);
            StringAssert.Contains("Civilians Approved: 1", endOverlay.SummaryCountersText.text);
            StringAssert.Contains("Spies Neutralized: 1", endOverlay.SummaryCountersText.text);
        }

        [UnityTest]
        public IEnumerator BackroomCombat_KillCivilianLose_PlayerDefeatedLose_AndRestartCleanReset()
        {
            // 1. Lure Civilian Ivan WITHOUT Tier 3 buff -> verify base telegraph 0.55s & kill Civilian -> KilledCivilian Lose
            hud.LureButton.onClick.Invoke();
            yield return null;
            lureModal.BaitButtons[0].onClick.Invoke();
            yield return null;

            Assert.AreEqual(GamePhase.BackroomCombat, session.CurrentPhase);
            Assert.IsFalse(combatHud.MindReadBuffBadgeRoot.activeSelf);

            yield return WaitUntilCondition(
                () => enemyCombatant.CurrentState == EnemyCombatState.Telegraphing,
                200,
                "Ivan never entered Telegraphing state.");

            Assert.AreEqual(0.55f, enemyCombatant.CurrentTelegraphDuration, 0.02f);
            Assert.IsFalse(combatVisualRig.IsTelegraphBoosted);

            // Kill Ivan (75 HP) with Heavy Attacks (32 * 3)
            for (int i = 0; i < 4 && session.CurrentPhase == GamePhase.BackroomCombat; i++)
            {
                combatHud.HeavyAttackButton.onClick.Invoke();
                yield return WaitUntilCondition(
                    () => playerCombatant.CurrentAttackPhase == PlayerCombatant.AttackPhase.Idle || session.CurrentPhase != GamePhase.BackroomCombat,
                    150,
                    "Player Heavy Attack against Ivan stalled.");
            }

            Assert.AreEqual(GamePhase.GameOverLose, session.CurrentPhase);
            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("KilledCivilian", endOverlay.ReasonText.text);

            // 2. RestartGame restores clean initial state
            endOverlay.RestartButton.onClick.Invoke();
            yield return null;

            Assert.AreEqual(GamePhase.CheckpointInvestigation, session.CurrentPhase);
            Assert.AreEqual(GameZone.Checkpoint, session.CurrentZone);
            Assert.AreEqual(0, session.CiviliansApprovedCount);
            Assert.AreEqual(0, session.SpiesEliminatedCount);
            Assert.IsFalse(door.IsLocked);
            Assert.IsFalse(door.IsOpen);
            Assert.AreEqual("npc_civilian_ivan", npcActor.Profile.npcId);
            Assert.AreEqual(10, npcActor.Suspicion);
            Assert.AreEqual(15, npcActor.Trust);
            Assert.AreEqual(100, playerCombatant.CurrentHp);
            Assert.IsFalse(endOverlay.IsOverlayVisible);
            Assert.IsFalse(combatHud.IsCombatHudVisible);
            Assert.AreEqual(1, logPanel.EntryCount);

            // 3. Approve Ivan -> Lure Viktor -> let Viktor reduce Player HP to 0 -> PlayerDefeated Lose
            yield return ApproveIvanAndWaitForViktor();

            hud.LureButton.onClick.Invoke();
            yield return null;
            lureModal.BaitButtons[1].onClick.Invoke();
            yield return null;

            enemyCombatant.SetForcedHeavyOverride(true); // 26 dmg per hit -> 4 strikes kill 100 HP
            yield return WaitUntilCondition(
                () => session.CurrentPhase == GamePhase.GameOverLose,
                600,
                "Viktor did not defeat idle player within timeout.");

            Assert.AreEqual(0, playerCombatant.CurrentHp);
            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("PlayerDefeated", endOverlay.ReasonText.text);

            // 4. Final restart cleanly returns to CheckpointInvestigation
            endOverlay.RestartButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GamePhase.CheckpointInvestigation, session.CurrentPhase);
            Assert.IsFalse(endOverlay.IsOverlayVisible);
        }

        private IEnumerator ApproveIvanAndWaitForViktor()
        {
            Assert.AreEqual("npc_civilian_ivan", npcActor.Profile.npcId);
            hud.ApproveButton.onClick.Invoke();

            yield return WaitUntilCondition(
                () => npcActor.Profile != null && npcActor.Profile.npcId == "npc_spy_viktor",
                300,
                "Timed out waiting for Ivan to exit and Viktor to spawn.");
            yield return null;
        }

        private IEnumerator WaitUntilCondition(Func<bool> predicate, int maxFixedUpdates, string timeoutMessage)
        {
            for (int i = 0; i < maxFixedUpdates; i++)
            {
                if (predicate())
                {
                    yield break;
                }

                yield return new WaitForFixedUpdate();
            }

            if (!predicate())
            {
                Assert.Fail(timeoutMessage);
            }
        }

        private CheckpointShelfItem FindShelfItem(ShelfItemType itemType)
        {
            for (int i = 0; i < shelfItems.Length; i++)
            {
                if (shelfItems[i] != null && shelfItems[i].ItemType == itemType)
                {
                    return shelfItems[i];
                }
            }

            return null;
        }

        private void CacheSceneReferences()
        {
            session = UnityEngine.Object.FindFirstObjectByType<GameSessionController>(FindObjectsInactive.Include);
            npcActor = UnityEngine.Object.FindFirstObjectByType<NpcActorController>(FindObjectsInactive.Include);
            combat = UnityEngine.Object.FindFirstObjectByType<BackroomCombatController>(FindObjectsInactive.Include);
            playerCombatant = UnityEngine.Object.FindFirstObjectByType<PlayerCombatant>(FindObjectsInactive.Include);
            enemyCombatant = UnityEngine.Object.FindFirstObjectByType<EnemyCombatant>(FindObjectsInactive.Include);
            cameraRig = UnityEngine.Object.FindFirstObjectByType<CameraRigController>(FindObjectsInactive.Include);
            inputInteractor = UnityEngine.Object.FindFirstObjectByType<CheckpointInputInteractor>(FindObjectsInactive.Include);

            door = UnityEngine.Object.FindFirstObjectByType<LockableDoorController>(FindObjectsInactive.Include);
            npcVisualRig = UnityEngine.Object.FindFirstObjectByType<NpcVisualRig>(FindObjectsInactive.Include);
            combatVisualRig = UnityEngine.Object.FindFirstObjectByType<CombatVisualRig>(FindObjectsInactive.Include);
            zoneLighting = UnityEngine.Object.FindFirstObjectByType<ZoneLightingController>(FindObjectsInactive.Include);
            shelfItems = UnityEngine.Object.FindObjectsByType<CheckpointShelfItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            hud = UnityEngine.Object.FindFirstObjectByType<MindGameHUDController>(FindObjectsInactive.Include);
            logPanel = UnityEngine.Object.FindFirstObjectByType<MindReadLogPanel>(FindObjectsInactive.Include);
            lureModal = UnityEngine.Object.FindFirstObjectByType<LureBaitModalView>(FindObjectsInactive.Include);
            combatHud = UnityEngine.Object.FindFirstObjectByType<CombatHUDView>(FindObjectsInactive.Include);
            endOverlay = UnityEngine.Object.FindFirstObjectByType<EndStateOverlayView>(FindObjectsInactive.Include);
            audioService = UnityEngine.Object.FindFirstObjectByType<PlaceholderAudioService>(FindObjectsInactive.Include);

            Assert.IsNotNull(session, "GameSessionController missing from MindGame.unity");
            Assert.IsNotNull(npcActor, "NpcActorController missing from MindGame.unity");
            Assert.IsNotNull(combat, "BackroomCombatController missing from MindGame.unity");
            Assert.IsNotNull(playerCombatant, "PlayerCombatant missing from MindGame.unity");
            Assert.IsNotNull(enemyCombatant, "EnemyCombatant missing from MindGame.unity");
            Assert.IsNotNull(cameraRig, "CameraRigController missing from MindGame.unity");
            Assert.IsNotNull(inputInteractor, "CheckpointInputInteractor missing from MindGame.unity");
            Assert.IsNotNull(door, "LockableDoorController missing from MindGame.unity");
            Assert.IsNotNull(npcVisualRig, "NpcVisualRig missing from MindGame.unity");
            Assert.IsNotNull(combatVisualRig, "CombatVisualRig missing from MindGame.unity");
            Assert.IsNotNull(zoneLighting, "ZoneLightingController missing from MindGame.unity");
            Assert.AreEqual(3, shelfItems.Length, "Expected 3 CheckpointShelfItem instances in MindGame.unity");
            Assert.IsNotNull(hud, "MindGameHUDController missing from MindGame.unity");
            Assert.IsNotNull(logPanel, "MindReadLogPanel missing from MindGame.unity");
            Assert.IsNotNull(lureModal, "LureBaitModalView missing from MindGame.unity");
            Assert.IsNotNull(combatHud, "CombatHUDView missing from MindGame.unity");
            Assert.IsNotNull(endOverlay, "EndStateOverlayView missing from MindGame.unity");
            Assert.IsNotNull(audioService, "PlaceholderAudioService missing from MindGame.unity");
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                capturedConsoleErrors.Add($"[{type}] {condition}\n{stackTrace}");
            }
        }
    }
}
