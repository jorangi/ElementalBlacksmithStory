using System.Collections.Generic;
using Cysharp.Text;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class ShopItemGridView : MonoBehaviour
    {
        [SerializeField] private Transform _gridContainer;
        [SerializeField] private GameObject _itemPrefab;
        [SerializeField] private GameObject _equipmentItemPrefab;
        [SerializeField] private GameObject _bargainItemPrefab;
        [SerializeField] private GameObject _bargainEquipmentItemPrefab;
        [SerializeField] private GameObject _registerBargainItemPrefab;
        [SerializeField] private Button _refreshButton;
        [SerializeField] private TextMeshProUGUI _refreshTimer;
        private IObjectPool<ShopItemView> _shopItemPool;
        private IObjectPool<ShopItemView> _bargainItemPool;

        private readonly Dictionary<uint, ShopItemView> _itemViews = new();
        private GameObject _registerItemCardInstance;

        private bool _isBargain = false;

        private void Awake()
        {
            _shopItemPool = new ObjectPool<ShopItemView>(
                createFunc: () =>
                {
                    var card = Instantiate(_itemPrefab, _gridContainer).GetComponent<ShopItemView>();
                    return card;
                },
                actionOnGet: card =>
                {
                    if (card != null)
                    {
                        card.gameObject.SetActive(true);
                        card.transform.SetAsLastSibling();
                    }
                },
                actionOnRelease: card =>
                {
                    if (card != null)
                        card.gameObject.SetActive(false);
                },
                actionOnDestroy: card =>
                {
                    if (card != null) Destroy(card.gameObject);
                },
                defaultCapacity: 50,
                maxSize: 200
            );
            _bargainItemPool = new ObjectPool<ShopItemView>(
                createFunc: () =>
                {
                    var card = Instantiate(_bargainItemPrefab, _gridContainer).GetComponent<ShopItemView>();
                    return card;
                },
                actionOnGet: card =>
                {
                    if (card != null)
                    {
                        card.gameObject.SetActive(true);
                        card.transform.SetAsLastSibling();
                    }
                },
                actionOnRelease: card =>
                {
                    if (card != null)
                        card.gameObject.SetActive(false);
                },
                actionOnDestroy: card =>
                {
                    if (card != null) Destroy(card.gameObject);
                },
                defaultCapacity: 10,
                maxSize: 20
            );

        }

        /// <summary>
        /// 특정 아이템 ID의 뷰 반환
        /// </summary>
        public ShopItemView GetItemView(uint itemId) => _itemViews.TryGetValue(itemId, out var view) ? view : null;

        /// <summary>
        /// 현재 생성된 모든 아이템 뷰 반환
        /// </summary>
        public IEnumerable<ShopItemView> GetAllItemViews() => _itemViews.Values;

        /// <summary>
        /// 그리드에 새 아이템을 생성하여 배치.
        /// bundleCount는 고정 묶음 판매 단위이며, 낱개 판매인 일반 상점에서는 1입니다.
        /// </summary>
        public ShopItemView CreateItem(
            uint itemId,
            string itemName,
            ulong price,
            Sprite icon,
            bool isUniqueItem = false,
            bool isBargain = false,
            uint bundleCount = 1)
        {
            if (_gridContainer == null || (!isBargain && _itemPrefab == null) || (isBargain && _bargainItemPrefab == null))
            {
                Debug.LogWarning($"[ShopItemGridView] _gridContainer is null: {_gridContainer == null}, {(isBargain ? $"_bargainItemPrefab is null:{_bargainItemPrefab == null}" : $"_itemPrefab is null:{_itemPrefab == null}")}");
                return null;
            }

            // 이미 존재하는 경우 기존 항목 제거 후 재생성
            if (_itemViews.ContainsKey(itemId))
            {
                RemoveItem(itemId);
            }
            _isBargain = isBargain;
            IObjectPool<ShopItemView> objectPool = isBargain ? _bargainItemPool : _shopItemPool;


            var itemView = objectPool.Get();
            if (itemView != null)
            {
#if UNITY_EDITOR
                itemView.gameObject.name = $"{itemName}_{itemId}";
#endif
                itemView.SetData(itemId, itemName, price, icon, isUniqueItem, bundleCount);
                _itemViews[itemId] = itemView;

                if (_registerItemCardInstance != null)
                {
                    _registerItemCardInstance.transform.SetAsLastSibling();
                }

                return itemView;
            }

            Debug.LogError($"[ShopItemGridView]ShopItemView 컴포넌트가 존재하지 않습니다.");
            return null;
        }

        /// <summary>
        /// 특정 아이템 항목 제거
        /// </summary>
        public void RemoveItem(uint itemId)
        {
            if (_itemViews.TryGetValue(itemId, out var itemView))
            {
                _itemViews.Remove(itemId);
                if (itemView != null)
                {
                    IObjectPool<ShopItemView> objectPool = _isBargain ? _bargainItemPool : _shopItemPool;
                    objectPool.Release(itemView);
                }
            }
        }

        /// <summary>
        /// 판매 등록 전용 카드(+ 버튼) 생성
        /// </summary>
        public ShopItemView CreateRegisterCard()
        {
            if (_gridContainer == null || _registerBargainItemPrefab == null)
            {
                return null;
            }

            if (_registerItemCardInstance != null)
            {
                Destroy(_registerItemCardInstance);
                _registerItemCardInstance = null;
            }

            _registerItemCardInstance = Instantiate(_registerBargainItemPrefab, _gridContainer);
            _registerItemCardInstance.name = "RegisterBargainItemCard";
            _registerItemCardInstance.transform.SetAsLastSibling();

            if (_registerItemCardInstance.TryGetComponent<ShopItemView>(out var itemView))
            {
                return itemView;
            }

            return null;
        }

        /// <summary>
        /// 판매 등록 전용 카드 제거
        /// </summary>
        public void RemoveRegisterCard()
        {
            if (_registerItemCardInstance != null)
            {
                Destroy(_registerItemCardInstance);
                _registerItemCardInstance = null;
            }
        }

        /// <summary>
        /// 그리드의 모든 아이템 제거 및 정리
        /// </summary>
        public void Clear()
        {
            foreach (var itemView in _itemViews.Values)
            {
                if (itemView == null) continue;
                IObjectPool<ShopItemView> objectPool = _isBargain ? _bargainItemPool : _shopItemPool;
                objectPool.Release(itemView);
            }
            _itemViews.Clear();
            RemoveRegisterCard();
        }
        public Observable<Unit> OnRefreshButtonAsObservable()
        {
            if (_refreshButton == null)
            {
                return Observable.Empty<Unit>();
            }
            return _refreshButton.OnClickAsObservable();
        }
        public void ShowRefreshButton()
        {
            if (_refreshButton != null) _refreshButton.gameObject.SetActive(true);
        }
        public void HideRefreshButton()
        {
            if (_refreshButton != null) _refreshButton.gameObject.SetActive(false);
        }
        public void SetRefreshButtonInteractable(bool interactable)
        {
            if (_refreshButton != null) _refreshButton.interactable = interactable;
        }
        public void SetRefreshTimer(int min, int sec, string prefix = "재입고")
        {
            if (_refreshTimer == null) return;
            _refreshTimer.SetText(ZString.Format("{0} ({1:00}:{2:00})", prefix, min, sec));
        }
    }
}
