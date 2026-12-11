using MindGame.Core;
using UnityEngine;

namespace MindGame.World
{
    /// <summary>
    /// Checkpoint prop shelf item supporting 3D raycast pickup and material/pose highlight feedback.
    /// Zero per-frame allocations.
    /// </summary>
    public sealed class CheckpointShelfItem : MonoBehaviour, IShelfInteractable
    {
        [Header("Shelf Item Identity")]
        [SerializeField] private ShelfItemType itemType = ShelfItemType.Coffee;

        [Header("Scene References")]
        [SerializeField] private Collider interactionCollider;
        [SerializeField] private Renderer[] targetRenderers;

        [Header("Materials")]
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material highlightMaterial;

        [Header("Selection Feedback")]
        [SerializeField] private float selectedScaleMultiplier = 1.12f;
        [SerializeField] private float selectedHoverHeight = 0.04f;

        private bool isSelected;
        private Vector3 baseLocalPosition;
        private Vector3 baseLocalScale = Vector3.one;
        private bool basePoseCaptured;

        public ShelfItemType ItemType => itemType;
        public bool IsSelected => isSelected;
        public Collider InteractionCollider => interactionCollider;

        private void Awake()
        {
            if (!basePoseCaptured)
            {
                baseLocalPosition = transform.localPosition;
                baseLocalScale = transform.localScale;
                basePoseCaptured = true;
            }

            if (interactionCollider == null)
            {
                interactionCollider = GetComponentInChildren<Collider>();
            }

            if (targetRenderers == null || targetRenderers.Length == 0)
            {
                targetRenderers = GetComponentsInChildren<Renderer>();
            }

            ApplyVisualState(isSelected);
        }

        /// <summary>
        /// Wires item identity, collider, renderers, and materials from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            ShelfItemType type,
            Collider itemCollider,
            Renderer[] renderers,
            Material normalMat,
            Material selectedMat)
        {
            itemType = type;
            interactionCollider = itemCollider;
            targetRenderers = renderers;
            defaultMaterial = normalMat;
            highlightMaterial = selectedMat;

            baseLocalPosition = transform.localPosition;
            baseLocalScale = transform.localScale;
            basePoseCaptured = true;

            isSelected = false;
            ApplyVisualState(false);
        }

        /// <summary>
        /// Toggles selected highlight material and subtle hover/scale feedback.
        /// </summary>
        public void SetSelected(bool selected)
        {
            if (!basePoseCaptured)
            {
                baseLocalPosition = transform.localPosition;
                baseLocalScale = transform.localScale;
                basePoseCaptured = true;
            }

            isSelected = selected;
            ApplyVisualState(selected);
        }

        private void ApplyVisualState(bool selected)
        {
            Material targetMat = selected && highlightMaterial != null
                ? highlightMaterial
                : defaultMaterial;

            if (targetRenderers != null && targetMat != null)
            {
                for (int i = 0; i < targetRenderers.Length; i++)
                {
                    Renderer rend = targetRenderers[i];
                    if (rend != null && rend.sharedMaterial != targetMat)
                    {
                        rend.sharedMaterial = targetMat;
                    }
                }
            }

            if (basePoseCaptured)
            {
                transform.localPosition = selected
                    ? baseLocalPosition + Vector3.up * selectedHoverHeight
                    : baseLocalPosition;
                transform.localScale = selected
                    ? baseLocalScale * selectedScaleMultiplier
                    : baseLocalScale;
            }
        }
    }
}
