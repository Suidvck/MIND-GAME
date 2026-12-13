using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    /// <summary>
    /// Static route/walkability audit for the V3 London art scene. It samples a physics grid from the
    /// saved scene, follows the player capsule with a 0.30 m step limit, proves spawn -> dead-drop ->
    /// exit connectivity, measures corridor clearance, and checks that the legacy town/alley dressing
    /// really is switched off by the runtime integrator. Read-only: never saves a scene or asset.
    /// </summary>
    public static class LondonSpyWorldV3RouteAudit
    {
        private const string WorldScenePath = "Assets/_Project/Scenes/LondonSpyWorldV3.unity";
        private const string GameplayScenePath = "Assets/_Project/Scenes/MindGame.unity";
        private const float CellSize = 0.2f;
        private const float ProbeRadius = 0.30f; // TownPlayer CapsuleCollider radius (height 1.8 m).
        private const float StepHeight = 0.30f;
        private const float MinX = -19.4f;
        private const float MaxX = 27.4f;
        private const float MinZ = -21.8f;
        private const float MaxZ = 21.8f;

        private static readonly Vector3 Spawn = new Vector3(0f, 0f, -11.5f);
        private static readonly Vector3 DeadDrop = new Vector3(23f, 0.012f, 2.8f);
        private static readonly Vector3 Exit = new Vector3(26.6f, 0.012f, 2.8f);

        [MenuItem("MindGame/Audit London Spy World V3 Route")]
        public static void Audit()
        {
            Scene gameplayProbe = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Additive);
            GameObject player = GameObject.Find("TownPlayer");
            CapsuleCollider capsule = player != null ? player.GetComponent<CapsuleCollider>() : null;
            if (capsule == null) throw new InvalidOperationException("TownPlayer CapsuleCollider not found in MindGame.");
            Report("player", $"TownPlayer capsule radius={capsule.radius:F2} height={capsule.height:F2} probeRadius={ProbeRadius:F2}");
            if (capsule.radius > ProbeRadius + 0.001f)
                throw new InvalidOperationException($"TownPlayer radius {capsule.radius:F2} exceeds the audited route probe {ProbeRadius:F2}.");
            EditorSceneManager.CloseScene(gameplayProbe, true);

            Scene world = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            if (!world.IsValid()) throw new InvalidOperationException("Could not open " + WorldScenePath);

            int width = Mathf.CeilToInt((MaxX - MinX) / CellSize) + 1;
            int height = Mathf.CeilToInt((MaxZ - MinZ) / CellSize) + 1;
            float[] groundY = new float[width * height];
            bool[] hasGround = new bool[width * height];
            bool[] walkable = new bool[width * height];

            int gapCells = 0;
            int blockedCells = 0;
            for (int ix = 0; ix < width; ix++)
            {
                float x = MinX + ix * CellSize;
                for (int iz = 0; iz < height; iz++)
                {
                    float z = MinZ + iz * CellSize;
                    int index = ix * height + iz;
                    RaycastHit hit;
                    if (!Physics.Raycast(new Vector3(x, 1.6f, z), Vector3.down, out hit, 3.6f, ~0, QueryTriggerInteraction.Ignore) ||
                        hit.point.y < -0.2f || hit.point.y > 1.3f)
                    {
                        gapCells++;
                        continue;
                    }

                    groundY[index] = hit.point.y;
                    hasGround[index] = true;
                    Vector3 bottom = hit.point + Vector3.up * 0.45f;
                    Vector3 top = hit.point + Vector3.up * 1.45f;
                    bool blocked = Physics.CheckCapsule(bottom, top, ProbeRadius, ~0, QueryTriggerInteraction.Ignore);
                    if (blocked) blockedCells++;
                    else walkable[index] = true;
                }
            }

            Report("grid", $"size={width}x{height} cell={CellSize}m probeRadius={ProbeRadius}m step={StepHeight}m boundsX=[{MinX},{MaxX}] boundsZ=[{MinZ},{MaxZ}]");
            Report("grid", $"walkable={Count(walkable)} blocked={blockedCells} groundGaps={gapCells}");
            SaveWalkabilityPng(walkable, hasGround, width, height);
            ReportGround("spawn", Spawn);
            ReportGround("alley", new Vector3(0f, 0f, 2.8f));
            ReportGround("map east approach", new Vector3(14.6f, 0f, 2.8f));
            ReportGround("dead-drop", DeadDrop);
            ReportGround("exit", Exit);

            int[] fromSpawn = BreadthFirst(walkable, groundY, width, height, CellAt(Spawn, width, height));
            int[] fromDrop = BreadthFirst(walkable, groundY, width, height, CellAt(DeadDrop, width, height));
            SaveReachablePng(walkable, hasGround, width, height, fromSpawn);
            ReportComponents(walkable, groundY, width, height);

            int dropCell = CellAt(DeadDrop, width, height);
            int exitCell = CellAt(Exit, width, height);
            bool spawnToDrop = fromSpawn[dropCell] >= 0;
            bool dropToExit = fromDrop[exitCell] >= 0;
            bool spawnToExit = fromSpawn[exitCell] >= 0;
            Report("route", $"spawn->deadDrop={(spawnToDrop ? "PASS" : "FAIL")} deadDrop->exit={(dropToExit ? "PASS" : "FAIL")} spawn->exit={(spawnToExit ? "PASS" : "FAIL")}");

            if (!spawnToExit)
            {
                int nearest = NearestReachable(fromSpawn, width, height, exitCell);
                Vector3 p = CellCenter(nearest, width, height);
                Report("route", $"spawn reach ends near x={p.x:F1} z={p.z:F1} (exit cell unreachable)");
            }

            int pathCount = 0;
            float minWidth = 0f;
            if (spawnToExit)
            {
                int[] clearance = BuildClearance(walkable, width, height);
                List<int> path = TracePath(fromSpawn, width, height, exitCell);
                pathCount = path.Count;
                int minClear = int.MaxValue;
                int minIndex = -1;
                for (int i = 0; i < path.Count; i++)
                {
                    if (clearance[path[i]] < minClear)
                    {
                        minClear = clearance[path[i]];
                        minIndex = path[i];
                    }
                }

                Vector3 narrow = CellCenter(minIndex, width, height);
                float gridWidth = minClear * CellSize * 2f;
                Report("route", $"pathCells={path.Count} pathLength={path.Count * CellSize:F1}m");
                Report("route", $"grid clearance={gridWidth:F2}m near x={narrow.x:F1} z={narrow.z:F1}");
                float physicalWidth = MeasureRouteWidth(path, width, height, groundY);
                minWidth = physicalWidth;
                if (physicalWidth + 0.001f < ProbeRadius * 2f)
                    throw new InvalidOperationException($"Route corridor {physicalWidth:F2}m is narrower than the player capsule {ProbeRadius * 2f:F2}m.");

                StringBuilder waypoints = new StringBuilder();
                int lastLogged = -100;
                for (int i = 0; i < path.Count; i++)
                {
                    if (i - lastLogged < 10) continue;
                    Vector3 p = CellCenter(path[i], width, height);
                    if (waypoints.Length > 0) waypoints.Append(" -> ");
                    waypoints.Append($"({p.x:F1},{p.z:F1})");
                    lastLogged = i;
                }
                Report("route", "waypoints " + waypoints);
            }

            Report("gate", $"dead-drop approach clear width={MeasureFreeRunZ(20.6f, 2.8f):F2}m at x=20.6");
            Report("gate", $"apron exit clear width={MeasureFreeRunZ(26.4f, 2.8f):F2}m at x=26.4");
            Report("gate", $"apron footprint=9.00m x 6.00m centered=(23.00,2.80) groundY=0.012");
            Report("gate", $"apron entry from east street clear width={MeasureFreeRunZ(22.2f, 2.8f):F2}m at x=22.2");
            ReportPinch();

            int npcFailures = AuditNpcRoutes();
            AuditLegacyDressing();
            Report("result", $"route audit complete pathCells={pathCount} minWidth={minWidth:F2}m");
            if (!spawnToExit)
                throw new InvalidOperationException("Route spawn->exit is not walkable in the V3 world scene.");
            if (npcFailures > 0)
                throw new InvalidOperationException("NPC patrol audit failed: " + npcFailures + " bad waypoint/segment sample(s).");
        }

        private static int AuditNpcRoutes()
        {
            string[] guids = AssetDatabase.FindAssets("t:NpcProfileSO", new[] { "Assets/_Project/Data/NPCs" });
            int failures = 0;
            for (int g = 0; g < guids.Length; g++)
            {
                MindGame.Core.NpcProfileSO so = AssetDatabase.LoadAssetAtPath<MindGame.Core.NpcProfileSO>(AssetDatabase.GUIDToAssetPath(guids[g]));
                MindGame.Core.NpcProfileData d = so.ProfileData;
                Vector3[] wp = d.patrolWaypoints;
                int bad = 0;
                int samples = 0;
                float length = 0f;
                if (!NpcPointOk(d.spawnPosition)) bad++;
                for (int i = 0; wp != null && i < wp.Length; i++)
                {
                    Vector3 a = wp[i];
                    Vector3 b = wp[(i + 1) % wp.Length];
                    length += Vector3.Distance(a, b);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.1f));
                    for (int s = 0; s <= steps; s++)
                    {
                        samples++;
                        if (!NpcPointOk(Vector3.Lerp(a, b, s / (float)steps))) bad++;
                    }
                }
                failures += bad;
                Report("npc", $"{d.npcId}: waypoints={(wp != null ? wp.Length : 0)} loop={length:F1}m samples={samples} blocked={bad} spawn=({d.spawnPosition.x:F1},{d.spawnPosition.z:F1}) => {(bad == 0 ? "PASS" : "FAIL")}");
            }
            Report("npc", "npc patrol audit failures=" + failures);
            return failures;
        }

        private static bool NpcPointOk(Vector3 p)
        {
            RaycastHit hit;
            if (!Physics.Raycast(new Vector3(p.x, 1.6f, p.z), Vector3.down, out hit, 3.6f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.point.y < -0.1f || hit.point.y > 0.3f) return false;
            return !Physics.CheckCapsule(hit.point + Vector3.up * 0.45f, hit.point + Vector3.up * 1.45f, 0.3f, ~0, QueryTriggerInteraction.Ignore);
        }

        private static void AuditLegacyDressing()
        {
            Scene gameplay = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Additive);
            if (!gameplay.IsValid()) throw new InvalidOperationException("Could not open " + GameplayScenePath);
            Physics.SyncTransforms();

            string[] roots = { "[World_Town]", "[World_BackAlley]" };
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = GameObject.Find(roots[i]);
                if (root == null) throw new InvalidOperationException("Missing legacy root " + roots[i]);
                Report("legacy", $"{roots[i]} before: activeRenderers={CountActiveRenderers(root)} activeColliders={CountActiveColliders(root)}");
            }

            Type integrator = Type.GetType("MindGame.World.AlleyTownRuntimeIntegrator, MindGame.World");
            if (integrator == null) throw new InvalidOperationException("AlleyTownRuntimeIntegrator type not found.");
            GameObject townRoot = GameObject.Find("[World_Town]");
            MethodInfo disableTown = integrator.GetMethod("DisableLegacyTownDressing", BindingFlags.NonPublic | BindingFlags.Static);
            MethodInfo disableAlley = integrator.GetMethod("DisableLegacyBackAlleyDressing", BindingFlags.NonPublic | BindingFlags.Static);
            if (disableTown == null || disableAlley == null) throw new InvalidOperationException("Legacy dressing methods not found.");
            disableTown.Invoke(null, new object[] { townRoot.transform });
            disableAlley.Invoke(null, null);

            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = GameObject.Find(roots[i]);
                Report("legacy", $"{roots[i]} after: activeRenderers={CountActiveRenderers(root)} activeColliders={CountActiveColliders(root)}");
                Renderer[] left = root.GetComponentsInChildren<Renderer>(true);
                StringBuilder names = new StringBuilder();
                int active = 0;
                for (int r = 0; r < left.Length; r++)
                {
                    if (!left[r].enabled || !left[r].gameObject.activeInHierarchy) continue;
                    active++;
                    if (names.Length < 300) names.Append(left[r].name).Append(", ");
                }
                Report("legacy", $"{roots[i]} remaining visible renderers={active} [{names.ToString().TrimEnd(',', ' ')}]");
            }
            EditorSceneManager.CloseScene(gameplay, true);
        }

        private static int CountActiveRenderers(GameObject root)
        {
            Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
            int count = 0;
            for (int i = 0; i < all.Length; i++) if (all[i].enabled && all[i].gameObject.activeInHierarchy) count++;
            return count;
        }

        private static int CountActiveColliders(GameObject root)
        {
            Collider[] all = root.GetComponentsInChildren<Collider>(true);
            int count = 0;
            for (int i = 0; i < all.Length; i++) if (all[i].enabled && all[i].gameObject.activeInHierarchy) count++;
            return count;
        }

        private static int Count(bool[] values)
        {
            int count = 0;
            for (int i = 0; i < values.Length; i++) if (values[i]) count++;
            return count;
        }

        private static void ReportGround(string label, Vector3 point)
        {
            RaycastHit hit;
            if (Physics.Raycast(point + Vector3.up * 1.6f, Vector3.down, out hit, 3.6f, ~0, QueryTriggerInteraction.Ignore))
                Report("ground", $"{label} ({point.x:F1},{point.z:F1}) hit y={hit.point.y:F3} collider={hit.collider.name}");
            else
                Report("ground", $"{label} ({point.x:F1},{point.z:F1}) NO GROUND");
        }

        private static int[] BuildClearance(bool[] walkable, int width, int height)
        {
            int[] distance = new int[walkable.Length];
            Queue<int> queue = new Queue<int>();
            for (int i = 0; i < walkable.Length; i++)
            {
                if (walkable[i]) distance[i] = int.MaxValue;
                else { distance[i] = 0; queue.Enqueue(i); }
            }
            while (queue.Count > 0)
            {
                int index = queue.Dequeue();
                int ix = index / height;
                int iz = index % height;
                int next = distance[index] + 1;
                if (ix > 0) Relax(index - height, next, distance, queue);
                if (ix + 1 < width) Relax(index + height, next, distance, queue);
                if (iz > 0) Relax(index - 1, next, distance, queue);
                if (iz + 1 < height) Relax(index + 1, next, distance, queue);
            }
            return distance;
        }

        private static void Relax(int index, int value, int[] distance, Queue<int> queue)
        {
            if (value >= distance[index]) return;
            distance[index] = value;
            queue.Enqueue(index);
        }

        private static int[] BreadthFirst(bool[] walkable, float[] groundY, int width, int height, int start)
        {
            int[] depth = new int[walkable.Length];
            for (int i = 0; i < depth.Length; i++) depth[i] = -1;
            if (start < 0 || !walkable[start]) return depth;
            Queue<int> queue = new Queue<int>();
            depth[start] = 0;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int index = queue.Dequeue();
                int ix = index / height;
                int iz = index % height;
                if (ix > 0) Visit(index - height, index, depth, queue, walkable, groundY);
                if (ix + 1 < width) Visit(index + height, index, depth, queue, walkable, groundY);
                if (iz > 0) Visit(index - 1, index, depth, queue, walkable, groundY);
                if (iz + 1 < height) Visit(index + 1, index, depth, queue, walkable, groundY);
            }
            return depth;
        }

        private static void Visit(int index, int from, int[] depth, Queue<int> queue, bool[] walkable, float[] groundY)
        {
            if (!walkable[index] || depth[index] >= 0) return;
            if (Mathf.Abs(groundY[index] - groundY[from]) > StepHeight) return;
            depth[index] = depth[from] + 1;
            queue.Enqueue(index);
        }

        private static List<int> TracePath(int[] depth, int width, int height, int target)
        {
            List<int> path = new List<int>();
            int index = target;
            path.Add(index);
            while (depth[index] > 0)
            {
                int ix = index / height;
                int iz = index % height;
                int best = -1;
                if (ix > 0 && depth[index - height] == depth[index] - 1) best = index - height;
                else if (ix + 1 < width && depth[index + height] == depth[index] - 1) best = index + height;
                else if (iz > 0 && depth[index - 1] == depth[index] - 1) best = index - 1;
                else if (iz + 1 < height && depth[index + 1] == depth[index] - 1) best = index + 1;
                if (best < 0) break;
                index = best;
                path.Add(index);
            }
            path.Reverse();
            return path;
        }

        private static int NearestReachable(int[] depth, int width, int height, int target)
        {
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < depth.Length; i++)
            {
                if (depth[i] < 0) continue;
                int ix = i / height;
                int iz = i % height;
                int distance = Mathf.Abs(ix - target / height) + Mathf.Abs(iz - target % height);
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            return best;
        }

        private static void ReportComponents(bool[] walkable, float[] groundY, int width, int height)
        {
            int[] label = new int[walkable.Length];
            for (int i = 0; i < label.Length; i++) label[i] = -1;
            int[] sizes = new int[128];
            int components = 0;
            int[] queue = new int[walkable.Length];
            for (int start = 0; start < walkable.Length; start++)
            {
                if (!walkable[start] || label[start] >= 0) continue;
                if (components >= sizes.Length) break;
                int head = 0;
                int tail = 0;
                queue[tail++] = start;
                label[start] = components;
                while (head < tail)
                {
                    int index = queue[head++];
                    int ix = index / height;
                    int iz = index % height;
                    if (ix > 0) Enqueue(index - height, index, components, walkable, groundY, label, queue, ref tail);
                    if (ix + 1 < width) Enqueue(index + height, index, components, walkable, groundY, label, queue, ref tail);
                    if (iz > 0) Enqueue(index - 1, index, components, walkable, groundY, label, queue, ref tail);
                    if (iz + 1 < height) Enqueue(index + 1, index, components, walkable, groundY, label, queue, ref tail);
                }
                sizes[components] = tail;
                components++;
            }

            int spawnLabel = label[CellAt(Spawn, width, height)];
            int dropLabel = label[CellAt(DeadDrop, width, height)];
            Report("component", $"count={components} spawnComponent={spawnLabel} deadDropComponent={dropLabel}");
            if (spawnLabel == dropLabel) Report("component", $"spawn and dead-drop share one component with {sizes[spawnLabel]} cells");
        }

        private static void Enqueue(int index, int from, int labelValue, bool[] walkable, float[] groundY, int[] label, int[] queue, ref int tail)
        {
            if (!walkable[index] || label[index] >= 0) return;
            if (Mathf.Abs(groundY[index] - groundY[from]) > StepHeight) return;
            label[index] = labelValue;
            queue[tail++] = index;
        }

        private static int CellAt(Vector3 point, int width, int height)
        {
            int ix = Mathf.RoundToInt((point.x - MinX) / CellSize);
            int iz = Mathf.RoundToInt((point.z - MinZ) / CellSize);
            if (ix < 0 || ix >= width || iz < 0 || iz >= height) return -1;
            return ix * height + iz;
        }

        private static Vector3 CellCenter(int index, int width, int height)
        {
            int ix = index / height;
            int iz = index % height;
            return new Vector3(MinX + ix * CellSize, 0f, MinZ + iz * CellSize);
        }

        private static float MeasureRouteWidth(List<int> path, int width, int height, float[] groundY)
        {
            float worst = float.MaxValue;
            Vector3 worstPoint = Vector3.zero;
            for (int i = 2; i < path.Count - 2; i += 2)
            {
                Vector3 a = CellCenter(path[i - 2], width, height);
                Vector3 b = CellCenter(path[i + 2], width, height);
                Vector3 direction = b - a;
                if (direction.sqrMagnitude < 1e-6f) continue;
                direction.Normalize();
                Vector3 side = new Vector3(-direction.z, 0f, direction.x);
                Vector3 center = CellCenter(path[i], width, height);
                Vector3 origin = center + Vector3.up * (groundY[path[i]] + 0.9f);
                float halfWidth = CastSideways(origin, -side) + CastSideways(origin, side);
                if (halfWidth < worst)
                {
                    worst = halfWidth;
                    worstPoint = center;
                }
            }
            if (worst == float.MaxValue) worst = 0f;
            Report("route", $"measured free corridor width={worst:F2}m near x={worstPoint.x:F1} z={worstPoint.z:F1}");
            return worst;
        }

        private static float CastSideways(Vector3 origin, Vector3 direction)
        {
            RaycastHit hit;
            if (Physics.Raycast(origin, direction, out hit, 4f, ~0, QueryTriggerInteraction.Ignore)) return hit.distance;
            return 4f;
        }

        private static float MeasureFreeRunZ(float x, float z)
        {
            float negative = 0f;
            float positive = 0f;
            for (float step = 0.05f; step <= 4f; step += 0.05f)
            {
                if (HasGroundAndFree(new Vector3(x, 0f, z - step))) negative = step; else break;
            }
            for (float step = 0.05f; step <= 4f; step += 0.05f)
            {
                if (HasGroundAndFree(new Vector3(x, 0f, z + step))) positive = step; else break;
            }
            return negative + positive;
        }

        private static bool HasGroundAndFree(Vector3 point)
        {
            RaycastHit hit;
            if (!Physics.Raycast(point + Vector3.up * 1.6f, Vector3.down, out hit, 3.6f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.point.y < -0.2f || hit.point.y > 1.3f) return false;
            return !Physics.CheckCapsule(hit.point + Vector3.up * 0.45f, hit.point + Vector3.up * 1.45f,
                ProbeRadius, ~0, QueryTriggerInteraction.Ignore);
        }

        private static void Report(string category, string message)
        {
            Debug.Log("[LondonSpyWorldV3RouteAudit] " + category + ": " + message);
        }

        private static void ReportPinch()
        {
            float[,] points =
            {
                { 4.6f, -14.2f }, { 5.0f, -14.2f }, { 5.4f, -14.2f }, { 5.8f, -14.2f },
                { 6.2f, -14.2f }, { 5.4f, -14.6f }, { 5.4f, -13.8f },
                { 14.8f, 2.8f }, { 15.2f, 2.8f }, { 15.6f, 2.8f }, { 16.0f, 2.8f },
                { 20.6f, 2.8f }, { 21.4f, 2.8f }, { 22.2f, 2.8f }
            };
            for (int i = 0; i < points.GetLength(0); i++)
            {
                float x = points[i, 0];
                float z = points[i, 1];
                RaycastHit hit;
                if (!Physics.Raycast(new Vector3(x, 1.6f, z), Vector3.down, out hit, 3.6f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Report("pinch", $"({x:F1},{z:F1}) no ground");
                    continue;
                }
                Collider[] hits = Physics.OverlapCapsule(hit.point + Vector3.up * 0.45f, hit.point + Vector3.up * 1.45f,
                    ProbeRadius, ~0, QueryTriggerInteraction.Ignore);
                StringBuilder names = new StringBuilder();
                for (int h = 0; h < hits.Length; h++)
                {
                    if (names.Length > 200) break;
                    names.Append(hits[h].name).Append(", ");
                }
                Report("pinch", $"({x:F1},{z:F1}) y={hit.point.y:F2} ground={hit.collider.name} overlaps={hits.Length} [{names.ToString().TrimEnd(',', ' ')}]");
            }
        }

        private static void SaveWalkabilityPng(bool[] walkable, bool[] hasGround, int width, int height)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            for (int ix = 0; ix < width; ix++)
            {
                for (int iz = 0; iz < height; iz++)
                {
                    int index = ix * height + iz;
                    Color color = !hasGround[index] ? new Color(0f, 0f, 0f) :
                        walkable[index] ? new Color(0.15f, 0.65f, 0.25f) : new Color(0.75f, 0.15f, 0.15f);
                    texture.SetPixel(ix, iz, color);
                }
            }
            texture.Apply();
            string path = Path.Combine(Directory.GetCurrentDirectory(), "Logs/LondonSpyWorldV3Walkability.png");
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            Report("grid", "walkability image " + path);
        }

        private static void SaveReachablePng(bool[] walkable, bool[] hasGround, int width, int height, int[] reachable)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            for (int ix = 0; ix < width; ix++)
            {
                for (int iz = 0; iz < height; iz++)
                {
                    int index = ix * height + iz;
                    Color color = !hasGround[index] ? new Color(0f, 0f, 0f) :
                        walkable[index] ? new Color(0.15f, 0.65f, 0.25f) : new Color(0.75f, 0.15f, 0.15f);
                    if (reachable[index] >= 0) color = new Color(0.1f, 0.35f, 0.9f);
                    texture.SetPixel(ix, iz, color);
                }
            }
            texture.Apply();
            string path = Path.Combine(Directory.GetCurrentDirectory(), "Logs/LondonSpyWorldV3Reachable.png");
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            Report("grid", "spawn-reachable image " + path);
        }
    }
}
