using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MindGame.Core;
using MindGame.World;

namespace MindGame.Editor
{
    /// <summary>
    /// Builds high-detail, Storybook-styled 3D prop visuals (tapered coffee cup with lid/sleeve/sip-hole,
    /// vintage London cigarette pack with flipped lid/gold foil/sticks, and folded newspaper with layered
    /// pages and a procedural newsprint texture) for all 15 TownProps_V3 pickups in MindGame.unity.
    /// Keeps exact positions, trigger-only colliders (no invisible walls), yellow outline, and respawn wiring.
    /// </summary>
    public static class LondonSpyWorldV3PropDetailer
    {
        private const string GameScenePath = "Assets/_Project/Scenes/MindGame.unity";
        private const string PropsArtFolder = "Assets/_Project/Art/Props";
        private const string MaterialFolder = "Assets/_Project/Materials";
        private const string OutlineMatPath = MaterialFolder + "/Mat_Item_Outline.mat";
        private const string NewspaperTexPath = PropsArtFolder + "/T_Prop_Newspaper.png";

        private struct PropAssetSet
        {
            public Mesh cupMesh, sleeveMesh, lidRimMesh, lidCapMesh;
            public Material coffeeCup, coffeeSleeve, coffeeLid, coffeeSip;
            public Material cigRed, cigCream, cigGold, cigPaper, cigFilter;
            public Material newsPrint, newsEdge, newsInk;
            public Material outline, highlight;
        }

        [MenuItem("MindGame/Upgrade London V3 Pickup Prop Details")]
        public static void UpgradeExistingInScene()
        {
            PropAssetSet assets = EnsureAssets();

            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Cannot open " + GameScenePath);

            TownPropInteractable[] props = UnityEngine.Object.FindObjectsByType<TownPropInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (props.Length == 0) throw new InvalidOperationException("No TownPropInteractable objects found in MindGame.unity.");

            int coffeeCount = 0, cigCount = 0, newsCount = 0;
            for (int i = 0; i < props.Length; i++)
            {
                TownPropInteractable prop = props[i];
                if (prop == null) continue;
                GameObject root = prop.gameObject;

                // Keep exact world position/rotation; rebuild only visual children.
                for (int ch = root.transform.childCount - 1; ch >= 0; ch--)
                {
                    UnityEngine.Object.DestroyImmediate(root.transform.GetChild(ch).gameObject);
                }

                Renderer mainBody = BuildDetailedVisual(root.transform, prop.ItemType, assets, out Material defaultMat);

                // Ensure trigger-only BoxCollider (never blocks player walking / zero invisible walls).
                BoxCollider trigger = root.GetComponent<BoxCollider>();
                if (trigger == null) trigger = root.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                if (prop.ItemType == ShelfItemType.Coffee)
                {
                    trigger.center = new Vector3(0f, 0.02f, 0f);
                    trigger.size = new Vector3(0.50f, 0.48f, 0.50f);
                    coffeeCount++;
                }
                else if (prop.ItemType == ShelfItemType.Cigarette)
                {
                    trigger.center = new Vector3(0f, 0.02f, 0f);
                    trigger.size = new Vector3(0.50f, 0.46f, 0.50f);
                    cigCount++;
                }
                else
                {
                    trigger.center = new Vector3(0f, 0.0f, 0f);
                    trigger.size = new Vector3(0.62f, 0.36f, 0.50f);
                    newsCount++;
                }

                // Wire only the primary body renderer so un-highlighting never wipes lid/sleeve/foil/print details.
                string label = string.IsNullOrEmpty(prop.PropLabel)
                    ? (prop.ItemType == ShelfItemType.Coffee ? "\u0e01\u0e32\u0e41\u0e1f\u0e23\u0e49\u0e2d\u0e19"
                        : prop.ItemType == ShelfItemType.Cigarette ? "\u0e0b\u0e2d\u0e07\u0e1a\u0e38\u0e2b\u0e23\u0e35\u0e48"
                        : "\u0e2b\u0e19\u0e31\u0e07\u0e2a\u0e37\u0e2d\u0e1e\u0e34\u0e21\u0e1e\u0e4c\u0e23\u0e32\u0e22\u0e27\u0e31\u0e19")
                    : prop.PropLabel;

                prop.ConfigureReferences(prop.ItemType, label, mainBody != null ? new[] { mainBody } : Array.Empty<Renderer>(), defaultMat, assets.highlight);
                EditorUtility.SetDirty(prop);
                EditorUtility.SetDirty(root);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Failed to save " + GameScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[LondonSpyWorldV3PropDetailer] upgraded {props.Length} props (coffee={coffeeCount}, cigarette={cigCount}, newspaper={newsCount}) with Storybook 3D detail.");
        }

