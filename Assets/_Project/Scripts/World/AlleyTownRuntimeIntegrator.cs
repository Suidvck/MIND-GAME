using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MindGame.World
{
    /// <summary>
    /// Loads the AlleyTown art scene beside the playable MindGame scene, then hides only the
    /// legacy town dressing. Gameplay systems, spawn markers, NPC actors and mission areas stay
    /// in MindGame and keep their existing references.
    /// </summary>
    internal static class AlleyTownRuntimeIntegrator
    {
        private const string GameplaySceneName = "MindGame";
        private const string EnvironmentScenePath = "Assets/_Project/Scenes/LondonSpyWorldV3.unity";
        private const string TownRootName = "[World_Town]";
        private const string EnvironmentRootName = "LondonSpyWorld_V3_Root";

        private static bool integrationStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneLoadedHandler()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!string.Equals(scene.name, GameplaySceneName, StringComparison.Ordinal)) return;

            // Hide legacy dark room and divider wall immediately so they never flash before V3 finishes loading.
            DisableLegacyBackAlleyDressing();
            DisableLegacyDividerDoor();

            Scene environmentScene = SceneManager.GetSceneByPath(EnvironmentScenePath);
            if (environmentScene.isLoaded)
            {
                IntegrateEnvironment(environmentScene);
                return;
            }

            if (integrationStarted)
            {
                return;
            }

            integrationStarted = true;
            AsyncOperation load;
            try
            {
                load = SceneManager.LoadSceneAsync(EnvironmentScenePath, LoadSceneMode.Additive);
            }
            catch (Exception exception)
            {
                integrationStarted = false;
                Debug.LogError($"[AlleyTown] Could not load {EnvironmentScenePath}. Add it to Build Settings after MindGame.unity. {exception.Message}");
                return;
            }

            if (load == null)
            {
                integrationStarted = false;
                Debug.LogError($"[AlleyTown] Could not load {EnvironmentScenePath}. Add it to Build Settings after MindGame.unity.");
                return;
            }

            load.completed += _ =>
            {
                Scene loadedScene = SceneManager.GetSceneByPath(EnvironmentScenePath);
                if (!loadedScene.IsValid() || !loadedScene.isLoaded)
                {
                    integrationStarted = false;
                    Debug.LogError($"[AlleyTown] Scene load completed without a loaded scene: {EnvironmentScenePath}.");
                    return;
                }

                IntegrateEnvironment(loadedScene);
            };
        }

        private static void IntegrateEnvironment(Scene environmentScene)
        {
            GameObject townRoot = GameObject.Find(TownRootName);
            GameObject environmentRoot = FindRoot(environmentScene, EnvironmentRootName);
            if (townRoot == null || environmentRoot == null)
            {
                Debug.LogError($"[AlleyTown] Integration needs {TownRootName} in MindGame and {EnvironmentRootName} in AlleyTown.");
                SceneManager.UnloadSceneAsync(environmentScene);
                integrationStarted = false;
                return;
            }

            DisableSceneCameraAndKeyLight(environmentScene);
            PreserveInteractiveProps(townRoot.transform);
            DisableLegacyTownDressing(townRoot.transform);
            DisableLegacyBackAlleyDressing();
            DisableLegacyDividerDoor();
            EnsureSkyboxRendering();
            MindGame.Core.WorldLayoutState.LondonV3Active = true;
            integrationStarted = true;
        }

        private static void EnsureSkyboxRendering()
        {
            Camera cam = Camera.main;
            if (cam != null && cam.clearFlags != CameraClearFlags.Skybox)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
            }

            if (RenderSettings.skybox != null)
            {
                DynamicGI.UpdateEnvironment();
            }
        }

        private static GameObject FindRoot(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (string.Equals(roots[i].name, rootName, StringComparison.Ordinal))
                {
                    return roots[i];
                }
            }

            return null;
        }

        private static void DisableSceneCameraAndKeyLight(Scene environmentScene)
        {
            GameObject[] roots = environmentScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                string rootName = roots[i].name;
                if (string.Equals(rootName, "Main Camera", StringComparison.Ordinal) ||
                    string.Equals(rootName, "Directional Light", StringComparison.Ordinal))
                {
                    roots[i].SetActive(false);
                }

                // The asset scene is the visual world. Keep its playable meshes and local lights,
                // but remove the showcase plinth so the town reads as a traversable environment.
                DisableNamedVisuals(roots[i].transform, "Diorama_Island_Plinth");
            }
        }

        private static void PreserveInteractiveProps(Transform townRoot)
        {
            TownPropInteractable[] props = townRoot.GetComponentsInChildren<TownPropInteractable>(true);
            for (int i = 0; i < props.Length; i++)
            {
                props[i].transform.SetParent(townRoot, true);
            }
        }

        private static void DisableLegacyTownDressing(Transform townRoot)
        {
            DisableChild(townRoot, "TownGround");
            DisableChild(townRoot, "CentralFountain");
            DisableChild(townRoot, "WestKafeZarya");
            DisableChild(townRoot, "NorthNewsstand");
            DisableChild(townRoot, "SouthWestTobaccoKiosk");
            DisableChild(townRoot, "PerimeterFacades");
            // These were omitted from the original cleanup: their solid perimeter wall and
            // duplicate light rig remained active underneath the additive AlleyTown environment.
            DisableChild(townRoot, "Lighting");
        }

        private static void DisableLegacyBackAlleyDressing()
        {
            GameObject alley = GameObject.Find("[World_BackAlley]");
            if (alley == null) return;
            DisableChild(alley.transform, "BackAlleyGround");
            DisableChild(alley.transform, "ArenaBorder_North");
            DisableChild(alley.transform, "ArenaBorder_South");
            DisableChild(alley.transform, "ArenaBorder_West");
            DisableChild(alley.transform, "ArenaBorder_East");
            DisableChild(alley.transform, "AlleyBackWall");
            DisableChild(alley.transform, "AlleyEastWall");
            DisableChild(alley.transform, "AlleyLowFrontWall");
            DisableChild(alley.transform, "BackAlleyLampFixture");
            DisableChild(alley.transform, "Light_AlleySpotlight");
        }

        private static void DisableLegacyDividerDoor()
        {
            GameObject doorRoot = GameObject.Find("[World_Door]");
            if (doorRoot == null) return;
            // Keep the GameObject and LockableDoorController alive to avoid null refs,
            // but hide all legacy divider wall & steel door meshes/colliders in V3.
            Renderer[] renderers = doorRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].enabled = false;
            }
            Collider[] colliders = doorRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null) colliders[i].enabled = false;
            }
        }

        private static void DisableNamedVisuals(Transform parent, string objectName)
        {
            if (string.Equals(parent.name, objectName, StringComparison.Ordinal))
            {
                Renderer[] renderers = parent.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = false;
                Collider[] colliders = parent.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
                return;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                DisableNamedVisuals(parent.GetChild(i), objectName);
            }
        }

        private static void DisableChild(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            if (child != null)
            {
                child.gameObject.SetActive(false);
            }
        }
    }
}
