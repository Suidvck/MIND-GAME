using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MindGame.Core;

namespace MindGame.Editor
{
    /// <summary>
    /// Re-routes the six town NPC patrols onto streets of the V3 map. Samples the physics of the saved world scene,
    /// snaps every legacy waypoint to the nearest open street cell reachable from the player spawn (clearance >= 0.6 m,
    /// ground within 0.25 m of y=0) and connects consecutive waypoints (and the loop closure) with line-of-sight
    /// simplified grid paths so the straight-line NPC mover never crosses a building. Writes NpcProfileSO assets.
    /// </summary>
    public static class LondonSpyWorldV3NpcRoutes
    {
        private const string WorldScenePath = "Assets/_Project/Scenes/LondonSpyWorldV3.unity";
        private const float Cell = 0.2f;
        private const float Radius = 0.30f;
        private const float Step = 0.30f;
        private const float MinX = -19.4f, MaxX = 27.4f, MinZ = -21.8f, MaxZ = 21.8f;
        private const int WaypointClearance = 3;   // 0.6 m
        private const int PathClearance = 2;       // 0.4 m
        private static readonly Vector3 Spawn = new Vector3(0f, 0f, -11.5f);

        private static int w, h;
        private static float[] gy;
        private static bool[] walk;
        private static int[] clear;
        private static bool[] open;      // walkable, low ground, clearance >= PathClearance
        private static bool[] reach;     // open and reachable from spawn

        [MenuItem("MindGame/Bake London V3 NPC Routes")]
        public static void Bake()
        {
            Scene world = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
            if (!world.IsValid()) throw new InvalidOperationException("Cannot open " + WorldScenePath);
            Physics.SyncTransforms();
            BuildGrid();

            int spawnCell = Idx(Spawn);
            if (spawnCell < 0 || !open[spawnCell]) throw new InvalidOperationException("Player spawn is not on open ground.");
            reach = Flood(spawnCell, open);

            string[] guids = AssetDatabase.FindAssets("t:NpcProfileSO", new[] { "Assets/_Project/Data/NPCs" });
            if (guids.Length == 0) throw new InvalidOperationException("No NpcProfileSO assets found.");
            StringBuilder log = new StringBuilder();
            HashSet<int> usedStarts = new HashSet<int>();
            for (int g = 0; g < guids.Length; g++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[g]);
                NpcProfileSO so = AssetDatabase.LoadAssetAtPath<NpcProfileSO>(path);
                NpcProfileData d = so.ProfileData;
                Vector3[] old = d.patrolWaypoints;
                if (old == null || old.Length < 2) { log.AppendLine(path + ": no patrol, skipped"); continue; }

                List<int> anchors = new List<int>();
                for (int i = 0; i < old.Length; i++)
                {
                    int c = NearestCandidate(old[i], usedStarts);
                    if (c < 0) throw new InvalidOperationException("No street cell near waypoint of " + path);
                    anchors.Add(c);
                    usedStarts.Add(c);
                }

                List<Vector3> route = new List<Vector3>();
                route.Add(Center(anchors[0]));
                for (int i = 0; i < anchors.Count; i++)
                {
                    int from = anchors[i];
                    int to = anchors[(i + 1) % anchors.Count];
                    List<int> cells = ShortestPath(from, to);
                    if (cells == null) throw new InvalidOperationException("No street path for " + path);
                    List<Vector3> simple = Simplify(cells);
                    for (int k = 1; k < simple.Count; k++)
                        if (!(i == anchors.Count - 1 && k == simple.Count - 1)) route.Add(simple[k]);
                }

                Vector3[] result = route.ToArray();
                d.spawnPosition = result[0];
                d.patrolWaypoints = result;
                EditorUtility.SetDirty(so);
                log.AppendLine(d.npcId + ": waypoints " + old.Length + " -> " + result.Length + " spawn=(" + result[0].x.ToString("F1") + "," + result[0].z.ToString("F1") + ")");
                for (int i = 0; i < result.Length; i++)
                    log.AppendLine("    (" + result[i].x.ToString("F1") + "," + result[i].z.ToString("F1") + ")");
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[LondonSpyWorldV3NpcRoutes] baked\n" + log);
        }

