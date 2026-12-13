using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MindGame.Core;
using MindGame.Gameplay;
using MindGame.World;

namespace MindGame.Editor
{
    /// <summary>
    /// Adds 8 extra civilian NPCs (bringing total from 6 to 14) to LondonSpyWorldV3 / MindGame.
    /// Creates NpcProfileSO assets, bakes reachable street patrol loops (>= 0.4 m clearance from buildings),
    /// registers them in TownDistrictConfig.asset, spawns NPC GameObjects using unused character GLB models,
    /// and wires TownMissionSessionController.npcAgents + TownInteractionController.townNpcAgents.
    /// </summary>
    public static class LondonSpyWorldV3NpcCrowd
    {
        private const string WorldScenePath = "Assets/_Project/Scenes/LondonSpyWorldV3.unity";
        private const string GameScenePath = "Assets/_Project/Scenes/MindGame.unity";
        private const string NpcDataFolder = "Assets/_Project/Data/NPCs";
        private const string TownConfigPath = "Assets/_Project/Data/Config/TownDistrictConfig.asset";
        private const string TemplateAssetPath = NpcDataFolder + "/NPC_Civilian_Boris.asset";
        private const float Cell = 0.2f;
        private const float Radius = 0.30f;
        private const float Step = 0.30f;
        private const float MinX = -19.4f, MaxX = 27.4f, MinZ = -21.8f, MaxZ = 21.8f;
        private const int WaypointClearance = 3; // 0.6 m
        private const int PathClearance = 2;     // 0.4 m
        private static readonly Vector3 PlayerSpawn = new Vector3(0f, 0f, -11.5f);

        private struct NewNpcDef
        {
            public string objectName;
            public string assetFile;
            public string npcId;
            public string displayName;
            public string coverStory;
            public string locationLabel;
            public ShelfItemType craving;
            public string glbPath;
            public Color coatColor;
            public Vector3 anchorA;
            public Vector3 anchorB;
            public Vector3 anchorC;
        }

