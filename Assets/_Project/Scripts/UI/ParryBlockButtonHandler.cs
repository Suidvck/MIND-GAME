using UnityEngine;
using UnityEngine.EventSystems;

namespace MindGame.UI
{
    /// <summary>
    /// Pointer down/up/exit bridge for the Combat HUD Parry/Block button so holding the button
    /// maintains guard while quick taps trigger a full Parry timing window.
    /// </summary>
    public sealed class ParryBlockButtonHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float QuickTapMaxSeconds = 0.18f;

        [SerializeField] private CombatHUDView combatHudView;

        private bool isPointerHolding;
        private bool wasHandledByPointer;
        private float pointerDownTime;

        /// <summary>
        /// Wires the owning CombatHUDView reference from UISceneBuilder or tests.
        /// </summary>
        public void ConfigureReferences(CombatHUDView owner)
        {
            combatHudView = owner;
        }

        /// <summary>
        /// Consumes the pointer-handled flag so Button.onClick does not double-fire after pointer release,
        /// while still allowing programmatic button.onClick.Invoke() calls to trigger ParryOrBlock.
        /// </summary>
        public bool ConsumePointerHandledFlag()
        {
            if (!wasHandledByPointer)
            {
                return false;
            }

            wasHandledByPointer = false;
            return true;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            isPointerHolding = true;
            wasHandledByPointer = false;
            pointerDownTime = Time.unscaledTime;
            combatHudView?.NotifyParryButtonPointerDown();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isPointerHolding)
            {
                return;
            }

            isPointerHolding = false;
            wasHandledByPointer = true;
            bool wasQuickTap = (Time.unscaledTime - pointerDownTime) <= QuickTapMaxSeconds;
            combatHudView?.NotifyParryButtonPointerUp(wasQuickTap);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!isPointerHolding)
            {
                return;
            }

            isPointerHolding = false;
            wasHandledByPointer = false;
            combatHudView?.NotifyParryButtonPointerUp(false);
        }

        private void OnDisable()
        {
            if (isPointerHolding)
            {
                isPointerHolding = false;
                wasHandledByPointer = false;
                combatHudView?.NotifyParryButtonPointerUp(false);
            }
        }
    }
}