        /// <summary>Shared builder used by LondonSpyWorldV3Props.cs when placing props from scratch.</summary>
        public static Renderer BuildDetailedProp(Transform root, ShelfItemType type, out Material defaultMainMat, out Material highlightMat)
        {
            PropAssetSet assets = EnsureAssets();
            highlightMat = assets.highlight;
            return BuildDetailedVisual(root, type, assets, out defaultMainMat);
        }

        private static Renderer BuildDetailedVisual(Transform root, ShelfItemType type, PropAssetSet a, out Material defaultMainMat)
        {
            switch (type)
            {
                case ShelfItemType.Coffee:
                    defaultMainMat = a.coffeeCup;
                    return BuildCoffee(root, a);
                case ShelfItemType.Cigarette:
                    defaultMainMat = a.cigCream;
                    return BuildCigarettePack(root, a);
                default:
                    defaultMainMat = a.newsPrint;
                    return BuildNewspaper(root, a);
            }
        }

        // ---- 1. Hot Coffee: tapered cup + kraft sleeve + raised lid rim + domed cap + sip hole ----
        private static Renderer BuildCoffee(Transform root, PropAssetSet a)
        {
            Renderer cup = CreateMeshPart("CoffeeCup_Body", a.cupMesh, root, new Vector3(0f, -0.13f, 0f), Vector3.zero, Vector3.one, a.coffeeCup);
            CreateMeshPart("Outline_Cup", a.cupMesh, root, new Vector3(0f, -0.13f, 0f), Vector3.zero, new Vector3(1.13f, 1.04f, 1.13f), a.outline);

            CreateMeshPart("CoffeeCup_Sleeve", a.sleeveMesh, root, new Vector3(0f, -0.13f, 0f), Vector3.zero, Vector3.one, a.coffeeSleeve);
            CreateMeshPart("CoffeeCup_LidRim", a.lidRimMesh, root, new Vector3(0f, 0.125f, 0f), Vector3.zero, Vector3.one, a.coffeeLid);
            CreateMeshPart("Outline_Lid", a.lidRimMesh, root, new Vector3(0f, 0.125f, 0f), Vector3.zero, new Vector3(1.12f, 1.18f, 1.12f), a.outline);
            CreateMeshPart("CoffeeCup_LidCap", a.lidCapMesh, root, new Vector3(0f, 0.148f, 0f), Vector3.zero, Vector3.one, a.coffeeLid);

            // Small dark sip opening on front lip of lid
            CreatePrimitivePart("CoffeeCup_SipHole", PrimitiveType.Cube, root, new Vector3(0f, 0.163f, 0.088f), new Vector3(10f, 0f, 0f), new Vector3(0.036f, 0.010f, 0.020f), a.coffeeSip);
            return cup;
        }

