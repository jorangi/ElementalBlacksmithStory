using UnityEngine;

namespace ElementalBlacksmithStory.Data
{
    public abstract class BaseMaterialData : ScriptableObject, IValuable, IIdentifiable
    {
        [Header("기본 정보")]
        public uint Id => uint.Parse(this.name);
        public abstract string DisplayName { get; }
        public abstract ulong Value { get; }
    }
    [CreateAssetMenu(fileName = "SO_MaterialData", menuName = "Scriptable Objects/SO_MaterialData")]
    public class SO_MaterialData : BaseMaterialData
    {
        [Header("재료 기본 정보")]
        public string materialName;
        public string description;
        [SerializeField] private ulong value = 0;
        public override string DisplayName => materialName;
        public override ulong Value => value;
    }
}