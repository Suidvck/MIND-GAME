using MindGame.Core;
using UnityEngine;

namespace MindGame.World
{
    /// <summary>
    /// Controls the steel divider door pivot swing, collider blocking, and Red/Green lock indicator lamp.
    /// Zero per-frame allocations.
    /// </summary>
    public sealed class LockableDoorController : MonoBehaviour, IDoorController
    {
        [Header("Door References")]
        [SerializeField] private Transform doorPivot;
        [SerializeField] private Renderer lockIndicatorRenderer;
        [SerializeField] private Collider doorCollider;

        [Header("Lock Indicator Materials")]
        [SerializeField] private Material lockedLampMaterial;
        [SerializeField] private Material unlockedLampMaterial;

        [Header("Swing Tuning")]
        [SerializeField] private float openAngleDegrees = -95f;
        [SerializeField] private float swingSpeedDegreesPerSec = 360f;

        private float currentAngle;
        private float targetAngle;

        public bool IsLocked { get; private set; }
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            ServiceRegistry.Register<IDoorController>(this);
            currentAngle = IsOpen ? openAngleDegrees : 0f;
            targetAngle = currentAngle;

            if (doorPivot != null)
            {
                doorPivot.localRotation = Quaternion.Euler(0f, currentAngle, 0f);
            }

            if (doorCollider != null)
            {
                doorCollider.enabled = !IsOpen;
            }

            ApplyIndicatorMaterial();
        }

        private void OnDestroy()
        {
            ServiceRegistry.Unregister<IDoorController>(this);
        }

        private void Update()
        {
            if (doorPivot == null || Mathf.Approximately(currentAngle, targetAngle))
            {
                return;
            }

            currentAngle = Mathf.MoveTowards(currentAngle, targetAngle, swingSpeedDegreesPerSec * Time.deltaTime);
            doorPivot.localRotation = Quaternion.Euler(0f, currentAngle, 0f);
        }

        /// <summary>
        /// Wires door pivot, indicator renderer, door collider, and lock/unlock URP materials.
        /// </summary>
        public void ConfigureReferences(
            Transform pivot,
            Renderer indicatorRenderer,
            Collider collider,
            Material lockedMat,
            Material unlockedMat)
        {
            doorPivot = pivot;
            lockIndicatorRenderer = indicatorRenderer;
            doorCollider = collider;
            lockedLampMaterial = lockedMat;
            unlockedLampMaterial = unlockedMat;

            IsOpen = false;
            IsLocked = false;
            currentAngle = 0f;
            targetAngle = 0f;

            if (doorPivot != null)
            {
                doorPivot.localRotation = Quaternion.identity;
            }

            if (doorCollider != null)
            {
                doorCollider.enabled = true;
            }

            ApplyIndicatorMaterial();
            ServiceRegistry.Register<IDoorController>(this);
        }

        /// <summary>
        /// Sets the door open/closed and locked/unlocked state synchronously, updating lamp material and collider.
        /// </summary>
        public void SetDoorState(bool open, bool locked)
        {
            IsOpen = open;
            IsLocked = locked;
            targetAngle = open ? openAngleDegrees : 0f;

            if (doorCollider != null)
            {
                doorCollider.enabled = !open;
            }

            ApplyIndicatorMaterial();
        }

        private void ApplyIndicatorMaterial()
        {
            if (lockIndicatorRenderer == null)
            {
                return;
            }

            Material mat = IsLocked ? lockedLampMaterial : unlockedLampMaterial;
            if (mat != null && lockIndicatorRenderer.sharedMaterial != mat)
            {
                lockIndicatorRenderer.sharedMaterial = mat;
            }
        }
    }
}
