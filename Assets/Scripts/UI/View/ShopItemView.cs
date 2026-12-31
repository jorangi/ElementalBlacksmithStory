using Cysharp.Text;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 상점 아이템(재료, 룬, 장비 등) 공통 카드 뷰 컴포넌트입니다.
    /// 아이콘, 이름, 가격, 보유 수량, 룬 소켓, 구매 버튼 및 인터랙션을 담당합니다.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ShopItemView : MonoBehaviour
    {
        [Header("기본 요소")]
        [SerializeField] private Image _iconImage;
        [SerializeField] private Image _baseImage;
        [SerializeField] private TextMeshProUGUI _nameText;
        [SerializeField] protected TextMeshProUGUI _priceText;
        [SerializeField] private Button _button;
        [SerializeField] private RectTransform _elementalRect;
        [SerializeField] private Image _elementalImage;
        [SerializeField] private Image _elementalFrame;
        [SerializeField] private Image _elementalBack;

        [Tooltip("보유 수량 텍스트 (예: '(1,000개 보유)')")]
        [SerializeField] private TextMeshProUGUI _amountInPocketText;

        [Tooltip("구매 불가 시 반투명")]
        [SerializeField] private CanvasGroup _canvasGroup;

        [Header("Rune Slots")]
        [Tooltip("3개 룬 소켓의 루트 오브젝트 (해금 여부에 따라 활성/비활성화)")]
        [SerializeField] private GameObject[] _runeSlotRoots;

        [Tooltip("각 소켓에 장착된 룬의 아이콘을 표시하는 Image")]
        [SerializeField] private Image[] _runeIconImages;

        public ulong Price { get; protected set; }
        public bool IsUniqueItem { get; protected set; }
        private string _itemName;

        /// <summary>
        /// 카드에 표시할 수량. 일반 상점은 재고(0: 품절, -1: 무한), 경매와 흥정은 묶음 수량.
        /// </summary>
        public int StockCount { get; protected set; } = 1;

        protected virtual void Awake()
        {
            if (_canvasGroup == null)
            {
                _canvasGroup = GetComponent<CanvasGroup>();
                if (_canvasGroup == null)
                {
                    _canvasGroup = gameObject.AddComponent<CanvasGroup>();
                }
            }

            if (_button == null)
            {
                _button = GetComponentInChildren<Button>();
            }

            if (_button != null && !_button.TryGetComponent<UIButtonSound>(out _))
            {
                _button.gameObject.AddComponent<UIButtonSound>();
            }
        }

        public void SetInteractable(bool interactable)
        {
            if (_button != null)
            {
                _button.interactable = interactable;
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = interactable ? 1.0f : 0.55f;
            }
        }

        public virtual void SetData(uint itemId, string itemName, ulong price, Sprite icon, bool isUniqueItem = false, int count = 1, bool isStock = false)
        {
            _itemName = itemName;
            Price = price;
            IsUniqueItem = isUniqueItem;
            SetPrice(price);
            SetIcon(icon);
            SetStockCount(count, isStock);

            if (!isUniqueItem)
            {
                SetElemental(ElementType.None, null);
                SetRuneSlotCount(0);
            }
            else if (_elementalRect != null)
            {
                _elementalRect.gameObject.SetActive(true);
            }

            if (_amountInPocketText != null)
            {
                _amountInPocketText.gameObject.SetActive(!isUniqueItem);
            }
        }

        public void SetElemental(ElementType elementType, Sprite elementIcon)
        {
            bool showElement = IsUniqueItem && elementIcon != null;
            if (showElement)
            {
                ElementTypeHelper.GetBadgeColors(elementType, out Color frameColor, out Color backColor);
                if (_elementalRect != null) _elementalRect.gameObject.SetActive(true);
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
                if (_elementalImage != null)
                {
                    _elementalImage.sprite = elementIcon;
                    _elementalImage.gameObject.SetActive(true);
                }
            }
            else
            {
                if (_elementalRect != null) _elementalRect.gameObject.SetActive(false);
                if (_elementalImage != null) _elementalImage.gameObject.SetActive(false);
                if (_elementalFrame != null) _elementalFrame.gameObject.SetActive(false);
                if (_elementalBack != null) _elementalBack.gameObject.SetActive(false);
            }
        }

        public void SetAmountInPocket(uint amount)
        {
            if (IsUniqueItem || _amountInPocketText == null) return;
            _amountInPocketText.SetTextFormat("({0:N0} 보유)", amount);
        }

        public void SetIcon(Sprite icon)
        {
            if (_iconImage != null)
            {
                _iconImage.sprite = icon;
                _iconImage.enabled = icon != null;
            }
        }

        public virtual void SetPrice(ulong price)
        {
            Price = price;
            if (_priceText != null)
            {
                _priceText.SetText(CurrencyFormatHelper.FormatGoldWithIcon(price));
            }
        }

        public void SetBaseColor(bool isOn)
        {
            _baseImage.color = isOn ? Color.orange : Color.white;
        }

        private void SetName(int count, bool isStock)
        {
            if (_nameText != null)
            {
                if (isStock && count == 0)
                {
                    _nameText.SetTextFormat("{0} <size=80%>(품절)</size>", _itemName);
                }
                else if (isStock && count > 0 && !IsUniqueItem)
                {
                    _nameText.SetTextFormat("{0} <size=80%>(재고 {1})</size>", _itemName, count);
                }
                else if (!isStock && count > 1)
                {
                    _nameText.SetTextFormat("{0} <size=80%>(x{1})</size>", _itemName, count);
                }
                else // 무한 재고, 낱개, 품절이 아닌 무기
                {
                    _nameText.SetText(_itemName);
                }
            }
        }

        /// <param name="isStock">true면 상점 재고, false면 경매와 흥정의 묶음 수량</param>
        public void SetStockCount(int stockCount, bool isStock)
        {
            StockCount = stockCount;
            SetName(StockCount, isStock);
        }

        /// <summary>
        /// 해금된 룬 소켓 수(0~3)에 따라 소켓 활성화 상태를 갱신
        /// </summary>
        public void SetRuneSlotCount(int unlockedCount)
        {
            if (_runeSlotRoots == null) return;

            for (int i = 0; i < _runeSlotRoots.Length; i++)
            {
                if (_runeSlotRoots[i] != null)
                {
                    _runeSlotRoots[i].SetActive(i < unlockedCount);
                }
            }
        }

        /// <summary>
        /// 특정 룬 소켓에 장착된 룬 아이콘을 적용 (null이면 비표시 또는 빈 슬롯)
        /// </summary>
        public void SetRuneIcon(int socketIndex, Sprite runeIcon)
        {
            if (_runeIconImages == null || socketIndex < 0 || socketIndex >= _runeIconImages.Length)
            {
                return;
            }

            var iconImage = _runeIconImages[socketIndex];
            if (iconImage == null) return;

            if (runeIcon != null)
            {
                iconImage.sprite = runeIcon;
                iconImage.enabled = true;
            }
            else
            {
                iconImage.enabled = false;
            }
        }

        /// <summary>
        /// 해금된 소켓 수 및 각 소켓의 룬 아이콘들을 일괄 적용
        /// </summary>
        public void SetRuneSlots(int unlockedCount, Sprite rune0 = null, Sprite rune1 = null, Sprite rune2 = null)
        {
            SetRuneSlotCount(unlockedCount);
            SetRuneIcon(0, rune0);
            SetRuneIcon(1, rune1);
            SetRuneIcon(2, rune2);
        }

        public Observable<Unit> OnClickAsObservable()
        {
            if (_button == null)
            {
                return Observable.Empty<Unit>();
            }
            return _button.OnClickAsObservable();
        }
    }
}