        // ---- 2. Vintage London Cigarette Pack: angled flip-top pack + red/cream bands + gold foil + 3 sticks ----
        private static Renderer BuildCigarettePack(Transform root, PropAssetSet a)
        {
            GameObject holder = new GameObject("CigPack_Pose");
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            holder.transform.localRotation = Quaternion.Euler(4f, 14f, -6f);

            // Lower cream body
            Renderer body = CreatePrimitivePart("CigPack_BodyCream", PrimitiveType.Cube, holder.transform,
                new Vector3(0f, 0.0f, 0f), Vector3.zero, new Vector3(0.18f, 0.24f, 0.095f), a.cigCream);
            CreatePrimitivePart("Outline_Pack", PrimitiveType.Cube, holder.transform,
                new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(0.205f, 0.27f, 0.118f), a.outline);

            // Vintage crimson horizontal band + top collar accent
            CreatePrimitivePart("CigPack_RedBand", PrimitiveType.Cube, holder.transform,
                new Vector3(0f, 0.055f, 0f), Vector3.zero, new Vector3(0.186f, 0.095f, 0.100f), a.cigRed);
            CreatePrimitivePart("CigPack_LabelCrest", PrimitiveType.Cube, holder.transform,
                new Vector3(0f, 0.055f, 0.051f), Vector3.zero, new Vector3(0.072f, 0.050f, 0.008f), a.cigGold);

            // Gold foil inner liner visible at the top opening
            CreatePrimitivePart("CigPack_GoldFoil", PrimitiveType.Cube, holder.transform,
                new Vector3(0f, 0.125f, 0f), Vector3.zero, new Vector3(0.168f, 0.028f, 0.084f), a.cigGold);

            // 3 tiny cigarette sticks peeking out
            float[] xs = { -0.044f, 0.002f, 0.046f };
            float[] heights = { 0.048f, 0.064f, 0.042f };
            for (int i = 0; i < 3; i++)
            {
                float h = heights[i];
                CreatePrimitivePart("CigStick_Paper_" + i, PrimitiveType.Cylinder, holder.transform,
                    new Vector3(xs[i], 0.132f + h * 0.5f, 0.010f * (i - 1)), Vector3.zero, new Vector3(0.024f, h * 0.5f, 0.024f), a.cigPaper);
                CreatePrimitivePart("CigStick_Filter_" + i, PrimitiveType.Cylinder, holder.transform,
                    new Vector3(xs[i], 0.132f + h + 0.010f, 0.010f * (i - 1)), Vector3.zero, new Vector3(0.024f, 0.012f, 0.024f), a.cigFilter);
            }

            // Flip-top red lid hinged open at the back edge
            GameObject lidPivot = new GameObject("CigPack_LidPivot");
            lidPivot.transform.SetParent(holder.transform, false);
            lidPivot.transform.localPosition = new Vector3(0f, 0.122f, -0.048f);
            lidPivot.transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);
            CreatePrimitivePart("CigPack_LidFlap", PrimitiveType.Cube, lidPivot.transform,
                new Vector3(0f, 0.036f, 0.048f), Vector3.zero, new Vector3(0.184f, 0.072f, 0.098f), a.cigRed);

            return body;
        }

        // ---- 3. Folded Broadsheet Newspaper: layered paper sheets + fold crease + textured masthead/columns ----
        private static Renderer BuildNewspaper(Transform root, PropAssetSet a)
        {
            // Bottom folded layer (aged cream paper edges)
            CreatePrimitivePart("Newspaper_BottomLayer", PrimitiveType.Cube, root,
                new Vector3(0f, -0.024f, 0f), new Vector3(0f, 0f, 0f), new Vector3(0.46f, 0.022f, 0.34f), a.newsEdge);
            // Middle offset page edge for visible stacked sheet thickness
            CreatePrimitivePart("Newspaper_MidLayer", PrimitiveType.Cube, root,
                new Vector3(0.008f, -0.008f, -0.006f), new Vector3(0f, 2.5f, 0f), new Vector3(0.45f, 0.016f, 0.33f), a.newsEdge);
            // Top printed broadsheet face (uses procedural Storybook newsprint texture)
            Renderer top = CreatePrimitivePart("Newspaper_TopPrinted", PrimitiveType.Cube, root,
                new Vector3(0f, 0.008f, 0f), Vector3.zero, new Vector3(0.44f, 0.014f, 0.32f), a.newsPrint);

            // Center fold crease spine bar
            CreatePrimitivePart("Newspaper_FoldCrease", PrimitiveType.Cube, root,
                new Vector3(0f, 0.016f, 0f), Vector3.zero, new Vector3(0.016f, 0.006f, 0.324f), a.newsInk);

            // Clean thin yellow outline around the folded bundle
            CreatePrimitivePart("Outline_Newspaper", PrimitiveType.Cube, root,
                new Vector3(0f, -0.008f, 0f), Vector3.zero, new Vector3(0.50f, 0.068f, 0.38f), a.outline);

            return top;
        }

        private static Renderer CreateMeshPart(string name, Mesh mesh, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mr;
        }

