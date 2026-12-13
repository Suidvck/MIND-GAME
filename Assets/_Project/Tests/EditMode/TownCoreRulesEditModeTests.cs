using System.Collections.Generic;
using MindGame.Core;
using MindGame.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace MindGame.Tests.EditMode
{
    public sealed class TownCoreRulesEditModeTests
    {
        private readonly List<Object> createdObjects = new List<Object>();
        private readonly List<Collider> disabledSceneColliders = new List<Collider>();
        private TownTestRig rig;

        [SetUp]
        public void SetUp()
        {
            ServiceRegistry.ClearAll();
            GameEvents.ClearAllListeners();
            rig = CreateRig(useTownConfig: true);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < disabledSceneColliders.Count; i++)
            {
                if (disabledSceneColliders[i] != null) disabledSceneColliders[i].enabled = true;
            }
            disabledSceneColliders.Clear();
            Physics.SyncTransforms();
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
        public void TownConfig_DefaultTownFallback_LoadsAllSixResidentsWithGddCoordinates()
        {
            ServiceRegistry.ClearAll();
            GameEvents.ClearAllListeners();
            TownTestRig fallbackRig = CreateRig(useTownConfig: false);
            fallbackRig.Session.RestartGame();

            Assert.AreEqual(GamePhase.TownExploration, fallbackRig.Session.CurrentPhase);
            Assert.AreEqual(GameZone.TownDistrict, fallbackRig.Session.CurrentZone);
            Assert.AreEqual(6, fallbackRig.Session.TownNpcs.Count);
            Assert.AreEqual(1, fallbackRig.Session.TotalSpiesCount);
            Assert.AreEqual(0, fallbackRig.Session.SpiesEliminatedCount);
            Assert.IsFalse(fallbackRig.Door.IsOpen);
            Assert.IsTrue(fallbackRig.Door.IsLocked);
            Assert.Less(Vector3.Distance(fallbackRig.Player.WorldPosition, new Vector3(0f, 0f, -11.5f)), 0.05f);

            ITownNpcController ivan = fallbackRig.Session.GetNpcById("npc_civilian_ivan");
            ITownNpcController nadia = fallbackRig.Session.GetNpcById("npc_civilian_nadia");
            ITownNpcController viktor = fallbackRig.Session.GetNpcById("npc_spy_viktor");
            ITownNpcController boris = fallbackRig.Session.GetNpcById("npc_civilian_boris");
            ITownNpcController elena = fallbackRig.Session.GetNpcById("npc_civilian_elena");
            ITownNpcController dmitri = fallbackRig.Session.GetNpcById("npc_civilian_dmitri");

            Assert.IsNotNull(ivan);
            Assert.IsNotNull(nadia);
            Assert.IsNotNull(viktor);
            Assert.IsNotNull(boris);
            Assert.IsNotNull(elena);
            Assert.IsNotNull(dmitri);

            Assert.Less(Vector3.Distance(ivan.WorldPosition, new Vector3(-7.2f, 0f, 1.2f)), 0.05f);
            Assert.Less(Vector3.Distance(nadia.WorldPosition, new Vector3(1.8f, 0f, 8.2f)), 0.05f);
            Assert.Less(Vector3.Distance(viktor.WorldPosition, new Vector3(5.8f, 0f, 0.5f)), 0.05f);
            Assert.Less(Vector3.Distance(boris.WorldPosition, new Vector3(4.5f, 0f, -8.5f)), 0.05f);
            Assert.Less(Vector3.Distance(elena.WorldPosition, new Vector3(8.6f, 0f, 7.4f)), 0.05f);
            Assert.Less(Vector3.Distance(dmitri.WorldPosition, new Vector3(-4.8f, 0f, -7.8f)), 0.05f);

            Assert.AreEqual(NpcRole.Spy, viktor.Profile.role);
            Assert.AreEqual(NpcRole.Civilian, elena.Profile.role);
            Assert.AreEqual(ShelfItemType.Coffee, boris.Profile.cravingItem);
            Assert.AreEqual(ShelfItemType.Newspaper, elena.Profile.cravingItem);
            Assert.AreEqual(ShelfItemType.Cigarette, dmitri.Profile.cravingItem);
        }

        [Test]
        public void TownPlayer_CameraRelativeMovement_CrouchToggleEventAndObstacleBoundaryClamping()
        {
            rig.Session.RestartGame();
            DisableSceneCollidersExcept(rig.Player.transform);
            rig.Player.TeleportTo(new Vector3(-4f, 0f, -6.5f), 0f);

            List<bool> crouchEvents = new List<bool>();
            GameEvents.OnPlayerCrouchChanged += state => crouchEvents.Add(state);

            // Yaw 0: forward input moves along +Z at walk speed 4.6 m/s
            rig.Camera.SetYawPitch(0f, 22f);
            rig.Player.TickMovement(Vector2.up, sprintHeld: false, deltaTime: 0.5f);
            Assert.AreEqual(4.6f, rig.Player.CurrentSpeed, 0.01f);
            Assert.AreEqual(-4.0f, rig.Player.WorldPosition.x, 0.05f);
            Assert.AreEqual(-4.2f, rig.Player.WorldPosition.z, 0.05f);

            // Yaw 90: forward input moves along +X at sprint speed 6.4 m/s
            rig.Camera.SetYawPitch(90f, 22f);
            rig.Player.TickMovement(Vector2.up, sprintHeld: true, deltaTime: 0.5f);
            Assert.AreEqual(6.4f, rig.Player.CurrentSpeed, 0.01f);
            Assert.IsTrue(rig.Player.IsSprinting);
            Assert.AreEqual(-0.8f, rig.Player.WorldPosition.x, 0.05f);

            // Crouch toggle slows to 2.4 m/s, reduces vision multiplier to 0.68, and emits OnPlayerCrouchChanged
            rig.Player.SetCrouching(true);
            Assert.IsTrue(rig.Player.IsCrouching);
            Assert.AreEqual(0.68f, rig.Player.VisionRangeMultiplier, 0.001f);
            Assert.AreEqual(new[] { true }, crouchEvents.ToArray());

            rig.Player.TickMovement(Vector2.up, sprintHeld: true, deltaTime: 0.5f);
            Assert.AreEqual(2.4f, rig.Player.CurrentSpeed, 0.01f);
            Assert.IsFalse(rig.Player.IsSprinting);

            rig.Player.SetCrouching(false);
            Assert.AreEqual(new[] { true, false }, crouchEvents.ToArray());

            // Boundary clamping while Iron Gate is locked (X <= 12.5, Z in [-13.5, 13.5])
            rig.Player.TeleportTo(new Vector3(12.2f, 0f, 0f), 90f);
            rig.Camera.SetYawPitch(0f, 22f);
            rig.Player.TickMovement(Vector2.right, sprintHeld: true, deltaTime: 1.0f);
            Assert.LessOrEqual(rig.Player.WorldPosition.x, 12.501f);

            // Unlock gate -> expands X up to 24.2
            rig.Player.SetAlleyGateUnlocked(true);
            rig.Player.TickMovement(Vector2.right, sprintHeld: true, deltaTime: 1.0f);
            Assert.Greater(rig.Player.WorldPosition.x, 14.0f);
            rig.Player.TeleportTo(new Vector3(30f, 0f, 0f), 90f);
            Assert.AreEqual(24.2f, rig.Player.WorldPosition.x, 0.01f);

            // Central Fountain (0, 0) r=2.2m push-out
            rig.Player.SetAlleyGateUnlocked(false);
            rig.Player.TeleportTo(new Vector3(0.8f, 0f, 0f), 0f);
            float distFromFountain = new Vector2(rig.Player.WorldPosition.x, rig.Player.WorldPosition.z).magnitude;
            Assert.GreaterOrEqual(distFromFountain, 2.19f);

            // West Cafe Counter (-10.5, 0.5) push-out
            rig.Player.TeleportTo(new Vector3(-10.5f, 0f, 0.5f), 0f);
            bool outsideCafeCounter =
                rig.Player.WorldPosition.x <= -11.61f ||
                rig.Player.WorldPosition.x >= -9.39f ||
                rig.Player.WorldPosition.z <= -1.71f ||
                rig.Player.WorldPosition.z >= 2.71f;
            Assert.IsTrue(outsideCafeCounter);
        }

        [Test]
        public void TownPlayer_MovementSweep_StopsAtRealSceneCollider()
        {
            rig.Session.RestartGame();
            DisableSceneCollidersExcept(rig.Player.transform);
            rig.Player.TeleportTo(new Vector3(0f, 0f, -11.5f), 0f);
            rig.Camera.SetYawPitch(0f, 22f);
            GameObject wall = new GameObject("TestCollisionWall");
            createdObjects.Add(wall);
            wall.transform.position = new Vector3(0f, 1f, -9.5f);
            BoxCollider wallCollider = wall.AddComponent<BoxCollider>();
            wallCollider.size = new Vector3(3f, 2f, 0.5f);
            Physics.SyncTransforms();

            rig.Player.TickMovement(Vector2.up, sprintHeld: true, deltaTime: 1f);

            Assert.Less(rig.Player.WorldPosition.z, -9.8f, "Player capsule must stop before the scene wall instead of moving through it.");
            Assert.Greater(rig.Player.WorldPosition.z, -10.2f, "Collision should preserve the player side of the wall.");
        }

        private void DisableSceneCollidersExcept(Transform keepRoot)
        {
            Collider[] colliders = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider == null || !collider.enabled || collider.transform == keepRoot || collider.transform.IsChildOf(keepRoot))
                {
                    continue;
                }

                collider.enabled = false;
                disabledSceneColliders.Add(collider);
            }

            Physics.SyncTransforms();
        }

        [Test]
        public void TownCameraController_OrbitAlleyFraming_AndCinematicCameraStates()
        {
            rig.Session.RestartGame();
            float startYaw = rig.Camera.CurrentYaw;

            rig.Camera.ApplyManualOrbitInput(75f, 6f);
            Assert.AreEqual(startYaw + 75f, rig.Camera.CurrentYaw, 0.01f);
            Assert.AreEqual(28f, rig.Camera.CurrentPitch, 0.01f);

            for (int i = 0; i < 40; i++)
            {
                rig.Camera.TickCamera(0.05f);
            }

            Assert.AreEqual(54f, rig.MainCamera.fieldOfView, 0.2f);
            Assert.IsFalse(rig.Camera.IsInAlleyFraming);

            // Menu orbit around Central Fountain (0, 1.4, 0)
            rig.Camera.EnterMenuOrbit();
            Assert.IsTrue(rig.Camera.IsInMenuOrbit);
            Assert.IsFalse(rig.Camera.IsCameraInputEnabled);
            Vector3 orbitPosBefore = rig.Camera.CameraTransform.position;
            for (int i = 0; i < 20; i++)
            {
                rig.Camera.TickCamera(0.1f);
            }
            Assert.Greater(Vector3.Distance(orbitPosBefore, rig.Camera.CameraTransform.position), 0.5f);

            // Cinematic shot framing
            Vector3 shotPos = new Vector3(-9.5f, 8.2f, -12.0f);
            Vector3 shotLook = new Vector3(0.0f, 1.0f, 0.5f);
            rig.Camera.SetCinematicShot(shotPos, shotLook, 50f, instant: true);
            Assert.IsTrue(rig.Camera.IsInCinematicShot);
            Assert.Less(Vector3.Distance(rig.Camera.CameraTransform.position, shotPos), 0.05f);
            Assert.AreEqual(50f, rig.MainCamera.fieldOfView, 0.1f);

            // Exit cinematic back to explore
            rig.Camera.ExitCinematicToExplore();
            Assert.IsFalse(rig.Camera.IsInCinematicShot);
            Assert.IsTrue(rig.Camera.IsCameraInputEnabled);
            for (int i = 0; i < 60; i++)
            {
                rig.Camera.TickCamera(0.05f);
            }
            Assert.AreEqual(54f, rig.MainCamera.fieldOfView, 0.2f);

            // Enter Alley framing -> converges to (19.0, 5.4, -7.2) rot (36, 0, 0), FOV 48
            rig.Camera.EnterAlleyCombatFraming();
            rig.Camera.TriggerShake(0.18f, 0.2f);
            Assert.IsTrue(rig.Camera.IsInAlleyFraming);

            for (int i = 0; i < 60; i++)
            {
                rig.Camera.TickCamera(0.05f);
            }

            Assert.Less(Vector3.Distance(rig.Camera.CameraTransform.position, new Vector3(19.0f, 5.4f, -7.2f)), 0.05f);
            Assert.AreEqual(48f, rig.MainCamera.fieldOfView, 0.1f);

            rig.Camera.ExitAlleyCombatFraming();
            Assert.IsFalse(rig.Camera.IsInAlleyFraming);
        }

        [Test]
        public void TownNpcAgent_PatrolAndScan_WiderVisionConeCrouchReduction_AndBehindStealthArcGeometry()
        {
            rig.Session.RestartGame();
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            Assert.AreEqual(NpcBehaviorState.Patrolling, viktor.BehaviorState);
            Assert.AreEqual(10.5f, viktor.EffectiveVisionRange, 0.01f);
            Assert.AreEqual(68f, viktor.EffectiveVisionHalfAngle, 0.01f);

            // Patrol from (5.8, 0, 0.5) to waypoint[1] (3.8, 0, -4.0)
            for (int i = 0; i < 40 && viktor.BehaviorState == NpcBehaviorState.Patrolling; i++)
            {
                viktor.Tick(0.1f);
            }

            Assert.AreEqual(NpcBehaviorState.Scanning, viktor.BehaviorState);
            Assert.Less(Vector3.Distance(viktor.WorldPosition, new Vector3(3.8f, 0f, -4.0f)), 0.25f);

            // Wait out scan offsets -> resumes patrolling
            for (int i = 0; i < 60 && viktor.BehaviorState == NpcBehaviorState.Scanning; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(NpcBehaviorState.Patrolling, viktor.BehaviorState);

            // Wider vision cone (10.5m / 68 deg) & crouch reduction (0.68x -> 7.14m): place Viktor at (1.5, 0, 0) facing +X (yaw 90)
            viktor.SetPoseForTest(new Vector3(1.5f, 0f, 0f), 90f);
            Vector3 frontPoint9_5m = new Vector3(11.0f, 0f, 0f); // 9.5m ahead
            Assert.IsTrue(viktor.IsPointInVisionCone(frontPoint9_5m, 1.0f));
            Assert.IsFalse(viktor.IsPointInVisionCone(frontPoint9_5m, 0.68f)); // 10.5 * 0.68 = 7.14m < 9.5m

            // Wide peripheral angle check at 60 degrees (within +/-68 deg = 136 deg total cone)
            Vector3 angled60Deg = new Vector3(1.5f, 0f, 0f) + Quaternion.Euler(0f, 60f, 0f) * Vector3.right * 8.0f;
            Vector3 angled75Deg = new Vector3(1.5f, 0f, 0f) + Quaternion.Euler(0f, 75f, 0f) * Vector3.right * 8.0f;
            Assert.IsTrue(viktor.IsPointInVisionCone(angled60Deg, 1.0f));
            Assert.IsFalse(viktor.IsPointInVisionCone(angled75Deg, 1.0f));

            // Behind-the-back stealth arc geometry (maxDistance 2.25, dot <= -0.25)
            viktor.SetPoseForTest(new Vector3(6.0f, 0f, 0f), 90f);
            Vector3 behindClose = new Vector3(4.5f, 0f, 0f);   // 1.5m directly behind (-X)
            Vector3 behindTooFar = new Vector3(3.0f, 0f, 0f);  // 3.0m directly behind
            Vector3 sideOutsideArc = new Vector3(5.8f, 0f, 1.5f); // dot ~ -0.13 (> -0.25)
            Assert.IsTrue(viktor.IsPointInBehindStealthArc(behindClose, 2.25f));
            Assert.IsFalse(viktor.IsPointInVisionCone(behindClose, 1.0f));
            Assert.IsFalse(viktor.IsPointInBehindStealthArc(behindTooFar, 2.25f));
            Assert.IsFalse(viktor.IsPointInBehindStealthArc(sideOutsideArc, 2.25f));

            // Distracted shrinks vision cone from 10.5m to 2.8m
            viktor.ApplyDistraction(10f);
            Assert.IsFalse(viktor.IsPointInVisionCone(new Vector3(9.5f, 0f, 0f), 1.0f));

            // Central Fountain (0, 0) blocks line-of-sight across the fountain
            TownNpcAgent ivan = rig.Session.FindNpcAgentById("npc_civilian_ivan");
            ivan.SetPoseForTest(new Vector3(-3.0f, 0f, 0f), 90f);
            Assert.IsFalse(ivan.IsPointInVisionCone(new Vector3(3.0f, 0f, 0f), 1.0f));
        }

        [Test]
        public void TownNpcVision_EyeHeightLineOfSight_StopsAtSolidWorldCollider()
        {
            rig.Session.RestartGame();
            DisableSceneCollidersExcept(rig.Player.transform);
            TownNpcAgent npc = rig.Session.FindNpcAgentById("npc_spy_viktor");
            npc.SetPoseForTest(Vector3.zero, 0f);
            Vector3 target = new Vector3(0f, 0f, 5f);

            Assert.IsTrue(npc.IsPointInVisionCone(target, 1f), "Clear eye-height line should be visible.");
            GameObject wall = new GameObject("VisionOcclusionWall");
            createdObjects.Add(wall);
            wall.transform.position = new Vector3(0f, 1.4f, 2.5f);
            BoxCollider collider = wall.AddComponent<BoxCollider>();
            collider.size = new Vector3(2f, 1.2f, 0.2f);
            Physics.SyncTransforms();

            Assert.IsFalse(npc.IsPointInVisionCone(target, 1f), "A wall crossing the NPC-to-target eye line must occlude vision.");
        }

        [Test]
        public void TownNpcAgent_SuspicionDecayOverTime_RespectsDelayDecaysAtRateAndPausesWhenAlertedInCone()
        {
            rig.Session.RestartGame();
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f); // Facing +Z

            int npcUpdatedCount = 0;
            int lastEventSuspicion = -1;
            GameEvents.OnTownNpcUpdated += snap =>
            {
                if (snap.npcId == "npc_spy_viktor")
                {
                    npcUpdatedCount++;
                    lastEventSuspicion = snap.suspicion;
                }
            };

            // Spike Suspicion by catching player in front (+25 -> 45), sets cooldown = 4.0s
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, 2.0f), 180f);
            Assert.AreEqual(StealAttemptOutcome.FailedCaughtLooking, rig.Session.AttemptPluckHair("npc_spy_viktor"));
            Assert.AreEqual(45, viktor.Suspicion);
            Assert.AreEqual(4.0f, viktor.SuspicionDecayCooldown, 0.01f);

            // Move player behind Viktor (outside cone). During first 3.0s of 4.0s delay, Suspicion MUST NOT decay.
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, -1.5f), 0f);
            for (int i = 0; i < 30; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(45, viktor.Suspicion);
            Assert.AreEqual(1.0f, viktor.SuspicionDecayCooldown, 0.05f);

            // Finish remaining 1.0s cooldown -> still 45
            for (int i = 0; i < 10; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(0f, viktor.SuspicionDecayCooldown, 0.01f);
            Assert.AreEqual(45, viktor.Suspicion);

            // Now decay for 2.0s at 2.5/sec = -5 -> 45 -> 40; events emit only on integer changes (5 times)
            int eventsBeforeDecay = npcUpdatedCount;
            for (int i = 0; i < 20; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(40, viktor.Suspicion);
            Assert.AreEqual(40, lastEventSuspicion);
            Assert.AreEqual(5, npcUpdatedCount - eventsBeforeDecay);

            // Pause decay while BehaviorState == Alerted AND player is inside vision cone
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, 3.0f), 180f);
            viktor.TriggerAlertToward(rig.Player.WorldPosition);
            Assert.AreEqual(NpcBehaviorState.Alerted, viktor.BehaviorState);
            for (int i = 0; i < 15; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(40, viktor.Suspicion);

            // Pause decay during MainMenu phase
            rig.Session.OpenMainMenu();
            for (int i = 0; i < 20; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(40, viktor.Suspicion);

            // Resume TownExploration, move player out of sight/patrol sweep, wait out alert + full decay down to floor 0
            rig.Session.ResumeActiveOperation();
            viktor.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            rig.Player.TeleportTo(new Vector3(0.0f, 0f, -11.5f), 0f);
            for (int i = 0; i < 250; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(0, viktor.Suspicion);
        }

        [Test]
        public void CampaignFlow_MainMenu_ChapterSelect_LockedCh3Rejected_AndEscPauseResume()
        {
            // Boot into MainMenu (via OpenMainMenu from initial Boot state)
            rig.Session.OpenMainMenu();
            Assert.AreEqual(GamePhase.MainMenu, rig.Session.CurrentPhase);
            Assert.IsFalse(rig.Session.HasActiveOperation);
            Assert.IsTrue(rig.Player.IsMovementLocked);
            Assert.IsTrue(rig.Camera.IsInMenuOrbit);
            Assert.AreEqual(6, rig.Session.TownNpcs.Count);

            // Open ChapterSelect -> verify 3 chapters (Ch1 & Ch2 unlocked, Ch3 locked)
            rig.Session.OpenChapterSelect();
            Assert.AreEqual(GamePhase.ChapterSelect, rig.Session.CurrentPhase);
            Assert.AreEqual(3, rig.Session.Chapters.Count);
            Assert.IsFalse(rig.Session.Chapters[0].isLocked);
            Assert.IsFalse(rig.Session.Chapters[1].isLocked);
            Assert.IsTrue(rig.Session.Chapters[2].isLocked);
            Assert.AreEqual("ch3_berlin_wire", rig.Session.Chapters[2].chapterId);

            // Attempting locked Ch.3 rejects cleanly with warning whisper and keeps ChapterSelect
            WhisperMessage? lockedWhisper = null;
            GameEvents.OnWhisperMessage += msg => lockedWhisper = msg;
            rig.Session.StartChapter("ch3_berlin_wire", playCutscene: true);
            Assert.AreEqual(GamePhase.ChapterSelect, rig.Session.CurrentPhase);
            Assert.IsFalse(rig.Session.HasActiveOperation);
            Assert.IsTrue(lockedWhisper.HasValue);
            Assert.IsTrue(lockedWhisper.Value.isWarning);

            // Launch Ch.1 directly into exploration
            ChapterDefinitionData startedChapter = null;
            GameEvents.OnChapterStarted += ch => startedChapter = ch;
            rig.Session.StartChapter("ch1_foundry_whisper", playCutscene: false);

            Assert.IsNotNull(startedChapter);
            Assert.AreEqual("ch1_foundry_whisper", startedChapter.chapterId);
            Assert.AreEqual(GamePhase.TownExploration, rig.Session.CurrentPhase);
            Assert.IsTrue(rig.Session.HasActiveOperation);
            Assert.IsFalse(rig.Player.IsMovementLocked);
            Assert.IsFalse(rig.Camera.IsInMenuOrbit);

            // Press [Esc] in TownExploration -> opens MainMenu pause while preserving HasActiveOperation
            rig.Interaction.TriggerEscapeInTown();
            Assert.AreEqual(GamePhase.MainMenu, rig.Session.CurrentPhase);
            Assert.IsTrue(rig.Session.HasActiveOperation);
            Assert.IsTrue(rig.Player.IsMovementLocked);
            Assert.IsTrue(rig.Camera.IsInMenuOrbit);

            // Resume -> returns to TownExploration
            rig.Session.ResumeActiveOperation();
            Assert.AreEqual(GamePhase.TownExploration, rig.Session.CurrentPhase);
            Assert.IsFalse(rig.Player.IsMovementLocked);
            Assert.IsFalse(rig.Camera.IsInMenuOrbit);
        }

        [Test]
        public void CampaignFlow_IntroCutscene_BeatAdvanceAutoTimerAndSkip_TransitionsToTownExploration()
        {
            rig.Session.OpenMainMenu();

            CutsceneOverlaySnapshot lastCutsceneSnap = default;
            GameEvents.OnCutsceneUpdated += snap => lastCutsceneSnap = snap;

            rig.Session.StartChapter("ch1_foundry_whisper", playCutscene: true);
            Assert.AreEqual(GamePhase.IntroCutscene, rig.Session.CurrentPhase);
            Assert.IsTrue(rig.Cutscene.IsPlaying);
            Assert.AreEqual(4, rig.Cutscene.TotalBeats);
            Assert.AreEqual(0, rig.Cutscene.CurrentBeatIndex);
            Assert.IsTrue(rig.Player.IsMovementLocked);
            Assert.IsTrue(rig.Camera.IsInCinematicShot);
            Assert.IsTrue(lastCutsceneSnap.isPlaying);
            Assert.AreEqual(0, lastCutsceneSnap.beatIndex);
            Assert.IsTrue(rig.Cutscene.IsMissionOpeningVideo, "The first mission opens with the video cutscene.");
            Assert.AreEqual("Cutscenes/mission_01_cutscene.mp4", lastCutsceneSnap.videoStreamingPath);
            Assert.IsFalse(rig.Audio.PlayedCues.Contains(AudioCueType.CutsceneBeat), "No beat sting may overlap the video's own audio.");

            // The video does not auto-advance on the beat timer.
            rig.Cutscene.TickCutscene(10f);
            Assert.IsTrue(rig.Cutscene.IsPlaying);
            Assert.AreEqual(0, rig.Cutscene.CurrentBeatIndex);

            // Skip (or video end) -> immediately finishes cutscene & enters TownExploration
            rig.Session.SkipCutscene();
            Assert.IsTrue(string.IsNullOrEmpty(lastCutsceneSnap.videoStreamingPath));
            Assert.AreEqual(GamePhase.TownExploration, rig.Session.CurrentPhase);
            Assert.IsFalse(rig.Cutscene.IsPlaying);
            Assert.IsFalse(lastCutsceneSnap.isPlaying);
            Assert.IsFalse(rig.Player.IsMovementLocked);
            Assert.IsFalse(rig.Camera.IsInCinematicShot);
        }

        [Test]
        public void CampaignFlow_Chapter2WinterCourier_SwitchesSpyToElena_ClearsViktor_AndEscalatesVision()
        {
            rig.Session.OpenMainMenu();
            rig.Session.StartChapter("ch2_winter_courier", playCutscene: false);

            Assert.AreEqual("ch2_winter_courier", rig.Session.ActiveChapterId);
            Assert.AreEqual(GamePhase.TownExploration, rig.Session.CurrentPhase);
            Assert.AreEqual(1, rig.Session.TotalSpiesCount);

            TownNpcAgent elena = rig.Session.FindNpcAgentById("npc_civilian_elena");
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            Assert.IsNotNull(elena);
            Assert.IsNotNull(viktor);

            Assert.AreEqual(NpcRole.Spy, elena.Profile.role);
            Assert.AreEqual("Encrypted Cipher Ribbon", elena.Profile.tier2Item.itemName);
            Assert.AreEqual(105, elena.Profile.maxHp);

            Assert.AreEqual(NpcRole.Civilian, viktor.Profile.role);
            Assert.AreEqual("Timber Clearance Audit Slip", viktor.Profile.tier2Item.itemName);

            // Chapter 2 escalates all 6 residents' vision cones to 11.5m / 72 deg
            for (int i = 0; i < rig.Session.TownNpcs.Count; i++)
            {
                TownNpcAgent agent = rig.Session.TownNpcs[i] as TownNpcAgent;
                Assert.IsNotNull(agent);
                Assert.AreEqual(11.5f, agent.EffectiveVisionRange, 0.01f);
                Assert.AreEqual(72f, agent.EffectiveVisionHalfAngle, 0.01f);
            }

            elena.SetPoseForTest(new Vector3(0.0f, 0f, -5.0f), 90f);
            Assert.IsTrue(elena.IsPointInVisionCone(new Vector3(11.0f, 0f, -5.0f), 1.0f)); // 11.0m <= 11.5m

            // Defeating cleared Viktor in Ch.2 triggers KilledCivilian Lose
            GameEndReason endReason = GameEndReason.None;
            bool won = true;
            GameEvents.OnGameEnded += (w, r, _) =>
            {
                won = w;
                endReason = r;
            };

            rig.Session.OpenDialogueWithNpc("npc_spy_viktor");
            rig.Session.SelectLureBaitForActiveNpc(1); // Viktor match -> escort walk
            WalkEscortIntoAlley(viktor);
            rig.Session.CompleteAlleyCombat(true);
            Assert.IsFalse(won);
            Assert.AreEqual(GameEndReason.KilledCivilian, endReason);

            // Restart in Ch.2 preserves Ch.2 Spy Elena, and defeating Elena + planting Fake Intel triggers Win!
            rig.Session.RestartGame();
            Assert.AreEqual("ch2_winter_courier", rig.Session.ActiveChapterId);
            Assert.AreEqual(NpcRole.Spy, rig.Session.GetNpcById("npc_civilian_elena").Profile.role);

            endReason = GameEndReason.None;
            won = false;
            rig.Session.OpenDialogueWithNpc("npc_civilian_elena");
            rig.Session.SelectLureBaitForActiveNpc(2); // Elena match -> escort walk
            WalkEscortIntoAlley(elena);
            rig.Session.CompleteAlleyCombat(true);
            Assert.AreEqual(GamePhase.PlantingFakeIntel, rig.Session.CurrentPhase);
            CompleteDeadDropFakeIntel();
            Assert.IsTrue(won);
            Assert.AreEqual(GameEndReason.AllThreatsNeutralized, endReason);
            Assert.AreEqual(GamePhase.GameOverWin, rig.Session.CurrentPhase);
        }

        [Test]
        public void StealthExtraction_PluckHairBehind_SucceedsRevealsCravingAndLogsIntel_RepeatsReturnAlreadyStolen()
        {
            rig.Session.RestartGame();
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f); // Facing +Z

            // Stand 1.4m behind Viktor (at -Z)
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, -0.9f), 0f);

            MindReadLogEntry? capturedEntry = null;
            WhisperMessage? capturedWhisper = null;
            GameEvents.OnMindReadLogAdded += entry => capturedEntry = entry;
            GameEvents.OnWhisperMessage += msg => capturedWhisper = msg;

            StealAttemptOutcome outcome = rig.Session.AttemptPluckHair("npc_spy_viktor");
            Assert.AreEqual(StealAttemptOutcome.Success, outcome);
            Assert.IsTrue(viktor.HairPlucked);
            Assert.AreEqual(StealthActionType.PluckHair, rig.Player.ActiveStealthGesture);
            Assert.IsTrue(rig.Audio.PlayedCues.Contains(AudioCueType.HairPluck));

            Assert.IsTrue(capturedEntry.HasValue);
            Assert.AreEqual(StealthActionType.PluckHair, capturedEntry.Value.sourceAction);
            Assert.AreEqual("Smoke-Tainted Hair Strand", capturedEntry.Value.itemName);
            StringAssert.Contains("cigarette", capturedEntry.Value.mindReadText.ToLowerInvariant());

            Assert.IsTrue(capturedWhisper.HasValue);
            Assert.IsTrue(capturedWhisper.Value.isMindRead);
            StringAssert.Contains("cigarette", capturedWhisper.Value.text.ToLowerInvariant());
            Assert.AreEqual(1, rig.Session.GetCollectedIntel().Count);

            // Repeat returns AlreadyStolen without modifying Suspicion
            int suspicionBefore = viktor.Suspicion;
            Assert.AreEqual(StealAttemptOutcome.AlreadyStolen, rig.Session.AttemptPluckHair("npc_spy_viktor"));
            Assert.AreEqual(suspicionBefore, viktor.Suspicion);
        }

        [Test]
        public void SpyCaughtDuringStealth_FailsMissionImmediately()
        {
            rig.Session.RestartGame();
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f); // Facing +Z

            // Player stands 1.5m directly in front (+Z)
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, 2.0f), 180f);

            // AttemptPluckHair in front -> Caught (+25 -> 45), Alerted & turns toward player
            StealAttemptOutcome hairCaught = rig.Session.AttemptPluckHair("npc_spy_viktor");
            Assert.AreEqual(StealAttemptOutcome.FailedCaughtLooking, hairCaught);
            Assert.AreEqual(45, viktor.Suspicion);
            Assert.AreEqual(NpcBehaviorState.Alerted, viktor.BehaviorState);
            Assert.IsTrue(rig.Audio.PlayedCues.Contains(AudioCueType.SuspicionAlert));

            GameEndReason loseReason = GameEndReason.None;
            bool endedWon = true;
            GameEvents.OnGameEnded += (won, reason, _) =>
            {
                endedWon = won;
                loseReason = reason;
            };
            // A failed attempt against the active spy is an immediate mission failure.
            StealAttemptOutcome pocketCaught1 = rig.Session.AttemptPickpocket("npc_spy_viktor");
            Assert.AreEqual(StealAttemptOutcome.FailedCaughtLooking, pocketCaught1);
            Assert.AreEqual(80, viktor.Suspicion);

            Assert.IsFalse(endedWon);
            Assert.AreEqual(GameEndReason.MissionFailed, loseReason);
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);
        }

        [Test]
        public void PickpocketRequest_ThreeCorrectQteBeats_GrantsAuthorizedTierOnce()
        {
            rig.Session.RestartGame();
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            viktor.ModifyStats(0, 30);
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, -0.9f), 0f);

            TheftQteSnapshot snapshot = default;
            GameEvents.OnTheftQteUpdated += value => snapshot = value;
            rig.Session.RequestPickpocket("npc_spy_viktor");
            Assert.AreEqual(GamePhase.TheftQuickTimeEvent, rig.Session.CurrentPhase);
            Assert.IsTrue(rig.Player.IsMovementLocked);

            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(snapshot.isActive);
                string expected = snapshot.expectedDirection;
                Assert.IsTrue(rig.Session.SubmitTheftQteDirection(expected));
            }
            Assert.AreEqual(GamePhase.TownExploration, rig.Session.CurrentPhase);
            Assert.IsFalse(snapshot.isActive);
            Assert.IsTrue(snapshot.succeeded);
            Assert.AreEqual(3, snapshot.beatIndex);
            Assert.IsTrue(viktor.PocketEvidenceStolen);
            Assert.AreEqual(1, rig.Session.GetCollectedIntel().Count);
            Assert.IsFalse(rig.Player.IsMovementLocked);
        }

        [Test]
        public void PickpocketRequest_WrongQteInput_ReportsCivilianAndGrantsNothing()
        {
            rig.Session.RestartGame();
            TownNpcAgent ivan = rig.Session.FindNpcAgentById("npc_civilian_ivan");
            ivan.SetPoseForTest(new Vector3(-7.2f, 0f, 1.2f), 0f);
            ivan.ModifyStats(0, 30);
            rig.Player.TeleportTo(new Vector3(-7.2f, 0f, -0.2f), 0f);
            TheftQteSnapshot snapshot = default;
            GameEvents.OnTheftQteUpdated += value => snapshot = value;

            rig.Session.RequestPickpocket("npc_civilian_ivan");
            Assert.IsTrue(snapshot.isActive);
            string wrong = snapshot.expectedDirection == "up" ? "right" : "up";
            rig.Session.SubmitTheftQteDirection(wrong);
            Assert.IsFalse(snapshot.isActive);
            Assert.IsFalse(snapshot.succeeded);
            Assert.AreEqual(1, snapshot.beatIndex);
            Assert.IsFalse(ivan.PocketEvidenceStolen);
            Assert.AreEqual(GamePhase.PolicePursuit, rig.Session.CurrentPhase);
        }

        [Test]
        public void PickpocketRequest_TimeoutFailsAttemptAndStartsCivilianPursuit()
        {
            rig.Session.RestartGame();
            TownNpcAgent ivan = rig.Session.FindNpcAgentById("npc_civilian_ivan");
            ivan.SetPoseForTest(new Vector3(-7.2f, 0f, 1.2f), 0f);
            ivan.ModifyStats(0, 30);
            rig.Player.TeleportTo(new Vector3(-7.2f, 0f, -0.2f), 0f);

            rig.Session.RequestPickpocket("npc_civilian_ivan");
            rig.Session.TickSession(0.81f);
            Assert.IsFalse(ivan.PocketEvidenceStolen);
            Assert.AreEqual(GamePhase.PolicePursuit, rig.Session.CurrentPhase);
        }

        [Test]
        public void CivilianReports_AllowThreeEscapes_ThenNextReportFailsMission()
        {
            rig.Session.RestartGame();
            rig.Player.TeleportTo(new Vector3(-13f, 0f, -13f), 0f);
            for (int i = 0; i < rig.Session.TownNpcs.Count; i++)
            {
                TownNpcAgent npc = (TownNpcAgent)rig.Session.TownNpcs[i];
                npc.transform.position = Vector3.zero;
            }
            TownNpcAgent civilian = rig.Session.FindNpcAgentById("npc_civilian_ivan");
            for (int escape = 1; escape <= 3; escape++)
            {
                rig.Session.HandleNpcSuspicionMaxed(civilian);
                Assert.AreEqual(GamePhase.PolicePursuit, rig.Session.CurrentPhase);
                rig.Session.TickSession(6.01f);
                Assert.AreEqual(GamePhase.TownExploration, rig.Session.CurrentPhase);
            }
            Assert.AreEqual(GamePhase.TownExploration, rig.Session.CurrentPhase);
            rig.Session.HandleNpcSuspicionMaxed(civilian);
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);
        }

        [Test]
        public void StealthExtraction_PickpocketTier2AndTier3_GatedByTrustOrDistraction_GrantsTier3CombatBuff()
        {
            rig.Session.RestartGame();
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, -0.9f), 0f); // Behind

            // Trust 10 (< 30) and not Distracted -> Tier 2 locked
            Assert.AreEqual(StealAttemptOutcome.LockedNeedTrustOrDistraction, rig.Session.AttemptPickpocket("npc_spy_viktor"));
            Assert.IsFalse(viktor.PocketEvidenceStolen);

            // Give Cigarette -> Trust 10 -> 45, Suspicion 20 -> 0, Distracted 10s
            rig.Session.PickUpTownProp(ShelfItemType.Cigarette);
            rig.Session.GiveHeldItemToNpc("npc_spy_viktor");
            Assert.AreEqual(45, viktor.Trust);
            Assert.AreEqual(0, viktor.Suspicion);
            Assert.AreEqual(AttentionState.Distracted, viktor.Attention);

            // Pickpocket #1 -> Tier 2 Identity stolen
            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptPickpocket("npc_spy_viktor"));
            Assert.IsTrue(viktor.PocketEvidenceStolen);
            Assert.IsFalse(viktor.WeaponIntelStolen);
            Assert.IsTrue(rig.Session.GetMissionSnapshot().spyIdentified);
            Assert.IsTrue(rig.Audio.PlayedCues.Contains(AudioCueType.PickpocketSuccess));

            // Pickpocket #2 while Distracted && Trust 45 (>= 40) -> Tier 3 Weapon Buff stolen
            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptPickpocket("npc_spy_viktor"));
            Assert.IsTrue(viktor.WeaponIntelStolen);
            Assert.IsTrue(viktor.HasTier3CombatBuff);

            // Pickpocket #3 -> AlreadyStolen
            Assert.AreEqual(StealAttemptOutcome.AlreadyStolen, rig.Session.AttemptPickpocket("npc_spy_viktor"));

            // Also verify Tier 3 stays locked when Distraction expires with Trust < 60
            TownNpcAgent ivan = rig.Session.FindNpcAgentById("npc_civilian_ivan");
            ivan.SetPoseForTest(new Vector3(-7.2f, 0f, 1.2f), 0f);
            rig.Player.TeleportTo(new Vector3(-7.2f, 0f, -0.2f), 0f);
            rig.Session.PickUpTownProp(ShelfItemType.Coffee);
            rig.Session.GiveHeldItemToNpc("npc_civilian_ivan"); // Trust = 50, Distracted = 10s
            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptPickpocket("npc_civilian_ivan")); // Tier 2
            ivan.Tick(10.1f); // Expire distraction while Trust=50 < 60
            Assert.AreEqual(AttentionState.LookingAtPlayer, ivan.Attention);
            Assert.AreEqual(StealAttemptOutcome.LockedNeedTrustOrDistraction, rig.Session.AttemptPickpocket("npc_civilian_ivan"));
        }

        [Test]
        public void TownProps_PickupAndGive_CravingMatchDistracts10s_WrongPropSpikesSuspicion_AndDirtyCheckedPrompt()
        {
            rig.Session.RestartGame();

            int promptChangedEvents = 0;
            InteractionPromptSnapshot latestPrompt = default;
            GameEvents.OnInteractionPromptChanged += snap =>
            {
                promptChangedEvents++;
                latestPrompt = snap;
            };

            // Move player near Coffee prop (-10.0, 1.18, 0.5)
            rig.Player.TeleportTo(new Vector3(-9.35f, 0f, 0.5f), -90f);
            rig.Interaction.TickInteraction(0.016f);

            Assert.IsTrue(latestPrompt.hasPrompt);
            Assert.AreEqual(InteractableKind.TownProp, latestPrompt.kind);
            Assert.IsTrue(rig.PropCoffee.Highlighted);
            int eventsAfterFirstScan = promptChangedEvents;

            // Repeating identical ticks must NOT re-emit OnInteractionPromptChanged
            rig.Interaction.TickInteraction(0.016f);
            rig.Interaction.TickInteraction(0.016f);
            Assert.AreEqual(eventsAfterFirstScan, promptChangedEvents);

            // [E] Primary Interact picks up Coffee
            rig.Interaction.TriggerPrimaryInteract();
            Assert.AreEqual(ShelfItemType.Coffee, rig.Session.HeldPropItem);
            Assert.AreEqual(ShelfItemType.Coffee, rig.Player.HeldPropItem);

            // Move near Ivan (-7.2, 0, 1.2) and [G] Quick-Give Coffee -> Distracted 10s, Suspicion 0, Trust 50
            TownNpcAgent ivan = rig.Session.FindNpcAgentById("npc_civilian_ivan");
            ivan.SetPoseForTest(new Vector3(-7.2f, 0f, 1.2f), 90f);
            rig.Player.TeleportTo(new Vector3(-8.5f, 0f, 1.2f), 90f);
            rig.Interaction.TickInteraction(0.016f);
            Assert.IsTrue(latestPrompt.isBehindTarget);
            Assert.IsTrue(latestPrompt.canPluckHair);

            rig.Interaction.TriggerQuickGive();
            Assert.AreEqual(ShelfItemType.None, rig.Session.HeldPropItem);
            Assert.AreEqual(0, ivan.Suspicion);
            Assert.AreEqual(50, ivan.Trust);
            Assert.AreEqual(AttentionState.Distracted, ivan.Attention);
            Assert.AreEqual(10.0f, ivan.DistractedTimeRemaining, 0.01f);

            // Wrong item to Nadia (wants Newspaper, give Coffee) -> Suspicion +10 (10 -> 20)
            TownNpcAgent nadia = rig.Session.FindNpcAgentById("npc_civilian_nadia");
            rig.Session.PickUpTownProp(ShelfItemType.Coffee);
            rig.Session.GiveHeldItemToNpc("npc_civilian_nadia");
            Assert.AreEqual(20, nadia.Suspicion);
            Assert.AreEqual(15, nadia.Trust);
            Assert.AreNotEqual(AttentionState.Distracted, nadia.Attention);
        }

        [Test]
        public void DialogueAndLure_ObservationCycles_WrongBaitSpikesSuspicion_MatchingBaitStartsEscortAndAlleyCombat()
        {
            rig.Session.RestartGame();
            TownNpcAgent nadia = rig.Session.FindNpcAgentById("npc_civilian_nadia");

            DialogueOverlaySnapshot lastDialogue = default;
            GameEvents.OnDialogueOverlayUpdated += snap => lastDialogue = snap;

            rig.Session.OpenDialogueWithNpc("npc_civilian_nadia");
            Assert.AreEqual(GamePhase.DialogueOverlay, rig.Session.CurrentPhase);
            Assert.IsTrue(rig.Player.IsMovementLocked);
            Assert.AreEqual(NpcBehaviorState.Conversing, nadia.BehaviorState);
            Assert.IsTrue(lastDialogue.isOpen);

            // Cycle 3 observation lines
            rig.Session.RequestSmallTalkObservation();
            string line0 = lastDialogue.currentLine;
            rig.Session.RequestSmallTalkObservation();
            string line1 = lastDialogue.currentLine;
            rig.Session.RequestSmallTalkObservation();
            string line2 = lastDialogue.currentLine;
            Assert.AreNotEqual(line0, line1);
            Assert.AreNotEqual(line1, line2);

            rig.Session.CloseDialogue();
            Assert.AreEqual(GamePhase.TownExploration, rig.Session.CurrentPhase);
            Assert.IsFalse(rig.Player.IsMovementLocked);
            Assert.IsFalse(lastDialogue.isOpen);

            // Open Dialogue with Viktor -> Wrong Bait (+30 Suspicion: 20 -> 50) -> Matching Bait -> Walk-Along Escort -> Alley Combat
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            rig.Session.OpenDialogueWithNpc("npc_spy_viktor");
            rig.Session.OpenLureSelectionInDialogue();
            Assert.IsTrue(lastDialogue.showingLureBaits);

            rig.Session.SelectLureBaitForActiveNpc(0);
            Assert.AreEqual(50, viktor.Suspicion);
            Assert.AreEqual(GamePhase.DialogueOverlay, rig.Session.CurrentPhase);

            rig.Session.OpenLureSelectionInDialogue();
            rig.Session.SelectLureBaitForActiveNpc(1); // Match for Viktor -> LureLeadingToAlley

            Assert.AreEqual(GameZone.TownDistrict, rig.Session.CurrentZone);
            Assert.AreEqual(GamePhase.LureLeadingToAlley, rig.Session.CurrentPhase);
            Assert.IsFalse(rig.Player.IsMovementLocked);
            Assert.IsTrue(rig.Player.IsAlleyGateUnlocked);
            Assert.IsTrue(rig.Door.IsOpen);
            Assert.IsFalse(rig.Door.IsLocked);
            Assert.AreEqual(NpcBehaviorState.WalkingToAlley, viktor.BehaviorState);

            WalkEscortIntoAlley(viktor);

            Assert.AreEqual(GameZone.BackAlley, rig.Session.CurrentZone);
            Assert.AreEqual(GamePhase.AlleyCombat, rig.Session.CurrentPhase);
            Assert.IsTrue(rig.Combat.IsCombatActive);
            Assert.IsTrue(rig.Camera.IsInAlleyFraming);
            Assert.IsFalse(rig.Door.IsOpen);
            Assert.IsTrue(rig.Door.IsLocked);
            Assert.GreaterOrEqual(rig.Door.SetStateHistory.Count, 2);
            Assert.AreEqual((true, false), rig.Door.SetStateHistory[rig.Door.SetStateHistory.Count - 2]);
            Assert.AreEqual((false, true), rig.Door.SetStateHistory[rig.Door.SetStateHistory.Count - 1]);
            Assert.Less(Vector3.Distance(rig.Combat.Player.Position, new Vector3(16.2f, 0f, 0f)), 0.05f);
            Assert.Less(Vector3.Distance(rig.Combat.Enemy.Position, new Vector3(21.2f, 0f, 0f)), 0.05f);
        }

        [Test]
        public void LureSelection_TimeRaisesSuspicionAndWarns_AndCorrectBaitNpcFollowsPlayer()
        {
            rig.Session.RestartGame();
            TownNpcAgent civilian = rig.Session.FindNpcAgentById("npc_civilian_nadia");
            civilian.SetPoseForTest(new Vector3(-4f, 0f, 5f), 0f);
            rig.Player.TeleportTo(new Vector3(-1f, 0f, 5f), 0f);

            bool warningPublished = false;
            GameEvents.OnWhisperMessage += message => warningPublished |= message.isWarning;
            rig.Session.OpenDialogueWithNpc("npc_civilian_nadia");
            rig.Session.OpenLureSelectionInDialogue();
            int before = civilian.Suspicion;
            for (int i = 0; i < 50; i++) rig.Session.TickSession(1f);

            Assert.Greater(civilian.Suspicion, before, "Lingering on lure selection must increase suspicion over elapsed time.");
            Assert.IsTrue(warningPublished, "A warning must be published at the suspicion threshold.");
            Assert.AreEqual(GamePhase.DialogueOverlay, rig.Session.CurrentPhase, "The warning threshold should allow recovery before max suspicion.");

            rig.Session.CloseDialogue();
            civilian.ModifyStats(-civilian.Suspicion, 0);
            civilian.SetPoseForTest(new Vector3(-4f, 0f, 5f), 0f);
            rig.Player.TeleportTo(new Vector3(-1f, 0f, 5f), 0f);
            rig.Session.OpenDialogueWithNpc("npc_civilian_nadia");
            LureBaitOption[] options = civilian.Profile.lureBaits;
            int matchingIndex = -1;
            for (int i = 0; i < options.Length; i++)
            {
                if (options[i] != null && options[i].isCorrectMatch) { matchingIndex = i; break; }
            }

            Assert.GreaterOrEqual(matchingIndex, 0, "Civilian must have a matching bait option.");
            rig.Session.SelectLureBaitForActiveNpc(matchingIndex);
            rig.Player.TeleportTo(new Vector3(2f, 0f, 5f), 0f);
            float initialDistance = Vector3.Distance(civilian.WorldPosition, rig.Player.WorldPosition);
            civilian.Tick(0.5f);
            float followedDistance = Vector3.Distance(civilian.WorldPosition, rig.Player.WorldPosition);
            Assert.Less(followedDistance, initialDistance, "A successfully lured civilian must walk toward the moving player.");
            Assert.AreEqual(GamePhase.LureLeadingToAlley, rig.Session.CurrentPhase);
        }

        [Test]
        public void PublicCombatViolation_InTownDistrict_TriggersImmediateLose()
        {
            rig.Session.RestartGame();

            GameEndReason reason = GameEndReason.None;
            bool won = true;
            GameEvents.OnGameEnded += (w, r, _) =>
            {
                won = w;
                reason = r;
            };

            rig.Interaction.ProcessTownAttackInput();

            Assert.IsFalse(won);
            Assert.AreEqual(GameEndReason.PublicCombatViolation, reason);
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);
        }

        [Test]
        public void AlleyCombat_KillCivilianTriggersLose_KillSpyTriggersWin_WithTier3BuffAndAlleyBounds()
        {
            // 1. Lure Civilian Ivan & defeat -> KilledCivilian Lose (verifies Alley X bounds up to 24.0!)
            rig.Session.RestartGame();
            GameEndReason reason = GameEndReason.None;
            bool won = true;
            GameEvents.OnGameEnded += (w, r, _) =>
            {
                won = w;
                reason = r;
            };

            TownNpcAgent ivan = rig.Session.FindNpcAgentById("npc_civilian_ivan");
            rig.Session.OpenDialogueWithNpc("npc_civilian_ivan");
            rig.Session.SelectLureBaitForActiveNpc(0); // Match for Ivan
            WalkEscortIntoAlley(ivan);
            Assert.AreEqual(GamePhase.AlleyCombat, rig.Session.CurrentPhase);

            // Move player toward enemy at X=21.2 (> legacy 18.0!) and verify player advances past 18.0
            rig.Combat.SetPlayerMoveInput(Vector2.right);
            for (int i = 0; i < 30; i++)
            {
                rig.Combat.TickCombat(0.05f);
            }
            rig.Combat.SetPlayerMoveInput(Vector2.zero);
            Assert.Greater(rig.PlayerCombatant.Position.x, 18.5f);

            for (int swing = 0; swing < 10 && rig.Session.CurrentPhase == GamePhase.AlleyCombat; swing++)
            {
                rig.Combat.SubmitPlayerAction(CombatActionType.HeavyAttack);
                for (int step = 0; step < 35 && rig.Session.CurrentPhase == GamePhase.AlleyCombat; step++)
                {
                    rig.Combat.TickCombat(0.03f);
                }
            }

            Assert.IsFalse(won);
            Assert.AreEqual(GameEndReason.KilledCivilian, reason);
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);

            // 2. Restart, gather Viktor's Tier 3 Buff, lure & defeat Viktor -> AllThreatsNeutralized Win
            rig.Session.RestartGame();
            reason = GameEndReason.None;
            won = false;

            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, -0.9f), 0f);

            rig.Session.PickUpTownProp(ShelfItemType.Cigarette);
            rig.Session.GiveHeldItemToNpc("npc_spy_viktor");
            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptPickpocket("npc_spy_viktor"));
            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptPickpocket("npc_spy_viktor"));
            Assert.IsTrue(viktor.HasTier3CombatBuff);

            rig.Session.OpenDialogueWithNpc("npc_spy_viktor");
            rig.Session.SelectLureBaitForActiveNpc(1); // Match for Viktor
            WalkEscortIntoAlley(viktor);
            Assert.AreEqual(GamePhase.AlleyCombat, rig.Session.CurrentPhase);

            // Verify Tier 3 telegraph duration (0.55 + 0.45 = 1.00s) and 2.0x first hit (16 * 2 = 32 dmg)
            for (int i = 0; i < 60 && rig.EnemyCombatant.CurrentState == EnemyCombatState.Approaching; i++)
            {
                rig.Combat.TickCombat(0.05f);
            }
            Assert.AreEqual(EnemyCombatState.Telegraphing, rig.EnemyCombatant.CurrentState);
            Assert.AreEqual(1.00f, rig.EnemyCombatant.CurrentTelegraphDuration, 0.001f);

            rig.Combat.SubmitPlayerAction(CombatActionType.LightAttack);
            for (int i = 0; i < 25 && rig.PlayerCombatant.CurrentAttackPhase != PlayerCombatant.AttackPhase.Idle; i++)
            {
                rig.Combat.TickCombat(0.03f);
            }
            Assert.AreEqual(68, rig.EnemyCombatant.CurrentHp);

            // Finish Viktor off -> enters PlantingFakeIntel, then Dead-Drop -> GameOverWin
            for (int swing = 0; swing < 10 && rig.Session.CurrentPhase == GamePhase.AlleyCombat; swing++)
            {
                rig.Combat.SubmitPlayerAction(CombatActionType.HeavyAttack);
                for (int step = 0; step < 35 && rig.Session.CurrentPhase == GamePhase.AlleyCombat; step++)
                {
                    rig.Combat.TickCombat(0.03f);
                }
            }

            Assert.AreEqual(GamePhase.PlantingFakeIntel, rig.Session.CurrentPhase);
            Assert.AreEqual(GameZone.BackAlley, rig.Session.CurrentZone);
            CompleteDeadDropFakeIntel();

            Assert.IsTrue(won);
            Assert.AreEqual(GameEndReason.AllThreatsNeutralized, reason);
            Assert.AreEqual(GamePhase.GameOverWin, rig.Session.CurrentPhase);
            Assert.AreEqual(1, rig.Session.SpiesEliminatedCount);
        }

        [Test]
        public void WalkAlongEscort_NoWarp_TimeEscalatesSuspicion_SeparationAndCrouchEscalate_StallingTriggersLose_CrossingGateStartsCombat()
        {
            rig.Session.RestartGame();
            DisableSceneCollidersExcept(rig.Player.transform);
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(9.5f, 0f, 0.5f), 90f);
            rig.Player.TeleportTo(new Vector3(8.5f, 0f, 0.5f), 90f);

            EscortStatusSnapshot lastEscort = default;
            GameEvents.OnEscortStatusChanged += snap => lastEscort = snap;
            GameEndReason loseReason = GameEndReason.None;
            GameEvents.OnGameEnded += (_, r, __) => loseReason = r;

            rig.Session.OpenDialogueWithNpc("npc_spy_viktor");
            rig.Session.SelectLureBaitForActiveNpc(1); // Match

            // Verify NO teleport warp: stays in TownDistrict, gate open, player & camera unlocked
            Assert.AreEqual(GamePhase.LureLeadingToAlley, rig.Session.CurrentPhase);
            Assert.AreEqual(GameZone.TownDistrict, rig.Session.CurrentZone);
            Assert.IsFalse(rig.Player.IsMovementLocked);
            Assert.IsTrue(rig.Player.IsAlleyGateUnlocked);
            Assert.IsTrue(rig.Door.IsOpen);
            Assert.IsFalse(rig.Door.IsLocked);
            Assert.IsTrue(rig.Camera.IsCameraInputEnabled);
            Assert.IsFalse(rig.Camera.IsInAlleyFraming);
            Assert.Less(rig.Player.WorldPosition.x, 12.5f);
            Assert.AreEqual(NpcBehaviorState.WalkingToAlley, viktor.BehaviorState);
            Assert.IsTrue(lastEscort.isActive);
            Assert.AreEqual("npc_spy_viktor", rig.Session.ActiveEscortNpcId);

            // Pause & Resume during LureLeadingToAlley preserves escort state
            rig.Interaction.TriggerEscapeInTown();
            Assert.AreEqual(GamePhase.MainMenu, rig.Session.CurrentPhase);
            Assert.IsTrue(rig.Player.IsMovementLocked);
            rig.Session.ResumeActiveOperation();
            Assert.AreEqual(GamePhase.LureLeadingToAlley, rig.Session.CurrentPhase);
            Assert.IsFalse(rig.Player.IsMovementLocked);
            Assert.IsTrue(rig.Player.IsAlleyGateUnlocked);

            // Tick 2.0s walking close together: rate accelerates & suspicion climbs (never decays!)
            int suspBefore = viktor.Suspicion;
            float baseRate = lastEscort.currentRatePerSec;
            for (int i = 0; i < 20; i++)
            {
                viktor.Tick(0.1f);
                rig.Session.TickSession(0.1f);
            }
            Assert.Greater(viktor.Suspicion, suspBefore);
            Assert.Greater(lastEscort.currentRatePerSec, baseRate);
            Assert.IsFalse(lastEscort.isTooFar);
            Assert.IsFalse(lastEscort.isPlayerActingShady);

            // Crouch + separate > 5.5m -> rate multiplies by 1.85x and flags trigger
            rig.Player.TeleportTo(new Vector3(-3.0f, 0f, 0.0f), 90f);
            rig.Player.SetCrouching(true);
            viktor.Tick(0.2f);
            rig.Session.TickSession(0.2f);
            Assert.IsTrue(lastEscort.isTooFar);
            Assert.IsTrue(lastEscort.isPlayerActingShady);
            Assert.Greater(lastEscort.currentRatePerSec, baseRate * 1.8f);

            // Stall until suspicion hits 100 -> SuspicionMaxed Lose
            for (int i = 0; i < 200 && rig.Session.CurrentPhase == GamePhase.LureLeadingToAlley; i++)
            {
                viktor.Tick(0.1f);
                rig.Session.TickSession(0.1f);
            }
            Assert.AreEqual(GamePhase.GameOverLose, rig.Session.CurrentPhase);
            Assert.AreEqual(GameEndReason.MissionFailed, loseReason, "A spy reaching the suspicion cap is caught and ends the mission immediately.");
            Assert.IsFalse(lastEscort.isActive);

            // Restart, test fountain obstacle skirt + physical walk through gate (X >= 13.8 / 13.6) -> AlleyCombat
            rig.Session.RestartGame();
            viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(-3.2f, 0f, 0f), 90f);
            rig.Player.TeleportTo(new Vector3(4.2f, 0f, 0f), 90f);
            rig.Session.OpenDialogueWithNpc("npc_spy_viktor");
            rig.Session.SelectLureBaitForActiveNpc(1);

            for (int i = 0; i < 35; i++)
            {
                viktor.Tick(0.1f);
                float r = new Vector2(viktor.WorldPosition.x, viktor.WorldPosition.z).magnitude;
                Assert.GreaterOrEqual(r, 2.24f, "Escort NPC must skirt around Central Fountain (r=2.25m).");
            }
            Assert.Greater(viktor.WorldPosition.x, 0.5f, "Escort NPC must not stall behind Central Fountain.");

            viktor.SetPoseForTest(new Vector3(11.2f, 0f, 1.4f), 90f);
            rig.Player.TeleportTo(new Vector3(14.1f, 0f, 0.0f), 90f);
            for (int i = 0; i < 40 && rig.Session.CurrentPhase == GamePhase.LureLeadingToAlley; i++)
            {
                viktor.Tick(0.1f);
                rig.Session.TickSession(0.1f);
            }

            Assert.AreEqual(GameZone.BackAlley, rig.Session.CurrentZone);
            Assert.AreEqual(GamePhase.AlleyCombat, rig.Session.CurrentPhase);
            Assert.IsTrue(rig.Camera.IsInAlleyFraming);
            Assert.IsFalse(rig.Door.IsOpen);
            Assert.IsTrue(rig.Door.IsLocked);
            Assert.IsFalse(lastEscort.isActive);
        }

        [Test]
        public void StaringAndTailingSuspicion_InsideVisionConePastGraceRaisesSuspicion_CrouchMultiplies_ActingCasualAndBehindBackDecayCleanly()
        {
            rig.Session.RestartGame();
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.ModifyStats(-viktor.Suspicion, 0);
            Assert.AreEqual(0, viktor.Suspicion);

            // First 2.2s grace period standing 3.0m directly inside Viktor's vision cone -> suspicion stays 0
            for (int i = 0; i < 22; i++)
            {
                rig.Player.TeleportTo(viktor.WorldPosition + viktor.Forward * 3.0f, 180f);
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(0, viktor.Suspicion);

            // Next 2.0s staring -> 5.0/s -> +10 -> 10
            for (int i = 0; i < 20; i++)
            {
                rig.Player.TeleportTo(viktor.WorldPosition + viktor.Forward * 3.0f, 180f);
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(10, viktor.Suspicion);

            // Crouch inside cone -> 5.0 * 1.6 = 8.0/s -> +16 in 2.0s -> 26
            rig.Player.SetCrouching(true);
            for (int i = 0; i < 20; i++)
            {
                rig.Player.TeleportTo(viktor.WorldPosition + viktor.Forward * 3.0f, 180f);
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(26, viktor.Suspicion);

            // Press [Space] Act Casual -> auto-stands up & halts staring suspicion even 3.0m in front!
            rig.Session.SetPlayerActingCasual(true);
            Assert.IsTrue(rig.Player.IsActingCasual);
            Assert.IsFalse(rig.Player.IsCrouching);
            for (int i = 0; i < 20; i++)
            {
                rig.Player.TeleportTo(viktor.WorldPosition + viktor.Forward * 3.0f, 180f);
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(26, viktor.Suspicion);

            // Move out of sight & stop Acting Casual -> after 4.0s delay, Suspicion decays cleanly
            rig.Session.SetPlayerActingCasual(false);
            rig.Player.TeleportTo(new Vector3(0.0f, 0f, -11.5f), 0f);
            for (int i = 0; i < 80; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.Less(viktor.Suspicion, 20);
        }

        [Test]
        public void PostPluckTurnAround_Instant180DegreeScrutiny_ActCasualBluffsZeroSuspicion_FailingToBluffSpikesSuspicion()
        {
            // Branch 1: Behind-back [F] triggers instant 180 turnaround + [Space] Act Casual bluffs cleanly
            rig.Session.RestartGame();
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f); // Facing +Z
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, -1.0f), 0f);
            rig.Player.SetCrouching(true);

            PostPluckScrutinySnapshot lastScrutiny = default;
            GameEvents.OnPostPluckScrutinyUpdated += snap => lastScrutiny = snap;
            bool casualEventReceived = false;
            GameEvents.OnPlayerActCasualChanged += state => casualEventReceived = state;

            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptPluckHair("npc_spy_viktor"));
            Assert.AreEqual(NpcBehaviorState.PostPluckScrutiny, viktor.BehaviorState);
            Assert.IsTrue(rig.Audio.PlayedCues.Contains(AudioCueType.NpcStartledTurn));
            Assert.IsTrue(lastScrutiny.isActive);
            Assert.AreEqual("npc_spy_viktor", lastScrutiny.npcId);

            // Instant 180 turnaround facing -Z toward player
            Vector3 toPlayer = (rig.Player.WorldPosition - viktor.WorldPosition).normalized;
            Assert.Greater(Vector3.Dot(viktor.Forward, toPlayer), 0.99f);

            // Within 1.1s grace -> suspicion stays 20
            for (int i = 0; i < 5; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(20, viktor.Suspicion);

            // Press [Space] to Act Casual -> auto-stands up, plays ActCasual cue, and stays locked ON during scrutiny
            rig.Player.TriggerActCasualInput();
            Assert.IsTrue(rig.Player.IsActingCasual);
            Assert.IsTrue(casualEventReceived);
            Assert.IsFalse(rig.Player.IsCrouching);
            Assert.IsTrue(rig.Audio.PlayedCues.Contains(AudioCueType.ActCasual));

            rig.Player.TriggerActCasualInput(); // Pressing [Space] again mid-scrutiny must NOT drop cover
            Assert.IsTrue(rig.Player.IsActingCasual);

            // Casual walk uses playerCasualWalkSpeed = 2.0 m/s
            rig.Camera.SetYawPitch(0f, 22f);
            rig.Player.TickMovement(Vector2.up, sprintHeld: true, deltaTime: 0.1f);
            Assert.AreEqual(2.0f, rig.Player.CurrentSpeed, 0.01f);
            Assert.IsFalse(rig.Player.IsSprinting);

            // Wait out remaining scrutiny (2.7s -> total 3.2s) -> 0 suspicion added, BluffSuccess cue plays
            for (int i = 0; i < 27; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.AreEqual(20, viktor.Suspicion);
            Assert.IsFalse(lastScrutiny.isActive);
            Assert.AreNotEqual(NpcBehaviorState.PostPluckScrutiny, viktor.BehaviorState);
            Assert.IsTrue(rig.Audio.PlayedCues.Contains(AudioCueType.BluffSuccess));
            Assert.IsFalse(rig.Player.IsActingCasual);

            // Branch 2: Failing to Act Casual past 1.1s grace spikes suspicion rapidly at 22.0/s
            rig.Session.RestartGame();
            viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, -1.0f), 0f);

            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptPluckHair("npc_spy_viktor"));
            for (int i = 0; i < 11; i++)
            {
                viktor.Tick(0.1f); // Exact 1.1s grace -> still 20
            }
            Assert.AreEqual(20, viktor.Suspicion);

            for (int i = 0; i < 22; i++)
            {
                viktor.Tick(0.1f);
            }
            Assert.Greater(viktor.Suspicion, 60);
            Assert.IsTrue(rig.Audio.PlayedCues.Contains(AudioCueType.SuspicionAlert));
            Assert.IsFalse(lastScrutiny.isActive);
        }

        [Test]
        public void DossierIntelVerdictTagging_SetsRealFakeUnverified_EmitsEventsAndResetsOnRestart()
        {
            rig.Session.RestartGame();

            string lastTaggedNpc = string.Empty;
            IntelVerdictTag lastTag = IntelVerdictTag.Unverified;
            int tagEvents = 0;
            GameEvents.OnIntelVerdictTagged += (id, tag) =>
            {
                lastTaggedNpc = id;
                lastTag = tag;
                tagEvents++;
            };

            Assert.AreEqual(IntelVerdictTag.Unverified, rig.Session.GetResidentIntelVerdict("npc_civilian_ivan"));
            Assert.AreEqual(IntelVerdictTag.Unverified, rig.Session.GetResidentIntelVerdict("npc_spy_viktor"));

            rig.Session.SetResidentIntelVerdict("npc_civilian_ivan", IntelVerdictTag.Real);
            rig.Session.SetResidentIntelVerdict("npc_spy_viktor", IntelVerdictTag.Fake);
            Assert.AreEqual(IntelVerdictTag.Real, rig.Session.GetResidentIntelVerdict("npc_civilian_ivan"));
            Assert.AreEqual(IntelVerdictTag.Fake, rig.Session.GetResidentIntelVerdict("npc_spy_viktor"));
            Assert.AreEqual("npc_spy_viktor", lastTaggedNpc);
            Assert.AreEqual(IntelVerdictTag.Fake, lastTag);
            Assert.AreEqual(2, tagEvents);

            rig.Session.SetResidentIntelVerdict("npc_spy_viktor", IntelVerdictTag.Unverified);
            Assert.AreEqual(IntelVerdictTag.Unverified, rig.Session.GetResidentIntelVerdict("npc_spy_viktor"));

            rig.Session.RestartGame();
            Assert.AreEqual(IntelVerdictTag.Unverified, rig.Session.GetResidentIntelVerdict("npc_civilian_ivan"));
            Assert.AreEqual(IntelVerdictTag.Unverified, rig.Session.GetResidentIntelVerdict("npc_spy_viktor"));
        }

        [Test]
        public void PlantingFakeIntel_AfterSpyDefeat_ConfinesToAlley_DeadDropPromptAndTransmitTriggersWin()
        {
            rig.Session.RestartGame();
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            rig.Session.OpenDialogueWithNpc("npc_spy_viktor");
            rig.Session.SelectLureBaitForActiveNpc(1);
            WalkEscortIntoAlley(viktor);

            FakeIntelStageSnapshot lastFakeIntel = default;
            GameEvents.OnFakeIntelStageUpdated += snap => lastFakeIntel = snap;
            InteractionPromptSnapshot lastPrompt = default;
            GameEvents.OnInteractionPromptChanged += snap => lastPrompt = snap;
            GameEndReason winReason = GameEndReason.None;
            bool didWin = false;
            GameEvents.OnGameEnded += (w, r, _) =>
            {
                didWin = w;
                winReason = r;
            };

            rig.Session.CompleteAlleyCombat(true);

            Assert.AreEqual(GamePhase.PlantingFakeIntel, rig.Session.CurrentPhase);
            Assert.AreEqual(GameZone.BackAlley, rig.Session.CurrentZone);
            Assert.IsTrue(lastFakeIntel.isActive);
            Assert.IsFalse(lastFakeIntel.isNearDeadDrop);
            Assert.IsFalse(rig.Player.IsMovementLocked);
            Assert.IsTrue(rig.Player.IsConfinedToBackAlley);
            Assert.IsFalse(rig.Camera.IsInAlleyFraming);
            Assert.IsTrue(rig.Camera.IsCameraInputEnabled);

            // Clamped strictly inside Back Alley [14.0..23.8, -4.2..4.2]
            rig.Player.TeleportTo(new Vector3(10.0f, 0f, 0f), 90f);
            Assert.GreaterOrEqual(rig.Player.WorldPosition.x, 14.0f - 0.01f);

            // Pause & Resume restores PlantingFakeIntel cleanly
            rig.Interaction.TriggerEscapeInTown();
            Assert.AreEqual(GamePhase.MainMenu, rig.Session.CurrentPhase);
            rig.Session.ResumeActiveOperation();
            Assert.AreEqual(GamePhase.PlantingFakeIntel, rig.Session.CurrentPhase);
            Assert.IsFalse(rig.Player.IsMovementLocked);
            Assert.IsTrue(rig.Player.IsConfinedToBackAlley);

            // Walk near Back Alley Dead-Drop (23.0, 0, 2.8)
            rig.Player.TeleportTo(new Vector3(22.2f, 0f, 2.8f), 90f);
            rig.Interaction.TickInteraction(0.016f);
            Assert.IsTrue(lastFakeIntel.isNearDeadDrop);
            Assert.IsTrue(lastPrompt.hasPrompt);
            Assert.AreEqual(InteractableKind.FakeIntelDeadDrop, lastPrompt.kind);
            Assert.AreEqual("[E] วางข่าวกรองปลอม", lastPrompt.primaryPrompt);
            Assert.IsFalse(lastPrompt.primaryPrompt.Contains("\\u0E") || lastPrompt.primaryPrompt.Contains("Ã") || lastPrompt.primaryPrompt.Contains("à¸"),
                $"Dead-drop prompt contains mojibake: {lastPrompt.primaryPrompt}");

            // Press [E] -> transmits Fake Intel -> GameOverWin
            rig.Interaction.TriggerPrimaryInteract();
            Assert.IsTrue(didWin);
            Assert.AreEqual(GameEndReason.AllThreatsNeutralized, winReason);
            Assert.AreEqual(GamePhase.GameOverWin, rig.Session.CurrentPhase);
            Assert.IsFalse(lastFakeIntel.isActive);
            Assert.IsTrue(rig.Player.IsMovementLocked);
            Assert.IsFalse(rig.Player.IsConfinedToBackAlley);
            Assert.IsFalse(rig.Session.HasActiveOperation);
            Assert.IsTrue(rig.Audio.PlayedCues.Contains(AudioCueType.FakeIntelSent));
            Assert.IsTrue(rig.Audio.PlayedCues.Contains(AudioCueType.Victory));
        }

        [Test]
        public void RestartGame_FullyResetsAllSixNpcsPlayerPropsGateCameraAndCombat()
        {
            rig.Session.RestartGame();

            // Mutate state across NPCs, Player, Props, Door, Camera, and Combat
            rig.Player.SetCrouching(true);
            rig.Session.PickUpTownProp(ShelfItemType.Newspaper);
            TownNpcAgent viktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            viktor.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            rig.Player.TeleportTo(new Vector3(5.8f, 0f, -0.9f), 0f);
            Assert.AreEqual(StealAttemptOutcome.Success, rig.Session.AttemptPluckHair("npc_spy_viktor"));

            rig.Session.OpenDialogueWithNpc("npc_spy_viktor");
            rig.Session.SelectLureBaitForActiveNpc(1);
            WalkEscortIntoAlley(viktor);
            Assert.AreEqual(GamePhase.AlleyCombat, rig.Session.CurrentPhase);
            Assert.IsTrue(rig.Combat.IsCombatActive);
            rig.Session.SetResidentIntelVerdict("npc_spy_viktor", IntelVerdictTag.Fake);

            // Full restart
            rig.Session.RestartGame();

            Assert.AreEqual(GamePhase.TownExploration, rig.Session.CurrentPhase);
            Assert.AreEqual(GameZone.TownDistrict, rig.Session.CurrentZone);
            Assert.AreEqual(ShelfItemType.None, rig.Session.HeldPropItem);
            Assert.AreEqual(ShelfItemType.None, rig.Player.HeldPropItem);
            Assert.IsFalse(rig.Player.IsCrouching);
            Assert.IsFalse(rig.Player.IsActingCasual);
            Assert.IsFalse(rig.Player.IsConfinedToBackAlley);
            Assert.IsFalse(rig.Player.IsMovementLocked);
            Assert.IsFalse(rig.Player.IsAlleyGateUnlocked);
            Assert.IsFalse(rig.Session.GetEscortSnapshot().isActive);
            Assert.IsFalse(rig.Session.GetScrutinySnapshot().isActive);
            Assert.IsFalse(rig.Session.GetFakeIntelSnapshot().isActive);
            Assert.AreEqual(IntelVerdictTag.Unverified, rig.Session.GetResidentIntelVerdict("npc_spy_viktor"));
            Assert.Less(Vector3.Distance(rig.Player.WorldPosition, new Vector3(0f, 0f, -11.5f)), 0.05f);

            Assert.IsFalse(rig.Door.IsOpen);
            Assert.IsTrue(rig.Door.IsLocked);
            Assert.IsFalse(rig.Camera.IsInAlleyFraming);
            Assert.IsFalse(rig.Combat.IsCombatActive);
            Assert.IsTrue(rig.CombatVisual.ResetCalledCount > 0);
            Assert.AreEqual(0, rig.Session.GetCollectedIntel().Count);
            Assert.AreEqual(0, rig.Session.SpiesEliminatedCount);
            Assert.AreEqual(6, rig.Session.TownNpcs.Count);

            TownNpcAgent resetIvan = rig.Session.FindNpcAgentById("npc_civilian_ivan");
            TownNpcAgent resetNadia = rig.Session.FindNpcAgentById("npc_civilian_nadia");
            TownNpcAgent resetViktor = rig.Session.FindNpcAgentById("npc_spy_viktor");
            TownNpcAgent resetBoris = rig.Session.FindNpcAgentById("npc_civilian_boris");
            TownNpcAgent resetElena = rig.Session.FindNpcAgentById("npc_civilian_elena");
            TownNpcAgent resetDmitri = rig.Session.FindNpcAgentById("npc_civilian_dmitri");

            Assert.AreEqual(10, resetIvan.Suspicion);
            Assert.AreEqual(10, resetNadia.Suspicion);
            Assert.AreEqual(20, resetViktor.Suspicion);
            Assert.AreEqual(10, resetBoris.Suspicion);
            Assert.AreEqual(15, resetElena.Suspicion);
            Assert.AreEqual(10, resetDmitri.Suspicion);

            Assert.IsFalse(resetViktor.HairPlucked);
            Assert.IsFalse(resetViktor.PocketEvidenceStolen);
            Assert.IsFalse(resetViktor.WeaponIntelStolen);
            Assert.IsFalse(resetViktor.HasTier3CombatBuff);
            Assert.IsFalse(resetViktor.IsEliminated);
            Assert.AreEqual(NpcBehaviorState.Patrolling, resetViktor.BehaviorState);
            Assert.Less(Vector3.Distance(resetViktor.WorldPosition, new Vector3(5.8f, 0f, 0.5f)), 0.05f);
            Assert.Less(Vector3.Distance(resetBoris.WorldPosition, new Vector3(4.5f, 0f, -8.5f)), 0.05f);
            Assert.Less(Vector3.Distance(resetElena.WorldPosition, new Vector3(8.6f, 0f, 7.4f)), 0.05f);
            Assert.Less(Vector3.Distance(resetDmitri.WorldPosition, new Vector3(-4.8f, 0f, -7.8f)), 0.05f);
        }

        private void WalkEscortIntoAlley(TownNpcAgent npc)
        {
            Assert.AreEqual(GamePhase.LureLeadingToAlley, rig.Session.CurrentPhase);
            Vector3 startPos = npc.WorldPosition;
            if (startPos.x < 10.5f)
            {
                npc.SetPoseForTest(new Vector3(11.0f, 0f, 0.4f), 90f);
            }

            rig.Player.TeleportTo(new Vector3(14.0f, 0f, 0.0f), 90f);
            for (int i = 0; i < 60 && rig.Session.CurrentPhase == GamePhase.LureLeadingToAlley; i++)
            {
                npc.Tick(0.1f);
                rig.Session.TickSession(0.1f);
            }

            Assert.AreEqual(GamePhase.AlleyCombat, rig.Session.CurrentPhase);
        }

        private void CompleteDeadDropFakeIntel()
        {
            Assert.AreEqual(GamePhase.PlantingFakeIntel, rig.Session.CurrentPhase);
            rig.Player.TeleportTo(new Vector3(22.2f, 0f, 2.8f), 90f);
            rig.Interaction.TickInteraction(0.016f);
            rig.Interaction.TriggerPrimaryInteract();
        }

        private TownTestRig CreateRig(bool useTownConfig)
        {
            GameObject root = TrackGameObject(new GameObject("MindGame_TownEditModeTestRig"));

            Transform playerSpawn = CreateMarker(root.transform, "PlayerSpawn", new Vector3(0f, 0f, -11.5f));
            Transform alleyPlayerSpawn = CreateMarker(root.transform, "AlleyPlayerSpawn", new Vector3(16.2f, 0f, 0f));
            Transform alleyEnemySpawn = CreateMarker(root.transform, "AlleyEnemySpawn", new Vector3(21.2f, 0f, 0f));
            Transform alleyCamAnchor = CreateMarker(root.transform, "CameraAnchor_Alley", new Vector3(19.0f, 5.4f, -7.2f));
            alleyCamAnchor.rotation = Quaternion.Euler(36.0f, 0f, 0f);

            MockDoorController door = root.AddComponent<MockDoorController>();
            MockCombatVisualController combatVisual = root.AddComponent<MockCombatVisualController>();
            MockAudioService audio = root.AddComponent<MockAudioService>();
            ServiceRegistry.Register<IAudioService>(audio);

            MockTownProp propCoffee = CreatePropMock(root.transform, ShelfItemType.Coffee, "Coffee", new Vector3(-10.0f, 1.18f, 0.5f));
            MockTownProp propNewspaper = CreatePropMock(root.transform, ShelfItemType.Newspaper, "Newspaper", new Vector3(0.0f, 1.14f, 10.4f));
            MockTownProp propCigarette = CreatePropMock(root.transform, ShelfItemType.Cigarette, "Cigarette", new Vector3(-8.3f, 1.15f, -9.8f));

            GameObject camGo = TrackGameObject(new GameObject("TownMainCamera"));
            camGo.transform.SetParent(root.transform);
            Camera mainCam = camGo.AddComponent<Camera>();
            TownCameraController townCam = camGo.AddComponent<TownCameraController>();

            GameObject playerGo = TrackGameObject(new GameObject("TownPlayer"));
            playerGo.transform.SetParent(root.transform);
            playerGo.AddComponent<CapsuleCollider>();
            TownPlayerController townPlayer = playerGo.AddComponent<TownPlayerController>();

            TownNpcAgent ivanAgent = CreateNpcAgent(root.transform, "NPC_Ivan");
            TownNpcAgent nadiaAgent = CreateNpcAgent(root.transform, "NPC_Nadia");
            TownNpcAgent viktorAgent = CreateNpcAgent(root.transform, "NPC_Viktor");
            TownNpcAgent borisAgent = CreateNpcAgent(root.transform, "NPC_Boris");
            TownNpcAgent elenaAgent = CreateNpcAgent(root.transform, "NPC_Elena");
            TownNpcAgent dmitriAgent = CreateNpcAgent(root.transform, "NPC_Dmitri");
            TownNpcAgent[] allAgents = { ivanAgent, nadiaAgent, viktorAgent, borisAgent, elenaAgent, dmitriAgent };

            GameObject combatPlayerGo = TrackGameObject(new GameObject("PlayerCombatant"));
            combatPlayerGo.transform.SetParent(root.transform);
            CapsuleCollider playerHurtbox = combatPlayerGo.AddComponent<CapsuleCollider>();
            PlayerCombatant playerCombatant = combatPlayerGo.AddComponent<PlayerCombatant>();
            playerCombatant.ConfigureReferences(playerHurtbox);

            GameObject combatEnemyGo = TrackGameObject(new GameObject("EnemyCombatant"));
            combatEnemyGo.transform.SetParent(root.transform);
            CapsuleCollider enemyHurtbox = combatEnemyGo.AddComponent<CapsuleCollider>();
            EnemyCombatant enemyCombatant = combatEnemyGo.AddComponent<EnemyCombatant>();
            enemyCombatant.ConfigureReferences(enemyHurtbox);

            TownMissionSessionController session = root.AddComponent<TownMissionSessionController>();
            TownInteractionController interaction = root.AddComponent<TownInteractionController>();
            StealthExtractionController stealth = root.AddComponent<StealthExtractionController>();
            CutsceneDirectorController cutscene = root.AddComponent<CutsceneDirectorController>();
            BackroomCombatController combat = root.AddComponent<BackroomCombatController>();

            NpcQueueConfigSO townCfg = null;
            ChapterCatalogSO chapterCatalog = null;
            CombatConfigSO combatCfg = TrackScriptableObject(ScriptableObject.CreateInstance<CombatConfigSO>());
            DefaultSampleNpcFactory.ApplyDefaultCombatTuning(combatCfg);

            if (useTownConfig)
            {
                NpcProfileSO ivanSo = TrackScriptableObject(ScriptableObject.CreateInstance<NpcProfileSO>());
                ivanSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianIvan());

                NpcProfileSO nadiaSo = TrackScriptableObject(ScriptableObject.CreateInstance<NpcProfileSO>());
                nadiaSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianNadia());

                NpcProfileSO viktorSo = TrackScriptableObject(ScriptableObject.CreateInstance<NpcProfileSO>());
                viktorSo.ApplyData(DefaultSampleNpcFactory.CreateSpyViktor());

                NpcProfileSO borisSo = TrackScriptableObject(ScriptableObject.CreateInstance<NpcProfileSO>());
                borisSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianBoris());

                NpcProfileSO elenaSo = TrackScriptableObject(ScriptableObject.CreateInstance<NpcProfileSO>());
                elenaSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianElena());

                NpcProfileSO dmitriSo = TrackScriptableObject(ScriptableObject.CreateInstance<NpcProfileSO>());
                dmitriSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianDmitri());

                townCfg = TrackScriptableObject(ScriptableObject.CreateInstance<NpcQueueConfigSO>());
                DefaultSampleNpcFactory.ApplyDefaultTownDistrictTuning(townCfg);
                townCfg.npcProfiles.Add(ivanSo);
                townCfg.npcProfiles.Add(nadiaSo);
                townCfg.npcProfiles.Add(viktorSo);
                townCfg.npcProfiles.Add(borisSo);
                townCfg.npcProfiles.Add(elenaSo);
                townCfg.npcProfiles.Add(dmitriSo);

                chapterCatalog = TrackScriptableObject(ScriptableObject.CreateInstance<ChapterCatalogSO>());
                chapterCatalog.chapters = DefaultSampleNpcFactory.CreateDefaultChapterCatalog();
            }

            townCam.ConfigureReferences(mainCam, townPlayer.transform, alleyCamAnchor, 54f, 48f);
            townPlayer.ConfigureReferences(townCfg, townCam);
            stealth.ConfigureReferences(session);
            cutscene.ConfigureReferences(townCam);

            for (int i = 0; i < allAgents.Length; i++)
            {
                MockTownNpcVisual mockVisual = allAgents[i].GetComponent<MockTownNpcVisual>();
                allAgents[i].ConfigureReferences(session, mockVisual);
            }

            combat.ConfigureTownReferences(
                session,
                combatCfg,
                playerCombatant,
                enemyCombatant,
                alleyPlayerSpawn,
                alleyEnemySpawn,
                combatVisual,
                townCam);

            interaction.ConfigureReferences(
                session,
                townPlayer,
                combat,
                new MonoBehaviour[] { propCoffee, propNewspaper, propCigarette },
                allAgents);

            session.ConfigureReferences(
                townCfg,
                combatCfg,
                townPlayer,
                interaction,
                stealth,
                combat,
                allAgents,
                playerSpawn,
                alleyPlayerSpawn,
                alleyEnemySpawn,
                door,
                townCam,
                combatVisual,
                startAutomatically: false,
                chapterCatalogAsset: chapterCatalog,
                cutsceneDirectorComponent: cutscene);

            return new TownTestRig
            {
                Session = session,
                Player = townPlayer,
                Camera = townCam,
                MainCamera = mainCam,
                Interaction = interaction,
                Cutscene = cutscene,
                Combat = combat,
                PlayerCombatant = playerCombatant,
                EnemyCombatant = enemyCombatant,
                Door = door,
                CombatVisual = combatVisual,
                Audio = audio,
                PropCoffee = propCoffee
            };
        }

        private TownNpcAgent CreateNpcAgent(Transform parent, string name)
        {
            GameObject go = TrackGameObject(new GameObject(name));
            go.transform.SetParent(parent);
            go.AddComponent<MockTownNpcVisual>();
            return go.AddComponent<TownNpcAgent>();
        }

        private Transform CreateMarker(Transform parent, string objectName, Vector3 position)
        {
            GameObject obj = TrackGameObject(new GameObject(objectName));
            obj.transform.SetParent(parent);
            obj.transform.position = position;
            return obj.transform;
        }

        private MockTownProp CreatePropMock(Transform parent, ShelfItemType itemType, string label, Vector3 worldPos)
        {
            GameObject obj = TrackGameObject(new GameObject("TownProp_" + label));
            obj.transform.SetParent(parent);
            obj.transform.position = worldPos;
            MockTownProp prop = obj.AddComponent<MockTownProp>();
            prop.ItemType = itemType;
            prop.PropLabel = label;
            return prop;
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

        private sealed class TownTestRig
        {
            public TownMissionSessionController Session;
            public TownPlayerController Player;
            public TownCameraController Camera;
            public Camera MainCamera;
            public TownInteractionController Interaction;
            public CutsceneDirectorController Cutscene;
            public BackroomCombatController Combat;
            public PlayerCombatant PlayerCombatant;
            public EnemyCombatant EnemyCombatant;
            public MockDoorController Door;
            public MockCombatVisualController CombatVisual;
            public MockAudioService Audio;
            public MockTownProp PropCoffee;
        }

        private sealed class MockTownNpcVisual : MonoBehaviour, ITownNpcVisualController
        {
            public void ApplyProfileAppearance(NpcProfileData profile) { }
            public void UpdateDiegeticState(NpcBehaviorState behavior, AttentionState attention, int suspicion, bool behindStealthReady, bool isEliminated) { }
            public void UpdateVisionConeGeometry(float range, float halfAngleDegrees) { }
            public void PlayReactionFlash(bool positive) { }
        }

        private sealed class MockTownProp : MonoBehaviour, ITownPropInteractable
        {
            public ShelfItemType ItemType { get; set; }
            public string PropLabel { get; set; }
            public Vector3 WorldPosition => transform.position;
            public bool Highlighted { get; private set; }

            public void SetHighlighted(bool highlighted)
            {
                Highlighted = highlighted;
            }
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
            public int ResetCalledCount { get; private set; }
            public void ConfigureEnemyAppearance(NpcProfileData profile) { }
            public void UpdateCombatants(Vector3 playerPos, Vector3 playerForward, Vector3 enemyPos, Vector3 enemyForward, bool playerBlocking, CombatActionType playerAction) { }
            public void SetEnemyTelegraph(bool active, AttackSide side, bool boostedByMindRead, float progress, bool isHeavy) { }
            public void TriggerHitFeedback(bool targetIsEnemy, bool wasParryOrStagger) { }
            public void ResetVisuals() => ResetCalledCount++;
        }

        private sealed class MockAudioService : MonoBehaviour, IAudioService
        {
            public readonly List<AudioCueType> PlayedCues = new List<AudioCueType>();
            public void PlayCue(AudioCueType cue) => PlayedCues.Add(cue);
        }
    }
}
