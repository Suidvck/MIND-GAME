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
    /// Constructs the Cold War Checkpoint & Backroom 3D placeholder environment, URP Lit materials,
    /// zone lighting, and full Gameplay/World component wiring into the active scene.
    /// </summary>
    public static class WorldSceneBuilder
    {
        public const string MaterialsFolder = "Assets/_Project/Materials";
        public const string ScenesFolder = "Assets/_Project/Scenes";
        public const string SceneAssetPath = ScenesFolder + "/MindGame.unity";
        public const string UrpLitShaderName = "Universal Render Pipeline/Lit";

        private const int MaxTriangleBudget = 15000;
        private const int MaxRendererBudget = 80;

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int MetallicPropId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessPropId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

        private static readonly string[] ManagedWorldRootNames =
        {
            "[Systems]",
            "Main Camera",
            "[World_Checkpoint]",
            "[World_Door]",
            "[World_Backroom]"
        };

        private sealed class MaterialPalette
        {
            public Material CheckpointFloor;
            public Material CheckpointWall;
            public Material CheckpointDesk;
            public Material PropShelf;
            public Material DividerWall;
            public Material SteelDoor;
            public Material BackroomFloor;
            public Material BackroomWall;
            public Material ArenaMarker;
            public Material LampFixture;

            public Material ItemCoffee;
            public Material ItemCigarette;
            public Material ItemNewspaper;
            public Material ItemHighlight;

            public Material LampLockedRed;
            public Material LampUnlockedGreen;

            public Material NpcCoatDefault;
            public Material NpcHead;
            public Material VisorLookingAt;
            public Material VisorLookingAway;
            public Material VisorDistracted;

            public Material PlayerGuard;
            public Material WeaponSteel;
            public Material ShieldIdle;
            public Material ShieldBlock;
            public Material EnemyCoatDefault;
            public Material EnemyWeapon;
            public Material TelegraphNormal;
            public Material TelegraphBoosted;
        }

        /// <summary>
        /// Standalone batchmode / MenuItem helper that generates assets, builds the world into a fresh scene,
        /// saves MindGame.unity, and registers it in EditorBuildSettings.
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

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(SceneAssetPath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[WorldSceneBuilder] Built and saved {SceneAssetPath} cleanly.");
        }

        /// <summary>
        /// Populates the active scene with the complete MIND GAME placeholder 3D world, URP Lit materials,
        /// lighting rig, and wired Gameplay/World references. Used by PrototypeMasterBuilder.
        /// </summary>
        public static void BuildWorldIntoActiveScene()
        {
            Shader urpLit = Shader.Find(UrpLitShaderName);
            if (urpLit == null)
            {
                throw new InvalidOperationException($"[WorldSceneBuilder] Required shader '{UrpLitShaderName}' could not be found.");
            }

            MaterialPalette mats = CreateOrUpdateMaterialPalette(urpLit);

            NpcQueueConfigSO queueConfig = AssetDatabase.LoadAssetAtPath<NpcQueueConfigSO>(PrototypeAssetGenerator.QueueConfigAssetPath);
            CombatConfigSO combatConfig = AssetDatabase.LoadAssetAtPath<CombatConfigSO>(PrototypeAssetGenerator.CombatConfigAssetPath);
            if (queueConfig == null || combatConfig == null)
            {
                PrototypeAssetGenerator.GenerateDefaultAssets();
                queueConfig = AssetDatabase.LoadAssetAtPath<NpcQueueConfigSO>(PrototypeAssetGenerator.QueueConfigAssetPath);
                combatConfig = AssetDatabase.LoadAssetAtPath<CombatConfigSO>(PrototypeAssetGenerator.CombatConfigAssetPath);
            }

            if (queueConfig == null || combatConfig == null)
            {
                throw new InvalidOperationException("[WorldSceneBuilder] Missing required ScriptableObject config assets in Assets/_Project/Data/Config/.");
            }

            Scene activeScene = SceneManager.GetActiveScene();
            DestroyExistingWorldRoots(activeScene);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.20f, 0.24f, 1f);
            RenderSettings.fog = false;

            // 1. [Systems]
            GameObject systemsGo = new GameObject("[Systems]");
            GameSessionController sessionController = systemsGo.AddComponent<GameSessionController>();
            StealMindReadController stealController = systemsGo.AddComponent<StealMindReadController>();
            ManipulationController manipulationController = systemsGo.AddComponent<ManipulationController>();
            DecisionLureController decisionLureController = systemsGo.AddComponent<DecisionLureController>();
            BackroomCombatController backroomCombatController = systemsGo.AddComponent<BackroomCombatController>();
            CheckpointInputInteractor checkpointInputInteractor = systemsGo.AddComponent<CheckpointInputInteractor>();

            // 2. Main Camera
            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.SetPositionAndRotation(new Vector3(0.0f, 2.15f, -3.55f), Quaternion.Euler(14.0f, 0.0f, 0.0f));
            Camera mainCam = cameraGo.AddComponent<Camera>();
            mainCam.fieldOfView = 50f;
            mainCam.nearClipPlane = 0.1f;
            mainCam.farClipPlane = 80f;
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.055f, 0.075f, 0.095f, 1f);
            cameraGo.AddComponent<AudioListener>();
            UniversalAdditionalCameraData urpCamData = cameraGo.GetComponent<UniversalAdditionalCameraData>();
            if (urpCamData == null)
            {
                urpCamData = cameraGo.AddComponent<UniversalAdditionalCameraData>();
            }
            urpCamData.renderShadows = true;
            urpCamData.renderPostProcessing = false;
            CameraRigController cameraRigController = cameraGo.AddComponent<CameraRigController>();

            // 3. [World_Checkpoint]
            GameObject checkpointRoot = new GameObject("[World_Checkpoint]");
            ZoneLightingController zoneLightingController = checkpointRoot.AddComponent<ZoneLightingController>();

            CreatePrimitive("CheckpointFloor", PrimitiveType.Cube, checkpointRoot.transform,
                new Vector3(0.0f, -0.1f, 0.0f), new Vector3(14.0f, 0.2f, 10.0f), mats.CheckpointFloor, true);
            CreatePrimitive("CheckpointBackWall", PrimitiveType.Cube, checkpointRoot.transform,
                new Vector3(0.0f, 2.2f, 5.1f), new Vector3(14.2f, 4.4f, 0.2f), mats.CheckpointWall, true);
            CreatePrimitive("CheckpointLeftWall", PrimitiveType.Cube, checkpointRoot.transform,
                new Vector3(-7.1f, 2.2f, 0.0f), new Vector3(0.2f, 4.4f, 10.2f), mats.CheckpointWall, true);
            CreatePrimitive("CheckpointDesk", PrimitiveType.Cube, checkpointRoot.transform,
                new Vector3(-0.40f, 0.50f, 0.00f), new Vector3(2.10f, 1.00f, 1.00f), mats.CheckpointDesk, true);
            CreatePrimitive("CheckpointLampFixture", PrimitiveType.Cube, checkpointRoot.transform,
                new Vector3(0.0f, 4.58f, 0.3f), new Vector3(2.8f, 0.12f, 0.45f), mats.LampFixture, false, false);

            CreateMarker("PlayerCheckpointStation", checkpointRoot.transform, new Vector3(0.0f, 0.0f, -1.6f), Quaternion.identity);

            GameObject propShelfRoot = new GameObject("PropShelf");
            propShelfRoot.transform.SetParent(checkpointRoot.transform, false);
            CreatePrimitive("PropShelfBase", PrimitiveType.Cube, propShelfRoot.transform,
                new Vector3(1.15f, 0.60f, 0.35f), new Vector3(1.00f, 1.20f, 0.55f), mats.PropShelf, true);

            CheckpointShelfItem coffeeItem = CreateShelfItem(
                "ShelfItem_Coffee",
                "CoffeeMesh",
                propShelfRoot.transform,
                ShelfItemType.Coffee,
                new Vector3(0.85f, 1.34f, 0.35f),
                new Vector3(0.26f, 0.30f, 0.26f),
                PrimitiveType.Cylinder,
                new Vector3(0.18f, 0.14f, 0.18f),
                mats.ItemCoffee,
                mats.ItemHighlight);

            CheckpointShelfItem cigaretteItem = CreateShelfItem(
                "ShelfItem_Cigarette",
                "CigaretteMesh",
                propShelfRoot.transform,
                ShelfItemType.Cigarette,
                new Vector3(1.15f, 1.28f, 0.35f),
                new Vector3(0.24f, 0.24f, 0.24f),
                PrimitiveType.Cube,
                new Vector3(0.16f, 0.16f, 0.10f),
                mats.ItemCigarette,
                mats.ItemHighlight);

            CheckpointShelfItem newspaperItem = CreateShelfItem(
                "ShelfItem_Newspaper",
                "NewspaperMesh",
                propShelfRoot.transform,
                ShelfItemType.Newspaper,
                new Vector3(1.45f, 1.24f, 0.35f),
                new Vector3(0.32f, 0.18f, 0.36f),
                PrimitiveType.Cube,
                new Vector3(0.28f, 0.08f, 0.34f),
                mats.ItemNewspaper,
                mats.ItemHighlight);

            Transform npcSpawnMarker = CreateMarker("NpcSpawnMarker", checkpointRoot.transform, new Vector3(-6.0f, 0.0f, 1.65f), Quaternion.identity);
            Transform npcDeskMarker = CreateMarker("NpcDeskMarker", checkpointRoot.transform, new Vector3(0.0f, 0.0f, 1.35f), Quaternion.Euler(0f, 180f, 0f));
            Transform npcExitMarker = CreateMarker("NpcExitMarker", checkpointRoot.transform, new Vector3(6.0f, 0.0f, 1.65f), Quaternion.identity);
            Transform cameraAnchorCheckpoint = CreateMarker("CameraAnchor_Checkpoint", checkpointRoot.transform, new Vector3(0.0f, 2.15f, -3.55f), Quaternion.Euler(14.0f, 0.0f, 0.0f));

            GameObject npcActorGo = new GameObject("NpcActor");
            npcActorGo.transform.SetParent(checkpointRoot.transform, false);
            npcActorGo.transform.SetPositionAndRotation(new Vector3(0.0f, 0.0f, 1.35f), Quaternion.Euler(0.0f, 180.0f, 0.0f));
            NpcActorController npcActorController = npcActorGo.AddComponent<NpcActorController>();
            NpcVisualRig npcVisualRig = npcActorGo.AddComponent<NpcVisualRig>();

            Renderer npcBodyRenderer = CreatePrimitive("NpcBody", PrimitiveType.Capsule, npcActorGo.transform,
                new Vector3(0.0f, 0.72f, 0.0f), new Vector3(0.62f, 0.72f, 0.52f), mats.NpcCoatDefault, false);

            GameObject npcHeadPivotGo = new GameObject("NpcHeadPivot");
            npcHeadPivotGo.transform.SetParent(npcActorGo.transform, false);
            npcHeadPivotGo.transform.localPosition = new Vector3(0.0f, 1.62f, 0.0f);

            CreatePrimitive("NpcHead", PrimitiveType.Cube, npcHeadPivotGo.transform,
                Vector3.zero, new Vector3(0.42f, 0.42f, 0.42f), mats.NpcHead, false);
            Renderer npcVisorRenderer = CreatePrimitive("NpcEyeVisor", PrimitiveType.Cube, npcHeadPivotGo.transform,
                new Vector3(0.0f, 0.04f, 0.20f), new Vector3(0.36f, 0.11f, 0.08f), mats.VisorLookingAt, false);
            Renderer npcStatusBeaconRenderer = CreatePrimitive("NpcStatusBeacon", PrimitiveType.Cylinder, npcActorGo.transform,
                new Vector3(0.0f, 2.08f, 0.0f), new Vector3(0.50f, 0.035f, 0.50f), mats.VisorLookingAt, false, false);

            GameObject lightingContainer = new GameObject("Lighting");
            lightingContainer.transform.SetParent(checkpointRoot.transform, false);

            Light checkpointSpotLight = CreateLight(
                "Light_CheckpointFluorescent",
                lightingContainer.transform,
                LightType.Spot,
                new Vector3(0.0f, 4.4f, 0.3f),
                Quaternion.Euler(82f, 0f, 0f),
                new Color(0.82f, 0.94f, 1.0f, 1f),
                34f,
                14f,
                95f,
                55f,
                LightShadows.Soft,
                0.72f);

            Light checkpointFillLight = CreateLight(
                "Light_CheckpointFill",
                lightingContainer.transform,
                LightType.Point,
                new Vector3(0.0f, 2.4f, -2.0f),
                Quaternion.identity,
                new Color(0.70f, 0.80f, 0.88f, 1f),
                7f,
                10f,
                60f,
                30f,
                LightShadows.None,
                0.0f);

            Light ambientDirectionalLight = CreateLight(
                "Light_AmbientDirectional",
                lightingContainer.transform,
                LightType.Directional,
                new Vector3(0.0f, 8.0f, 0.0f),
                Quaternion.Euler(50f, -30f, 0f),
                new Color(0.55f, 0.65f, 0.78f, 1f),
                0.22f,
                100f,
                60f,
                30f,
                LightShadows.None,
                0.0f);

            // 4. [World_Door]
            GameObject doorRoot = new GameObject("[World_Door]");
            CreatePrimitive("DividerWall_South", PrimitiveType.Cube, doorRoot.transform,
                new Vector3(7.0f, 2.2f, -3.1f), new Vector3(0.35f, 4.4f, 3.8f), mats.DividerWall, true);
            CreatePrimitive("DividerWall_North", PrimitiveType.Cube, doorRoot.transform,
                new Vector3(7.0f, 2.2f, 2.7f), new Vector3(0.35f, 4.4f, 4.6f), mats.DividerWall, true);
            CreatePrimitive("DividerWall_Header", PrimitiveType.Cube, doorRoot.transform,
                new Vector3(7.0f, 3.45f, -0.4f), new Vector3(0.35f, 1.9f, 1.6f), mats.DividerWall, true);

            GameObject lockableDoorGo = new GameObject("LockableDoor");
            lockableDoorGo.transform.SetParent(doorRoot.transform, false);
            lockableDoorGo.transform.localPosition = new Vector3(7.0f, 0.0f, -0.4f);
            LockableDoorController doorController = lockableDoorGo.AddComponent<LockableDoorController>();

            GameObject doorHingePivot = new GameObject("DoorHingePivot");
            doorHingePivot.transform.SetParent(lockableDoorGo.transform, false);
            doorHingePivot.transform.localPosition = new Vector3(0.0f, 0.0f, 0.8f);

            Renderer doorSlabRenderer = CreatePrimitive("DoorSlab", PrimitiveType.Cube, doorHingePivot.transform,
                new Vector3(0.0f, 1.25f, -0.8f), new Vector3(0.25f, 2.5f, 1.6f), mats.SteelDoor, true);
            Collider doorCollider = doorSlabRenderer.GetComponent<Collider>();

            Renderer lockIndicatorRenderer = CreatePrimitive("LockIndicatorLamp", PrimitiveType.Cube, lockableDoorGo.transform,
                new Vector3(0.0f, 2.68f, 0.0f), new Vector3(0.46f, 0.20f, 0.56f), mats.LampUnlockedGreen, false, false);

            // 5. [World_Backroom]
            GameObject backroomRoot = new GameObject("[World_Backroom]");
            CreatePrimitive("BackroomFloor", PrimitiveType.Cube, backroomRoot.transform,
                new Vector3(13.0f, -0.1f, 0.0f), new Vector3(12.0f, 0.2f, 10.0f), mats.BackroomFloor, true);

            CreatePrimitive("ArenaBorder_North", PrimitiveType.Cube, backroomRoot.transform,
                new Vector3(13.0f, 0.005f, 4.0f), new Vector3(10.1f, 0.01f, 0.10f), mats.ArenaMarker, false, false);
            CreatePrimitive("ArenaBorder_South", PrimitiveType.Cube, backroomRoot.transform,
                new Vector3(13.0f, 0.005f, -4.0f), new Vector3(10.1f, 0.01f, 0.10f), mats.ArenaMarker, false, false);
            CreatePrimitive("ArenaBorder_West", PrimitiveType.Cube, backroomRoot.transform,
                new Vector3(8.0f, 0.005f, 0.0f), new Vector3(0.10f, 0.01f, 8.1f), mats.ArenaMarker, false, false);
            CreatePrimitive("ArenaBorder_East", PrimitiveType.Cube, backroomRoot.transform,
                new Vector3(18.0f, 0.005f, 0.0f), new Vector3(0.10f, 0.01f, 8.1f), mats.ArenaMarker, false, false);

            CreatePrimitive("BackroomBackWall", PrimitiveType.Cube, backroomRoot.transform,
                new Vector3(13.0f, 2.2f, 5.1f), new Vector3(12.2f, 4.4f, 0.2f), mats.BackroomWall, true);
            CreatePrimitive("BackroomEastWall", PrimitiveType.Cube, backroomRoot.transform,
                new Vector3(19.1f, 2.2f, 0.0f), new Vector3(0.2f, 4.4f, 10.2f), mats.BackroomWall, true);
            CreatePrimitive("BackroomLowFrontWall", PrimitiveType.Cube, backroomRoot.transform,
                new Vector3(13.0f, 0.35f, -5.05f), new Vector3(12.2f, 0.70f, 0.15f), mats.BackroomWall, true);

            Light backroomSpotLight = CreateLight(
                "Light_BackroomSpotlight",
                backroomRoot.transform,
                LightType.Spot,
                new Vector3(13.0f, 5.2f, 0.0f),
                Quaternion.Euler(90f, 0f, 0f),
                new Color(1.0f, 0.88f, 0.68f, 1f),
                6f,
                15f,
                86f,
                42f,
                LightShadows.None,
                0.88f);

            CreatePrimitive("BackroomLampFixture", PrimitiveType.Cylinder, backroomRoot.transform,
                new Vector3(13.0f, 5.45f, 0.0f), new Vector3(0.65f, 0.12f, 0.65f), mats.LampFixture, false, false);

            Transform backroomPlayerSpawn = CreateMarker("BackroomPlayerSpawn", backroomRoot.transform, new Vector3(10.5f, 0.0f, 0.0f), Quaternion.Euler(0f, 90f, 0f));
            Transform backroomEnemySpawn = CreateMarker("BackroomEnemySpawn", backroomRoot.transform, new Vector3(14.5f, 0.0f, 0.0f), Quaternion.Euler(0f, -90f, 0f));
            Transform cameraAnchorBackroom = CreateMarker("CameraAnchor_Backroom", backroomRoot.transform, new Vector3(13.0f, 5.20f, -6.20f), Quaternion.Euler(36.0f, 0.0f, 0.0f));

            GameObject playerCombatantGo = new GameObject("PlayerCombatant");
            playerCombatantGo.transform.SetParent(backroomRoot.transform, false);
            playerCombatantGo.transform.SetPositionAndRotation(new Vector3(10.5f, 0.0f, 0.0f), Quaternion.Euler(0f, 90f, 0f));
            CapsuleCollider playerHurtbox = playerCombatantGo.AddComponent<CapsuleCollider>();
            playerHurtbox.center = new Vector3(0f, 0.9f, 0f);
            playerHurtbox.height = 1.8f;
            playerHurtbox.radius = 0.42f;
            PlayerCombatant playerCombatant = playerCombatantGo.AddComponent<PlayerCombatant>();

            GameObject enemyCombatantGo = new GameObject("EnemyCombatant");
            enemyCombatantGo.transform.SetParent(backroomRoot.transform, false);
            enemyCombatantGo.transform.SetPositionAndRotation(new Vector3(14.5f, 0.0f, 0.0f), Quaternion.Euler(0f, -90f, 0f));
            CapsuleCollider enemyHurtbox = enemyCombatantGo.AddComponent<CapsuleCollider>();
            enemyHurtbox.center = new Vector3(0f, 0.9f, 0f);
            enemyHurtbox.height = 1.8f;
            enemyHurtbox.radius = 0.42f;
            EnemyCombatant enemyCombatant = enemyCombatantGo.AddComponent<EnemyCombatant>();

            GameObject combatVisualGo = new GameObject("CombatVisualRig");
            combatVisualGo.transform.SetParent(backroomRoot.transform, false);
            CombatVisualRig combatVisualRig = combatVisualGo.AddComponent<CombatVisualRig>();

            GameObject playerVisualRoot = new GameObject("PlayerVisualRoot");
            playerVisualRoot.transform.SetParent(combatVisualGo.transform, false);
            playerVisualRoot.transform.SetPositionAndRotation(new Vector3(10.5f, 0.0f, 0.0f), Quaternion.Euler(0f, 90f, 0f));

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
            enemyVisualRoot.transform.SetPositionAndRotation(new Vector3(14.5f, 0.0f, 0.0f), Quaternion.Euler(0f, -90f, 0f));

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

            // 6. Wire World components
            doorController.ConfigureReferences(
                doorHingePivot.transform,
                lockIndicatorRenderer,
                doorCollider,
                mats.LampLockedRed,
                mats.LampUnlockedGreen);

            npcVisualRig.ConfigureReferences(
                npcBodyRenderer,
                npcHeadPivotGo.transform,
                npcVisorRenderer,
                npcStatusBeaconRenderer,
                mats.VisorLookingAt,
                mats.VisorLookingAway,
                mats.VisorDistracted);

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

            zoneLightingController.ConfigureReferences(
                checkpointSpotLight,
                checkpointFillLight,
                backroomSpotLight,
                ambientDirectionalLight);

            // 7. Wire Gameplay components
            playerCombatant.ConfigureReferences(playerHurtbox);
            enemyCombatant.ConfigureReferences(enemyHurtbox);
            cameraRigController.ConfigureReferences(mainCam, cameraAnchorCheckpoint, cameraAnchorBackroom, 50f, 48f);
            cameraRigController.SnapToZone(GameZone.Checkpoint);

            npcActorController.ConfigureReferences(npcSpawnMarker, npcDeskMarker, npcExitMarker, npcVisualRig);
            stealController.ConfigureReferences(sessionController, npcActorController);
            manipulationController.ConfigureReferences(
                sessionController,
                npcActorController,
                new MonoBehaviour[] { coffeeItem, cigaretteItem, newspaperItem });
            backroomCombatController.ConfigureReferences(
                sessionController,
                combatConfig,
                playerCombatant,
                enemyCombatant,
                backroomPlayerSpawn,
                backroomEnemySpawn,
                combatVisualRig,
                cameraRigController);
            decisionLureController.ConfigureReferences(
                sessionController,
                npcActorController,
                backroomCombatController,
                backroomPlayerSpawn,
                backroomEnemySpawn,
                doorController,
                cameraRigController);
            checkpointInputInteractor.ConfigureReferences(sessionController, backroomCombatController, mainCam);
            sessionController.ConfigureReferences(
                queueConfig,
                combatConfig,
                npcActorController,
                stealController,
                manipulationController,
                decisionLureController,
                backroomCombatController,
                doorController,
                cameraRigController,
                combatVisualRig,
                true);

            // Mark all wired components dirty (including npcActorController after SetSessionController)
            EditorUtility.SetDirty(coffeeItem);
            EditorUtility.SetDirty(cigaretteItem);
            EditorUtility.SetDirty(newspaperItem);
            EditorUtility.SetDirty(doorController);
            EditorUtility.SetDirty(npcVisualRig);
            EditorUtility.SetDirty(combatVisualRig);
            EditorUtility.SetDirty(zoneLightingController);
            EditorUtility.SetDirty(playerCombatant);
            EditorUtility.SetDirty(enemyCombatant);
            EditorUtility.SetDirty(cameraRigController);
            EditorUtility.SetDirty(npcActorController);
            EditorUtility.SetDirty(stealController);
            EditorUtility.SetDirty(manipulationController);
            EditorUtility.SetDirty(backroomCombatController);
            EditorUtility.SetDirty(decisionLureController);
            EditorUtility.SetDirty(checkpointInputInteractor);
            EditorUtility.SetDirty(sessionController);

            EditorSceneManager.MarkSceneDirty(activeScene);
            ServiceRegistry.ClearAll();

            RunSceneBudgetAndReferenceAudit(activeScene);
        }

        private static CheckpointShelfItem CreateShelfItem(
            string rootName,
            string meshName,
            Transform parent,
            ShelfItemType itemType,
            Vector3 worldPos,
            Vector3 colliderSize,
            PrimitiveType primitiveType,
            Vector3 meshScale,
            Material defaultMat,
            Material highlightMat)
        {
            GameObject itemGo = new GameObject(rootName);
            itemGo.transform.SetParent(parent, false);
            itemGo.transform.localPosition = worldPos;

            BoxCollider boxCollider = itemGo.AddComponent<BoxCollider>();
            boxCollider.size = colliderSize;

            Renderer meshRenderer = CreatePrimitive(meshName, primitiveType, itemGo.transform,
                Vector3.zero, meshScale, defaultMat, false, true);

            CheckpointShelfItem shelfItem = itemGo.AddComponent<CheckpointShelfItem>();
            shelfItem.ConfigureReferences(itemType, boxCollider, new[] { meshRenderer }, defaultMat, highlightMat);
            return shelfItem;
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
                CheckpointFloor = CreateOrUpdateLitMaterial(urpLit, "Mat_CheckpointFloor", new Color(0.22f, 0.24f, 0.26f, 1f), 0.05f, 0.22f, false, Color.black),
                CheckpointWall = CreateOrUpdateLitMaterial(urpLit, "Mat_CheckpointWall", new Color(0.28f, 0.31f, 0.34f, 1f), 0.0f, 0.16f, false, Color.black),
                CheckpointDesk = CreateOrUpdateLitMaterial(urpLit, "Mat_CheckpointDesk", new Color(0.32f, 0.24f, 0.17f, 1f), 0.05f, 0.28f, false, Color.black),
                PropShelf = CreateOrUpdateLitMaterial(urpLit, "Mat_PropShelf", new Color(0.26f, 0.22f, 0.18f, 1f), 0.08f, 0.25f, false, Color.black),
                DividerWall = CreateOrUpdateLitMaterial(urpLit, "Mat_DividerWall", new Color(0.19f, 0.21f, 0.24f, 1f), 0.12f, 0.20f, false, Color.black),
                SteelDoor = CreateOrUpdateLitMaterial(urpLit, "Mat_SteelDoor", new Color(0.25f, 0.28f, 0.32f, 1f), 0.55f, 0.45f, false, Color.black),
                BackroomFloor = CreateOrUpdateLitMaterial(urpLit, "Mat_BackroomFloor", new Color(0.14f, 0.14f, 0.15f, 1f), 0.04f, 0.20f, false, Color.black),
                BackroomWall = CreateOrUpdateLitMaterial(urpLit, "Mat_BackroomWall", new Color(0.17f, 0.18f, 0.20f, 1f), 0.02f, 0.15f, false, Color.black),
                ArenaMarker = CreateOrUpdateLitMaterial(urpLit, "Mat_ArenaMarker", new Color(0.76f, 0.54f, 0.16f, 1f), 0.0f, 0.25f, true, new Color(0.32f, 0.22f, 0.05f, 1f)),
                LampFixture = CreateOrUpdateLitMaterial(urpLit, "Mat_LampFixture", new Color(0.86f, 0.90f, 0.94f, 1f), 0.0f, 0.40f, true, new Color(0.75f, 0.85f, 0.92f, 1f)),

                ItemCoffee = CreateOrUpdateLitMaterial(urpLit, "Mat_Item_Coffee", new Color(0.48f, 0.27f, 0.14f, 1f), 0.05f, 0.55f, false, Color.black),
                ItemCigarette = CreateOrUpdateLitMaterial(urpLit, "Mat_Item_Cigarette", new Color(0.84f, 0.22f, 0.18f, 1f), 0.0f, 0.25f, false, Color.black),
                ItemNewspaper = CreateOrUpdateLitMaterial(urpLit, "Mat_Item_Newspaper", new Color(0.82f, 0.80f, 0.72f, 1f), 0.0f, 0.12f, false, Color.black),
                ItemHighlight = CreateOrUpdateLitMaterial(urpLit, "Mat_Item_Highlight", new Color(0.12f, 0.92f, 1.0f, 1f), 0.0f, 0.50f, true, new Color(0.12f, 0.92f, 1.0f, 1f) * 1.4f),

                LampLockedRed = CreateOrUpdateLitMaterial(urpLit, "Mat_Lamp_LockedRed", new Color(0.95f, 0.14f, 0.12f, 1f), 0.0f, 0.50f, true, new Color(1.0f, 0.14f, 0.10f, 1f) * 1.8f),
                LampUnlockedGreen = CreateOrUpdateLitMaterial(urpLit, "Mat_Lamp_UnlockedGreen", new Color(0.14f, 0.92f, 0.32f, 1f), 0.0f, 0.50f, true, new Color(0.14f, 0.95f, 0.34f, 1f) * 1.6f),

                NpcCoatDefault = CreateOrUpdateLitMaterial(urpLit, "Mat_NpcCoat_Default", new Color(0.29f, 0.42f, 0.54f, 1f), 0.05f, 0.28f, true, Color.black),
                NpcHead = CreateOrUpdateLitMaterial(urpLit, "Mat_NpcHead", new Color(0.82f, 0.71f, 0.62f, 1f), 0.0f, 0.22f, false, Color.black),
                VisorLookingAt = CreateOrUpdateLitMaterial(urpLit, "Mat_Visor_LookingAt", new Color(0.96f, 0.22f, 0.14f, 1f), 0.1f, 0.60f, true, new Color(1.0f, 0.24f, 0.10f, 1f) * 1.6f),
                VisorLookingAway = CreateOrUpdateLitMaterial(urpLit, "Mat_Visor_LookingAway", new Color(0.96f, 0.68f, 0.14f, 1f), 0.1f, 0.60f, true, new Color(1.0f, 0.68f, 0.12f, 1f) * 1.3f),
                VisorDistracted = CreateOrUpdateLitMaterial(urpLit, "Mat_Visor_Distracted", new Color(0.16f, 0.98f, 0.36f, 1f), 0.1f, 0.60f, true, new Color(0.16f, 1.0f, 0.38f, 1f) * 1.8f),

                PlayerGuard = CreateOrUpdateLitMaterial(urpLit, "Mat_PlayerGuard", new Color(0.149f, 0.271f, 0.369f, 1f), 0.08f, 0.32f, true, Color.black),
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
            HashSet<Material> uniqueMaterials = new HashSet<Material>();

            List<GameObject> allObjects = new List<GameObject>(128);
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CollectHierarchy(roots[i], allObjects);
            }

            for (int i = 0; i < allObjects.Count; i++)
            {
                GameObject go = allObjects[i];
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);

                MeshRenderer meshRenderer = go.GetComponent<MeshRenderer>();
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

                    if (meshFilter != null && meshFilter.sharedMesh != null)
                    {
                        totalTriangles += meshFilter.sharedMesh.triangles.Length / 3;
                    }
                }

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
                        if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue == null)
                        {
                            nullRefs++;
                            Debug.LogError($"[WorldSceneBuilder] Null serialized reference: {mb.GetType().Name}.{prop.propertyPath} on '{go.name}'.");
                        }
                    }
                }
            }

            Debug.Log(
                $"[WorldSceneBuilder] Audit: triangles={totalTriangles}/{MaxTriangleBudget}, " +
                $"renderers={rendererCount}/{MaxRendererBudget}, uniqueMaterials={uniqueMaterials.Count}, " +
                $"missingScripts={missingScripts}, nullRefs={nullRefs}, nonUrpMaterials={nonUrpMaterials}");

            if (missingScripts > 0 || nullRefs > 0 || nonUrpMaterials > 0 ||
                totalTriangles > MaxTriangleBudget || rendererCount > MaxRendererBudget)
            {
                throw new InvalidOperationException(
                    $"[WorldSceneBuilder] Scene audit failed: missingScripts={missingScripts}, nullRefs={nullRefs}, " +
                    $"nonUrpMaterials={nonUrpMaterials}, triangles={totalTriangles}, renderers={rendererCount}.");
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
