using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using MindGame.Core;
using MindGame.Editor;
using MindGame.Gameplay;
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
            "TickInteraction",
            "UpdateTownProximityAndPrompt",
            "ProcessAlleyCombatInput",
            "ProcessOrbitInput",
            "TickPatrol",
            "TickScanning",
            "SyncVisualState",
            "UpdateDiegeticState",
            "UpdateVisionConeGeometry",
            "ApplyCrouchPose",
            "UpdateCombatants",
            "SetEnemyTelegraph",
            "IsPointInVisionCone",
            "IsPointInBehindStealthArc",
            "ConstrainAndResolveCollisions",
            "ClampToWorldBounds",
            "TickSession",
            "TickEscortSession",
            "TickEscortWalk",
            "MoveEscortWithObstacles",
            "TickPostPluckScrutiny",
            "TickStareSuspicion",
            "TickSuspicionDecay",
            "PublishEscortSnapshot",
            "PublishScrutinySnapshot",
            "AddContinuousSuspicion",
            "UpdateDeadDropProximityAndPrompt",
            "HandleEscortStatusChanged",
            "HandleScrutinyUpdated"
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

            PlaceholderAudioService audioService = UnityEngine.Object.FindFirstObjectByType<PlaceholderAudioService>(FindObjectsInactive.Include);
            Assert.IsNotNull(audioService, "PlaceholderAudioService is missing from MindGame.unity.");

            TownInteractionController interactionController = UnityEngine.Object.FindFirstObjectByType<TownInteractionController>(FindObjectsInactive.Include);
            Assert.IsNotNull(interactionController, "TownInteractionController is missing from MindGame.unity.");
            SerializedObject interactionSo = new SerializedObject(interactionController);
            SerializedProperty dialogueHotkeysProp = interactionSo.FindProperty("enableDialogueHotkeys");
            Assert.IsNotNull(dialogueHotkeysProp, "TownInteractionController.enableDialogueHotkeys property not found.");
            Assert.IsFalse(dialogueHotkeysProp.boolValue, "TownInteractionController.enableDialogueHotkeys must be false so DialogueInteractionView holds exclusive hotkey ownership.");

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
        public void VisualConstraintAndBudgetAudit_PlaceholderPrimitivesOnly_UrpLighting_LegacyFont_NoTMP_WithinBudgets()
        {
            Scene scene = EditorSceneManager.OpenScene(WorldSceneBuilder.SceneAssetPath, OpenSceneMode.Single);
            List<GameObject> allObjects = CollectAllSceneObjects(scene);

            Font legacyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Assert.IsNotNull(legacyFont, "LegacyRuntime.ttf built-in font missing.");

            int totalTriangles = 0;
            int rendererCount = 0;
            int textCount = 0;
            int activeDirectionalShadowCasters = 0;
            int activeOtherShadowCasters = 0;
            HashSet<Material> uniqueMaterials = new HashSet<Material>();
            List<string> nonPrimitiveMeshes = new List<string>();
            List<string> tmpViolations = new List<string>();
            List<string> fontViolations = new List<string>();

            for (int i = 0; i < allObjects.Count; i++)
            {
                GameObject go = allObjects[i];

                Light light = go.GetComponent<Light>();
                if (light != null && light.enabled && light.shadows != LightShadows.None)
                {
                    if (light.type == LightType.Directional)
                    {
                        activeDirectionalShadowCasters++;
                    }
                    else
                    {
                        activeOtherShadowCasters++;
                    }
                }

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
                $"[BrutalQASceneAudit] Budget Metrics: triangles={totalTriangles}/{WorldSceneBuilder.MaxTriangleBudget}, " +
                $"renderers={rendererCount}/{WorldSceneBuilder.MaxRendererBudget}, " +
                $"uniqueMaterials={uniqueMaterials.Count}/{WorldSceneBuilder.MaxUniqueMaterialBudget}, " +
                $"dirShadows={activeDirectionalShadowCasters}, otherShadows={activeOtherShadowCasters}, uiTextCount={textCount}");

            Assert.IsEmpty(nonPrimitiveMeshes, "Non-primitive meshes found:\n" + string.Join("\n", nonPrimitiveMeshes));
            Assert.IsEmpty(tmpViolations, "TextMeshPro components found:\n" + string.Join("\n", tmpViolations));
            Assert.IsEmpty(fontViolations, "Invalid UI Text fonts found:\n" + string.Join("\n", fontViolations));
            Assert.Greater(textCount, 0, "Expected LegacyRuntime.ttf UI Text elements in MindGame.unity.");
            Assert.LessOrEqual(totalTriangles, WorldSceneBuilder.MaxTriangleBudget, $"Triangle count {totalTriangles} exceeded {WorldSceneBuilder.MaxTriangleBudget} budget.");
            Assert.LessOrEqual(rendererCount, WorldSceneBuilder.MaxRendererBudget, $"Renderer count {rendererCount} exceeded {WorldSceneBuilder.MaxRendererBudget} budget.");
            Assert.LessOrEqual(uniqueMaterials.Count, WorldSceneBuilder.MaxUniqueMaterialBudget, $"Unique material count {uniqueMaterials.Count} exceeded {WorldSceneBuilder.MaxUniqueMaterialBudget} budget.");
            Assert.AreEqual(1, activeDirectionalShadowCasters, "Scene must have strictly 1 active directional shadow caster.");
            Assert.AreEqual(0, activeOtherShadowCasters, "Scene must have 0 non-directional shadow casters.");
        }

        [Test]
        public void TownDistrictTopologyAudit_ThreeSimultaneousNpcs_ThreeReachableProps_DoorPlayerCamera()
        {
            Scene scene = EditorSceneManager.OpenScene(WorldSceneBuilder.SceneAssetPath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), "Failed to open MindGame.unity");

            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<TownMissionSessionController>(FindObjectsInactive.Include), "TownMissionSessionController missing.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<TownInteractionController>(FindObjectsInactive.Include), "TownInteractionController missing.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<StealthExtractionController>(FindObjectsInactive.Include), "StealthExtractionController missing.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<BackroomCombatController>(FindObjectsInactive.Include), "BackroomCombatController missing.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<TownLightingController>(FindObjectsInactive.Include), "TownLightingController missing.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<CombatVisualRig>(FindObjectsInactive.Include), "CombatVisualRig missing.");

            LockableDoorController door = UnityEngine.Object.FindFirstObjectByType<LockableDoorController>(FindObjectsInactive.Include);
            Assert.IsNotNull(door, "LockableDoorController missing.");
            Assert.LessOrEqual(Vector3.Distance(door.transform.position, new Vector3(13.0f, 0f, 0f)), 0.15f, "LockableDoorController must sit at east gate X=13, Z=0.");

            TownPlayerController player = UnityEngine.Object.FindFirstObjectByType<TownPlayerController>(FindObjectsInactive.Include);
            Assert.IsNotNull(player, "TownPlayerController missing.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<PlayerVisualRig>(FindObjectsInactive.Include), "PlayerVisualRig missing.");

            Camera mainCam = Camera.main;
            Assert.IsNotNull(mainCam, "Main Camera missing.");
            TownCameraController townCamera = mainCam.GetComponent<TownCameraController>();
            Assert.IsNotNull(townCamera, "TownCameraController missing on Main Camera.");

            // Verify TownDistrictConfig.asset profiles
            NpcQueueConfigSO townConfig = AssetDatabase.LoadAssetAtPath<NpcQueueConfigSO>(PrototypeAssetGenerator.TownDistrictConfigAssetPath);
            Assert.IsNotNull(townConfig, $"Missing {PrototypeAssetGenerator.TownDistrictConfigAssetPath}");
            Assert.AreEqual(6, townConfig.npcProfiles.Count, "TownDistrictConfig.asset must configure all 6 simultaneous residents.");
            Assert.AreEqual("npc_civilian_ivan", townConfig.npcProfiles[0].ProfileData.npcId);
            Assert.AreEqual("npc_civilian_nadia", townConfig.npcProfiles[1].ProfileData.npcId);
            Assert.AreEqual("npc_spy_viktor", townConfig.npcProfiles[2].ProfileData.npcId);
            Assert.AreEqual("npc_civilian_boris", townConfig.npcProfiles[3].ProfileData.npcId);
            Assert.AreEqual("npc_civilian_elena", townConfig.npcProfiles[4].ProfileData.npcId);
            Assert.AreEqual("npc_civilian_dmitri", townConfig.npcProfiles[5].ProfileData.npcId);
            Assert.GreaterOrEqual(townConfig.npcVisionRange, 10f, "Town vision range must meet the v3 minimum.");
            Assert.GreaterOrEqual(townConfig.npcVisionHalfAngleDeg, 65f, "Town vision half-angle must meet the v3 minimum.");
            Assert.Greater(townConfig.suspicionDecayDelaySeconds, 0f, "Suspicion decay delay must be positive.");
            Assert.Greater(townConfig.suspicionDecayRatePerSecond, 0f, "Suspicion decay rate must be positive.");

            ChapterCatalogSO chapterCatalog = AssetDatabase.LoadAssetAtPath<ChapterCatalogSO>("Assets/_Project/Data/Config/ChapterCatalog.asset");
            Assert.IsNotNull(chapterCatalog, "ChapterCatalog.asset missing.");
            Assert.AreEqual(3, chapterCatalog.chapters.Count, "ChapterCatalog must contain all 3 chapter entries.");
            Assert.IsFalse(chapterCatalog.chapters[0].isLocked, "Chapter 1 must be unlocked.");
            Assert.IsFalse(chapterCatalog.chapters[1].isLocked, "Chapter 2 must be unlocked.");
            Assert.IsTrue(chapterCatalog.chapters[2].isLocked, "Chapter 3 must remain locked.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<CutsceneDirectorController>(FindObjectsInactive.Include), "CutsceneDirectorController missing.");

            // Verify all 6 simultaneous TownNpcAgents + TownNpcVisualRigs at GDD spawn coordinates
            TownNpcAgent[] npcs = UnityEngine.Object.FindObjectsByType<TownNpcAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(6, npcs.Length, "Expected strictly 6 TownNpcAgent instances in MindGame.unity.");

            Dictionary<string, Vector3> expectedNpcSpawns = new Dictionary<string, Vector3>(6)
            {
                { "NPC_Ivan", new Vector3(-7.2f, 0f, 1.2f) },
                { "NPC_Nadia", new Vector3(1.8f, 0f, 8.2f) },
                { "NPC_Viktor", new Vector3(5.8f, 0f, 0.5f) },
                { "NPC_Boris", new Vector3(4.5f, 0f, -8.5f) },
                { "NPC_Elena", new Vector3(8.6f, 0f, 7.4f) },
                { "NPC_Dmitri", new Vector3(-4.8f, 0f, -7.8f) }
            };

            HashSet<string> foundNpcNames = new HashSet<string>();
            for (int i = 0; i < npcs.Length; i++)
            {
                TownNpcAgent npc = npcs[i];
                Assert.IsNotNull(npc.GetComponent<TownNpcVisualRig>(), $"{npc.name} missing TownNpcVisualRig.");
                Assert.IsTrue(expectedNpcSpawns.TryGetValue(npc.name, out Vector3 expectedPos), $"Unexpected NPC GameObject name '{npc.name}'.");
                Assert.LessOrEqual(Vector3.Distance(npc.transform.position, expectedPos), 0.15f, $"{npc.name} spawn {npc.transform.position} drifted from {expectedPos}.");
                foundNpcNames.Add(npc.name);
            }
            Assert.AreEqual(6, foundNpcNames.Count, "Duplicate or missing TownNpcAgent names.");

            // Verify 3 reachable TownPropInteractables (Coffee, Newspaper, Cigarette)
            TownPropInteractable[] props = UnityEngine.Object.FindObjectsByType<TownPropInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(3, props.Length, "Expected strictly 3 TownPropInteractable instances in MindGame.unity.");

            TownPropInteractable coffee = null;
            TownPropInteractable newspaper = null;
            TownPropInteractable cigarette = null;

            for (int i = 0; i < props.Length; i++)
            {
                TownPropInteractable prop = props[i];
                switch (prop.ItemType)
                {
                    case ShelfItemType.Coffee:
                        coffee = prop;
                        Assert.LessOrEqual(Vector3.Distance(prop.WorldPosition, new Vector3(-10.0f, 1.18f, 0.5f)), 0.25f, "Coffee prop misplaced.");
                        break;
                    case ShelfItemType.Newspaper:
                        newspaper = prop;
                        Assert.LessOrEqual(Vector3.Distance(prop.WorldPosition, new Vector3(0.0f, 1.14f, 10.4f)), 0.25f, "Newspaper prop misplaced.");
                        break;
                    case ShelfItemType.Cigarette:
                        cigarette = prop;
                        Assert.LessOrEqual(Vector3.Distance(prop.WorldPosition, new Vector3(-8.3f, 1.15f, -9.8f)), 0.25f, "Cigarette prop misplaced.");
                        break;
                    default:
                        Assert.Fail($"Unexpected prop ItemType {prop.ItemType} on {prop.name}");
                        break;
                }
            }

            Assert.IsNotNull(coffee, "Missing Coffee TownPropInteractable.");
            Assert.IsNotNull(newspaper, "Missing Newspaper TownPropInteractable.");
            Assert.IsNotNull(cigarette, "Missing Cigarette TownPropInteractable.");

            // Verify physical player reachability to all 3 props without collision exclusion pushing out of interactRange
            Vector3 originalPos = player.transform.position;
            Quaternion originalRot = player.transform.rotation;
            float interactRange = townConfig.interactRange > 0f ? townConfig.interactRange : 2.6f;

            try
            {
                AssertPropReachable(player, new Vector3(-9.2f, 0f, 0.5f), coffee, interactRange);
                AssertPropReachable(player, new Vector3(0.0f, 0f, 9.5f), newspaper, interactRange);
                AssertPropReachable(player, new Vector3(-7.5f, 0f, -9.8f), cigarette, interactRange);
            }
            finally
            {
                player.transform.SetPositionAndRotation(originalPos, originalRot);
            }
        }

        [Test]
        public void UltraMinimalUiAudit_DefaultCoverageStrictlyUnder10Percent_OverlaysInactive_ZeroClippingOrOverlapAcrossAspectRatios()
        {
            Scene scene = EditorSceneManager.OpenScene(WorldSceneBuilder.SceneAssetPath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), "Failed to open MindGame.unity");

            GameObject canvasGo = GameObject.Find(UISceneBuilder.CanvasRootName);
            Assert.IsNotNull(canvasGo, "Cannot find [UI_Canvas] in MindGame.unity");

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            Assert.IsNotNull(scaler, "[UI_Canvas] missing CanvasScaler");
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
            Assert.AreEqual(new Vector2(1920f, 1080f), scaler.referenceResolution);
            Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, scaler.screenMatchMode);

            MinimalTownHudController minimalHud = canvasGo.GetComponent<MinimalTownHudController>();
            DialogueInteractionView dialogueView = canvasGo.GetComponent<DialogueInteractionView>();
            IntelNotesOverlayView intelNotesView = canvasGo.GetComponent<IntelNotesOverlayView>();
            CombatHUDView combatHud = canvasGo.GetComponent<CombatHUDView>();
            EndStateOverlayView endOverlay = canvasGo.GetComponent<EndStateOverlayView>();
            MainMenuView mainMenu = canvasGo.GetComponent<MainMenuView>();
            ChapterSelectView chapterSelect = canvasGo.GetComponent<ChapterSelectView>();
            IntroCutsceneView introCutscene = canvasGo.GetComponent<IntroCutsceneView>();

            Assert.IsNotNull(mainMenu, "MainMenuView missing on [UI_Canvas].");
            Assert.IsNotNull(chapterSelect, "ChapterSelectView missing on [UI_Canvas].");
            Assert.IsNotNull(introCutscene, "IntroCutsceneView missing on [UI_Canvas].");
            Assert.IsNotNull(minimalHud, "MinimalTownHudController missing on [UI_Canvas]");
            Assert.IsNotNull(dialogueView, "DialogueInteractionView missing on [UI_Canvas]");
            Assert.IsNotNull(intelNotesView, "IntelNotesOverlayView missing on [UI_Canvas]");
            Assert.IsNotNull(combatHud, "CombatHUDView missing on [UI_Canvas]");
            Assert.IsNotNull(endOverlay, "EndStateOverlayView missing on [UI_Canvas]");

            // Default TownExploration visibility gate
            Assert.IsNotNull(minimalHud.MissionBriefRoot);
            Assert.IsTrue(minimalHud.MissionBriefRoot.activeSelf, "MissionBriefBar must be active by default.");
            Assert.IsFalse(minimalHud.IsHeldPropVisible, "HeldPropChip must be inactive by default.");
            Assert.IsFalse(minimalHud.IsWorldPromptVisible, "WorldPromptPill must be inactive by default.");
            Assert.IsFalse(minimalHud.IsWhisperVisible, "WhisperSubtitleBar must be inactive by default.");
            Assert.IsFalse(dialogueView.IsDialogueVisible, "DialogueInteractionView must be inactive by default.");
            Assert.IsFalse(intelNotesView.IsOverlayVisible, "IntelNotesOverlayView must be inactive by default.");
            Assert.IsFalse(combatHud.IsCombatHudVisible, "CombatHUDView must be inactive by default.");
            Assert.IsFalse(endOverlay.IsOverlayVisible, "EndStateOverlayView must be inactive by default.");
            Assert.IsFalse(mainMenu.Root.activeSelf, "MainMenuView must be hidden during TownExploration.");
            Assert.IsFalse(chapterSelect.Root.activeSelf, "ChapterSelectView must be hidden during TownExploration.");
            Assert.IsFalse(introCutscene.Root.activeSelf, "IntroCutsceneView must be hidden during TownExploration.");

            // Strictly < 10% active visible UI area on 1920x1080
            RectTransform canvasRt = canvasGo.GetComponent<RectTransform>();
            float activeArea = 0f;
            for (int i = 0; i < canvasRt.childCount; i++)
            {
                Transform child = canvasRt.GetChild(i);
                if (child == null || !child.gameObject.activeSelf)
                {
                    continue;
                }

                RectTransform childRt = child.GetComponent<RectTransform>();
                if (childRt == null)
                {
                    continue;
                }

                Rect r = ComputeLogicalPanelRect(childRt, 1920f, 1080f);
                float xMin = Mathf.Clamp(r.xMin, 0f, 1920f);
                float xMax = Mathf.Clamp(r.xMax, 0f, 1920f);
                float yMin = Mathf.Clamp(r.yMin, 0f, 1080f);
                float yMax = Mathf.Clamp(r.yMax, 0f, 1080f);
                if (xMax > xMin && yMax > yMin)
                {
                    activeArea += (xMax - xMin) * (yMax - yMin);
                }
            }

            float coverageFraction = activeArea / (1920f * 1080f);
            Debug.Log($"[BrutalQASceneAudit] Ultra-Minimal UI Coverage: {coverageFraction * 100f:F2}% (< 10%)");
            Assert.Less(coverageFraction, 0.10f, $"Default UI coverage {coverageFraction * 100f:F2}% must be strictly < 10%.");

            // Resolve all top-level & combat sub-panel RectTransforms
            RectTransform missionBrief = FindRectTransform(canvasGo.transform, "MissionBriefBar");
            RectTransform heldPropChip = FindRectTransform(canvasGo.transform, "HeldPropChip");
            RectTransform worldPromptPill = FindRectTransform(canvasGo.transform, "WorldPromptPill");
            RectTransform whisperBar = FindRectTransform(canvasGo.transform, "WhisperSubtitleBar");
            RectTransform dialogueRoot = FindRectTransform(canvasGo.transform, "DialogueInteractionRoot");
            RectTransform intelOverlayRoot = FindRectTransform(canvasGo.transform, "IntelNotesOverlayRoot");
            RectTransform intelCard = FindRectTransform(intelOverlayRoot, "IntelNotesCard");
            RectTransform combatRoot = FindRectTransform(canvasGo.transform, "CombatHudRoot");
            RectTransform endOverlayRoot = FindRectTransform(canvasGo.transform, "EndStateOverlayRoot");
            RectTransform endCard = FindRectTransform(endOverlayRoot, "EndStateCard");

            RectTransform playerHpBox = FindRectTransform(combatRoot, "PlayerHpBox");
            RectTransform enemyHpBox = FindRectTransform(combatRoot, "EnemyHpBox");
            RectTransform buffBadge = FindRectTransform(combatRoot, "MindReadBuffBadge");
            RectTransform telegraphBanner = FindRectTransform(combatRoot, "TelegraphBanner");
            RectTransform combatEventBanner = FindRectTransform(combatRoot, "CombatEventBanner");
            RectTransform combatControlsBar = FindRectTransform(combatRoot, "CombatControlsBar");

            Vector2Int[] resolutions =
            {
                new Vector2Int(1920, 1080),
                new Vector2Int(1920, 1200),
                new Vector2Int(1280, 960),
                new Vector2Int(2560, 1080)
            };

            List<string> failures = new List<string>();
            RectTransform[] topPanels = { missionBrief, heldPropChip, worldPromptPill, whisperBar, dialogueRoot, intelCard, combatRoot, endCard };
            string[] topNames = { "MissionBriefBar", "HeldPropChip", "WorldPromptPill", "WhisperSubtitleBar", "DialogueInteractionRoot", "IntelNotesCard", "CombatHudRoot", "EndStateCard" };

            for (int r = 0; r < resolutions.Length; r++)
            {
                Vector2Int res = resolutions[r];
                ComputeLogicalCanvasSize(scaler, res.x, res.y, out float canvasW, out float canvasH);

                Rect briefRect = ComputeLogicalPanelRect(missionBrief, canvasW, canvasH);
                Rect chipRect = ComputeLogicalPanelRect(heldPropChip, canvasW, canvasH);
                Rect promptRect = ComputeLogicalPanelRect(worldPromptPill, canvasW, canvasH);
                Rect whisperRect = ComputeLogicalPanelRect(whisperBar, canvasW, canvasH);
                Rect dialogueRect = ComputeLogicalPanelRect(dialogueRoot, canvasW, canvasH);
                Rect combatSafeRect = ComputeLogicalPanelRect(combatRoot, canvasW, canvasH);

                for (int p = 0; p < topPanels.Length; p++)
                {
                    Rect panelRect = ComputeLogicalPanelRect(topPanels[p], canvasW, canvasH);
                    if (IsClipped(panelRect, canvasW, canvasH))
                    {
                        failures.Add($"{res.x}x{res.y} (canvas {canvasW:F1}x{canvasH:F1}): {topNames[p]} clipped! rect={panelRect}");
                    }
                }

                CheckPanelPairOverlap(res, canvasW, canvasH, "MissionBriefBar", briefRect, "HeldPropChip", chipRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "MissionBriefBar", briefRect, "WorldPromptPill", promptRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "MissionBriefBar", briefRect, "WhisperSubtitleBar", whisperRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "HeldPropChip", chipRect, "WorldPromptPill", promptRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "HeldPropChip", chipRect, "WhisperSubtitleBar", whisperRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "WorldPromptPill", promptRect, "WhisperSubtitleBar", whisperRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "MissionBriefBar", briefRect, "DialogueInteractionRoot", dialogueRect, failures);
                CheckPanelPairOverlap(res, canvasW, canvasH, "HeldPropChip", chipRect, "DialogueInteractionRoot", dialogueRect, failures);

                Rect[] combatSubRects =
                {
                    ComputeChildRectInCanvas(playerHpBox, combatSafeRect),
                    ComputeChildRectInCanvas(enemyHpBox, combatSafeRect),
                    ComputeChildRectInCanvas(buffBadge, combatSafeRect),
                    ComputeChildRectInCanvas(telegraphBanner, combatSafeRect),
                    ComputeChildRectInCanvas(combatEventBanner, combatSafeRect),
                    ComputeChildRectInCanvas(combatControlsBar, combatSafeRect)
                };
                string[] combatSubNames =
                {
                    "PlayerHpBox",
                    "EnemyHpBox",
                    "MindReadBuffBadge",
                    "TelegraphBanner",
                    "CombatEventBanner",
                    "CombatControlsBar"
                };

                for (int c = 0; c < combatSubRects.Length; c++)
                {
                    if (IsClipped(combatSubRects[c], canvasW, canvasH))
                    {
                        failures.Add($"{res.x}x{res.y}: Combat sub-panel {combatSubNames[c]} clipped! rect={combatSubRects[c]}");
                    }

                    for (int c2 = c + 1; c2 < combatSubRects.Length; c2++)
                    {
                        CheckPanelPairOverlap(res, canvasW, canvasH, combatSubNames[c], combatSubRects[c], combatSubNames[c2], combatSubRects[c2], failures);
                    }
                }
            }

            Assert.IsEmpty(failures, "UI Aspect Ratio clipping/overlap failures:\n" + string.Join("\n", failures));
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
            Assert.Greater(checkedHotMethods, 0, "Expected at least one hot-loop method to audit.");
            Assert.IsEmpty(violations, "Static code / GC audit violations:\n" + string.Join("\n", violations));
        }

        [Test]
        public void V4TownDistrictConfigAudit_EscortStareScrutinyTuning_AndAudio28ContiguousCues()
        {
            NpcQueueConfigSO cfg = AssetDatabase.LoadAssetAtPath<NpcQueueConfigSO>(PrototypeAssetGenerator.TownDistrictConfigAssetPath);
            Assert.IsNotNull(cfg, $"Missing {PrototypeAssetGenerator.TownDistrictConfigAssetPath}");

            Assert.GreaterOrEqual(cfg.npcWalkToAlleySpeed, 3.5f, "npcWalkToAlleySpeed must be >= 3.5 for a physical walk-along escort.");
            Assert.Greater(cfg.escortBaseSuspicionRatePerSec, 0f, "escortBaseSuspicionRatePerSec must be > 0.");
            Assert.Greater(cfg.escortSuspicionAccelPerSec, 0f, "escortSuspicionAccelPerSec must be > 0.");
            Assert.Greater(cfg.stareSuspicionRatePerSec, 0f, "stareSuspicionRatePerSec must be > 0.");
            Assert.Greater(cfg.postPluckScrutinyDuration, 0f, "postPluckScrutinyDuration must be > 0.");
            Assert.Greater(cfg.actCasualReactionGraceSeconds, 0f, "actCasualReactionGraceSeconds must be > 0.");

            Assert.Greater(cfg.escortFollowStopDistance, 0f, "escortFollowStopDistance must be > 0.");
            Assert.Greater(cfg.escortMaxSeparationDistance, cfg.escortFollowStopDistance, "escortMaxSeparationDistance must exceed the follow stop distance.");
            Assert.Greater(cfg.escortSeparatedSuspicionMultiplier, 1f, "Separated/shady escort multiplier must be > 1.");
            Assert.GreaterOrEqual(cfg.alleyEntryPlayerX, 13.8f - 0.001f, "alleyEntryPlayerX must be >= 13.8.");
            Assert.GreaterOrEqual(cfg.alleyEntryNpcX, 13.6f - 0.001f, "alleyEntryNpcX must be >= 13.6.");
            Assert.Greater(cfg.stareDetectionRange, 0f, "stareDetectionRange must be > 0.");
            Assert.GreaterOrEqual(cfg.stareGraceSeconds, 2.2f - 0.001f, "stareGraceSeconds must be >= 2.2.");
            Assert.Greater(cfg.postPluckFailSuspicionRatePerSec, cfg.stareSuspicionRatePerSec, "Failing the post-pluck bluff must be harsher than staring.");
            Assert.Greater(cfg.playerCasualWalkSpeed, 0f, "playerCasualWalkSpeed must be > 0.");
            Assert.Less(cfg.playerCasualWalkSpeed, cfg.playerWalkSpeed, "Act Casual walk speed must be slower than normal walk speed.");

            Array cueValues = Enum.GetValues(typeof(AudioCueType));
            Assert.AreEqual(28, cueValues.Length, "AudioCueType must define exactly 28 cues.");
            HashSet<int> cueIds = new HashSet<int>();
            foreach (object cue in cueValues)
            {
                cueIds.Add((int)cue);
            }

            for (int i = 0; i < 28; i++)
            {
                Assert.IsTrue(cueIds.Contains(i), $"AudioCueType is missing contiguous index {i}.");
            }

            Assert.AreEqual(24, (int)AudioCueType.NpcStartledTurn);
            Assert.AreEqual(25, (int)AudioCueType.ActCasual);
            Assert.AreEqual(26, (int)AudioCueType.BluffSuccess);
            Assert.AreEqual(27, (int)AudioCueType.FakeIntelSent);
        }

        [Test]
        public void V4DeadDropAndEscortBeaconAudit_InactiveByDefault_StrictlyThreeTownProps()
        {
            Scene scene = EditorSceneManager.OpenScene(WorldSceneBuilder.SceneAssetPath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), "Failed to open MindGame.unity");

            AlleyDeadDropVisual[] drops = UnityEngine.Object.FindObjectsByType<AlleyDeadDropVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, drops.Length, "Expected exactly 1 AlleyDeadDropVisual in MindGame.unity.");
            AlleyDeadDropVisual drop = drops[0];
            Assert.LessOrEqual(Vector3.Distance(drop.transform.position, new Vector3(23.0f, 0.0f, 2.8f)), 0.25f, $"AlleyDeadDropVisual at {drop.transform.position} must sit at ~(23.0, 0, 2.8).");
            Assert.IsFalse(drop.IsActiveForPlanting, "AlleyDeadDropVisual must be inactive for planting by default.");
            Assert.IsNull(drop.GetComponent<TownPropInteractable>(), "The dead-drop box must not be a TownPropInteractable.");

            SerializedObject dropSo = new SerializedObject(drop);
            GameObject beacon = dropSo.FindProperty("beaconObject").objectReferenceValue as GameObject;
            Assert.IsNotNull(beacon, "AlleyDeadDropVisual.beaconObject is null.");
            Assert.IsFalse(beacon.activeSelf, "Dead-drop beacon must be inactive by default.");
            Assert.IsNotNull(dropSo.FindProperty("statusLampRenderer").objectReferenceValue, "AlleyDeadDropVisual.statusLampRenderer is null.");
            Material inactiveLamp = dropSo.FindProperty("inactiveLampMaterial").objectReferenceValue as Material;
            Material activeLamp = dropSo.FindProperty("activeLampMaterial").objectReferenceValue as Material;
            Assert.IsNotNull(inactiveLamp, "inactiveLampMaterial is null.");
            Assert.IsNotNull(activeLamp, "activeLampMaterial is null.");
            Assert.AreNotSame(inactiveLamp, activeLamp, "Active and inactive dead-drop lamp materials must differ.");

            LockableDoorController door = UnityEngine.Object.FindFirstObjectByType<LockableDoorController>(FindObjectsInactive.Include);
            Assert.IsNotNull(door, "LockableDoorController missing.");
            SerializedObject doorSo = new SerializedObject(door);
            GameObject doorBeacon = doorSo.FindProperty("escortBeaconObject").objectReferenceValue as GameObject;
            Assert.IsNotNull(doorBeacon, "LockableDoorController.escortBeaconObject is null.");
            Assert.IsFalse(doorBeacon.activeSelf, "EscortGateBeacon must be inactive by default.");
            Assert.IsFalse(door.IsEscortBeaconActive, "IsEscortBeaconActive must be false by default.");

            TownPropInteractable[] props = UnityEngine.Object.FindObjectsByType<TownPropInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(3, props.Length, "Expected strictly 3 TownPropInteractable instances after adding the dead-drop box.");
        }

        [Test]
        public void V4TopCenterPanelsAudit_InactiveByDefault_ZeroClipOrOverlapAcrossResolutions_IntelRowsAndMissionBriefClean()
        {
            Scene scene = EditorSceneManager.OpenScene(WorldSceneBuilder.SceneAssetPath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), "Failed to open MindGame.unity");

            GameObject canvasGo = GameObject.Find(UISceneBuilder.CanvasRootName);
            Assert.IsNotNull(canvasGo, "Cannot find [UI_Canvas] in MindGame.unity");
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            Assert.IsNotNull(scaler, "[UI_Canvas] missing CanvasScaler");

            MinimalTownHudController hud = canvasGo.GetComponent<MinimalTownHudController>();
            Assert.IsNotNull(hud, "MinimalTownHudController missing.");

            RectTransform escort = FindRectTransform(canvasGo.transform, "EscortStatusPanel");
            RectTransform scrutiny = FindRectTransform(canvasGo.transform, "ScrutinyPromptPanel");
            RectTransform fakeIntel = FindRectTransform(canvasGo.transform, "FakeIntelPanel");
            RectTransform missionBrief = FindRectTransform(canvasGo.transform, "MissionBriefBar");
            RectTransform heldPropChip = FindRectTransform(canvasGo.transform, "HeldPropChip");
            RectTransform worldPromptPill = FindRectTransform(canvasGo.transform, "WorldPromptPill");
            RectTransform whisperBar = FindRectTransform(canvasGo.transform, "WhisperSubtitleBar");
            RectTransform intelOverlayRoot = FindRectTransform(canvasGo.transform, "IntelNotesOverlayRoot");
            RectTransform intelCard = FindRectTransform(intelOverlayRoot, "IntelNotesCard");

            RectTransform[] v4Panels = { escort, scrutiny, fakeIntel };
            string[] v4Names = { "EscortStatusPanel", "ScrutinyPromptPanel", "FakeIntelPanel" };
            for (int i = 0; i < v4Panels.Length; i++)
            {
                Assert.IsFalse(v4Panels[i].gameObject.activeSelf, $"{v4Names[i]} must be inactive by default.");
                Assert.AreEqual(new Vector2(0.5f, 1f), v4Panels[i].anchorMin, $"{v4Names[i]} must be top-center anchored.");
                Assert.AreEqual(new Vector2(0.5f, 1f), v4Panels[i].anchorMax, $"{v4Names[i]} must be top-center anchored.");
            }

            Assert.IsFalse(hud.IsEscortStatusVisible, "EscortStatusPanel must be hidden by default.");
            Assert.IsFalse(hud.IsScrutinyPromptVisible, "ScrutinyPromptPanel must be hidden by default.");
            Assert.IsFalse(hud.IsFakeIntelPanelVisible, "FakeIntelPanel must be hidden by default.");
            Assert.IsNotNull(hud.TransmitFakeIntelButton, "TransmitFakeIntelButton must be wired on MinimalTownHudController.");

            RectTransform crouchBadge = FindRectTransform(missionBrief, "CrouchStealthIndicator");
            RectTransform casualBadge = FindRectTransform(missionBrief, "ActingCasualIndicator");
            Assert.IsFalse(crouchBadge.gameObject.activeSelf, "CrouchStealthIndicator must be inactive by default.");
            Assert.IsFalse(casualBadge.gameObject.activeSelf, "ActingCasualIndicator must be inactive by default.");

            Text legend = FindRectTransform(missionBrief, "ControlsLegendText").GetComponent<Text>();
            Assert.IsNotNull(legend, "ControlsLegendText has no Text.");
            StringAssert.Contains("Space ทำตัวปกติ", legend.text, "MissionBrief legend must advertise Space Casual in Thai.");
            Assert.IsFalse(legend.text.Contains("\\u0E") || legend.text.Contains("Ã") || legend.text.Contains("à¸"),
                $"MissionBrief legend contains mojibake: {legend.text}");

            // 6 verdict rows with REAL/FAKE buttons and a verdict label, wired into IntelNotesOverlayView arrays.
            IntelNotesOverlayView intelView = canvasGo.GetComponent<IntelNotesOverlayView>();
            Assert.IsNotNull(intelView, "IntelNotesOverlayView missing.");
            SerializedObject intelSo = new SerializedObject(intelView);
            string[] arrayNames = { "realStampButtons", "fakeStampButtons", "verdictLabelTexts", "residentNameTexts", "residentNpcIds" };
            for (int a = 0; a < arrayNames.Length; a++)
            {
                SerializedProperty arr = intelSo.FindProperty(arrayNames[a]);
                Assert.IsNotNull(arr, $"IntelNotesOverlayView.{arrayNames[a]} not found.");
                Assert.AreEqual(6, arr.arraySize, $"IntelNotesOverlayView.{arrayNames[a]} must contain 6 rows.");
                for (int i = 0; i < 6; i++)
                {
                    SerializedProperty element = arr.GetArrayElementAtIndex(i);
                    if (element.propertyType == SerializedPropertyType.ObjectReference)
                    {
                        Assert.IsNotNull(element.objectReferenceValue, $"IntelNotesOverlayView.{arrayNames[a]}[{i}] is null.");
                    }
                    else
                    {
                        Assert.IsFalse(string.IsNullOrEmpty(element.stringValue), $"IntelNotesOverlayView.{arrayNames[a]}[{i}] is empty.");
                    }
                }
            }

            List<RectTransform> verdictRows = new List<RectTransform>(6);
            for (int i = 0; i < 6; i++)
            {
                RectTransform row = FindRectTransform(intelCard, "ResidentVerdictRow_" + i);
                Assert.IsNotNull(FindRectTransform(row, "StampReal_" + i).GetComponent<Button>(), $"StampReal_{i} is not a Button.");
                Assert.IsNotNull(FindRectTransform(row, "StampFake_" + i).GetComponent<Button>(), $"StampFake_{i} is not a Button.");
                Assert.IsNotNull(FindRectTransform(row, "ResidentVerdict_" + i).GetComponent<Text>(), $"ResidentVerdict_{i} is not a Text.");
                verdictRows.Add(row);
            }

            Vector2Int[] resolutions =
            {
                new Vector2Int(1920, 1080),
                new Vector2Int(1920, 1200),
                new Vector2Int(1280, 960),
                new Vector2Int(2560, 1080)
            };

            List<string> failures = new List<string>();
            for (int r = 0; r < resolutions.Length; r++)
            {
                Vector2Int res = resolutions[r];
                ComputeLogicalCanvasSize(scaler, res.x, res.y, out float canvasW, out float canvasH);

                RectTransform[] peers = { missionBrief, heldPropChip, worldPromptPill, whisperBar };
                string[] peerNames = { "MissionBriefBar", "HeldPropChip", "WorldPromptPill", "WhisperSubtitleBar" };

                for (int p = 0; p < v4Panels.Length; p++)
                {
                    Rect panelRect = ComputeLogicalPanelRect(v4Panels[p], canvasW, canvasH);
                    if (IsClipped(panelRect, canvasW, canvasH))
                    {
                        failures.Add($"{res.x}x{res.y}: {v4Names[p]} clipped! rect={panelRect}");
                    }

                    if (Mathf.Abs(panelRect.center.x - canvasW * 0.5f) > 0.5f)
                    {
                        failures.Add($"{res.x}x{res.y}: {v4Names[p]} is not horizontally centered (centerX={panelRect.center.x:F1}, canvasW={canvasW:F1}).");
                    }

                    for (int q = 0; q < peers.Length; q++)
                    {
                        Rect peerRect = ComputeLogicalPanelRect(peers[q], canvasW, canvasH);
                        CheckPanelPairOverlap(res, canvasW, canvasH, v4Names[p], panelRect, peerNames[q], peerRect, failures);
                    }

                    AuditDirectChildren(res, canvasW, canvasH, v4Panels[p], panelRect, failures);
                }

                Rect briefRect = ComputeLogicalPanelRect(missionBrief, canvasW, canvasH);
                AuditDirectChildren(res, canvasW, canvasH, missionBrief, briefRect, failures);

                Rect cardRect = ComputeLogicalPanelRect(intelCard, canvasW, canvasH);
                if (IsClipped(cardRect, canvasW, canvasH))
                {
                    failures.Add($"{res.x}x{res.y}: IntelNotesCard clipped! rect={cardRect}");
                }

                AuditDirectChildren(res, canvasW, canvasH, intelCard, cardRect, failures);
                for (int v = 0; v < verdictRows.Count; v++)
                {
                    Rect rowRect = ComputeChildRectInCanvas(verdictRows[v], cardRect);
                    AuditDirectChildren(res, canvasW, canvasH, verdictRows[v], rowRect, failures);
                    if (rowRect.xMin < cardRect.xMin + 19.5f || rowRect.xMax > cardRect.xMax - 19.5f)
                    {
                        failures.Add($"{res.x}x{res.y}: {verdictRows[v].name} must keep >= 20px side margins inside IntelNotesCard (row X:{rowRect.xMin:F1}..{rowRect.xMax:F1}, card X:{cardRect.xMin:F1}..{cardRect.xMax:F1}).");
                    }
                }
            }

            Assert.IsEmpty(failures, "V4 top-center / Intel / MissionBrief layout failures:\n" + string.Join("\n", failures));
        }

        private static void AuditDirectChildren(Vector2Int res, float canvasW, float canvasH, RectTransform parent, Rect parentRect, List<string> failures)
        {
            int count = parent.childCount;
            Rect[] rects = new Rect[count];
            bool[] isRect = new bool[count];
            for (int i = 0; i < count; i++)
            {
                RectTransform child = parent.GetChild(i) as RectTransform;
                if (child == null)
                {
                    continue;
                }

                isRect[i] = true;
                rects[i] = ComputeChildRectInCanvas(child, parentRect);
                if (rects[i].xMin < parentRect.xMin - 0.5f ||
                    rects[i].xMax > parentRect.xMax + 0.5f ||
                    rects[i].yMin < parentRect.yMin - 0.5f ||
                    rects[i].yMax > parentRect.yMax + 0.5f)
                {
                    failures.Add($"{res.x}x{res.y}: child '{parent.name}/{child.name}' clipped outside its parent! child={rects[i]} parent={parentRect}");
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (!isRect[i])
                {
                    continue;
                }

                for (int j = i + 1; j < count; j++)
                {
                    if (!isRect[j])
                    {
                        continue;
                    }

                    CheckPanelPairOverlap(res, canvasW, canvasH, parent.name + "/" + parent.GetChild(i).name, rects[i], parent.name + "/" + parent.GetChild(j).name, rects[j], failures);
                }
            }
        }

        private static void AssertPropReachable(
            TownPlayerController player,
            Vector3 standPos,
            TownPropInteractable prop,
            float interactRange)
        {
            player.TeleportTo(standPos, 0f);
            Vector3 p = player.WorldPosition;
            Vector3 t = prop.WorldPosition;
            float xzDist = Mathf.Sqrt((p.x - t.x) * (p.x - t.x) + (p.z - t.z) * (p.z - t.z));
            Assert.LessOrEqual(
                xzDist,
                interactRange,
                $"Prop {prop.name} ({prop.ItemType}) at {t} unreachable from {standPos} -> resolved {p} (XZ dist={xzDist:F2} > {interactRange:F2}).");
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

        private static Rect ComputeLogicalPanelRect(RectTransform rt, float parentW, float parentH)
        {
            float anchorMinX = rt.anchorMin.x * parentW;
            float anchorMaxX = rt.anchorMax.x * parentW;
            float anchorMinY = rt.anchorMin.y * parentH;
            float anchorMaxY = rt.anchorMax.y * parentH;

            float xMin = anchorMinX + rt.offsetMin.x;
            float xMax = anchorMaxX + rt.offsetMax.x;
            float yMin = anchorMinY + rt.offsetMin.y;
            float yMax = anchorMaxY + rt.offsetMax.y;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private static Rect ComputeChildRectInCanvas(RectTransform child, Rect parentCanvasRect)
        {
            Rect localRect = ComputeLogicalPanelRect(child, parentCanvasRect.width, parentCanvasRect.height);
            return Rect.MinMaxRect(
                parentCanvasRect.xMin + localRect.xMin,
                parentCanvasRect.yMin + localRect.yMin,
                parentCanvasRect.xMin + localRect.xMax,
                parentCanvasRect.yMin + localRect.yMax);
        }

        private static bool IsClipped(Rect rect, float canvasW, float canvasH)
        {
            return rect.xMin < -0.5f ||
                   rect.xMax > canvasW + 0.5f ||
                   rect.yMin < -0.5f ||
                   rect.yMax > canvasH + 0.5f;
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
            Regex sigRegex = new Regex($@"\b(?:private|public|internal|protected)\s+(?:sealed\s+|override\s+|virtual\s+|static\s+)*(?:void|bool|Vector3|float|int)\s+{Regex.Escape(methodName)}\s*\([^)]*\)\s*\{{");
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
