using MindGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Reads Unity Input System keyboard/mouse controls in Checkpoint (shelf raycasts + public combat violation)
    /// and Backroom (WASD movement, Light/Heavy attacks, Parry/Block) with zero per-frame GC allocations.
    /// </summary>
    public sealed class CheckpointInputInteractor : MonoBehaviour
    {
        [Header("Gameplay References")]
        [SerializeField] private GameSessionController sessionController;
        [SerializeField] private BackroomCombatController combatController;
        [SerializeField] private Camera raycastCamera;

        [Header("Raycast Settings")]
        [SerializeField] private LayerMask shelfRaycastMask = ~0;
        [SerializeField] private float raycastMaxDistance = 30f;

        private bool lastBlockHeldSent;

        private void Awake()
        {
            if (raycastCamera == null)
            {
                raycastCamera = Camera.main;
            }
        }

        /// <summary>
        /// Wires session, combat controller, and raycast camera references from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            GameSessionController session,
            BackroomCombatController combat,
            Camera mainCamera = null)
        {
            sessionController = session;
            combatController = combat;
            raycastCamera = mainCamera != null ? mainCamera : Camera.main;
        }

        private void Update()
        {
            if (sessionController == null)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            EventSystem currentEventSystem = EventSystem.current;
            bool pointerOverUi = currentEventSystem != null && currentEventSystem.IsPointerOverGameObject();

            if (sessionController.CurrentZone == GameZone.Checkpoint &&
                sessionController.CurrentPhase == GamePhase.CheckpointInvestigation)
            {
                if (keyboard != null && (keyboard.jKey.wasPressedThisFrame || keyboard.kKey.wasPressedThisFrame))
                {
                    ProcessAttackInputInCurrentZone(keyboard.kKey.wasPressedThisFrame
                        ? CombatActionType.HeavyAttack
                        : CombatActionType.LightAttack);
                    return;
                }

                if (!pointerOverUi && mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    TryRaycastShelfItem(mouse.position.ReadValue());
                }

                return;
            }

            if (sessionController.CurrentZone == GameZone.Backroom &&
                sessionController.CurrentPhase == GamePhase.BackroomCombat &&
                combatController != null)
            {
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
            else if (lastBlockHeldSent)
            {
                lastBlockHeldSent = false;
                combatController?.SetPlayerBlockHeld(false);
            }
        }

        /// <summary>
        /// Routes an attack button/key press based on the active zone (Public violation in Checkpoint vs combat attack in Backroom).
        /// </summary>
        public void ProcessAttackInputInCurrentZone(CombatActionType attackAction)
        {
            if (sessionController == null)
            {
                return;
            }

            if (sessionController.CurrentZone == GameZone.Checkpoint &&
                sessionController.CurrentPhase == GamePhase.CheckpointInvestigation)
            {
                sessionController.HandlePublicCombatViolation();
                return;
            }

            if (sessionController.CurrentZone == GameZone.Backroom &&
                sessionController.CurrentPhase == GamePhase.BackroomCombat &&
                combatController != null)
            {
                combatController.SubmitPlayerAction(attackAction);
            }
        }

        /// <summary>
        /// Processes a clicked shelf interactable in Checkpoint Investigation.
        /// </summary>
        public void ProcessShelfInteractableHit(IShelfInteractable shelfItem)
        {
            if (shelfItem == null || sessionController == null)
            {
                return;
            }

            sessionController.SelectShelfItem(shelfItem.ItemType);
        }

        private void TryRaycastShelfItem(Vector2 screenPos)
        {
            if (raycastCamera == null)
            {
                return;
            }

            Ray ray = raycastCamera.ScreenPointToRay(new Vector3(screenPos.x, screenPos.y, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, raycastMaxDistance, shelfRaycastMask))
            {
                IShelfInteractable shelfItem = hit.collider.GetComponent<IShelfInteractable>();
                if (shelfItem == null)
                {
                    shelfItem = hit.collider.GetComponentInParent<IShelfInteractable>();
                }

                if (shelfItem != null)
                {
                    ProcessShelfInteractableHit(shelfItem);
                }
            }
        }
    }
}
