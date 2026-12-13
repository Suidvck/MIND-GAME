using System;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    /// <summary>
    /// Permanently disables the legacy dark room dressing under [World_BackAlley] and the giant dark
    /// [World_Door] divider wall in MindGame.unity, lightens Mat_ExitApron so the yard behind the building
    /// reads as an open outdoor London alley, and verifies the resulting hierarchy.
    /// Does not touch skybox or post-processing shaders.
    /// </summary>
    public static class DarkRoomFix
    {
        private const string GameScenePath = "Assets/_Project/Scenes/MindGame.unity";
        private const string WorldScenePath = "Assets/_Project/Scenes/LondonSpyWorldV3.unity";
        private const string ApronMatPath = "Assets/_Project/Art/World/LondonSpyDistrictV3/Mat_ExitApron.mat";

        private static readonly string[] LegacyAlleyDressing =
        {
            "BackAlleyGround",
            "ArenaBorder_North",
            "ArenaBorder_South",
            "ArenaBorder_West",
            "ArenaBorder_East",
            "AlleyBackWall",
            "AlleyEastWall",
            "AlleyLowFrontWall",
            "BackAlleyLampFixture",
            "Light_AlleySpotlight"
        };

        [MenuItem("MindGame/Fix Legacy Dark Room & Divider Wall")]
        public static void ApplyAndVerify()
        {
            // 1. Lighten Mat_ExitApron (was near-black 0.075, 0.082, 0.09) to warm London slate cobblestone.
            Material apronMat = AssetDatabase.LoadAssetAtPath<Material>(ApronMatPath);
            if (apronMat != null)
            {
                Color slate = new Color(0.38f, 0.36f, 0.34f, 1f);
                if (apronMat.HasProperty("_BaseColor")) apronMat.SetColor("_BaseColor", slate);
                if (apronMat.HasProperty("_Color")) apronMat.SetColor("_Color", slate);
                EditorUtility.SetDirty(apronMat);
                AssetDatabase.SaveAssets();
            }

            // 2. Permanently hide legacy dark room & divider wall in MindGame.unity.
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Cannot open " + GameScenePath);

            GameObject backAlley = GameObject.Find("[World_BackAlley]");
            int alleyDisabled = 0;
            if (backAlley != null)
            {
                for (int i = 0; i < LegacyAlleyDressing.Length; i++)
                {
                    Transform child = backAlley.transform.Find(LegacyAlleyDressing[i]);
                    if (child != null)
                    {
                        child.gameObject.SetActive(false);
                        EditorUtility.SetDirty(child.gameObject);
                        alleyDisabled++;
                    }
                }
            }

            GameObject doorRoot = GameObject.Find("[World_Door]");
            int doorRDisabled = 0, doorCDisabled = 0;
            if (doorRoot != null)
            {
                Renderer[] rs = doorRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rs.Length; i++)
                {
                    if (rs[i] != null) { rs[i].enabled = false; EditorUtility.SetDirty(rs[i]); doorRDisabled++; }
                }
                Collider[] cs = doorRoot.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cs.Length; i++)
                {
                    if (cs[i] != null) { cs[i].enabled = false; EditorUtility.SetDirty(cs[i]); doorCDisabled++; }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Failed to save " + GameScenePath);

            // 3. Re-open with V3 additive and dump exact activeSelf / activeInHierarchy state for verification.
            Scene world = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Additive);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"disabledAlleyDressing={alleyDisabled} disabledDoorRenderers={doorRDisabled} disabledDoorColliders={doorCDisabled}");
            sb.AppendLine($"Mat_ExitApron updated={(apronMat != null)}");
            sb.AppendLine("=== [World_BackAlley] VERIFY ===");
            if (backAlley != null)
            {
                for (int i = 0; i < backAlley.transform.childCount; i++)
                {
                    Transform c = backAlley.transform.GetChild(i);
                    sb.AppendLine($"  - {c.name} activeSelf={c.gameObject.activeSelf} activeInHierarchy={c.gameObject.activeInHierarchy}");
                }
            }
            sb.AppendLine("=== [World_Door] VERIFY ===");
            if (doorRoot != null)
            {
                Renderer[] rs = doorRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rs.Length; i++)
                    sb.AppendLine($"  - {rs[i].name} renderer.enabled={rs[i].enabled}");
                Collider[] cs = doorRoot.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cs.Length; i++)
                    sb.AppendLine($"  - {cs[i].name} collider.enabled={cs[i].enabled}");
            }
            Debug.Log("[DarkRoomFix] " + sb.ToString());
        }
    }
}
