using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    /// <summary>
    /// Installs the Stylized Painterly 3D / Hand-Painted Watercolor / Black Ink Outlines / Storybook Illustration
    /// lighting, post-processing volume, procedural paper & brush textures, and URP FullScreenPassRendererFeature.
    /// Does not modify gameplay logic, colliders, UI, audio, or camera transforms.
    /// </summary>
    public static class StorybookPainterlySetup
    {
        private const string StyleFolder = "Assets/_Project/Art/Style";
        private const string SettingsFolder = "Assets/_Project/Settings";
        private const string PaperTexPath = StyleFolder + "/T_Paper_Grain.png";
        private const string BrushTexPath = StyleFolder + "/T_Brush_Strokes.png";
        private const string PostMatPath = "Assets/_Project/Materials/Mat_PainterlyStorybook.mat";
        private const string SkyboxMatPath = "Assets/_Project/Materials/Mat_StorybookSkybox.mat";
        private const string VolumeProfilePath = SettingsFolder + "/StorybookVolumeProfile.asset";
        private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string MobileRendererPath = "Assets/Settings/Mobile_Renderer.asset";
        private const string WorldScenePath = "Assets/_Project/Scenes/LondonSpyWorldV3.unity";
        private const string GameScenePath = "Assets/_Project/Scenes/MindGame.unity";
        private const string FeatureName = "PainterlyStorybookFeature";
        private const string ShaderName = "MindGame/PainterlyStorybookPostProcess";
        private const string SkyboxShaderName = "MindGame/StorybookGoldenSkybox";

        [MenuItem("MindGame/Apply Storybook Painterly Lighting & Ink Style")]
        public static void ApplyAll()
        {
            EnsureFolder("Assets/_Project/Art", "Style");
            EnsureFolder("Assets/_Project", "Settings");

            GeneratePaperGrainTexture(PaperTexPath, 512);
            GenerateBrushStrokeTexture(BrushTexPath, 512);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureTextureImport(PaperTexPath, false);
            ConfigureTextureImport(BrushTexPath, false);

            Material postMat = CreateOrUpdatePostMaterial();
            Material skyboxMat = CreateOrUpdateSkyboxMaterial();
            VolumeProfile profile = CreateOrUpdateVolumeProfile();

            AttachFullScreenFeature(PcRendererPath, postMat);
            if (File.Exists(Path.Combine(Directory.GetCurrentDirectory(), MobileRendererPath)))
            {
                AttachFullScreenFeature(MobileRendererPath, postMat);
            }

            ApplyToWorldScene(profile, skyboxMat);
            ApplyToGameScene(profile, skyboxMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[StorybookPainterlySetup] Applied Storybook Painterly 3D lighting, Watercolor & Ink shader feature, paper/brush textures, and VolumeProfile.");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void GeneratePaperGrainTexture(string assetPath, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    // Seamless cold-press watercolor paper tooth using periodic harmonics + fine fiber noise
                    float n1 = TileableNoise(u, v, 8f, 11.3f);
                    float n2 = TileableNoise(u, v, 18f, 27.9f) * 0.55f;
                    float n3 = TileableNoise(u, v, 42f, 53.1f) * 0.30f;
                    float fiberH = Mathf.Sin((v * 24f + n1 * 1.4f) * Mathf.PI * 2f) * 0.04f;
                    float fiberV = Mathf.Sin((u * 21f + n2 * 1.2f) * Mathf.PI * 2f) * 0.03f;
                    float tooth = 0.5f + ((n1 + n2 + n3) / 1.85f - 0.5f) * 0.72f + fiberH + fiberV;
                    tooth = Mathf.Clamp01(tooth);
                    pixels[y * size + x] = new Color(tooth, tooth, tooth, 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), assetPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void GenerateBrushStrokeTexture(string assetPath, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    // Diagonal painterly brush flow (R/G = wobble vector, B = visible bristle streak)
                    float diagA = (u + v) * 0.7071f;
                    float diagB = (u - v) * 0.7071f;

                    float flowX = TileableNoise(u, v, 7f, 5.7f);
                    float flowY = TileableNoise(u, v, 9f, 19.3f);

                    float streak1 = TileableNoise(diagA * 0.45f, diagB * 2.4f, 6f, 3.1f);
                    float streak2 = TileableNoise(diagA * 0.8f, diagB * 4.5f, 9f, 41.2f) * 0.55f;
                    float bristle = Mathf.Clamp01(0.5f + ((streak1 + streak2) / 1.55f - 0.5f) * 0.88f);

                    pixels[y * size + x] = new Color(flowX, flowY, bristle, 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), assetPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        // Seamless periodic pseudo-noise on [0,1) x [0,1) using sin/cos lattices (zero seams, fast, deterministic)
        private static float TileableNoise(float u, float v, float freq, float seed)
        {
            float a = u * Mathf.PI * 2f * freq;
            float b = v * Mathf.PI * 2f * freq;
            float val = 0f;
            val += Mathf.Sin(a + seed) * Mathf.Cos(b * 1.0f - seed * 0.7f);
            val += 0.55f * Mathf.Sin(a * 2.0f - b + seed * 1.3f);
            val += 0.35f * Mathf.Cos(a + b * 2.0f + seed * 2.1f);
            val += 0.25f * Mathf.Sin(a * 3.0f + b * 2.0f - seed * 0.4f);
            return Mathf.Clamp01(0.5f + val * 0.24f);
        }

        private static void ConfigureTextureImport(string path, bool sRGB)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.sRGBTexture = sRGB;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
        }

        private static Material CreateOrUpdatePostMaterial()
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException("Shader not found: " + ShaderName);

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(PostMatPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Mat_PainterlyStorybook" };
                AssetDatabase.CreateAsset(mat, PostMatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_InkColor", new Color(0.10f, 0.08f, 0.11f, 1.0f));
            mat.SetFloat("_InkStrength", 0.65f);
            mat.SetFloat("_InkThickness", 1.0f);
            mat.SetFloat("_DepthThreshold", 0.032f);
            mat.SetFloat("_NormalThreshold", 0.48f);
            mat.SetFloat("_InkFadeDistance", 85.0f);

            mat.SetColor("_PigmentWarm", new Color(1.00f, 0.92f, 0.78f, 1.0f));
            mat.SetColor("_PigmentCool", new Color(0.60f, 0.66f, 0.84f, 1.0f));
            mat.SetFloat("_PigmentStrength", 0.16f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateSkyboxMaterial()
        {
            Shader shader = Shader.Find(SkyboxShaderName);
            if (shader == null) throw new InvalidOperationException("Skybox shader not found: " + SkyboxShaderName);

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Mat_StorybookSkybox" };
                AssetDatabase.CreateAsset(mat, SkyboxMatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_ZenithColor", new Color(0.22f, 0.36f, 0.64f, 1.0f));
            mat.SetColor("_MidSkyColor", new Color(0.58f, 0.52f, 0.68f, 1.0f));
            mat.SetColor("_HorizonColor", new Color(1.00f, 0.74f, 0.48f, 1.0f));
            mat.SetColor("_GroundColor", new Color(0.30f, 0.27f, 0.35f, 1.0f));
            mat.SetColor("_SunColor", new Color(1.00f, 0.96f, 0.84f, 1.0f));
            mat.SetColor("_SunHaloColor", new Color(1.00f, 0.72f, 0.40f, 1.0f));
            mat.SetFloat("_SunSize", 0.042f);
            mat.SetFloat("_SunGlow", 0.85f);
            mat.SetColor("_CloudColor", new Color(1.00f, 0.88f, 0.76f, 1.0f));
            mat.SetColor("_CloudShadowColor", new Color(0.56f, 0.52f, 0.66f, 1.0f));
            mat.SetFloat("_CloudCoverage", 0.48f);
            mat.SetFloat("_CloudSpeed", 0.004f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static VolumeProfile CreateOrUpdateVolumeProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            // Remove old components to rebuild cleanly with exact storybook tuning.
            for (int i = profile.components.Count - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(profile.components[i], true);
            }
            profile.components.Clear();

            Tonemapping tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.24f);
            bloom.scatter.Override(0.78f);
            bloom.tint.Override(new Color(1.0f, 0.93f, 0.82f, 1f));

            ColorAdjustments ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.10f);
            ca.contrast.Override(6f);
            ca.saturation.Override(14f);
            ca.colorFilter.Override(new Color(1.0f, 0.98f, 0.94f, 1f));

            SplitToning st = profile.Add<SplitToning>(true);
            st.shadows.Override(new Color(0.42f, 0.48f, 0.64f, 1f));
            st.highlights.Override(new Color(1.0f, 0.91f, 0.76f, 1f));
            st.balance.Override(10f);

            Vignette vig = profile.Add<Vignette>(true);
            vig.color.Override(new Color(0.16f, 0.12f, 0.18f, 1f));
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.58f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static void AttachFullScreenFeature(string rendererPath, Material postMat)
        {
            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null) throw new InvalidOperationException("Renderer data not found: " + rendererPath);

            FullScreenPassRendererFeature feature = null;
            for (int i = 0; i < renderer.rendererFeatures.Count; i++)
            {
                if (renderer.rendererFeatures[i] is FullScreenPassRendererFeature existing && existing.name == FeatureName)
                {
                    feature = existing;
                    break;
                }
            }

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = FeatureName;
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
                SerializedObject so = new SerializedObject(renderer);
                SerializedProperty mapProp = so.FindProperty("m_RendererFeatureMap");
                if (mapProp != null)
                {
                    mapProp.arraySize = renderer.rendererFeatures.Count;
                    for (int i = 0; i < renderer.rendererFeatures.Count; i++)
                    {
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[i], out _, out long localId);
                        mapProp.GetArrayElementAtIndex(i).longValue = localId;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.Color | ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
            feature.passMaterial = postMat;
            feature.passIndex = 0;
            feature.bindDepthStencilAttachment = false;
            feature.SetActive(true);

            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(renderer);
            Debug.Log("[StorybookPainterlySetup] Configured " + FeatureName + " on " + rendererPath);
        }

        private static void ApplyToWorldScene(VolumeProfile profile, Material skyboxMat)
        {
            Scene scene = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Cannot open " + WorldScenePath);

            ApplyStorybookRenderSettings(skyboxMat);

            GameObject root = GameObject.Find("LondonSpyWorld_V3_Root");
            if (root == null) throw new InvalidOperationException("LondonSpyWorld_V3_Root not found.");

            Transform keyTf = root.transform.Find("London_Overcast_Key");
            if (keyTf != null)
            {
                keyTf.rotation = Quaternion.Euler(26f, -38f, 0f);
                Light key = keyTf.GetComponent<Light>();
                if (key != null)
                {
                    key.color = new Color(1.00f, 0.87f, 0.66f, 1f);
                    key.intensity = 1.65f;
                    key.shadows = LightShadows.Soft;
                    key.shadowStrength = 0.58f;
                    RenderSettings.sun = key;
                }
            }

            UpsertPointLight(root.transform, "London_Warm_Street_Fill", new Vector3(1f, 6.0f, -4f), new Color(1.00f, 0.72f, 0.36f, 1f), 16f, 24f);
            UpsertPointLight(root.transform, "London_Alley_Exit_Fill", new Vector3(22.5f, 4.8f, 2.8f), new Color(1.00f, 0.70f, 0.38f, 1f), 13f, 18f);
            UpsertPointLight(root.transform, "London_Sky_Bounce_Fill", new Vector3(-6f, 11f, 8f), new Color(0.52f, 0.70f, 0.96f, 1f), 10f, 38f);

            UpsertGlobalVolume(root.transform, "Global_Storybook_Volume", profile, 10f);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Failed to save " + WorldScenePath);
            Debug.Log("[StorybookPainterlySetup] Saved Storybook lighting, skybox & volume in " + WorldScenePath);
        }

        private static void ApplyToGameScene(VolumeProfile profile, Material skyboxMat)
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Cannot open " + GameScenePath);

            ApplyStorybookRenderSettings(skyboxMat);

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.Skybox;
                UniversalAdditionalCameraData camData = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (camData == null) camData = mainCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
                camData.requiresDepthOption = CameraOverrideOption.On;
                camData.requiresColorOption = CameraOverrideOption.Off;
                EditorUtility.SetDirty(mainCam);
                EditorUtility.SetDirty(camData);
                Debug.Log("[StorybookPainterlySetup] Set Skybox clearFlags + Post-Processing + DepthTexture on Main Camera in MindGame.unity");
            }
            else
            {
                Debug.LogWarning("[StorybookPainterlySetup] Main Camera not found in MindGame.unity");
            }

            // Ensure there is also a fallback volume in MindGame.unity so the first frame matches.
            UpsertGlobalVolume(null, "Global_Storybook_Volume", profile, 1f);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Failed to save " + GameScenePath);
            Debug.Log("[StorybookPainterlySetup] Saved skybox, camera post-processing & fallback volume in " + GameScenePath);
        }

        private static void ApplyStorybookRenderSettings(Material skyboxMat)
        {
            RenderSettings.skybox = skyboxMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.62f, 0.86f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.86f, 0.69f, 0.56f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.27f, 0.36f, 1f);
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.82f, 0.71f, 0.66f, 1f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0042f;
            DynamicGI.UpdateEnvironment();
        }

        private static void UpsertPointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            Transform tf = parent.Find(name);
            GameObject go;
            if (tf == null)
            {
                go = new GameObject(name);
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = tf.gameObject;
            }

            go.transform.localPosition = localPos;
            Light l = go.GetComponent<Light>();
            if (l == null) l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void UpsertGlobalVolume(Transform parent, string name, VolumeProfile profile, float priority)
        {
            GameObject go = parent != null ? (parent.Find(name) != null ? parent.Find(name).gameObject : null) : GameObject.Find(name);
            if (go == null)
            {
                go = new GameObject(name);
                if (parent != null) go.transform.SetParent(parent, false);
            }

            Volume vol = go.GetComponent<Volume>();
            if (vol == null) vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = priority;
            vol.weight = 1f;
            vol.sharedProfile = profile;
        }
    }
}
