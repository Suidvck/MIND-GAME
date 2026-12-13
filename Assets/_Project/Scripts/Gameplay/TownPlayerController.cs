using System;
using System.Collections.Generic;
using MindGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Camera-relative Town District player movement, crouch/sprint handling,
    /// static obstacle collision push-out, and held-prop/stealth gesture hooks. Zero per-frame GC.
    /// </summary>
    public sealed class TownPlayerController : MonoBehaviour, ITownPlayerController
    {
        private readonly struct CircleObstacle
        {
            public readonly float X;
            public readonly float Z;
            public readonly float Radius;

            public CircleObstacle(float x, float z, float radius)
            {
                X = x;
                Z = z;
                Radius = radius;
            }
        }

        private readonly struct AabbObstacle
        {
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinZ;
            public readonly float MaxZ;

            public AabbObstacle(float minX, float maxX, float minZ, float maxZ)
            {
                MinX = minX;
                MaxX = maxX;
                MinZ = minZ;
                MaxZ = maxZ;
            }
        }

        private static readonly RaycastHit[] CollisionHits = new RaycastHit[16];
        private static readonly Collider[] OverlapColliders = new Collider[16];
        private const float CollisionSkin = 0.02f;
        private const float MaxSweepRadius = 0.28f;
        private const int MaxSlideIterations = 3;
        private const float DepenetrationEpsilon = 0.002f;
        // Curbs, plinths and ramps lower than this are walked over: the capsule sweep starts this far above the feet.
        private const float StepHeight = 0.35f;

        private static readonly CircleObstacle[] StaticCircleObstacles =
        {
            new CircleObstacle(0.0f, 0.0f, 2.2f),   // Central Fountain
            new CircleObstacle(-8.5f, -2.0f, 0.65f), // West Cafe Table South
            new CircleObstacle(-8.5f, 3.0f, 0.65f)   // West Cafe Table North
        };

        private static readonly AabbObstacle[] StaticAabbObstacles =
        {
            new AabbObstacle(-11.62f, -9.38f, -1.72f, 2.72f),   // West Cafe Counter
            new AabbObstacle(-2.42f, 2.42f, 9.78f, 13.52f),     // North Newsstand & Counter
            new AabbObstacle(-6.35f, -3.65f, 8.80f, 10.20f),    // North Bench West
            new AabbObstacle(3.65f, 6.35f, 8.80f, 10.20f),      // North Bench East
            new AabbObstacle(-12.52f, -8.48f, -12.52f, -8.48f), // SW Tobacco Kiosk
            new AabbObstacle(-9.47f, -7.73f, -11.42f, -8.18f),  // SW Tobacco Counter
            new AabbObstacle(12.50f, 13.50f, -14.00f, -1.00f),  // East Divider Wall South of Iron Gate
            new AabbObstacle(12.50f, 13.50f, 1.00f, 14.00f)     // East Divider Wall North of Iron Gate
        };

        [Header("Config & Camera")]
        [SerializeField] private NpcQueueConfigSO townConfig;
        [SerializeField] private MonoBehaviour cameraControllerSource;

        [Header("Movement & Bounds Tuning")]
        [SerializeField] private float turnSpeedDegreesPerSec = 720f;
        [SerializeField] private float townMinX = -13.5f;
        [SerializeField] private float townMaxXLocked = 12.5f;
        [SerializeField] private float townMaxXUnlocked = 24.2f;
        [SerializeField] private float townMinZ = -13.5f;
        [SerializeField] private float townMaxZ = 13.5f;
        [SerializeField] private float alleyMinZ = -4.8f;
        [SerializeField] private float alleyMaxZ = 4.8f;
        [SerializeField] private float footstepIntervalWalk = 0.48f;
        [SerializeField] private float footstepIntervalSprint = 0.34f;

        private CapsuleCollider cachedCollider;
        private ITownCameraController cameraController;
        private ITownSessionController cachedSessionController;
        private NpcQueueConfigSO runtimeFallbackConfig;
        private float footstepTimer;
        private int lastUnlockedFrame = -1;

        public event Action<bool> OnCrouchStateChanged;
        public event Action<bool> OnActCasualStateChanged;
        public event Action<ShelfItemType> OnHeldPropChanged;
        public event Action<StealthActionType> OnStealthGestureTriggered;

        public Transform PlayerTransform => transform;
        public Vector3 WorldPosition => transform.position;
        public Vector3 Forward => transform.forward;
        public bool IsCrouching { get; private set; }
        public bool IsActingCasual { get; private set; }
        public bool IsMovementLocked { get; private set; }
        public ShelfItemType HeldPropItem { get; private set; } = ShelfItemType.None;
        public StealthActionType ActiveStealthGesture { get; private set; } = StealthActionType.None;
        public float StealthGestureTimeRemaining { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsAlleyGateUnlocked { get; private set; }
        public bool IsConfinedToBackAlley { get; private set; }
        public float CurrentSpeed { get; private set; }
        public float VisionRangeMultiplier
        {
            get
            {
                NpcQueueConfigSO cfg = ResolveConfig();
                return IsCrouching ? cfg.crouchVisionRangeMultiplier : 1.0f;
            }
        }

        private void Awake()
        {
            ServiceRegistry.Register<ITownPlayerController>(this);
            cachedCollider = GetComponent<CapsuleCollider>();
            if (cachedCollider == null)
            {
                cachedCollider = GetComponentInChildren<CapsuleCollider>();
            }
            TownNavigationGrid.RegisterDynamicCollider(cachedCollider);

            ResolveCameraController();
        }

        private void OnDestroy()
        {
            TownNavigationGrid.UnregisterDynamicCollider(cachedCollider);
            ServiceRegistry.Unregister<ITownPlayerController>(this);
            if (runtimeFallbackConfig != null)
            {
                DestroyImmediate(runtimeFallbackConfig);
                runtimeFallbackConfig = null;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (StealthGestureTimeRemaining > 0f && dt > 0f)
            {
                StealthGestureTimeRemaining = Mathf.Max(0f, StealthGestureTimeRemaining - dt);
                if (StealthGestureTimeRemaining <= 0f)
                {
                    ActiveStealthGesture = StealthActionType.None;
                }
            }

            if (IsMovementLocked)
            {
                CurrentSpeed = 0f;
                IsSprinting = false;
                return;
            }

            Keyboard keyboard = Keyboard.current;
            Vector2 moveInput = Vector2.zero;
            bool sprintHeld = false;

            if (keyboard != null)
            {
                if (keyboard.spaceKey.wasPressedThisFrame && Time.frameCount != lastUnlockedFrame)
                {
                    TriggerActCasualInput();
                }

                if (keyboard.cKey.wasPressedThisFrame || keyboard.leftCtrlKey.wasPressedThisFrame)
                {
                    SetCrouching(!IsCrouching);
                }

                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveInput.x -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveInput.x += 1f;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) moveInput.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) moveInput.y -= 1f;

                sprintHeld = keyboard.leftShiftKey.isPressed;
                if (IsActingCasual && sprintHeld && moveInput.sqrMagnitude > 0.0001f)
                {
                    SetActingCasual(false);
                }
            }

            TickMovement(moveInput, sprintHeld, dt);
        }

        /// <summary>
        /// Wires Town config and camera controller references from scene builders or tests.
        /// </summary>
        public void ConfigureReferences(NpcQueueConfigSO config, MonoBehaviour townCameraComponent = null)
        {
            townConfig = config;
            cameraControllerSource = townCameraComponent;
            cameraController = townCameraComponent as ITownCameraController;
            ServiceRegistry.Register<ITownPlayerController>(this);
        }

        public void SetCameraController(ITownCameraController camera)
        {
            cameraController = camera;
            cameraControllerSource = camera as MonoBehaviour;
        }

        public void SetAlleyGateUnlocked(bool unlocked)
        {
            IsAlleyGateUnlocked = unlocked;
        }

        public void SetConfinedToBackAlley(bool confined)
        {
            IsConfinedToBackAlley = confined;
        }

        public void SetActingCasual(bool actingCasual)
        {
            if (actingCasual)
            {
                if (IsCrouching)
                {
                    SetCrouching(false);
                }

                IsSprinting = false;
                if (IsActingCasual)
                {
                    return;
                }

                IsActingCasual = true;
                OnActCasualStateChanged?.Invoke(true);
                GameEvents.RaisePlayerActCasualChanged(true);
                PlayAudio(AudioCueType.ActCasual);
                return;
            }

            if (!IsActingCasual)
            {
                return;
            }

            IsActingCasual = false;
            OnActCasualStateChanged?.Invoke(false);
            GameEvents.RaisePlayerActCasualChanged(false);
        }

        public void TriggerActCasualInput()
        {
            if (IsMovementLocked)
            {
                return;
            }

            if (!IsActingCasual)
            {
                SetActingCasual(true);
                return;
            }

            if (!HasAnyNpcInPostPluckScrutiny())
            {
                SetActingCasual(false);
            }
        }

        public void SetCrouching(bool crouching)
        {
            if (crouching)
            {
                SetActingCasual(false);
            }

            if (IsCrouching == crouching)
            {
                return;
            }

            IsCrouching = crouching;
            if (cachedCollider != null)
            {
                if (IsCrouching)
                {
                    cachedCollider.height = 1.15f;
                    cachedCollider.center = new Vector3(0f, 0.575f, 0f);
                }
                else
                {
                    cachedCollider.height = 1.80f;
                    cachedCollider.center = new Vector3(0f, 0.90f, 0f);
                }
            }

            OnCrouchStateChanged?.Invoke(IsCrouching);
            GameEvents.RaisePlayerCrouchChanged(IsCrouching);
        }

        public void SetMovementLocked(bool locked)
        {
            if (!locked && IsMovementLocked)
            {
                lastUnlockedFrame = Time.frameCount;
            }

            IsMovementLocked = locked;
            if (locked)
            {
                CurrentSpeed = 0f;
                IsSprinting = false;
            }
        }

        public void TeleportTo(Vector3 position, float yawDegrees)
        {
            Vector3 resolved = ConstrainAndResolveCollisions(new Vector3(position.x, 0f, position.z));
            transform.SetPositionAndRotation(resolved, Quaternion.Euler(0f, yawDegrees, 0f));
            CurrentSpeed = 0f;
            footstepTimer = 0f;
        }

        public void SetHeldPropVisual(ShelfItemType itemType)
        {
            HeldPropItem = itemType;
            OnHeldPropChanged?.Invoke(itemType);
        }

        public void PlayStealthGesture(StealthActionType action)
        {
            ActiveStealthGesture = action;
            StealthGestureTimeRemaining = action != StealthActionType.None ? 0.45f : 0f;
            OnStealthGestureTriggered?.Invoke(action);
        }

        /// <summary>
        /// Moves the player along camera-relative XZ axes, resolves static obstacle collisions,
        /// and clamps to Town / Alley bounds with zero GC allocations.
        /// </summary>
        public void TickMovement(Vector2 moveInput, bool sprintHeld, float deltaTime)
        {
            if (IsMovementLocked || deltaTime <= 0f)
            {
                CurrentSpeed = 0f;
                IsSprinting = false;
                return;
            }

            if (moveInput.sqrMagnitude <= 0.0001f)
            {
                CurrentSpeed = 0f;
                IsSprinting = false;
                footstepTimer = 0f;
                return;
            }

            NpcQueueConfigSO cfg = ResolveConfig();
            Vector2 normalizedInput = moveInput.sqrMagnitude > 1f ? moveInput.normalized : moveInput;

            ITownCameraController cam = ResolveCameraController();
            float camYawRad = (cam != null ? cam.CurrentYaw : 0f) * Mathf.Deg2Rad;
            float sinYaw = Mathf.Sin(camYawRad);
            float cosYaw = Mathf.Cos(camYawRad);

            Vector3 camForward = new Vector3(sinYaw, 0f, cosYaw);
            Vector3 camRight = new Vector3(cosYaw, 0f, -sinYaw);

            Vector3 moveDir = camRight * normalizedInput.x + camForward * normalizedInput.y;
            float moveMag = moveDir.magnitude;
            if (moveMag > 0.0001f)
            {
                moveDir /= moveMag;
            }

            bool sprinting = !IsCrouching && !IsActingCasual && sprintHeld;
            IsSprinting = sprinting;

            float speed = IsCrouching
                ? cfg.playerCrouchSpeed
                : (IsActingCasual
                    ? cfg.playerCasualWalkSpeed
                    : (sprinting ? cfg.playerSprintSpeed : cfg.playerWalkSpeed));
            CurrentSpeed = speed;

            Vector3 start = transform.position;
            Vector3 candidate = start + moveDir * (speed * deltaTime);
            candidate.y = 0f;
            candidate = ConstrainAndResolveCollisions(candidate);
            candidate = SweepWorldColliders(start, candidate);
            transform.position = candidate;

            if (moveDir.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeedDegreesPerSec * deltaTime);
            }

            if (!IsCrouching)
            {
                footstepTimer += deltaTime;
                float interval = sprinting ? footstepIntervalSprint : footstepIntervalWalk;
                if (footstepTimer >= interval)
                {
                    footstepTimer -= interval;
                    PlayAudio(AudioCueType.FootstepSoft);
                }
            }
        }

        private Vector3 ConstrainAndResolveCollisions(Vector3 pos)
        {
            pos.y = 0f;
            float playerRadius = GetPlayerRadius();

            for (int iter = 0; iter < 2; iter++)
            {
                pos = ClampToWorldBounds(pos);

                if (WorldLayoutState.LondonV3Active)
                {
                    // The V3 map has real mesh colliders; the legacy hand-placed town obstacles are invisible walls there.
                    break;
                }

                for (int c = 0; c < StaticCircleObstacles.Length; c++)
                {
                    CircleObstacle circle = StaticCircleObstacles[c];
                    float dx = pos.x - circle.X;
                    float dz = pos.z - circle.Z;
                    float distSq = dx * dx + dz * dz;
                    float minDist = circle.Radius + playerRadius;
                    if (distSq < minDist * minDist)
                    {
                        if (distSq > 0.00001f)
                        {
                            float dist = Mathf.Sqrt(distSq);
                            float scale = minDist / dist;
                            pos.x = circle.X + dx * scale;
                            pos.z = circle.Z + dz * scale;
                        }
                        else
                        {
                            pos.x = circle.X;
                            pos.z = circle.Z - minDist;
                        }
                    }
                }

                for (int b = 0; b < StaticAabbObstacles.Length; b++)
                {
                    AabbObstacle box = StaticAabbObstacles[b];
                    float minX = box.MinX - playerRadius;
                    float maxX = box.MaxX + playerRadius;
                    float minZ = box.MinZ - playerRadius;
                    float maxZ = box.MaxZ + playerRadius;
                    if (pos.x > minX && pos.x < maxX &&
                        pos.z > minZ && pos.z < maxZ)
                    {
                        float penLeft = pos.x - minX;
                        float penRight = maxX - pos.x;
                        float penBottom = pos.z - minZ;
                        float penTop = maxZ - pos.z;

                        float minPen = penLeft;
                        int side = 0;
                        if (penRight < minPen)
                        {
                            minPen = penRight;
                            side = 1;
                        }
                        if (penBottom < minPen)
                        {
                            minPen = penBottom;
                            side = 2;
                        }
                        if (penTop < minPen)
                        {
                            side = 3;
                        }

                        switch (side)
                        {
                            case 0:
                                pos.x = minX;
                                break;
                            case 1:
                                pos.x = maxX;
                                break;
                            case 2:
                                pos.z = minZ;
                                break;
                            default:
                                pos.z = maxZ;
                                break;
                        }
                    }
                }
            }

            return ClampToWorldBounds(pos);
        }

        private float GetPlayerRadius()
        {
            if (cachedCollider == null)
            {
                return 0.36f;
            }

            Vector3 scale = cachedCollider.transform.lossyScale;
            return cachedCollider.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        }

        private Vector3 SweepWorldColliders(Vector3 start, Vector3 target)
        {
            float baseRadius = GetPlayerRadius();
            float radius = Mathf.Min(baseRadius, MaxSweepRadius);
            float scaleY = cachedCollider != null ? Mathf.Abs(cachedCollider.transform.lossyScale.y) : 1f;
            float height = cachedCollider != null ? Mathf.Max(cachedCollider.height * scaleY, radius * 2f) : 1.80f;
            float centerY = cachedCollider != null ? cachedCollider.center.y * scaleY : 0.90f;
            float stepLift = Mathf.Min(StepHeight, Mathf.Max(0f, height - radius * 2f - 0.05f));

            // Push cleanly out of any initial BoxCollider edge/corner overlap along XZ before sweeping.
            start = DepenetrateHorizontal(start, radius, height, centerY, stepLift);

            Vector3 bottom = new Vector3(start.x, start.y + centerY - height * 0.5f + radius + stepLift, start.z);
            Vector3 top = new Vector3(start.x, start.y + centerY + height * 0.5f - radius, start.z);
            Vector3 remaining = target - start;
            remaining.y = 0f;
            float castRadius = Mathf.Max(0.01f, radius - CollisionSkin);
            Vector3 prevWallNormal = Vector3.zero;
            bool hasPrevNormal = false;

            for (int iteration = 0; iteration < MaxSlideIterations; iteration++)
            {
                float distance = remaining.magnitude;
                if (distance <= 0.0001f)
                {
                    break;
                }

                int count = Physics.CapsuleCastNonAlloc(bottom, top, castRadius,
                    remaining / distance, CollisionHits, distance + CollisionSkin, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                int nearest = -1;
                float nearestDistance = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    RaycastHit candidateHit = CollisionHits[i];
                    Collider hitCollider = candidateHit.collider;
                    if (hitCollider == null ||
                        hitCollider.transform == transform ||
                        hitCollider.transform.IsChildOf(transform) ||
                        TownNpcAgent.IsRegisteredNpcCollider(hitCollider))
                    {
                        continue;
                    }

                    // Ignore floor/shallow ramps so they never collapse horizontal slide normal to zero.
                    if (Mathf.Abs(candidateHit.normal.y) > 0.7f)
                    {
                        continue;
                    }

                    // If already overlapping at distance ~0, let the player walk away freely instead of freezing.
                    if (candidateHit.distance <= 0.0001f)
                    {
                        Vector3 horizNormal = candidateHit.normal;
                        horizNormal.y = 0f;
                        if (horizNormal.sqrMagnitude <= 0.0001f || Vector3.Dot(remaining, horizNormal) >= 0f)
                        {
                            continue;
                        }
                    }

                    float hitDistance = candidateHit.distance;
                    if (hitDistance < nearestDistance)
                    {
                        nearestDistance = hitDistance;
                        nearest = i;
                    }
                }

                if (nearest < 0)
                {
                    start += remaining;
                    break;
                }

                RaycastHit hit = CollisionHits[nearest];
                float safeDistance = Mathf.Max(0f, hit.distance - CollisionSkin);
                Vector3 moved = remaining.normalized * safeDistance;
                start += moved;
                remaining -= moved;
                Vector3 normal = hit.normal;
                normal.y = 0f;
                if (normal.sqrMagnitude <= 0.0001f)
                {
                    break;
                }

                normal.Normalize();
                float intoSurface = Vector3.Dot(remaining, normal);
                if (intoSurface < 0f)
                {
                    Vector3 projected = remaining - normal * intoSurface;
                    projected.y = 0f;

                    // On obtuse two-wall contacts, keep sliding along the more open surface instead of collapsing to zero.
                    if (hasPrevNormal && projected.sqrMagnitude <= 0.000001f)
                    {
                        float prevDot = Vector3.Dot(prevWallNormal, normal);
                        if (prevDot > -0.95f && prevDot < 0.95f)
                        {
                            Vector3 bisector = (prevWallNormal + normal);
                            bisector.y = 0f;
                            if (bisector.sqrMagnitude > 0.0001f)
                            {
                                projected = bisector.normalized * Mathf.Min(0.01f, remaining.magnitude);
                            }
                        }
                    }

                    remaining = projected;
                }

                prevWallNormal = normal;
                hasPrevNormal = true;

                bottom = new Vector3(start.x, start.y + centerY - height * 0.5f + radius + stepLift, start.z);
                top = new Vector3(start.x, start.y + centerY + height * 0.5f - radius, start.z);
            }

            // Guarantee no residual overlap after multi-pass sliding.
            start = DepenetrateHorizontal(start, radius, height, centerY, stepLift);
            start.y = 0f;
            return ClampToWorldBounds(start);
        }

        private Vector3 DepenetrateHorizontal(Vector3 pos, float radius, float height, float centerY, float stepLift)
        {
            if (cachedCollider == null)
            {
                return pos;
            }

            Vector3 bottom = new Vector3(pos.x, pos.y + centerY - height * 0.5f + radius + stepLift, pos.z);
            Vector3 top = new Vector3(pos.x, pos.y + centerY + height * 0.5f - radius, pos.z);
            int overlapCount = Physics.OverlapCapsuleNonAlloc(
                bottom,
                top,
                radius,
                OverlapColliders,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            if (overlapCount <= 0)
            {
                return pos;
            }

            Vector3 colliderPos = cachedCollider.transform.position;
            Quaternion colliderRot = cachedCollider.transform.rotation;
            Vector3 totalPush = Vector3.zero;

            for (int i = 0; i < overlapCount; i++)
            {
                Collider other = OverlapColliders[i];
                OverlapColliders[i] = null;
                if (other == null ||
                    other == cachedCollider ||
                    other.transform == transform ||
                    other.transform.IsChildOf(transform) ||
                    TownNpcAgent.IsRegisteredNpcCollider(other))
                {
                    continue;
                }

                if (Physics.ComputePenetration(
                    cachedCollider,
                    colliderPos + pos - transform.position,
                    colliderRot,
                    other,
                    other.transform.position,
                    other.transform.rotation,
                    out Vector3 direction,
                    out float distance))
                {
                    if (Mathf.Abs(direction.y) > 0.7f || distance <= 0f)
                    {
                        continue;
                    }

                    direction.y = 0f;
                    if (direction.sqrMagnitude > 0.0001f)
                    {
                        direction.Normalize();
                        totalPush += direction * (distance + DepenetrationEpsilon);
                    }
                }
            }

            if (totalPush.sqrMagnitude > 0.000001f)
            {
                // Clamp single-frame push-out so corners can never launch the player across the map.
                float maxPush = 0.45f;
                if (totalPush.sqrMagnitude > maxPush * maxPush)
                {
                    totalPush = totalPush.normalized * maxPush;
                }

                pos.x += totalPush.x;
                pos.z += totalPush.z;
            }

            return ClampToWorldBounds(pos);
        }

        private Vector3 ClampToWorldBounds(Vector3 pos)
        {
            if (IsConfinedToBackAlley)
            {
                if (WorldLayoutState.LondonV3Active)
                {
                    pos.x = Mathf.Clamp(pos.x, 18.5f, 27.0f);
                    pos.z = Mathf.Clamp(pos.z, -0.5f, 6.0f);
                    pos.y = 0f;
                    return pos;
                }

                pos.x = Mathf.Clamp(pos.x, 14.0f, 23.8f);
                pos.z = Mathf.Clamp(pos.z, -4.2f, 4.2f);
                pos.y = 0f;
                return pos;
            }

            if (WorldLayoutState.LondonV3Active)
            {
                // V3 district spans the whole map; real colliders bound it. Only the mission gate still limits east travel.
                float v3MaxX = IsAlleyGateUnlocked ? WorldLayoutState.V3MaxX : townMaxXLocked;
                pos.x = Mathf.Clamp(pos.x, WorldLayoutState.V3MinX, v3MaxX);
                pos.z = Mathf.Clamp(pos.z, WorldLayoutState.V3MinZ, WorldLayoutState.V3MaxZ);
                pos.y = 0f;
                return pos;
            }

            float maxX = IsAlleyGateUnlocked ? townMaxXUnlocked : townMaxXLocked;
            pos.x = Mathf.Clamp(pos.x, townMinX, maxX);

            if (IsAlleyGateUnlocked && pos.x >= 13.4f)
            {
                pos.z = Mathf.Clamp(pos.z, alleyMinZ, alleyMaxZ);
            }
            else
            {
                pos.z = Mathf.Clamp(pos.z, townMinZ, townMaxZ);
            }

            pos.y = 0f;
            return pos;
        }

        private bool HasAnyNpcInPostPluckScrutiny()
        {
            if (cachedSessionController is UnityEngine.Object unityObj && unityObj == null)
            {
                cachedSessionController = null;
            }

            if (cachedSessionController == null)
            {
                ServiceRegistry.TryGet(out cachedSessionController);
            }

            if (cachedSessionController == null)
            {
                return false;
            }

            if (cachedSessionController.GetScrutinySnapshot().isActive)
            {
                return true;
            }

            IReadOnlyList<ITownNpcController> npcs = cachedSessionController.TownNpcs;
            if (npcs == null)
            {
                return false;
            }

            for (int i = 0; i < npcs.Count; i++)
            {
                ITownNpcController npc = npcs[i];
                if (npc != null &&
                    !npc.IsEliminated &&
                    npc.BehaviorState == NpcBehaviorState.PostPluckScrutiny)
                {
                    return true;
                }
            }

            return false;
        }

        private NpcQueueConfigSO ResolveConfig()
        {
            if (townConfig != null)
            {
                return townConfig;
            }

            if (runtimeFallbackConfig == null)
            {
                runtimeFallbackConfig = ScriptableObject.CreateInstance<NpcQueueConfigSO>();
                DefaultSampleNpcFactory.ApplyDefaultTownDistrictTuning(runtimeFallbackConfig);
            }

            return runtimeFallbackConfig;
        }

        private ITownCameraController ResolveCameraController()
        {
            if (cameraController is UnityEngine.Object unityObj && unityObj == null)
            {
                cameraController = null;
            }

            if (cameraController == null && cameraControllerSource != null)
            {
                cameraController = cameraControllerSource as ITownCameraController;
            }

            if (cameraController == null)
            {
                ServiceRegistry.TryGet(out cameraController);
            }

            return cameraController;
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
