using System;
using System.Collections.Generic;
using System.Text;
using MindGame.Gameplay;
using MindGame.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    /// <summary>
    /// Ensures the player and all Town NPCs in MindGame.unity use skinned GLB rigs
    /// (replacing the 6 legacy static non-skinned NPC models) and have VillagerLocomotionRig
    /// attached and fully wired for procedural Idle/Walk/Sprint/Crouch animation.
    /// </summary>
    public static class CharacterAnimationSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MindGame.unity";

        private static readonly Dictionary<string, string> StaticNpcSkinnedGlbMap = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "NPC_Ivan", "Assets/_Project/Art/Characters/NPCs/09_18_villagers/10_villager_grandpa.glb" },
            { "NPC_Nadia", "Assets/_Project/Art/Characters/NPCs/09_18_villagers/09_villager_townswoman.glb" },
            { "NPC_Viktor", "Assets/_Project/Art/Characters/NPCs/09_18_villagers/18_villager_traveler.glb" },
            { "NPC_Boris", "Assets/_Project/Art/Characters/NPCs/09_18_villagers/12_villager_shopkeeper.glb" },
            { "NPC_Elena", "Assets/_Project/Art/Characters/NPCs/09_18_villagers/11_villager_grandma.glb" },
            { "NPC_Dmitri", "Assets/_Project/Art/Characters/NPCs/09_18_villagers/13_villager_paperboy.glb" }
        };

        [MenuItem("MindGame/Setup Player & NPC Animations")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException("Cannot open " + ScenePath);
            }

            StringBuilder log = new StringBuilder();
            log.AppendLine("=== CHARACTER ANIMATION SETUP ===");

            int upgradedStaticModels = 0;
            int riggedCharacters = 0;

            GameObject player = GameObject.Find("TownPlayer");
            if (player != null)
            {
                TownPlayerController playerCtrl = player.GetComponent<TownPlayerController>();
                VillagerLocomotionRig rig = player.GetComponent<VillagerLocomotionRig>();
                if (rig == null) rig = player.AddComponent<VillagerLocomotionRig>();

                Transform model = player.transform.Find("Player_Villager_Rigged");
                rig.Configure(model != null ? model : player.transform, playerCtrl);
                EditorUtility.SetDirty(rig);

                int smrCount = player.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
                log.AppendLine($"TownPlayer: SMR={smrCount}, hasValidBones={rig.HasValidBones}");
                riggedCharacters++;
            }

            TownNpcAgent[] npcs = UnityEngine.Object.FindObjectsByType<TownNpcAgent>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            Array.Sort(npcs, (a, b) => string.CompareOrdinal(a.gameObject.name, b.gameObject.name));

            for (int i = 0; i < npcs.Length; i++)
            {
                TownNpcAgent npc = npcs[i];
                if (npc == null || npc.gameObject.scene != scene) continue;

                GameObject go = npc.gameObject;
                SkinnedMeshRenderer[] existingSmrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (existingSmrs.Length == 0 && StaticNpcSkinnedGlbMap.TryGetValue(go.name, out string glbPath))
                {
                    if (ReplaceNpcModelWithSkinnedGlb(go.transform, glbPath, out string replaceInfo))
                    {
                        upgradedStaticModels++;
                        log.AppendLine($"  [UPGRADED] {go.name} -> {glbPath} ({replaceInfo})");
                    }
                    else
                    {
                        Debug.LogWarning($"[CharacterAnimationSetup] Failed to upgrade {go.name}: {replaceInfo}");
                    }
                }

                VillagerLocomotionRig rig = go.GetComponent<VillagerLocomotionRig>();
                if (rig == null) rig = go.AddComponent<VillagerLocomotionRig>();
                rig.Configure(FindNpcModel(go.transform) ?? go.transform, null);
                EditorUtility.SetDirty(rig);

                int smrCount = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
                log.AppendLine($"{go.name}: SMR={smrCount}, hasValidBones={rig.HasValidBones}");
                riggedCharacters++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException("Failed to save " + ScenePath);
            }

            log.AppendLine($"SUMMARY: riggedCharacters={riggedCharacters}, upgradedStaticModels={upgradedStaticModels}");
            Debug.Log(log.ToString());
        }

        private static Transform FindNpcModel(Transform root)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name.StartsWith("NPC_Model_", StringComparison.Ordinal))
                {
                    return child;
                }
            }

            return null;
        }

        private static bool ReplaceNpcModelWithSkinnedGlb(Transform npcRoot, string glbPath, out string info)
        {
            GameObject glb = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (glb == null)
            {
                info = "GLB asset not found";
                return false;
            }

            Transform oldModel = FindNpcModel(npcRoot);
            string modelName = oldModel != null ? oldModel.name : ("NPC_Model_" + npcRoot.name.Replace("NPC_", ""));
            if (oldModel != null)
            {
                UnityEngine.Object.DestroyImmediate(oldModel.gameObject);
            }

            GameObject model = PrefabUtility.InstantiatePrefab(glb, npcRoot) as GameObject;
            if (model == null)
            {
                model = UnityEngine.Object.Instantiate(glb, npcRoot);
            }

            model.name = modelName;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            Renderer[] rs = model.GetComponentsInChildren<Renderer>(true);
            float scale = 1f;
            float offsetY = 0f;
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                for (int r = 1; r < rs.Length; r++)
                {
                    b.Encapsulate(rs[r].bounds);
                }

                if (b.size.y > 0.01f)
                {
                    scale = 1.65f / b.size.y;
                    offsetY = -b.min.y * scale;
                    model.transform.localScale = Vector3.one * scale;
                    model.transform.localPosition = new Vector3(0f, offsetY, 0f);
                }
            }

            int smrCount = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
            info = $"scale={scale:F2}, offsetY={offsetY:F2}, smr={smrCount}";
            return smrCount > 0;
        }
    }
}
