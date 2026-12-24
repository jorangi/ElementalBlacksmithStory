using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Inventory;
using ElementalBlacksmithStory.UI;
using VContainer;

namespace ElementalBlacksmithStory.UI.Strategy
{
    /// <summary>
    /// 교역소(TradingPost) 판매 모드(흥정 출품 및 손님 대기열)의 아이템 상호작용 전략
    /// </summary>
    public class BargainModeStrategy : IShopModeStrategy, IItemRegisterableShopMode
    {
        private readonly CustomerListPresenter _customerListPresenter;
        private readonly TradingPostService _tradingPostService;
        private readonly PlayerData _playerData;
        private readonly BargainItemGridPresenter _bargainItemGridPresenter;
        public bool CanRefresh => false;

        [Inject]
        public BargainModeStrategy(
            CustomerListPresenter customerListPresenter,
            PlayerData playerData,
            BargainItemGridPresenter bargainItemGridPresenter,
            TradingPostService tradingPostService = null
        )
        {
            _customerListPresenter = customerListPresenter;
            _playerData = playerData;
            _tradingPostService = tradingPostService;
            _bargainItemGridPresenter = bargainItemGridPresenter;
        }

        public bool IsBargainCard => true;

        /// <summary>
        /// 해당 물품에 제시된 최고 제안 가격을 반환
        /// </summary>
        public ulong GetPrice(IShopItem item)
        {
            if (item == null || _tradingPostService == null) return 0;

            var customers = _tradingPostService.GetBargainCustomers(item.Id);
            ulong highestPrice = 0;
            for (int i = 0; i < customers.Count; i++)
            {
                var customer = customers[i];
                if (customer != null && customer.CurrentPrice > highestPrice)
                {
                    highestPrice = customer.CurrentPrice;
                }
            }
            return highestPrice;
        }

        /// <summary>
        /// 해당 물품을 상호작용(클릭) 가능한 상태인지 여부
        /// </summary>
        public bool CanInteract(IShopItem item)
        {
            return item != null;
        }

        /// <summary>
        /// 아이템 클릭 시 해당 물품에 거래 희망을 건 손님 목록(CustomerListView) 오픈
        /// </summary>
        public void OnItemClicked(IShopItem item)
        {
            if (item == null || _customerListPresenter == null) return;
            _customerListPresenter.SetItem(item).Forget();
            _customerListPresenter.Show();
        }

        /// <summary>
        /// 판매 등록(+ 버튼) 카드 클릭 시 호출
        /// </summary>
        public void OnRegisterCardClicked()
        {
            _bargainItemGridPresenter.Show();
        }

        /// <summary>
        /// 특정 물품에 거래 희망을 건 손님 수 반환
        /// </summary>
        public int GetCustomerCount(IShopItem item)
        {
            if (item == null || _tradingPostService == null) return 0;
            return _tradingPostService.GetBargainCustomerCount(item.Id);
        }

        public UniTask GetDisplayItemAsync(List<IShopItem> results, bool isSellMode, CancellationToken ct = default)
        {
            if (isSellMode)
            {
                var weapons = _tradingPostService.GetBargainItems(ItemCategory.Weapon);
                results.AddRange(weapons);
                var materials = _tradingPostService.GetBargainItems(ItemCategory.Material);
                results.AddRange(materials);
                var runes = _tradingPostService.GetBargainItems(ItemCategory.Rune);
                results.AddRange(runes);
            }
            return UniTask.CompletedTask;
        }
        public uint GetBundleCount(IShopItem item) => item.Count;
    }
}
