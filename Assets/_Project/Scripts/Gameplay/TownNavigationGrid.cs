using System.Collections.Generic;
using MindGame.Core;
using UnityEngine;

namespace MindGame.Gameplay
{
    /// <summary>
    /// Lightweight, Zero-GC 2D physics-baked A* navigation grid for LondonSpyWorldV3 (and fallback Town).
    /// Respects building colliders, keeps clearance from walls via a soft clearance cost,
    /// honors the 0.35 m step-up limit, prevents diagonal corner-cutting, and smooths paths.
    /// All A* scratch buffers are pre-allocated once when the grid is built.
    /// </summary>
    public static class TownNavigationGrid
    {
        private const float CellSize = 0.5f;
        private const float AgentRadius = 0.30f;
        private const float StepHeight = 0.35f;
        private const float MinGroundNormalY = 0.5f;
        private const float MinX = -19.5f;
        private const float MaxX = 27.5f;
        private const float MinZ = -22.0f;
        private const float MaxZ = 22.0f;

        private const int WallPenaltyNear = 18;   // 1 cell from wall (0.5 m)
        private const int WallPenaltyMid = 6;     // 2 cells from wall (1.0 m)
        private const int CardinalCost = 10;
        private const int DiagonalCost = 14;
        private const int MaxExpansions = 4096;

        private static readonly int[] DirX = { -1, 1, 0, 0, -1, -1, 1, 1 };
        private static readonly int[] DirZ = { 0, 0, -1, 1, -1, 1, -1, 1 };

        private static bool isBuilt;
        private static bool builtForV3;
        private static int width;
        private static int height;
        private static int totalCells;

        private static bool[] walkable;
        private static float[] groundY;
        private static int[] clearance;
        private static int[] wallPenalty;

        // Pre-allocated A* scratch buffers (Zero GC during queries)
        private static int[] gScore;
        private static int[] fScore;
        private static int[] parentCell;
        private static int[] seenStamp;
        private static int[] closedStamp;
        private static int[] heap;
        private static int[] heapPos;
        private static int[] rawPath;
        private static int[] smoothPath;
        private static int currentStamp;

        private static readonly HashSet<Collider> IgnoredDynamicColliders = new HashSet<Collider>();
        private static readonly Collider[] OverlapBuffer = new Collider[12];
        private static readonly RaycastHit[] GroundProbeHits = new RaycastHit[8];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            isBuilt = false;
            builtForV3 = false;
            currentStamp = 0;
            IgnoredDynamicColliders.Clear();
        }

        public static void RegisterDynamicCollider(Collider col)
        {
            if (col != null)
            {
                IgnoredDynamicColliders.Add(col);
            }
        }

        public static void UnregisterDynamicCollider(Collider col)
        {
            if (!ReferenceEquals(col, null))
            {
                IgnoredDynamicColliders.Remove(col);
            }
        }

        public static void Invalidate()
        {
            isBuilt = false;
        }

        public static void EnsureBuilt()
        {
            bool v3Now = WorldLayoutState.LondonV3Active;
            if (isBuilt && builtForV3 == v3Now)
            {
                return;
            }

            BakeGrid(v3Now);
        }

        /// <summary>
        /// Checks whether a straight XZ segment between two points is clear of static obstacles and steep steps.
        /// Zero GC.
        /// </summary>
        public static bool IsSegmentClear(Vector3 a, Vector3 b)
        {
            EnsureBuilt();
            int ca = WorldToCell(a.x, a.z);
            int cb = WorldToCell(b.x, b.z);
            if (ca < 0 || cb < 0)
            {
                return false;
            }

            return IsCellLineClear(ca, cb);
        }

