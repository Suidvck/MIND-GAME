using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Handles Checkpoint shelf item selection and gifting items to the active NPC
    /// to drop Suspicion, raise Trust, and trigger the Distracted state on craving match.
    /// </summary>
    public sealed class ManipulationController : MonoBehaviour
    {
        [SerializeField] private GameSessionController sessionController;
        [SerializeField] private NpcActorController npcActor;
        [SerializeField] private MonoBehaviour[] shelfInteractableSources;

        private IShelfInteractable[] cachedShelfInteractables;

        public ShelfItemType HeldItem { get; private set; } = ShelfItemType.None;

        private void Awake()
        {
            RebuildShelfCache();
        }

        /// <summary>
        /// Wires session, NPC actor, and optional shelf item MonoBehaviours from scene builders.
        /// </summary>
        public void ConfigureReferences(
            GameSessionController session,
            NpcActorController actor,
            MonoBehaviour[] shelfItems = null)
        {
            sessionController = session;
            npcActor = actor;
            if (shelfItems != null)
            {
                shelfInteractableSources = shelfItems;
            }

            RebuildShelfCache();
        }

        /// <summary>
        /// Sets IShelfInteractable references directly (e.g. for unit tests).
        /// </summary>
        public void SetShelfInteractables(IShelfInteractable[] items)
        {
            cachedShelfInteractables = items;
        }

        /// <summary>
        /// Picks up or clears a Checkpoint shelf item and updates shelf highlight visuals.
        /// </summary>
        public void SelectShelfItem(ShelfItemType itemType)
        {
            if (itemType == ShelfItemType.None)
            {
                ClearHeldItem();
                return;
            }

            if (sessionController == null ||
                sessionController.CurrentPhase != GamePhase.CheckpointInvestigation ||
                sessionController.CurrentZone != GameZone.Checkpoint)
            {
                return;
            }

            HeldItem = itemType;
            UpdateShelfSelectionVisuals();
            PlayAudio(AudioCueType.ShelfPickup);
            GameEvents.RaiseHeldShelfItemChanged(HeldItem);
        }

        /// <summary>
        /// Clears any currently held shelf item and notifies UI/world listeners.
        /// </summary>
        public void ClearHeldItem()
        {
            HeldItem = ShelfItemType.None;
            UpdateShelfSelectionVisuals();
            GameEvents.RaiseHeldShelfItemChanged(HeldItem);
        }

        /// <summary>
        /// Gives the currently held shelf item to the active NPC.
        /// </summary>
        public bool GiveHeldItemToActiveNpc()
        {
            if (HeldItem == ShelfItemType.None)
            {
                return false;
            }

            return GiveShelfItemDirectly(HeldItem);
        }

        /// <summary>
        /// Gives the specified shelf item directly to the active NPC, applying craving match or rejection rules.
        /// </summary>
        public bool GiveShelfItemDirectly(ShelfItemType itemType)
        {
            if (itemType == ShelfItemType.None ||
                sessionController == null ||
                sessionController.CurrentPhase != GamePhase.CheckpointInvestigation ||
                sessionController.CurrentZone != GameZone.Checkpoint ||
                npcActor == null ||
                npcActor.Profile == null ||
                !npcActor.IsActiveInCheckpoint ||
                npcActor.IsExiting)
            {
                return false;
            }

            ClearHeldItem();

            NpcQueueConfigSO config = sessionController.QueueConfig;
            int suspicionDrop = config != null ? config.cravingSuspicionDrop : 20;
            int trustGain = config != null ? config.cravingTrustGain : 35;
            float distractDuration = config != null ? config.cravingDistractDuration : 7.0f;
            int wrongPenalty = config != null ? config.wrongItemSuspicionGain : 10;

            if (npcActor.Profile.cravingItem == itemType)
            {
                PlayAudio(AudioCueType.ItemGiveMatch);
                npcActor.ApplyDistraction(distractDuration);
                npcActor.ModifyStats(-suspicionDrop, trustGain, true, true);
                return true;
            }

            PlayAudio(AudioCueType.ItemGiveReject);
            npcActor.ModifyStats(wrongPenalty, 0, true, false);
            return false;
        }

        private void RebuildShelfCache()
        {
            if (shelfInteractableSources == null || shelfInteractableSources.Length == 0)
            {
                cachedShelfInteractables = null;
                return;
            }

            cachedShelfInteractables = new IShelfInteractable[shelfInteractableSources.Length];
            for (int i = 0; i < shelfInteractableSources.Length; i++)
            {
                cachedShelfInteractables[i] = shelfInteractableSources[i] as IShelfInteractable;
            }
        }

        private void UpdateShelfSelectionVisuals()
        {
            if (cachedShelfInteractables == null)
            {
                return;
            }

            for (int i = 0; i < cachedShelfInteractables.Length; i++)
            {
                IShelfInteractable interactable = cachedShelfInteractables[i];
                if (interactable == null)
                {
                    continue;
                }

                if (interactable is Object unityObj && unityObj == null)
                {
                    cachedShelfInteractables[i] = null;
                    continue;
                }

                interactable.SetSelected(HeldItem != ShelfItemType.None && interactable.ItemType == HeldItem);
            }
        }

        private static void PlayAudio(AudioCueType cue)
        {
            if (ServiceRegistry.TryGet(out IAudioService audio))
            {
                audio.PlayCue(cue);
            }
        }
    }
}
