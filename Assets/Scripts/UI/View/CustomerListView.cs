using System;
using System.Collections.Generic;
using System.Threading;
using Alchemy.Inspector;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class CustomerListView : MonoBehaviour, IVirtualScrollAdapter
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

        private const float ANIM_DURATION = 0.2f;
        private const float REMAINING_TIME_REFRESH_INTERVAL = 1f;
        /// <summary>
        /// 말풍선 패널
        /// </summary>
        [SerializeField] RectTransform Bubble;
        /// <summary>
        /// 말풍선 텍스트
        /// </summary>
        [SerializeField] TextMeshProUGUI bubbleText;
        [SerializeField] TextMeshProUGUI npcName;
        [SerializeField] private Image _itemImage;
        [SerializeField] private TextMeshProUGUI _itemName;
        [SerializeField] private TextMeshProUGUI _itemAmount;
        [SerializeField] private SO_ElementIconDatabase _elementIconDatabase;

        [Header("장비 전용 표시")]
        [LabelText("속성 아이콘")]
        [SerializeField] private Image _elementIcon;
        [SerializeField] private Image _elementalFrame;
        [SerializeField] private Image _elementalBack;
        [LabelText("룬 슬롯")]
        [SerializeField] private RuneSlot[] _runes = new RuneSlot[3];
        private CancellationTokenSource _cts;
        private MotionHandle motionHandle;
        [SerializeField] private Color rootPanelColor;
        [SerializeField] private RectTransform _auctionUI;
        [SerializeField] private RectTransform _customerListUI;
        [SerializeField] private GameObject _noListAlert;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _withdrawButton;
        [SerializeField] private VirtualizedScrollView _scrollView;
        [SerializeField] private TextMeshProUGUI _customerCount;
        [SerializeField] private TextMeshProUGUI _recentPrice;
        private float _remainingTimeElapsed;
        private bool _isDisposed;

        private readonly CompositeDisposable _disposables = new();
        private readonly List<CustomerData> _items = new(64);
        private readonly HashSet<CustomerData> _itemSet = new(64);
        private readonly List<CustomerListItemView> _slotViews = new(16);
        private readonly Subject<CustomerData> _onItemClickedSubject = new();
        public Observable<CustomerData> OnItemClicked => _onItemClickedSubject.AsObservable();

        public int ItemCount => _items.Count;

        // 목록이 비활성화되면 호출되지 않으므로 화면에 보일 때만 갱신됨
        private void Update()
        {
            _remainingTimeElapsed += Time.deltaTime;
            if (_remainingTimeElapsed < REMAINING_TIME_REFRESH_INTERVAL) return;
            _remainingTimeElapsed = 0f;

            for (int i = 0; i < _slotViews.Count; i++)
            {
                CustomerListItemView itemView = _slotViews[i];
                if (itemView != null && itemView.gameObject.activeSelf)
                {
                    itemView.RefreshRemainingTime();
                }
            }
        }

        private void RefreshCustomerCount()
        {
            if (_customerCount != null)
            {
                _customerCount.SetTextFormat("구매 제안 {0:N0}건", _items.Count);
            }
        }

        public void SetRecentPrice(bool hasRecord, ulong price)
        {
            if (_recentPrice == null) return;
            if (hasRecord)
            {
                _recentPrice.SetTextFormat("<size=80%>최근 판매가(x1):</size> <color=#FFFAEF>{0}</color>", CurrencyFormatHelper.FormatGold(price));
            }
            else
            {
                _recentPrice.SetText("<size=80%>최근 판매가:</size> <color=#FFFAEF>기록 없음</color>");
            }
        }

        public void EnsurePool()
        {
            if (_scrollView == null)
            {
                Debug.LogError("[CustomerListView] _scrollView가 null입니다.");
                return;
            }
            _scrollView.Initialize(this);
        }

        public void OnSlotCreated(int slotIndex, GameObject slotObject)
        {
            var itemView = slotObject != null ? slotObject.GetComponent<CustomerListItemView>() : null;
            if (itemView != null)
            {
                itemView.OnButtonAsObservable()
                    .Subscribe((self: this, itemView), static (_, state) =>
                    {
                        if (state.itemView.Data != null)
                        {
                            state.self._onItemClickedSubject.OnNext(state.itemView.Data);
                        }
                    })
                    .AddTo(_disposables);
            }

            if (slotIndex < _slotViews.Count)
            {
                _slotViews[slotIndex] = itemView;
            }
            else
            {
                while (_slotViews.Count < slotIndex)
                {
                    _slotViews.Add(null);
                }
                _slotViews.Add(itemView);
            }
        }

        public void OnSlotBind(int slotIndex, int dataIndex)
        {
            if ((uint)slotIndex >= (uint)_slotViews.Count || (uint)dataIndex >= (uint)_items.Count) return;

            CustomerListItemView itemView = _slotViews[slotIndex];
            if (itemView != null)
            {
                itemView.SetData(_items[dataIndex]);
            }
        }

        public Observable<Unit> OnCloseButtonAsObservable()
        {
            if (_closeButton == null)
            {
                Debug.LogError("[CustomerListView] _closeButton이 null입니다.");
                return Observable.Empty<Unit>();
            }
            return _closeButton.OnClickAsObservable();
        }

        public Observable<Unit> OnWithdrawButtonAsObservable()
        {
            if (_withdrawButton == null)
            {
                Debug.LogError("[CustomerListView] _withdrawButton이 null입니다.");
                return Observable.Empty<Unit>();
            }
            return _withdrawButton.OnClickAsObservable();
        }

        public void SetItem(
            string itemName,
            Sprite itemImage,
            uint amount = 1,
            bool isEquipment = false,
            ElementType elementType = ElementType.None,
            Sprite[] runeImages = null,
            int runeSlotCount = 0)
        {
            if (_itemName != null) _itemName.SetText(itemName);
            if (_itemImage != null) _itemImage.sprite = itemImage;
            if (_itemAmount != null)
            {
                bool showAmount = !isEquipment && amount > 1;
                _itemAmount.gameObject.SetActive(showAmount);
                if (showAmount)
                {
                    _itemAmount.SetTextFormat("x{0}", amount);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_itemAmount.rectTransform);
                }
            }

            Sprite elementIcon = isEquipment ? ResolveElementIcon(elementType) : null;
            ApplyElementBadge(isEquipment, elementIcon, elementType);
            ApplyRuneSlots(isEquipment, runeImages, runeSlotCount);
        }

        private Sprite ResolveElementIcon(ElementType elementType)
        {
            return _elementIconDatabase != null ? _elementIconDatabase.GetIcon(elementType) : null;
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

        public async UniTask Show(CancellationToken ct = default)
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(ct, destroyCancellationToken);

            if (motionHandle.IsActive())
            {
                motionHandle.Cancel();
            }
            _customerListUI.gameObject.SetActive(true);
            _auctionUI.gameObject.SetActive(true);
            EnsurePool();
            motionHandle = LMotion.Create(Vector3.zero, Vector3.one, ANIM_DURATION)
                                .WithEase(Ease.InOutBack)
                                .BindToLocalScale(_auctionUI)
                                .AddTo(gameObject);

            await motionHandle.ToUniTask(_cts.Token)
                                .SuppressCancellationThrow();
        }

        public void HideImmediately()
        {
            _customerListUI.gameObject.SetActive(false);
        }

        public async UniTask Hide(CancellationToken ct = default)
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(ct, destroyCancellationToken);

            if (motionHandle.IsActive())
            {
                motionHandle.Cancel();
            }
            motionHandle = LMotion.Create(Vector3.one, Vector3.zero, ANIM_DURATION)
                                .WithEase(Ease.InOutBack)
                                .BindToLocalScale(_auctionUI)
                                .AddTo(gameObject);

            await motionHandle.ToUniTask(_cts.Token)
                                .SuppressCancellationThrow();

            _customerListUI.gameObject.SetActive(false);
            _auctionUI.gameObject.SetActive(false);
        }

        public void ShowNoListAlert(bool show)
        {
            _noListAlert.SetActive(show);
        }

        public void Create(CustomerData data)
        {
            if (data == null || !_itemSet.Add(data)) return;
            EnsurePool();
            _items.Add(data);
            RefreshCustomerCount();
            if (_scrollView != null)
            {
                _scrollView.NotifyItemAppended();
            }

            if (_items.Count == 1)
            {
                ShowNoListAlert(false);
            }
        }

        public void Remove(CustomerData data)
        {
            if (data == null || !_itemSet.Remove(data))
            {
                return;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                if (ReferenceEquals(_items[i], data))
                {
                    _items.RemoveAt(i);
                    break;
                }
            }
            RefreshCustomerCount();

            if (_scrollView != null)
            {
                _scrollView.Refresh(resetScroll: false);
            }

            if (_items.Count == 0)
            {
                ShowNoListAlert(true);
            }
        }

        public void Clear()
        {
            _items.Clear();
            _itemSet.Clear();
            RefreshCustomerCount();

            if (_scrollView != null)
            {
                _scrollView.Clear();
            }

            ShowNoListAlert(true);
        }

        private void OnDestroy()
        {
            Dispose();
            _slotViews.Clear();
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            _disposables.Dispose();
            _onItemClickedSubject.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
