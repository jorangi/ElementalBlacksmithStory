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
    public class InventoryItemCardView : MonoBehaviour, IIdentifiable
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

        public uint Id { get; private set; }
        public bool IsEquipment { get; private set; }
        [SerializeField] private Image _itemIcon;
        [SerializeField] private TextMeshProUGUI _itemName;
        [SerializeField] private TextMeshProUGUI _itemAmount;
        [SerializeField] private Button _button;
        [SerializeField] private GameObject _highlight;

        [Header("장비 전용 표시")]
        [LabelText("속성 아이콘")]
        [SerializeField] private Image _elementIcon;
        [SerializeField] private Image _elementalFrame;
        [SerializeField] private Image _elementalBack;
        [LabelText("룬 슬롯")]
        [SerializeField] private RuneSlot[] _runes = new RuneSlot[3];

        public Observable<Unit> OnClickButtonAsObservable()
        {
            if (_button == null)
            {
                Debug.LogError("[InventoryItemCardView]_button이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _button.OnClickAsObservable();
        }
        public void SetItem(
            uint id,
            string name,
            Sprite icon,
            bool isEquipment,
            uint amount = 1,
            Sprite elementIcon = null,
            ElementType elementType = ElementType.None,
            Sprite[] runeImages = null,
            int runeSlotCount = 0)
        {
            if (_highlight != null) _highlight.SetActive(false);
            Id = id;
            if (_itemIcon != null) _itemIcon.sprite = icon;
            IsEquipment = isEquipment;
            //if (_itemName != null) _itemName.SetText(name);

            if (_itemAmount != null)
            {
                bool showAmount = !isEquipment && amount > 1;
                _itemAmount.gameObject.SetActive(showAmount);
                if (showAmount)
                {
                    _itemAmount.SetTextFormat("{0:N0}", amount);
                }
            }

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

            if (_runes != null)
            {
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
}