using System;
using Cysharp.Text;
using ElementalBlacksmithStory.Data;
using UnityEngine;

namespace ElementalBlacksmithStory.Effect
{
    /// <summary>
    /// 속성을 부여하는 효과
    /// </summary>
    [Serializable]
    public class AddElementEffect : IEffect
    {
        [SerializeField] private ElementType elementType;

        public ElementType ElementType => elementType;
        public string Description => ZString.Format("무기에 {0} 속성을 추가합니다.", elementType);

        public void OnEquip() { }
        public void OnUnequip() { }
    }
}
