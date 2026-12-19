using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Inventory;
using ElementalBlacksmithStory.UI.Strategy;
using MessagePipe;
using ObservableCollections;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class ShopItemGridPresenter : IAsyncStartable, IDisposable
    {
        private IShopModeStrategy _strategy;
        private readonly PlayerData _playerData;
        private readonly ShopItemGridView _view;
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private readonly MaterialSpriteLoader _materialSpriteLoader;
        private readonly RuneSpriteLoader _runeSpriteLoader;
        private readonly MaterialInventory _materialInventory;
        private readonly EquipmentInventory _equipmentInventory;
        private readonly RuneInventory _runeInventory;
        private readonly IItemShopFactory _itemShopFactory;
        private readonly ShopCartPresenter _shopCartPresenter;
        private readonly ShopService _shopService;
        private readonly TradingPostService _tradingPostService;
        private readonly Dictionary<uint, ShopItemView> _displayItems = new();
        private readonly Dictionary<uint, IShopItem> _displayedShopItems = new();
        private readonly Dictionary<uint, IDisposable> _itemDisposables = new();
        private readonly CompositeDisposable _disposables = new();
        private IDisposable _registerCardDisposable;
        private bool _isSellMode = false;
        private bool _isInitialized = false;
        private CancellationTokenSource _refreshCts;
        private Func<IShopItem, bool> _categoryFilter = _ => true;

        private readonly List<IShopItem> _itemBuffer = new(64);
        private IDisposable _timerDisposable;

        [Inject]
        public ShopItemGridPresenter(
            PlayerData playerData,
            ShopItemGridView view,
            WeaponSpriteLoader weaponSpriteLoader,
            MaterialSpriteLoader materialSpriteLoader,
            RuneSpriteLoader runeSpriteLoader,
            MaterialInventory materialInventory,
            EquipmentInventory equipmentInventory,
            RuneInventory runeInventory,
            IItemShopFactory itemShopFactory,
            ShopCartPresenter shopCartPresenter,
            ShopService shopService,
            TradingPostService tradingPostService
        )
        {
            _playerData = playerData;
            _view = view;
            _weaponSpriteLoader = weaponSpriteLoader;
            _materialSpriteLoader = materialSpriteLoader;
            _runeSpriteLoader = runeSpriteLoader;
            _materialInventory = materialInventory;
            _equipmentInventory = equipmentInventory;
            _runeInventory = runeInventory;
            _itemShopFactory = itemShopFactory;
            _shopCartPresenter = shopCartPresenter;
            _shopService = shopService;
            _tradingPostService = tradingPostService;

            playerData.Money.Subscribe(this, static (_, self) =>
            {
                self.UpdateAllItemsAffordability();
            }).AddTo(_disposables);

            _shopCartPresenter?.OnCartChanged
                .Subscribe(this, static (_, self) =>
                {
                    self.UpdateAllItemsAffordability();
                })
                .AddTo(_disposables);
            _tradingPostService.OnCustomerArrived
                .Subscribe(this, static (data, self) =>
                {
                    self.OnBargainCustomerChanged(data.itemId);
                }).AddTo(_disposables);

            // 거래 흥정 성사
            _tradingPostService.OnBargainItemSettledAsObservable
                .Subscribe(this, static (item, self) =>
                {
                    self.RemoveItem(item.Id);
                }).AddTo(_disposables);

            // 거래 등록 아이템 회수
            _tradingPostService.OnBargainItemWithdrawAsObservable
                .Subscribe(this, static (item, self) =>
                {
                    self.RemoveItem(item.Id);
                }).AddTo(_disposables);

            _tradingPostService.OnCustomerLeft
                .Subscribe(this, static (data, self) =>
                {
                    self.OnBargainCustomerChanged(data.itemId);
                }).AddTo(_disposables);
            _tradingPostService.HighestBids.CollectionChanged += OnHighestBidsChanged;
            // 재료 인벤토리 수량 변경 시 실시간 그리드 갱신
            _materialInventory?.OnItemCountChangedAsObservable
                    .Subscribe(this, static (item, self) => self.OnMaterialCountChanged(item))
                    .AddTo(_disposables);

            // 룬 인벤토리 수량 변경 시 실시간 그리드 갱신
            _runeInventory?.OnItemCountChangedAsObservable
                    .Subscribe(this, static (item, self) => self.OnRuneCountChanged(item))
                    .AddTo(_disposables);

            // 장비(무기) 인벤토리 변경 시 실시간 그리드 갱신
            if (_equipmentInventory != null)
            {
                _equipmentInventory.OnAddWeapon
                    .Subscribe(this, static (weapon, self) =>
                    {
                        if (self._strategy is not StandardShopModeStrategy) return;
                        if (!self._isSellMode || weapon == null) return;
                        if (self._categoryFilter == null || self._categoryFilter(weapon))
                        {
                            self.AddItem(weapon).Forget();
                        }
                    })
                    .AddTo(_disposables);

                _equipmentInventory.OnRemoveWeapon
                    .Subscribe(this, static (_, self) =>
                    {
                        if (self._strategy is not StandardShopModeStrategy) return;
                        if (self._isSellMode)
                        {
                            self.RefreshGridAsync().Forget();
                        }
                    })
                    .AddTo(_disposables);
            }

            _view.OnRefreshButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (self._strategy is IRefreshableShopMode refreshStrategy)
                    {
                        refreshStrategy.OnRefresh();
                        self.RefreshGridAsync().Forget();
                        self.StartRefreshTimer();
                    }
                })
                .AddTo(_disposables);
        }

        private void OnBargainCustomerChanged(uint itemId)
        {
            if (_displayItems.TryGetValue(itemId, out var view) && _displayedShopItems.TryGetValue(itemId, out var item))
            {
                if (_strategy != null && _strategy.IsBargainCard)
                {
                    view.SetPrice(_strategy.GetPrice(item));
                }
            }
        }

        private void OnHighestBidsChanged(in NotifyCollectionChangedEventArgs<KeyValuePair<uint, BidContext>> e)
        {
            UpdateAllItemsAffordability();
        }
        public void SetInteractionStrategy(IShopModeStrategy strategy)
        {
            _strategy = strategy;
            if (_isInitialized) RefreshGridAsync().Forget();
        }
        private bool UpdateDisplayedPocketAmounts(uint itemId, uint count)
        {
            bool updated = false;
            foreach (var kvp in _displayedShopItems)
            {
                var item = kvp.Value;
                if (item == null || item.ItemId != itemId) continue;

                if (_displayItems.TryGetValue(kvp.Key, out var viewItem) && viewItem != null)
                {
                    viewItem.SetAmountInPocket(count);
                    updated = true;
                }
            }
            return updated;
        }

        private void OnMaterialCountChanged((SO_MaterialData item, uint count) data)
        {
            if (data.item == null) return;

            if (_strategy is StandardShopModeStrategy && _isSellMode)
            {
                if (data.count == 0)
                {
                    RemoveItem(data.item.Id);
                }
                else if (!UpdateDisplayedPocketAmounts(data.item.Id, data.count))
                {
                    var item = new MaterialShopItem(data.item, data.count);
                    if (_categoryFilter == null || _categoryFilter(item))
                    {
                        AddItem(item).Forget();
                    }
                }
                return;
            }

            UpdateDisplayedPocketAmounts(data.item.Id, data.count);
        }

        private void OnRuneCountChanged((SO_RuneData item, uint count) data)
        {
            if (data.item == null) return;

            if (_strategy is StandardShopModeStrategy && _isSellMode)
            {
                if (data.count == 0)
                {
                    RemoveItem(data.item.Id);
                }
                else if (!UpdateDisplayedPocketAmounts(data.item.Id, data.count))
                {
                    var item = new Rune(data.item);
                    if (_categoryFilter == null || _categoryFilter(item))
                    {
                        AddItem(item).Forget();
                    }
                }
                return;
            }

            UpdateDisplayedPocketAmounts(data.item.Id, data.count);
        }

        public async UniTask StartAsync(CancellationToken ct = default)
        {
            _isInitialized = true;
            await UniTask.CompletedTask;
        }
        public void OpenShop()
        {
            StartRefreshTimer();
        }
        public void HideShop()
        {
            StopRefreshTimer();
        }
        /// <summary>
        /// 구매/판매 모드 전환
        /// </summary>
        public void SetSellMode(bool isSellMode)
        {
            if (_isInitialized && _isSellMode == isSellMode) return;

            _isSellMode = isSellMode;
            if (_isInitialized)
            {
                RefreshGridAsync().Forget();
            }
        }

        /// <summary>
        /// 카테고리 필터 조건 변경 및 그리드 갱신
        /// </summary>
        public void SetCategoryFilter(Func<IShopItem, bool> filterPredicate)
        {
            _categoryFilter = filterPredicate ?? (_ => true);
            if (_isInitialized)
            {
                RefreshGridAsync().Forget();
            }
        }

        /// <summary>
        /// 그리드 아이템 목록 갱신
        /// </summary>
        public async UniTask RefreshGridAsync()
        {
            _refreshCts?.Cancel();
            _refreshCts?.Dispose();
            _refreshCts = new CancellationTokenSource();
            var ct = _refreshCts.Token;

            ClearItems();

            try
            {
                if (_strategy == null) return;
                _itemBuffer.Clear();
                await _strategy.GetDisplayItemAsync(_itemBuffer, _isSellMode, ct);
                int createdCount = 0;
                for (int i = 0; i < _itemBuffer.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var item = _itemBuffer[i];

                    if (_categoryFilter != null && !_categoryFilter(item)) continue;

                    await AddItem(item);
                    createdCount++;
                    if (createdCount % 4 == 0 && i + 1 < _itemBuffer.Count)
                    {
                        await UniTask.Yield(ct);
                    }
                }
                if (_strategy is ITimedShopMode timedShopMode)
                {
                    _view.ShowRefreshButton();
                    _view.SetRefreshButtonInteractable(_strategy is IRefreshableShopMode);
                }
                else
                {
                    _view.HideRefreshButton();
                }

                if (_strategy is IItemRegisterableShopMode bargainStrategy)
                {
                    var registerCard = _view.CreateRegisterCard();
                    if (registerCard != null)
                    {
                        _registerCardDisposable?.Dispose();
                        _registerCardDisposable = registerCard.OnClickAsObservable()
                            .ThrottleFirst(TimeSpan.FromMilliseconds(200))
                            .Subscribe(bargainStrategy, static (_, strategy) => strategy.OnRegisterCardClicked());
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // 빠른 탭 전환 등으로 취소된 경우 무시
            }
        }
        public async UniTask AddItem(IShopItem item)
        {
            Sprite icon = null;
            bool isUniqueItem = false;
            switch (item.Category)
            {
                case ShopItemCategory.Sword:
                case ShopItemCategory.Bow:
                    icon = await _weaponSpriteLoader.GetSprite(item.ItemId);
                    isUniqueItem = true;
                    break;
                case ShopItemCategory.Material:
                    icon = await _materialSpriteLoader.GetSprite(item.ItemId);
                    isUniqueItem = false;
                    break;
                case ShopItemCategory.Rune:
                    icon = await _runeSpriteLoader.GetSprite(item.ItemId);
                    isUniqueItem = false;
                    break;
                default:
                    Debug.LogError($"[ShopItemGridPresenter]: {item.ItemId} ({item.Category})은 유효한 카테고리가 아닙니다.");
                    return;
            }

            bool isBargain = _strategy?.IsBargainCard ?? false;
            ulong price = _strategy != null ? _strategy.GetPrice(item) : item.Value;
            uint bundleCount = _strategy != null ? _strategy.GetBundleCount(item) : 1;
            ShopItemView itemView = _view.CreateItem(item.Id, item.Name, price, icon, isUniqueItem, isBargain, bundleCount);
            if (itemView == null) return;

            if (item is Weapon weapon)
            {
                await SetupWeaponRuneSlotsAsync(weapon, itemView);
            }
            bool canInteract = _strategy?.CanInteract(item) ?? true;
            itemView.SetInteractable(canInteract);
            if (_itemDisposables.TryGetValue(item.Id, out var prevDisp))
            {
                prevDisp.Dispose();
                _itemDisposables.Remove(item.Id);
            }
            var clickSub = itemView.OnClickAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(200))
                .Subscribe((this, item), static (_, state) =>
                {
                    state.Item1._strategy?.OnItemClicked(state.item);
                });
            _itemDisposables[item.Id] = clickSub;

            if (!isUniqueItem)
            {
                if (item is MaterialShopItem materialItem && materialItem.Data != null && _materialInventory != null)
                {
                    uint currentCount = _materialInventory.GetCount(materialItem.Data);
                    itemView.SetAmountInPocket(currentCount);
                }
                else if (item is Rune runeItem && runeItem.Data != null && _runeInventory != null)
                {
                    uint currentCount = _runeInventory.GetCount(runeItem.Data);
                    itemView.SetAmountInPocket(currentCount);
                }
            }

            _displayedShopItems[item.Id] = item;
            _displayItems[item.Id] = itemView;
        }

        public void RemoveItem(uint id)
        {
            if (_itemDisposables.TryGetValue(id, out var disp))
            {
                disp.Dispose();
                _itemDisposables.Remove(id);
            }

            _displayedShopItems.Remove(id);
            _displayItems.Remove(id);
            _view.RemoveItem(id);
        }

        private void UpdateAllItemsAffordability()
        {
            if (_isSellMode)
            {
                foreach (var kvp in _displayItems)
                {
                    if (kvp.Value != null)
                    {
                        kvp.Value.SetInteractable(true);
                    }
                }
                return;
            }

            ulong availableMoney = _shopCartPresenter != null
                ? _shopCartPresenter.ExpectedRemainingMoney
                : (_shopService != null ? _playerData.Money.CurrentValue : 0);

            foreach (var kvp in _displayItems)
            {
                var view = kvp.Value;
                if (view == null) continue;
                if (_tradingPostService.HighestBids.TryGetValue(kvp.Key, out var bidContext)) view.SetBaseColor(bidContext.Bidder == "player");
                if (_displayedShopItems.TryGetValue(kvp.Key, out var item))
                {
                    if (_strategy != null)
                    {
                        view.SetPrice(_strategy.GetPrice(item));
                        view.SetInteractable(_strategy.CanInteract(item));
                        continue;
                    }
                }

                bool inCartAlready = view.IsUniqueItem && _shopCartPresenter != null && _shopCartPresenter.ContainsCartItem(kvp.Key);
                view.SetInteractable(!inCartAlready && availableMoney >= view.Price);
            }
        }

        private async UniTask SetupWeaponRuneSlotsAsync(Weapon weapon, ShopItemView itemView, CancellationToken ct = default)
        {
            if (weapon == null || itemView == null) return;

            int slotCount = weapon.RuneSlot;
            Sprite r0 = null;
            Sprite r1 = null;
            Sprite r2 = null;

            if (slotCount > 0 && weapon.Runes.Count > 0 && weapon.Runes[0] != null)
            {
                r0 = await _runeSpriteLoader.GetSprite(weapon.Runes[0].Id);
            }
            if (slotCount > 1 && weapon.Runes.Count > 1 && weapon.Runes[1] != null)
            {
                r1 = await _runeSpriteLoader.GetSprite(weapon.Runes[1].Id);
            }
            if (slotCount > 2 && weapon.Runes.Count > 2 && weapon.Runes[2] != null)
            {
                r2 = await _runeSpriteLoader.GetSprite(weapon.Runes[2].Id);
            }

            itemView.SetRuneSlots(slotCount, r0, r1, r2);
        }

        public void ClearItems()
        {
            foreach (var disp in _itemDisposables.Values)
            {
                disp.Dispose();
            }
            _itemDisposables.Clear();

            _registerCardDisposable?.Dispose();
            _registerCardDisposable = null;

            _displayedShopItems.Clear();
            _displayItems.Clear();
            _view.Clear();
        }
        private void StartRefreshTimer()
        {
            _timerDisposable?.Dispose();
            _timerDisposable = Observable.Timer(TimeSpan.Zero, TimeSpan.FromSeconds(1))
                .Subscribe(this, static (_, self) =>
                {
                    if (self._strategy is ITimedShopMode timedShopMode)
                    {
                        TimeSpan remaining = timedShopMode.RemainingTime;
                        self._view.SetRefreshTimer(remaining.Minutes, remaining.Seconds, timedShopMode.TimerPrefix);

                        if (remaining <= TimeSpan.Zero)
                        {
                            if (self._strategy is IRefreshableShopMode refreshStrategy)
                            {
                                refreshStrategy.OnRefresh();
                            }
                            self.RefreshGridAsync().Forget();
                        }
                    }
                });
        }
        private void StopRefreshTimer()
        {
            _timerDisposable?.Dispose();
            _timerDisposable = null;
        }
        public void Dispose()
        {
            _refreshCts?.Cancel();
            _refreshCts?.Dispose();
            _refreshCts = null;

            StopRefreshTimer();
            ClearItems();
            _tradingPostService.HighestBids.CollectionChanged -= OnHighestBidsChanged;
            _disposables.Dispose();
        }
    }
}