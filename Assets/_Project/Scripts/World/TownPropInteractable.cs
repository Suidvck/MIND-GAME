using MindGame.Core;
using UnityEngine;

namespace MindGame.World
{
    /// <summary>
    /// Town District pickup prop (Coffee, Newspaper, Cigarette) implementing ITownPropInteractable
    /// with URP Lit material highlight swapping and zero per-frame allocations.
    /// </summary>
    public sealed class TownPropInteractable : MonoBehaviour, ITownPropInteractable
    {
        [Header("Prop Identity")]
        [SerializeField] private ShelfItemType itemType = ShelfItemType.Coffee;
        [SerializeField] private string propLabel = "กาแฟร้อน";

        [Header("Visual References")]
        [SerializeField] private Renderer[] targetRenderers;
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material highlightMaterial;

        [Header("Highlight Feedback")]
        [SerializeField] private float highlightedScaleMultiplier = 1.12f;
        [SerializeField] private float highlightedHoverHeight = 0.04f;

        private bool isHighlighted;
        private Vector3 baseLocalPosition;
        private Vector3 baseLocalScale = Vector3.one;
        private bool basePoseCaptured;

        public ShelfItemType ItemType => itemType;
        public string PropLabel => propLabel;
        public Vector3 WorldPosition => transform.position;
        public bool IsHighlighted => isHighlighted;

        [Header("Scarcity")]
        [SerializeField] private float respawnSeconds = 75f;

        private Renderer[] allRenderers;
        private Collider[] allColliders;

        /// <summary>False while the item is picked up and waiting to respawn.</summary>
        public bool IsAvailable { get; private set; } = true;

        /// <summary>Hides the item after it was taken and brings it back after respawnSeconds.</summary>
        public void Consume()
        {
            if (!IsAvailable) return;
            IsAvailable = false;
            SetPhysicalActive(false);
            CancelInvoke(nameof(Restore));
            Invoke(nameof(Restore), Mathf.Max(5f, respawnSeconds));
        }

        private void Restore()
        {
            IsAvailable = true;
            SetPhysicalActive(true);
        }

        private void SetPhysicalActive(bool active)
        {
            if (allRenderers == null) allRenderers = GetComponentsInChildren<Renderer>(true);
            if (allColliders == null) allColliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < allRenderers.Length; i++) if (allRenderers[i] != null) allRenderers[i].enabled = active;
            for (int i = 0; i < allColliders.Length; i++) if (allColliders[i] != null) allColliders[i].enabled = active;
        }

        private void Awake()
        {
            if (!basePoseCaptured)
            {
                baseLocalPosition = transform.localPosition;
                baseLocalScale = transform.localScale;
                basePoseCaptured = true;
            }

            ApplyHighlightVisual(isHighlighted);
        }

        /// <summary>
        /// Wires prop metadata, renderers, and URP Lit normal/highlight materials from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(
            ShelfItemType type,
            string label,
            Renderer[] renderers,
            Material normalMat,
            Material highlightMat)
        {
            itemType = type;
            propLabel = label ?? string.Empty;
            targetRenderers = renderers;
            defaultMaterial = normalMat;
            highlightMaterial = highlightMat;

            baseLocalPosition = transform.localPosition;
            baseLocalScale = transform.localScale;
            basePoseCaptured = true;
            isHighlighted = false;

            ApplyHighlightVisual(false);
        }

        /// <summary>
        /// Swaps highlight material and applies subtle hover/scale feedback when nearby. Zero GC.
        /// </summary>
        public void SetHighlighted(bool highlighted)
        {
            if (!basePoseCaptured)
            {
                baseLocalPosition = transform.localPosition;
                baseLocalScale = transform.localScale;
                basePoseCaptured = true;
            }
            else if (isHighlighted == highlighted)
            {
                return;
            }

            isHighlighted = highlighted;
            ApplyHighlightVisual(highlighted);
        }

        private void ApplyHighlightVisual(bool highlighted)
        {
            Material targetMat = highlighted && highlightMaterial != null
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
                transform.localPosition = highlighted
                    ? baseLocalPosition + Vector3.up * highlightedHoverHeight
                    : baseLocalPosition;
                transform.localScale = highlighted
                    ? baseLocalScale * highlightedScaleMultiplier
                    : baseLocalScale;
            }
        }
    }
}
