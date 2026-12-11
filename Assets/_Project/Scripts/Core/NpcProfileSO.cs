using UnityEngine;

namespace MindGame.Core
{
    [CreateAssetMenu(fileName = "NPC_NewProfile", menuName = "MindGame/NPC Profile", order = 1)]
    public sealed class NpcProfileSO : ScriptableObject
    {
        [SerializeField] private NpcProfileData profileData = new NpcProfileData();

        public NpcProfileData ProfileData => profileData;

        public NpcProfileData ToRuntimeData()
        {
            return profileData != null ? profileData.Clone() : new NpcProfileData();
        }

        public void ApplyData(NpcProfileData source)
        {
            profileData = source != null ? source.Clone() : new NpcProfileData();
        }
    }
}
