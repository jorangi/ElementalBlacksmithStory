using UnityEngine;

namespace ElementalBlacksmithStory.Data
{
    [CreateAssetMenu(fileName = "SO_PerkDatabase", menuName = "Scriptable Objects/Database/SO_PerkDatabase")]
    public class SO_PerkDatabase : SO_BaseDatabase<SO_PerkData>
    {
#if UNITY_EDITOR
        [ContextMenu("데이터 자동 등록")]
        public override void AutoRegister() => base.AutoRegister();
#endif
    }
}
