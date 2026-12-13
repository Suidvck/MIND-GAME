using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    /// <summary>
    /// Replaces the 17 snaggy concave MeshColliders in LondonSpyWorldV3.unity with a clean,
    /// smooth BoxCollider hitblock set:
    ///   - One seamless flat Ground BoxCollider (top y = 0.0) across streets & back yard
    ///   - Accurate smooth BoxColliders for the 10 main buildings (derived from building bounds,
    ///     inset by 0.30 m to strip window trim/cornices/awnings; east alley passage kept wide open)
    ///   - Zero colliders on small street clutter (bollards, lamps, signs, awnings, crates, curbs)
    ///   - Zero colliders blocking the back-of-building combat yard (x: 18.5..26.8, z: -0.2..5.8)
    /// </summary>
    public static class LondonSpyWorldV3Hitblocks
    {
        private const string WorldScenePath = "Assets/_Project/Scenes/LondonSpyWorldV3.unity";
        private const string HitblockRootName = "LondonSpyWorld_V3_Hitblocks";
        private const float GroundTopY = 0.0f;
        private const float GroundThickness = 0.50f;
        private const float GroundMinX = -20.5f, GroundMaxX = 28.0f;
        private const float GroundMinZ = -22.5f, GroundMaxZ = 22.5f;

        private const float BuildingWallInset = 0.30f;
        private const float BuildingHeight = 4.6f;

        // Back-of-building combat yard entrance channel kept completely clear on bldg_09.
        private const float AlleyOpeningMinZ = -0.8f;
        private const float AlleyOpeningMaxZ = 6.2f;

        private static readonly string[] BuildingPrefixes =
        {
            "bldg_01_theatre", "bldg_02_pub", "bldg_03_bookshop", "bldg_04_tailor",
            "bldg_05_embassy", "bldg_06_bakery", "bldg_07_watchmaker", "bldg_08_tube_station",
            "bldg_09_west_tenements", "bldg_10_east_warehouse"
        };

        [MenuItem("MindGame/Rebuild London V3 Smooth Hitblocks")]
        public static void RebuildStandalone()
        {
            Scene scene = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Cannot open " + WorldScenePath);

            GameObject worldRoot = GameObject.Find("LondonSpyWorld_V3_Root");
            if (worldRoot == null) throw new InvalidOperationException("LondonSpyWorld_V3_Root not found.");

            RebuildInOpenScene(worldRoot);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Failed to save " + WorldScenePath);
            AssetDatabase.SaveAssets();
        }

        public static void RebuildInOpenScene(GameObject worldRoot)
        {
            StringBuilder log = new StringBuilder();
            Transform collisionRoot = worldRoot.transform.Find("LondonSpyWorld_V3_Collision");
            if (collisionRoot == null) throw new InvalidOperationException("LondonSpyWorld_V3_Collision not found.");

            // Remove previous hitblocks for idempotency.
            Transform oldHitblocks = worldRoot.transform.Find(HitblockRootName);
            if (oldHitblocks != null) UnityEngine.Object.DestroyImmediate(oldHitblocks.gameObject);

            // Disable all old concave MeshColliders and record before-stats.
            MeshCollider[] oldMeshCols = worldRoot.GetComponentsInChildren<MeshCollider>(true);
            log.AppendLine($"=== OLD MESH COLLIDERS DISABLED: {oldMeshCols.Length} ===");
            for (int i = 0; i < oldMeshCols.Length; i++)
            {
                MeshCollider mc = oldMeshCols[i];
                int tris = mc.sharedMesh != null ? mc.sharedMesh.triangles.Length / 3 : 0;
                log.AppendLine($"  - {mc.gameObject.name}: tris={tris}");
                mc.enabled = false;
            }

            GameObject hitRoot = new GameObject(HitblockRootName);
            hitRoot.transform.SetParent(worldRoot.transform, false);
            int createdCount = 0;

            // 1. One seamless flat Ground BoxCollider (no curb ledges or mesh seams).
            float gx = (GroundMinX + GroundMaxX) * 0.5f;
            float gz = (GroundMinZ + GroundMaxZ) * 0.5f;
            CreateBox(hitRoot.transform, "Hitblock_Ground_Smooth",
                new Vector3(gx, GroundTopY - GroundThickness * 0.5f, gz),
                new Vector3(GroundMaxX - GroundMinX, GroundThickness, GroundMaxZ - GroundMinZ));
            createdCount++;

            // 2. Solid, smooth BoxColliders for the 10 main buildings (inset to strip trim/awnings/sills).
            log.AppendLine("=== NEW BUILDING BOX COLLIDERS ===");
            for (int b = 0; b < BuildingPrefixes.Length; b++)
            {
                string prefix = BuildingPrefixes[b];
                Transform mod = collisionRoot.Find(prefix + "_Collider");
                if (mod == null) continue;

                MeshCollider mc = mod.GetComponentInChildren<MeshCollider>(true);
                if (mc == null || mc.sharedMesh == null) continue;

                Bounds mb = ComputeWorldBounds(mc.transform, mc.sharedMesh.bounds);
                float xMin = mb.min.x + BuildingWallInset;
                float xMax = mb.max.x - BuildingWallInset;
                float zMin = mb.min.z + BuildingWallInset;
                float zMax = mb.max.z - BuildingWallInset;

                if (xMax - xMin < 0.8f || zMax - zMin < 0.8f) continue;

                if (prefix == "bldg_09_west_tenements")
                {
                    // Split around the back-of-building alley/yard entrance so players walk straight through.
                    if (AlleyOpeningMinZ - zMin > 1.0f)
                    {
                        Rect rS = Rect.MinMaxRect(xMin, zMin, xMax, AlleyOpeningMinZ);
                        CreateBuildingBox(hitRoot.transform, $"Hitblock_{prefix}_South", rS, log);
                        createdCount++;
                    }
                    if (zMax - AlleyOpeningMaxZ > 1.0f)
                    {
                        Rect rN = Rect.MinMaxRect(xMin, AlleyOpeningMaxZ, xMax, zMax);
                        CreateBuildingBox(hitRoot.transform, $"Hitblock_{prefix}_North", rN, log);
                        createdCount++;
                    }
                }
                else
                {
                    Rect r = Rect.MinMaxRect(xMin, zMin, xMax, zMax);
                    CreateBuildingBox(hitRoot.transform, $"Hitblock_{prefix}", r, log);
                    createdCount++;
                }
            }

            // 3. Large parked vehicles (use renderer/mesh bounds only where a car sits on open street without creating narrow traps).
            // Small street props (env_12, detail_14, detail_15, detail_16) are intentionally collider-free for smooth movement.
            Collider[] allAfter = worldRoot.GetComponentsInChildren<Collider>(true);
            int enabledCount = 0;
            for (int i = 0; i < allAfter.Length; i++) if (allAfter[i] != null && allAfter[i].enabled) enabledCount++;

            Debug.Log($"[LondonSpyWorldV3Hitblocks] oldMeshColliders={oldMeshCols.Length} newBoxColliders={createdCount} totalEnabledColliders={enabledCount}\n" + log);
        }

        private static Bounds ComputeWorldBounds(Transform tf, Bounds localBounds)
        {
            Vector3 c = localBounds.center;
            Vector3 e = localBounds.extents;
            Vector3 first = tf.TransformPoint(new Vector3(c.x - e.x, c.y - e.y, c.z - e.z));
            Bounds wb = new Bounds(first, Vector3.zero);
            wb.Encapsulate(tf.TransformPoint(new Vector3(c.x + e.x, c.y - e.y, c.z - e.z)));
            wb.Encapsulate(tf.TransformPoint(new Vector3(c.x - e.x, c.y + e.y, c.z - e.z)));
            wb.Encapsulate(tf.TransformPoint(new Vector3(c.x + e.x, c.y + e.y, c.z - e.z)));
            wb.Encapsulate(tf.TransformPoint(new Vector3(c.x - e.x, c.y - e.y, c.z + e.z)));
            wb.Encapsulate(tf.TransformPoint(new Vector3(c.x + e.x, c.y - e.y, c.z + e.z)));
            wb.Encapsulate(tf.TransformPoint(new Vector3(c.x - e.x, c.y + e.y, c.z + e.z)));
            wb.Encapsulate(tf.TransformPoint(new Vector3(c.x + e.x, c.y + e.y, c.z + e.z)));
            return wb;
        }

        private static void CreateBuildingBox(Transform parent, string name, Rect r, StringBuilder log)
        {
            Vector3 center = new Vector3(r.center.x, BuildingHeight * 0.5f, r.center.y);
            Vector3 size = new Vector3(r.width, BuildingHeight, r.height);
            CreateBox(parent, name, center, size);
            log.AppendLine($"  + {name}: x=[{r.xMin:F1},{r.xMax:F1}] z=[{r.yMin:F1},{r.yMax:F1}] ({r.width:F1}x{r.height:F1}m)");
        }

        private static void CreateBox(Transform parent, string name, Vector3 center, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.isStatic = true;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = Vector3.zero;
            bc.size = size;
            bc.isTrigger = false;
        }
    }
}
