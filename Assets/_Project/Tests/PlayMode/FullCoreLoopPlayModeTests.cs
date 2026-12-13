using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MindGame.Core;
using MindGame.Gameplay;
using MindGame.UI;
using MindGame.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MindGame.Tests.PlayMode
{
    public sealed class FullCoreLoopPlayModeTests
    {
        private readonly List<string> capturedConsoleIssues = new List<string>();
        private GamePhase phaseOnSceneBoot;

        private TownMissionSessionController session;
        private TownPlayerController player;
        private PlayerVisualRig playerVisualRig;
        private TownCameraController townCamera;
        private TownInteractionController interaction;
        private StealthExtractionController stealth;
        private BackroomCombatController combat;
        private PlayerCombatant playerCombatant;
        private EnemyCombatant enemyCombatant;

        private LockableDoorController door;
        private CombatVisualRig combatVisualRig;
        private TownLightingController townLighting;

        private TownNpcAgent ivanAgent;
        private TownNpcAgent nadiaAgent;
        private TownNpcAgent viktorAgent;
        private TownNpcAgent borisAgent;
        private TownNpcAgent elenaAgent;
        private TownNpcAgent dmitriAgent;
        private TownNpcVisualRig ivanVisual;
        private TownNpcVisualRig nadiaVisual;
        private TownNpcVisualRig viktorVisual;

        private TownPropInteractable coffeeProp;
        private TownPropInteractable newspaperProp;
        private TownPropInteractable cigaretteProp;

        private MinimalTownHudController minimalHud;
        private DialogueInteractionView dialogueView;
        private IntelNotesOverlayView intelNotesView;
        private CombatHUDView combatHud;
        private EndStateOverlayView endOverlay;
        private MainMenuView mainMenuView;
        private ChapterSelectView chapterSelectView;
        private IntroCutsceneView introCutsceneView;
        private PlaceholderAudioService audioService;
        private RectTransform uiCanvasRect;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            capturedConsoleIssues.Clear();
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
            phaseOnSceneBoot = session.CurrentPhase;
            session.StartChapter("ch1_foundry_whisper", playCutscene: false);
            yield return null;
            yield return null;
            CacheNpcReferences();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Application.logMessageReceived -= HandleLogMessage;

            if (capturedConsoleIssues.Count > 0)
            {
                string joined = string.Join("\n", capturedConsoleIssues);
                capturedConsoleIssues.Clear();
                Assert.Fail($"Console warnings/errors/exceptions occurred during PlayMode test:\n{joined}");
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator CampaignBoot_Menu_ChapterSelect_CutsceneSkip_AndSixResidents()
        {
            Assert.AreEqual(GamePhase.MainMenu, phaseOnSceneBoot, "Scene must boot into MainMenu before an operation starts.");
            session.OpenMainMenu();
            yield return null;
            Assert.IsTrue(mainMenuView.Root.activeSelf);
            Assert.IsFalse(chapterSelectView.Root.activeSelf);
            Assert.IsFalse(introCutsceneView.Root.activeSelf);

            session.OpenChapterSelect();
            yield return null;
            Assert.AreEqual(GamePhase.ChapterSelect, session.CurrentPhase);
            Assert.IsTrue(chapterSelectView.Root.activeSelf);
            Assert.IsFalse(mainMenuView.Root.activeSelf);
            Assert.AreEqual(3, session.Chapters.Count);
            Assert.IsFalse(session.Chapters[0].isLocked);
            Assert.IsFalse(session.Chapters[1].isLocked);
            Assert.IsTrue(session.Chapters[2].isLocked);

            session.StartChapter("ch1_foundry_whisper", playCutscene: true);
            yield return null;
            Assert.AreEqual(GamePhase.IntroCutscene, session.CurrentPhase);
            Assert.IsTrue(introCutsceneView.Root.activeSelf);
            CutsceneOverlaySnapshot cutscene = session.GetCutsceneSnapshot();
            Assert.AreEqual(4, cutscene.totalBeats);
            session.AdvanceCutsceneBeat();
            yield return null;
            Assert.AreEqual(1, session.GetCutsceneSnapshot().beatIndex);
            session.SkipCutscene();
            yield return null;
            Assert.AreEqual(GamePhase.TownExploration, session.CurrentPhase);
            Assert.IsFalse(introCutsceneView.Root.activeSelf);
            Assert.IsFalse(mainMenuView.Root.activeSelf);
            Assert.IsFalse(chapterSelectView.Root.activeSelf);

            Assert.AreEqual(GamePhase.TownExploration, session.CurrentPhase);
            Assert.AreEqual(GameZone.TownDistrict, session.CurrentZone);
            Assert.AreEqual(6, session.TownNpcs.Count);
            Assert.AreEqual(1, session.TotalSpiesCount);
            Assert.AreEqual(0, session.SpiesEliminatedCount);
            Assert.AreEqual(ShelfItemType.None, session.HeldPropItem);
            Assert.AreEqual(24, audioService.SynthesizedCueCount);

            Assert.IsTrue(ServiceRegistry.TryGet(out ITownSessionController regSession));
            Assert.AreSame(session, regSession);
            Assert.IsTrue(ServiceRegistry.TryGet(out IAudioService regAudio));
            Assert.AreSame(audioService, regAudio);

            foreach (AudioCueType cue in Enum.GetValues(typeof(AudioCueType)))
            {
                Assert.IsTrue(audioService.HasClipForCue(cue), $"PlaceholderAudioService missing synthesized clip for {cue}.");
            }

            // All 6 simultaneous residents have v3 profiles.
            Assert.AreEqual("npc_civilian_ivan", ivanAgent.Profile.npcId);
            Assert.AreEqual(NpcRole.Civilian, ivanAgent.Profile.role);
            Assert.AreEqual(ShelfItemType.Coffee, ivanAgent.Profile.cravingItem);
            Assert.AreEqual(10, ivanAgent.Suspicion);
            Assert.AreEqual(15, ivanAgent.Trust);

            Assert.AreEqual("npc_civilian_nadia", nadiaAgent.Profile.npcId);
            Assert.AreEqual(NpcRole.Civilian, nadiaAgent.Profile.role);
            Assert.AreEqual(ShelfItemType.Newspaper, nadiaAgent.Profile.cravingItem);
            Assert.AreEqual(10, nadiaAgent.Suspicion);
            Assert.AreEqual(15, nadiaAgent.Trust);

            Assert.AreEqual("npc_spy_viktor", viktorAgent.Profile.npcId);
            Assert.AreEqual(NpcRole.Spy, viktorAgent.Profile.role);
            Assert.AreEqual(ShelfItemType.Cigarette, viktorAgent.Profile.cravingItem);
            Assert.AreEqual(20, viktorAgent.Suspicion);
            Assert.AreEqual(10, viktorAgent.Trust);
            Assert.AreEqual(NpcRole.Civilian, borisAgent.Profile.role);
            Assert.AreEqual(NpcRole.Civilian, elenaAgent.Profile.role);
            Assert.AreEqual(NpcRole.Civilian, dmitriAgent.Profile.role);

            // Iron Gate starts closed & locked
            Assert.IsFalse(door.IsOpen);
            Assert.IsTrue(door.IsLocked);
            Assert.AreEqual(GameZone.TownDistrict, townLighting.ActiveZone);

            // Ultra-Minimal UI Check: overlays inactive & <10% active UI area on 1920x1080
            Assert.IsTrue(minimalHud.MissionBriefRoot.activeSelf);
            Assert.IsFalse(minimalHud.IsHeldPropVisible);
            Assert.IsFalse(minimalHud.IsWorldPromptVisible);
            Assert.IsFalse(dialogueView.IsDialogueVisible);
            Assert.IsFalse(intelNotesView.IsOverlayVisible);
            Assert.IsFalse(combatHud.IsCombatHudVisible);
            Assert.IsFalse(endOverlay.IsOverlayVisible);

            float coverageWithBriefing = ComputeActiveUiCoverageFraction();
            Assert.Less(coverageWithBriefing, 0.10f, $"Active UI coverage with briefing ({coverageWithBriefing * 100f:F2}%) must be < 10%.");

            minimalHud.ClearWhisper();
            yield return null;
            Assert.IsFalse(minimalHud.IsWhisperVisible);
            float defaultCoverage = ComputeActiveUiCoverageFraction();
            Assert.Less(defaultCoverage, 0.10f, $"Default TownExploration UI coverage ({defaultCoverage * 100f:F2}%) must be < 10%.");

            session.OpenMainMenu();
            yield return null;
            Assert.IsTrue(mainMenuView.Root.activeSelf);
            session.ResumeActiveOperation();
            yield return null;
            Assert.AreEqual(GamePhase.TownExploration, session.CurrentPhase);
            Assert.IsFalse(mainMenuView.Root.activeSelf);
        }

        [UnityTest]
        public IEnumerator ChapterTwo_UsesElenaAsSpyAndViktorAsCivilian_WithChapterVisionOverride()
        {
            session.StartChapter("ch2_winter_courier", playCutscene: false);
            yield return null;
            Assert.AreEqual(GamePhase.TownExploration, session.CurrentPhase);
            Assert.AreEqual("ch2_winter_courier", session.ActiveChapterId);
            Assert.AreEqual(6, session.TownNpcs.Count);
            Assert.AreEqual(NpcRole.Spy, elenaAgent.Profile.role);
            Assert.AreEqual(NpcRole.Civilian, viktorAgent.Profile.role);
            Assert.AreEqual(11.5f, elenaAgent.EffectiveVisionRange, 0.01f);
            Assert.AreEqual(72f, elenaAgent.EffectiveVisionHalfAngle, 0.01f);
            Assert.AreEqual(1, session.TotalSpiesCount);
        }

        [UnityTest]
        public IEnumerator WiderVision_CrouchReduction_AndSuspicionDecayAfterDelay()
        {
            viktorAgent.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            Vector3 targetAtEightMeters = new Vector3(5.8f, 0f, 8.5f);
            Assert.AreEqual(10.5f, viktorAgent.EffectiveVisionRange, 0.01f);
            Assert.AreEqual(68f, viktorAgent.EffectiveVisionHalfAngle, 0.01f);
            Assert.IsTrue(viktorAgent.IsPointInVisionCone(targetAtEightMeters, 1f), "10.5m vision must detect a target at 8m.");
            Assert.IsFalse(viktorAgent.IsPointInVisionCone(targetAtEightMeters, 0.68f), "Crouch must reduce effective range to 7.14m.");

            player.TeleportTo(new Vector3(5.8f, 0f, 2.1f), 180f);
            Assert.AreEqual(StealAttemptOutcome.FailedCaughtLooking, session.AttemptPluckHair("npc_spy_viktor"));
            Assert.AreEqual(45, viktorAgent.Suspicion);
            Assert.AreEqual(4f, viktorAgent.SuspicionDecayCooldown, 0.01f);

            player.TeleportTo(new Vector3(5.8f, 0f, -1.8f), 0f);
            for (int i = 0; i < 60; i++)
            {
                viktorAgent.Tick(0.1f);
            }
            Assert.Less(viktorAgent.Suspicion, 45, "Suspicion must decay after the delay while the player stays outside the vision cone.");
            Assert.GreaterOrEqual(viktorAgent.Suspicion, 0);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TownMovementCrouchSneak_AndDialogueObserveTalkCycling()
        {
            // Movement & Crouch Sneak
            player.TeleportTo(new Vector3(-2.0f, 0f, -8.0f), 0f);
            townCamera.SetYawPitch(0f, 22f);

            player.TickMovement(Vector2.up, sprintHeld: false, deltaTime: 0.5f);
            Assert.AreEqual(4.6f, player.CurrentSpeed, 0.01f);
            Assert.AreEqual(-5.7f, player.WorldPosition.z, 0.08f);

            player.SetCrouching(true);
            yield return null;
            Assert.IsTrue(player.IsCrouching);
            Assert.AreEqual(0.68f, player.VisionRangeMultiplier, 0.001f);
            Assert.IsTrue(playerVisualRig.IsCrouchingVisual);

            player.TickMovement(Vector2.up, sprintHeld: false, deltaTime: 0.5f);
            Assert.AreEqual(2.4f, player.CurrentSpeed, 0.01f);
            Assert.AreEqual(-4.5f, player.WorldPosition.z, 0.08f);

            player.SetCrouching(false);
            yield return null;
            Assert.IsFalse(player.IsCrouching);
            Assert.IsFalse(playerVisualRig.IsCrouchingVisual);

            // Walk near Nadia and verify WorldPromptPill -> open dialogue -> cycle 3 Observe & Talk lines -> close
            nadiaAgent.SetPoseForTest(new Vector3(1.8f, 0f, 8.2f), 180f);
            player.TeleportTo(new Vector3(1.8f, 0f, 6.7f), 0f);
            yield return null;

            Assert.IsTrue(minimalHud.IsWorldPromptVisible);
            StringAssert.Contains("Nadia Morozova", minimalHud.PrimaryPromptText.text);

            interaction.TriggerPrimaryInteract();
            yield return null;

            Assert.AreEqual(GamePhase.DialogueOverlay, session.CurrentPhase);
            Assert.IsTrue(player.IsMovementLocked);
            Assert.IsTrue(dialogueView.IsDialogueVisible);
            Assert.AreEqual("Nadia Morozova", dialogueView.SpeakerNameText.text);

            dialogueView.ObserveTalkButton.onClick.Invoke();
            yield return null;
            string line0 = dialogueView.DialogueLineText.text;

            dialogueView.ObserveTalkButton.onClick.Invoke();
            yield return null;
            string line1 = dialogueView.DialogueLineText.text;

            dialogueView.ObserveTalkButton.onClick.Invoke();
            yield return null;
            string line2 = dialogueView.DialogueLineText.text;

            Assert.AreNotEqual(line0, line1);
            Assert.AreNotEqual(line1, line2);

            dialogueView.LeaveButton.onClick.Invoke();
            yield return null;

            Assert.AreEqual(GamePhase.TownExploration, session.CurrentPhase);
            Assert.IsFalse(player.IsMovementLocked);
            Assert.IsFalse(dialogueView.IsDialogueVisible);
        }

        [UnityTest]
        public IEnumerator StealthExtraction_FrontCaughtSpikesSuspicion_BehindPluckHairRevealsCraving_AndIntelNotes()
        {
            // 1. Attempt Pluck Hair & Pickpocket from FRONT inside vision cone -> CAUGHT
            viktorAgent.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f); // Facing +Z
            player.TeleportTo(new Vector3(5.8f, 0f, 2.1f), 180f); // Directly in front
            yield return null;

            StealAttemptOutcome hairCaught = session.AttemptPluckHair("npc_spy_viktor");
            yield return null;
            Assert.AreEqual(StealAttemptOutcome.FailedCaughtLooking, hairCaught);
            Assert.AreEqual(45, viktorAgent.Suspicion);
            Assert.AreEqual(NpcBehaviorState.Alerted, viktorAgent.BehaviorState);
            Assert.IsFalse(viktorAgent.HairPlucked);
            Assert.IsTrue(viktorVisual.IsSuspicionBarVisible);
            Assert.IsTrue(minimalHud.IsWhisperVisible);
            StringAssert.Contains("+25 Suspicion", minimalHud.WhisperBodyText.text);

            StealAttemptOutcome pocketCaught = session.AttemptPickpocket("npc_spy_viktor");
            yield return null;
            Assert.AreEqual(StealAttemptOutcome.FailedCaughtLooking, pocketCaught);
            Assert.AreEqual(80, viktorAgent.Suspicion);

            // 2. Sneak BEHIND Ivan -> behind stealth ring + prompt -> Pluck Hair reveals coffee craving -> Intel Notes view
            ivanAgent.SetPoseForTest(new Vector3(-7.2f, 0f, 1.2f), 90f); // Facing +X
            player.SetCrouching(true);
            player.TeleportTo(new Vector3(-8.5f, 0f, 1.2f), 90f); // 1.3m directly behind (-X)
            yield return null;

            Assert.IsTrue(ivanAgent.IsPointInBehindStealthArc(player.WorldPosition, 2.25f));
            Assert.IsFalse(ivanAgent.IsPointInVisionCone(player.WorldPosition, player.VisionRangeMultiplier));
            Assert.IsTrue(ivanVisual.IsBehindStealthRingVisible);
            Assert.IsTrue(minimalHud.IsWorldPromptVisible);
            StringAssert.Contains("[F] Pluck Hair", minimalHud.SecondaryPromptText.text);

            interaction.TriggerPluckHair();
            yield return null;

            Assert.IsTrue(ivanAgent.HairPlucked);
            Assert.AreEqual(1, session.GetCollectedIntel().Count);
            Assert.IsTrue(minimalHud.IsWhisperVisible);
            StringAssert.Contains("coffee", minimalHud.WhisperBodyText.text.ToLowerInvariant());

            // Verify Intel Notes [Tab] toggle
            GameEvents.RaiseIntelDossierToggleRequested();
            yield return null;

            Assert.IsTrue(intelNotesView.IsOverlayVisible);
            Assert.AreEqual(1, intelNotesView.EntryCount);
            StringAssert.Contains("Frostbitten Hair Strand", intelNotesView.GetFullNotesText());
            StringAssert.Contains("coffee", intelNotesView.GetFullNotesText().ToLowerInvariant());

            intelNotesView.CloseButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(intelNotesView.IsOverlayVisible);
        }

        [UnityTest]
        public IEnumerator PhysicalTownPropsPickup_GiveMatchingCravingDistracts_AndPickpocketSpyTier2AndTier3Buff()
        {
            // 1. Pick up Coffee prop -> Give to Ivan
            player.TeleportTo(new Vector3(-9.2f, 0f, 0.5f), -90f);
            yield return null;
            Assert.IsTrue(coffeeProp.IsHighlighted);
            StringAssert.Contains("Hot Coffee", minimalHud.PrimaryPromptText.text);

            interaction.TriggerPrimaryInteract();
            yield return null;
            Assert.AreEqual(ShelfItemType.Coffee, session.HeldPropItem);
            Assert.AreEqual(ShelfItemType.Coffee, playerVisualRig.CurrentHeldProp);
            Assert.IsTrue(minimalHud.IsHeldPropVisible);
            StringAssert.Contains("Coffee", minimalHud.HeldPropText.text);

            ivanAgent.SetPoseForTest(new Vector3(-7.2f, 0f, 1.2f), 90f);
            player.TeleportTo(new Vector3(-8.5f, 0f, 1.2f), 90f);
            yield return null;
            interaction.TriggerQuickGive();
            yield return null;

            Assert.AreEqual(ShelfItemType.None, session.HeldPropItem);
            Assert.AreEqual(ShelfItemType.None, playerVisualRig.CurrentHeldProp);
            Assert.IsFalse(minimalHud.IsHeldPropVisible);
            Assert.AreEqual(AttentionState.Distracted, ivanAgent.Attention);
            Assert.AreEqual(50, ivanAgent.Trust);
            Assert.AreEqual(0, ivanAgent.Suspicion);
            Assert.IsTrue(ivanVisual.IsDistractedRingVisible);

            // 2. Pick up Newspaper prop -> Give to Nadia
            player.TeleportTo(new Vector3(0.0f, 0f, 9.5f), 0f);
            yield return null;
            Assert.IsTrue(newspaperProp.IsHighlighted);
            interaction.TriggerPrimaryInteract();
            yield return null;
            Assert.AreEqual(ShelfItemType.Newspaper, session.HeldPropItem);

            nadiaAgent.SetPoseForTest(new Vector3(1.8f, 0f, 8.2f), 180f);
            player.TeleportTo(new Vector3(1.8f, 0f, 9.5f), 180f);
            yield return null;
            interaction.TriggerQuickGive();
            yield return null;

            Assert.AreEqual(AttentionState.Distracted, nadiaAgent.Attention);
            Assert.AreEqual(50, nadiaAgent.Trust);
            Assert.AreEqual(0, nadiaAgent.Suspicion);
            Assert.IsTrue(nadiaVisual.IsDistractedRingVisible);

            // 3. Pick up Cigarette prop -> verify Viktor Tier 2 locked before gift -> Give Cigarette -> Distracted -> Pickpocket #1 & #2
            player.TeleportTo(new Vector3(-7.5f, 0f, -9.8f), -90f);
            yield return null;
            Assert.IsTrue(cigaretteProp.IsHighlighted);
            interaction.TriggerPrimaryInteract();
            yield return null;
            Assert.AreEqual(ShelfItemType.Cigarette, session.HeldPropItem);
            Assert.AreEqual(ShelfItemType.Cigarette, playerVisualRig.CurrentHeldProp);

            viktorAgent.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            player.TeleportTo(new Vector3(5.8f, 0f, -0.8f), 0f);
            yield return null;

            Assert.AreEqual(StealAttemptOutcome.LockedNeedTrustOrDistraction, session.AttemptPickpocket("npc_spy_viktor"));
            Assert.IsFalse(viktorAgent.PocketEvidenceStolen);

            interaction.TriggerQuickGive();
            yield return null;

            Assert.AreEqual(AttentionState.Distracted, viktorAgent.Attention);
            Assert.AreEqual(45, viktorAgent.Trust);
            Assert.AreEqual(0, viktorAgent.Suspicion);
            Assert.IsTrue(viktorVisual.IsDistractedRingVisible);
            Assert.AreEqual(2.8f, viktorVisual.CurrentVisionRange, 0.05f);

            // Re-anchor behind distracted Viktor and extract Pickpocket #1 (Spy confirmed) & #2 (Tier 3 Buff)
            viktorAgent.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            player.TeleportTo(new Vector3(5.8f, 0f, -0.8f), 0f);
            yield return null;

            interaction.TriggerPickpocket();
            yield return null;
            Assert.IsTrue(viktorAgent.PocketEvidenceStolen);
            Assert.IsFalse(viktorAgent.WeaponIntelStolen);
            Assert.IsTrue(session.GetMissionSnapshot().spyIdentified);
            StringAssert.Contains("Ciphered Microfilm Tin", intelNotesView.GetFullNotesText());
            StringAssert.Contains("CONFIRMED SPY", intelNotesView.GetFullNotesText());

            interaction.TriggerPickpocket();
            yield return null;
            Assert.IsTrue(viktorAgent.WeaponIntelStolen);
            Assert.IsTrue(viktorAgent.HasTier3CombatBuff);
            StringAssert.Contains("Hidden Boot Sheath", intelNotesView.GetFullNotesText());
        }

        [UnityTest]
        public IEnumerator LureWrongBaitSuspicionMaxed_PublicCombatViolation_AndMatchingOldFoundryAlleyTransition()
        {
            // 1. Public Combat Violation in TownDistrict -> immediate Lose
            interaction.ProcessTownAttackInput();
            yield return null;

            Assert.AreEqual(GamePhase.GameOverLose, session.CurrentPhase);
            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("PublicCombatViolation", endOverlay.ReasonText.text);

            endOverlay.RestartButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GamePhase.TownExploration, session.CurrentPhase);
            Assert.IsFalse(endOverlay.IsOverlayVisible);

            // 2. Wrong Lure Bait x3 on Viktor (20 -> 50 -> 80 -> 100) -> SuspicionMaxed Lose
            for (int i = 0; i < 3; i++)
            {
                if (session.CurrentPhase != GamePhase.DialogueOverlay)
                {
                    session.OpenDialogueWithNpc("npc_spy_viktor");
                    yield return null;
                }

                dialogueView.LureButton.onClick.Invoke();
                yield return null;
                Assert.IsTrue(dialogueView.IsShowingLureBaits);

                dialogueView.BaitButtons[0].onClick.Invoke(); // Wrong bait for Viktor
                yield return null;
            }

            Assert.AreEqual(100, viktorAgent.Suspicion);
            Assert.AreEqual(GamePhase.GameOverLose, session.CurrentPhase);
            Assert.IsFalse(dialogueView.IsDialogueVisible);
            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("SuspicionMaxed", endOverlay.ReasonText.text);

            endOverlay.RestartButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GamePhase.TownExploration, session.CurrentPhase);

            // 3. Matching Old Foundry bait on Viktor -> LureLeadingToAlley -> Gate unlocks/re-locks -> BackAlley AlleyCombat
            bool sawLeadingPhase = false;
            void OnPhase(GamePhase phase)
            {
                if (phase == GamePhase.LureLeadingToAlley)
                {
                    sawLeadingPhase = true;
                }
            }

            GameEvents.OnPhaseChanged += OnPhase;
            try
            {
                session.OpenDialogueWithNpc("npc_spy_viktor");
                yield return null;
                dialogueView.LureButton.onClick.Invoke();
                yield return null;

                StringAssert.Contains("Old Foundry", dialogueView.BaitButtonTexts[1].text);
                dialogueView.BaitButtons[1].onClick.Invoke();
                yield return null;
            }
            finally
            {
                GameEvents.OnPhaseChanged -= OnPhase;
            }

            Assert.IsTrue(sawLeadingPhase, "Transition should emit GamePhase.LureLeadingToAlley.");
            Assert.IsFalse(dialogueView.IsDialogueVisible);
            Assert.IsTrue(player.IsAlleyGateUnlocked);
            Assert.IsFalse(door.IsOpen);
            Assert.IsTrue(door.IsLocked);
            player.TeleportTo(new Vector3(14.2f, 0f, 0f), 90f);
            yield return WaitUntilCondition(
                () => session.CurrentPhase == GamePhase.AlleyCombat,
                600,
                $"Matching bait did not lead Viktor through the alley gate (player={player.WorldPosition}, npc={viktorAgent.WorldPosition}, phase={session.CurrentPhase}).");
            Assert.AreEqual(GameZone.BackAlley, session.CurrentZone);
            Assert.AreEqual(GamePhase.AlleyCombat, session.CurrentPhase);
            Assert.IsTrue(combat.IsCombatActive);
            Assert.IsTrue(combatHud.IsCombatHudVisible);
            Assert.AreEqual(GameZone.BackAlley, townLighting.ActiveZone);
            Assert.Less(Vector3.Distance(playerCombatant.Position, new Vector3(16.2f, 0f, 0f)), 0.25f);
            Assert.Less(Vector3.Distance(enemyCombatant.Position, new Vector3(21.2f, 0f, 0f)), 0.25f);

            yield return WaitUntilCondition(
                () => townCamera.CameraTransform.position.x > 16.0f,
                160,
                $"Main Camera failed to transition to Back Alley framing (pos={townCamera.CameraTransform.position}).");
        }

        [UnityTest]
        public IEnumerator AlleyCombat_KilledCivilianLose_AndPlayerDefeatedLose()
        {
            // 1. Lure Civilian Ivan & defeat -> KilledCivilian Lose
            session.OpenDialogueWithNpc("npc_civilian_ivan");
            yield return null;
            dialogueView.LureButton.onClick.Invoke();
            yield return null;
            dialogueView.BaitButtons[0].onClick.Invoke(); // Match for Ivan
            yield return null;

            Assert.AreEqual(GamePhase.LureLeadingToAlley, session.CurrentPhase);
            player.TeleportTo(new Vector3(14.2f, 0f, 0f), 90f);
            yield return WaitUntilCondition(
                () => session.CurrentPhase == GamePhase.AlleyCombat,
                600,
                $"Ivan did not follow through the alley gate (player={player.WorldPosition}, npc={ivanAgent.WorldPosition}, phase={session.CurrentPhase}).");
            Assert.AreEqual(GamePhase.AlleyCombat, session.CurrentPhase);
            Assert.IsFalse(combatHud.MindReadBuffBadgeRoot.activeSelf);

            yield return WaitUntilCondition(
                () => enemyCombatant.CurrentState == EnemyCombatState.Telegraphing,
                220,
                "Ivan never closed distance and entered Telegraphing in Back Alley.");

            Assert.AreEqual(0.55f, enemyCombatant.CurrentTelegraphDuration, 0.02f);
            Assert.IsFalse(combatVisualRig.IsTelegraphBoosted);

            for (int i = 0; i < 4 && session.CurrentPhase == GamePhase.AlleyCombat; i++)
            {
                combatHud.HeavyAttackButton.onClick.Invoke();
                yield return WaitUntilCondition(
                    () => playerCombatant.CurrentAttackPhase == PlayerCombatant.AttackPhase.Idle || session.CurrentPhase != GamePhase.AlleyCombat,
                    160,
                    "Player Heavy Attack against Ivan stalled.");
            }

            Assert.AreEqual(GamePhase.GameOverLose, session.CurrentPhase);
            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("KilledCivilian", endOverlay.ReasonText.text);

            // 2. Restart -> Lure Spy Viktor -> let Viktor defeat idle player -> PlayerDefeated Lose
            endOverlay.RestartButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GamePhase.TownExploration, session.CurrentPhase);

            session.OpenDialogueWithNpc("npc_spy_viktor");
            yield return null;
            dialogueView.LureButton.onClick.Invoke();
            yield return null;
            dialogueView.BaitButtons[1].onClick.Invoke(); // Match for Viktor
            yield return null;

            Assert.AreEqual(GamePhase.LureLeadingToAlley, session.CurrentPhase);
            player.TeleportTo(new Vector3(14.2f, 0f, 0f), 90f);
            yield return WaitUntilCondition(
                () => session.CurrentPhase == GamePhase.AlleyCombat,
                600,
                $"Viktor did not follow through the alley gate after restart (player={player.WorldPosition}, npc={viktorAgent.WorldPosition}, phase={session.CurrentPhase}).");
            enemyCombatant.SetForcedHeavyOverride(true); // 26 dmg * 4 hits = 104 >= 100 HP
            yield return WaitUntilCondition(
                () => session.CurrentPhase == GamePhase.GameOverLose,
                650,
                "Viktor did not defeat idle player in Back Alley within timeout.");

            Assert.AreEqual(0, playerCombatant.CurrentHp);
            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("PlayerDefeated", endOverlay.ReasonText.text);
        }

        [UnityTest]
        public IEnumerator FullWinLoop_SpyViktorWithTier3Buff_ParryStagger_LightHeavy_Win_AndRestartCleanTownReset()
        {
            // 1. Pluck Hair behind Viktor
            viktorAgent.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            player.SetCrouching(true);
            player.TeleportTo(new Vector3(5.8f, 0f, -0.8f), 0f);
            yield return null;
            interaction.TriggerPluckHair();
            yield return null;
            Assert.IsTrue(viktorAgent.HairPlucked);

            // 2. Pick up physical Cigarette prop from South-West kiosk & give to Viktor
            player.SetCrouching(false);
            player.TeleportTo(new Vector3(-7.5f, 0f, -9.8f), -90f);
            yield return null;
            interaction.TriggerPrimaryInteract();
            yield return null;
            Assert.AreEqual(ShelfItemType.Cigarette, session.HeldPropItem);

            viktorAgent.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            player.TeleportTo(new Vector3(5.8f, 0f, -0.8f), 0f);
            yield return null;
            interaction.TriggerQuickGive();
            yield return null;
            Assert.AreEqual(AttentionState.Distracted, viktorAgent.Attention);

            // 3. Sneak behind distracted Viktor -> Pickpocket #1 (Spy confirmed) + Pickpocket #2 (Tier 3 Buff)
            viktorAgent.SetPoseForTest(new Vector3(5.8f, 0f, 0.5f), 0f);
            player.TeleportTo(new Vector3(5.8f, 0f, -0.8f), 0f);
            yield return null;
            interaction.TriggerPickpocket();
            yield return null;
            interaction.TriggerPickpocket();
            yield return null;

            Assert.IsTrue(viktorAgent.PocketEvidenceStolen);
            Assert.IsTrue(viktorAgent.WeaponIntelStolen);
            Assert.IsTrue(viktorAgent.HasTier3CombatBuff);

            // 4. Lure Viktor into Back Alley via Old Foundry bait
            interaction.TriggerPrimaryInteract();
            yield return null;
            Assert.AreEqual(GamePhase.DialogueOverlay, session.CurrentPhase);
            dialogueView.LureButton.onClick.Invoke();
            yield return null;
            dialogueView.BaitButtons[1].onClick.Invoke();
            yield return null;

            Assert.AreEqual(GamePhase.LureLeadingToAlley, session.CurrentPhase);
            player.TeleportTo(new Vector3(14.2f, 0f, 0f), 90f);
            yield return WaitUntilCondition(
                () => session.CurrentPhase == GamePhase.AlleyCombat,
                600,
                $"Viktor did not follow through the alley gate (player={player.WorldPosition}, npc={viktorAgent.WorldPosition}, phase={session.CurrentPhase}).");
            Assert.AreEqual(GamePhase.AlleyCombat, session.CurrentPhase);
            Assert.AreEqual(GameZone.BackAlley, session.CurrentZone);
            Assert.IsTrue(combatHud.IsCombatHudVisible);
            Assert.IsTrue(combatHud.MindReadBuffBadgeRoot.activeSelf);
            StringAssert.Contains("Right-Side Boot Knife", combatHud.MindReadBuffText.text);
            StringAssert.Contains("FIRST HIT 2.0x READY", combatHud.MindReadBuffText.text);

            // 5. Force Light strikes (14 dmg) & wait for extended Tier 3 Telegraph (1.00s)
            enemyCombatant.SetForcedHeavyOverride(false);
            yield return WaitUntilCondition(
                () => enemyCombatant.CurrentState == EnemyCombatState.Telegraphing,
                220,
                "Viktor never entered Telegraphing in Back Alley.");

            Assert.AreEqual(1.00f, enemyCombatant.CurrentTelegraphDuration, 0.02f);
            Assert.IsTrue(combatVisualRig.IsTelegraphActive);
            Assert.IsTrue(combatVisualRig.IsTelegraphBoosted);
            Assert.GreaterOrEqual(combatVisualRig.CurrentTelegraphScale.x, 1.8f);
            StringAssert.Contains("MIND-READ WARNING", combatHud.EnemyStateTelegraphText.text);
            StringAssert.Contains("RIGHT", combatHud.EnemyStateTelegraphText.text);

            // 6. Perfect Parry inside 0.28s window -> Stagger Viktor
            yield return WaitUntilCondition(
                () => enemyCombatant.TelegraphProgress >= 0.80f || enemyCombatant.CurrentState != EnemyCombatState.Telegraphing,
                220,
                "Viktor telegraph never reached parry timing window.");

            combatHud.ParryBlockButton.onClick.Invoke();
            yield return WaitUntilCondition(
                () => enemyCombatant.CurrentState == EnemyCombatState.Staggered,
                100,
                "Perfect Parry failed to Stagger Viktor.");

            Assert.AreEqual(100, playerCombatant.CurrentHp);
            Assert.IsTrue(combatVisualRig.IsEnemyStaggerWobbling);

            // 7. Light Attack while Staggered with Tier 3 2.0x First Hit -> 16 * 1.5 * 2.0 = 48 dmg (100 -> 52)
            combatHud.LightAttackButton.onClick.Invoke();
            yield return WaitUntilCondition(
                () => playerCombatant.CurrentAttackPhase == PlayerCombatant.AttackPhase.Idle && enemyCombatant.CurrentHp < 100,
                140,
                "First Light Attack against staggered Viktor did not land.");

            Assert.AreEqual(52, enemyCombatant.CurrentHp);
            Assert.IsFalse(combat.GetSnapshot().firstHitBonusAvailable);
            StringAssert.Contains("FIRST HIT USED", combatHud.MindReadBuffText.text);

            // 8. Wait for Stagger exit, then Light (16 -> 36) + Heavy (32 -> 4) + Light (kill -> WIN)
            yield return WaitUntilCondition(
                () => enemyCombatant.CurrentState != EnemyCombatState.Staggered,
                260,
                "Viktor did not exit Staggered state.");

            combatHud.LightAttackButton.onClick.Invoke();
            yield return WaitUntilCondition(
                () => playerCombatant.CurrentAttackPhase == PlayerCombatant.AttackPhase.Idle && enemyCombatant.CurrentHp < 52,
                140,
                "Second Light Attack did not land.");
            Assert.AreEqual(36, enemyCombatant.CurrentHp);

            combatHud.HeavyAttackButton.onClick.Invoke();
            yield return WaitUntilCondition(
                () => playerCombatant.CurrentAttackPhase == PlayerCombatant.AttackPhase.Idle && enemyCombatant.CurrentHp < 36,
                160,
                "Heavy Attack against Viktor did not land.");
            Assert.AreEqual(4, enemyCombatant.CurrentHp);

            combatHud.LightAttackButton.onClick.Invoke();
            yield return WaitUntilCondition(
                () => session.CurrentPhase == GamePhase.GameOverWin,
                160,
                "Defeating Spy Viktor did not transition session to GameOverWin.");

            Assert.IsTrue(endOverlay.IsOverlayVisible);
            StringAssert.Contains("WIN", endOverlay.HeaderText.text);
            StringAssert.Contains("AllThreatsNeutralized", endOverlay.ReasonText.text);
            StringAssert.Contains("Spies Neutralized: 1 / 1", endOverlay.SummaryCountersText.text);

            // 9. RestartGame() cleanly resets the entire Town District, NPCs, Door, Camera, Combat & Minimal HUD
            endOverlay.RestartButton.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.AreEqual(GamePhase.TownExploration, session.CurrentPhase);
            Assert.AreEqual(GameZone.TownDistrict, session.CurrentZone);
            Assert.AreEqual(ShelfItemType.None, session.HeldPropItem);
            Assert.AreEqual(0, session.SpiesEliminatedCount);
            Assert.AreEqual(0, session.GetCollectedIntel().Count);
            Assert.IsFalse(player.IsCrouching);
            Assert.IsFalse(player.IsMovementLocked);
            Assert.IsFalse(player.IsAlleyGateUnlocked);
            Assert.Less(Vector3.Distance(player.WorldPosition, new Vector3(0f, 0f, -11.5f)), 0.10f);

            Assert.IsFalse(door.IsOpen);
            Assert.IsTrue(door.IsLocked);
            Assert.AreEqual(GameZone.TownDistrict, townLighting.ActiveZone);
            Assert.IsFalse(townCamera.IsInAlleyFraming);
            Assert.IsFalse(combat.IsCombatActive);
            Assert.AreEqual(100, playerCombatant.CurrentHp);

            Assert.AreEqual(10, ivanAgent.Suspicion);
            Assert.AreEqual(15, ivanAgent.Trust);
            Assert.IsFalse(ivanAgent.HairPlucked);
            Assert.AreEqual(10, nadiaAgent.Suspicion);
            Assert.AreEqual(15, nadiaAgent.Trust);
            Assert.AreEqual(20, viktorAgent.Suspicion);
            Assert.AreEqual(10, viktorAgent.Trust);
            Assert.IsFalse(viktorAgent.HairPlucked);
            Assert.IsFalse(viktorAgent.PocketEvidenceStolen);
            Assert.IsFalse(viktorAgent.WeaponIntelStolen);
            Assert.IsFalse(viktorAgent.HasTier3CombatBuff);
            Assert.IsFalse(viktorAgent.IsEliminated);
            Assert.Less(Vector3.Distance(viktorAgent.WorldPosition, new Vector3(5.8f, 0f, 0.5f)), 0.35f);

            Assert.IsFalse(endOverlay.IsOverlayVisible);
            Assert.IsFalse(combatHud.IsCombatHudVisible);
            Assert.IsFalse(dialogueView.IsDialogueVisible);
            Assert.IsFalse(intelNotesView.IsOverlayVisible);
            Assert.AreEqual(0, intelNotesView.EntryCount);
        }

        private float ComputeActiveUiCoverageFraction()
        {
            float activeArea = 0f;
            for (int i = 0; i < uiCanvasRect.childCount; i++)
            {
                Transform child = uiCanvasRect.GetChild(i);
                if (child == null || !child.gameObject.activeSelf)
                {
                    continue;
                }

                RectTransform childRt = child.GetComponent<RectTransform>();
                if (childRt == null)
                {
                    continue;
                }

                float xMin = Mathf.Clamp(childRt.anchorMin.x * 1920f + childRt.offsetMin.x, 0f, 1920f);
                float xMax = Mathf.Clamp(childRt.anchorMax.x * 1920f + childRt.offsetMax.x, 0f, 1920f);
                float yMin = Mathf.Clamp(childRt.anchorMin.y * 1080f + childRt.offsetMin.y, 0f, 1080f);
                float yMax = Mathf.Clamp(childRt.anchorMax.y * 1080f + childRt.offsetMax.y, 0f, 1080f);

                if (xMax > xMin && yMax > yMin)
                {
                    activeArea += (xMax - xMin) * (yMax - yMin);
                }
            }

            return activeArea / (1920f * 1080f);
        }

        private void CacheSceneReferences()
        {
            session = UnityEngine.Object.FindFirstObjectByType<TownMissionSessionController>(FindObjectsInactive.Include);
            player = UnityEngine.Object.FindFirstObjectByType<TownPlayerController>(FindObjectsInactive.Include);
            playerVisualRig = UnityEngine.Object.FindFirstObjectByType<PlayerVisualRig>(FindObjectsInactive.Include);
            townCamera = UnityEngine.Object.FindFirstObjectByType<TownCameraController>(FindObjectsInactive.Include);
            interaction = UnityEngine.Object.FindFirstObjectByType<TownInteractionController>(FindObjectsInactive.Include);
            stealth = UnityEngine.Object.FindFirstObjectByType<StealthExtractionController>(FindObjectsInactive.Include);
            combat = UnityEngine.Object.FindFirstObjectByType<BackroomCombatController>(FindObjectsInactive.Include);
            playerCombatant = UnityEngine.Object.FindFirstObjectByType<PlayerCombatant>(FindObjectsInactive.Include);
            enemyCombatant = UnityEngine.Object.FindFirstObjectByType<EnemyCombatant>(FindObjectsInactive.Include);

            door = UnityEngine.Object.FindFirstObjectByType<LockableDoorController>(FindObjectsInactive.Include);
            combatVisualRig = UnityEngine.Object.FindFirstObjectByType<CombatVisualRig>(FindObjectsInactive.Include);
            townLighting = UnityEngine.Object.FindFirstObjectByType<TownLightingController>(FindObjectsInactive.Include);

        }

        private void CacheNpcReferences()
        {
            ivanAgent = session.FindNpcAgentById("npc_civilian_ivan");
            nadiaAgent = session.FindNpcAgentById("npc_civilian_nadia");
            viktorAgent = session.FindNpcAgentById("npc_spy_viktor");
            borisAgent = session.FindNpcAgentById("npc_civilian_boris");
            elenaAgent = session.FindNpcAgentById("npc_civilian_elena");
            dmitriAgent = session.FindNpcAgentById("npc_civilian_dmitri");
            int sceneNpcCount = UnityEngine.Object.FindObjectsByType<TownNpcAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            FieldInfo rosterField = typeof(TownMissionSessionController).GetField("npcAgents", BindingFlags.Instance | BindingFlags.NonPublic);
            TownNpcAgent[] serializedRoster = rosterField?.GetValue(session) as TownNpcAgent[];
            string serializedNpcSummary = serializedRoster == null
                ? "null"
                : string.Join(",", Array.ConvertAll(serializedRoster, agent => agent == null
                    ? "null"
                    : $"{agent.name}:{agent.Profile?.npcId ?? "no-profile"}:{agent.gameObject.scene.name}"));
            Assert.IsNotNull(ivanAgent, $"NPC Ivan missing from session after chapter start (phase={session.CurrentPhase}, chapter={session.ActiveChapterId}, roster={session.TownNpcs.Count}, sceneAgents={sceneNpcCount}, serialized=[{serializedNpcSummary}], sessionScene={session.gameObject.scene.name}, zone={session.CurrentZone}).");
            Assert.IsNotNull(nadiaAgent, "NPC Nadia missing from session.");
            Assert.IsNotNull(viktorAgent, "NPC Viktor missing from session.");
            Assert.IsNotNull(borisAgent, "NPC Boris missing from session.");
            Assert.IsNotNull(elenaAgent, "NPC Elena missing from session.");
            Assert.IsNotNull(dmitriAgent, "NPC Dmitri missing from session.");

            ivanVisual = ivanAgent.GetComponent<TownNpcVisualRig>();
            nadiaVisual = nadiaAgent.GetComponent<TownNpcVisualRig>();
            viktorVisual = viktorAgent.GetComponent<TownNpcVisualRig>();

            TownPropInteractable[] props = UnityEngine.Object.FindObjectsByType<TownPropInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(3, props.Length, "Expected 3 TownPropInteractable objects in MindGame.unity.");
            for (int i = 0; i < props.Length; i++)
            {
                switch (props[i].ItemType)
                {
                    case ShelfItemType.Coffee:
                        coffeeProp = props[i];
                        break;
                    case ShelfItemType.Newspaper:
                        newspaperProp = props[i];
                        break;
                    case ShelfItemType.Cigarette:
                        cigaretteProp = props[i];
                        break;
                }
            }

            minimalHud = UnityEngine.Object.FindFirstObjectByType<MinimalTownHudController>(FindObjectsInactive.Include);
            dialogueView = UnityEngine.Object.FindFirstObjectByType<DialogueInteractionView>(FindObjectsInactive.Include);
            intelNotesView = UnityEngine.Object.FindFirstObjectByType<IntelNotesOverlayView>(FindObjectsInactive.Include);
            combatHud = UnityEngine.Object.FindFirstObjectByType<CombatHUDView>(FindObjectsInactive.Include);
            endOverlay = UnityEngine.Object.FindFirstObjectByType<EndStateOverlayView>(FindObjectsInactive.Include);
            mainMenuView = UnityEngine.Object.FindFirstObjectByType<MainMenuView>(FindObjectsInactive.Include);
            chapterSelectView = UnityEngine.Object.FindFirstObjectByType<ChapterSelectView>(FindObjectsInactive.Include);
            introCutsceneView = UnityEngine.Object.FindFirstObjectByType<IntroCutsceneView>(FindObjectsInactive.Include);
            audioService = UnityEngine.Object.FindFirstObjectByType<PlaceholderAudioService>(FindObjectsInactive.Include);
            Canvas uiCanvas = minimalHud != null ? minimalHud.GetComponent<Canvas>() : null;
            uiCanvasRect = uiCanvas != null ? uiCanvas.GetComponent<RectTransform>() : null;

            Assert.IsNotNull(session, "TownMissionSessionController missing.");
            Assert.IsNotNull(player, "TownPlayerController missing.");
            Assert.IsNotNull(playerVisualRig, "PlayerVisualRig missing.");
            Assert.IsNotNull(townCamera, "TownCameraController missing.");
            Assert.IsNotNull(interaction, "TownInteractionController missing.");
            Assert.IsNotNull(stealth, "StealthExtractionController missing.");
            Assert.IsNotNull(combat, "BackroomCombatController missing.");
            Assert.IsNotNull(playerCombatant, "PlayerCombatant missing.");
            Assert.IsNotNull(enemyCombatant, "EnemyCombatant missing.");
            Assert.IsNotNull(door, "LockableDoorController missing.");
            Assert.IsNotNull(combatVisualRig, "CombatVisualRig missing.");
            Assert.IsNotNull(townLighting, "TownLightingController missing.");
            Assert.IsNotNull(ivanVisual, "Ivan TownNpcVisualRig missing.");
            Assert.IsNotNull(nadiaVisual, "Nadia TownNpcVisualRig missing.");
            Assert.IsNotNull(viktorVisual, "Viktor TownNpcVisualRig missing.");
            Assert.IsNotNull(coffeeProp, "Coffee prop missing.");
            Assert.IsNotNull(newspaperProp, "Newspaper prop missing.");
            Assert.IsNotNull(cigaretteProp, "Cigarette prop missing.");
            Assert.IsNotNull(minimalHud, "MinimalTownHudController missing.");
            Assert.IsNotNull(dialogueView, "DialogueInteractionView missing.");
            Assert.IsNotNull(intelNotesView, "IntelNotesOverlayView missing.");
            Assert.IsNotNull(combatHud, "CombatHUDView missing.");
            Assert.IsNotNull(endOverlay, "EndStateOverlayView missing.");
            Assert.IsNotNull(mainMenuView, "MainMenuView missing.");
            Assert.IsNotNull(chapterSelectView, "ChapterSelectView missing.");
            Assert.IsNotNull(introCutsceneView, "IntroCutsceneView missing.");
            Assert.IsNotNull(audioService, "PlaceholderAudioService missing.");
            Assert.IsNotNull(uiCanvasRect, "[UI_Canvas] RectTransform missing.");
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error ||
                type == LogType.Exception ||
                type == LogType.Assert ||
                type == LogType.Warning)
            {
                capturedConsoleIssues.Add($"[{type}] {condition}\n{stackTrace}");
            }
        }

        private static IEnumerator WaitUntilCondition(Func<bool> predicate, int maxFixedUpdates, string timeoutMessage)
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
    }
}
