using System;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    /// <summary>Restores the imported GLB materials on the player and NPC models (removes the palette collapse overrides).</summary>
    public static class CharacterMaterialFix
    {
        private const string ScenePath = "Assets/_Project/Scenes/MindGame.unity";

        public static void Apply()
        {
            string[] glbs = AssetDatabase.FindAssets("t:DefaultAsset", new[] { "Assets/_Project/Art/Characters" });
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("", new[] { "Assets/_Project/Art/Characters" }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    if (p.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
                        AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            StringBuilder log = new StringBuilder();
            GameObject player = GameObject.Find("TownPlayer");
            if (player == null) throw new InvalidOperationException("TownPlayer missing");

            Transform model = player.transform.Find("Player_Villager_Rigged");
            log.AppendLine("player model present: " + (model != null));
            if (model == null)
            {
                GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/NPCs/01_08_roles/01_villager.glb");
                if (src == null) throw new InvalidOperationException("villager glb still not importable");
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(src, player.transform);
                inst.name = "Player_Villager_Rigged";
                inst.transform.localPosition = Vector3.zero;
                model = inst.transform;
                Renderer[] rs = inst.GetComponentsInChildren<Renderer>(true);
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                if (b.size.y > 0.01f)
                {
                    float s = 1.65f / b.size.y;
                    inst.transform.localScale = Vector3.one * s;
                    inst.transform.localPosition = new Vector3(0f, -b.min.y * s, 0f);
                }
            }

            RestoreMaterials(model.gameObject, log);
            foreach (GameObject go in scene.GetRootGameObjects()) RestoreNpcs(go.transform, log);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CharacterMaterialFix]\n" + log);
        }

        private static void RestoreNpcs(Transform t, StringBuilder log)
        {
            if (t.name.StartsWith("NPC_Model_", StringComparison.Ordinal)) { RestoreMaterials(t.gameObject, log); return; }
            for (int i = 0; i < t.childCount; i++) RestoreNpcs(t.GetChild(i), log);
        }

        private static void RestoreMaterials(GameObject root, StringBuilder log)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            int reverted = 0;
            for (int r = 0; r < renderers.Length; r++)
            {
                SerializedObject so = new SerializedObject(renderers[r]);
                SerializedProperty mats = so.FindProperty("m_Materials");
                for (int i = 0; i < mats.arraySize; i++)
                {
                    SerializedProperty el = mats.GetArrayElementAtIndex(i);
                    if (el.prefabOverride) { PrefabUtility.RevertPropertyOverride(el, InteractionMode.AutomatedAction); reverted++; }
                }
                so.Update();
                Material[] sm = renderers[r].sharedMaterials;
                for (int i = 0; i < sm.Length; i++)
                    if (sm[i] == null) log.AppendLine("  NULL material " + root.name + "/" + renderers[r].name + " slot " + i);
            }
            Material first = renderers.Length > 0 && renderers[0].sharedMaterial != null ? renderers[0].sharedMaterial : null;
            log.AppendLine(root.name + ": renderers=" + renderers.Length + " revertedSlots=" + reverted + " firstMat=" + (first != null ? first.name + "/" + first.shader.name : "none"));
        }
    }
}

