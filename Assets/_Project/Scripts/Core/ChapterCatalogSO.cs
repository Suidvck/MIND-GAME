using System.Collections.Generic;
using UnityEngine;

namespace MindGame.Core
{
    [CreateAssetMenu(fileName = "ChapterCatalog", menuName = "MindGame/Chapter Catalog", order = 4)]
    public sealed class ChapterCatalogSO : ScriptableObject
    {
        [Header("Campaign Chapters")]
        public List<ChapterDefinitionData> chapters = new List<ChapterDefinitionData>();
    }
}
