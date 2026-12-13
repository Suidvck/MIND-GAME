using Unity.Jobs.LowLevel.Unsafe;
using UnityEditor;

namespace MindGame.Editor
{
    /// <summary>
    /// glTFast 6.14 trips the Jobs safety system while importing skinned GLBs
    /// (SortAndNormalizeBoneWeightsJob read/write hazard), so character GLBs never import. The importer is
    /// editor-only; turning the job debugger off for the editor session lets the import finish.
    /// </summary>
    [InitializeOnLoad]
    internal static class GltfSkinnedImportJobSafety
    {
        static GltfSkinnedImportJobSafety()
        {
            JobsUtility.JobDebuggerEnabled = false;
        }
    }
}
