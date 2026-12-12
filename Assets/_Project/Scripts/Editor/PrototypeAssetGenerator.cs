using System.IO;
using MindGame.Core;
using UnityEditor;
using UnityEngine;

namespace MindGame.Editor
{
    public static class PrototypeAssetGenerator
    {
        public const string NpcFolder = "Assets/_Project/Data/NPCs";
        public const string ConfigFolder = "Assets/_Project/Data/Config";
        public const string IvanAssetPath = NpcFolder + "/NPC_Civilian_Ivan.asset";
        public const string NadiaAssetPath = NpcFolder + "/NPC_Civilian_Nadia.asset";
        public const string ViktorAssetPath = NpcFolder + "/NPC_Spy_Viktor.asset";
        public const string BorisAssetPath = NpcFolder + "/NPC_Civilian_Boris.asset";
        public const string ElenaAssetPath = NpcFolder + "/NPC_Civilian_Elena.asset";
        public const string DmitriAssetPath = NpcFolder + "/NPC_Civilian_Dmitri.asset";
        public const string QueueConfigAssetPath = ConfigFolder + "/NpcQueueConfig.asset";
        public const string TownDistrictConfigAssetPath = ConfigFolder + "/TownDistrictConfig.asset";
        public const string CombatConfigAssetPath = ConfigFolder + "/CombatConfig.asset";
        public const string ChapterCatalogAssetPath = ConfigFolder + "/ChapterCatalog.asset";

        [MenuItem("MindGame/Generate Default Data Assets")]
        public static void GenerateDefaultAssets()
        {
            EnsureFolder(NpcFolder);
            EnsureFolder(ConfigFolder);

            NpcProfileSO ivanSo = LoadOrCreateAsset<NpcProfileSO>(IvanAssetPath);
            ivanSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianIvan());
            EditorUtility.SetDirty(ivanSo);

            NpcProfileSO nadiaSo = LoadOrCreateAsset<NpcProfileSO>(NadiaAssetPath);
            nadiaSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianNadia());
            EditorUtility.SetDirty(nadiaSo);

            NpcProfileSO viktorSo = LoadOrCreateAsset<NpcProfileSO>(ViktorAssetPath);
            viktorSo.ApplyData(DefaultSampleNpcFactory.CreateSpyViktor());
            EditorUtility.SetDirty(viktorSo);

            NpcProfileSO borisSo = LoadOrCreateAsset<NpcProfileSO>(BorisAssetPath);
            borisSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianBoris());
            EditorUtility.SetDirty(borisSo);

            NpcProfileSO elenaSo = LoadOrCreateAsset<NpcProfileSO>(ElenaAssetPath);
            elenaSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianElena());
            EditorUtility.SetDirty(elenaSo);

            NpcProfileSO dmitriSo = LoadOrCreateAsset<NpcProfileSO>(DmitriAssetPath);
            dmitriSo.ApplyData(DefaultSampleNpcFactory.CreateCivilianDmitri());
            EditorUtility.SetDirty(dmitriSo);

            NpcQueueConfigSO queueConfig = LoadOrCreateAsset<NpcQueueConfigSO>(QueueConfigAssetPath);
            DefaultSampleNpcFactory.ApplyDefaultQueueTuning(queueConfig);
            queueConfig.npcProfiles.Clear();
            queueConfig.npcProfiles.Add(ivanSo);
            queueConfig.npcProfiles.Add(viktorSo);
            EditorUtility.SetDirty(queueConfig);

            NpcQueueConfigSO townConfig = LoadOrCreateAsset<NpcQueueConfigSO>(TownDistrictConfigAssetPath);
            DefaultSampleNpcFactory.ApplyDefaultTownDistrictTuning(townConfig);
            townConfig.npcProfiles.Clear();
            townConfig.npcProfiles.Add(ivanSo);
            townConfig.npcProfiles.Add(nadiaSo);
            townConfig.npcProfiles.Add(viktorSo);
            townConfig.npcProfiles.Add(borisSo);
            townConfig.npcProfiles.Add(elenaSo);
            townConfig.npcProfiles.Add(dmitriSo);
            EditorUtility.SetDirty(townConfig);

            CombatConfigSO combatConfig = LoadOrCreateAsset<CombatConfigSO>(CombatConfigAssetPath);
            DefaultSampleNpcFactory.ApplyDefaultCombatTuning(combatConfig);
            EditorUtility.SetDirty(combatConfig);

            ChapterCatalogSO chapterCatalog = LoadOrCreateAsset<ChapterCatalogSO>(ChapterCatalogAssetPath);
            chapterCatalog.chapters = DefaultSampleNpcFactory.CreateDefaultChapterCatalog();
            EditorUtility.SetDirty(chapterCatalog);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[PrototypeAssetGenerator] Generated default MIND GAME ScriptableObject assets successfully.");
        }

        private static T LoadOrCreateAsset<T>(string assetPath) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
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