        private static Renderer CreatePrimitivePart(string name, PrimitiveType shape, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(shape);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        // ---- Asset Generation & Caching ----

        private static PropAssetSet EnsureAssets()
        {
            EnsureFolder("Assets/_Project/Art", "Props");
            GenerateNewspaperTexture(NewspaperTexPath, 512);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            TextureImporter imp = AssetImporter.GetAtPath(NewspaperTexPath) as TextureImporter;
            if (imp != null)
            {
                imp.sRGBTexture = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.maxTextureSize = 512;
                imp.SaveAndReimport();
            }

            Texture2D newsTex = AssetDatabase.LoadAssetAtPath<Texture2D>(NewspaperTexPath);

            PropAssetSet set = new PropAssetSet
            {
                cupMesh = GetOrCreateTaperedMesh(PropsArtFolder + "/Mesh_Coffee_Cup.asset", 0.082f, 0.116f, 0.255f, 18),
                sleeveMesh = GetOrCreateTaperedMesh(PropsArtFolder + "/Mesh_Coffee_Sleeve.asset", 0.098f, 0.111f, 0.098f, 18, 0.078f),
                lidRimMesh = GetOrCreateTaperedMesh(PropsArtFolder + "/Mesh_Coffee_LidRim.asset", 0.126f, 0.128f, 0.024f, 18),
                lidCapMesh = GetOrCreateTaperedMesh(PropsArtFolder + "/Mesh_Coffee_LidCap.asset", 0.118f, 0.102f, 0.020f, 18),

                coffeeCup = GetOrCreateLitMat("Mat_Prop_CoffeeCup", new Color(0.95f, 0.90f, 0.82f, 1f), 0.18f),
                coffeeSleeve = GetOrCreateLitMat("Mat_Prop_CoffeeSleeve", new Color(0.62f, 0.41f, 0.24f, 1f), 0.08f),
                coffeeLid = GetOrCreateLitMat("Mat_Prop_CoffeeLid", new Color(0.18f, 0.13f, 0.11f, 1f), 0.25f),
                coffeeSip = GetOrCreateLitMat("Mat_Prop_CoffeeSip", new Color(0.06f, 0.04f, 0.03f, 1f), 0.35f),

                cigRed = GetOrCreateLitMat("Mat_Prop_CigRed", new Color(0.74f, 0.14f, 0.14f, 1f), 0.18f),
                cigCream = GetOrCreateLitMat("Mat_Prop_CigCream", new Color(0.95f, 0.91f, 0.81f, 1f), 0.14f),
                cigGold = GetOrCreateLitMat("Mat_Prop_CigGold", new Color(0.90f, 0.74f, 0.32f, 1f), 0.58f, 0.72f),
                cigPaper = GetOrCreateLitMat("Mat_Prop_CigPaper", new Color(0.96f, 0.95f, 0.92f, 1f), 0.08f),
                cigFilter = GetOrCreateLitMat("Mat_Prop_CigFilter", new Color(0.82f, 0.56f, 0.28f, 1f), 0.10f),

                newsPrint = GetOrCreateLitMat("Mat_Prop_NewspaperPrint", Color.white, 0.06f, 0f, newsTex),
                newsEdge = GetOrCreateLitMat("Mat_Prop_NewspaperEdge", new Color(0.82f, 0.77f, 0.67f, 1f), 0.04f),
                newsInk = GetOrCreateLitMat("Mat_Prop_NewspaperInk", new Color(0.24f, 0.21f, 0.19f, 1f), 0.06f),

                outline = GetOrCreateOutlineMaterial(),
                highlight = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mat_Item_Highlight.mat")
            };

            AssetDatabase.SaveAssets();
            return set;
        }

        private static Mesh GetOrCreateTaperedMesh(string path, float rBottom, float rTop, float height, int segs, float yOffset = 0f)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();

            int vertCount = segs * 4 + 2;
            Vector3[] verts = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[segs * 12];

            // Side rings (bottom + top)
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts[i] = new Vector3(ca * rBottom, yOffset, sa * rBottom);
                uvs[i] = new Vector2(i / (float)segs, 0f);
                verts[segs + i] = new Vector3(ca * rTop, yOffset + height, sa * rTop);
                uvs[segs + i] = new Vector2(i / (float)segs, 1f);
            }