        private static readonly NewNpcDef[] Crowd =
        {
            new NewNpcDef
            {
                objectName = "NPC_Arthur", assetFile = "NPC_Civilian_Arthur.asset",
                npcId = "npc_civilian_arthur", displayName = "Arthur Bell",
                coverStory = "Corner Baker - Early Shift", locationLabel = "West Bakery Lane",
                craving = ShelfItemType.Coffee,
                glbPath = "Assets/_Project/Art/Characters/NPCs/01_08_roles/03_chef.glb",
                coatColor = new Color(0.84f, 0.79f, 0.72f, 1f),
                anchorA = new Vector3(-12.0f, 0f, -10.0f),
                anchorB = new Vector3(-12.0f, 0f, -2.0f),
                anchorC = new Vector3(-6.0f, 0f, -6.0f)
            },
            new NewNpcDef
            {
                objectName = "NPC_Clara", assetFile = "NPC_Civilian_Clara.asset",
                npcId = "npc_civilian_clara", displayName = "Clara Finch",
                coverStory = "Street Florist - North Stall", locationLabel = "North Market Walk",
                craving = ShelfItemType.Newspaper,
                glbPath = "Assets/_Project/Art/Characters/NPCs/09_18_villagers/14_villager_florist.glb",
                coatColor = new Color(0.68f, 0.44f, 0.56f, 1f),
                anchorA = new Vector3(-8.0f, 0f, 10.0f),
                anchorB = new Vector3(-1.0f, 0f, 12.0f),
                anchorC = new Vector3(-4.0f, 0f, 6.0f)
            },
            new NewNpcDef
            {
                objectName = "NPC_George", assetFile = "NPC_Civilian_George.asset",
                npcId = "npc_civilian_george", displayName = "George Hale",
                coverStory = "Local Carpenter - Theatre Repairs", locationLabel = "Theatre Side Street",
                craving = ShelfItemType.Cigarette,
                glbPath = "Assets/_Project/Art/Characters/NPCs/09_18_villagers/15_villager_carpenter.glb",
                coatColor = new Color(0.52f, 0.36f, 0.24f, 1f),
                anchorA = new Vector3(-12.0f, 0f, 4.0f),
                anchorB = new Vector3(-12.0f, 0f, 11.0f),
                anchorC = new Vector3(-6.5f, 0f, 8.0f)
            },
            new NewNpcDef
            {
                objectName = "NPC_Henry", assetFile = "NPC_Civilian_Henry.asset",
                npcId = "npc_civilian_henry", displayName = "Henry Marsh",
                coverStory = "River Fisherman - Late Delivery", locationLabel = "South Promenade",
                craving = ShelfItemType.Cigarette,
                glbPath = "Assets/_Project/Art/Characters/NPCs/09_18_villagers/16_villager_fisherman.glb",
                coatColor = new Color(0.32f, 0.44f, 0.52f, 1f),
                anchorA = new Vector3(-10.0f, 0f, -15.0f),
                anchorB = new Vector3(-2.0f, 0f, -15.0f),
                anchorC = new Vector3(-6.0f, 0f, -12.0f)
            },
            new NewNpcDef
            {
                objectName = "NPC_Margaret", assetFile = "NPC_Civilian_Margaret.asset",
                npcId = "npc_civilian_margaret", displayName = "Dr. Margaret Shaw",
                coverStory = "Clinic Physician - Night Rounds", locationLabel = "East Clinic Arcade",
                craving = ShelfItemType.Coffee,
                glbPath = "Assets/_Project/Art/Characters/NPCs/01_08_roles/04_doctor.glb",
                coatColor = new Color(0.76f, 0.80f, 0.84f, 1f),
                anchorA = new Vector3(6.0f, 0f, 9.0f),
                anchorB = new Vector3(11.5f, 0f, 12.0f),
                anchorC = new Vector3(10.0f, 0f, 5.0f)
            },
            new NewNpcDef
            {
                objectName = "NPC_Oliver", assetFile = "NPC_Civilian_Oliver.asset",
                npcId = "npc_civilian_oliver", displayName = "Oliver Trent",
                coverStory = "Blacksmith - Iron Gate Keeper", locationLabel = "South-East Yard",
                craving = ShelfItemType.Cigarette,
                glbPath = "Assets/_Project/Art/Characters/NPCs/09_18_villagers/17_villager_blacksmith.glb",
                coatColor = new Color(0.28f, 0.25f, 0.26f, 1f),
                anchorA = new Vector3(6.0f, 0f, -14.0f),
                anchorB = new Vector3(12.0f, 0f, -14.0f),
                anchorC = new Vector3(9.0f, 0f, -8.5f)
            },
            new NewNpcDef
            {
                objectName = "NPC_Rose", assetFile = "NPC_Civilian_Rose.asset",
                npcId = "npc_civilian_rose", displayName = "Rose Mercer",
                coverStory = "Market Grocer - Crate Carrier", locationLabel = "Central Plaza",
                craving = ShelfItemType.Coffee,
                glbPath = "Assets/_Project/Art/Characters/NPCs/01_08_roles/07_farmer.glb",
                coatColor = new Color(0.46f, 0.56f, 0.36f, 1f),
                anchorA = new Vector3(2.0f, 0f, 13.0f),
                anchorB = new Vector3(8.0f, 0f, 15.0f),
                anchorC = new Vector3(4.5f, 0f, 10.0f)
            },
            new NewNpcDef
            {
                objectName = "NPC_Thomas", assetFile = "NPC_Civilian_Thomas.asset",
                npcId = "npc_civilian_thomas", displayName = "Thomas Aldridge",
                coverStory = "Bookshop Archivist", locationLabel = "Embassy Crossroad",
                craving = ShelfItemType.Newspaper,
                glbPath = "Assets/_Project/Art/Characters/NPCs/01_08_roles/08_wizard_scholar.glb",
                coatColor = new Color(0.38f, 0.34f, 0.54f, 1f),
                anchorA = new Vector3(4.0f, 0f, -3.5f),
                anchorB = new Vector3(11.0f, 0f, -3.5f),
                anchorC = new Vector3(8.0f, 0f, 2.0f)
            }
        };

        private static int w, h;
        private static float[] gy;
        private static bool[] walk;
        private static int[] clear;
        private static bool[] open;
        private static bool[] reach;

