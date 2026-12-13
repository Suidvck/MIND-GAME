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
    /// Places the pickup props (coffee / cigarette pack / newspaper) on reachable street ground of the V3 map.
    /// Samples the physics of the saved world scene (same grid as the NPC route bake), keeps only cells reachable from
    /// the player spawn with kerb-side clearance, spreads the spots over the whole map, verifies each prop box does not
    /// overlap any collider, then rebuilds the props in MindGame.unity with a bright inverted-hull outline.
    /// Pickup colliders are triggers, so props never block walking and add no invisible walls.
    /// </summary>
    public static class LondonSpyWorldV3Props
    {
        private const string WorldScenePath = "Assets/_Project/Scenes/LondonSpyWorldV3.unity";
        private const string GameScenePath = "Assets/_Project/Scenes/MindGame.unity";
        private const string MaterialFolder = "Assets/_Project/Materials";
        private const string OutlineMatPath = MaterialFolder + "/Mat_Item_Outline.mat";
        private const float Cell = 0.2f;
        private const float Radius = 0.30f;
        private const float Step = 0.30f;
        private const float MinX = -19.4f, MaxX = 27.4f, MinZ = -21.8f, MaxZ = 21.8f;
        private const int PathClearance = 2;
        private const int MinKerbClearance = 3;   // 0.6 m from the nearest obstacle
        private const int MaxKerbClearance = 6;   // 1.2 m: stays beside buildings / kerbs, not mid-road
        private const float MaxPropX = 12.0f;     // east of this is the locked alley / mission area
        private const int PropsPerType = 5;
        private const float MinSeparation = 4.5f;
        private static readonly Vector3 Spawn = new Vector3(0f, 0f, -11.5f);

        private static int w, h;
        private static float[] gy;
        private static bool[] walk;
        private static int[] clear;
        private static bool[] open;
        private static bool[] reach;

        private struct Spot { public Vector3 pos; public ShelfItemType type; }

        private struct Variant
        {
            public ShelfItemType type;
            public string label;
            public PrimitiveType shape;
            public Vector3 scale;
        }

        // Thai labels are escaped so the file stays ASCII-safe.
        private static readonly Variant[] Variants =
        {
            new Variant { type = ShelfItemType.Coffee, label = "\u0e01\u0e32\u0e41\u0e1f\u0e23\u0e49\u0e2d\u0e19", shape = PrimitiveType.Cylinder, scale = new Vector3(0.22f, 0.12f, 0.22f) },
            new Variant { type = ShelfItemType.Cigarette, label = "\u0e0b\u0e2d\u0e07\u0e1a\u0e38\u0e2b\u0e23\u0e35\u0e48", shape = PrimitiveType.Cube, scale = new Vector3(0.24f, 0.14f, 0.16f) },
            new Variant { type = ShelfItemType.Newspaper, label = "\u0e2b\u0e19\u0e31\u0e07\u0e2a\u0e37\u0e2d\u0e1e\u0e34\u0e21\u0e1e\u0e4c\u0e23\u0e32\u0e22\u0e27\u0e31\u0e19", shape = PrimitiveType.Cube, scale = new Vector3(0.44f, 0.08f, 0.34f) }
        };

        [MenuItem("MindGame/Place London V3 Pickup Props")]
        public static void Place()
        {
            List<Spot> spots = FindSpots();
            ApplyToGameScene(spots);
        }

        private static List<Spot> FindSpots()
        {
            Scene world = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
            if (!world.IsValid()) throw new InvalidOperationException("Cannot open " + WorldScenePath);
            Physics.SyncTransforms();
            BuildGrid();

            int spawnCell = Idx(Spawn);
            if (spawnCell < 0 || !open[spawnCell]) throw new InvalidOperationException("Player spawn is not on open ground.");
            reach = Flood(spawnCell, open);

            List<int> candidates = new List<int>();
            for (int i = 0; i < reach.Length; i++)
            {
                if (!reach[i]) continue;
                if (clear[i] < MinKerbClearance || clear[i] > MaxKerbClearance) continue;
                if (gy[i] < -0.05f || gy[i] > 0.08f) continue;
                Vector3 c = Center(i);
                if (c.x > MaxPropX) continue;
                if (Vector3.Distance(new Vector3(c.x, 0, c.z), new Vector3(Spawn.x, 0, Spawn.z)) < 4f) continue;
                candidates.Add(i);
            }
            if (candidates.Count < PropsPerType * 3) throw new InvalidOperationException("Too few kerb-side cells: " + candidates.Count);

            int total = PropsPerType * 3;
            List<Spot> result = new List<Spot>();
            List<Vector3> chosen = new List<Vector3> { Spawn };
            int guard = 0;
            while (result.Count < total && guard++ < 4000)
            {
                int best = -1; float bestD = -1f;
                for (int k = 0; k < candidates.Count; k++)
                {
                    Vector3 c = Center(candidates[k]);
                    float d = float.MaxValue;
                    for (int s = 0; s < chosen.Count; s++)
                    {
                        float dx = c.x - chosen[s].x, dz = c.z - chosen[s].z;
                        d = Mathf.Min(d, Mathf.Sqrt(dx * dx + dz * dz));
                    }
                    if (d > bestD) { bestD = d; best = k; }
                }
                if (best < 0 || bestD < MinSeparation) break;

                int cell = candidates[best];
                candidates.RemoveAt(best);
                Variant v = Variants[result.Count % Variants.Length];
                Vector3 p = Center(cell);
                float half = v.scale.y * (v.shape == PrimitiveType.Cylinder ? 1f : 0.5f);
                Vector3 pos = new Vector3(p.x, gy[cell] + half + 0.01f, p.z);
                Vector3 ext = v.scale * 0.5f;
                if (v.shape == PrimitiveType.Cylinder) ext = new Vector3(v.scale.x * 0.5f, v.scale.y, v.scale.z * 0.5f);
                Vector3 checkCenter = new Vector3(p.x, gy[cell] + ext.y + 0.04f, p.z);
                Vector3 checkExt = new Vector3(ext.x * 1.15f, ext.y, ext.z * 1.15f);
                if (Physics.CheckBox(checkCenter, checkExt, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;

                chosen.Add(pos);
                result.Add(new Spot { pos = pos, type = v.type });
            }

            if (result.Count < total) throw new InvalidOperationException("Only found " + result.Count + " of " + total + " spots.");
            StringBuilder log = new StringBuilder();
            for (int i = 0; i < result.Count; i++)
                log.AppendLine("  " + result[i].type + " (" + result[i].pos.x.ToString("F2") + ", " + result[i].pos.y.ToString("F2") + ", " + result[i].pos.z.ToString("F2") + ")");
            Debug.Log("[LondonSpyWorldV3Props] spots=" + result.Count + " kerbCandidatesLeft=" + candidates.Count + "\n" + log);
            return result;
        }

        private static void ApplyToGameScene(List<Spot> spots)
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Cannot open " + GameScenePath);

            GameObject townRoot = GameObject.Find("[World_Town]");
            if (townRoot == null) throw new InvalidOperationException("[World_Town] not found in MindGame scene.");

            Material outline = GetOrCreateOutlineMaterial();
            Material coffee = LoadMat("Mat_Item_Coffee");
            Material cigarette = LoadMat("Mat_Item_Cigarette");
            Material newspaper = LoadMat("Mat_Item_Newspaper");
            Material highlight = LoadMat("Mat_Item_Highlight");

            // Remove every previous prop (legacy ones and an earlier run of this tool).
            TownPropInteractable[] old = UnityEngine.Object.FindObjectsByType<TownPropInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < old.Length; i++) if (old[i] != null) UnityEngine.Object.DestroyImmediate(old[i].gameObject);
            Transform oldGroup = townRoot.transform.Find("TownProps_V3");
            if (oldGroup != null) UnityEngine.Object.DestroyImmediate(oldGroup.gameObject);

            GameObject group = new GameObject("TownProps_V3");
            group.transform.SetParent(townRoot.transform, false);

            List<MonoBehaviour> created = new List<MonoBehaviour>();
            int[] counters = new int[4];
            for (int i = 0; i < spots.Count; i++)
            {
                Spot s = spots[i];
                Variant v = Variants[0];
                for (int k = 0; k < Variants.Length; k++) if (Variants[k].type == s.type) v = Variants[k];
                Material mat = s.type == ShelfItemType.Coffee ? coffee : s.type == ShelfItemType.Cigarette ? cigarette : newspaper;
                counters[(int)s.type]++;

                GameObject root = new GameObject("TownProp_" + s.type + "_" + counters[(int)s.type].ToString("00"));
                root.transform.SetParent(group.transform, false);
                root.transform.position = s.pos;
                root.transform.rotation = Quaternion.Euler(0f, (i * 67f) % 360f, 0f);

                Renderer body = LondonSpyWorldV3PropDetailer.BuildDetailedProp(root.transform, s.type, out Material defaultMat, out Material detailHighlight);

                BoxCollider trigger = root.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.size = new Vector3(Mathf.Max(0.5f, v.scale.x), Mathf.Max(0.4f, v.scale.y * 2f), Mathf.Max(0.5f, v.scale.z));

                TownPropInteractable prop = root.AddComponent<TownPropInteractable>();
                prop.ConfigureReferences(v.type, v.label, body != null ? new[] { body } : Array.Empty<Renderer>(), defaultMat, detailHighlight != null ? detailHighlight : highlight);
                created.Add(prop);
            }

            TownInteractionController controller = UnityEngine.Object.FindFirstObjectByType<TownInteractionController>(FindObjectsInactive.Include);
            if (controller == null) throw new InvalidOperationException("TownInteractionController not found.");
            SerializedObject so = new SerializedObject(controller);
            SerializedProperty list = so.FindProperty("townPropSources");
            list.arraySize = created.Count;
            for (int i = 0; i < created.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = created[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Failed to save " + GameScenePath);
            Debug.Log("[LondonSpyWorldV3Props] placed " + created.Count + " props (coffee=" + counters[1] + ", cigarette=" + counters[2] + ", newspaper=" + counters[3] + ") and wired TownInteractionController.");
        }

        private static Renderer CreateMesh(string name, PrimitiveType shape, Transform parent, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(shape);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        private static Material LoadMat(string name)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + name + ".mat");
            if (m == null) throw new InvalidOperationException("Missing material " + name);
            return m;
        }

        private static Material GetOrCreateOutlineMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(OutlineMatPath);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) throw new InvalidOperationException("URP Unlit shader not found.");
                m = new Material(sh) { name = "Mat_Item_Outline" };
                AssetDatabase.CreateAsset(m, OutlineMatPath);
            }
            Color c = new Color(1f, 0.86f, 0.08f, 1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 1f); // cull front faces => inverted hull
            m.doubleSidedGI = false;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        // ---- grid (same sampling as LondonSpyWorldV3NpcRoutes) ----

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
    }
}