        /// <summary>
        /// Computes a smoothed A* path into caller-provided outWaypoints buffer with zero allocations.
        /// </summary>
        public static bool TryFindPath(
            Vector3 startWorld,
            Vector3 goalWorld,
            Vector3[] outWaypoints,
            out int waypointCount,
            int maxWaypoints)
        {
            waypointCount = 0;
            if (outWaypoints == null || maxWaypoints <= 0)
            {
                return false;
            }

            EnsureBuilt();

            int start = FindNearestWalkableCell(startWorld.x, startWorld.z, 5);
            int goal = FindNearestWalkableCell(goalWorld.x, goalWorld.z, 5);
            if (start < 0 || goal < 0)
            {
                return false;
            }

            if (start == goal)
            {
                outWaypoints[0] = CellToWorld(goal);
                waypointCount = 1;
                return true;
            }

            // Fast path: straight line clear with no walls or steep steps
            if (IsCellLineClear(start, goal))
            {
                outWaypoints[0] = new Vector3(goalWorld.x, groundY[goal], goalWorld.z);
                waypointCount = 1;
                return true;
            }

            currentStamp++;
            if (currentStamp >= int.MaxValue - 10)
            {
                System.Array.Clear(seenStamp, 0, seenStamp.Length);
                System.Array.Clear(closedStamp, 0, closedStamp.Length);
                currentStamp = 1;
            }

            int goalX = goal / height;
            int goalZ = goal % height;

            int heapSize = 0;
            seenStamp[start] = currentStamp;
            gScore[start] = 0;
            fScore[start] = Heuristic(start / height, start % height, goalX, goalZ);
            parentCell[start] = -1;
            HeapPush(start, ref heapSize);

            int bestReached = start;
            int bestHeuristic = Heuristic(start / height, start % height, goalX, goalZ);
            int expansions = 0;
            bool found = false;

            while (heapSize > 0 && expansions < MaxExpansions)
            {
                int current = HeapPop(ref heapSize);
                if (current == goal)
                {
                    found = true;
                    break;
                }

                closedStamp[current] = currentStamp;
                expansions++;

                int cx = current / height;
                int cz = current % height;
                int curG = gScore[current];
                float curY = groundY[current];

                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + DirX[d];
                    int nz = cz + DirZ[d];
                    if (nx < 0 || nx >= width || nz < 0 || nz >= height)
                    {
                        continue;
                    }

                    int next = nx * height + nz;
                    if (!walkable[next] || closedStamp[next] == currentStamp)
                    {
                        continue;
                    }

                    if (Mathf.Abs(groundY[next] - curY) > StepHeight)
                    {
                        continue;
                    }

                    // Prevent diagonal corner cutting across walls/buildings
                    if (d >= 4)
                    {
                        int sideA = (cx + DirX[d]) * height + cz;
                        int sideB = cx * height + (cz + DirZ[d]);
                        if (!walkable[sideA] || !walkable[sideB])
                        {
                            continue;
                        }

                        if (Mathf.Abs(groundY[sideA] - curY) > StepHeight ||
                            Mathf.Abs(groundY[sideB] - curY) > StepHeight)
                        {
                            continue;
                        }
                    }

                    int stepCost = (d < 4 ? CardinalCost : DiagonalCost) + wallPenalty[next];
                    int tentativeG = curG + stepCost;
                    bool isSeen = seenStamp[next] == currentStamp;
                    if (isSeen && tentativeG >= gScore[next])
                    {
                        continue;
                    }

                    parentCell[next] = current;
                    gScore[next] = tentativeG;
                    int h = Heuristic(nx, nz, goalX, goalZ);
                    fScore[next] = tentativeG + h;

                    if (h < bestHeuristic)
                    {
                        bestHeuristic = h;
                        bestReached = next;
                    }

                    if (!isSeen)
                    {
                        seenStamp[next] = currentStamp;
                        HeapPush(next, ref heapSize);
                    }
                    else
                    {
                        HeapDecreaseKey(next);
                    }
                }
            }

            int traceEnd = found ? goal : bestReached;
            if (traceEnd == start)
            {
                return false;
            }

            int rawCount = 0;
            for (int c = traceEnd; c != -1 && rawCount < rawPath.Length; c = parentCell[c])
            {
                rawPath[rawCount++] = c;
            }

            // Reverse in place so rawPath[0] == start and rawPath[rawCount - 1] == traceEnd
            for (int i = 0; i < rawCount / 2; i++)
            {
                int tmp = rawPath[i];
                rawPath[i] = rawPath[rawCount - 1 - i];
                rawPath[rawCount - 1 - i] = tmp;
            }

            // Greedy line-of-sight smoothing (Zero GC)
            int smoothCount = 0;
            int anchor = 0;
            smoothPath[smoothCount++] = rawPath[0];
            while (anchor < rawCount - 1 && smoothCount < smoothPath.Length)
            {
                int far = anchor + 1;
                for (int k = rawCount - 1; k > anchor + 1; k--)
                {
                    if (IsCellLineClear(rawPath[anchor], rawPath[k]))
                    {
                        far = k;
                        break;
                    }
                }

                smoothPath[smoothCount++] = rawPath[far];
                anchor = far;
            }

            // Skip start node (index 0) and write remaining nodes into caller buffer
            int copyLimit = Mathf.Min(maxWaypoints, smoothCount - 1);
            for (int i = 0; i < copyLimit; i++)
            {
                int cell = smoothPath[i + 1];
                if (found && i == smoothCount - 2)
                {
                    outWaypoints[i] = new Vector3(goalWorld.x, groundY[cell], goalWorld.z);
                }
                else
                {
                    outWaypoints[i] = CellToWorld(cell);
                }
            }

