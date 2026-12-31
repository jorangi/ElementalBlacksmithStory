using System;
using Alchemy.Inspector;
using Cysharp.Text;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class BargainRegisterItemView : MonoBehaviour
    {
        [Serializable]
        private struct RuneSlot
        {
            [LabelText("룬 슬롯")]
            [SerializeField] private GameObject _root;
            [LabelText("룬 이미지")]
            [SerializeField] private Image _runeImage;

            public readonly GameObject Root => _root;
            public readonly Image RuneImage => _runeImage;
        }

        [SerializeField] private Image _itemIcon;
        [SerializeField] private TextMeshProUGUI _amountCount;
        [SerializeField] private GameObject _checkObject;
        [SerializeField] private Button _button;

        [Header("장비 전용 표시")]
        [LabelText("속성 아이콘")]
        [SerializeField] private Image _elementIcon;
        [SerializeField] private Image _elementalFrame;
        [SerializeField] private Image _elementalBack;
        [LabelText("룬 슬롯")]
        [SerializeField] private RuneSlot[] _runes = new RuneSlot[3];

        private bool isMultiple = false;
        private uint _cachedAmount;
        private uint _displayedAmount;
        private bool _isChecked;

        public uint ItemId { get; private set; }
        public bool IsEquipment { get; private set; }

        public Observable<Unit> OnButtonAsObservable()
        {
            if (_button == null)
            {
                Debug.LogWarning("[BargainRegisterItemView] 버튼이 등록되지 않았음.");
                return Observable.Empty<Unit>();
            }
            return _button.OnClickAsObservable();
        }
        public void SetIcon(Sprite sprite)
        {
            if (_itemIcon == null) return;
            _itemIcon.sprite = sprite;
            _itemIcon.enabled = sprite != null;
        }
        public bool IsMutitple => isMultiple;
        public void SetAmount(uint amount)
        {
            _displayedAmount = amount;
            UpdateAmountVisibility();
        }
        public void Check(bool isCheck)
        {
            _isChecked = isCheck;
            if (_checkObject != null) _checkObject.SetActive(isCheck);
            if (!isCheck)
            {
                SetAmount(_cachedAmount);
            }
            else
            {
                UpdateAmountVisibility();
            }
        }

        public void SetData(
            uint id,
            Sprite sprite,
            uint amount = 1,
            bool isEquipment = false,
            Sprite elementIcon = null,
            ElementType elementType = ElementType.None,
            Sprite[] runeImages = null,
            int runeSlotCount = 0)
        {
            ItemId = id;
            IsEquipment = isEquipment;
            _cachedAmount = amount;
            isMultiple = !isEquipment && amount > 1;
            SetIcon(sprite);
            ApplyElementBadge(isEquipment, elementIcon, elementType);
            ApplyRuneSlots(isEquipment, runeImages, runeSlotCount);
            Check(false);
        }

        private void UpdateAmountVisibility()
        {
            if (_amountCount == null) return;
            bool showAmount = !IsEquipment && (_displayedAmount > 1 || (_isChecked && isMultiple && _displayedAmount > 0));
            _amountCount.gameObject.SetActive(showAmount);
            if (showAmount)
            {
                _amountCount.SetTextFormat("x{0}", _displayedAmount);
            }
        }

        private void ApplyElementBadge(bool isEquipment, Sprite elementIcon, ElementType elementType)
        {
            bool showElement = isEquipment && elementIcon != null;
            if (showElement)
            {
                ElementTypeHelper.GetBadgeColors(elementType, out Color frameColor, out Color backColor);
                if (_elementalFrame != null)
                {
                    _elementalFrame.color = frameColor;
                    _elementalFrame.gameObject.SetActive(true);
                }
                if (_elementalBack != null)
                {
                    _elementalBack.color = backColor;
                    _elementalBack.gameObject.SetActive(true);
                }
                if (_elementIcon != null)
                {
                    _elementIcon.sprite = elementIcon;
                    _elementIcon.gameObject.SetActive(true);
                }
            }
            else
            {
                if (_elementIcon != null) _elementIcon.gameObject.SetActive(false);
                if (_elementalFrame != null) _elementalFrame.gameObject.SetActive(false);
                if (_elementalBack != null) _elementalBack.gameObject.SetActive(false);
            }
        }

        private void ApplyRuneSlots(bool isEquipment, Sprite[] runeImages, int runeSlotCount)
        {
            if (_runes == null) return;

            int visibleSlotCount = isEquipment
                ? Mathf.Clamp(runeSlotCount, 0, _runes.Length)
                : 0;

            for (int i = 0; i < _runes.Length; i++)
            {
                GameObject slotRoot = _runes[i].Root;
                if (i >= visibleSlotCount)
                {
                    if (slotRoot != null) slotRoot.SetActive(false);
                    continue;
                }

                if (slotRoot != null) slotRoot.SetActive(true);
                Image runeImage = _runes[i].RuneImage;
                if (runeImage != null)
                {
                    Sprite runeSprite = runeImages != null && i < runeImages.Length ? runeImages[i] : null;
                    bool hasRune = runeSprite != null;
                    runeImage.sprite = runeSprite;
                    runeImage.gameObject.SetActive(hasRune);
                }
            }
        }
    }
}
