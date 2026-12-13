using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    /// <summary>Installs the V3 London GLB as the art world while keeping gameplay in MindGame.</summary>
    public static class LondonSpyWorldV3SceneBuilder
    {
        public const string SourceRoot = "Assets/_Project/Art/World/LondonSpyDistrictV3/SourcePack";
        public const string MasterAsset = SourceRoot + "/cold_war_london_spy_map_v3_fixed.glb";
        public const string StreetsAsset = SourceRoot + "/london_map/env_11_ground_streets.glb";
        public const string ScenePath = "Assets/_Project/Scenes/LondonSpyWorldV3.unity";

        private static readonly string[] BuildingAssets =
        {
            "bldg_01_theatre.glb", "bldg_02_pub.glb", "bldg_03_bookshop.glb", "bldg_04_tailor.glb",
            "bldg_05_embassy.glb", "bldg_06_bakery.glb", "bldg_07_watchmaker.glb", "bldg_08_tube_station.glb",
            "bldg_09_west_tenements.glb", "bldg_10_east_warehouse.glb"
        };

        // These modules contain solid street furniture and parked vehicles present in the master render.
        // Their visible meshes are already in the master GLB; hidden copies provide matching collision.
        private static readonly string[] PropCollisionAssets =
        {
            "env_12_street_props.glb",
            "detail_14_alley_clutter.glb",
            "detail_15_sidewalk_life.glb",
            "detail_16_spy_industrial.glb",
            "detail_17_vintage_vehicles.glb"
        };

        [MenuItem("MindGame/Build London Spy World V3")]
        public static void BuildAndSave()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            RequireAsset(MasterAsset);
            RequireAsset(StreetsAsset);
            for (int i = 0; i < BuildingAssets.Length; i++) RequireAsset(SourceRoot + "/london_map/" + BuildingAssets[i]);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_StorybookSkybox.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.62f, 0.86f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.86f, 0.69f, 0.56f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.27f, 0.36f, 1f);
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.82f, 0.71f, 0.66f, 1f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0042f;

            GameObject worldRoot = new GameObject("LondonSpyWorld_V3_Root");
            GameObject map = InstantiateAsset(MasterAsset, worldRoot.transform, "LondonSpyDistrict_V3_Master");
            SetStatic(map);

            GameObject collisionRoot = new GameObject("LondonSpyWorld_V3_Collision");
            collisionRoot.transform.SetParent(worldRoot.transform, false);
            CreateCollisionInstance(StreetsAsset, collisionRoot.transform, "Streets_And_Sidewalks_Collider");
            for (int i = 0; i < BuildingAssets.Length; i++)
            {
                string path = SourceRoot + "/london_map/" + BuildingAssets[i];
                CreateCollisionInstance(path, collisionRoot.transform, Path.GetFileNameWithoutExtension(BuildingAssets[i]) + "_Collider");
            }
            for (int i = 0; i < PropCollisionAssets.Length; i++)
            {
                string path = SourceRoot + "/london_map/" + PropCollisionAssets[i];
                CreateCollisionInstance(path, collisionRoot.transform, Path.GetFileNameWithoutExtension(PropCollisionAssets[i]) + "_Collider");
            }

            CreateExitApron(worldRoot.transform);
            LondonSpyWorldV3Hitblocks.RebuildInOpenScene(worldRoot);
            CreateLighting(worldRoot.transform);
            AuditScene(worldRoot);

            EnsureFolder("Assets/_Project/Scenes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Failed to save London world scene at " + ScenePath);
            MindGameSceneBuildSettings.ConfigureEditorBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LondonSpyWorldV3SceneBuilder] Saved " + ScenePath + ". Master meshes=" + map.GetComponentsInChildren<MeshFilter>(true).Length +
                      ", colliders=" + worldRoot.GetComponentsInChildren<MeshCollider>(true).Length + ", triangles=" + CountTriangles(worldRoot));
        }

        /// <summary>Builds into Unity's ignored Temp directory so validation cannot replace a user build.</summary>
        public static void BuildWindows64ForValidation()
        {
            MindGameSceneBuildSettings.ConfigureEditorBuildSettings();
            string output = "Temp/LondonSpyWorldV3Validation/MIND-GAME.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = MindGameSceneBuildSettings.GetScenePaths(),
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors > 0 || !File.Exists(output))
            {
                foreach (BuildStep step in report.steps)
                    foreach (BuildStepMessage message in step.messages)
                        Debug.LogError("[LondonSpyWorldV3SceneBuilder] " + message.type + " in " + step.name + ": " + message.content);
                throw new InvalidOperationException("Temporary Windows build failed: " + report.summary.result + ", errors=" + report.summary.totalErrors);
            }
            Debug.Log("[LondonSpyWorldV3SceneBuilder] Temp Windows build succeeded: " + output + ", warnings=" + report.summary.totalWarnings);
        }

        private static void RequireAsset(string path)
        {
            if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), path)))
                throw new FileNotFoundException("Required source asset not found: " + path, path);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                throw new InvalidOperationException("GLTFast did not import a GameObject for " + path);
        }

        private static GameObject InstantiateAsset(string path, Transform parent, string name)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject instance = PrefabUtility.InstantiatePrefab(asset) as GameObject;
            if (instance == null) instance = UnityEngine.Object.Instantiate(asset);
            instance.name = name;
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            return instance;
        }

        private static void CreateCollisionInstance(string path, Transform parent, string name)
        {
            GameObject instance = InstantiateAsset(path, parent, name);
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = false;
            MeshFilter[] filters = instance.GetComponentsInChildren<MeshFilter>(true);
            if (filters.Length == 0) throw new InvalidOperationException("No imported mesh to collide with: " + path);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                if (filter.sharedMesh == null) throw new InvalidOperationException("Null mesh in collision asset: " + path);
                MeshCollider collider = filter.GetComponent<MeshCollider>();
                if (collider == null) collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = false;
                filter.gameObject.isStatic = true;
            }
            SetStatic(instance);
        }

        private static void CreateExitApron(Transform parent)
        {
            // The source footprint ends before the agreed dead-drop anchor; overlap the edge by 1m.
            GameObject apron = new GameObject("DeadDrop_Exit_Apron");
            apron.transform.SetParent(parent, false);
            apron.transform.localPosition = new Vector3(23.0f, 0.012f, 2.8f);
            Mesh mesh = new Mesh { name = "DeadDrop_Exit_Apron_Mesh" };
            mesh.vertices = new[]
            {
                new Vector3(-4.5f, 0f, -3f), new Vector3(-4.5f, 0f, 3f),
                new Vector3(4.5f, 0f, 3f), new Vector3(4.5f, 0f, -3f)
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 3f), new Vector2(4.5f, 3f), new Vector2(4.5f, 0f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshFilter filter = apron.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = apron.AddComponent<MeshRenderer>();
            Material material = CreateOrLoadApronMaterial();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            MeshCollider collider = apron.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            apron.isStatic = true;
        }

        private static Material CreateOrLoadApronMaterial()
        {
            const string path = "Assets/_Project/Art/World/LondonSpyDistrictV3/Mat_ExitApron.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader is unavailable for exit apron.");
            material = new Material(shader) { name = "Mat_ExitApron" };
            material.SetColor("_BaseColor", new Color(0.075f, 0.082f, 0.09f, 1f));
            material.SetFloat("_Metallic", 0.02f);
            material.SetFloat("_Smoothness", 0.12f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void CreateLighting(Transform parent)
        {
            GameObject sun = new GameObject("London_Overcast_Key");
            sun.transform.SetParent(parent, false);
            sun.transform.rotation = Quaternion.Euler(26f, -38f, 0f);
            Light directional = sun.AddComponent<Light>();
            directional.type = LightType.Directional;
            directional.color = new Color(1.00f, 0.87f, 0.66f, 1f);
            directional.intensity = 1.65f;
            directional.shadows = LightShadows.Soft;
            directional.shadowStrength = 0.58f;
            RenderSettings.sun = directional;

            CreatePoint(parent, "London_Warm_Street_Fill", new Vector3(1f, 6.0f, -4f), new Color(1f, 0.72f, 0.36f), 16f, 24f);
            CreatePoint(parent, "London_Alley_Exit_Fill", new Vector3(22.5f, 4.8f, 2.8f), new Color(1f, 0.70f, 0.38f), 13f, 18f);
            CreatePoint(parent, "London_Sky_Bounce_Fill", new Vector3(-6f, 11f, 8f), new Color(0.52f, 0.70f, 0.96f), 10f, 38f);
        }

        private static void CreatePoint(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        private static void AuditScene(GameObject root)
        {
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            if (filters.Length < 45) throw new InvalidOperationException("Expected the 48-mesh GLB master to import; found " + filters.Length + " MeshFilters.");
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            int visible = 0;
            int materialSlots = 0;
            int visibleTriangles = 0;
            int visibleSlots = 0;
            int drawCalls = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].enabled) visible++;
                Material[] materials = renderers[i].sharedMaterials;
                materialSlots += materials.Length;
                if (renderers[i].enabled)
                {
                    visibleSlots += materials.Length;
                    MeshFilter visibleFilter = renderers[i].GetComponent<MeshFilter>();
                    if (visibleFilter != null && visibleFilter.sharedMesh != null)
                    {
                        Mesh mesh = visibleFilter.sharedMesh;
                        visibleTriangles += mesh.triangles.Length / 3;
                        drawCalls += Mathf.Max(1, mesh.subMeshCount);
                    }
                }
                for (int m = 0; m < materials.Length; m++)
                    if (materials[m] == null) throw new InvalidOperationException("Null material on " + renderers[i].name);
            }
            if (visible < 40) throw new InvalidOperationException("Too few visible renderers: " + visible);
            MeshCollider[] colliders = root.GetComponentsInChildren<MeshCollider>(true);
            if (colliders.Length < 14)
                throw new InvalidOperationException("Ground/building/street-prop collision meshes are incomplete.");
            for (int i = 0; i < PropCollisionAssets.Length; i++)
            {
                string expectedRoot = Path.GetFileNameWithoutExtension(PropCollisionAssets[i]) + "_Collider";
                Transform collisionModule = root.transform.Find("LondonSpyWorld_V3_Collision/" + expectedRoot);
                if (collisionModule == null || collisionModule.GetComponentsInChildren<MeshCollider>(true).Length == 0)
                    throw new InvalidOperationException("Missing prop collision module: " + expectedRoot);
            }
            Debug.Log("[LondonSpyWorldV3SceneBuilder] Static audit: meshes=" + filters.Length + ", visibleRenderers=" + visible +
                      ", visibleTriangles=" + visibleTriangles + ", visibleMaterialSlots=" + visibleSlots + ", drawCallEstimate=" + drawCalls +
                      ", totalTriangles=" + CountTriangles(root) + ", materials=" + materialSlots +
                      ", meshColliders=" + colliders.Length);
        }

        private static int CountTriangles(GameObject root)
        {
            int total = 0;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++) if (filters[i].sharedMesh != null) total += filters[i].sharedMesh.triangles.Length / 3;
            return total;
        }

        private static void SetStatic(GameObject root)
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++) GameObjectUtility.SetStaticEditorFlags(transforms[i].gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic);
        }

        private static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder("Assets/_Project", "Scenes");
        }
    }
}
