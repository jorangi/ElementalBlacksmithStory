using System.Collections.Generic;
using UnityEngine;

namespace ElementalBlacksmithStory.Data
{
    [System.Flags]
    public enum WeaponType
    {
        None = 0,
        Sword = 1 << 0,
        Bow = 1 << 1,
        Blunt = 1 << 2,
        Spear = 1 << 3,
        Grimoire = 1 << 4
    }
    [CreateAssetMenu(fileName = "SO_Mercenary", menuName = "Scriptable Objects/SO_Mercenary")]
    public class SO_Mercenary : ScriptableObject, IIdentifiable
    {
        public uint Id => uint.Parse(name);


        [Header("용병 기본 데이터")]
        public string MercName;
        [Tooltip("이름 위에 표시할 칭호. 없으면 비워 둠"), SerializeField]
        private string _title;
        public string Title => _title;
        public uint SpriteId;
        [TextArea(3, 5)]
        public string Description;
        public WeaponType WeaponType;

        [Header("특성 카드")]
        [Tooltip("특성 카드에 보여줄 스탠딩 그림의 영역"), SerializeField]
        private SpriteFocus _cardFocus = new(0.5f, 0.05f, 0.55f);
        public SpriteFocus CardFocus => _cardFocus;

        [Header("특성 데이터")]
        [Tooltip("특성 칸이 열리는 레벨. 항목 수가 곧 칸 수"), SerializeField]
        private int[] _perkUnlockLevels = { 10, 20, 30, 40, 50 };
        public IReadOnlyList<int> PerkUnlockLevels => _perkUnlockLevels;

        [Header("스탯 데이터")]
        public List<BaseStat> BaseStats = new();

        public float GetBaseStat(StatType statType)
        {
            for (int i = 0; i < BaseStats.Count; i++)
            {
                if (BaseStats[i].StatType == statType)
                    return BaseStats[i].Value;
            }
            return 0f;
        }

        [Header("스킬 데이터")]
        private List<SkillData> Skills = new(); // 스킬 데이터
    }
}