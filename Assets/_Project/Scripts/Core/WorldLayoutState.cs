using UnityEngine;

namespace MindGame.Core
{
    /// <summary>Runtime flag set once the London V3 art map replaces the legacy town layout.</summary>
    public static class WorldLayoutState
    {
        /// <summary>True when LondonSpyWorldV3 is loaded: legacy hard-coded town obstacles/bounds no longer apply.</summary>
        public static bool LondonV3Active { get; set; }

        public const float V3MinX = -19.0f;
        public const float V3MaxX = 27.0f;
        public const float V3MinZ = -21.4f;
        public const float V3MaxZ = 21.4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            LondonV3Active = false;
        }
    }
}
