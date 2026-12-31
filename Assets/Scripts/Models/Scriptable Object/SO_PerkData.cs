using UnityEngine;

namespace ElementalBlacksmithStory.Data
{
    /// <summary>
    /// 용병 특성(특성) 데이터. 에셋 이름을 아이디로 사용
    /// </summary>
    [CreateAssetMenu(fileName = "SO_PerkData", menuName = "Scriptable Objects/SO_PerkData")]
    public class SO_PerkData : ScriptableObject, IIdentifiable
    {
        [Header("기본 데이터")]
        [Tooltip("특성 이름"), SerializeField]
        private string _perkName;
        [Tooltip("효과와 페널티 설명 (카드 뒷면과 특성 목록에 표시)"), TextArea(3, 8), SerializeField]
        private string _description;

        [Header("카드 연출")]
        [Tooltip("테두리와 배경에 입힐 색"), SerializeField]
        private Color _accentColor = Color.white;
        [Tooltip("캐릭터 뒤 장식 (없으면 표시하지 않음)"), SerializeField]
        private Sprite _backDecoration;
        [Tooltip("캐릭터 앞 장식 (없으면 표시하지 않음)"), SerializeField]
        private Sprite _frontDecoration;

        public uint Id => uint.Parse(name);
        public string PerkName => _perkName;
        public string Description => _description;
        public Color AccentColor => _accentColor;
        public Sprite BackDecoration => _backDecoration;
        public Sprite FrontDecoration => _frontDecoration;
    }
}