            waypointCount = copyLimit;
            return waypointCount > 0;
        }

        private static void BakeGrid(bool v3Active)
        {
            Physics.SyncTransforms();

            width = Mathf.CeilToInt((MaxX - MinX) / CellSize) + 1;
            height = Mathf.CeilToInt((MaxZ - MinZ) / CellSize) + 1;
            totalCells = width * height;

            walkable = new bool[totalCells];
            groundY = new float[totalCells];
            clearance = new int[totalCells];
            wallPenalty = new int[totalCells];

            gScore = new int[totalCells];
            fScore = new int[totalCells];
            parentCell = new int[totalCells];
            seenStamp = new int[totalCells];
            closedStamp = new int[totalCells];
            heap = new int[totalCells + 1];
            heapPos = new int[totalCells];
            rawPath = new int[512];
            smoothPath = new int[128];
            currentStamp = 0;

            for (int ix = 0; ix < width; ix++)
            {
                float x = MinX + ix * CellSize;
                for (int iz = 0; iz < height; iz++)
                {
                    float z = MinZ + iz * CellSize;
                    int idx = ix * height + iz;

                    if (!TrySampleGround(x, z, out float gy))
                    {
                        walkable[idx] = false;
                        groundY[idx] = 0f;
                        continue;
                    }

                    groundY[idx] = gy;
                    walkable[idx] = !IsCapsuleBlockedByStatic(x, gy, z);
                }
            }

            // Compute Manhattan wall clearance using BFS queue
            Queue<int> queue = new Queue<int>(totalCells / 4);
            for (int i = 0; i < totalCells; i++)
            {
                if (walkable[i])
                {
                    clearance[i] = int.MaxValue;
                }
                else
                {
                    clearance[i] = 0;
                    queue.Enqueue(i);
                }
            }

            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int ix = i / height;
                int iz = i % height;
                int nextClear = clearance[i] + 1;

                if (ix > 0 && nextClear < clearance[i - height]) { clearance[i - height] = nextClear; queue.Enqueue(i - height); }
                if (ix + 1 < width && nextClear < clearance[i + height]) { clearance[i + height] = nextClear; queue.Enqueue(i + height); }
                if (iz > 0 && nextClear < clearance[i - 1]) { clearance[i - 1] = nextClear; queue.Enqueue(i - 1); }
                if (iz + 1 < height && nextClear < clearance[i + 1]) { clearance[i + 1] = nextClear; queue.Enqueue(i + 1); }
            }

            for (int i = 0; i < totalCells; i++)
            {
                int c = clearance[i];
                if (c <= 1) wallPenalty[i] = WallPenaltyNear;
                else if (c == 2) wallPenalty[i] = WallPenaltyMid;
                else wallPenalty[i] = 0;
            }

            isBuilt = true;
            builtForV3 = v3Active;
        }

        private static bool TrySampleGround(float x, float z, out float bestY)
        {
            bestY = 0f;
            int count = Physics.RaycastNonAlloc(
                new Vector3(x, 1.8f, z),
                Vector3.down,
                GroundProbeHits,
                3.8f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool found = false;
            float highest = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = GroundProbeHits[i];
                Collider col = hit.collider;
                if (col == null || IgnoredDynamicColliders.Contains(col))
                {
                    continue;
                }

                if (hit.normal.y < MinGroundNormalY)
                {
                    continue;
                }

                float y = hit.point.y;
                if (y < -0.25f || y > 1.35f)
                {
                    continue;
                }

                if (y > highest)
                {
                    highest = y;
                    found = true;
                }
            }

            if (found)
            {
                bestY = highest;
            }

            return found;
        }

        private static bool IsCapsuleBlockedByStatic(float x, float gy, float z)
        {
            Vector3 bottom = new Vector3(x, gy + StepHeight + 0.15f, z);
            Vector3 top = new Vector3(x, gy + 1.50f, z);
            int count = Physics.OverlapCapsuleNonAlloc(
                bottom,
                top,
                AgentRadius,
                OverlapBuffer,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider col = OverlapBuffer[i];
                OverlapBuffer[i] = null;
                if (col == null || IgnoredDynamicColliders.Contains(col))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private static bool IsCellLineClear(int a, int b)
        {
            int ax = a / height;
            int az = a % height;
            int bx = b / height;
            int bz = b % height;

            int dx = Mathf.Abs(bx - ax);
            int dz = Mathf.Abs(bz - az);
            int sx = ax < bx ? 1 : -1;
            int sz = az < bz ? 1 : -1;
            int err = dx - dz;

            int x = ax;
            int z = az;
            float prevY = groundY[a];

            while (true)
            {
                int idx = x * height + z;
                if (!walkable[idx] || Mathf.Abs(groundY[idx] - prevY) > StepHeight)
                {
                    return false;
                }

                prevY = groundY[idx];
                if (x == bx && z == bz)
                {
                    return true;
                }

                int e2 = err * 2;
                int nextX = x;
                int nextZ = z;
                if (e2 > -dz)
                {
                    err -= dz;
                    nextX += sx;
                }

                if (e2 < dx)
                {
                    err += dx;
                    nextZ += sz;
                }

                if (nextX != x && nextZ != z)
                {
                    // Prevent diagonal corner clipping
                    int s1 = nextX * height + z;
                    int s2 = x * height + nextZ;
                    if (!walkable[s1] || !walkable[s2])
                    {
                        return false;
                    }
                }

                x = nextX;
                z = nextZ;
            }
        }

        private static int FindNearestWalkableCell(float x, float z, int maxRadius)
        {
            int cx = Mathf.Clamp(Mathf.RoundToInt((x - MinX) / CellSize), 0, width - 1);
            int cz = Mathf.Clamp(Mathf.RoundToInt((z - MinZ) / CellSize), 0, height - 1);
            int center = cx * height + cz;
            if (walkable[center])
            {
                return center;
            }

            for (int r = 1; r <= maxRadius; r++)
            {
                int best = -1;
                int bestDistSq = int.MaxValue;
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r)
                        {
                            continue;
                        }

                        int nx = cx + dx;
                        int nz = cz + dz;
                        if (nx < 0 || nx >= width || nz < 0 || nz >= height)
                        {
                            continue;
                        }

                        int idx = nx * height + nz;
                        if (!walkable[idx])
                        {
                            continue;
                        }

                        int dSq = dx * dx + dz * dz;
                        if (dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            best = idx;
                        }
                    }
                }

                if (best >= 0)
                {
                    return best;
                }
            }

            return -1;
        }

        private static int WorldToCell(float x, float z)
        {
            int ix = Mathf.RoundToInt((x - MinX) / CellSize);
            int iz = Mathf.RoundToInt((z - MinZ) / CellSize);
            if (ix < 0 || ix >= width || iz < 0 || iz >= height)
            {
                return -1;
            }

            return ix * height + iz;
        }

        private static Vector3 CellToWorld(int idx)
        {
            int ix = idx / height;
            int iz = idx % height;
            return new Vector3(MinX + ix * CellSize, groundY[idx], MinZ + iz * CellSize);
        }

        private static int Heuristic(int ax, int az, int bx, int bz)
        {
            int dx = Mathf.Abs(ax - bx);
            int dz = Mathf.Abs(az - bz);
            int min = dx < dz ? dx : dz;
            int max = dx > dz ? dx : dz;
            return min * DiagonalCost + (max - min) * CardinalCost;
        }

        private static void HeapPush(int cell, ref int heapSize)
        {
            int idx = heapSize++;
            heap[idx] = cell;
            heapPos[cell] = idx;
            SiftUp(idx);
        }

        private static int HeapPop(ref int heapSize)
        {
            int top = heap[0];
            heapSize--;
            if (heapSize > 0)
            {
                int last = heap[heapSize];
                heap[0] = last;
                heapPos[last] = 0;
                SiftDown(0, heapSize);
            }

            return top;
        }

        private static void HeapDecreaseKey(int cell)
        {
            SiftUp(heapPos[cell]);
        }

        private static void SiftUp(int idx)
        {
            int cell = heap[idx];
            int score = fScore[cell];
            while (idx > 0)
            {
                int parent = (idx - 1) >> 1;
                int pCell = heap[parent];
                if (fScore[pCell] <= score)
                {
                    break;
                }

                heap[idx] = pCell;
                heapPos[pCell] = idx;
                idx = parent;
            }

            heap[idx] = cell;
            heapPos[cell] = idx;
        }

        private static void SiftDown(int idx, int heapSize)
        {
            int cell = heap[idx];
            int score = fScore[cell];
            while (true)
            {
                int left = (idx << 1) + 1;
                if (left >= heapSize)
                {
                    break;
                }

                int smallest = left;
                int right = left + 1;
                if (right < heapSize && fScore[heap[right]] < fScore[heap[left]])
                {
                    smallest = right;
                }

                int sCell = heap[smallest];
                if (fScore[sCell] >= score)
                {
                    break;
                }

                heap[idx] = sCell;
                heapPos[sCell] = idx;
                idx = smallest;
            }

            heap[idx] = cell;
            heapPos[cell] = idx;
        }
    }
}
