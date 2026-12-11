using System.Collections.Generic;
using MindGame.Core;
using MindGame.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace MindGame.Tests.EditMode
{
    public sealed class CoreRulesEditModeTests
    {
        private readonly List<Object> createdObjects = new List<Object>();
        private TestRig rig;

        [SetUp]
        public void SetUp()
        {
            ServiceRegistry.ClearAll();
            GameEvents.ClearAllListeners();
            rig = CreateRig(useQueueConfig: true);
        }

        [TearDown]
        public void TearDown()
        {
            ServiceRegistry.ClearAll();
            GameEvents.ClearAllListeners();

            for (int i = createdObjects.Count - 1; i >= 0; i--)
            {
                if (createdObjects[i] != null)
                {
                    Object.DestroyImmediate(createdObjects[i]);
                }
            }

            createdObjects.Clear();
            rig = null;
        }

        [Test]
        public void DefaultSampleNpcFactory_AndUnassignedQueueFallback_MatchGddSpec()
        {
            NpcProfileData ivan = DefaultSampleNpcFactory.CreateCivilianIvan();
            NpcProfileData viktor = DefaultSampleNpcFactory.CreateSpyViktor();

            Assert.AreEqual("npc_civilian_ivan", ivan.npcId);
            Assert.AreEqual(NpcRole.Civilian, ivan.role);
            Assert.AreEqual(ShelfItemType.Coffee, ivan.cravingItem);
            Assert.AreEqual(10, ivan.initialSuspicion);
            Assert.AreEqual(15, ivan.initialTrust);
            Assert.AreEqual(75, ivan.maxHp);
            Assert.AreEqual(AttackSide.Left, ivan.primaryAttackSide);
            Assert.IsTrue(ivan.lureBaits[0].isCorrectMatch);

            Assert.AreEqual("npc_spy_viktor", viktor.npcId);
            Assert.AreEqual(NpcRole.Spy, viktor.role);
            Assert.AreEqual(ShelfItemType.Cigarette, viktor.cravingItem);
            Assert.AreEqual(20, viktor.initialSuspicion);
            Assert.AreEqual(10, viktor.initialTrust);
            Assert.AreEqual(100, viktor.maxHp);
            Assert.AreEqual(AttackSide.Right, viktor.primaryAttackSide);
            Assert.IsTrue(viktor.lureBaits[1].isCorrectMatch);

            // Verify GameSessionController falls back cleanly when NpcQueueConfigSO is unassigned
            ServiceRegistry.ClearAll();
            GameEvents.ClearAllListeners();
            TestRig fallbackRig = CreateRig(useQueueConfig: false);
            fallbackRig.Session.RestartGameInternal(snapFirstNpcToDesk: true);

            Assert.AreEqual(GamePhase.CheckpointInvestigation, fallbackRig.Session.CurrentPhase);
            Assert.AreEqual(2, fallbackRig.Session.QueueCount);
            Assert.IsNotNull(fallbackRig.Session.ActiveNpc);
            Assert.AreEqual("npc_civilian_ivan", fallbackRig.Session.ActiveNpc.Profile.npcId);
        }

        [Test]
        public void Steal_LookingAtPlayer_FailsWithTierPenalties_AndLookingAwayEnforcesTierGating()
        {
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);

            // Start on Ivan: Suspicion=10, Trust=15, Attention=LookingAtPlayer
            Assert.AreEqual(AttentionState.LookingAtPlayer, rig.Npc.Attention);

            // Caught on Tier 1 (+25 -> 35)
            StealAttemptOutcome t1Caught = rig.Session.AttemptSteal(MindReadTier.Tier1Surface);
            Assert.AreEqual(StealAttemptOutcome.FailedCaughtLooking, t1Caught);
            Assert.AreEqual(35, rig.Npc.Suspicion);

            // Caught on Tier 2 (+30 -> 65)
            StealAttemptOutcome t2Caught = rig.Session.AttemptSteal(MindReadTier.Tier2Personal);
            Assert.AreEqual(StealAttemptOutcome.FailedCaughtLooking, t2Caught);
            Assert.AreEqual(65, rig.Npc.Suspicion);

            // Switch to LookingAway: Tier 2 and Tier 3 remain locked at Trust=15
            rig.Npc.SetAttentionState(AttentionState.LookingAway, 3.0f);
            Assert.AreEqual(StealAttemptOutcome.LockedNeedTrustOrDistraction, rig.Session.AttemptSteal(MindReadTier.Tier2Personal));
            Assert.AreEqual(StealAttemptOutcome.LockedNeedTrustOrDistraction, rig.Session.AttemptSteal(MindReadTier.Tier3Core));

            // Tier 1 succeeds when LookingAway and emits MindReadLogEntry
            MindReadLogEntry? capturedEntry = null;
            GameEvents.OnMindReadLogAdded += entry => capturedEntry = entry;

            StealAttemptOutcome t1Success = rig.Session.AttemptSteal(MindReadTier.Tier1Surface);
            Assert.AreEqual(StealAttemptOutcome.Success, t1Success);
            Assert.IsTrue(rig.Npc.IsTierStolen(MindReadTier.Tier1Surface));
            Assert.IsTrue(capturedEntry.HasValue);
            Assert.AreEqual(MindReadTier.Tier1Surface, capturedEntry.Value.tier);
            Assert.AreEqual("Frostbitten Thermos Lid", capturedEntry.Value.itemName);

            // Repeating Tier 1 returns AlreadyStolen
            Assert.AreEqual(StealAttemptOutcome.AlreadyStolen, rig.Session.AttemptSteal(MindReadTier.Tier1Surface));

            // Caught on Tier 3 (+35 -> 100) triggers SuspicionMaxed Lose
            rig.Npc.SetAttentionState(AttentionState.LookingAtPlayer, 4.0f);
            GameEndReason endedReason = GameEndReason.None;
            bool endedWon = true;
            GameEvents.OnGameEnded += (won, reason, _) =>
            {
                endedWon = won;
                endedReason = reason;
            };

            StealAttemptOutcome t3Caught = rig.Session.AttemptSteal(MindReadTier.Tier3Core);
            Assert.AreEqual(StealAttemptOutcome.FailedCaughtLooking, t3Caught);
            Assert.AreEqual(100, rig.Npc.Suspicion);
            Assert.IsFalse(endedWon);
            Assert.AreEqual(GameEndReason.SuspicionMaxed, endedReason);
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);
        }

        [Test]
        public void ShelfManipulation_CravingMatchDistractsAndEnablesTier3Buff_WrongItemSpikesSuspicion()
        {
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);

            // Wrong item for Ivan (wants Coffee) via shelf interactable click -> Cigarette adds +10 Suspicion (10 -> 20)
            rig.InputInteractor.ProcessShelfInteractableHit(rig.ShelfCigarette);
            Assert.AreEqual(ShelfItemType.Cigarette, rig.Session.HeldShelfItem);
            Assert.IsTrue(rig.ShelfCigarette.Selected);

            rig.Session.GiveHeldItemToActiveNpc();
            Assert.AreEqual(ShelfItemType.None, rig.Session.HeldShelfItem);
            Assert.IsFalse(rig.ShelfCigarette.Selected);
            Assert.AreEqual(20, rig.Npc.Suspicion);
            Assert.AreEqual(15, rig.Npc.Trust);
            Assert.AreNotEqual(AttentionState.Distracted, rig.Npc.Attention);

            // Matching craving (Coffee) -> Suspicion -20 (20 -> 0), Trust +35 (15 -> 50), Distracted 7.0s
            rig.Session.SelectShelfItem(ShelfItemType.Coffee);
            rig.Session.GiveHeldItemToActiveNpc();
            Assert.AreEqual(0, rig.Npc.Suspicion);
            Assert.AreEqual(50, rig.Npc.Trust);
            Assert.AreEqual(AttentionState.Distracted, rig.Npc.Attention);
            Assert.AreEqual(7.0f, rig.Npc.DistractedTimeRemaining, 0.01f);

            // Distracted + Trust=50 (>= 40) unlocks both Tier 2 and Tier 3
            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptSteal(MindReadTier.Tier2Personal));
            Assert.IsFalse(rig.Npc.HasTier3CombatBuff);

            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptSteal(MindReadTier.Tier3Core));
            Assert.IsTrue(rig.Npc.HasTier3CombatBuff);

            // Distracted timer expires back to LookingAtPlayer after 7.0s
            rig.Npc.Tick(7.1f);
            Assert.AreEqual(AttentionState.LookingAtPlayer, rig.Npc.Attention);
        }

        [Test]
        public void ApproveCivilian_AdvancesQueueToViktor_ApproveSpyTriggersLose()
        {
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);
            Assert.AreEqual("npc_civilian_ivan", rig.Session.ActiveNpc.Profile.npcId);

            rig.Session.ApproveCurrentNpc();
            Assert.AreEqual(1, rig.Session.CiviliansApprovedCount);
            Assert.IsTrue(rig.Npc.IsExiting);

            // Tick NPC smoothly to Exit marker (6m/s over 6m -> ~1.2s)
            for (int i = 0; i < 30; i++)
            {
                rig.Npc.Tick(0.1f);
            }

            Assert.IsFalse(rig.Npc.IsExiting);
            Assert.AreEqual("npc_spy_viktor", rig.Session.ActiveNpc.Profile.npcId);
            Assert.AreEqual(GamePhase.CheckpointInvestigation, rig.Session.CurrentPhase);

            // Approving Spy Viktor causes immediate SpyAllowedToPass Lose
            GameEndReason reason = GameEndReason.None;
            bool won = true;
            GameEvents.OnGameEnded += (w, r, _) =>
            {
                won = w;
                reason = r;
            };

            rig.Session.ApproveCurrentNpc();
            Assert.IsFalse(won);
            Assert.AreEqual(GameEndReason.SpyAllowedToPass, reason);
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);
        }

        [Test]
        public void LureMatch_RelocatesToBackroomAndLocksDoor_WrongBaitSpikesSuspicionTo100Lose()
        {
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);

            // Advance past Ivan to Viktor
            rig.Session.ApproveCurrentNpc();
            for (int i = 0; i < 30; i++)
            {
                rig.Npc.Tick(0.1f);
            }

            Assert.AreEqual("npc_spy_viktor", rig.Session.ActiveNpc.Profile.npcId);

            // Wrong bait #1: Suspicion 20 -> 50 (+30)
            rig.Session.RequestLureMenu();
            Assert.AreEqual(GamePhase.LureSelection, rig.Session.CurrentPhase);
            rig.Session.SelectLureBait(0);
            Assert.AreEqual(50, rig.Npc.Suspicion);
            Assert.AreEqual(GamePhase.CheckpointInvestigation, rig.Session.CurrentPhase);

            // Cancel lure menu works cleanly
            rig.Session.RequestLureMenu();
            Assert.AreEqual(GamePhase.LureSelection, rig.Session.CurrentPhase);
            rig.Session.CancelLureMenu();
            Assert.AreEqual(GamePhase.CheckpointInvestigation, rig.Session.CurrentPhase);

            // Matching bait (index 1 for Viktor) transitions to BackroomCombat, cycles door open->locked, transitions camera
            rig.Session.RequestLureMenu();
            rig.Session.SelectLureBait(1);

            Assert.AreEqual(GameZone.Backroom, rig.Session.CurrentZone);
            Assert.AreEqual(GamePhase.BackroomCombat, rig.Session.CurrentPhase);
            Assert.IsTrue(rig.Combat.IsCombatActive);
            Assert.IsFalse(rig.Door.IsOpen);
            Assert.IsTrue(rig.Door.IsLocked);
            Assert.GreaterOrEqual(rig.Door.SetStateHistory.Count, 2);
            Assert.AreEqual((true, false), rig.Door.SetStateHistory[rig.Door.SetStateHistory.Count - 2]);
            Assert.AreEqual((false, true), rig.Door.SetStateHistory[rig.Door.SetStateHistory.Count - 1]);
            Assert.AreEqual(GameZone.Backroom, rig.CameraRig.LastTransitionZone);

            // Restart and verify Wrong Bait x3 -> Suspicion 100 Lose
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);
            GameEndReason loseReason = GameEndReason.None;
            GameEvents.OnGameEnded += (_, r, __) => loseReason = r;

            // Ivan initial suspicion = 10; 3 wrong baits (+30 each) -> 100
            rig.Session.SelectLureBait(1); // 40
            rig.Session.SelectLureBait(2); // 70
            Assert.AreEqual(GamePhase.CheckpointInvestigation, rig.Session.CurrentPhase);
            rig.Session.SelectLureBait(1); // 100 -> Lose

            Assert.AreEqual(100, rig.Npc.Suspicion);
            Assert.AreEqual(GameEndReason.SuspicionMaxed, loseReason);
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);
        }

        [Test]
        public void PublicCombatViolation_InCheckpoint_TriggersLose()
        {
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);

            GameEndReason loseReason = GameEndReason.None;
            bool won = true;
            GameEvents.OnGameEnded += (w, r, _) =>
            {
                won = w;
                loseReason = r;
            };

            rig.InputInteractor.ProcessAttackInputInCurrentZone(CombatActionType.LightAttack);

            Assert.IsFalse(won);
            Assert.AreEqual(GameEndReason.PublicCombatViolation, loseReason);
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);
        }

        [Test]
        public void BackroomCombat_Tier3Buff_ExtendsTelegraph_BoostsVisual_AndDoublesFirstHitOnly()
        {
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);

            // Approve Ivan -> Viktor
            rig.Session.ApproveCurrentNpc();
            for (int i = 0; i < 30; i++)
            {
                rig.Npc.Tick(0.1f);
            }

            // Give Viktor Cigarette -> Trust 45, Distracted -> Steal Tier 3 for combat buff
            rig.Session.GiveShelfItemDirectly(ShelfItemType.Cigarette);
            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptSteal(MindReadTier.Tier3Core));
            Assert.IsTrue(rig.Npc.HasTier3CombatBuff);

            // Lure Viktor to Backroom
            rig.Session.SelectLureBait(1);
            Assert.IsTrue(rig.Combat.IsCombatActive);

            // Step combat until Viktor enters Telegraphing
            for (int i = 0; i < 60 && rig.Enemy.CurrentState == EnemyCombatState.Approaching; i++)
            {
                rig.Combat.TickCombat(0.05f);
            }

            Assert.AreEqual(EnemyCombatState.Telegraphing, rig.Enemy.CurrentState);
            // Base 0.55 + Tier 3 bonus 0.45 = 1.00s
            Assert.AreEqual(1.00f, rig.Enemy.CurrentTelegraphDuration, 0.001f);
            Assert.IsTrue(rig.CombatVisual.LastTelegraphActive);
            Assert.IsTrue(rig.CombatVisual.LastTelegraphBoosted);
            Assert.AreEqual(AttackSide.Right, rig.CombatVisual.LastTelegraphSide);

            // First landed Light Attack deals 2.0x (16 * 2 = 32 -> Viktor HP 100 -> 68)
            rig.Combat.SubmitPlayerAction(CombatActionType.LightAttack);
            for (int i = 0; i < 25 && rig.Player.CurrentAttackPhase != PlayerCombatant.AttackPhase.Idle; i++)
            {
                rig.Combat.TickCombat(0.03f);
            }

            Assert.AreEqual(PlayerCombatant.AttackPhase.Idle, rig.Player.CurrentAttackPhase);
            Assert.AreEqual(68, rig.Enemy.CurrentHp);
            Assert.IsFalse(rig.Combat.GetSnapshot().firstHitBonusAvailable);

            // Second Light Attack deals normal 1.0x (16 -> Viktor HP 68 -> 52)
            rig.Combat.SubmitPlayerAction(CombatActionType.LightAttack);
            for (int i = 0; i < 25 && rig.Player.CurrentAttackPhase != PlayerCombatant.AttackPhase.Idle; i++)
            {
                rig.Combat.TickCombat(0.03f);
            }

            Assert.AreEqual(PlayerCombatant.AttackPhase.Idle, rig.Player.CurrentAttackPhase);
            Assert.AreEqual(52, rig.Enemy.CurrentHp);
        }

        [Test]
        public void BackroomCombat_ParryStaggersAndBoostsDamage_BlockReducesDamage()
        {
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);

            // Approve Ivan -> Lure Viktor WITHOUT Tier 3 Buff
            rig.Session.ApproveCurrentNpc();
            for (int i = 0; i < 30; i++)
            {
                rig.Npc.Tick(0.1f);
            }

            rig.Session.SelectLureBait(1);
            rig.Enemy.SetForcedHeavyOverride(false); // Light strike = 14 dmg

            // Approach until Telegraphing (base duration 0.55s)
            for (int i = 0; i < 60 && rig.Enemy.CurrentState == EnemyCombatState.Approaching; i++)
            {
                rig.Combat.TickCombat(0.05f);
            }

            Assert.AreEqual(EnemyCombatState.Telegraphing, rig.Enemy.CurrentState);
            Assert.AreEqual(0.55f, rig.Enemy.CurrentTelegraphDuration, 0.001f);

            // Advance telegraph close to impact (0.45s elapsed, 0.10s left)
            rig.Combat.TickCombat(0.45f);
            Assert.AreEqual(EnemyCombatState.Telegraphing, rig.Enemy.CurrentState);

            // Press Parry inside 0.28s window before strike hits
            rig.Combat.SubmitPlayerAction(CombatActionType.ParryOrBlock);
            rig.Combat.TickCombat(0.12f); // Triggers ActiveStrike -> Parry!

            Assert.AreEqual(100, rig.Player.CurrentHp); // 0 damage taken
            Assert.AreEqual(EnemyCombatState.Staggered, rig.Enemy.CurrentState);

            // Attack staggered enemy: Light 16 * 1.5 = 24 dmg (100 -> 76)
            rig.Combat.SubmitPlayerAction(CombatActionType.LightAttack);
            for (int i = 0; i < 20 && rig.Player.CurrentAttackPhase != PlayerCombatant.AttackPhase.Idle; i++)
            {
                rig.Combat.TickCombat(0.03f);
            }

            Assert.AreEqual(76, rig.Enemy.CurrentHp);

            // Wait out stagger & approach until next Telegraph
            for (int i = 0; i < 80 && rig.Enemy.CurrentState != EnemyCombatState.Telegraphing; i++)
            {
                rig.Combat.TickCombat(0.05f);
            }

            Assert.AreEqual(EnemyCombatState.Telegraphing, rig.Enemy.CurrentState);

            // Hold Block EARLY (0.35s before hit so parry window 0.28s expires -> Block Hit = 0.25x of 14 -> 4 dmg)
            rig.Combat.SetPlayerBlockHeld(true);
            rig.Combat.TickCombat(0.35f);
            Assert.IsTrue(rig.Player.IsBlocking);
            Assert.IsFalse(rig.Player.IsParryWindowActive);

            // Finish telegraph into ActiveStrike
            for (int i = 0; i < 20 && rig.Player.CurrentHp == 100; i++)
            {
                rig.Combat.TickCombat(0.03f);
            }

            int expectedBlockedDamage = Mathf.Max(1, Mathf.RoundToInt(14 * 0.25f)); // 4
            Assert.AreEqual(100 - expectedBlockedDamage, rig.Player.CurrentHp);
            Assert.AreNotEqual(EnemyCombatState.Staggered, rig.Enemy.CurrentState);
        }

        [Test]
        public void BackroomCombat_KillCivilianLose_KillSpyWin_PlayerDefeatedLose_AndFullRestart()
        {
            // 1. Killing Civilian in Backroom -> KilledCivilian Lose
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);
            GameEndReason endReason = GameEndReason.None;
            bool wonFlag = false;
            GameEvents.OnGameEnded += (w, r, _) =>
            {
                wonFlag = w;
                endReason = r;
            };

            rig.Session.SelectLureBait(0); // Correct lure for Ivan (Civilian)
            Assert.AreEqual(GamePhase.BackroomCombat, rig.Session.CurrentPhase);

            // Approach enemy close enough and kill Ivan (75 HP)
            rig.Combat.SetPlayerMoveInput(Vector2.right);
            for (int i = 0; i < 30; i++)
            {
                rig.Combat.TickCombat(0.05f);
            }
            rig.Combat.SetPlayerMoveInput(Vector2.zero);

            for (int swing = 0; swing < 10 && rig.Session.CurrentPhase == GamePhase.BackroomCombat; swing++)
            {
                rig.Combat.SubmitPlayerAction(CombatActionType.HeavyAttack);
                for (int step = 0; step < 35 && rig.Session.CurrentPhase == GamePhase.BackroomCombat; step++)
                {
                    rig.Combat.TickCombat(0.03f);
                }
            }

            Assert.IsFalse(wonFlag);
            Assert.AreEqual(GameEndReason.KilledCivilian, endReason);
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);

            // 2. RestartGame restores full clean state, then Approve Ivan + Kill Viktor -> AllThreatsNeutralized Win
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);
            Assert.AreEqual(GamePhase.CheckpointInvestigation, rig.Session.CurrentPhase);
            Assert.AreEqual(GameZone.Checkpoint, rig.Session.CurrentZone);
            Assert.AreEqual(0, rig.Session.CiviliansApprovedCount);
            Assert.AreEqual(0, rig.Session.SpiesEliminatedCount);
            Assert.IsFalse(rig.Door.IsLocked);
            Assert.IsFalse(rig.Door.IsOpen);
            Assert.AreEqual(GameZone.Checkpoint, rig.CameraRig.LastSnapZone);
            Assert.IsTrue(rig.CombatVisual.ResetCalledCount > 0);
            Assert.AreEqual(100, rig.Player.MaxHp);

            endReason = GameEndReason.None;
            wonFlag = false;

            rig.Session.ApproveCurrentNpc();
            for (int i = 0; i < 30; i++)
            {
                rig.Npc.Tick(0.1f);
            }

            rig.Session.SelectLureBait(1); // Correct lure for Viktor
            rig.Combat.SetPlayerMoveInput(Vector2.right);
            for (int i = 0; i < 30; i++)
            {
                rig.Combat.TickCombat(0.05f);
            }
            rig.Combat.SetPlayerMoveInput(Vector2.zero);

            for (int swing = 0; swing < 10 && rig.Session.CurrentPhase == GamePhase.BackroomCombat; swing++)
            {
                rig.Combat.SubmitPlayerAction(CombatActionType.HeavyAttack);
                for (int step = 0; step < 35 && rig.Session.CurrentPhase == GamePhase.BackroomCombat; step++)
                {
                    rig.Combat.TickCombat(0.03f);
                }
            }

            Assert.IsTrue(wonFlag);
            Assert.AreEqual(GameEndReason.AllThreatsNeutralized, endReason);
            Assert.AreEqual(GamePhase.GameOverWin, rig.Session.CurrentPhase);
            Assert.AreEqual(1, rig.Session.CiviliansApprovedCount);
            Assert.AreEqual(1, rig.Session.SpiesEliminatedCount);

            // 3. Player HP reaching 0 -> PlayerDefeated Lose
            rig.Session.RestartGameInternal(snapFirstNpcToDesk: true);
            endReason = GameEndReason.None;
            wonFlag = true;

            rig.Session.ApproveCurrentNpc();
            for (int i = 0; i < 30; i++)
            {
                rig.Npc.Tick(0.1f);
            }

            rig.Session.SelectLureBait(1);
            rig.Enemy.SetForcedHeavyOverride(true); // 26 dmg per strike -> 4 hits kill 100 HP

            for (int step = 0; step < 400 && rig.Session.CurrentPhase == GamePhase.BackroomCombat; step++)
            {
                rig.Combat.TickCombat(0.05f);
            }

            Assert.IsFalse(wonFlag);
            Assert.AreEqual(GameEndReason.PlayerDefeated, endReason);
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);
            Assert.AreEqual(0, rig.Player.CurrentHp);
        }

        [Test]
        public void CameraRigController_SnapsTransitionsAndShakes_WithoutErrors()
        {
            GameObject camObj = TrackGameObject(new GameObject("TestMainCamera"));
            Camera cam = camObj.AddComponent<Camera>();
            CameraRigController cameraController = camObj.AddComponent<CameraRigController>();

            GameObject cpAnchor = TrackGameObject(new GameObject("CheckpointAnchor"));
            cpAnchor.transform.SetPositionAndRotation(new Vector3(0f, 2.15f, -3.55f), Quaternion.Euler(14f, 0f, 0f));

            GameObject brAnchor = TrackGameObject(new GameObject("BackroomAnchor"));
            brAnchor.transform.SetPositionAndRotation(new Vector3(13f, 5.20f, -6.20f), Quaternion.Euler(36f, 0f, 0f));

            cameraController.ConfigureReferences(cam, cpAnchor.transform, brAnchor.transform, 50f, 48f);
            cameraController.SnapToZone(GameZone.Checkpoint);

            Assert.AreEqual(cpAnchor.transform.position, camObj.transform.position);
            Assert.AreEqual(50f, cam.fieldOfView, 0.01f);

            cameraController.TransitionToZone(GameZone.Backroom);
            cameraController.TriggerShake(0.2f, 0.25f);
            for (int i = 0; i < 60; i++)
            {
                cameraController.TickCamera(0.05f);
            }

            Assert.Less(Vector3.Distance(camObj.transform.position, brAnchor.transform.position), 0.05f);
            Assert.AreEqual(48f, cam.fieldOfView, 0.1f);
        }

        private TestRig CreateRig(bool useQueueConfig)
        {
            GameObject root = TrackGameObject(new GameObject("MindGame_EditModeTestRig"));

            Transform spawnMarker = CreateMarker(root.transform, "NpcSpawnMarker", new Vector3(-6f, 0f, 1.65f));
            Transform deskMarker = CreateMarker(root.transform, "NpcDeskMarker", new Vector3(0f, 0f, 1.35f));
            Transform exitMarker = CreateMarker(root.transform, "NpcExitMarker", new Vector3(6f, 0f, 1.65f));
            Transform playerSpawn = CreateMarker(root.transform, "BackroomPlayerSpawn", new Vector3(10.5f, 0f, 0f));
            Transform enemySpawn = CreateMarker(root.transform, "BackroomEnemySpawn", new Vector3(14.5f, 0f, 0f));

            MockNpcVisualController npcVisual = root.AddComponent<MockNpcVisualController>();
            MockDoorController door = root.AddComponent<MockDoorController>();
            MockCombatVisualController combatVisual = root.AddComponent<MockCombatVisualController>();
            MockCameraRigController cameraRig = root.AddComponent<MockCameraRigController>();
            MockAudioService audio = root.AddComponent<MockAudioService>();
            ServiceRegistry.Register<IAudioService>(audio);

            MockShelfInteractable shelfCoffee = CreateShelfMock(root.transform, ShelfItemType.Coffee);
            MockShelfInteractable shelfCigarette = CreateShelfMock(root.transform, ShelfItemType.Cigarette);
            MockShelfInteractable shelfNewspaper = CreateShelfMock(root.transform, ShelfItemType.Newspaper);

            GameObject npcObj = TrackGameObject(new GameObject("NpcActor"));
            npcObj.transform.SetParent(root.transform);
            NpcActorController npcActor = npcObj.AddComponent<NpcActorController>();
            npcActor.ConfigureReferences(spawnMarker, deskMarker, exitMarker, npcVisual);

            GameObject playerObj = TrackGameObject(new GameObject("PlayerCombatant"));
            playerObj.transform.SetParent(root.transform);
            CapsuleCollider playerCol = playerObj.AddComponent<CapsuleCollider>();
            PlayerCombatant playerCombatant = playerObj.AddComponent<PlayerCombatant>();
            playerCombatant.ConfigureReferences(playerCol);

            GameObject enemyObj = TrackGameObject(new GameObject("EnemyCombatant"));
            enemyObj.transform.SetParent(root.transform);
            CapsuleCollider enemyCol = enemyObj.AddComponent<CapsuleCollider>();
            EnemyCombatant enemyCombatant = enemyObj.AddComponent<EnemyCombatant>();
            enemyCombatant.ConfigureReferences(enemyCol);

            GameSessionController session = root.AddComponent<GameSessionController>();
            StealMindReadController steal = root.AddComponent<StealMindReadController>();
            ManipulationController manipulation = root.AddComponent<ManipulationController>();
            DecisionLureController decisionLure = root.AddComponent<DecisionLureController>();
            BackroomCombatController combat = root.AddComponent<BackroomCombatController>();
            CheckpointInputInteractor inputInteractor = root.AddComponent<CheckpointInputInteractor>();

            NpcQueueConfigSO queueConfig = null;
            CombatConfigSO combatConfig = TrackScriptableObject(ScriptableObject.CreateInstance<CombatConfigSO>());
            DefaultSampleNpcFactory.ApplyDefaultCombatTuning(combatConfig);

            if (useQueueConfig)
            {
                NpcProfileSO ivanSo = TrackScriptableObject(ScriptableObject.CreateInstance<NpcProfileSO>());
                ivanSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianIvan());

                NpcProfileSO viktorSo = TrackScriptableObject(ScriptableObject.CreateInstance<NpcProfileSO>());
                viktorSo.ApplyData(DefaultSampleNpcFactory.CreateSpyViktor());

                queueConfig = TrackScriptableObject(ScriptableObject.CreateInstance<NpcQueueConfigSO>());
                DefaultSampleNpcFactory.ApplyDefaultQueueTuning(queueConfig);
                queueConfig.npcProfiles.Add(ivanSo);
                queueConfig.npcProfiles.Add(viktorSo);
            }

            steal.ConfigureReferences(session, npcActor);
            manipulation.ConfigureReferences(session, npcActor, new MonoBehaviour[]
            {
                shelfCoffee,
                shelfCigarette,
                shelfNewspaper
            });
            combat.ConfigureReferences(session, combatConfig, playerCombatant, enemyCombatant, playerSpawn, enemySpawn, combatVisual, cameraRig);
            decisionLure.ConfigureReferences(session, npcActor, combat, playerSpawn, enemySpawn, door, cameraRig);
            inputInteractor.ConfigureReferences(session, combat, null);
            session.ConfigureReferences(
                queueConfig,
                combatConfig,
                npcActor,
                steal,
                manipulation,
                decisionLure,
                combat,
                door,
                cameraRig,
                combatVisual,
                startAutomatically: false);

            return new TestRig
            {
                Session = session,
                Npc = npcActor,
                Combat = combat,
                Player = playerCombatant,
                Enemy = enemyCombatant,
                InputInteractor = inputInteractor,
                Door = door,
                CameraRig = cameraRig,
                CombatVisual = combatVisual,
                ShelfCigarette = shelfCigarette
            };
        }

        private Transform CreateMarker(Transform parent, string objectName, Vector3 position)
        {
            GameObject obj = TrackGameObject(new GameObject(objectName));
            obj.transform.SetParent(parent);
            obj.transform.position = position;
            return obj.transform;
        }

        private MockShelfInteractable CreateShelfMock(Transform parent, ShelfItemType itemType)
        {
            GameObject obj = TrackGameObject(new GameObject("Shelf_" + itemType));
            obj.transform.SetParent(parent);
            MockShelfInteractable item = obj.AddComponent<MockShelfInteractable>();
            item.ItemType = itemType;
            return item;
        }

        private GameObject TrackGameObject(GameObject obj)
        {
            createdObjects.Add(obj);
            return obj;
        }

        private T TrackScriptableObject<T>(T asset) where T : ScriptableObject
        {
            createdObjects.Add(asset);
            return asset;
        }

        private sealed class TestRig
        {
            public GameSessionController Session;
            public NpcActorController Npc;
            public BackroomCombatController Combat;
            public PlayerCombatant Player;
            public EnemyCombatant Enemy;
            public CheckpointInputInteractor InputInteractor;
            public MockDoorController Door;
            public MockCameraRigController CameraRig;
            public MockCombatVisualController CombatVisual;
            public MockShelfInteractable ShelfCigarette;
        }

        private sealed class MockNpcVisualController : MonoBehaviour, INpcVisualController
        {
            public void ApplyProfileAppearance(NpcProfileData profile) { }
            public void SetAttentionVisual(AttentionState state) { }
            public void PlayReactionFlash(bool positive) { }
        }

        private sealed class MockDoorController : MonoBehaviour, IDoorController
        {
            public readonly List<(bool open, bool locked)> SetStateHistory = new List<(bool open, bool locked)>();
            public bool IsLocked { get; private set; }
            public bool IsOpen { get; private set; }

            public void SetDoorState(bool open, bool locked)
            {
                IsOpen = open;
                IsLocked = locked;
                SetStateHistory.Add((open, locked));
            }
        }

        private sealed class MockCombatVisualController : MonoBehaviour, ICombatVisualController
        {
            public bool LastTelegraphActive { get; private set; }
            public AttackSide LastTelegraphSide { get; private set; }
            public bool LastTelegraphBoosted { get; private set; }
            public int ResetCalledCount { get; private set; }

            public void ConfigureEnemyAppearance(NpcProfileData profile) { }
            public void UpdateCombatants(Vector3 playerPos, Vector3 playerForward, Vector3 enemyPos, Vector3 enemyForward, bool playerBlocking, CombatActionType playerAction) { }

            public void SetEnemyTelegraph(bool active, AttackSide side, bool boostedByMindRead, float progress, bool isHeavy)
            {
                LastTelegraphActive = active;
                LastTelegraphSide = side;
                LastTelegraphBoosted = boostedByMindRead;
            }

            public void TriggerHitFeedback(bool targetIsEnemy, bool wasParryOrStagger) { }

            public void ResetVisuals()
            {
                ResetCalledCount++;
                LastTelegraphActive = false;
                LastTelegraphBoosted = false;
            }
        }

        private sealed class MockCameraRigController : MonoBehaviour, ICameraRigController
        {
            public GameZone LastSnapZone { get; private set; } = GameZone.Checkpoint;
            public GameZone LastTransitionZone { get; private set; } = GameZone.Checkpoint;

            public void SnapToZone(GameZone zone)
            {
                LastSnapZone = zone;
                LastTransitionZone = zone;
            }

            public void TransitionToZone(GameZone zone)
            {
                LastTransitionZone = zone;
            }

            public void TriggerShake(float intensity, float duration) { }
        }

        private sealed class MockAudioService : MonoBehaviour, IAudioService
        {
            public void PlayCue(AudioCueType cue) { }
        }

        private sealed class MockShelfInteractable : MonoBehaviour, IShelfInteractable
        {
            public ShelfItemType ItemType { get; set; }
            public bool Selected { get; private set; }

            public void SetSelected(bool selected)
            {
                Selected = selected;
            }
        }
    }
}
