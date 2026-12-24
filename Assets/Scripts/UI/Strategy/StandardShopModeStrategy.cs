using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.UI;
using VContainer;

namespace ElementalBlacksmithStory.UI.Strategy
{
    /// <summary>
    /// 일반 상점 모드(장바구니 담기 및 수량 모달 오픈)의 아이템 상호작용 전략
    /// </summary>
    public class StandardShopModeStrategy : IShopModeStrategy, IRefreshableShopMode
    {
        private readonly ShopCartPresenter _cartPresenter;
        private readonly PlayerData _playerData;
        private readonly IItemShopFactory _itemShopFactory;

        private readonly List<IShopItem> _shopBuyGoods = new();
        private readonly ShopService _shopService;
        private SO_ShopData _shopData;

        public TimeSpan RemainingTime => _shopService.GetRemainingRefreshTime(_shopData);
        private readonly UIBackPanelPresenter _uiBackPanelPresenter;
        [Inject]
        public StandardShopModeStrategy(
            ShopCartPresenter cartPresenter,
            PlayerData playerData,
            IItemShopFactory itemShopFactory,
            ShopService shopService,
            UIBackPanelPresenter uiBackPanelPresenter
            )
        {
            _cartPresenter = cartPresenter;
            _playerData = playerData;
            _itemShopFactory = itemShopFactory;
            _shopService = shopService;
            _uiBackPanelPresenter = uiBackPanelPresenter;
        }
        public void SetShopData(SO_ShopData shopData)
        {
            if (shopData == null) return;
            _shopData = shopData;

            if (_shopService.GetRemainingRefreshTime(_shopData) <= TimeSpan.Zero)
            {
                _shopService.RefreshShop(_shopData);
            }
            LoadShopGoods();
        }
        public ulong GetPrice(IShopItem item) => item?.Value ?? 0;

        public uint GetBundleCount(IShopItem item)
        {
            if (item == null || (_cartPresenter != null && _cartPresenter.IsSellMode)) return 1u;
            return item.Count > 0 ? item.Count : 1u;
        }

        public bool CanInteract(IShopItem item)
        {
            if (item == null || _cartPresenter == null) return false;

            // 판매
            if (_cartPresenter.IsSellMode) return true;

            // 구매
            bool isUniqueItem = item.Category == ShopItemCategory.Sword || item.Category == ShopItemCategory.Bow;
            bool inCartAlready = isUniqueItem && _cartPresenter.ContainsCartItem(item.Id);

            // 장비가 이미 카트에 있거나, 잔여 소지금이 아이템 가격보다 부족하면 비활성화
            return !inCartAlready && _cartPresenter.ExpectedRemainingMoney >= item.Value;
        }

        public void OnItemClicked(IShopItem item)
        {
            if (item == null || _cartPresenter == null) return;
            if (!CanInteract(item)) return;

            bool isUniqueItem = item.Category == ShopItemCategory.Sword || item.Category == ShopItemCategory.Bow;

            if (isUniqueItem)
            {
                // 장비 아이템은 수량 선택 모달창 없이 1개를 카트에 즉시 추가
                if (!_cartPresenter.IsSellMode && _cartPresenter.ContainsCartItem(item.Id))
                {
                    return;
                }
                _cartPresenter.AddItem(item, 1).Forget();
            }
            else
            {
                // 이외 아이템은 수량 선택 모달창 오픈
                _uiBackPanelPresenter.Show();
                _cartPresenter.OpenAmountModal(item).Forget();
            }
        }

        public UniTask GetDisplayItemAsync(List<IShopItem> results, bool isSellMode, CancellationToken ct = default)
        {
            results.Clear();

            if (isSellMode)
            {
                foreach (var pair in _playerData.MaterialInventory.GetAll())
                {
                    if (pair.Key != null && pair.Value > 0)
                    {
                        results.Add(new MaterialShopItem(pair.Key, pair.Value));
                    }
                }
                foreach (var pair in _playerData.RuneInventory.GetAll())
                {
                    if (pair.Key != null && pair.Value > 0)
                    {
                        results.Add(new Rune(pair.Key, pair.Value));
                    }
                }
                foreach (var weapon in _playerData.EquipmentInventory.GetAllActive())
                {
                    if (weapon != null && weapon.IsOwned)
                    {
                        results.Add(weapon);
                    }
                }
            }
            else
            {
                for (int i = 0; i < _shopBuyGoods.Count; i++)
                {
                    results.Add(_shopBuyGoods[i]);
                }
            }
            return UniTask.CompletedTask;
        }
        public void OnRefresh()
        {
            if (_shopData == null) return;
            _shopService.RefreshShop(_shopData);
            LoadShopGoods();
        }
        private void LoadShopGoods()
        {
            _shopBuyGoods.Clear();
            var stockedItem = _shopData.AllStockedItems;
            for (int i = 0; i < stockedItem.Count; i++)
            {
                var entry = stockedItem[i];
                var item = _itemShopFactory.Create(entry.itemId, entry.stock);
                if (item != null)
                {
                    _shopBuyGoods.Add(item);
                }
            }
        }
    }
}