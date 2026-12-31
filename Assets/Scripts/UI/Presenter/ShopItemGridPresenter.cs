using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Inventory;
using ElementalBlacksmithStory.UI.Strategy;
using ObservableCollections;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class ShopItemGridPresenter : IAsyncStartable, IDisposable
    {
        private sealed class SlotAdapter : IVirtualScrollAdapter
        {
            private readonly ShopItemGridPresenter _owner;
            private readonly List<ShopItemView> _slotViews = new(16);
            private readonly List<int> _slotDataIndices = new(16);
            private readonly List<int> _slotBindVersions = new(16);

            public SlotAdapter(ShopItemGridPresenter owner)
            {
                _owner = owner;
            }

            public int ItemCount => _owner._displayedItems.Count;

            public void OnSlotCreated(int slotIndex, GameObject slotObject)
            {
                var itemView = slotObject != null ? slotObject.GetComponent<ShopItemView>() : null;
                if (itemView != null)
                {
                    itemView.OnClickAsObservable()
                        .ThrottleFirst(TimeSpan.FromMilliseconds(200))
                        .Subscribe((adapter: this, slotIndex), static (_, state) =>
                        {
                            if ((uint)state.slotIndex < (uint)state.adapter._slotDataIndices.Count)
                            {
                                int dataIndex = state.adapter._slotDataIndices[state.slotIndex];
                                if ((uint)dataIndex < (uint)state.adapter._owner._displayedItems.Count)
                                {
                                    state.adapter._owner._strategy?.OnItemClicked(state.adapter._owner._displayedItems[dataIndex]);
                                }
                            }
                        })
                        .AddTo(_owner._disposables);
                }

                while (_slotViews.Count <= slotIndex)
                {
                    _slotViews.Add(null);
                    _slotDataIndices.Add(-1);
                    _slotBindVersions.Add(0);
                }

                _slotViews[slotIndex] = itemView;
                _slotDataIndices[slotIndex] = -1;
                _slotBindVersions[slotIndex] = 0;
            }

            public void OnSlotBind(int slotIndex, int dataIndex)
            {
                if ((uint)slotIndex >= (uint)_slotViews.Count || (uint)dataIndex >= (uint)_owner._displayedItems.Count)
                {
                    return;
                }

                ShopItemView itemView = _slotViews[slotIndex];
                if (itemView == null) return;

                _slotDataIndices[slotIndex] = dataIndex;
                int bindVersion = ++_slotBindVersions[slotIndex];
                _owner.BindSlot(this, slotIndex, itemView, _owner._displayedItems[dataIndex], bindVersion);
            }

            public bool IsCurrentBind(int slotIndex, int bindVersion)
            {
                return (uint)slotIndex < (uint)_slotBindVersions.Count && _slotBindVersions[slotIndex] == bindVersion;
            }

            public void Clear()
            {
                _slotViews.Clear();
                _slotDataIndices.Clear();
                _slotBindVersions.Clear();
            }
        }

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
        private readonly RecieveSettledAuctionItemPresenter _recieveSettledAuctionItemPresenter;
        private readonly List<IShopItem> _displayedItems = new(64);
        private readonly Dictionary<uint, int> _idToIndex = new(64);
        private readonly CompositeDisposable _disposables = new();
        private readonly SlotAdapter _shopAdapter;
        private readonly SlotAdapter _bargainAdapter;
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
            TradingPostService tradingPostService,
            RecieveSettledAuctionItemPresenter recieveSettledAuctionItemPresenter = null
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
            _recieveSettledAuctionItemPresenter = recieveSettledAuctionItemPresenter;

            _shopAdapter = new SlotAdapter(this);
            _bargainAdapter = new SlotAdapter(this);

            //플레이어 보유한 돈
            playerData.Money.Subscribe(this, static (_, self) =>
            {
                self.UpdateAllItemsAffordability();
            }).AddTo(_disposables);

            //상점 카트
            _shopCartPresenter?.OnCartChanged
                .Subscribe(this, static (_, self) =>
                {
                    self.UpdateAllItemsAffordability();
                })
                .AddTo(_disposables);

            // 구매로 줄어든 재고와 품절 상태 반영
            _shopService?.OnPurchaseSuccessAsObservable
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

            // 경매 회차 갱신 시 경매 탭이 열려 있으면 그리드 새로고침
            _tradingPostService.OnAuctionRefreshedAsObservable
                .Subscribe(this, static (_, self) =>
                {
                    if (self._strategy is BidModeStrategy)
                    {
                        self.RefreshGridAsync().Forget();
                    }
                })
                .AddTo(_disposables);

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
                            self.AddItem(weapon);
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

            _view.OnRegisterCardClicked
                .ThrottleFirst(TimeSpan.FromMilliseconds(200))
                .Subscribe(this, static (_, self) =>
                {
                    if (self._strategy is IItemRegisterableShopMode registerStrategy)
                    {
                        registerStrategy.OnRegisterCardClicked();
                    }
                })
                .AddTo(_disposables);
        }

        private void OnBargainCustomerChanged(uint itemId)
        {
            if (_strategy is BargainModeStrategy && _idToIndex.TryGetValue(itemId, out int index))
            {
                _view.RefreshItem(index);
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

        private bool UpdateDisplayedPocketAmounts(uint itemId)
        {
            bool updated = false;
            for (int i = 0; i < _displayedItems.Count; i++)
            {
                var item = _displayedItems[i];
                if (item == null || item.ItemId != itemId) continue;

                _view.RefreshItem(i);
                updated = true;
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
                else if (!UpdateDisplayedPocketAmounts(data.item.Id))
                {
                    var item = new MaterialShopItem(data.item, (int)data.count);
                    if (_categoryFilter == null || _categoryFilter(item))
                    {
                        AddItem(item);
                    }
                }
                return;
            }

            UpdateDisplayedPocketAmounts(data.item.Id);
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
                else if (!UpdateDisplayedPocketAmounts(data.item.Id))
                {
                    var item = new Rune(data.item);
                    if (_categoryFilter == null || _categoryFilter(item))
                    {
                        AddItem(item);
                    }
                }
                return;
            }

            UpdateDisplayedPocketAmounts(data.item.Id);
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
            _recieveSettledAuctionItemPresenter?.SetAuctionTabActive(false);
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

                bool isBargain = _strategy.IsBargainCard;
                _view.SetBargainMode(isBargain, isBargain ? _bargainAdapter : _shopAdapter);

                _itemBuffer.Clear();
                await _strategy.GetDisplayItemAsync(_itemBuffer, _isSellMode, ct);
                ct.ThrowIfCancellationRequested();

                for (int i = 0; i < _itemBuffer.Count; i++)
                {
                    var item = _itemBuffer[i];
                    if (item == null) continue;
                    if (_categoryFilter != null && !_categoryFilter(item)) continue;
                    if (_idToIndex.ContainsKey(item.Id)) continue;

                    _idToIndex[item.Id] = _displayedItems.Count;
                    _displayedItems.Add(item);
                }

                _view.Refresh(resetScroll: true, trailingIndex: _displayedItems.Count);

                if (_strategy is ITimedShopMode)
                {
                    _view.ShowRefreshTimer();
                }
                else
                {
                    _view.HideRefreshTimer();
                }

                if (_strategy is IRefreshableShopMode)
                {
                    _view.ShowRefreshButton();
                    _view.SetRefreshButtonInteractable(true);
                }
                else
                {
                    _view.HideRefreshButton();
                }

                if (_strategy is IItemRegisterableShopMode)
                {
                    _view.ShowRegisterCard(_displayedItems.Count);
                }
                _recieveSettledAuctionItemPresenter?.SetAuctionTabActive(_strategy is BidModeStrategy);
            }
            catch (OperationCanceledException)
            {
                // 빠른 탭 전환 등으로 취소된 경우 무시
            }
        }

        public void AddItem(IShopItem item)
        {
            if (item == null) return;

            if (_idToIndex.TryGetValue(item.Id, out int existingIndex))
            {
                _displayedItems[existingIndex] = item;
                _view.RefreshItem(existingIndex);
                return;
            }

            _idToIndex[item.Id] = _displayedItems.Count;
            _displayedItems.Add(item);
            _view.NotifyItemAppended(_displayedItems.Count);
        }

        public void RemoveItem(uint id)
        {
            if (!_idToIndex.TryGetValue(id, out int index)) return;

            _idToIndex.Remove(id);
            _displayedItems.RemoveAt(index);

            for (int i = index; i < _displayedItems.Count; i++)
            {
                _idToIndex[_displayedItems[i].Id] = i;
            }

            _view.Refresh(resetScroll: false, trailingIndex: _displayedItems.Count);
        }

        private void UpdateAllItemsAffordability()
        {
            if (_displayedItems.Count == 0) return;
            _view.Refresh(resetScroll: false, trailingIndex: _displayedItems.Count);
        }

        private void BindSlot(SlotAdapter adapter, int slotIndex, ShopItemView itemView, IShopItem item, int bindVersion)
        {
            if (item == null) return;

#if UNITY_EDITOR
            itemView.gameObject.name = $"{item.Name}_{item.Id}";
#endif
            bool isUniqueItem = item.Category == ShopItemCategory.Sword || item.Category == ShopItemCategory.Bow;
            ulong price = _strategy != null ? _strategy.GetPrice(item) : item.Value;
            int bundleCount = _strategy != null ? _strategy.GetBundleCount(item) : 1;

            // 일반 상점 구매 탭의 수량만 재고이고, 경매와 흥정은 묶음 수량
            bool isStock = !_isSellMode && _strategy is StandardShopModeStrategy;

            bool iconCached = TryGetCachedItemIcon(item, out Sprite icon);
            itemView.SetData(item.Id, item.Name, price, icon, isUniqueItem, bundleCount, isStock);

            if (isUniqueItem)
            {
                ElementType primaryElement = GetPrimaryElement(item);
                itemView.SetElemental(primaryElement, _view.ResolveElementIcon(primaryElement));
            }
            else
            {
                itemView.SetElemental(ElementType.None, null);
                itemView.SetAmountInPocket(GetPocketAmount(item));
            }

            bool canInteract = ResolveInteractable(item, isUniqueItem, price);
            itemView.SetInteractable(canInteract);

            bool highlightBase = !_isSellMode
                && _tradingPostService.HighestBids.TryGetValue(item.Id, out var bidContext)
                && bidContext.Bidder == "player";
            itemView.SetBaseColor(highlightBase);

            if (itemView is BargainItemView bargainView && _strategy is BargainModeStrategy bargainStrategy)
            {
                bargainView.SetCustomerCount(bargainStrategy.GetCustomerCount(item));
            }

            bool runesMissing = false;
            if (item is Weapon weapon)
            {
                runesMissing = !ApplyCachedWeaponRunes(weapon, itemView);
            }

            if (!iconCached || runesMissing)
            {
                LoadMissingSpritesAsync(adapter, slotIndex, itemView, item, !iconCached, runesMissing, bindVersion).Forget();
            }
        }

        private bool ResolveInteractable(IShopItem item, bool isUniqueItem, ulong price)
        {
            if (_isSellMode) return true;
            if (_strategy != null) return _strategy.CanInteract(item);

            ulong availableMoney = _shopCartPresenter != null
                ? _shopCartPresenter.ExpectedRemainingMoney
                : (_shopService != null ? _playerData.Money.CurrentValue : 0);
            bool inCartAlready = isUniqueItem && _shopCartPresenter != null && _shopCartPresenter.ContainsCartItem(item.Id);
            return !inCartAlready && availableMoney >= price;
        }

        private uint GetPocketAmount(IShopItem item)
        {
            if (item is MaterialShopItem materialItem && materialItem.Data != null && _materialInventory != null)
            {
                return _materialInventory.GetCount(materialItem.Data);
            }
            if (item is Rune runeItem && runeItem.Data != null && _runeInventory != null)
            {
                return _runeInventory.GetCount(runeItem.Data);
            }
            return 0u;
        }

        private static ElementType GetPrimaryElement(IShopItem item)
        {
            if (item is Weapon weapon)
            {
                SO_WeaponData weaponData = weapon.Data != null ? weapon.Data : weapon.BaseWeaponData;
                if (weaponData != null && weaponData.elementTypes != null && weaponData.elementTypes.Count > 0)
                {
                    return weaponData.elementTypes[0];
                }
            }
            return ElementType.None;
        }

        private bool TryGetCachedItemIcon(IShopItem item, out Sprite icon)
        {
            switch (item.Category)
            {
                case ShopItemCategory.Sword:
                case ShopItemCategory.Bow:
                    return _weaponSpriteLoader.TryGetCachedSprite(item.ItemId, out icon);
                case ShopItemCategory.Material:
                    return _materialSpriteLoader.TryGetCachedSprite(item.ItemId, out icon);
                case ShopItemCategory.Rune:
                    return _runeSpriteLoader.TryGetCachedSprite(item.ItemId, out icon);
                default:
                    icon = null;
                    return true;
            }
        }

        private bool ApplyCachedWeaponRunes(Weapon weapon, ShopItemView itemView)
        {
            int slotCount = Mathf.Clamp(weapon.ActiveRuneSlotCount, 0, Weapon.MaxRuneSlotCount);
            Sprite r0 = null;
            Sprite r1 = null;
            Sprite r2 = null;
            bool allCached = true;

            var runes = weapon.Runes;
            if (runes != null)
            {
                if (slotCount > 0 && runes.Count > 0 && runes[0] != null && runes[0].ItemId != 0u)
                {
                    if (!_runeSpriteLoader.TryGetCachedSprite(runes[0].ItemId, out r0)) allCached = false;
                }
                if (slotCount > 1 && runes.Count > 1 && runes[1] != null && runes[1].ItemId != 0u)
                {
                    if (!_runeSpriteLoader.TryGetCachedSprite(runes[1].ItemId, out r1)) allCached = false;
                }
                if (slotCount > 2 && runes.Count > 2 && runes[2] != null && runes[2].ItemId != 0u)
                {
                    if (!_runeSpriteLoader.TryGetCachedSprite(runes[2].ItemId, out r2)) allCached = false;
                }
            }

            itemView.SetRuneSlots(slotCount, r0, r1, r2);
            return allCached;
        }

        private async UniTaskVoid LoadMissingSpritesAsync(
            SlotAdapter adapter,
            int slotIndex,
            ShopItemView itemView,
            IShopItem item,
            bool loadIcon,
            bool loadRunes,
            int bindVersion)
        {
            CancellationToken ct = _refreshCts != null ? _refreshCts.Token : CancellationToken.None;
            try
            {
                if (loadIcon)
                {
                    Sprite icon = null;
                    switch (item.Category)
                    {
                        case ShopItemCategory.Sword:
                        case ShopItemCategory.Bow:
                            icon = await _weaponSpriteLoader.GetSprite(item.ItemId, ct);
                            break;
                        case ShopItemCategory.Material:
                            icon = await _materialSpriteLoader.GetSprite(item.ItemId, ct);
                            break;
                        case ShopItemCategory.Rune:
                            icon = await _runeSpriteLoader.GetSprite(item.ItemId, ct);
                            break;
                    }

                    if (!adapter.IsCurrentBind(slotIndex, bindVersion) || itemView == null) return;
                    itemView.SetIcon(icon);
                }

                if (loadRunes && item is Weapon weapon)
                {
                    int slotCount = Mathf.Clamp(weapon.ActiveRuneSlotCount, 0, Weapon.MaxRuneSlotCount);
                    Sprite r0 = null;
                    Sprite r1 = null;
                    Sprite r2 = null;

                    var runes = weapon.Runes;
                    if (runes != null)
                    {
                        if (slotCount > 0 && runes.Count > 0 && runes[0] != null && runes[0].ItemId != 0u)
                        {
                            r0 = await _runeSpriteLoader.GetSprite(runes[0].ItemId, ct);
                        }
                        if (slotCount > 1 && runes.Count > 1 && runes[1] != null && runes[1].ItemId != 0u)
                        {
                            r1 = await _runeSpriteLoader.GetSprite(runes[1].ItemId, ct);
                        }
                        if (slotCount > 2 && runes.Count > 2 && runes[2] != null && runes[2].ItemId != 0u)
                        {
                            r2 = await _runeSpriteLoader.GetSprite(runes[2].ItemId, ct);
                        }
                    }

                    if (!adapter.IsCurrentBind(slotIndex, bindVersion) || itemView == null) return;
                    itemView.SetRuneSlots(slotCount, r0, r1, r2);
                }
            }
            catch (OperationCanceledException) { }
        }

        public void ClearItems()
        {
            _displayedItems.Clear();
            _idToIndex.Clear();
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

                        if (remaining <= TimeSpan.Zero && self._strategy is IRefreshableShopMode refreshStrategy)
                        {
                            refreshStrategy.OnRefresh();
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
            _shopAdapter.Clear();
            _bargainAdapter.Clear();
            _tradingPostService.HighestBids.CollectionChanged -= OnHighestBidsChanged;
            _disposables.Dispose();
        }
    }
}
