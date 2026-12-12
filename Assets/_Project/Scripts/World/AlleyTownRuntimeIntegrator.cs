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
        private const string EnvironmentScenePath = "Assets/AlleyTown/Scenes/AlleyTown.unity";
        private const string TownRootName = "[World_Town]";
        private const string EnvironmentRootName = "AlleyTown_Root";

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
            integrationStarted = true;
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
