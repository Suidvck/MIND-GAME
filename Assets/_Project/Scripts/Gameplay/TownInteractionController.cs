using System;
using MindGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Runs zero-GC proximity scanning over Town props and NPCs, publishes dirty-checked
    /// interaction prompts, and routes [E]/[G]/[F]/[R]/[Tab]/[J]/[K] + Dialogue + Alley Combat inputs.
    /// </summary>
    public sealed class TownInteractionController : MonoBehaviour
    {
        private const string DefaultPropPickupPrompt = "[E] เก็บสิ่งของ";
        private const string DefaultNpcTalkPrompt = "[E] \u0e1e\u0e39\u0e14\u0e04\u0e38\u0e22";

        private const string GiveCoffeePrompt = "[G] \u0e21\u0e2d\u0e1a\u0e01\u0e32\u0e41\u0e1f";
        private const string GiveCigarettePrompt = "[G] \u0e21\u0e2d\u0e1a\u0e1a\u0e38\u0e2b\u0e23\u0e35\u0e48";
        private const string GiveNewspaperPrompt = "[G] \u0e21\u0e2d\u0e1a\u0e2b\u0e19\u0e31\u0e07\u0e2a\u0e37\u0e2d\u0e1e\u0e34\u0e21\u0e1e\u0e4c";

        private const string StealthBothPrompt = "[F] \u0e16\u0e2d\u0e19\u0e1c\u0e21 | [R] \u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b";
        private const string StealthPickpocketOnlyPrompt = "[R] \u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b";
        private const string StealthHairOnlyPrompt = "[F] \u0e16\u0e2d\u0e19\u0e1c\u0e21";
        private const string StealthAllDonePrompt = "\u0e40\u0e01\u0e47\u0e1a\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e04\u0e23\u0e1a\u0e41\u0e25\u0e49\u0e27";

        private const string StealthBothGiveCoffeePrompt = "[F] \u0e16\u0e2d\u0e19\u0e1c\u0e21 | [R] \u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32 | [G] \u0e21\u0e2d\u0e1a\u0e01\u0e32\u0e41\u0e1f";
        private const string StealthBothGiveCigarettePrompt = "[F] \u0e16\u0e2d\u0e19\u0e1c\u0e21 | [R] \u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32 | [G] \u0e21\u0e2d\u0e1a\u0e1a\u0e38\u0e2b\u0e23\u0e35\u0e48";
        private const string StealthBothGiveNewspaperPrompt = "[F] \u0e16\u0e2d\u0e19\u0e1c\u0e21 | [R] \u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32 | [G] \u0e21\u0e2d\u0e1a\u0e2b\u0e19\u0e31\u0e07\u0e2a\u0e37\u0e2d\u0e1e\u0e34\u0e21\u0e1e\u0e4c";

        private const string StealthPickpocketGiveCoffeePrompt = "[R] \u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32 | [G] \u0e21\u0e2d\u0e1a\u0e01\u0e32\u0e41\u0e1f";
        private const string StealthPickpocketGiveCigarettePrompt = "[R] \u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32 | [G] \u0e21\u0e2d\u0e1a\u0e1a\u0e38\u0e2b\u0e23\u0e35\u0e48";
        private const string StealthPickpocketGiveNewspaperPrompt = "[R] \u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32 | [G] \u0e21\u0e2d\u0e1a\u0e2b\u0e19\u0e31\u0e07\u0e2a\u0e37\u0e2d\u0e1e\u0e34\u0e21\u0e1e\u0e4c";

        private const string StealthHairGiveCoffeePrompt = "[F] \u0e16\u0e2d\u0e19\u0e1c\u0e21 | [G] \u0e21\u0e2d\u0e1a\u0e01\u0e32\u0e41\u0e1f";
        private const string StealthHairGiveCigarettePrompt = "[F] \u0e16\u0e2d\u0e19\u0e1c\u0e21 | [G] \u0e21\u0e2d\u0e1a\u0e1a\u0e38\u0e2b\u0e23\u0e35\u0e48";
        private const string StealthHairGiveNewspaperPrompt = "[F] \u0e16\u0e2d\u0e19\u0e1c\u0e21 | [G] \u0e21\u0e2d\u0e1a\u0e2b\u0e19\u0e31\u0e07\u0e2a\u0e37\u0e2d\u0e1e\u0e34\u0e21\u0e1e\u0e4c";

        private const string MoveBehindHint = "\u0e22\u0e48\u0e2d\u0e07\u0e44\u0e1b\u0e14\u0e49\u0e32\u0e19\u0e2b\u0e25\u0e31\u0e07: [F] \u0e16\u0e2d\u0e19\u0e1c\u0e21 / [R] \u0e25\u0e49\u0e27\u0e07\u0e01\u0e23\u0e30\u0e40\u0e1b\u0e4b\u0e32";

        private static readonly Vector3 AlleyDeadDropPosition = new Vector3(23.0f, 0.0f, 2.8f);
        private const string DeadDropTargetId = "alley_dead_drop";
        private const string DeadDropTargetLabel = "\u0e08\u0e38\u0e14\u0e2a\u0e48\u0e07\u0e02\u0e48\u0e32\u0e27\u0e25\u0e27\u0e07\u0e43\u0e19\u0e15\u0e23\u0e2d\u0e01";
        private const string DeadDropPrimaryPrompt = "[E] \u0e27\u0e32\u0e07\u0e02\u0e48\u0e32\u0e27\u0e01\u0e23\u0e2d\u0e07\u0e1b\u0e25\u0e2d\u0e21";
        private const string DeadDropSecondaryPrompt = "\u0e2a\u0e48\u0e07\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e40\u0e17\u0e47\u0e08\u0e44\u0e1b\u0e22\u0e31\u0e07\u0e28\u0e39\u0e19\u0e22\u0e4c\u0e1a\u0e31\u0e0d\u0e0a\u0e32\u0e01\u0e32\u0e23\u0e1d\u0e48\u0e32\u0e22\u0e28\u0e31\u0e15\u0e23\u0e39";

        [Header("Core References")]
        [SerializeField] private TownMissionSessionController sessionController;
        [SerializeField] private TownPlayerController playerController;
        [SerializeField] private BackroomCombatController combatController;

        [Header("Town Targets")]
        [SerializeField] private MonoBehaviour[] townPropSources;
        [SerializeField] private TownNpcAgent[] townNpcAgents;

        [Header("Input Options")]
        [SerializeField] private bool enableDialogueHotkeys = true;

        private ITownPropInteractable[] cachedProps = Array.Empty<ITownPropInteractable>();
        private string[] cachedPropPrompts = Array.Empty<string>();
        private string[] cachedNpcTalkPrompts = Array.Empty<string>();

        private int lastHighlightedPropIndex = -1;
        private int nearestPropIndex = -1;
        private int nearestNpcIndex = -1;
        private bool lastBlockHeldSent;
        private bool isIntelDossierOpen;

        private bool hasPublishedPrompt;
        private InteractionPromptSnapshot lastPublishedPrompt;

        public InteractionPromptSnapshot CurrentPrompt => lastPublishedPrompt;
        public bool IsIntelDossierOpen => isIntelDossierOpen;

        private void Awake()
        {
            RebuildPropInterfaceCache();
            RefreshPromptCaches();
        }

        private void OnEnable()
        {
            GameEvents.OnIntelDossierToggleRequested += HandleIntelDossierToggled;
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnGameEnded += HandleGameEnded;
            GameEvents.OnMissionStatusChanged += HandleMissionStatusChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnIntelDossierToggleRequested -= HandleIntelDossierToggled;
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnGameEnded -= HandleGameEnded;
            GameEvents.OnMissionStatusChanged -= HandleMissionStatusChanged;
        }

        private void Update()
        {
            TickInteraction(Time.deltaTime);
        }

        /// <summary>
        /// Wires session, player, combat, prop, and resident references from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            TownMissionSessionController session,
            TownPlayerController player,
            BackroomCombatController combat,
            MonoBehaviour[] propInteractables,
            TownNpcAgent[] npcs,
            bool dialogueHotkeysEnabled = true)
        {
            sessionController = session;
            playerController = player;
            combatController = combat;
            townPropSources = propInteractables;
            townNpcAgents = npcs;
            enableDialogueHotkeys = dialogueHotkeysEnabled;

            RebuildPropInterfaceCache();
            RefreshPromptCaches();
        }

        public void SetTownProps(ITownPropInteractable[] props)
        {
            cachedProps = props ?? Array.Empty<ITownPropInteractable>();
            lastHighlightedPropIndex = -1;
            nearestPropIndex = -1;
            RefreshPromptCaches();
        }

        public void SetTownNpcs(TownNpcAgent[] npcs)
        {
            townNpcAgents = npcs;
            nearestNpcIndex = -1;
            RefreshPromptCaches();
        }

        public void SetDialogueHotkeysEnabled(bool enabled)
        {
            enableDialogueHotkeys = enabled;
        }

        public void SetIntelDossierOpenState(bool isOpen)
        {
            isIntelDossierOpen = isOpen;
        }

        /// <summary>
        /// Pre-caches prop pickup and NPC dialogue strings outside hot loops to guarantee zero per-frame GC.
        /// </summary>
        public void RefreshPromptCaches()
        {
            int propCount = cachedProps != null ? cachedProps.Length : 0;
            cachedPropPrompts = new string[propCount];
            for (int i = 0; i < propCount; i++)
            {
                ITownPropInteractable prop = cachedProps[i];
                cachedPropPrompts[i] = prop != null && !string.IsNullOrEmpty(prop.PropLabel)
                    ? "[E] เก็บ" + prop.PropLabel
                    : DefaultPropPickupPrompt;
            }

            int npcCount = townNpcAgents != null ? townNpcAgents.Length : 0;
            cachedNpcTalkPrompts = new string[npcCount];
            for (int i = 0; i < npcCount; i++)
            {
                TownNpcAgent npc = townNpcAgents[i];
                cachedNpcTalkPrompts[i] = npc != null && npc.Profile != null && !string.IsNullOrEmpty(npc.Profile.displayName)
                    ? "[E] พูดคุย — " + npc.Profile.displayName
                    : DefaultNpcTalkPrompt;
            }
        }

        /// <summary>
        /// Scans Town proximity targets, updates dirty-checked prompts/highlights, and processes phase input with zero GC.
        /// </summary>
        public void TickInteraction(float deltaTime)
        {
            if (sessionController == null)
            {
                return;
            }

            GamePhase phase = sessionController.CurrentPhase;
            GameZone zone = sessionController.CurrentZone;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (phase == GamePhase.TownExploration && zone == GameZone.TownDistrict)
            {
                ReleaseCombatBlockIfHeld();
                UpdateTownProximityAndPrompt();

                if (keyboard != null)
                {
                    if (keyboard.escapeKey.wasPressedThisFrame)
                    {
                        TriggerEscapeInTown();
                        return;
                    }

                    if (keyboard.tabKey.wasPressedThisFrame)
                    {
                        GameEvents.RaiseIntelDossierToggleRequested();
                        return;
                    }

                    if (keyboard.jKey.wasPressedThisFrame || keyboard.kKey.wasPressedThisFrame)
                    {
                        ProcessTownAttackInput();
                        return;
                    }

                    if (keyboard.eKey.wasPressedThisFrame)
                    {
                        TriggerPrimaryInteract();
                    }
                    else if (keyboard.gKey.wasPressedThisFrame)
                    {
                        TriggerQuickGive();
                    }
                    else if (keyboard.fKey.wasPressedThisFrame)
                    {
                        TriggerPluckHair();
                    }
                    else if (keyboard.rKey.wasPressedThisFrame)
                    {
                        TriggerPickpocket();
                    }
                }

                return;
            }

            ClearHighlightsAndStealthRings();

            if (phase == GamePhase.LureLeadingToAlley && zone == GameZone.TownDistrict)
            {
                ReleaseCombatBlockIfHeld();
                PublishEmptyPromptIfNeeded();
                sessionController.SetPlayerNearDeadDrop(false);

                if (keyboard != null)
                {
                    if (keyboard.escapeKey.wasPressedThisFrame)
                    {
                        TriggerEscapeInTown();
                        return;
                    }

                    if (keyboard.tabKey.wasPressedThisFrame)
                    {
                        GameEvents.RaiseIntelDossierToggleRequested();
                        return;
                    }

                    if (keyboard.jKey.wasPressedThisFrame || keyboard.kKey.wasPressedThisFrame)
                    {
                        if (playerController == null || playerController.WorldPosition.x < 13.0f)
                        {
                            ProcessTownAttackInput();
                        }

                        return;
                    }
                }

                return;
            }

            if (phase == GamePhase.PlantingFakeIntel && zone == GameZone.BackAlley)
            {
                ReleaseCombatBlockIfHeld();
                UpdateDeadDropProximityAndPrompt();

                if (keyboard != null)
                {
                    if (keyboard.escapeKey.wasPressedThisFrame)
                    {
                        TriggerEscapeInTown();
                        return;
                    }

                    if (keyboard.tabKey.wasPressedThisFrame)
                    {
                        GameEvents.RaiseIntelDossierToggleRequested();
                        return;
                    }

                    if (keyboard.eKey.wasPressedThisFrame)
                    {
                        TriggerPrimaryInteract();
                        return;
                    }
                }

                return;
            }

            PublishEmptyPromptIfNeeded();
            sessionController.SetPlayerNearDeadDrop(false);

            if (phase == GamePhase.DialogueOverlay)
            {
                ReleaseCombatBlockIfHeld();
                if (enableDialogueHotkeys && keyboard != null)
                {
                    ProcessDialogueHotkeys(keyboard);
                }

                return;
            }

            if (phase == GamePhase.AlleyCombat &&
                zone == GameZone.BackAlley &&
                combatController != null)
            {
                ProcessAlleyCombatInput(keyboard, mouse);
                return;
            }

            ReleaseCombatBlockIfHeld();
        }

        public void ProcessTownAttackInput()
        {
            if (sessionController == null || sessionController.CurrentZone != GameZone.TownDistrict)
            {
                return;
            }

            GamePhase phase = sessionController.CurrentPhase;
            if (phase == GamePhase.TownExploration || phase == GamePhase.DialogueOverlay)
            {
                sessionController.HandlePublicCombatViolation();
            }
            else if (phase == GamePhase.LureLeadingToAlley &&
                     (playerController == null || playerController.WorldPosition.x < 13.0f))
            {
                sessionController.HandlePublicCombatViolation();
            }
        }

        public void TriggerEscapeInTown()
        {
            if (sessionController == null)
            {
                return;
            }

            GamePhase phase = sessionController.CurrentPhase;
            if (phase != GamePhase.TownExploration &&
                phase != GamePhase.LureLeadingToAlley &&
                phase != GamePhase.PlantingFakeIntel)
            {
                return;
            }

            if (isIntelDossierOpen)
            {
                isIntelDossierOpen = false;
                return;
            }

            sessionController.OpenMainMenu();
        }

        public void TriggerPrimaryInteract()
        {
            if (sessionController == null)
            {
                return;
            }

            if (sessionController.CurrentPhase == GamePhase.PlantingFakeIntel &&
                sessionController.CurrentZone == GameZone.BackAlley)
            {
                if (UpdateDeadDropProximityAndPrompt())
                {
                    sessionController.TransmitFakeIntel();
                }

                return;
            }

            if (sessionController.CurrentPhase != GamePhase.TownExploration ||
                sessionController.CurrentZone != GameZone.TownDistrict)
            {
                return;
            }

            UpdateTownProximityAndPrompt();

            if (nearestPropIndex >= 0 && nearestPropIndex < cachedProps.Length)
            {
                ITownPropInteractable prop = cachedProps[nearestPropIndex];
                if (prop != null && !(prop is UnityEngine.Object propObj && propObj == null))
                {
                    if (prop.ItemType != sessionController.HeldPropItem || nearestNpcIndex < 0)
                    {
                        bool alreadyHeldSame = prop.ItemType == sessionController.HeldPropItem;
                        sessionController.PickUpTownProp(prop.ItemType);
                        if (!alreadyHeldSame && sessionController.HeldPropItem == prop.ItemType)
                        {
                            prop.Consume();
                        }
                        return;
                    }
                }
            }

            if (nearestNpcIndex >= 0 && townNpcAgents != null && nearestNpcIndex < townNpcAgents.Length)
            {
                TownNpcAgent npc = townNpcAgents[nearestNpcIndex];
                if (npc != null && npc.Profile != null)
                {
                    sessionController.OpenDialogueWithNpc(npc.Profile.npcId);
                }
            }
        }

        public void TriggerQuickGive()
        {
            if (sessionController == null ||
                sessionController.CurrentPhase != GamePhase.TownExploration ||
                sessionController.CurrentZone != GameZone.TownDistrict ||
                sessionController.HeldPropItem == ShelfItemType.None)
            {
                return;
            }

            TownNpcAgent targetNpc = FindNearestNpcForAction(GetInteractRange());
            if (targetNpc != null && targetNpc.Profile != null)
            {
                sessionController.GiveHeldItemToNpc(targetNpc.Profile.npcId);
            }
        }

        public void TriggerPluckHair()
        {
            if (sessionController == null ||
                sessionController.CurrentPhase != GamePhase.TownExploration ||
                sessionController.CurrentZone != GameZone.TownDistrict)
            {
                return;
            }

            NpcQueueConfigSO cfg = sessionController.ActiveConfig;
            float range = cfg != null ? Mathf.Max(cfg.interactRange, cfg.stealthReachRange) : 2.6f;
            TownNpcAgent targetNpc = FindNearestNpcForAction(range);
            if (targetNpc != null && targetNpc.Profile != null)
            {
                sessionController.AttemptPluckHair(targetNpc.Profile.npcId);
            }
        }

        public void TriggerPickpocket()
        {
            if (sessionController == null ||
                sessionController.CurrentPhase != GamePhase.TownExploration ||
                sessionController.CurrentZone != GameZone.TownDistrict)
            {
                return;
            }

            NpcQueueConfigSO cfg = sessionController.ActiveConfig;
            float range = cfg != null ? Mathf.Max(cfg.interactRange, cfg.stealthReachRange) : 2.6f;
            TownNpcAgent targetNpc = FindNearestNpcForAction(range);
            if (targetNpc != null && targetNpc.Profile != null)
            {
                sessionController.RequestPickpocket(targetNpc.Profile.npcId);
            }
        }

        private void UpdateTownProximityAndPrompt()
        {
            if (playerController == null)
            {
                ClearHighlightsAndStealthRings();
                PublishEmptyPromptIfNeeded();
                return;
            }

            Vector3 playerPos = playerController.WorldPosition;
            NpcQueueConfigSO cfg = sessionController.ActiveConfig;
            float interactRange = cfg != null ? cfg.interactRange : 2.6f;
            float stealthReach = cfg != null ? cfg.stealthReachRange : 2.25f;
            float interactRangeSq = interactRange * interactRange;
            float crouchMult = playerController.VisionRangeMultiplier;

            nearestPropIndex = -1;
            float nearestPropDistSq = float.MaxValue;

            if (cachedProps != null)
            {
                for (int i = 0; i < cachedProps.Length; i++)
                {
                    ITownPropInteractable prop = cachedProps[i];
                    if (prop == null || (prop is UnityEngine.Object propObj && propObj == null))
                    {
                        continue;
                    }

                    if (!prop.IsAvailable)
                    {
                        continue;
                    }

                    Vector3 propPos = prop.WorldPosition;
                    float dx = propPos.x - playerPos.x;
                    float dz = propPos.z - playerPos.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq <= interactRangeSq && distSq < nearestPropDistSq)
                    {
                        nearestPropDistSq = distSq;
                        nearestPropIndex = i;
                    }
                }
            }

            nearestNpcIndex = -1;
            float nearestNpcDistSq = float.MaxValue;

            if (townNpcAgents != null)
            {
                for (int i = 0; i < townNpcAgents.Length; i++)
                {
                    TownNpcAgent npc = townNpcAgents[i];
                    if (npc == null ||
                        npc.Profile == null ||
                        npc.IsEliminated ||
                        npc.BehaviorState == NpcBehaviorState.InCombat ||
                        npc.BehaviorState == NpcBehaviorState.WalkingToAlley)
                    {
                        continue;
                    }

                    Vector3 npcPos = npc.WorldPosition;
                    float dx = npcPos.x - playerPos.x;
                    float dz = npcPos.z - playerPos.z;
                    float distSq = dx * dx + dz * dz;

                    bool isBehind = npc.IsPointInBehindStealthArc(playerPos, stealthReach);
                    bool inVision = npc.IsPointInVisionCone(playerPos, crouchMult);
                    npc.SetBehindStealthReadyVisual(isBehind && !inVision);

                    if (distSq <= interactRangeSq && distSq < nearestNpcDistSq)
                    {
                        nearestNpcDistSq = distSq;
                        nearestNpcIndex = i;
                    }
                }
            }

            int highlightTarget = -1;
            bool preferProp = false;
            if (nearestPropIndex >= 0 && (nearestNpcIndex < 0 || nearestPropDistSq <= nearestNpcDistSq))
            {
                highlightTarget = nearestPropIndex;
                preferProp = true;
            }

            UpdateHighlightedProp(highlightTarget);

            InteractionPromptSnapshot nextPrompt = default;
            if (preferProp && nearestPropIndex >= 0)
            {
                ITownPropInteractable prop = cachedProps[nearestPropIndex];
                nextPrompt = new InteractionPromptSnapshot
                {
                    hasPrompt = true,
                    kind = InteractableKind.TownProp,
                    targetId = prop.PropLabel ?? string.Empty,
                    targetLabel = prop.PropLabel ?? string.Empty,
                    primaryPrompt = nearestPropIndex < cachedPropPrompts.Length
                        ? cachedPropPrompts[nearestPropIndex]
                        : DefaultPropPickupPrompt,
                    secondaryPrompt = string.Empty,
                    canPluckHair = false,
                    canPickpocket = false,
                    isBehindTarget = false,
                    blockedReason = string.Empty
                };
            }
            else if (nearestNpcIndex >= 0)
            {
                TownNpcAgent npc = townNpcAgents[nearestNpcIndex];
                bool isBehind = npc.IsPointInBehindStealthArc(playerPos, stealthReach);
                bool inVision = npc.IsPointInVisionCone(playerPos, crouchMult);
                bool stealthReady = isBehind && !inVision;
                bool canHair = stealthReady && !npc.HairPlucked;
                bool canPocket = stealthReady && !(npc.PocketEvidenceStolen && npc.WeaponIntelStolen);
                ShelfItemType held = sessionController.HeldPropItem;

                string secondary = BuildNpcSecondaryPrompt(stealthReady, canHair, canPocket, held);

                nextPrompt = new InteractionPromptSnapshot
                {
                    hasPrompt = true,
                    kind = stealthReady ? InteractableKind.NpcBehindStealth : InteractableKind.NpcTalk,
                    targetId = npc.Profile.npcId,
                    targetLabel = npc.Profile.displayName,
                    primaryPrompt = nearestNpcIndex < cachedNpcTalkPrompts.Length
                        ? cachedNpcTalkPrompts[nearestNpcIndex]
                        : DefaultNpcTalkPrompt,
                    secondaryPrompt = secondary,
                    canPluckHair = canHair,
                    canPickpocket = canPocket,
                    isBehindTarget = stealthReady,
                    blockedReason = stealthReady ? string.Empty : MoveBehindHint
                };
            }

            PublishPromptIfChanged(nextPrompt);
        }

        private bool UpdateDeadDropProximityAndPrompt()
        {
            if (sessionController == null ||
                playerController == null ||
                sessionController.CurrentPhase != GamePhase.PlantingFakeIntel ||
                sessionController.CurrentZone != GameZone.BackAlley)
            {
                sessionController?.SetPlayerNearDeadDrop(false);
                PublishEmptyPromptIfNeeded();
                return false;
            }

            Vector3 playerPos = playerController.WorldPosition;
            float range = GetInteractRange();
            float dx = AlleyDeadDropPosition.x - playerPos.x;
            float dz = AlleyDeadDropPosition.z - playerPos.z;
            bool isNear = dx * dx + dz * dz <= range * range;

            sessionController.SetPlayerNearDeadDrop(isNear);

            if (isNear)
            {
                InteractionPromptSnapshot dropPrompt = new InteractionPromptSnapshot
                {
                    hasPrompt = true,
                    kind = InteractableKind.FakeIntelDeadDrop,
                    targetId = DeadDropTargetId,
                    targetLabel = DeadDropTargetLabel,
                    primaryPrompt = DeadDropPrimaryPrompt,
                    secondaryPrompt = DeadDropSecondaryPrompt,
                    canPluckHair = false,
                    canPickpocket = false,
                    isBehindTarget = false,
                    blockedReason = string.Empty
                };
                PublishPromptIfChanged(dropPrompt);
                return true;
            }

            PublishEmptyPromptIfNeeded();
            return false;
        }

        private void ProcessDialogueHotkeys(Keyboard keyboard)
        {
            if (keyboard.tabKey.wasPressedThisFrame)
            {
                GameEvents.RaiseIntelDossierToggleRequested();
                return;
            }

            if (sessionController.IsShowingLureBaits)
            {
                if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
                {
                    sessionController.SelectLureBaitForActiveNpc(0);
                    return;
                }

                if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
                {
                    sessionController.SelectLureBaitForActiveNpc(1);
                    return;
                }

                if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame)
                {
                    sessionController.SelectLureBaitForActiveNpc(2);
                    return;
                }

                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    sessionController.BackFromLureSelection();
                }

                return;
            }

            if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
            {
                sessionController.RequestSmallTalkObservation();
                return;
            }

            if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
            {
                sessionController.GiveHeldItemToNpc(sessionController.ActiveDialogueNpcId);
                return;
            }

            if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame)
            {
                sessionController.OpenLureSelectionInDialogue();
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                sessionController.CloseDialogue();
            }
        }

        private void ProcessAlleyCombatInput(Keyboard keyboard, Mouse mouse)
        {
            EventSystem currentEventSystem = EventSystem.current;
            bool pointerOverUi = currentEventSystem != null && currentEventSystem.IsPointerOverGameObject();

            Vector2 move = Vector2.zero;
            bool blockHeld = false;
            bool lightPressed = false;
            bool heavyPressed = false;

            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;

                blockHeld = keyboard.spaceKey.isPressed || keyboard.leftShiftKey.isPressed;
                lightPressed = keyboard.jKey.wasPressedThisFrame;
                heavyPressed = keyboard.kKey.wasPressedThisFrame;
            }

            if (!pointerOverUi && mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame) lightPressed = true;
                if (mouse.rightButton.wasPressedThisFrame) heavyPressed = true;
            }

            combatController.SetPlayerMoveInput(move);

            if (blockHeld != lastBlockHeldSent)
            {
                combatController.SetPlayerBlockHeld(blockHeld);
                lastBlockHeldSent = blockHeld;
            }

            if (lightPressed)
            {
                combatController.SubmitPlayerAction(CombatActionType.LightAttack);
            }
            else if (heavyPressed)
            {
                combatController.SubmitPlayerAction(CombatActionType.HeavyAttack);
            }
        }

        private TownNpcAgent FindNearestNpcForAction(float maxRange)
        {
            if (playerController == null || townNpcAgents == null)
            {
                return null;
            }

            Vector3 playerPos = playerController.WorldPosition;
            float maxDistSq = maxRange * maxRange;
            TownNpcAgent bestNpc = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < townNpcAgents.Length; i++)
            {
                TownNpcAgent npc = townNpcAgents[i];
                if (npc == null ||
                    npc.Profile == null ||
                    npc.IsEliminated ||
                    npc.BehaviorState == NpcBehaviorState.InCombat ||
                    npc.BehaviorState == NpcBehaviorState.WalkingToAlley)
                {
                    continue;
                }

                Vector3 npcPos = npc.WorldPosition;
                float dx = npcPos.x - playerPos.x;
                float dz = npcPos.z - playerPos.z;
                float distSq = dx * dx + dz * dz;
                if (distSq <= maxDistSq && distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestNpc = npc;
                }
            }

            return bestNpc;
        }

        private float GetInteractRange()
        {
            if (sessionController != null && sessionController.ActiveConfig != null)
            {
                return sessionController.ActiveConfig.interactRange;
            }

            return 2.6f;
        }

        private void UpdateHighlightedProp(int nextIndex)
        {
            if (lastHighlightedPropIndex == nextIndex)
            {
                return;
            }

            if (lastHighlightedPropIndex >= 0 && cachedProps != null && lastHighlightedPropIndex < cachedProps.Length)
            {
                ITownPropInteractable prev = cachedProps[lastHighlightedPropIndex];
                if (prev != null && !(prev is UnityEngine.Object prevObj && prevObj == null))
                {
                    prev.SetHighlighted(false);
                }
            }

            lastHighlightedPropIndex = nextIndex;

            if (nextIndex >= 0 && cachedProps != null && nextIndex < cachedProps.Length)
            {
                ITownPropInteractable next = cachedProps[nextIndex];
                if (next != null && !(next is UnityEngine.Object nextObj && nextObj == null))
                {
                    next.SetHighlighted(true);
                }
            }
        }

        private void ClearHighlightsAndStealthRings()
        {
            UpdateHighlightedProp(-1);
            nearestPropIndex = -1;
            nearestNpcIndex = -1;

            if (townNpcAgents == null)
            {
                return;
            }

            for (int i = 0; i < townNpcAgents.Length; i++)
            {
                TownNpcAgent npc = townNpcAgents[i];
                if (npc != null)
                {
                    npc.SetBehindStealthReadyVisual(false);
                }
            }
        }

        private void PublishEmptyPromptIfNeeded()
        {
            InteractionPromptSnapshot empty = default;
            PublishPromptIfChanged(empty);
        }

        private void PublishPromptIfChanged(InteractionPromptSnapshot next)
        {
            if (hasPublishedPrompt && PromptsEqual(lastPublishedPrompt, next))
            {
                return;
            }

            hasPublishedPrompt = true;
            lastPublishedPrompt = next;
            GameEvents.RaiseInteractionPromptChanged(next);
        }

        private void ReleaseCombatBlockIfHeld()
        {
            if (lastBlockHeldSent)
            {
                lastBlockHeldSent = false;
                combatController?.SetPlayerBlockHeld(false);
            }
        }

        private void HandleIntelDossierToggled()
        {
            if (sessionController == null)
            {
                return;
            }

            GamePhase phase = sessionController.CurrentPhase;
            if (phase == GamePhase.TownExploration ||
                phase == GamePhase.DialogueOverlay ||
                phase == GamePhase.LureLeadingToAlley ||
                phase == GamePhase.PlantingFakeIntel)
            {
                isIntelDossierOpen = !isIntelDossierOpen;
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (phase != GamePhase.TownExploration &&
                phase != GamePhase.DialogueOverlay &&
                phase != GamePhase.LureLeadingToAlley &&
                phase != GamePhase.PlantingFakeIntel)
            {
                isIntelDossierOpen = false;
            }
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            isIntelDossierOpen = false;
        }

        private void HandleMissionStatusChanged(MissionStatusSnapshot snapshot)
        {
            if (snapshot.discoveredClueCount == 0)
            {
                isIntelDossierOpen = false;
            }
        }

        private void RebuildPropInterfaceCache()
        {
            if (townPropSources == null || townPropSources.Length == 0)
            {
                cachedProps = Array.Empty<ITownPropInteractable>();
                lastHighlightedPropIndex = -1;
                return;
            }

            cachedProps = new ITownPropInteractable[townPropSources.Length];
            for (int i = 0; i < townPropSources.Length; i++)
            {
                cachedProps[i] = townPropSources[i] as ITownPropInteractable;
            }

            lastHighlightedPropIndex = -1;
        }

        private static string BuildNpcSecondaryPrompt(
            bool stealthReady,
            bool canHair,
            bool canPocket,
            ShelfItemType heldItem)
        {
            if (!stealthReady)
            {
                return GetGivePrompt(heldItem);
            }

            if (canHair && canPocket)
            {
                switch (heldItem)
                {
                    case ShelfItemType.Coffee:
                        return StealthBothGiveCoffeePrompt;
                    case ShelfItemType.Cigarette:
                        return StealthBothGiveCigarettePrompt;
                    case ShelfItemType.Newspaper:
                        return StealthBothGiveNewspaperPrompt;
                    default:
                        return StealthBothPrompt;
                }
            }

            if (canPocket)
            {
                switch (heldItem)
                {
                    case ShelfItemType.Coffee:
                        return StealthPickpocketGiveCoffeePrompt;
                    case ShelfItemType.Cigarette:
                        return StealthPickpocketGiveCigarettePrompt;
                    case ShelfItemType.Newspaper:
                        return StealthPickpocketGiveNewspaperPrompt;
                    default:
                        return StealthPickpocketOnlyPrompt;
                }
            }

            if (canHair)
            {
                switch (heldItem)
                {
                    case ShelfItemType.Coffee:
                        return StealthHairGiveCoffeePrompt;
                    case ShelfItemType.Cigarette:
                        return StealthHairGiveCigarettePrompt;
                    case ShelfItemType.Newspaper:
                        return StealthHairGiveNewspaperPrompt;
                    default:
                        return StealthHairOnlyPrompt;
                }
            }

            switch (heldItem)
            {
                case ShelfItemType.Coffee:
                    return GiveCoffeePrompt;
                case ShelfItemType.Cigarette:
                    return GiveCigarettePrompt;
                case ShelfItemType.Newspaper:
                    return GiveNewspaperPrompt;
                default:
                    return StealthAllDonePrompt;
            }
        }

        private static string GetGivePrompt(ShelfItemType itemType)
        {
            switch (itemType)
            {
                case ShelfItemType.Coffee:
                    return GiveCoffeePrompt;
                case ShelfItemType.Cigarette:
                    return GiveCigarettePrompt;
                case ShelfItemType.Newspaper:
                    return GiveNewspaperPrompt;
                default:
                    return string.Empty;
            }
        }

        private static bool PromptsEqual(InteractionPromptSnapshot a, InteractionPromptSnapshot b)
        {
            return a.hasPrompt == b.hasPrompt &&
                   a.kind == b.kind &&
                   a.canPluckHair == b.canPluckHair &&
                   a.canPickpocket == b.canPickpocket &&
                   a.isBehindTarget == b.isBehindTarget &&
                   string.Equals(a.targetId, b.targetId, StringComparison.Ordinal) &&
                   string.Equals(a.targetLabel, b.targetLabel, StringComparison.Ordinal) &&
                   string.Equals(a.primaryPrompt, b.primaryPrompt, StringComparison.Ordinal) &&
                   string.Equals(a.secondaryPrompt, b.secondaryPrompt, StringComparison.Ordinal) &&
                   string.Equals(a.blockedReason, b.blockedReason, StringComparison.Ordinal);
        }
    }
}
