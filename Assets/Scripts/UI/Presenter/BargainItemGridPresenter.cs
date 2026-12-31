using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using MessagePipe;
using R3;
using UnityEngine;
using VContainer;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 등록할 아이템 목록을 보여주는 프리젠터
    /// </summary>
    public class BargainItemGridPresenter : IDisposable, ISession, IVirtualScrollAdapter
    {
        private readonly CompositeDisposable _disposables = new();
        private readonly PlayerData _playerData;
        private readonly TradingPostService _tradingPostService;
        private readonly BargainItemGridView _view;
        private readonly UIBackPanelPresenter _uiBackPanelPresenter;
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private readonly MaterialSpriteLoader _materialSpriteLoader;
        private readonly RuneSpriteLoader _runeSpriteLoader;
        /// <summary>
        /// 현재 카테고리에 표시할 아이템 목록 (순서가 곧 그리드 순서)
        /// </summary>
        private readonly List<IShopItem> _displayItems = new(128);
        private readonly Dictionary<uint, int> _idToIndex = new(128);
        /// <summary>
        /// 창이 열려 있는 동안 불러온 모든 탭의 아이템. 선택은 탭을 넘나들며 유지되므로 등록·수량 변경은 여기서 조회
        /// </summary>
        private readonly Dictionary<uint, IShopItem> _loadedItems = new(128);
        private readonly HashSet<uint> _checkedItemIds = new(128);
        private readonly Dictionary<uint, uint> _selectedAmounts = new(128);
        public readonly List<IShopItem> _registeredBuffer = new(128);
        private readonly BargainRegisterItemDetailPresenter _detailPresenter;
        private readonly SessionNavigationService _sessionNavigationService;
        private readonly Sprite[] _runeSpriteBuffer = new Sprite[Weapon.MaxRuneSlotCount];
        private ItemCategory _currentCategory = ItemCategory.Weapon;
        private readonly List<BargainRegisterItemView> _slotViews = new(32);
        private readonly List<int> _slotDataIndices = new(32);
        private readonly List<int> _slotBindVersions = new(32);
        private readonly Subject<int> _onSlotClick = new();
        private readonly CancellationTokenSource _cts = new();

        public SessionType SessionType => SessionType.BargainRegister;
        public bool CanGoBack => true;
        public int ItemCount => _displayItems.Count;

        [Inject]
        public BargainItemGridPresenter(
            PlayerData playerData,
            TradingPostService tradingPostService,
            WeaponSpriteLoader weaponSpriteLoader,
            MaterialSpriteLoader materialSpriteLoader,
            RuneSpriteLoader runeSpriteLoader,
            UIBackPanelPresenter uiBackPanelPresenter,
            BargainItemGridView view,
            BargainRegisterItemDetailPresenter detailPresenter,
            ISubscriber<RegisterBargainItemEvent> _registerEventSubscriber,
            ShopItemGridPresenter shopItemGridPresenter,
            SessionNavigationService sessionNavigationService
        )
        {
            _playerData = playerData;
            _tradingPostService = tradingPostService;
            _view = view;
            _detailPresenter = detailPresenter;
            _uiBackPanelPresenter = uiBackPanelPresenter;
            _weaponSpriteLoader = weaponSpriteLoader;
            _materialSpriteLoader = materialSpriteLoader;
            _runeSpriteLoader = runeSpriteLoader;
            _sessionNavigationService = sessionNavigationService;
            _view.OnRegisterButtonAsObservable()
                        .Subscribe((this, shopItemGridPresenter), static (_, state) =>
                        {
                            state.Item1._registeredBuffer.Clear();
                            foreach (var id in state.Item1._checkedItemIds)
                            {
                                if (state.Item1._loadedItems.TryGetValue(id, out var item))
                                {
                                    uint selectedAmount = state.Item1._selectedAmounts.TryGetValue(id, out var amt) ? amt : (uint)item.Count;
                                    int registerCount = (int)Math.Max(1u, selectedAmount);
                                    if (item is MaterialShopItem matItem)
                                    {
                                        state.Item1._registeredBuffer.Add(new MaterialShopItem(matItem.Data, registerCount, MaterialShopItem.GenerateInstanceId()));
                                    }
                                    else if (item is Rune runeItem)
                                    {
                                        state.Item1._registeredBuffer.Add(new Rune(runeItem.Data, registerCount, Rune.GenerateInstanceId()));
                                    }
                                    else
                                    {
                                        state.Item1._registeredBuffer.Add(item);
                                    }
                                }
                            }
                            state.Item1._tradingPostService.RegisterBargainItems(state.Item1._registeredBuffer);
                            if (state.Item1._sessionNavigationService.CurrentSessionName.CurrentValue != state.Item1.SessionType
                                || !state.Item1._sessionNavigationService.TryPopSession())
                            {
                                state.Item1.Hide();
                            }
                            state.shopItemGridPresenter.RefreshGridAsync().Forget();
                        })
                        .AddTo(_disposables);
            _view.OnCancelButtonAsObservable()
                        .Subscribe(this, static (_, self) =>
                        {
                            if (self._sessionNavigationService.CurrentSessionName.CurrentValue != self.SessionType
                                || !self._sessionNavigationService.TryPopSession())
                            {
                                self.Hide();
                            }
                        })
                        .AddTo(_disposables);
            _view.OnCategoryAsObservable
                .Subscribe(this, static (category, self) =>
                {
                    self._currentCategory = category;
                    self._view.SetSelectedTab(category);
                    self.LoadItemsByCategory(category);
                })
                .AddTo(_disposables);
            _registerEventSubscriber.Subscribe(e =>
            {
                if (!_loadedItems.ContainsKey(e._itemId)) return;

                if (e._amount == 0)
                {
                    _checkedItemIds.Remove(e._itemId);
                    _selectedAmounts.Remove(e._itemId);
                }
                else
                {
                    _checkedItemIds.Add(e._itemId);
                    _selectedAmounts[e._itemId] = e._amount;
                }

                // 다른 탭의 아이템이면 화면에 없으므로 데이터만 바꾸고, 그 탭을 열 때 반영됨
                if (_idToIndex.TryGetValue(e._itemId, out int index)) _view.RefreshGridItem(index);
            }).AddTo(_disposables);
            _onSlotClick
                .ThrottleFirst(TimeSpan.FromMilliseconds(100))
                .Subscribe(this, static (slotIndex, self) => self.ToggleSlot(slotIndex))
                .AddTo(_disposables);
        }

        public void OnSlotCreated(int slotIndex, GameObject slotObject)
        {
            var card = slotObject != null ? slotObject.GetComponent<BargainRegisterItemView>() : null;
            if (card != null)
            {
                card.OnButtonAsObservable()
                    .Subscribe((self: this, slotIndex), static (_, state) => state.self._onSlotClick.OnNext(state.slotIndex))
                    .AddTo(_disposables);
            }

            while (_slotViews.Count <= slotIndex)
            {
                _slotViews.Add(null);
                _slotDataIndices.Add(-1);
                _slotBindVersions.Add(0);
            }

            _slotViews[slotIndex] = card;
            _slotDataIndices[slotIndex] = -1;
        }

        public void OnSlotBind(int slotIndex, int dataIndex)
        {
            if ((uint)slotIndex >= (uint)_slotViews.Count || (uint)dataIndex >= (uint)_displayItems.Count) return;

            BargainRegisterItemView card = _slotViews[slotIndex];
            if (card == null) return;

            _slotDataIndices[slotIndex] = dataIndex;
            int bindVersion = ++_slotBindVersions[slotIndex];
            IShopItem item = _displayItems[dataIndex];

            bool iconCached = TryGetCachedIcon(item, out Sprite icon);
            bool runesCached = FillCachedRunes(item as Weapon);
            ApplyCard(card, item, icon);

            if (!iconCached || !runesCached)
            {
                LoadMissingSpritesAsync(slotIndex, card, item, bindVersion, _cts.Token).Forget();
            }
        }

        /// <summary>
        /// 카드는 재사용되므로 체크 상태와 선택 수량까지 매번 프리젠터 데이터로 다시 그림
        /// </summary>
        private void ApplyCard(BargainRegisterItemView card, IShopItem item, Sprite icon)
        {
            if (item is Weapon weapon)
            {
                SO_WeaponData weaponData = weapon.Data != null ? weapon.Data : weapon.BaseWeaponData;
                ElementType primaryElement = GetPrimaryElement(weaponData);
                card.SetData(
                    item.Id,
                    icon,
                    1,
                    isEquipment: true,
                    elementIcon: _view.ResolveElementIcon(primaryElement),
                    elementType: primaryElement,
                    runeImages: _runeSpriteBuffer,
                    runeSlotCount: GetActiveRuneSlotCount(weapon));
            }
            else
            {
                card.SetData(item.Id, icon, (uint)item.Count);
            }

            if (!_checkedItemIds.Contains(item.Id)) return;

            card.SetAmount(_selectedAmounts.TryGetValue(item.Id, out uint selectedAmount) ? selectedAmount : (uint)item.Count);
            card.Check(true);
        }

        private void ToggleSlot(int slotIndex)
        {
            if ((uint)slotIndex >= (uint)_slotDataIndices.Count) return;

            int dataIndex = _slotDataIndices[slotIndex];
            if ((uint)dataIndex >= (uint)_displayItems.Count) return;

            IShopItem item = _displayItems[dataIndex];
            if (_checkedItemIds.Remove(item.Id))
            {
                _selectedAmounts.Remove(item.Id);
                _view.RefreshGridItem(dataIndex);
                _detailPresenter.ClearIfSelected(item.Id);
                return;
            }

            _checkedItemIds.Add(item.Id);
            _selectedAmounts[item.Id] = 1;
            _view.RefreshGridItem(dataIndex);
            _detailPresenter.SetData(item).Forget();
        }

        private void AddDisplayItem(IShopItem item)
        {
            if (!_idToIndex.TryAdd(item.Id, _displayItems.Count)) return;
            _displayItems.Add(item);
            _loadedItems[item.Id] = item;
        }

        private void ClearDisplayItems()
        {
            _displayItems.Clear();
            _idToIndex.Clear();
        }

        /// <summary>
        /// 플레이어 인벤토리에서 지정한 카테고리에 해당하는 아이템을 조회해 뷰에 등록하는 함수
        /// </summary>
        /// <param name="category"></param>
        private void LoadItemsByCategory(ItemCategory category)
        {
            ClearDisplayItems();
            switch (category)
            {
                case ItemCategory.Weapon:
                    foreach (var weapon in _playerData.EquipmentInventory.GetAllActive())
                    {
                        if (weapon == null || !weapon.IsOwned) continue;
                        AddDisplayItem(weapon);
                    }
                    break;
                case ItemCategory.Material:
                    foreach (var pair in _playerData.MaterialInventory.GetAll())
                    {
                        if (pair.Key == null || pair.Value == 0) continue;
                        AddDisplayItem(new MaterialShopItem(pair.Key, (int)pair.Value));
                    }
                    break;
                case ItemCategory.Rune:
                    foreach (var pair in _playerData.RuneInventory.GetAll())
                    {
                        if (pair.Key == null || pair.Value == 0) continue;
                        AddDisplayItem(new Rune(pair.Key, (int)pair.Value));
                    }
                    break;
            }
            _view.RefreshGrid(resetScroll: true);
        }

        private BaseSpriteLoader GetIconLoader(IShopItem item) => item.Category switch
        {
            ShopItemCategory.Material => _materialSpriteLoader,
            ShopItemCategory.Rune => _runeSpriteLoader,
            _ => _weaponSpriteLoader
        };

        private bool TryGetCachedIcon(IShopItem item, out Sprite icon)
        {
            return GetIconLoader(item).TryGetCachedSprite(item.ItemId, out icon);
        }

        private static int GetActiveRuneSlotCount(Weapon weapon)
        {
            return Mathf.Clamp(weapon.ActiveRuneSlotCount, 0, Weapon.MaxRuneSlotCount);
        }

        /// <summary>
        /// 캐시에 있는 룬 이미지로 공용 버퍼를 채움. 아직 캐시에 없는 룬이 있으면 false
        /// </summary>
        private bool FillCachedRunes(Weapon weapon)
        {
            for (int i = 0; i < _runeSpriteBuffer.Length; i++)
            {
                _runeSpriteBuffer[i] = null;
            }

            var runes = weapon?.Runes;
            if (runes == null) return true;

            bool allCached = true;
            int maxCount = Mathf.Min(GetActiveRuneSlotCount(weapon), runes.Count);
            for (int i = 0; i < maxCount; i++)
            {
                var rune = runes[i];
                if (rune == null || rune.ItemId == 0u) continue;

                if (_runeSpriteLoader.TryGetCachedSprite(rune.ItemId, out Sprite runeSprite))
                {
                    _runeSpriteBuffer[i] = runeSprite;
                }
                else
                {
                    allCached = false;
                }
            }
            return allCached;
        }

        private async UniTaskVoid LoadMissingSpritesAsync(
            int slotIndex,
            BargainRegisterItemView card,
            IShopItem item,
            int bindVersion,
            CancellationToken ct = default)
        {
            Sprite icon = await GetIconLoader(item).GetSprite(item.ItemId, ct);
            if (!IsCurrentBind(slotIndex, bindVersion)) return;

            Sprite rune0 = null;
            Sprite rune1 = null;
            Sprite rune2 = null;
            if (item is Weapon weapon && weapon.Runes != null)
            {
                var runes = weapon.Runes;
                for (int i = 0; i < GetActiveRuneSlotCount(weapon) && i < runes.Count; i++)
                {
                    var rune = runes[i];
                    if (rune == null || rune.ItemId == 0u) continue;

                    Sprite runeSprite = await _runeSpriteLoader.GetSprite(rune.ItemId, ct);
                    if (!IsCurrentBind(slotIndex, bindVersion)) return;

                    switch (i)
                    {
                        case 0: rune0 = runeSprite; break;
                        case 1: rune1 = runeSprite; break;
                        case 2: rune2 = runeSprite; break;
                    }
                }
            }

            if (card == null) return;

            // 버퍼는 모든 칸이 공유하므로, 기다리는 작업이 모두 끝난 뒤 한 번에 채워 바로 사용
            _runeSpriteBuffer[0] = rune0;
            _runeSpriteBuffer[1] = rune1;
            _runeSpriteBuffer[2] = rune2;
            ApplyCard(card, item, icon);
        }

        private bool IsCurrentBind(int slotIndex, int bindVersion)
        {
            return (uint)slotIndex < (uint)_slotBindVersions.Count && _slotBindVersions[slotIndex] == bindVersion;
        }

        private static ElementType GetPrimaryElement(SO_WeaponData weaponData)
        {
            if (weaponData != null && weaponData.elementTypes != null && weaponData.elementTypes.Count > 0)
            {
                return weaponData.elementTypes[0];
            }
            return ElementType.None;
        }
        public void Show()
        {
            _sessionNavigationService.PushSession(this);
            _detailPresenter.Clear();
            _uiBackPanelPresenter.Show();
            _view.Show();
            _view.SetSelectedTab(_currentCategory);
            _view.InitializeGrid(this);
            LoadItemsByCategory(_currentCategory);
        }
        public void Hide()
        {
            _checkedItemIds.Clear();
            _selectedAmounts.Clear();
            _loadedItems.Clear();
            _view.RefreshGrid();
            _detailPresenter.Clear();
            _view.Hide();
            _uiBackPanelPresenter.Hide();
        }
        public bool OnBack()
        {
            Hide();
            return true;
        }
        public void Dispose()
        {
            _cts.Cancel();
            _cts.Dispose();
            _disposables.Dispose();
            _disposables.Clear();
            _onSlotClick.Dispose();
            _slotViews.Clear();
            _slotDataIndices.Clear();
            _slotBindVersions.Clear();
            _checkedItemIds.Clear();
            _selectedAmounts.Clear();
            ClearDisplayItems();
            _loadedItems.Clear();
            _registeredBuffer.Clear();
        }
    }
}