            // Cap rings (bottom + top)
            int botCenter = segs * 4;
            int topCenter = segs * 4 + 1;
            verts[botCenter] = new Vector3(0f, yOffset, 0f);
            verts[topCenter] = new Vector3(0f, yOffset + height, 0f);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts[segs * 2 + i] = new Vector3(ca * rBottom, yOffset, sa * rBottom);
                verts[segs * 3 + i] = new Vector3(ca * rTop, yOffset + height, sa * rTop);
            }

            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int n = (i + 1) % segs;
                // Side quad
                tris[ti++] = i; tris[ti++] = segs + i; tris[ti++] = segs + n;
                tris[ti++] = i; tris[ti++] = segs + n; tris[ti++] = n;
                // Bottom cap
                tris[ti++] = botCenter; tris[ti++] = segs * 2 + i; tris[ti++] = segs * 2 + n;
                // Top cap
                tris[ti++] = topCenter; tris[ti++] = segs * 3 + n; tris[ti++] = segs * 3 + i;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void GenerateNewspaperTexture(string path, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color paper = new Color(0.92f, 0.88f, 0.78f, 1f);
            Color paperDark = new Color(0.84f, 0.79f, 0.69f, 1f);
            Color ink = new Color(0.14f, 0.12f, 0.11f, 1f);
            Color inkSoft = new Color(0.32f, 0.28f, 0.25f, 1f);
            Color photo = new Color(0.46f, 0.42f, 0.36f, 1f);
            Color redAccent = new Color(0.68f, 0.18f, 0.16f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Subtle warm paper grain & center fold shading
                    float grain = Mathf.Sin(x * 0.19f) * Mathf.Cos(y * 0.23f) * 0.015f;
                    float foldDist = Mathf.Abs(x - size * 0.5f) / (size * 0.06f);
                    float foldShade = Mathf.Clamp01(foldDist);
                    Color c = Color.Lerp(paperDark, paper, foldShade);
                    c.r += grain; c.g += grain; c.b += grain;
                    tex.SetPixel(x, y, c);
                }
            }

            // Outer frame rule
            FillRect(tex, 18, 18, size - 36, 6, ink);
            FillRect(tex, 18, size - 24, size - 36, 6, ink);
            FillRect(tex, 18, 18, 6, size - 36, ink);
            FillRect(tex, size - 24, 18, 6, size - 36, ink);

            // Bold Masthead Banner (top)
            FillRect(tex, 32, size - 98, size - 64, 58, ink);
            FillRect(tex, 42, size - 88, size - 84, 38, paper);
            FillRect(tex, 64, size - 78, size - 128, 18, ink);
            FillRect(tex, 32, size - 110, size - 64, 6, redAccent);

            // Big headline bars
            FillRect(tex, 36, size - 166, size - 72, 22, ink);
            FillRect(tex, 36, size - 196, (int)(size * 0.58f), 16, ink);

            // Halftone sepia photo box (right side)
            int px = (int)(size * 0.55f), py = 126, pw = 186, ph = 158;
            FillRect(tex, px, py, pw, ph, ink);
            FillRect(tex, px + 6, py + 6, pw - 12, ph - 12, photo);
            FillRect(tex, px + 26, py + 42, 64, 88, inkSoft);
            FillRect(tex, px + 104, py + 24, 58, 62, paperDark);

            // Column text lines (left + bottom)
            for (int row = 0; row < 16; row++)
            {
                int ly = size - 224 - row * 18;
                if (ly < 38) break;
                int lw1 = (row % 4 == 3) ? 160 : 210;
                FillRect(tex, 36, ly, lw1, 7, inkSoft);
                if (ly < py - 18)
                {
                    int lw2 = (row % 3 == 2) ? 140 : 186;
                    FillRect(tex, px, ly, lw2, 7, inkSoft);
                }
            }

            tex.Apply();
            File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), path), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void FillRect(Texture2D tex, int x0, int y0, int w, int h, Color c)
        {
            int x1 = Mathf.Clamp(x0 + w, 0, tex.width);
            int y1 = Mathf.Clamp(y0 + h, 0, tex.height);
            x0 = Mathf.Clamp(x0, 0, tex.width);
            y0 = Mathf.Clamp(y0, 0, tex.height);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    tex.SetPixel(x, y, c);
        }

        private static Material GetOrCreateLitMat(string name, Color color, float smoothness, float metallic = 0f, Texture2D mainTex = null)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) throw new InvalidOperationException("URP Lit shader not found.");
                m = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (mainTex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", mainTex);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material GetOrCreateOutlineMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(OutlineMatPath);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) throw new InvalidOperationException("URP Unlit shader not found.");
                m = new Material(sh) { name = "Mat_Item_Outline" };
                AssetDatabase.CreateAsset(m, OutlineMatPath);
            }
            Color c = new Color(1f, 0.86f, 0.08f, 1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 1f);
            m.doubleSidedGI = false;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(full)) AssetDatabase.CreateFolder(parent, child);
        }
    }
}
