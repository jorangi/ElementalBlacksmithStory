using System;
using Alchemy.Inspector;
using Cysharp.Text;
using ElementalBlacksmithStory.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryStatTabView : MonoBehaviour
    {
        private enum StatDisplayFormat
        {
            Number,       // 실수값
            PerSecond,     // N/s값
            Percent,       // +45% / -10%
        }
        [BoxGroup("STAT 필드"), SerializeField]
        private StatInfo[] _statInfos;
        [Serializable]
        private struct StatInfo
        {
            [LabelText("스탯 타입")]
            public StatType _statType;
            [LabelText("스탯명")]
            public TextMeshProUGUI _title;
            [LabelText("스탯 값")]
            public TextMeshProUGUI _value;
            [LabelText("표시 방식")]
            public StatDisplayFormat _format;
        }
        [BoxGroup("착용 가능 필드"), LabelText("검 아이콘"), SerializeField]
        private Image _swordIcon;
        [BoxGroup("착용 가능 필드"), LabelText("활 아이콘"), SerializeField]
        private Image _bowIcon;
        [BoxGroup("착용 가능 필드"), LabelText("창 아이콘"), SerializeField]
        private Image _spearIcon;
        [BoxGroup("착용 가능 필드"), LabelText("둔기 아이콘"), SerializeField]
        private Image _bluntIcon;
        [BoxGroup("착용 가능 필드"), LabelText("마법책 아이콘"), SerializeField]
        private Image _grimoreIcon;

        [BoxGroup("착용 가능 필드"), LabelText("활성화 색상"), SerializeField]
        private Color _enableColor;
        [BoxGroup("착용 가능 필드"), LabelText("비활성화 색상"), SerializeField]
        private Color _disableColor;

        public void SetWeaponType(WeaponType weaponType)
        {
            _swordIcon.color = ((weaponType & WeaponType.Sword) != 0) ? _enableColor : _disableColor;
            _bowIcon.color = ((weaponType & WeaponType.Bow) != 0) ? _enableColor : _disableColor;
            _spearIcon.color = ((weaponType & WeaponType.Spear) != 0) ? _enableColor : _disableColor;
            _bluntIcon.color = ((weaponType & WeaponType.Blunt) != 0) ? _enableColor : _disableColor;
            _grimoreIcon.color = ((weaponType & WeaponType.Grimoire) != 0) ? _enableColor : _disableColor;
        }
        public void SetStat(StatType statType, float value)
        {
            for (int i = 0; i < _statInfos.Length; i++)
            {
                if (_statInfos[i]._statType == statType)
                {
                    switch (_statInfos[i]._format)
                    {
                        case StatDisplayFormat.Number:
                            _statInfos[i]._value.SetTextFormat("{0:N0}", value);
                            break;
                        case StatDisplayFormat.PerSecond:
                            _statInfos[i]._value.SetTextFormat("{0:0.##}/s", value);
                            break;
                        case StatDisplayFormat.Percent:
                            _statInfos[i]._value.SetTextFormat("{0:+0.#;-0.#;0}%", value * 100f);
                            break;
                        default:
                            _statInfos[i]._value.SetTextFormat("{0:N0}", value);
                            break;
                    }
                }
            }
        }
    }
}