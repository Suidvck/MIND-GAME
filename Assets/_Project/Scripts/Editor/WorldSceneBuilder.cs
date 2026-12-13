using System;
using System.Collections.Generic;
using System.IO;
using MindGame.Core;
using MindGame.Gameplay;
using MindGame.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MindGame.Editor
{
    /// <summary>
    /// Constructs the Semi-Open-World Cold War Town District & Back Alley 3D placeholder environment,
    /// URP Lit materials, diegetic NPC/Player visual rigs, mood lighting, and full Gameplay/World wiring.
    /// </summary>
    public static class WorldSceneBuilder
    {
        public const string MaterialsFolder = "Assets/_Project/Materials";
        public const string ScenesFolder = "Assets/_Project/Scenes";
        public const string SceneAssetPath = ScenesFolder + "/MindGame.unity";
        public const string UrpLitShaderName = "Universal Render Pipeline/Lit";

        public const int MaxTriangleBudget = 30000;
        public const int MaxRendererBudget = 180;
        public const int MaxUniqueMaterialBudget = 40;

        private enum ResidentHeadgearStyle
        {
            FlatCap = 0,
            Beret = 1,
            Fedora = 2,
            PeakedCap = 3,
            BrimmedHat = 4,
            ConductorCap = 5
        }

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int MetallicPropId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessPropId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SurfacePropId = Shader.PropertyToID("_Surface");
        private static readonly int BlendPropId = Shader.PropertyToID("_Blend");
        private static readonly int BlendPreserveSpecPropId = Shader.PropertyToID("_BlendModePreserveSpecular");
        private static readonly int SrcBlendPropId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendPropId = Shader.PropertyToID("_DstBlend");
        private static readonly int SrcBlendAlphaPropId = Shader.PropertyToID("_SrcBlendAlpha");
        private static readonly int DstBlendAlphaPropId = Shader.PropertyToID("_DstBlendAlpha");
        private static readonly int ZWritePropId = Shader.PropertyToID("_ZWrite");
        private static readonly int CullPropId = Shader.PropertyToID("_Cull");
        private static readonly int AlphaClipPropId = Shader.PropertyToID("_AlphaClip");

        private static readonly string[] ManagedWorldRootNames =
        {
            "[Systems]",
            "Main Camera",
            "[World_Checkpoint]",
            "[World_Town]",
            "[World_Door]",
            "[World_Backroom]",
            "[World_BackAlley]"
        };

        private sealed class MaterialPalette
        {
            public Material TownCobble;
            public Material TownMasonry;
            public Material FountainStone;
            public Material FountainWater;
            public Material CafeFacade;
            public Material WoodCounter;
            public Material HatTrim;
            public Material LampFixture;

            public Material DividerWall;
            public Material SteelDoor;
            public Material LampLockedRed;
            public Material LampUnlockedGreen;

            public Material BackroomFloor;
            public Material BackroomWall;
            public Material ArenaMarker;

            public Material ItemCoffee;
            public Material ItemNewspaper;
            public Material ItemCigarette;
            public Material ItemHighlight;

            public Material PlayerGuard;
            public Material NpcHead;
            public Material NpcCoatDefault;
            public Material CoatIvan;
            public Material CoatNadia;
            public Material CoatViktor;
            public Material CoatBoris;
            public Material CoatElena;
            public Material CoatDmitri;
            public Material VisionConeNormal;
            public Material VisionConeDistracted;
            public Material VisionConeAlerted;
            public Material StealthRingCyan;
            public Material SuspicionAmber;
            public Material SuspicionRed;
            public Material DistractedGreen;

            public Material WeaponSteel;
            public Material ShieldIdle;
            public Material ShieldBlock;
            public Material EnemyCoatDefault;
            public Material EnemyWeapon;
            public Material TelegraphNormal;
            public Material TelegraphBoosted;
        }

        private sealed class NpcSceneBuildResult
        {
            public TownNpcAgent Agent;
            public TownNpcVisualRig VisualRig;
        }

        /// <summary>
        /// Standalone batchmode / MenuItem helper that generates assets, builds the Town District & Back Alley
        /// into a fresh scene, saves MindGame.unity, and registers it in EditorBuildSettings.
        /// </summary>
        [MenuItem("MindGame/Build World Scene")]
        public static void BuildAndSaveWorldScene()
        {
            PrototypeAssetGenerator.GenerateDefaultAssets();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildWorldIntoActiveScene();

            EnsureFolder(ScenesFolder);
            if (!EditorSceneManager.SaveScene(scene, SceneAssetPath))
            {
                throw new InvalidOperationException($"[WorldSceneBuilder] Failed to save scene to {SceneAssetPath}.");
            }

            MindGameSceneBuildSettings.ConfigureEditorBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[WorldSceneBuilder] Built and saved {SceneAssetPath} cleanly.");
        }

        [MenuItem("MindGame/Apply Player Villager Rig to Current Scene")]
        public static void ApplyPlayerVillagerRigToCurrentScene()
        {
            EditorSceneManager.OpenScene(SceneAssetPath, OpenSceneMode.Single);
            GameObject playerObject = GameObject.Find("TownPlayer");
            if (playerObject == null)
            {
                throw new InvalidOperationException("[WorldSceneBuilder] TownPlayer was not found in the open scene.");
            }

            TownPlayerController controller = playerObject.GetComponent<TownPlayerController>();
            if (controller == null)
            {
                throw new InvalidOperationException("[WorldSceneBuilder] TownPlayerController was not found on TownPlayer.");
            }

            Transform model = playerObject.transform.Find("Player_Villager_Rigged");
            if (model == null)
            {
                GameObject imported = InstantiatePlayerVillager(playerObject.transform,
                    CreateOrUpdateMaterialPalette(Shader.Find(UrpLitShaderName)));
                if (imported == null) throw new InvalidOperationException("[WorldSceneBuilder] Villager GLB could not be loaded.");
                model = imported.transform;
            }

            MaterialPalette palette = CreateOrUpdateMaterialPalette(Shader.Find(UrpLitShaderName));
            RemapNpcMaterials(model.gameObject, palette);

            Transform hand = model.Find("Hips/Spine/Spine1/Spine2/RightShoulder/RightArm/RightForeArm/RightHand");
            Transform oldHand = playerObject.transform.Find("TorsoPivot/RightArmPivot/RightHandAnchor");
            if (hand != null && oldHand != null)
            {
                for (int i = oldHand.childCount - 1; i >= 0; i--)
                {
                    Transform held = oldHand.GetChild(i);
                    ReparentHeldVisual(held, hand);
                }
            }

            Transform torso = playerObject.transform.Find("TorsoPivot");
            Transform head = playerObject.transform.Find("HeadPivot");
            Transform arm = playerObject.transform.Find("TorsoPivot/RightArmPivot");
            if (torso != null)
            {
                Renderer[] fallbackRenderers = torso.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < fallbackRenderers.Length; i++)
                {
                    Renderer renderer = fallbackRenderers[i];
                    if (renderer != null && !renderer.transform.name.StartsWith("Held", StringComparison.Ordinal))
                    {
                        renderer.enabled = false;
                    }
                }
            }

            VillagerLocomotionRig locomotion = playerObject.GetComponent<VillagerLocomotionRig>();
            if (locomotion == null) locomotion = playerObject.AddComponent<VillagerLocomotionRig>();
            locomotion.Configure(model, controller);

            Renderer[] modelRenderers = model.GetComponentsInChildren<Renderer>(true);
            PlayerVisualRig visualRig = playerObject.GetComponent<PlayerVisualRig>();
            if (visualRig != null)
            {
                Transform coffee = hand != null ? hand.Find("HeldCoffee") : null;
                Transform cigarette = hand != null ? hand.Find("HeldCigarette") : null;
                Transform newspaper = hand != null ? hand.Find("HeldNewspaper") : null;
                visualRig.ConfigureReferences(controller, torso, head, arm,
                    coffee != null ? coffee.gameObject : null,
                    cigarette != null ? cigarette.gameObject : null,
                    newspaper != null ? newspaper.gameObject : null,
                    modelRenderers);
            }

            TownPropInteractable[] props = UnityEngine.Object.FindObjectsByType<TownPropInteractable>(FindObjectsSortMode.None);
            for (int i = 0; i < props.Length; i++)
            {
                TownPropInteractable prop = props[i];
                if (prop == null || prop.GetComponent<Collider>() != null) continue;
                Renderer mesh = prop.GetComponentInChildren<Renderer>(true);
                if (mesh == null) continue;
                BoxCollider collider = prop.gameObject.AddComponent<BoxCollider>();
                collider.center = mesh.transform.localPosition;
                collider.size = mesh.transform.localScale;
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene()))
            {
                throw new InvalidOperationException("[WorldSceneBuilder] Failed to save the updated player rig scene.");
            }

            Debug.Log($"[WorldSceneBuilder] Applied villager rig and pickup colliders to {SceneAssetPath}.");
        }

        /// <summary>
        /// Populates the active scene with the Semi-Open-World Cold War Town District, Back Alley,
        /// URP Lit materials, diegetic rigs, lighting rig, and wired Gameplay/World references.
        /// </summary>
        public static void BuildWorldIntoActiveScene()
        {
            Shader urpLit = Shader.Find(UrpLitShaderName);
            if (urpLit == null)
            {
                throw new InvalidOperationException($"[WorldSceneBuilder] Required shader '{UrpLitShaderName}' could not be found.");
            }

            MaterialPalette mats = CreateOrUpdateMaterialPalette(urpLit);

            NpcQueueConfigSO townConfig = AssetDatabase.LoadAssetAtPath<NpcQueueConfigSO>(PrototypeAssetGenerator.TownDistrictConfigAssetPath);
            CombatConfigSO combatConfig = AssetDatabase.LoadAssetAtPath<CombatConfigSO>(PrototypeAssetGenerator.CombatConfigAssetPath);
            ChapterCatalogSO chapterCatalog = AssetDatabase.LoadAssetAtPath<ChapterCatalogSO>(PrototypeAssetGenerator.ChapterCatalogAssetPath);
            if (townConfig == null || combatConfig == null || chapterCatalog == null)
            {
                PrototypeAssetGenerator.GenerateDefaultAssets();
                townConfig = AssetDatabase.LoadAssetAtPath<NpcQueueConfigSO>(PrototypeAssetGenerator.TownDistrictConfigAssetPath);
                combatConfig = AssetDatabase.LoadAssetAtPath<CombatConfigSO>(PrototypeAssetGenerator.CombatConfigAssetPath);
                chapterCatalog = AssetDatabase.LoadAssetAtPath<ChapterCatalogSO>(PrototypeAssetGenerator.ChapterCatalogAssetPath);
            }

            if (townConfig == null || combatConfig == null || chapterCatalog == null)
            {
                throw new InvalidOperationException("[WorldSceneBuilder] Missing required TownDistrictConfig.asset, CombatConfig.asset, or ChapterCatalog.asset in Assets/_Project/Data/Config/.");
            }

            Scene activeScene = SceneManager.GetActiveScene();
            DestroyExistingWorldRoots(activeScene);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.21f, 0.28f, 1f);
            RenderSettings.fog = false;

            // 1. [Systems]
            GameObject systemsGo = new GameObject("[Systems]");
            TownMissionSessionController sessionController = systemsGo.AddComponent<TownMissionSessionController>();
            TownInteractionController interactionController = systemsGo.AddComponent<TownInteractionController>();
            StealthExtractionController stealthController = systemsGo.AddComponent<StealthExtractionController>();
            CutsceneDirectorController cutsceneDirector = systemsGo.AddComponent<CutsceneDirectorController>();
            BackroomCombatController combatController = systemsGo.AddComponent<BackroomCombatController>();

            // 2. Main Camera
            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.SetPositionAndRotation(new Vector3(0.0f, 3.37f, -16.50f), Quaternion.Euler(22.0f, 0.0f, 0.0f));
            Camera mainCam = cameraGo.AddComponent<Camera>();
            mainCam.fieldOfView = 54f;
            mainCam.nearClipPlane = 0.1f;
            mainCam.farClipPlane = 120f;
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.043f, 0.063f, 0.094f, 1f);
            cameraGo.AddComponent<AudioListener>();
            UniversalAdditionalCameraData urpCamData = cameraGo.GetComponent<UniversalAdditionalCameraData>();
            if (urpCamData == null)
            {
                urpCamData = cameraGo.AddComponent<UniversalAdditionalCameraData>();
            }
            urpCamData.renderShadows = true;
            urpCamData.renderPostProcessing = false;
            TownCameraController townCameraController = cameraGo.AddComponent<TownCameraController>();

            // 3. [World_Town]
            GameObject townRoot = new GameObject("[World_Town]");
            TownLightingController townLightingController = townRoot.AddComponent<TownLightingController>();

            CreatePrimitive("TownGround", PrimitiveType.Cube, townRoot.transform,
                new Vector3(-1.0f, -0.1f, 0.0f), new Vector3(28.0f, 0.2f, 30.0f), mats.TownCobble, true);

            // Central Fountain (0, 0, 0)
            GameObject fountainRoot = new GameObject("CentralFountain");
            fountainRoot.transform.SetParent(townRoot.transform, false);
            CreatePrimitive("FountainBasin", PrimitiveType.Cube, fountainRoot.transform,
                new Vector3(0.0f, 0.325f, 0.0f), new Vector3(3.4f, 0.65f, 3.4f), mats.FountainStone, true);
            CreatePrimitive("FountainWater", PrimitiveType.Cube, fountainRoot.transform,
                new Vector3(0.0f, 0.66f, 0.0f), new Vector3(3.0f, 0.04f, 3.0f), mats.FountainWater, false, false);
            CreatePrimitive("FountainPillar", PrimitiveType.Cylinder, fountainRoot.transform,
                new Vector3(0.0f, 1.30f, 0.0f), new Vector3(0.85f, 1.30f, 0.85f), mats.FountainStone, true);
            CreatePrimitive("FountainCap", PrimitiveType.Cube, fountainRoot.transform,
                new Vector3(0.0f, 2.65f, 0.0f), new Vector3(1.15f, 0.18f, 1.15f), mats.FountainStone, false);

            // West Kafe Zarya + Coffee Prop
            GameObject cafeRoot = new GameObject("WestKafeZarya");
            cafeRoot.transform.SetParent(townRoot.transform, false);
            CreatePrimitive("CafeFacade", PrimitiveType.Cube, cafeRoot.transform,
                new Vector3(-14.2f, 2.0f, 0.5f), new Vector3(1.0f, 4.0f, 8.6f), mats.CafeFacade, true);
            CreatePrimitive("CafeAwning", PrimitiveType.Cube, cafeRoot.transform,
                new Vector3(-13.1f, 3.3f, 0.5f), new Vector3(1.6f, 0.18f, 8.2f), mats.HatTrim, false);
            CreatePrimitive("CafeCounter", PrimitiveType.Cube, cafeRoot.transform,
                new Vector3(-10.5f, 0.55f, 0.5f), new Vector3(1.4f, 1.1f, 3.6f), mats.WoodCounter, true);

            TownPropInteractable coffeeProp = CreateTownProp(
                "TownProp_Coffee",
                "CoffeeMesh",
                cafeRoot.transform,
                ShelfItemType.Coffee,
                "กาแฟร้อน",
                new Vector3(-10.0f, 0.09f, 0.5f),
                PrimitiveType.Cylinder,
                new Vector3(0.18f, 0.09f, 0.18f),
                mats.ItemCoffee,
                mats.ItemHighlight);

            CreateCafeTable("CafeTable_South", cafeRoot.transform, new Vector3(-8.5f, 0.0f, -2.0f), mats.WoodCounter);
            CreateCafeTable("CafeTable_North", cafeRoot.transform, new Vector3(-8.5f, 0.0f, 3.0f), mats.WoodCounter);

            // North Newsstand + Newspaper Prop + Benches
            GameObject newsstandRoot = new GameObject("NorthNewsstand");
            newsstandRoot.transform.SetParent(townRoot.transform, false);
            CreatePrimitive("NewsstandBooth", PrimitiveType.Cube, newsstandRoot.transform,
                new Vector3(0.0f, 1.2f, 12.2f), new Vector3(4.0f, 2.4f, 1.8f), mats.TownMasonry, true);
            CreatePrimitive("NewsstandRoof", PrimitiveType.Cube, newsstandRoot.transform,
                new Vector3(0.0f, 2.48f, 11.7f), new Vector3(4.4f, 0.18f, 2.8f), mats.HatTrim, false);
            CreatePrimitive("NewsstandCounter", PrimitiveType.Cube, newsstandRoot.transform,
                new Vector3(0.0f, 0.55f, 10.6f), new Vector3(3.6f, 1.1f, 0.8f), mats.WoodCounter, true);

            TownPropInteractable newspaperProp = CreateTownProp(
                "TownProp_Newspaper",
                "NewspaperMesh",
                newsstandRoot.transform,
                ShelfItemType.Newspaper,
                "หนังสือพิมพ์รายวัน",
                new Vector3(0.0f, 0.04f, 10.4f),
                PrimitiveType.Cube,
                new Vector3(0.36f, 0.08f, 0.28f),
                mats.ItemNewspaper,
                mats.ItemHighlight);

            CreateParkBench("ParkBench_West", newsstandRoot.transform, new Vector3(-5.0f, 0.0f, 9.5f), mats.WoodCounter);
            CreateParkBench("ParkBench_East", newsstandRoot.transform, new Vector3(5.0f, 0.0f, 9.5f), mats.WoodCounter);

            // South-West Tobacco Kiosk + Cigarette Prop
            GameObject tobaccoRoot = new GameObject("SouthWestTobaccoKiosk");
            tobaccoRoot.transform.SetParent(townRoot.transform, false);
            CreatePrimitive("TobaccoBooth", PrimitiveType.Cube, tobaccoRoot.transform,
                new Vector3(-10.5f, 1.1f, -10.5f), new Vector3(3.2f, 2.2f, 3.2f), mats.TownMasonry, true);
            CreatePrimitive("TobaccoRoof", PrimitiveType.Cube, tobaccoRoot.transform,
                new Vector3(-10.5f, 2.28f, -10.3f), new Vector3(3.6f, 0.18f, 3.6f), mats.HatTrim, false);
            CreatePrimitive("TobaccoCounter", PrimitiveType.Cube, tobaccoRoot.transform,
                new Vector3(-8.6f, 0.55f, -9.8f), new Vector3(0.9f, 1.1f, 2.4f), mats.WoodCounter, true);

            TownPropInteractable cigaretteProp = CreateTownProp(
                "TownProp_Cigarette",
                "CigaretteMesh",
                tobaccoRoot.transform,
                ShelfItemType.Cigarette,
                "ซองบุหรี่",
                new Vector3(-6.5f, 0.05f, -9.8f),
                PrimitiveType.Cube,
                new Vector3(0.18f, 0.10f, 0.12f),
                mats.ItemCigarette,
                mats.ItemHighlight);

            // Perimeter Cold War Masonry Facades + Streetlamps
            GameObject perimeterRoot = new GameObject("PerimeterFacades");
            perimeterRoot.transform.SetParent(townRoot.transform, false);
            CreatePrimitive("Wall_North", PrimitiveType.Cube, perimeterRoot.transform,
                new Vector3(0.0f, 2.6f, 14.8f), new Vector3(29.6f, 5.2f, 0.4f), mats.TownMasonry, true);
            CreatePrimitive("Wall_South", PrimitiveType.Cube, perimeterRoot.transform,
                new Vector3(0.0f, 2.6f, -14.8f), new Vector3(29.6f, 5.2f, 0.4f), mats.TownMasonry, true);
            CreatePrimitive("Wall_West", PrimitiveType.Cube, perimeterRoot.transform,
                new Vector3(-14.8f, 2.6f, 0.0f), new Vector3(0.4f, 5.2f, 30.0f), mats.TownMasonry, true);

            CreateStreetlamp("Streetlamp_SW", perimeterRoot.transform, new Vector3(-5.5f, 0.0f, -5.5f), mats.HatTrim, mats.LampFixture);
            CreateStreetlamp("Streetlamp_SE", perimeterRoot.transform, new Vector3(5.5f, 0.0f, -5.5f), mats.HatTrim, mats.LampFixture);
            CreateStreetlamp("Streetlamp_NW", perimeterRoot.transform, new Vector3(-5.5f, 0.0f, 5.5f), mats.HatTrim, mats.LampFixture);
            CreateStreetlamp("Streetlamp_NE", perimeterRoot.transform, new Vector3(5.5f, 0.0f, 5.5f), mats.HatTrim, mats.LampFixture);

            // Player Spawn & TownPlayer
            Transform playerSpawn = CreateMarker("PlayerSpawn", townRoot.transform, new Vector3(0.0f, 0.0f, -11.5f), Quaternion.identity);
            GameObject townPlayerGo = BuildTownPlayer(
                townRoot.transform,
                mats,
                out TownPlayerController playerController,
                out PlayerVisualRig playerVisualRig);

            // 6 Simultaneous Residents (Ivan, Nadia, Viktor, Boris, Elena, Dmitri)
            NpcSceneBuildResult ivan = BuildTownNpc(
                "NPC_Ivan",
                townRoot.transform,
                new Vector3(-7.2f, 0.0f, 1.2f),
                90.0f,
                mats.CoatIvan,
                ResidentHeadgearStyle.FlatCap,
                0.025f,
                mats);
            NpcSceneBuildResult nadia = BuildTownNpc(
                "NPC_Nadia",
                townRoot.transform,
                new Vector3(1.8f, 0.0f, 8.2f),
                180.0f,
                mats.CoatNadia,
                ResidentHeadgearStyle.Beret,
                0.031f,
                mats);
            NpcSceneBuildResult viktor = BuildTownNpc(
                "NPC_Viktor",
                townRoot.transform,
                new Vector3(5.8f, 0.0f, 0.5f),
                -135.0f,
                mats.CoatViktor,
                ResidentHeadgearStyle.Fedora,
                1.50f,
                mats);
            NpcSceneBuildResult boris = BuildTownNpc(
                "NPC_Boris",
                townRoot.transform,
                new Vector3(4.5f, 0.0f, -8.5f),
                -45.0f,
                mats.CoatBoris,
                ResidentHeadgearStyle.PeakedCap,
                1.50f,
                mats);
            NpcSceneBuildResult elena = BuildTownNpc(
                "NPC_Elena",
                townRoot.transform,
                new Vector3(8.6f, 0.0f, 7.4f),
                -145.0f,
                mats.CoatElena,
                ResidentHeadgearStyle.BrimmedHat,
                1.50f,
                mats);
            NpcSceneBuildResult dmitri = BuildTownNpc(
                "NPC_Dmitri",
                townRoot.transform,
                new Vector3(-4.8f, 0.0f, -7.8f),
                35.0f,
                mats.CoatDmitri,
                ResidentHeadgearStyle.ConductorCap,
                1.50f,
                mats);

            // Town Lighting (Strictly 1 active directional light shadow caster)
            GameObject lightingContainer = new GameObject("Lighting");
            lightingContainer.transform.SetParent(townRoot.transform, false);

            Light townDirectionalLight = CreateLight(
                "Light_TownTwilightDirectional",
                lightingContainer.transform,
                LightType.Directional,
                new Vector3(0.0f, 12.0f, 0.0f),
                Quaternion.Euler(46f, -32f, 0f),
                new Color(0.64f, 0.76f, 0.90f, 1f),
                1.15f,
                100f,
                60f,
                30f,
                LightShadows.Soft,
                0.72f);

            Light townPlazaFillLight = CreateLight(
                "Light_TownPlazaFill",
                lightingContainer.transform,
                LightType.Point,
                new Vector3(0.0f, 7.5f, -1.0f),
                Quaternion.identity,
                new Color(0.76f, 0.84f, 0.94f, 1f),
                9.0f,
                28.0f,
                60f,
                30f,
                LightShadows.None,
                0.0f);

            // 4. [World_Door]
            GameObject doorRoot = new GameObject("[World_Door]");
            CreatePrimitive("DividerWall_South", PrimitiveType.Cube, doorRoot.transform,
                new Vector3(13.0f, 2.2f, -8.1f), new Vector3(0.4f, 4.4f, 13.4f), mats.DividerWall, true);
            CreatePrimitive("DividerWall_North", PrimitiveType.Cube, doorRoot.transform,
                new Vector3(13.0f, 2.2f, 8.1f), new Vector3(0.4f, 4.4f, 13.4f), mats.DividerWall, true);
            CreatePrimitive("DividerWall_Header", PrimitiveType.Cube, doorRoot.transform,
                new Vector3(13.0f, 3.6f, 0.0f), new Vector3(0.4f, 1.6f, 2.8f), mats.DividerWall, true);

            GameObject lockableDoorGo = new GameObject("LockableDoor");
            lockableDoorGo.transform.SetParent(doorRoot.transform, false);
            lockableDoorGo.transform.localPosition = new Vector3(13.0f, 0.0f, 0.0f);
            LockableDoorController doorController = lockableDoorGo.AddComponent<LockableDoorController>();

            GameObject doorHingePivot = new GameObject("DoorHingePivot");
            doorHingePivot.transform.SetParent(lockableDoorGo.transform, false);
            doorHingePivot.transform.localPosition = new Vector3(0.0f, 0.0f, 1.3f);

            Renderer doorSlabRenderer = CreatePrimitive("DoorSlab", PrimitiveType.Cube, doorHingePivot.transform,
                new Vector3(0.0f, 1.4f, -1.3f), new Vector3(0.3f, 2.8f, 2.6f), mats.SteelDoor, true);
            Collider doorCollider = doorSlabRenderer.GetComponent<Collider>();

            Renderer lockIndicatorRenderer = CreatePrimitive("LockIndicatorLamp", PrimitiveType.Cube, lockableDoorGo.transform,
                new Vector3(0.0f, 3.15f, 0.0f), new Vector3(0.55f, 0.24f, 0.65f), mats.LampLockedRed, false, false);

            Renderer escortGateBeaconRenderer = CreatePrimitive(
                "EscortGateBeacon",
                PrimitiveType.Cylinder,
                lockableDoorGo.transform,
                new Vector3(0.0f, 3.65f, 0.0f),
                new Vector3(0.32f, 0.35f, 0.32f),
                mats.LampUnlockedGreen,
                false,
                false);
            escortGateBeaconRenderer.gameObject.SetActive(false);

            // 5. [World_BackAlley]
            GameObject backAlleyRoot = new GameObject("[World_BackAlley]");
            CreatePrimitive("BackAlleyGround", PrimitiveType.Cube, backAlleyRoot.transform,
                new Vector3(19.0f, -0.1f, 0.0f), new Vector3(12.0f, 0.2f, 11.0f), mats.BackroomFloor, true);

            CreatePrimitive("ArenaBorder_North", PrimitiveType.Cube, backAlleyRoot.transform,
                new Vector3(19.0f, 0.005f, 4.2f), new Vector3(10.1f, 0.01f, 0.10f), mats.ArenaMarker, false, false);
            CreatePrimitive("ArenaBorder_South", PrimitiveType.Cube, backAlleyRoot.transform,
                new Vector3(19.0f, 0.005f, -4.2f), new Vector3(10.1f, 0.01f, 0.10f), mats.ArenaMarker, false, false);
            CreatePrimitive("ArenaBorder_West", PrimitiveType.Cube, backAlleyRoot.transform,
                new Vector3(14.0f, 0.005f, 0.0f), new Vector3(0.10f, 0.01f, 8.5f), mats.ArenaMarker, false, false);
            CreatePrimitive("ArenaBorder_East", PrimitiveType.Cube, backAlleyRoot.transform,
                new Vector3(24.0f, 0.005f, 0.0f), new Vector3(0.10f, 0.01f, 8.5f), mats.ArenaMarker, false, false);

            CreatePrimitive("AlleyBackWall", PrimitiveType.Cube, backAlleyRoot.transform,
                new Vector3(19.0f, 2.2f, 5.6f), new Vector3(12.2f, 4.4f, 0.2f), mats.BackroomWall, true);
            CreatePrimitive("AlleyEastWall", PrimitiveType.Cube, backAlleyRoot.transform,
                new Vector3(25.1f, 2.2f, 0.0f), new Vector3(0.2f, 4.4f, 11.4f), mats.BackroomWall, true);
            CreatePrimitive("AlleyLowFrontWall", PrimitiveType.Cube, backAlleyRoot.transform,
                new Vector3(19.0f, 0.35f, -5.55f), new Vector3(12.2f, 0.70f, 0.15f), mats.BackroomWall, true);

            Light alleySpotLight = CreateLight(
                "Light_AlleySpotlight",
                backAlleyRoot.transform,
                LightType.Spot,
                new Vector3(19.0f, 5.4f, 0.0f),
                Quaternion.Euler(90f, 0f, 0f),
                new Color(1.0f, 0.88f, 0.68f, 1f),
                5.0f,
                16.0f,
                88f,
                44f,
                LightShadows.None,
                0.0f);

            CreatePrimitive("BackAlleyLampFixture", PrimitiveType.Cylinder, backAlleyRoot.transform,
                new Vector3(19.0f, 5.65f, 0.0f), new Vector3(0.65f, 0.12f, 0.65f), mats.LampFixture, false, false);

            Transform alleyPlayerSpawn = CreateMarker("AlleyPlayerSpawn", backAlleyRoot.transform, new Vector3(16.2f, 0.0f, 0.0f), Quaternion.Euler(0f, 90f, 0f));
            Transform alleyEnemySpawn = CreateMarker("AlleyEnemySpawn", backAlleyRoot.transform, new Vector3(21.2f, 0.0f, 0.0f), Quaternion.Euler(0f, -90f, 0f));
            Transform cameraAnchorAlley = CreateMarker("CameraAnchor_Alley", backAlleyRoot.transform, new Vector3(19.0f, 5.4f, -7.2f), Quaternion.Euler(36.0f, 0.0f, 0.0f));

            GameObject playerCombatantGo = new GameObject("PlayerCombatant");
            playerCombatantGo.transform.SetParent(backAlleyRoot.transform, false);
            playerCombatantGo.transform.SetPositionAndRotation(new Vector3(16.2f, 0.0f, 0.0f), Quaternion.Euler(0f, 90f, 0f));
            CapsuleCollider playerHurtbox = playerCombatantGo.AddComponent<CapsuleCollider>();
            playerHurtbox.center = new Vector3(0f, 0.9f, 0f);
            playerHurtbox.height = 1.8f;
            playerHurtbox.radius = 0.42f;
            PlayerCombatant playerCombatant = playerCombatantGo.AddComponent<PlayerCombatant>();

            GameObject enemyCombatantGo = new GameObject("EnemyCombatant");
            enemyCombatantGo.transform.SetParent(backAlleyRoot.transform, false);
            enemyCombatantGo.transform.SetPositionAndRotation(new Vector3(21.2f, 0.0f, 0.0f), Quaternion.Euler(0f, -90f, 0f));
            CapsuleCollider enemyHurtbox = enemyCombatantGo.AddComponent<CapsuleCollider>();
            enemyHurtbox.center = new Vector3(0f, 0.9f, 0f);
            enemyHurtbox.height = 1.8f;
            enemyHurtbox.radius = 0.42f;
            EnemyCombatant enemyCombatant = enemyCombatantGo.AddComponent<EnemyCombatant>();

            CombatVisualRig combatVisualRig = BuildCombatVisualRig(backAlleyRoot.transform, mats);
            AlleyDeadDropVisual deadDropVisual = BuildAlleyDeadDropBox(backAlleyRoot.transform, mats);

            // 6. Wire World Components
            doorController.ConfigureReferences(
                doorHingePivot.transform,
                lockIndicatorRenderer,
                doorCollider,
                mats.LampLockedRed,
                mats.LampUnlockedGreen,
                escortGateBeaconRenderer.gameObject);
            doorController.SetDoorState(false, true);

            townLightingController.ConfigureReferences(
                townDirectionalLight,
                townPlazaFillLight,
                alleySpotLight);

            // 7. Wire Gameplay Components (zero null serialized references)
            playerCombatant.ConfigureReferences(playerHurtbox);
            enemyCombatant.ConfigureReferences(enemyHurtbox);

            townCameraController.ConfigureReferences(
                mainCam,
                townPlayerGo.transform,
                cameraAnchorAlley,
                54f,
                48f);
            townCameraController.SnapToZone(GameZone.TownDistrict);

            playerController.ConfigureReferences(townConfig, townCameraController);

            cutsceneDirector.ConfigureReferences(townCameraController);

            TownNpcAgent[] npcAgents =
            {
                ivan.Agent,
                nadia.Agent,
                viktor.Agent,
                boris.Agent,
                elena.Agent,
                dmitri.Agent
            };
            NpcSceneBuildResult[] builtNpcs = { ivan, nadia, viktor, boris, elena, dmitri };
            for (int i = 0; i < builtNpcs.Length; i++)
            {
                builtNpcs[i].Agent.ConfigureReferences(sessionController, builtNpcs[i].VisualRig);
            }

            stealthController.ConfigureReferences(sessionController);
            combatController.ConfigureTownReferences(
                sessionController,
                combatConfig,
                playerCombatant,
                enemyCombatant,
                alleyPlayerSpawn,
                alleyEnemySpawn,
                combatVisualRig,
                townCameraController);

            MonoBehaviour[] townProps = { coffeeProp, newspaperProp, cigaretteProp };
            interactionController.ConfigureReferences(
                sessionController,
                playerController,
                combatController,
                townProps,
                npcAgents,
                false);

            sessionController.ConfigureReferences(
                townConfig,
                combatConfig,
                playerController,
                interactionController,
                stealthController,
                combatController,
                npcAgents,
                playerSpawn,
                alleyPlayerSpawn,
                alleyEnemySpawn,
                doorController,
                townCameraController,
                combatVisualRig,
                true,
                chapterCatalog,
                cutsceneDirector);

            // Mark all wired components dirty after ConfigureReferences
            EditorUtility.SetDirty(coffeeProp);
            EditorUtility.SetDirty(newspaperProp);
            EditorUtility.SetDirty(cigaretteProp);
            EditorUtility.SetDirty(doorController);
            EditorUtility.SetDirty(townLightingController);
            EditorUtility.SetDirty(combatVisualRig);
            EditorUtility.SetDirty(deadDropVisual);
            EditorUtility.SetDirty(playerVisualRig);
            EditorUtility.SetDirty(playerController);
            EditorUtility.SetDirty(townCameraController);
            EditorUtility.SetDirty(cutsceneDirector);
            for (int i = 0; i < builtNpcs.Length; i++)
            {
                EditorUtility.SetDirty(builtNpcs[i].VisualRig);
                EditorUtility.SetDirty(builtNpcs[i].Agent);
            }
            EditorUtility.SetDirty(playerCombatant);
            EditorUtility.SetDirty(enemyCombatant);
            EditorUtility.SetDirty(stealthController);
            EditorUtility.SetDirty(combatController);
            EditorUtility.SetDirty(interactionController);
            EditorUtility.SetDirty(sessionController);

            EditorSceneManager.MarkSceneDirty(activeScene);
            ServiceRegistry.ClearAll();

            RunSceneBudgetAndReferenceAudit(activeScene);
        }

        private static GameObject BuildTownPlayer(
            Transform parent,
            MaterialPalette mats,
            out TownPlayerController playerController,
            out PlayerVisualRig playerVisualRig)
        {
            GameObject playerGo = new GameObject("TownPlayer");
            playerGo.transform.SetParent(parent, false);
            playerGo.transform.SetPositionAndRotation(new Vector3(0.0f, 0.0f, -11.5f), Quaternion.identity);

            CapsuleCollider playerCol = playerGo.AddComponent<CapsuleCollider>();
            playerCol.center = new Vector3(0f, 0.90f, 0f);
            playerCol.height = 1.80f;
            playerCol.radius = 0.36f;

            playerController = playerGo.AddComponent<TownPlayerController>();
            playerVisualRig = playerGo.AddComponent<PlayerVisualRig>();
            VillagerLocomotionRig locomotionRig = playerGo.AddComponent<VillagerLocomotionRig>();

            GameObject torsoPivot = new GameObject("TorsoPivot");
            torsoPivot.transform.SetParent(playerGo.transform, false);
            torsoPivot.transform.localPosition = new Vector3(0f, 0.92f, 0f);

            Renderer bodyRend = CreatePrimitive("PlayerBody", PrimitiveType.Capsule, torsoPivot.transform,
                Vector3.zero, new Vector3(0.58f, 0.72f, 0.48f), mats.PlayerGuard, false);
            Renderer collarRend = CreatePrimitive("CoatCollar", PrimitiveType.Cube, torsoPivot.transform,
                new Vector3(0f, 0.56f, 0f), new Vector3(0.52f, 0.14f, 0.46f), mats.HatTrim, false);
            Renderer leftArmRend = CreatePrimitive("LeftArm", PrimitiveType.Cube, torsoPivot.transform,
                new Vector3(-0.38f, 0.08f, 0.04f), new Vector3(0.16f, 0.58f, 0.16f), mats.PlayerGuard, false);

            GameObject rightArmPivot = new GameObject("RightArmPivot");
            rightArmPivot.transform.SetParent(torsoPivot.transform, false);
            rightArmPivot.transform.localPosition = new Vector3(0.38f, 0.34f, 0.04f);

            Renderer rightArmRend = CreatePrimitive("RightArm", PrimitiveType.Cube, rightArmPivot.transform,
                new Vector3(0f, -0.26f, 0f), new Vector3(0.16f, 0.58f, 0.16f), mats.PlayerGuard, false);

            GameObject rightHandAnchor = new GameObject("RightHandAnchor");
            rightHandAnchor.transform.SetParent(rightArmPivot.transform, false);
            rightHandAnchor.transform.localPosition = new Vector3(0f, -0.52f, 0.18f);

            Renderer heldCoffeeRend = CreatePrimitive("HeldCoffee", PrimitiveType.Cylinder, rightHandAnchor.transform,
                Vector3.zero, new Vector3(0.12f, 0.08f, 0.12f), mats.ItemCoffee, false, false);
            Renderer heldCigRend = CreatePrimitive("HeldCigarette", PrimitiveType.Cube, rightHandAnchor.transform,
                Vector3.zero, new Vector3(0.14f, 0.10f, 0.08f), mats.ItemCigarette, false, false);
            Renderer heldNewsRend = CreatePrimitive("HeldNewspaper", PrimitiveType.Cube, rightHandAnchor.transform,
                Vector3.zero, new Vector3(0.26f, 0.06f, 0.22f), mats.ItemNewspaper, false, false);

            GameObject headPivot = new GameObject("HeadPivot");
            headPivot.transform.SetParent(playerGo.transform, false);
            headPivot.transform.localPosition = new Vector3(0f, 1.72f, 0f);

            Renderer headRend = CreatePrimitive("PlayerHead", PrimitiveType.Cube, headPivot.transform,
                Vector3.zero, new Vector3(0.38f, 0.38f, 0.38f), mats.NpcHead, false);
            Renderer hatBrimRend = CreatePrimitive("HatBrim", PrimitiveType.Cylinder, headPivot.transform,
                new Vector3(0f, 0.20f, 0f), new Vector3(0.56f, 0.03f, 0.56f), mats.HatTrim, false);
            Renderer hatCrownRend = CreatePrimitive("HatCrown", PrimitiveType.Cube, headPivot.transform,
                new Vector3(0f, 0.28f, 0f), new Vector3(0.34f, 0.14f, 0.36f), mats.HatTrim, false);

            Renderer[] placeholderRenderers =
            {
                bodyRend,
                collarRend,
                leftArmRend,
                rightArmRend,
                headRend,
                hatBrimRend,
                hatCrownRend
            };

            GameObject villager = InstantiatePlayerVillager(playerGo.transform, mats);
            Renderer[] modelRenderers = villager != null
                ? villager.GetComponentsInChildren<Renderer>(true)
                : placeholderRenderers;
            if (villager != null)
            {
                for (int i = 0; i < placeholderRenderers.Length; i++)
                {
                    if (placeholderRenderers[i] != null) placeholderRenderers[i].enabled = false;
                }

                Transform hand = villager.transform.Find("Hips/Spine/Spine1/Spine2/RightShoulder/RightArm/RightForeArm/RightHand");
                if (hand != null)
                {
                    ReparentHeldVisual(heldCoffeeRend.transform, hand);
                    ReparentHeldVisual(heldCigRend.transform, hand);
                    ReparentHeldVisual(heldNewsRend.transform, hand);
                }

                locomotionRig.Configure(villager.transform, playerController);
            }

            playerVisualRig.ConfigureReferences(
                playerController,
                torsoPivot.transform,
                headPivot.transform,
                rightArmPivot.transform,
                heldCoffeeRend.gameObject,
                heldCigRend.gameObject,
                heldNewsRend.gameObject,
                modelRenderers);

            return playerGo;
        }

        private static GameObject InstantiatePlayerVillager(Transform parent, MaterialPalette mats)
        {
            const string modelPath = "Assets/_Project/Art/Characters/NPCs/01_08_roles/01_villager.glb";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (source == null)
            {
                Debug.LogWarning($"[WorldSceneBuilder] Player villager model not found at {modelPath}; using the existing fallback mesh.");
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.name = "Player_Villager_Rigged";
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = Vector3.zero;
            RemapNpcMaterials(instance, mats);
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                if (bounds.size.y > 0.01f)
                {
                    float scale = 1.65f / bounds.size.y;
                    instance.transform.localScale = Vector3.one * scale;
                    instance.transform.localPosition = new Vector3(0f, -bounds.min.y * scale, 0f);
                }
            }

            return instance;
        }

        private static void ReparentHeldVisual(Transform heldVisual, Transform hand)
        {
            if (heldVisual == null || hand == null) return;
            heldVisual.SetParent(hand, false);
            heldVisual.localPosition = new Vector3(0f, 0f, 0.04f);
            heldVisual.localRotation = Quaternion.identity;
        }

        private static NpcSceneBuildResult BuildTownNpc(
            string objectName,
            Transform parent,
            Vector3 worldPos,
            float yawDegrees,
            Material coatMat,
            ResidentHeadgearStyle headgearStyle,
            float visionConeHeightOffset,
            MaterialPalette mats)
        {
            GameObject npcGo = new GameObject(objectName);
            npcGo.transform.SetParent(parent, false);
            npcGo.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yawDegrees, 0f));

            GameObject importedCharacter = InstantiateNpcCharacter(objectName, npcGo.transform, mats);

            CapsuleCollider npcCol = npcGo.AddComponent<CapsuleCollider>();
            npcCol.center = new Vector3(0f, 0.90f, 0f);
            npcCol.height = 1.80f;
            npcCol.radius = 0.34f;

            TownNpcAgent agent = npcGo.AddComponent<TownNpcAgent>();
            TownNpcVisualRig visualRig = npcGo.AddComponent<TownNpcVisualRig>();

            Renderer bodyRend = null;
            Transform headPivot = null;
            Renderer visorRend = null;
            if (importedCharacter != null)
            {
                bodyRend = importedCharacter.GetComponentInChildren<Renderer>(true);
                headPivot = FindChildByName(importedCharacter.transform, "Head");
            }
            else
            {
                bodyRend = CreatePrimitive("NpcBody", PrimitiveType.Capsule, npcGo.transform,
                    new Vector3(0f, 0.72f, 0f), new Vector3(0.58f, 0.72f, 0.48f), coatMat, false);
                CreatePrimitive("NpcCollar", PrimitiveType.Cube, npcGo.transform,
                    new Vector3(0f, 1.34f, 0f), new Vector3(0.48f, 0.12f, 0.44f), mats.HatTrim, false);

                GameObject fallbackHeadPivot = new GameObject("NpcHeadPivot");
                fallbackHeadPivot.transform.SetParent(npcGo.transform, false);
                fallbackHeadPivot.transform.localPosition = new Vector3(0f, 1.62f, 0f);
                headPivot = fallbackHeadPivot.transform;

                CreatePrimitive("NpcHead", PrimitiveType.Cube, headPivot,
                    Vector3.zero, new Vector3(0.40f, 0.40f, 0.40f), mats.NpcHead, false);
                BuildResidentHeadgear(headPivot, headgearStyle, coatMat, mats);
                visorRend = CreatePrimitive("NpcEyeVisor", PrimitiveType.Cube, headPivot,
                    new Vector3(0f, 0.04f, 0.21f), new Vector3(0.34f, 0.10f, 0.08f), mats.HatTrim, false);
            }

            Renderer visionConeRend = CreatePrimitive("VisionCone", PrimitiveType.Quad, npcGo.transform,
                new Vector3(0f, visionConeHeightOffset, 0f), new Vector3(0.01f, 0.01f, 0.01f), mats.VisionConeNormal, false, false);
            visionConeRend.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MeshFilter visionConeFilter = visionConeRend.GetComponent<MeshFilter>();

            Renderer stealthRingRend = CreatePrimitive("BehindStealthRing", PrimitiveType.Cylinder, npcGo.transform,
                new Vector3(0f, 0.025f, 0f), new Vector3(2.2f, 0.012f, 2.2f), mats.StealthRingCyan, false, false);

            GameObject headStatusRoot = new GameObject("HeadStatusRoot");
            headStatusRoot.transform.SetParent(npcGo.transform, false);
            headStatusRoot.transform.localPosition = new Vector3(0f, 2.22f, 0f);

            GameObject suspBarRoot = new GameObject("SuspicionBarRoot");
            suspBarRoot.transform.SetParent(headStatusRoot.transform, false);
            CreatePrimitive("SuspicionBarBg", PrimitiveType.Cube, suspBarRoot.transform,
                Vector3.zero, new Vector3(0.76f, 0.10f, 0.08f), mats.DividerWall, false, false);
            Renderer suspBarFillRend = CreatePrimitive("SuspicionBarFill", PrimitiveType.Cube, suspBarRoot.transform,
                Vector3.zero, new Vector3(0.72f, 0.07f, 0.09f), mats.SuspicionAmber, false, false);

            Renderer distractedRingRend = CreatePrimitive("DistractedRing", PrimitiveType.Cylinder, headStatusRoot.transform,
                new Vector3(0f, 0.06f, 0f), new Vector3(0.56f, 0.035f, 0.56f), mats.DistractedGreen, false, false);

            visualRig.ConfigureReferences(
                bodyRend,
                headPivot,
                visorRend,
                visionConeFilter,
                visionConeRend,
                stealthRingRend.gameObject,
                stealthRingRend,
                suspBarRoot,
                suspBarFillRend.transform,
                suspBarFillRend,
                distractedRingRend.gameObject,
                mats.VisionConeNormal,
                mats.VisionConeDistracted,
                mats.VisionConeAlerted,
                mats.SuspicionAmber,
                mats.SuspicionRed,
                visionConeHeightOffset);

            return new NpcSceneBuildResult
            {
                Agent = agent,
                VisualRig = visualRig
            };
        }

        private static Transform FindChildByName(Transform root, string childName)
        {
            if (root == null)
            {
                return null;
            }

            if (string.Equals(root.name, childName, StringComparison.Ordinal))
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildByName(root.GetChild(i), childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static GameObject InstantiateNpcCharacter(string npcObjectName, Transform parent, MaterialPalette mats)
        {
            string modelPath = npcObjectName switch
            {
                "NPC_Ivan" => "Assets/_Project/Art/Characters/NPCs_Optimized/NPC_Ivan_Static.glb",
                "NPC_Nadia" => "Assets/_Project/Art/Characters/NPCs_Optimized/NPC_Nadia_Static.glb",
                "NPC_Viktor" => "Assets/_Project/Art/Characters/NPCs_Optimized/NPC_Viktor_Static.glb",
                "NPC_Boris" => "Assets/_Project/Art/Characters/NPCs_Optimized/NPC_Boris_Static.glb",
                "NPC_Elena" => "Assets/_Project/Art/Characters/NPCs_Optimized/NPC_Elena_Static.glb",
                "NPC_Dmitri" => "Assets/_Project/Art/Characters/NPCs_Optimized/NPC_Dmitri_Static.glb",
                _ => null
            };

            GameObject source = modelPath != null ? AssetDatabase.LoadAssetAtPath<GameObject>(modelPath) : null;
            if (source == null)
            {
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.name = "NPC_Model_" + npcObjectName.Substring("NPC_".Length);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = Vector3.zero;
            RemapNpcMaterials(instance, mats);

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }

                if (bounds.size.y > 0.01f)
                {
                    float scale = 1.65f / bounds.size.y;
                    instance.transform.localScale = Vector3.one * scale;
                    instance.transform.localPosition = new Vector3(0f, -bounds.min.y * scale, 0f);
                }
            }

            return instance;
        }

        private static void RemapNpcMaterials(GameObject instance, MaterialPalette mats)
        {
            Material[] palette =
            {
                mats.NpcHead, mats.HatTrim, mats.CafeFacade, mats.WoodCounter,
                mats.CoatIvan, mats.CoatNadia, mats.CoatViktor,
                mats.CoatBoris, mats.CoatElena, mats.CoatDmitri
            };
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Material[] sourceMaterials = renderers[r].sharedMaterials;
                for (int m = 0; m < sourceMaterials.Length; m++)
                {
                    Material source = sourceMaterials[m];
                    if (source == null)
                    {
                        continue;
                    }

                    Color sourceColor = source.HasProperty(BaseColorPropId)
                        ? source.GetColor(BaseColorPropId)
                        : Color.white;
                    Material closest = palette[0];
                    float closestDistance = float.MaxValue;
                    for (int p = 0; p < palette.Length; p++)
                    {
                        Material candidate = palette[p];
                        if (candidate == null || candidate.shader == null ||
                            !string.Equals(candidate.shader.name, UrpLitShaderName, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        Color candidateColor = candidate.GetColor(BaseColorPropId);
                        float dr = sourceColor.r - candidateColor.r;
                        float dg = sourceColor.g - candidateColor.g;
                        float db = sourceColor.b - candidateColor.b;
                        float distance = dr * dr + dg * dg + db * db;
                        if (distance < closestDistance)
                        {
                            closestDistance = distance;
                            closest = candidate;
                        }
                    }

                    sourceMaterials[m] = closest;
                }

                renderers[r].sharedMaterials = sourceMaterials;
                renderers[r].shadowCastingMode = ShadowCastingMode.Off;
                renderers[r].receiveShadows = true;
            }
        }

        private static void BuildResidentHeadgear(
            Transform headPivot,
            ResidentHeadgearStyle style,
            Material coatMat,
            MaterialPalette mats)
        {
            switch (style)
            {
                case ResidentHeadgearStyle.FlatCap:
                    CreatePrimitive("Hat_FlatCapCrown", PrimitiveType.Cylinder, headPivot,
                        new Vector3(0f, 0.23f, -0.02f), new Vector3(0.48f, 0.055f, 0.52f), coatMat, false);
                    CreatePrimitive("Hat_FlatCapVisor", PrimitiveType.Cube, headPivot,
                        new Vector3(0f, 0.20f, 0.25f), new Vector3(0.34f, 0.03f, 0.14f), mats.HatTrim, false);
                    break;

                case ResidentHeadgearStyle.Beret:
                    Renderer beret = CreatePrimitive("Hat_Beret", PrimitiveType.Cylinder, headPivot,
                        new Vector3(0.04f, 0.245f, -0.02f), new Vector3(0.52f, 0.05f, 0.50f), mats.CafeFacade, false);
                    beret.transform.localRotation = Quaternion.Euler(8f, 0f, -14f);
                    CreatePrimitive("ScarfAccent", PrimitiveType.Cube, headPivot,
                        new Vector3(0f, -0.20f, 0.04f), new Vector3(0.46f, 0.07f, 0.44f), mats.CafeFacade, false, false);
                    break;

                case ResidentHeadgearStyle.Fedora:
                    CreatePrimitive("Hat_FedoraBrim", PrimitiveType.Cylinder, headPivot,
                        new Vector3(0f, 0.21f, 0f), new Vector3(0.62f, 0.028f, 0.62f), mats.HatTrim, false);
                    CreatePrimitive("Hat_FedoraCrown", PrimitiveType.Cube, headPivot,
                        new Vector3(0f, 0.30f, 0f), new Vector3(0.34f, 0.16f, 0.38f), mats.HatTrim, false);
                    CreatePrimitive("Hat_FedoraBand", PrimitiveType.Cube, headPivot,
                        new Vector3(0f, 0.24f, 0f), new Vector3(0.36f, 0.035f, 0.40f), coatMat, false, false);
                    break;

                case ResidentHeadgearStyle.PeakedCap:
                    CreatePrimitive("Hat_PeakedCrown", PrimitiveType.Cylinder, headPivot,
                        new Vector3(0f, 0.26f, -0.01f), new Vector3(0.44f, 0.09f, 0.46f), mats.WoodCounter, false);
                    CreatePrimitive("Hat_PeakedVisor", PrimitiveType.Cube, headPivot,
                        new Vector3(0f, 0.20f, 0.24f), new Vector3(0.36f, 0.035f, 0.16f), mats.HatTrim, false);
                    break;

                case ResidentHeadgearStyle.BrimmedHat:
                    CreatePrimitive("Hat_BrimmedBase", PrimitiveType.Cylinder, headPivot,
                        new Vector3(0f, 0.21f, 0f), new Vector3(0.70f, 0.025f, 0.70f), coatMat, false);
                    CreatePrimitive("Hat_BrimmedDome", PrimitiveType.Cylinder, headPivot,
                        new Vector3(0f, 0.28f, 0f), new Vector3(0.40f, 0.09f, 0.40f), coatMat, false);
                    CreatePrimitive("Hat_BrimmedRibbon", PrimitiveType.Cylinder, headPivot,
                        new Vector3(0f, 0.235f, 0f), new Vector3(0.43f, 0.025f, 0.43f), mats.ArenaMarker, false, false);
                    break;

                default:
                    CreatePrimitive("Hat_ConductorCrown", PrimitiveType.Cylinder, headPivot,
                        new Vector3(0f, 0.28f, 0f), new Vector3(0.46f, 0.10f, 0.48f), mats.HatTrim, false);
                    CreatePrimitive("Hat_ConductorVisor", PrimitiveType.Cube, headPivot,
                        new Vector3(0f, 0.20f, 0.24f), new Vector3(0.36f, 0.035f, 0.15f), mats.HatTrim, false);
                    CreatePrimitive("Hat_ConductorBadge", PrimitiveType.Cube, headPivot,
                        new Vector3(0f, 0.27f, 0.24f), new Vector3(0.10f, 0.07f, 0.03f), mats.ArenaMarker, false, false);
                    break;
            }
        }

        private static CombatVisualRig BuildCombatVisualRig(Transform parent, MaterialPalette mats)
        {
            GameObject combatVisualGo = new GameObject("CombatVisualRig");
            combatVisualGo.transform.SetParent(parent, false);
            CombatVisualRig combatVisualRig = combatVisualGo.AddComponent<CombatVisualRig>();

            GameObject playerVisualRoot = new GameObject("PlayerVisualRoot");
            playerVisualRoot.transform.SetParent(combatVisualGo.transform, false);
            playerVisualRoot.transform.SetPositionAndRotation(new Vector3(16.2f, 0.0f, 0.0f), Quaternion.Euler(0f, 90f, 0f));

            GameObject playerMeshRoot = new GameObject("PlayerMeshRoot");
            playerMeshRoot.transform.SetParent(playerVisualRoot.transform, false);
            Renderer playerBodyRenderer = CreatePrimitive("PlayerBody", PrimitiveType.Capsule, playerMeshRoot.transform,
                new Vector3(0f, 0.9f, 0f), new Vector3(0.62f, 0.9f, 0.56f), mats.PlayerGuard, false);
            CreatePrimitive("PlayerHead", PrimitiveType.Cube, playerMeshRoot.transform,
                new Vector3(0f, 1.85f, 0f), new Vector3(0.38f, 0.38f, 0.38f), mats.NpcHead, false);

            GameObject playerWeaponPivot = new GameObject("PlayerWeaponPivot");
            playerWeaponPivot.transform.SetParent(playerMeshRoot.transform, false);
            playerWeaponPivot.transform.localPosition = new Vector3(0.42f, 1.10f, 0.25f);
            CreatePrimitive("PlayerWeaponBox", PrimitiveType.Cube, playerWeaponPivot.transform,
                new Vector3(0f, 0f, 0.35f), new Vector3(0.12f, 0.14f, 0.78f), mats.WeaponSteel, false);

            GameObject playerShieldPivot = new GameObject("PlayerShieldPivot");
            playerShieldPivot.transform.SetParent(playerMeshRoot.transform, false);
            playerShieldPivot.transform.localPosition = new Vector3(-0.42f, 1.05f, 0.28f);
            Renderer playerShieldRenderer = CreatePrimitive("PlayerShieldBox", PrimitiveType.Cube, playerShieldPivot.transform,
                new Vector3(0f, 0f, 0.10f), new Vector3(0.14f, 0.65f, 0.46f), mats.ShieldIdle, false);

            GameObject enemyVisualRoot = new GameObject("EnemyVisualRoot");
            enemyVisualRoot.transform.SetParent(combatVisualGo.transform, false);
            enemyVisualRoot.transform.SetPositionAndRotation(new Vector3(21.2f, 0.0f, 0.0f), Quaternion.Euler(0f, -90f, 0f));

            GameObject enemyMeshRoot = new GameObject("EnemyMeshRoot");
            enemyMeshRoot.transform.SetParent(enemyVisualRoot.transform, false);
            Renderer enemyBodyRenderer = CreatePrimitive("EnemyBody", PrimitiveType.Capsule, enemyMeshRoot.transform,
                new Vector3(0f, 0.9f, 0f), new Vector3(0.64f, 0.9f, 0.56f), mats.EnemyCoatDefault, false);
            CreatePrimitive("EnemyHead", PrimitiveType.Cube, enemyMeshRoot.transform,
                new Vector3(0f, 1.85f, 0f), new Vector3(0.40f, 0.40f, 0.40f), mats.NpcHead, false);

            GameObject enemyWeaponPivot = new GameObject("EnemyWeaponPivot");
            enemyWeaponPivot.transform.SetParent(enemyMeshRoot.transform, false);
            enemyWeaponPivot.transform.localPosition = new Vector3(0.44f, 1.05f, 0.22f);
            CreatePrimitive("EnemyWeaponBox", PrimitiveType.Cube, enemyWeaponPivot.transform,
                new Vector3(0f, 0f, 0.34f), new Vector3(0.11f, 0.12f, 0.76f), mats.EnemyWeapon, false);

            GameObject telegraphRoot = new GameObject("TelegraphRoot");
            telegraphRoot.transform.SetParent(enemyVisualRoot.transform, false);
            telegraphRoot.transform.localPosition = new Vector3(0.90f, 1.35f, 0.55f);
            Renderer telegraphShaft = CreatePrimitive("TelegraphShaft", PrimitiveType.Cube, telegraphRoot.transform,
                Vector3.zero, new Vector3(0.18f, 0.18f, 0.55f), mats.TelegraphNormal, false, false);
            Renderer telegraphTip = CreatePrimitive("TelegraphTip", PrimitiveType.Cube, telegraphRoot.transform,
                new Vector3(0f, 0f, 0.34f), new Vector3(0.30f, 0.30f, 0.30f), mats.TelegraphNormal, false, false);
            telegraphTip.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);

            combatVisualRig.ConfigureReferences(
                playerVisualRoot.transform,
                playerMeshRoot.transform,
                playerBodyRenderer,
                playerWeaponPivot.transform,
                playerShieldPivot.transform,
                playerShieldRenderer,
                enemyVisualRoot.transform,
                enemyMeshRoot.transform,
                enemyBodyRenderer,
                enemyWeaponPivot.transform,
                telegraphRoot.transform,
                new[] { telegraphShaft, telegraphTip },
                mats.ShieldIdle,
                mats.ShieldBlock,
                mats.TelegraphNormal,
                mats.TelegraphBoosted);

            return combatVisualRig;
        }

        private static AlleyDeadDropVisual BuildAlleyDeadDropBox(Transform parent, MaterialPalette mats)
        {
            GameObject deadDropGo = new GameObject("AlleyDeadDropBox");
            deadDropGo.transform.SetParent(parent, false);
            deadDropGo.transform.localPosition = new Vector3(23.0f, 0.0f, 2.8f);

            AlleyDeadDropVisual deadDropVisual = deadDropGo.AddComponent<AlleyDeadDropVisual>();

            CreatePrimitive(
                "DeadDropBody",
                PrimitiveType.Cube,
                deadDropGo.transform,
                new Vector3(0.0f, 0.45f, 0.0f),
                new Vector3(0.75f, 0.90f, 0.55f),
                mats.SteelDoor,
                true,
                true);

            Renderer deadDropLampRenderer = CreatePrimitive(
                "DeadDropStatusLamp",
                PrimitiveType.Cube,
                deadDropGo.transform,
                new Vector3(0.0f, 0.97f, 0.0f),
                new Vector3(0.26f, 0.14f, 0.26f),
                mats.LampLockedRed,
                false,
                false);

            Renderer deadDropBeaconRenderer = CreatePrimitive(
                "DeadDropBeacon",
                PrimitiveType.Cylinder,
                deadDropGo.transform,
                new Vector3(0.0f, 1.52f, 0.0f),
                new Vector3(0.22f, 0.28f, 0.22f),
                mats.LampUnlockedGreen,
                false,
                false);
            deadDropBeaconRenderer.gameObject.SetActive(false);

            deadDropVisual.ConfigureReferences(
                deadDropBeaconRenderer.gameObject,
                deadDropLampRenderer,
                mats.LampLockedRed,
                mats.LampUnlockedGreen);

            return deadDropVisual;
        }

        private static TownPropInteractable CreateTownProp(
            string rootName,
            string meshName,
            Transform parent,
            ShelfItemType itemType,
            string propLabel,
            Vector3 worldPos,
            PrimitiveType primitiveType,
            Vector3 meshScale,
            Material defaultMat,
            Material highlightMat)
        {
            GameObject propGo = new GameObject(rootName);
            propGo.transform.SetParent(parent, false);
            propGo.transform.localPosition = worldPos;

            Renderer meshRenderer = CreatePrimitive(meshName, primitiveType, propGo.transform,
                Vector3.zero, meshScale, defaultMat, false, true);

            BoxCollider pickupCollider = propGo.AddComponent<BoxCollider>();
            pickupCollider.size = meshScale;

            TownPropInteractable prop = propGo.AddComponent<TownPropInteractable>();
            prop.ConfigureReferences(itemType, propLabel, new[] { meshRenderer }, defaultMat, highlightMat);
            return prop;
        }

        private static void CreateCafeTable(string name, Transform parent, Vector3 localPos, Material woodMat)
        {
            GameObject tableGo = new GameObject(name);
            tableGo.transform.SetParent(parent, false);
            tableGo.transform.localPosition = localPos;
            CreatePrimitive("TableTop", PrimitiveType.Cube, tableGo.transform,
                new Vector3(0f, 0.78f, 0f), new Vector3(0.95f, 0.10f, 0.95f), woodMat, true);
            CreatePrimitive("TableLeg", PrimitiveType.Cube, tableGo.transform,
                new Vector3(0f, 0.37f, 0f), new Vector3(0.18f, 0.74f, 0.18f), woodMat, true);
        }

        private static void CreateParkBench(string name, Transform parent, Vector3 localPos, Material woodMat)
        {
            GameObject benchGo = new GameObject(name);
            benchGo.transform.SetParent(parent, false);
            benchGo.transform.localPosition = localPos;
            CreatePrimitive("BenchSeat", PrimitiveType.Cube, benchGo.transform,
                new Vector3(0f, 0.45f, 0f), new Vector3(2.1f, 0.14f, 0.65f), woodMat, true);
            CreatePrimitive("BenchBack", PrimitiveType.Cube, benchGo.transform,
                new Vector3(0f, 0.72f, 0.28f), new Vector3(2.1f, 0.52f, 0.12f), woodMat, true);
        }

        private static void CreateStreetlamp(string name, Transform parent, Vector3 localPos, Material poleMat, Material lampMat)
        {
            GameObject lampGo = new GameObject(name);
            lampGo.transform.SetParent(parent, false);
            lampGo.transform.localPosition = localPos;
            CreatePrimitive("LampPole", PrimitiveType.Cylinder, lampGo.transform,
                new Vector3(0f, 1.9f, 0f), new Vector3(0.14f, 1.9f, 0.14f), poleMat, false, false);
            CreatePrimitive("LampHead", PrimitiveType.Cube, lampGo.transform,
                new Vector3(0f, 3.85f, 0f), new Vector3(0.42f, 0.24f, 0.42f), lampMat, false, false);
        }

        private static Renderer CreatePrimitive(
            string name,
            PrimitiveType primitiveType,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            bool keepCollider,
            bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }
            }

            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            return rend;
        }

        private static Transform CreateMarker(string name, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            return go.transform;
        }

        private static Light CreateLight(
            string name,
            Transform parent,
            LightType type,
            Vector3 localPos,
            Quaternion localRot,
            Color color,
            float intensity,
            float range,
            float spotAngle,
            float innerSpotAngle,
            LightShadows shadows,
            float shadowStrength)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            Light light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = spotAngle;
            light.innerSpotAngle = innerSpotAngle;
            light.shadows = shadows;
            light.shadowStrength = shadowStrength;
            light.shadowResolution = LightShadowResolution.Medium;
            light.shadowBias = 0.04f;
            light.shadowNormalBias = 0.35f;

            UniversalAdditionalLightData urpLightData = go.GetComponent<UniversalAdditionalLightData>();
            if (urpLightData == null)
            {
                urpLightData = go.AddComponent<UniversalAdditionalLightData>();
            }
            urpLightData.usePipelineSettings = true;
            urpLightData.softShadowQuality = SoftShadowQuality.UsePipelineSettings;

            return light;
        }

        private static MaterialPalette CreateOrUpdateMaterialPalette(Shader urpLit)
        {
            EnsureFolder(MaterialsFolder);

            MaterialPalette palette = new MaterialPalette
            {
                TownCobble = CreateOrUpdateLitMaterial(urpLit, "Mat_TownCobble", new Color(0.20f, 0.22f, 0.25f, 1f), 0.04f, 0.24f, false, Color.black),
                TownMasonry = CreateOrUpdateLitMaterial(urpLit, "Mat_TownMasonry", new Color(0.29f, 0.31f, 0.34f, 1f), 0.02f, 0.16f, false, Color.black),
                FountainStone = CreateOrUpdateLitMaterial(urpLit, "Mat_FountainStone", new Color(0.42f, 0.44f, 0.47f, 1f), 0.03f, 0.22f, false, Color.black),
                FountainWater = CreateOrUpdateLitMaterial(urpLit, "Mat_FountainWater", new Color(0.14f, 0.30f, 0.38f, 1f), 0.10f, 0.78f, false, Color.black),
                CafeFacade = CreateOrUpdateLitMaterial(urpLit, "Mat_CafeFacade", new Color(0.38f, 0.22f, 0.20f, 1f), 0.02f, 0.18f, false, Color.black),
                WoodCounter = CreateOrUpdateLitMaterial(urpLit, "Mat_WoodCounter", new Color(0.34f, 0.23f, 0.16f, 1f), 0.05f, 0.28f, false, Color.black),
                HatTrim = CreateOrUpdateLitMaterial(urpLit, "Mat_HatTrim", new Color(0.13f, 0.14f, 0.17f, 1f), 0.12f, 0.26f, false, Color.black),
                LampFixture = CreateOrUpdateLitMaterial(urpLit, "Mat_LampFixture", new Color(0.88f, 0.91f, 0.94f, 1f), 0.0f, 0.40f, true, new Color(0.75f, 0.85f, 0.92f, 1f)),

                DividerWall = CreateOrUpdateLitMaterial(urpLit, "Mat_DividerWall", new Color(0.19f, 0.21f, 0.24f, 1f), 0.12f, 0.20f, false, Color.black),
                SteelDoor = CreateOrUpdateLitMaterial(urpLit, "Mat_SteelDoor", new Color(0.25f, 0.28f, 0.32f, 1f), 0.55f, 0.45f, false, Color.black),
                LampLockedRed = CreateOrUpdateLitMaterial(urpLit, "Mat_Lamp_LockedRed", new Color(0.95f, 0.14f, 0.12f, 1f), 0.0f, 0.50f, true, new Color(1.0f, 0.14f, 0.10f, 1f) * 1.8f),
                LampUnlockedGreen = CreateOrUpdateLitMaterial(urpLit, "Mat_Lamp_UnlockedGreen", new Color(0.14f, 0.92f, 0.32f, 1f), 0.0f, 0.50f, true, new Color(0.14f, 0.95f, 0.34f, 1f) * 1.6f),

                BackroomFloor = CreateOrUpdateLitMaterial(urpLit, "Mat_BackroomFloor", new Color(0.14f, 0.14f, 0.15f, 1f), 0.04f, 0.20f, false, Color.black),
                BackroomWall = CreateOrUpdateLitMaterial(urpLit, "Mat_BackroomWall", new Color(0.17f, 0.18f, 0.20f, 1f), 0.02f, 0.15f, false, Color.black),
                ArenaMarker = CreateOrUpdateLitMaterial(urpLit, "Mat_ArenaMarker", new Color(0.76f, 0.54f, 0.16f, 1f), 0.0f, 0.25f, true, new Color(0.32f, 0.22f, 0.05f, 1f)),

                ItemCoffee = CreateOrUpdateLitMaterial(urpLit, "Mat_Item_Coffee", new Color(0.48f, 0.27f, 0.14f, 1f), 0.05f, 0.55f, false, Color.black),
                ItemNewspaper = CreateOrUpdateLitMaterial(urpLit, "Mat_Item_Newspaper", new Color(0.82f, 0.80f, 0.72f, 1f), 0.0f, 0.12f, false, Color.black),
                ItemCigarette = CreateOrUpdateLitMaterial(urpLit, "Mat_Item_Cigarette", new Color(0.84f, 0.22f, 0.18f, 1f), 0.0f, 0.25f, false, Color.black),
                ItemHighlight = CreateOrUpdateLitMaterial(urpLit, "Mat_Item_Highlight", new Color(0.12f, 0.92f, 1.0f, 1f), 0.0f, 0.50f, true, new Color(0.12f, 0.92f, 1.0f, 1f) * 1.4f),

                PlayerGuard = CreateOrUpdateLitMaterial(urpLit, "Mat_PlayerGuard", new Color(0.149f, 0.271f, 0.369f, 1f), 0.08f, 0.32f, true, Color.black),
                NpcHead = CreateOrUpdateLitMaterial(urpLit, "Mat_NpcHead", new Color(0.82f, 0.71f, 0.62f, 1f), 0.0f, 0.22f, false, Color.black),
                NpcCoatDefault = CreateOrUpdateLitMaterial(urpLit, "Mat_NpcCoat_Default", new Color(0.29f, 0.42f, 0.54f, 1f), 0.05f, 0.28f, true, Color.black),
                CoatIvan = CreateOrUpdateLitMaterial(urpLit, "Mat_Coat_Ivan", new Color(0.290f, 0.420f, 0.541f, 1f), 0.05f, 0.28f, true, Color.black),
                CoatNadia = CreateOrUpdateLitMaterial(urpLit, "Mat_Coat_Nadia", new Color(0.243f, 0.384f, 0.329f, 1f), 0.05f, 0.28f, true, Color.black),
                CoatViktor = CreateOrUpdateLitMaterial(urpLit, "Mat_Coat_Viktor", new Color(0.353f, 0.176f, 0.196f, 1f), 0.05f, 0.28f, true, Color.black),
                CoatBoris = CreateOrUpdateLitMaterial(urpLit, "Mat_Coat_Boris", new Color(0.369f, 0.294f, 0.235f, 1f), 0.05f, 0.28f, true, Color.black),
                CoatElena = CreateOrUpdateLitMaterial(urpLit, "Mat_Coat_Elena", new Color(0.310f, 0.192f, 0.282f, 1f), 0.05f, 0.28f, true, Color.black),
                CoatDmitri = CreateOrUpdateLitMaterial(urpLit, "Mat_Coat_Dmitri", new Color(0.184f, 0.243f, 0.306f, 1f), 0.05f, 0.28f, true, Color.black),

                VisionConeNormal = CreateOrUpdateTransparentLitMaterial(urpLit, "Mat_VisionCone_Normal", new Color(0.72f, 0.66f, 0.46f, 0.16f), new Color(0.34f, 0.30f, 0.18f, 1f)),
                VisionConeDistracted = CreateOrUpdateTransparentLitMaterial(urpLit, "Mat_VisionCone_Distracted", new Color(0.24f, 0.88f, 0.46f, 0.18f), new Color(0.14f, 0.50f, 0.22f, 1f)),
                VisionConeAlerted = CreateOrUpdateTransparentLitMaterial(urpLit, "Mat_VisionCone_Alerted", new Color(0.96f, 0.34f, 0.14f, 0.26f), new Color(0.80f, 0.22f, 0.08f, 1f)),
                StealthRingCyan = CreateOrUpdateTransparentLitMaterial(urpLit, "Mat_StealthRing_Cyan", new Color(0.10f, 0.92f, 1.0f, 0.50f), new Color(0.10f, 0.88f, 1.0f, 1f) * 1.4f),

                SuspicionAmber = CreateOrUpdateLitMaterial(urpLit, "Mat_Visor_LookingAway", new Color(0.96f, 0.68f, 0.14f, 1f), 0.1f, 0.60f, true, new Color(1.0f, 0.68f, 0.12f, 1f) * 1.3f),
                SuspicionRed = CreateOrUpdateLitMaterial(urpLit, "Mat_Visor_LookingAt", new Color(0.96f, 0.22f, 0.14f, 1f), 0.1f, 0.60f, true, new Color(1.0f, 0.24f, 0.10f, 1f) * 1.6f),
                DistractedGreen = CreateOrUpdateLitMaterial(urpLit, "Mat_Visor_Distracted", new Color(0.16f, 0.98f, 0.36f, 1f), 0.1f, 0.60f, true, new Color(0.16f, 1.0f, 0.38f, 1f) * 1.8f),

                WeaponSteel = CreateOrUpdateLitMaterial(urpLit, "Mat_WeaponSteel", new Color(0.68f, 0.72f, 0.76f, 1f), 0.75f, 0.62f, false, Color.black),
                ShieldIdle = CreateOrUpdateLitMaterial(urpLit, "Mat_Shield_Idle", new Color(0.24f, 0.34f, 0.46f, 1f), 0.45f, 0.48f, false, Color.black),
                ShieldBlock = CreateOrUpdateLitMaterial(urpLit, "Mat_Shield_Block", new Color(0.18f, 0.85f, 1.0f, 1f), 0.35f, 0.60f, true, new Color(0.15f, 0.85f, 1.0f, 1f) * 1.4f),
                EnemyCoatDefault = CreateOrUpdateLitMaterial(urpLit, "Mat_EnemyCoat_Default", new Color(0.353f, 0.176f, 0.196f, 1f), 0.08f, 0.28f, true, Color.black),
                EnemyWeapon = CreateOrUpdateLitMaterial(urpLit, "Mat_EnemyWeapon", new Color(0.76f, 0.28f, 0.24f, 1f), 0.65f, 0.55f, false, Color.black),
                TelegraphNormal = CreateOrUpdateLitMaterial(urpLit, "Mat_Telegraph_Normal", new Color(1.0f, 0.28f, 0.10f, 1f), 0.0f, 0.45f, true, new Color(1.0f, 0.28f, 0.10f, 1f) * 1.6f),
                TelegraphBoosted = CreateOrUpdateLitMaterial(urpLit, "Mat_Telegraph_Boosted", new Color(0.0f, 0.96f, 1.0f, 1f), 0.0f, 0.55f, true, new Color(0.0f, 0.96f, 1.0f, 1f) * 2.0f)
            };

            AssetDatabase.SaveAssets();
            return palette;
        }

        private static Material CreateOrUpdateLitMaterial(
            Shader urpLit,
            string assetName,
            Color baseColor,
            float metallic,
            float smoothness,
            bool enableEmission,
            Color emissionColor)
        {
            string assetPath = $"{MaterialsFolder}/{assetName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetFloat(SurfacePropId, 0.0f);
            mat.SetFloat(BlendPropId, 0.0f);
            mat.SetFloat(AlphaClipPropId, 0.0f);
            mat.SetFloat(SrcBlendPropId, (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat(DstBlendPropId, (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetFloat(SrcBlendAlphaPropId, (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat(DstBlendAlphaPropId, (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetFloat(ZWritePropId, 1.0f);
            mat.SetFloat(CullPropId, (float)CullMode.Back);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = (int)RenderQueue.Geometry;

            mat.SetColor(BaseColorPropId, baseColor);
            mat.SetFloat(MetallicPropId, metallic);
            mat.SetFloat(SmoothnessPropId, smoothness);

            if (enableEmission)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorPropId, emissionColor);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor(EmissionColorPropId, Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateTransparentLitMaterial(
            Shader urpLit,
            string assetName,
            Color baseColor,
            Color emissionColor)
        {
            string assetPath = $"{MaterialsFolder}/{assetName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetFloat(SurfacePropId, 1.0f);
            mat.SetFloat(BlendPropId, 0.0f);
            mat.SetFloat(BlendPreserveSpecPropId, 0.0f);
            mat.SetFloat(AlphaClipPropId, 0.0f);
            mat.SetFloat(SrcBlendPropId, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat(DstBlendPropId, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat(SrcBlendAlphaPropId, (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat(DstBlendAlphaPropId, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat(ZWritePropId, 0.0f);
            mat.SetFloat(CullPropId, (float)CullMode.Off);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;

            mat.SetColor(BaseColorPropId, baseColor);
            mat.SetFloat(MetallicPropId, 0.0f);
            mat.SetFloat(SmoothnessPropId, 0.25f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor(EmissionColorPropId, emissionColor);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void DestroyExistingWorldRoots(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null)
                {
                    continue;
                }

                for (int j = 0; j < ManagedWorldRootNames.Length; j++)
                {
                    if (string.Equals(root.name, ManagedWorldRootNames[j], StringComparison.Ordinal))
                    {
                        UnityEngine.Object.DestroyImmediate(root);
                        break;
                    }
                }
            }
        }

        private static void RunSceneBudgetAndReferenceAudit(Scene scene)
        {
            int missingScripts = 0;
            int nullRefs = 0;
            int nonUrpMaterials = 0;
            int totalTriangles = 0;
            int rendererCount = 0;
            int activeDirectionalShadowCasters = 0;
            int activeOtherShadowCasters = 0;
            int townNpcCount = 0;
            int townPropCount = 0;
            bool hasPlayer = false;
            bool hasTownCamera = false;
            bool hasDoor = false;
            bool hasCutsceneDirector = false;
            bool hasDeadDrop = false;

            HashSet<Material> uniqueMaterials = new HashSet<Material>();
            List<GameObject> allObjects = new List<GameObject>(256);
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CollectHierarchy(roots[i], allObjects);
            }

            for (int i = 0; i < allObjects.Count; i++)
            {
                GameObject go = allObjects[i];
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);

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

                Renderer meshRenderer = go.GetComponent<Renderer>();
                MeshFilter meshFilter = go.GetComponent<MeshFilter>();
                if (meshRenderer != null)
                {
                    rendererCount++;
                    Material[] sharedMats = meshRenderer.sharedMaterials;
                    for (int m = 0; m < sharedMats.Length; m++)
                    {
                        Material mat = sharedMats[m];
                        if (mat == null || mat.shader == null || !string.Equals(mat.shader.name, UrpLitShaderName, StringComparison.Ordinal))
                        {
                            nonUrpMaterials++;
                            Debug.LogError($"[WorldSceneBuilder] Invalid or non-URP Lit material on '{go.name}': {(mat != null && mat.shader != null ? mat.shader.name : "null")}");
                        }
                        else
                        {
                            uniqueMaterials.Add(mat);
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

                if (go.GetComponent<TownNpcAgent>() != null) townNpcCount++;
                if (go.GetComponent<TownPropInteractable>() != null) townPropCount++;
                if (go.GetComponent<TownPlayerController>() != null) hasPlayer = true;
                if (go.GetComponent<TownCameraController>() != null) hasTownCamera = true;
                if (go.GetComponent<LockableDoorController>() != null) hasDoor = true;
                if (go.GetComponent<CutsceneDirectorController>() != null) hasCutsceneDirector = true;
                if (go.GetComponent<AlleyDeadDropVisual>() != null) hasDeadDrop = true;

                MonoBehaviour[] behaviors = go.GetComponents<MonoBehaviour>();
                for (int b = 0; b < behaviors.Length; b++)
                {
                    MonoBehaviour mb = behaviors[b];
                    if (mb == null)
                    {
                        missingScripts++;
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
                            Debug.LogError($"[WorldSceneBuilder] Null serialized reference: {mb.GetType().Name}.{prop.propertyPath} on '{go.name}'.");
                        }
                    }
                }
            }

            Debug.Log(
                $"[WorldSceneBuilder] Audit: triangles={totalTriangles}/{MaxTriangleBudget}, " +
                $"renderers={rendererCount}/{MaxRendererBudget}, uniqueMaterials={uniqueMaterials.Count}/{MaxUniqueMaterialBudget}, " +
                $"dirShadowCasters={activeDirectionalShadowCasters}, otherShadowCasters={activeOtherShadowCasters}, " +
                $"townNpcs={townNpcCount}, townProps={townPropCount}, hasPlayer={hasPlayer}, hasTownCamera={hasTownCamera}, hasDoor={hasDoor}, hasCutsceneDirector={hasCutsceneDirector}, hasDeadDrop={hasDeadDrop}, " +
                $"missingScripts={missingScripts}, nullRefs={nullRefs}, nonUrpMaterials={nonUrpMaterials}");

            if (missingScripts > 0 ||
                nullRefs > 0 ||
                nonUrpMaterials > 0 ||
                totalTriangles > MaxTriangleBudget ||
                rendererCount > MaxRendererBudget ||
                uniqueMaterials.Count > MaxUniqueMaterialBudget ||
                activeDirectionalShadowCasters != 1 ||
                activeOtherShadowCasters != 0 ||
                townNpcCount != 6 ||
                townPropCount != 3 ||
                !hasPlayer ||
                !hasTownCamera ||
                !hasDoor ||
                !hasCutsceneDirector ||
                !hasDeadDrop)
            {
                throw new InvalidOperationException(
                    $"[WorldSceneBuilder] Scene audit failed: missingScripts={missingScripts}, nullRefs={nullRefs}, " +
                    $"nonUrpMaterials={nonUrpMaterials}, triangles={totalTriangles}, renderers={rendererCount}, " +
                    $"uniqueMaterials={uniqueMaterials.Count}, dirShadows={activeDirectionalShadowCasters}, otherShadows={activeOtherShadowCasters}, " +
                    $"townNpcs={townNpcCount}, hasCutsceneDirector={hasCutsceneDirector}, hasDeadDrop={hasDeadDrop}.");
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
