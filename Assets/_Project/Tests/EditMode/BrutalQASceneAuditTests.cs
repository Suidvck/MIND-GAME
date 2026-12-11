using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using MindGame.Core;
using MindGame.Editor;
using MindGame.UI;
using MindGame.World;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MindGame.Tests.EditMode
{
    public sealed class BrutalQASceneAuditTests
    {
        private static readonly string[] AllowedPrimitiveMeshNames =
        {
            "Cube",
            "Capsule",
            "Cylinder",
            "Sphere",
            "Plane",
            "Quad"
        };

        private static readonly string[] ForbiddenHotLoopPatterns =
        {
            "GetComponent",
            "FindObject",
            "FindFirstObject",
            "FindObjects",
            "Camera.main",
            "Instantiate(",
            "Resources.Load",
            "$\"",
            "string.Format",
            ".ToString(",
            "new string",
            "new List<",
            "new Dictionary<",
            "new Collider[",
            "new Material(",
            "new GameObject(",
            ".Where(",
            ".Select(",
            ".ToList(",
            ".ToArray("
        };

        private static readonly string[] HotLoopMethodNames =
        {
            "Update",
            "FixedUpdate",
            "LateUpdate",
            "Tick",
            "TickCombat",
            "TickTimers",
            "TickMovement",
            "TickAI",
            "TickCamera",
            "UpdateCombatants",
            "SetEnemyTelegraph"
        };

        [Test]
        public void SceneAudit_ZeroMissingScripts_ZeroNullSerializedRefs_AndBuildSettingsIndex0()
        {
            Scene scene = EditorSceneManager.OpenScene(WorldSceneBuilder.SceneAssetPath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), "Failed to open MindGame.unity");

            List<GameObject> allObjects = CollectAllSceneObjects(scene);
            List<string> missingScriptErrors = new List<string>();
            List<string> nullRefErrors = new List<string>();

            for (int i = 0; i < allObjects.Count; i++)
            {
                GameObject go = allObjects[i];
                int missingCount = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (missingCount > 0)
                {
                    missingScriptErrors.Add($"{GetHierarchyPath(go)} (missingCount={missingCount})");
                }

                MonoBehaviour[] behaviours = go.GetComponents<MonoBehaviour>();
                for (int b = 0; b < behaviours.Length; b++)
                {
                    MonoBehaviour mb = behaviours[b];
                    if (mb == null)
                    {
                        missingScriptErrors.Add($"{GetHierarchyPath(go)} (null MonoBehaviour slot {b})");
                        continue;
                    }

                    string ns = mb.GetType().Namespace;
                    if (string.IsNullOrEmpty(ns) || !ns.StartsWith("MindGame.", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    SerializedObject so = new SerializedObject(mb);
                    SerializedProperty prop = so.GetIterator();
                    while (prop.NextVisible(true))
                    {
                        if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue == null)
                        {
                            nullRefErrors.Add($"{GetHierarchyPath(go)} :: {mb.GetType().Name}.{prop.propertyPath}");
                        }
                    }
                }
            }

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            Assert.IsNotNull(buildScenes, "EditorBuildSettings.scenes is null.");
            Assert.GreaterOrEqual(buildScenes.Length, 1, "EditorBuildSettings.scenes has no entries.");
            Assert.IsTrue(buildScenes[0].enabled, "EditorBuildSettings index 0 must be enabled.");
            Assert.AreEqual(WorldSceneBuilder.SceneAssetPath, buildScenes[0].path, "EditorBuildSettings index 0 must be MindGame.unity.");

            EventSystem es = UnityEngine.Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
            Assert.IsNotNull(es, "EventSystem is missing from MindGame.unity.");
            InputSystemUIInputModule uiModule = es.GetComponent<InputSystemUIInputModule>();
            Assert.IsNotNull(uiModule, "EventSystem is missing InputSystemUIInputModule.");
            Assert.IsNotNull(uiModule.actionsAsset, "InputSystemUIInputModule.actionsAsset is null.");

            Assert.IsEmpty(missingScriptErrors, "Missing scripts found:\n" + string.Join("\n", missingScriptErrors));
            Assert.IsEmpty(nullRefErrors, "Null serialized object references found:\n" + string.Join("\n", nullRefErrors));
        }

        [Test]
        public void ShaderAndMaterialAudit_AllWorldMaterialsUrpLit_AllUiDefault_ZeroMagentaOrStandard()
        {
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { WorldSceneBuilder.MaterialsFolder });
            Assert.Greater(matGuids.Length, 0, "No materials found under Assets/_Project/Materials.");

            List<string> assetShaderErrors = new List<string>();
            for (int i = 0; i < matGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null)
                {
                    assetShaderErrors.Add($"{path}: null material or shader");
                    continue;
                }

                if (!string.Equals(mat.shader.name, WorldSceneBuilder.UrpLitShaderName, StringComparison.Ordinal))
                {
                    assetShaderErrors.Add($"{path}: shader='{mat.shader.name}' (expected '{WorldSceneBuilder.UrpLitShaderName}')");
                }
            }

            Scene scene = EditorSceneManager.OpenScene(WorldSceneBuilder.SceneAssetPath, OpenSceneMode.Single);
            List<GameObject> allObjects = CollectAllSceneObjects(scene);
            List<string> sceneShaderErrors = new List<string>();
            List<string> uiShaderErrors = new List<string>();

            for (int i = 0; i < allObjects.Count; i++)
            {
                GameObject go = allObjects[i];
                Renderer rend = go.GetComponent<Renderer>();
                if (rend != null)
                {
                    Material[] mats = rend.sharedMaterials;
                    if (mats == null || mats.Length == 0)
                    {
                        sceneShaderErrors.Add($"{GetHierarchyPath(go)}: empty sharedMaterials");
                    }
                    else
                    {
                        for (int m = 0; m < mats.Length; m++)
                        {
                            Material mat = mats[m];
                            if (mat == null || mat.shader == null)
                            {
                                sceneShaderErrors.Add($"{GetHierarchyPath(go)}[{m}]: null material or shader");
                                continue;
                            }

                            string shaderName = mat.shader.name;
                            if (!string.Equals(shaderName, WorldSceneBuilder.UrpLitShaderName, StringComparison.Ordinal))
                            {
                                sceneShaderErrors.Add($"{GetHierarchyPath(go)}[{m}]: shader='{shaderName}'");
                            }
                        }
                    }
                }

                Graphic graphic = go.GetComponent<Graphic>();
                if (graphic != null)
                {
                    Material mat = graphic.materialForRendering;
                    if (mat == null || mat.shader == null)
                    {
                        uiShaderErrors.Add($"{GetHierarchyPath(go)}: UI Graphic has null materialForRendering or shader");
                        continue;
                    }

                    string shaderName = mat.shader.name;
                    if (!string.Equals(shaderName, "UI/Default", StringComparison.Ordinal) &&
                        !string.Equals(shaderName, "Sprites/Default", StringComparison.Ordinal))
                    {
                        uiShaderErrors.Add($"{GetHierarchyPath(go)}: UI shader='{shaderName}'");
                    }
                }
            }

            Assert.IsEmpty(assetShaderErrors, "Material asset shader errors:\n" + string.Join("\n", assetShaderErrors));
            Assert.IsEmpty(sceneShaderErrors, "Scene renderer shader errors:\n" + string.Join("\n", sceneShaderErrors));
            Assert.IsEmpty(uiShaderErrors, "Scene UI shader errors:\n" + string.Join("\n", uiShaderErrors));
        }

        [Test]
        public void VisualConstraintAndBudgetAudit_PlaceholderPrimitivesOnly_LegacyFont_NoTMP_WithinBudgets()
        {
            Scene scene = EditorSceneManager.OpenScene(WorldSceneBuilder.SceneAssetPath, OpenSceneMode.Single);
            List<GameObject> allObjects = CollectAllSceneObjects(scene);

            Font legacyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Assert.IsNotNull(legacyFont, "LegacyRuntime.ttf built-in font missing.");

            int totalTriangles = 0;
            int rendererCount = 0;
            int textCount = 0;
            HashSet<Material> uniqueMaterials = new HashSet<Material>();
            List<string> nonPrimitiveMeshes = new List<string>();
            List<string> tmpViolations = new List<string>();
            List<string> fontViolations = new List<string>();

            for (int i = 0; i < allObjects.Count; i++)
            {
                GameObject go = allObjects[i];

                MeshRenderer meshRenderer = go.GetComponent<MeshRenderer>();
                MeshFilter meshFilter = go.GetComponent<MeshFilter>();
                if (meshRenderer != null)
                {
                    rendererCount++;
                    Material[] sharedMats = meshRenderer.sharedMaterials;
                    for (int m = 0; m < sharedMats.Length; m++)
                    {
                        if (sharedMats[m] != null)
                        {
                            uniqueMaterials.Add(sharedMats[m]);
                        }
                    }

                    if (meshFilter == null || meshFilter.sharedMesh == null)
                    {
                        nonPrimitiveMeshes.Add($"{GetHierarchyPath(go)}: MeshRenderer missing MeshFilter/sharedMesh");
                    }
                    else
                    {
                        Mesh mesh = meshFilter.sharedMesh;
                        totalTriangles += mesh.triangles.Length / 3;
                        if (Array.IndexOf(AllowedPrimitiveMeshNames, mesh.name) < 0)
                        {
                            nonPrimitiveMeshes.Add($"{GetHierarchyPath(go)}: non-primitive mesh '{mesh.name}'");
                        }
                    }
                }

                MonoBehaviour[] behaviours = go.GetComponents<MonoBehaviour>();
                for (int b = 0; b < behaviours.Length; b++)
                {
                    MonoBehaviour mb = behaviours[b];
                    if (mb == null)
                    {
                        continue;
                    }

                    string fullName = mb.GetType().FullName ?? string.Empty;
                    if (fullName.StartsWith("TMPro.", StringComparison.Ordinal))
                    {
                        tmpViolations.Add($"{GetHierarchyPath(go)}: {fullName}");
                    }
                }

                Text uiText = go.GetComponent<Text>();
                if (uiText != null)
                {
                    textCount++;
                    if (uiText.font != legacyFont)
                    {
                        fontViolations.Add($"{GetHierarchyPath(go)}: font='{(uiText.font != null ? uiText.font.name : "null")}'");
                    }
                }
            }

            Debug.Log(
                $"[BrutalQASceneAudit] Budget Metrics: triangles={totalTriangles}/15000, renderers={rendererCount}/80, uniqueMaterials={uniqueMaterials.Count}/80, uiTextCount={textCount}");

            Assert.IsEmpty(nonPrimitiveMeshes, "Non-primitive meshes found:\n" + string.Join("\n", nonPrimitiveMeshes));
            Assert.IsEmpty(tmpViolations, "TextMeshPro components found:\n" + string.Join("\n", tmpViolations));
            Assert.IsEmpty(fontViolations, "Invalid UI Text fonts found:\n" + string.Join("\n", fontViolations));
            Assert.LessOrEqual(totalTriangles, 15000, $"Triangle count {totalTriangles} exceeded 15,000 budget.");
            Assert.LessOrEqual(rendererCount, 80, $"Renderer count {rendererCount} exceeded 80 budget.");
            Assert.LessOrEqual(uniqueMaterials.Count, 80, $"Unique material count {uniqueMaterials.Count} exceeded 80 budget.");
        }

        [Test]
        public void StaticCodeAudit_ZeroPerFrameGcAllocations_ZeroLinq_ZeroWarningSuppressions()
        {
            string projectRoot = Directory.GetCurrentDirectory();
            string[] scriptFolders =
            {
                Path.Combine(projectRoot, "Assets/_Project/Scripts/Core"),
                Path.Combine(projectRoot, "Assets/_Project/Scripts/Gameplay"),
                Path.Combine(projectRoot, "Assets/_Project/Scripts/World"),
                Path.Combine(projectRoot, "Assets/_Project/Scripts/UI")
            };

            string[] hotLoopFolders =
            {
                Path.Combine(projectRoot, "Assets/_Project/Scripts/Gameplay"),
                Path.Combine(projectRoot, "Assets/_Project/Scripts/World"),
                Path.Combine(projectRoot, "Assets/_Project/Scripts/UI")
            };

            List<string> violations = new List<string>();
            int checkedHotMethods = 0;

            for (int f = 0; f < scriptFolders.Length; f++)
            {
                string folder = scriptFolders[f];
                if (!Directory.Exists(folder))
                {
                    violations.Add($"Missing script folder: {folder}");
                    continue;
                }

                string[] files = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    string filePath = files[i];
                    string raw = File.ReadAllText(filePath);
                    string stripped = StripComments(raw);

                    if (stripped.Contains("System.Linq", StringComparison.Ordinal))
                    {
                        violations.Add($"{filePath}: forbidden System.Linq usage");
                    }

                    if (raw.Contains("#pragma warning disable", StringComparison.Ordinal) ||
                        raw.Contains("SuppressMessage", StringComparison.Ordinal))
                    {
                        violations.Add($"{filePath}: forbidden warning suppression");
                    }

                    bool isHotFolder = Array.IndexOf(hotLoopFolders, folder) >= 0;
                    if (!isHotFolder)
                    {
                        continue;
                    }

                    for (int m = 0; m < HotLoopMethodNames.Length; m++)
                    {
                        string methodName = HotLoopMethodNames[m];
                        List<string> bodies = ExtractMethodBodies(stripped, methodName);
                        for (int b = 0; b < bodies.Count; b++)
                        {
                            checkedHotMethods++;
                            string body = bodies[b];
                            for (int p = 0; p < ForbiddenHotLoopPatterns.Length; p++)
                            {
                                string pattern = ForbiddenHotLoopPatterns[p];
                                if (body.Contains(pattern, StringComparison.Ordinal))
                                {
                                    violations.Add($"{filePath} :: {methodName}() contains forbidden hot-loop pattern '{pattern}'");
                                }
                            }
                        }
                    }
                }
            }

            Debug.Log($"[BrutalQASceneAudit] Static GC Audit checked {checkedHotMethods} hot-loop methods, violations={violations.Count}");
            Assert.Greater(checkedHotMethods, 0, "Expected at least one Update/FixedUpdate/LateUpdate/Tick method to audit.");
            Assert.IsEmpty(violations, "Static code / GC audit violations:\n" + string.Join("\n", violations));
        }

        [Test]
        public void UiAspectRatioAudit_AllHudPanelsFitInsideCanvasWithoutClippingAcrossAspectRatios()
        {
            Scene scene = EditorSceneManager.OpenScene(WorldSceneBuilder.SceneAssetPath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), "Failed to open MindGame.unity");

            GameObject canvasGo = GameObject.Find(UISceneBuilder.CanvasRootName);
            Assert.IsNotNull(canvasGo, "Cannot find [UI_Canvas] in MindGame.unity");
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            Assert.IsNotNull(scaler, "[UI_Canvas] missing CanvasScaler");

            RectTransform topBar = FindRectTransform(canvasGo.transform, "TopBarPanel");
            RectTransform checkpointPanel = FindRectTransform(canvasGo.transform, "CheckpointActionPanel");
            RectTransform logPanel = FindRectTransform(canvasGo.transform, "MindReadLogPanel");
            RectTransform combatHud = FindRectTransform(canvasGo.transform, "CombatHudRoot");

            Vector2Int[] resolutions =
            {
                new Vector2Int(1920, 1080), // 16:9
                new Vector2Int(1920, 1200), // 16:10
                new Vector2Int(1280, 960),  // 4:3
                new Vector2Int(2560, 1080)  // 21:9
            };

            List<string> failures = new List<string>();
            RectTransform[] panels = { topBar, checkpointPanel, logPanel, combatHud };

            for (int r = 0; r < resolutions.Length; r++)
            {
                Vector2Int res = resolutions[r];
                ComputeLogicalCanvasSize(scaler, res.x, res.y, out float canvasW, out float canvasH);

                Rect topRect = ComputeLogicalPanelRect(topBar, canvasW, canvasH);
                Rect cpRect = ComputeLogicalPanelRect(checkpointPanel, canvasW, canvasH);
                Rect logRect = ComputeLogicalPanelRect(logPanel, canvasW, canvasH);
                Rect combatRect = ComputeLogicalPanelRect(combatHud, canvasW, canvasH);

                for (int p = 0; p < panels.Length; p++)
                {
                    Rect panelRect = ComputeLogicalPanelRect(panels[p], canvasW, canvasH);
                    if (panelRect.xMin < -0.5f ||
                        panelRect.xMax > canvasW + 0.5f ||
                        panelRect.yMin < -0.5f ||
                        panelRect.yMax > canvasH + 0.5f)
                    {
                        failures.Add(
                            $"{res.x}x{res.y} (canvas {canvasW:F1}x{canvasH:F1}): {panels[p].name} clipped! rect=[X:{panelRect.xMin:F1}..{panelRect.xMax:F1}, Y:{panelRect.yMin:F1}..{panelRect.yMax:F1}]");
                    }
                }

                CheckPanelPairOverlap(res, canvasW, canvasH, "TopBarPanel", topRect, "CheckpointActionPanel", cpRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "TopBarPanel", topRect, "MindReadLogPanel", logRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "TopBarPanel", topRect, "CombatHudRoot", combatRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "CheckpointActionPanel", cpRect, "MindReadLogPanel", logRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "CombatHudRoot", combatRect, "MindReadLogPanel", logRect, failures);
            }

            Assert.IsEmpty(failures, "UI Aspect Ratio clipping/overlap failures:\n" + string.Join("\n", failures));
        }

        [Test]
        public void Checkpoint3DShelfAudit_AllShelfItemsInCameraFrustum_AndNotOccludedByUiRaycast()
        {
            Scene scene = EditorSceneManager.OpenScene(WorldSceneBuilder.SceneAssetPath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), "Failed to open MindGame.unity");

            Camera mainCam = Camera.main;
            Assert.IsNotNull(mainCam, "Main Camera not found in MindGame.unity");

            GameObject canvasGo = GameObject.Find(UISceneBuilder.CanvasRootName);
            Assert.IsNotNull(canvasGo, "Cannot find [UI_Canvas] in MindGame.unity");
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            Assert.IsNotNull(scaler, "[UI_Canvas] missing CanvasScaler");

            RectTransform topBar = FindRectTransform(canvasGo.transform, "TopBarPanel");
            RectTransform checkpointPanel = FindRectTransform(canvasGo.transform, "CheckpointActionPanel");
            RectTransform logPanel = FindRectTransform(canvasGo.transform, "MindReadLogPanel");

            CheckpointShelfItem[] shelfItems = UnityEngine.Object.FindObjectsByType<CheckpointShelfItem>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            Assert.AreEqual(3, shelfItems.Length, "Expected 3 CheckpointShelfItem objects in MindGame.unity.");

            ComputeLogicalCanvasSize(scaler, 1920, 1080, out float canvasW, out float canvasH);
            RectTransform[] blockingPanels = { topBar, checkpointPanel, logPanel };

            List<string> failures = new List<string>();
            float prevAspect = mainCam.aspect;
            mainCam.aspect = 1920f / 1080f;

            try
            {
                for (int i = 0; i < shelfItems.Length; i++)
                {
                    CheckpointShelfItem item = shelfItems[i];
                    Vector3 worldPos = item.transform.position;
                    Vector3 vp = mainCam.WorldToViewportPoint(worldPos);
                    Vector2 canvasPt = new Vector2(vp.x * canvasW, vp.y * canvasH);

                    if (vp.z <= 0f || vp.x < 0.01f || vp.x > 0.99f || vp.y < 0.01f || vp.y > 0.99f)
                    {
                        failures.Add(
                            $"{item.name} ({item.ItemType}) at world {worldPos} is OUTSIDE 16:9 camera frustum! viewport=({vp.x:F3}, {vp.y:F3}, z={vp.z:F2}) screen1920=({canvasPt.x:F1}, {canvasPt.y:F1})");
                    }

                    for (int p = 0; p < blockingPanels.Length; p++)
                    {
                        RectTransform panelRt = blockingPanels[p];
                        Image img = panelRt.GetComponent<Image>();
                        bool blocksRaycast = img != null && img.raycastTarget;
                        if (!blocksRaycast)
                        {
                            continue;
                        }

                        Rect panelRect = ComputeLogicalPanelRect(panelRt, canvasW, canvasH);
                        if (panelRect.Contains(canvasPt))
                        {
                            failures.Add(
                                $"{item.name} ({item.ItemType}) at screen1920=({canvasPt.x:F1}, {canvasPt.y:F1}) (viewport=({vp.x:F3}, {vp.y:F3})) is OCCLUDED by raycast-blocking UI panel '{panelRt.name}' rect=[X:{panelRect.xMin:F1}..{panelRect.xMax:F1}, Y:{panelRect.yMin:F1}..{panelRect.yMax:F1}]");
                        }
                    }
                }
            }
            finally
            {
                mainCam.aspect = prevAspect;
                mainCam.ResetAspect();
            }

            Assert.IsEmpty(failures, "Checkpoint 3D Shelf visibility / UI occlusion failures:\n" + string.Join("\n", failures));
        }

        private static List<GameObject> CollectAllSceneObjects(Scene scene)
        {
            List<GameObject> results = new List<GameObject>(320);
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CollectHierarchy(roots[i], results);
            }
            return results;
        }

        private static void CollectHierarchy(GameObject current, List<GameObject> results)
        {
            if (current == null)
            {
                return;
            }

            results.Add(current);
            Transform tr = current.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                CollectHierarchy(tr.GetChild(i).gameObject, results);
            }
        }

        private static string GetHierarchyPath(GameObject go)
        {
            if (go == null)
            {
                return "<null>";
            }

            StringBuilder sb = new StringBuilder(go.name);
            Transform p = go.transform.parent;
            while (p != null)
            {
                sb.Insert(0, p.name + "/");
                p = p.parent;
            }
            return sb.ToString();
        }

        private static RectTransform FindRectTransform(Transform root, string childName)
        {
            Transform found = root.Find(childName);
            Assert.IsNotNull(found, $"Missing UI child '{childName}' under '{root.name}'.");
            RectTransform rt = found.GetComponent<RectTransform>();
            Assert.IsNotNull(rt, $"UI child '{childName}' has no RectTransform.");
            return rt;
        }

        private static void ComputeLogicalCanvasSize(CanvasScaler scaler, int resW, int resH, out float canvasW, out float canvasH)
        {
            if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                canvasW = resW;
                canvasH = resH;
                return;
            }

            float refW = Mathf.Max(1f, scaler.referenceResolution.x);
            float refH = Mathf.Max(1f, scaler.referenceResolution.y);
            float scale;

            switch (scaler.screenMatchMode)
            {
                case CanvasScaler.ScreenMatchMode.Expand:
                    scale = Mathf.Min(resW / refW, resH / refH);
                    break;
                case CanvasScaler.ScreenMatchMode.Shrink:
                    scale = Mathf.Max(resW / refW, resH / refH);
                    break;
                default:
                    float logWidth = Mathf.Log(resW / refW, 2f);
                    float logHeight = Mathf.Log(resH / refH, 2f);
                    float logWeightedAverage = Mathf.Lerp(logWidth, logHeight, scaler.matchWidthOrHeight);
                    scale = Mathf.Pow(2f, logWeightedAverage);
                    break;
            }

            canvasW = resW / scale;
            canvasH = resH / scale;
        }

        private static Rect ComputeLogicalPanelRect(RectTransform rt, float canvasW, float canvasH)
        {
            Vector2 parentSize = new Vector2(canvasW, canvasH);
            float anchorMinX = rt.anchorMin.x * parentSize.x;
            float anchorMaxX = rt.anchorMax.x * parentSize.x;
            float anchorMinY = rt.anchorMin.y * parentSize.y;
            float anchorMaxY = rt.anchorMax.y * parentSize.y;

            float xMin = anchorMinX + rt.offsetMin.x;
            float xMax = anchorMaxX + rt.offsetMax.x;
            float yMin = anchorMinY + rt.offsetMin.y;
            float yMax = anchorMaxY + rt.offsetMax.y;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private static void CheckPanelPairOverlap(
            Vector2Int res,
            float canvasW,
            float canvasH,
            string nameA,
            Rect rectA,
            string nameB,
            Rect rectB,
            List<string> failures)
        {
            const float tolerance = 0.5f;
            bool overlaps = rectA.xMin + tolerance < rectB.xMax &&
                            rectA.xMax - tolerance > rectB.xMin &&
                            rectA.yMin + tolerance < rectB.yMax &&
                            rectA.yMax - tolerance > rectB.yMin;
            if (overlaps)
            {
                failures.Add(
                    $"{res.x}x{res.y} (canvas {canvasW:F1}x{canvasH:F1}): Overlap between {nameA} [X:{rectA.xMin:F1}..{rectA.xMax:F1}, Y:{rectA.yMin:F1}..{rectA.yMax:F1}] and {nameB} [X:{rectB.xMin:F1}..{rectB.xMax:F1}, Y:{rectB.yMin:F1}..{rectB.yMax:F1}]");
            }
        }

        private static string StripComments(string source)
        {
            string noBlock = Regex.Replace(source, @"/\*[\s\S]*?\*/", string.Empty);
            return Regex.Replace(noBlock, @"//.*", string.Empty);
        }

        private static List<string> ExtractMethodBodies(string code, string methodName)
        {
            List<string> bodies = new List<string>();
            Regex sigRegex = new Regex($@"\b(?:private|public|internal|protected)\s+(?:sealed\s+|override\s+|virtual\s+|static\s+)*void\s+{Regex.Escape(methodName)}\s*\([^)]*\)\s*\{{");
            MatchCollection matches = sigRegex.Matches(code);

            for (int m = 0; m < matches.Count; m++)
            {
                int braceStart = matches[m].Index + matches[m].Length - 1;
                int depth = 0;
                int endIdx = -1;
                for (int i = braceStart; i < code.Length; i++)
                {
                    char c = code[i];
                    if (c == '{')
                    {
                        depth++;
                    }
                    else if (c == '}')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            endIdx = i;
                            break;
                        }
                    }
                }

                if (endIdx > braceStart)
                {
                    bodies.Add(code.Substring(braceStart + 1, endIdx - braceStart - 1));
                }
            }

            return bodies;
        }
    }
}