        [MenuItem("MindGame/Build London V3 NPC Crowd (14 Total)")]
        public static void BuildCrowd()
        {
            Scene world = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
            if (!world.IsValid()) throw new InvalidOperationException("Cannot open " + WorldScenePath);
            Physics.SyncTransforms();
            BuildGrid();

            int spawnCell = Idx(PlayerSpawn);
            if (spawnCell < 0 || !open[spawnCell]) throw new InvalidOperationException("Player spawn not on open ground.");
            reach = Flood(spawnCell, open);

            NpcProfileSO templateSo = AssetDatabase.LoadAssetAtPath<NpcProfileSO>(TemplateAssetPath);
            if (templateSo == null) throw new InvalidOperationException("Template asset missing: " + TemplateAssetPath);

            List<NpcProfileSO> createdAssets = new List<NpcProfileSO>();
            StringBuilder log = new StringBuilder();
            HashSet<int> usedAnchors = new HashSet<int>();

            for (int c = 0; c < Crowd.Length; c++)
            {
                NewNpcDef def = Crowd[c];
                Vector3[] anchorsRaw = { def.anchorA, def.anchorB, def.anchorC };
                List<int> anchors = new List<int>();
                for (int i = 0; i < anchorsRaw.Length; i++)
                {
                    int cell = NearestCandidate(anchorsRaw[i], usedAnchors);
                    if (cell < 0) throw new InvalidOperationException("No reachable cell for " + def.npcId);
                    anchors.Add(cell);
                    usedAnchors.Add(cell);
                }

                List<Vector3> route = new List<Vector3>();
                route.Add(Center(anchors[0]));
                for (int i = 0; i < anchors.Count; i++)
                {
                    int from = anchors[i];
                    int to = anchors[(i + 1) % anchors.Count];
                    List<int> cells = ShortestPath(from, to);
                    if (cells == null) throw new InvalidOperationException("No path for " + def.npcId);
                    List<Vector3> simple = Simplify(cells);
                    for (int k = 1; k < simple.Count; k++)
                        if (!(i == anchors.Count - 1 && k == simple.Count - 1)) route.Add(simple[k]);
                }

                string assetPath = NpcDataFolder + "/" + def.assetFile;
                NpcProfileSO so = AssetDatabase.LoadAssetAtPath<NpcProfileSO>(assetPath);
                if (so == null)
                {
                    so = ScriptableObject.CreateInstance<NpcProfileSO>();
                    AssetDatabase.CreateAsset(so, assetPath);
                }

                NpcProfileData d = templateSo.ToRuntimeData();
                d.npcId = def.npcId;
                d.displayName = def.displayName;
                d.role = NpcRole.Civilian;
                d.coverStory = def.coverStory;
                d.townLocationLabel = def.locationLabel;
                d.placeholderCoatColor = def.coatColor;
                d.cravingItem = def.craving;
                d.initialSuspicion = 8;
                d.initialTrust = 15;
                d.greetingLine = "Good evening. Quiet night along " + def.locationLabel + ".";
                d.approveLine = "Take care out in the fog, friend.";
                d.observationDialogueLines = new[]
                {
                    "Just passing through " + def.locationLabel + ".",
                    "Lots of footsteps echoing between these brick walls tonight."
                };
                d.spawnPosition = route[0];
                d.patrolWaypoints = route.ToArray();
                d.spawnYaw = (c * 53f) % 360f;
                so.ApplyData(d);
                EditorUtility.SetDirty(so);
                createdAssets.Add(so);

                log.AppendLine(def.npcId + ": waypoints=" + route.Count + " spawn=(" + route[0].x.ToString("F1") + "," + route[0].z.ToString("F1") + ")");
            }

            AssetDatabase.SaveAssets();

            // Register all NPC assets in TownDistrictConfig.asset (existing 6 + new 8 = 14)
            NpcQueueConfigSO townConfig = AssetDatabase.LoadAssetAtPath<NpcQueueConfigSO>(TownConfigPath);
            if (townConfig == null) throw new InvalidOperationException("TownDistrictConfig missing.");
            SerializedObject cfgSo = new SerializedObject(townConfig);
            SerializedProperty profilesProp = cfgSo.FindProperty("npcProfiles");
            HashSet<UnityEngine.Object> existingProfiles = new HashSet<UnityEngine.Object>();
            for (int i = 0; i < profilesProp.arraySize; i++)
                existingProfiles.Add(profilesProp.GetArrayElementAtIndex(i).objectReferenceValue);

            for (int i = 0; i < createdAssets.Count; i++)
            {
                if (!existingProfiles.Contains(createdAssets[i]))
                {
                    int idx = profilesProp.arraySize;
                    profilesProp.InsertArrayElementAtIndex(idx);
                    profilesProp.GetArrayElementAtIndex(idx).objectReferenceValue = createdAssets[i];
                }
            }
            cfgSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(townConfig);
            AssetDatabase.SaveAssets();

            WireMindGameScene(createdAssets, log);
        }

