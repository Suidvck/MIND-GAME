using System;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    /// <summary>
    /// Read-only forensics tool: loads MindGame.unity + LondonSpyWorldV3.unity, runs the same
    /// integration calls as AlleyTownRuntimeIntegrator, and dumps every object under [World_BackAlley],
    /// dark/large meshes, and potential room/wall/fade/curtain overlays.
    /// </summary>
    public static class DarkRoomForensics
    {
        private const string GameScenePath = "Assets/_Project/Scenes/MindGame.unity";
        private const string WorldScenePath = "Assets/_Project/Scenes/LondonSpyWorldV3.unity";

        private static readonly string[] Keywords =
        {
            "BackAlley", "Backroom", "DarkRoom", "Alley", "Arena", "Wall", "Room", "Booth",
            "Fade", "Curtain", "Partition", "Divider", "Border", "Foundry", "Door", "Gate",
            "Ground", "Floor", "Roof", "Backdrop", "Apron", "Black", "Scrim", "Shadow"
        };

        [MenuItem("MindGame/Forensics - Dump Dark Room Hierarchy")]
        public static void Dump()
        {
            Scene game = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            Scene world = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Additive);
            if (!game.IsValid() || !world.IsValid()) throw new InvalidOperationException("Failed to open scenes.");

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== ROOTS IN MINDGAME ===");
            foreach (GameObject r in game.GetRootGameObjects())
                sb.AppendLine($"  {r.name} (active={r.activeSelf}, children={r.transform.childCount})");

            sb.AppendLine("=== ROOTS IN LONDONSPYWORLDV3 ===");
            foreach (GameObject r in world.GetRootGameObjects())
                sb.AppendLine($"  {r.name} (active={r.activeSelf}, children={r.transform.childCount})");

            GameObject backAlley = GameObject.Find("[World_BackAlley]");
            sb.AppendLine("=== [World_BackAlley] BEFORE INTEGRATOR ===");
            if (backAlley == null) sb.AppendLine("  MISSING!");
            else DumpTree(backAlley.transform, sb, 0, true);

            // Simulate AlleyTownRuntimeIntegrator.IntegrateEnvironment
            Type integrator = Type.GetType("MindGame.World.AlleyTownRuntimeIntegrator, MindGame.World");
            if (integrator != null)
            {
                MethodInfo m = integrator.GetMethod("IntegrateEnvironment", BindingFlags.NonPublic | BindingFlags.Static);
                if (m != null)
                {
                    m.Invoke(null, new object[] { world });
                    sb.AppendLine("=== IntegrateEnvironment() INVOKED ===");
                }
            }

            sb.AppendLine("=== [World_BackAlley] AFTER INTEGRATOR ===");
            if (backAlley != null) DumpTree(backAlley.transform, sb, 0, true);

            sb.AppendLine("=== [World_Town] KEYWORD MATCHES (ACTIVE ONLY) ===");
            GameObject town = GameObject.Find("[World_Town]");
            if (town != null) DumpKeywordMatches(town.transform, sb, true);

            sb.AppendLine("=== UI / OTHER ACTIVE KEYWORD MATCHES IN MINDGAME ===");
            foreach (GameObject r in game.GetRootGameObjects())
            {
                if (r.name == "[World_Town]" || r.name == "[World_BackAlley]") continue;
                DumpKeywordMatches(r.transform, sb, true);
            }

            sb.AppendLine("=== ACTIVE DARK OR LARGE RENDERERS IN V3 NEAR ALLEY (x=10..30, z=-10..12) ===");
            foreach (GameObject r in world.GetRootGameObjects())
                DumpDarkOrAlleyV3(r.transform, sb);

            Debug.Log("[DarkRoomForensics]\n" + sb.ToString());
        }

        private static void DumpTree(Transform t, StringBuilder sb, int depth, bool showRenderers)
        {
            string indent = new string(' ', depth * 2);
            Renderer r = t.GetComponent<Renderer>();
            Collider c = t.GetComponent<Collider>();
            string info = $"{indent}- {t.name} [self={t.gameObject.activeSelf}, hier={t.gameObject.activeInHierarchy}] pos={Fmt(t.position)}";
            if (showRenderers && r != null)
            {
                Material m = r.sharedMaterial;
                string matInfo = m != null ? $"{m.name} col={FmtCol(GetMatColor(m))}" : "null";
                info += $" R(en={r.enabled}, sz={Fmt(r.bounds.size)}, mat={matInfo})";
            }
            if (c != null) info += $" C(en={c.enabled}, trig={c.isTrigger})";
            sb.AppendLine(info);
            for (int i = 0; i < t.childCount; i++) DumpTree(t.GetChild(i), sb, depth + 1, showRenderers);
        }

        private static void DumpKeywordMatches(Transform t, StringBuilder sb, bool activeOnly)
        {
            if (activeOnly && !t.gameObject.activeInHierarchy) return;
            for (int k = 0; k < Keywords.Length; k++)
            {
                if (t.name.IndexOf(Keywords[k], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Renderer r = t.GetComponent<Renderer>();
                    string rInfo = r != null ? $" R(en={r.enabled}, sz={Fmt(r.bounds.size)}, mat={(r.sharedMaterial != null ? r.sharedMaterial.name : "null")} col={FmtCol(GetMatColor(r.sharedMaterial))})" : "";
                    sb.AppendLine($"  {GetPath(t)} [self={t.gameObject.activeSelf}] pos={Fmt(t.position)}{rInfo}");
                    break;
                }
            }
            for (int i = 0; i < t.childCount; i++) DumpKeywordMatches(t.GetChild(i), sb, activeOnly);
        }

        private static void DumpDarkOrAlleyV3(Transform t, StringBuilder sb)
        {
            Renderer r = t.GetComponent<Renderer>();
            if (r != null && r.enabled && t.gameObject.activeInHierarchy)
            {
                Bounds b = r.bounds;
                Color c = GetMatColor(r.sharedMaterial);
                float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                bool nearAlley = b.max.x >= 10f && b.min.x <= 30f && b.max.z >= -10f && b.min.z <= 12f;
                bool isLargeDark = lum < 0.12f && Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) > 1.5f;
                if (isLargeDark || (nearAlley && t.name.IndexOf("Apron", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    sb.AppendLine($"  {GetPath(t)} center={Fmt(b.center)} sz={Fmt(b.size)} mat={(r.sharedMaterial != null ? r.sharedMaterial.name : "null")} lum={lum:F3} col={FmtCol(c)}");
                }
            }
            for (int i = 0; i < t.childCount; i++) DumpDarkOrAlleyV3(t.GetChild(i), sb);
        }

        private static Color GetMatColor(Material m)
        {
            if (m == null) return Color.magenta;
            if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            if (m.HasProperty("_Color")) return m.GetColor("_Color");
            return Color.white;
        }

        private static string GetPath(Transform t)
        {
            string p = t.name;
            while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }

        private static string Fmt(Vector3 v) => $"({v.x:F1},{v.y:F1},{v.z:F1})";
        private static string FmtCol(Color c) => $"({c.r:F2},{c.g:F2},{c.b:F2},{c.a:F2})";
    }
}
