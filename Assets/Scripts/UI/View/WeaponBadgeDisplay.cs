using System;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 무기의 속성 배지와 룬 칸 표시를 담당하는 직렬화 클래스. 뷰가 필드로 들고 사용합니다.
    /// </summary>
    [Serializable]
    public class WeaponBadgeDisplay
    {
        [Serializable]
        private struct RuneSlot
        {
            [SerializeField] private GameObject _root;
            [SerializeField] private Image _runeImage;

            public readonly GameObject Root => _root;
            public readonly Image RuneImage => _runeImage;
        }

        [SerializeField] private SO_ElementIconDatabase _elementIconDatabase;
        [SerializeField] private Image _elementalBack;
        [SerializeField] private Image _elementalFrame;
        [SerializeField] private Image _elementIcon;
        [SerializeField] private RuneSlot[] _runes = new RuneSlot[3];

        public void Hide()
        {
            if (_elementalBack != null) _elementalBack.gameObject.SetActive(false);
            SetRunes(null, 0);
        }

        /// <summary>
        /// 속성 배지 표시. 해당 속성의 아이콘이 없으면 배지 전체를 숨김
        /// </summary>
        public void SetElement(ElementType elementType)
        {
            if (_elementalBack == null) return;

            Sprite icon = _elementIconDatabase != null ? _elementIconDatabase.GetIcon(elementType) : null;
            bool isVisible = icon != null;
            // 테두리와 아이콘은 배경의 자식이라 함께 켜지고 꺼짐
            _elementalBack.gameObject.SetActive(isVisible);
            if (!isVisible) return;

            ElementTypeHelper.GetBadgeColors(elementType, out Color frameColor, out Color backColor);
            _elementalBack.color = backColor;
            if (_elementalFrame != null) _elementalFrame.color = frameColor;
            if (_elementIcon != null) _elementIcon.sprite = icon;
        }

        /// <summary>
        /// 활성 룬 칸 수만큼 칸을 켜고, 장착된 룬만 이미지를 표시
        /// </summary>
        public void SetRunes(Sprite[] runeSprites, int activeSlotCount)
        {
            if (_runes == null) return;

            for (int i = 0; i < _runes.Length; i++)
            {
                bool isActive = i < activeSlotCount;
                if (_runes[i].Root != null) _runes[i].Root.SetActive(isActive);

                Image runeImage = _runes[i].RuneImage;
                if (!isActive || runeImage == null) continue;

                Sprite sprite = runeSprites != null && i < runeSprites.Length ? runeSprites[i] : null;
                runeImage.sprite = sprite;
                runeImage.gameObject.SetActive(sprite != null);
            }
        }
    }
}