        private static void WireMindGameScene(List<NpcProfileSO> createdAssets, StringBuilder log)
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Cannot open " + GameScenePath);

            GameObject boris = GameObject.Find("NPC_Boris");
            if (boris == null) throw new InvalidOperationException("NPC_Boris template not found in MindGame.");
            Transform parent = boris.transform.parent;

            // Remove previously generated crowd NPCs so re-running is idempotent.
            for (int i = 0; i < Crowd.Length; i++)
            {
                Transform existing = parent.Find(Crowd[i].objectName);
                if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            List<TownNpcAgent> allAgents = new List<TownNpcAgent>();
            TownNpcAgent[] baseAgents = parent.GetComponentsInChildren<TownNpcAgent>(true);
            for (int i = 0; i < baseAgents.Length; i++) allAgents.Add(baseAgents[i]);

            for (int i = 0; i < Crowd.Length; i++)
            {
                NewNpcDef def = Crowd[i];
                NpcProfileData d = createdAssets[i].ProfileData;

                GameObject clone = UnityEngine.Object.Instantiate(boris, parent);
                clone.name = def.objectName;
                clone.transform.position = d.spawnPosition;
                clone.transform.rotation = Quaternion.Euler(0f, d.spawnYaw, 0f);

                // Replace cloned NPC_Model_* with the assigned GLB model.
                for (int ch = clone.transform.childCount - 1; ch >= 0; ch--)
                {
                    Transform child = clone.transform.GetChild(ch);
                    if (child.name.StartsWith("NPC_Model_", StringComparison.Ordinal))
                    {
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                    }
                }

                GameObject glb = AssetDatabase.LoadAssetAtPath<GameObject>(def.glbPath);
                if (glb != null)
                {
                    GameObject model = PrefabUtility.InstantiatePrefab(glb, clone.transform) as GameObject;
                    if (model == null) model = UnityEngine.Object.Instantiate(glb, clone.transform);
                    model.name = "NPC_Model_" + def.objectName.Replace("NPC_", "");
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;

                    Renderer[] rs = model.GetComponentsInChildren<Renderer>(true);
                    if (rs.Length > 0)
                    {
                        Bounds b = rs[0].bounds;
                        for (int r = 1; r < rs.Length; r++) b.Encapsulate(rs[r].bounds);
                        if (b.size.y > 0.01f)
                        {
                            float s = 1.65f / b.size.y;
                            model.transform.localScale = Vector3.one * s;
                            model.transform.localPosition = new Vector3(0f, -b.min.y * s, 0f);
                        }
                    }
                }
                else
                {
                    Debug.LogWarning("[LondonSpyWorldV3NpcCrowd] GLB missing: " + def.glbPath);
                }

                TownNpcAgent agent = clone.GetComponent<TownNpcAgent>();
                if (agent != null) allAgents.Add(agent);
            }

            // Wire all agents into TownMissionSessionController.npcAgents and TownInteractionController.townNpcAgents
            TownMissionSessionController session = UnityEngine.Object.FindFirstObjectByType<TownMissionSessionController>(FindObjectsInactive.Include);
            if (session != null)
            {
                SerializedObject so = new SerializedObject(session);
                SerializedProperty arr = so.FindProperty("npcAgents");
                arr.arraySize = allAgents.Count;
                for (int i = 0; i < allAgents.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = allAgents[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            TownInteractionController inter = UnityEngine.Object.FindFirstObjectByType<TownInteractionController>(FindObjectsInactive.Include);
            if (inter != null)
            {
                SerializedObject so = new SerializedObject(inter);
                SerializedProperty arr = so.FindProperty("townNpcAgents");
                arr.arraySize = allAgents.Count;
                for (int i = 0; i < allAgents.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = allAgents[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Failed to save " + GameScenePath);
            Debug.Log("[LondonSpyWorldV3NpcCrowd] totalAgents=" + allAgents.Count + " (added " + Crowd.Length + ")\n" + log);
        }

        // ---- physics grid (matches LondonSpyWorldV3NpcRoutes) ----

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
                    if ((ac.x - c.x) * (ac.x - c.x) + (ac.z - c.z) * (ac.z - c.z) < 1.5f) { d += 10000f; break; }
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
