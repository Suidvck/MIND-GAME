using System;
using System.Collections.Generic;
using System.IO;
using MindGame.Core;
using MindGame.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    /// <summary>
    /// Master one-click / batchmode scene builder orchestrating asset generation,
    /// 3D world assembly, uGUI + audio assembly, scene saving, EditorBuildSettings registration,
    /// and a full zero-defect verification audit.
    /// </summary>
    public static class PrototypeMasterBuilder
    {
        private const int MaxTriangleBudget = 30000;
        private const int MaxRendererBudget = 180;

        [MenuItem("MindGame/Rebuild Prototype Scene")]
        public static void RebuildPrototypeAll()
        {
            PrototypeAssetGenerator.GenerateDefaultAssets();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            WorldSceneBuilder.BuildWorldIntoActiveScene();
            UISceneBuilder.BuildUIIntoActiveScene();

            EnsureFolder(WorldSceneBuilder.ScenesFolder);
            if (!EditorSceneManager.SaveScene(scene, WorldSceneBuilder.SceneAssetPath))
            {
                throw new InvalidOperationException($"[PrototypeMasterBuilder] Failed to save scene to {WorldSceneBuilder.SceneAssetPath}.");
            }

            MindGameSceneBuildSettings.ConfigureEditorBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            RunMasterSceneAudit(scene);
            Debug.Log($"[PrototypeMasterBuilder] RebuildPrototypeAll completed cleanly for {WorldSceneBuilder.SceneAssetPath}.");
        }

        private static void RunMasterSceneAudit(Scene scene)
        {
            int missingScripts = 0;
            int nullRefs = 0;
            int nonUrpMaterials = 0;
            int totalTriangles = 0;
            int rendererCount = 0;

            bool hasAudioService = false;
            bool hasInputSystemUiModule = false;
            MindGame.UI.MinimalTownHudController minimalHud = null;
            MindGame.UI.DialogueInteractionView dialogueView = null;
            MindGame.UI.IntelNotesOverlayView intelNotesView = null;
            MindGame.UI.CombatHUDView combatHudView = null;
            MindGame.UI.EndStateOverlayView endOverlayView = null;
            MindGame.UI.MainMenuView mainMenuView = null;
            MindGame.UI.ChapterSelectView chapterSelectView = null;
            MindGame.UI.IntroCutsceneView introCutsceneView = null;

            List<GameObject> allObjects = new List<GameObject>(320);
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CollectHierarchy(roots[i], allObjects);
            }

            for (int i = 0; i < allObjects.Count; i++)
            {
                GameObject go = allObjects[i];
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);

                Renderer meshRenderer = go.GetComponent<Renderer>();
                MeshFilter meshFilter = go.GetComponent<MeshFilter>();
                if (meshRenderer != null)
                {
                    rendererCount++;
                    Material[] mats = meshRenderer.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m];
                        if (mat == null || mat.shader == null || !string.Equals(mat.shader.name, WorldSceneBuilder.UrpLitShaderName, StringComparison.Ordinal))
                        {
                            nonUrpMaterials++;
                            Debug.LogError($"[PrototypeMasterBuilder] Non-URP Lit material on '{go.name}'.");
                        }
                    }

                    Mesh mesh = meshFilter != null ? meshFilter.sharedMesh : null;
                    SkinnedMeshRenderer skinnedRenderer = meshRenderer as SkinnedMeshRenderer;
                    if (skinnedRenderer != null && skinnedRenderer.sharedMesh != null)
                    {
                        mesh = skinnedRenderer.sharedMesh;
                    }

                    if (mesh != null)
                    {
                        totalTriangles += mesh.triangles.Length / 3;
                    }
                }

                if (go.GetComponent<MindGame.UI.PlaceholderAudioService>() != null) hasAudioService = true;
                if (go.GetComponent<EventSystem>() != null)
                {
                    InputSystemUIInputModule uiModule = go.GetComponent<InputSystemUIInputModule>();
                    if (uiModule != null && uiModule.actionsAsset != null)
                    {
                        hasInputSystemUiModule = true;
                    }
                }

                if (minimalHud == null) minimalHud = go.GetComponent<MindGame.UI.MinimalTownHudController>();
                if (dialogueView == null) dialogueView = go.GetComponent<MindGame.UI.DialogueInteractionView>();
                if (intelNotesView == null) intelNotesView = go.GetComponent<MindGame.UI.IntelNotesOverlayView>();
                if (combatHudView == null) combatHudView = go.GetComponent<MindGame.UI.CombatHUDView>();
                if (endOverlayView == null) endOverlayView = go.GetComponent<MindGame.UI.EndStateOverlayView>();
                if (mainMenuView == null) mainMenuView = go.GetComponent<MindGame.UI.MainMenuView>();
                if (chapterSelectView == null) chapterSelectView = go.GetComponent<MindGame.UI.ChapterSelectView>();
                if (introCutsceneView == null) introCutsceneView = go.GetComponent<MindGame.UI.IntroCutsceneView>();

                MonoBehaviour[] behaviors = go.GetComponents<MonoBehaviour>();
                for (int b = 0; b < behaviors.Length; b++)
                {
                    MonoBehaviour mb = behaviors[b];
                    if (mb == null)
                    {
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
                        bool optionalImportedCharacterVisor = mb is TownNpcVisualRig &&
                                                              prop.propertyPath == "eyeVisorRenderer";
                        if (!optionalImportedCharacterVisor &&
                            prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue == null)
                        {
                            nullRefs++;
                            Debug.LogError($"[PrototypeMasterBuilder] Null serialized reference: {mb.GetType().Name}.{prop.propertyPath} on '{go.name}'.");
                        }
                    }
                }
            }

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            bool buildSettingsValid = buildScenes != null &&
                                      buildScenes.Length > 0 &&
                                      buildScenes[0].enabled &&
                                      string.Equals(buildScenes[0].path, WorldSceneBuilder.SceneAssetPath, StringComparison.Ordinal);

            bool minimalDefaultStateValid = minimalHud != null &&
                                            minimalHud.MissionBriefRoot != null &&
                                            minimalHud.MissionBriefRoot.activeSelf &&
                                            !minimalHud.IsHeldPropVisible &&
                                            !minimalHud.IsWorldPromptVisible &&
                                            !minimalHud.IsWhisperVisible &&
                                            dialogueView != null && !dialogueView.IsDialogueVisible &&
                                            intelNotesView != null && !intelNotesView.IsOverlayVisible &&
                                            combatHudView != null && !combatHudView.IsCombatHudVisible &&
                                            endOverlayView != null && !endOverlayView.IsOverlayVisible;

            Debug.Log(
                $"[PrototypeMasterBuilder] Audit: triangles={totalTriangles}/{MaxTriangleBudget}, renderers={rendererCount}/{MaxRendererBudget}, " +
                $"missingScripts={missingScripts}, nullRefs={nullRefs}, nonUrpMaterials={nonUrpMaterials}, " +
                $"audioService={hasAudioService}, inputSystemUI={hasInputSystemUiModule}, " +
                $"minimalHud={minimalHud != null}, dialogueView={dialogueView != null}, intelNotes={intelNotesView != null}, " +
                $"combatHud={combatHudView != null}, endOverlay={endOverlayView != null}, " +
                $"mainMenu={mainMenuView != null}, chapterSelect={chapterSelectView != null}, introCutscene={introCutsceneView != null}, " +
                $"minimalDefaultValid={minimalDefaultStateValid}, buildSettingsValid={buildSettingsValid}");

            if (missingScripts > 0 ||
                nullRefs > 0 ||
                nonUrpMaterials > 0 ||
                totalTriangles > MaxTriangleBudget ||
                rendererCount > MaxRendererBudget ||
                !hasAudioService ||
                !hasInputSystemUiModule ||
                minimalHud == null ||
                dialogueView == null ||
                intelNotesView == null ||
                combatHudView == null ||
                endOverlayView == null ||
                mainMenuView == null || chapterSelectView == null || introCutsceneView == null ||
                !minimalDefaultStateValid ||
                !buildSettingsValid)
            {
                throw new InvalidOperationException("[PrototypeMasterBuilder] Master scene audit failed.");
            }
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

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath))
            {
                return;
            }

            string normalized = assetFolderPath.Replace('\\', '/');
            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }

            string fullDir = Path.Combine(Directory.GetCurrentDirectory(), normalized);
            if (!Directory.Exists(fullDir))
            {
                Directory.CreateDirectory(fullDir);
            }
        }
    }
}