        private static void BuildGrid()
        {
            w = Mathf.CeilToInt((MaxX - MinX) / Cell) + 1;
            h = Mathf.CeilToInt((MaxZ - MinZ) / Cell) + 1;
            gy = new float[w * h];
            walk = new bool[w * h];
            open = new bool[w * h];
            for (int ix = 0; ix < w; ix++)
                for (int iz = 0; iz < h; iz++)
                {
                    int i = ix * h + iz;
                    float x = MinX + ix * Cell, z = MinZ + iz * Cell;
                    RaycastHit hit;
                    if (!Physics.Raycast(new Vector3(x, 1.6f, z), Vector3.down, out hit, 3.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.point.y < -0.2f || hit.point.y > 1.3f) continue;
                    gy[i] = hit.point.y;
                    walk[i] = !Physics.CheckCapsule(hit.point + Vector3.up * 0.45f, hit.point + Vector3.up * 1.45f, Radius, ~0, QueryTriggerInteraction.Ignore);
                }

            clear = new int[w * h];
            Queue<int> q = new Queue<int>();
            for (int i = 0; i < clear.Length; i++)
            {
                if (walk[i]) clear[i] = int.MaxValue; else { clear[i] = 0; q.Enqueue(i); }
            }
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                foreach (int n in Neighbours(i))
                    if (clear[i] + 1 < clear[n]) { clear[n] = clear[i] + 1; q.Enqueue(n); }
            }
            for (int i = 0; i < open.Length; i++)
                open[i] = walk[i] && clear[i] >= PathClearance && gy[i] <= 0.25f && gy[i] >= -0.1f;
        }

        private static IEnumerable<int> Neighbours(int i)
        {
            int ix = i / h, iz = i % h;
            if (ix > 0) yield return i - h;
            if (ix + 1 < w) yield return i + h;
            if (iz > 0) yield return i - 1;
            if (iz + 1 < h) yield return i + 1;
        }

        private static bool[] Flood(int start, bool[] mask)
        {
            bool[] seen = new bool[mask.Length];
            Queue<int> q = new Queue<int>();
            seen[start] = true; q.Enqueue(start);
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                foreach (int n in Neighbours(i))
                    if (!seen[n] && mask[n] && Mathf.Abs(gy[n] - gy[i]) <= Step) { seen[n] = true; q.Enqueue(n); }
            }
            return seen;
        }

        private static int Idx(Vector3 p)
        {
            int ix = Mathf.RoundToInt((p.x - MinX) / Cell), iz = Mathf.RoundToInt((p.z - MinZ) / Cell);
            if (ix < 0 || ix >= w || iz < 0 || iz >= h) return -1;
            return ix * h + iz;
        }

        private static Vector3 Center(int i)
        {
            return new Vector3(MinX + (i / h) * Cell, 0f, MinZ + (i % h) * Cell);
        }

        private static int NearestCandidate(Vector3 target, HashSet<int> avoid)
        {
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < reach.Length; i++)
            {
                if (!reach[i] || clear[i] < WaypointClearance) continue;
                Vector3 c = Center(i);
                float d = (c.x - target.x) * (c.x - target.x) + (c.z - target.z) * (c.z - target.z);
                foreach (int a in avoid)
                {
                    Vector3 ac = Center(a);
                    if ((ac.x - c.x) * (ac.x - c.x) + (ac.z - c.z) * (ac.z - c.z) < 1.0f) { d += 10000f; break; }
                }
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        private static List<int> ShortestPath(int from, int to)
        {
            int[] prev = new int[open.Length];
            for (int i = 0; i < prev.Length; i++) prev[i] = -2;
            Queue<int> q = new Queue<int>();
            prev[from] = -1; q.Enqueue(from);
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                if (i == to) break;
                foreach (int n in Neighbours(i))
                    if (prev[n] == -2 && reach[n] && open[n] && Mathf.Abs(gy[n] - gy[i]) <= Step) { prev[n] = i; q.Enqueue(n); }
            }
            if (prev[to] == -2) return null;
            List<int> path = new List<int>();
            for (int i = to; i != -1; i = prev[i]) path.Add(i);
            path.Reverse();
            return path;
        }

        private static bool LineClear(int a, int b)
        {
            Vector3 pa = Center(a), pb = Center(b);
            float len = Vector3.Distance(pa, pb);
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / (Cell * 0.5f)));
            for (int s = 0; s <= steps; s++)
            {
                Vector3 p = Vector3.Lerp(pa, pb, s / (float)steps);
                int i = Idx(p);
                if (i < 0 || !open[i] || !reach[i]) return false;

            }
            return true;
        }

        private static List<Vector3> Simplify(List<int> cells)
        {
            List<Vector3> pts = new List<Vector3>();
            int anchor = 0;
            pts.Add(Center(cells[0]));
            while (anchor < cells.Count - 1)
            {
                int far = anchor + 1;
                for (int k = cells.Count - 1; k > anchor + 1; k--)
                    if (LineClear(cells[anchor], cells[k])) { far = k; break; }
                pts.Add(Center(cells[far]));
                anchor = far;
            }
            return pts;
        }
    }
}
