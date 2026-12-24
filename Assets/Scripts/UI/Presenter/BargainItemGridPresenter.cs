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
    public class BargainItemGridPresenter : IDisposable, ISession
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
        /// 현재 뷰에 표시되고 있는 아이템들을 담는 딕셔너리
        /// </summary>
        private readonly Dictionary<uint, IShopItem> _displayItems = new(128);
        private readonly HashSet<uint> _checkedItemIds = new(128);
        private readonly Dictionary<uint, uint> _selectedAmounts = new(128);
        public readonly List<IShopItem> _registeredBuffer = new(128);
        private readonly BargainRegisterItemDetailPresenter _detailPresenter;
        private readonly ForgeManager _forgeManager;
        private readonly SessionNavigationService _sessionNavigationService;
        private readonly Sprite[] _runeSpriteBuffer = new Sprite[Weapon.MaxRuneSlotCount];
        private ItemCategory _currentCategory = ItemCategory.Weapon;
        private int _loadRequestVersion;

        public SessionType SessionType => SessionType.BargainRegister;
        public bool CanGoBack => true;

        [Inject]
        public BargainItemGridPresenter(
            ForgeManager forgeManager,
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
            _forgeManager = forgeManager;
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
                                if (state.Item1._displayItems.TryGetValue(id, out var item))
                                {
                                    uint selectedAmount = state.Item1._selectedAmounts.TryGetValue(id, out var amt) ? amt : item.Count;
                                    if (item is MaterialShopItem matItem)
                                    {
                                        state.Item1._registeredBuffer.Add(new MaterialShopItem(matItem.Data, selectedAmount, MaterialShopItem.GenerateInstanceId()));
                                    }
                                    else if (item is Rune runeItem)
                                    {
                                        state.Item1._registeredBuffer.Add(new Rune(runeItem.Data, selectedAmount, Rune.GenerateInstanceId()));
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
                    self.LoadItemsByCategory(category: category).Forget();
                })
                .AddTo(_disposables);
            _registerEventSubscriber.Subscribe(e =>
            {
                if (!_displayItems.TryGetValue(e._itemId, out _)) return;

                if (e._amount == 0)
                {
                    _checkedItemIds.Remove(e._itemId);
                    _selectedAmounts.Remove(e._itemId);
                    _view.SetCardChecked(e._itemId, false);
                    return;
                }

                _checkedItemIds.Add(e._itemId);
                _selectedAmounts[e._itemId] = e._amount;
                _view.SetCardChecked(e._itemId, true, e._amount);
            }).AddTo(_disposables);
            _view.OnCardClick
                .ThrottleFirst(TimeSpan.FromMilliseconds(100))
                .Subscribe(this, static (clickedItem, self) =>
                {
                    if (self._checkedItemIds.Remove(clickedItem.ItemId))
                    {
                        self._selectedAmounts.Remove(clickedItem.ItemId);
                        clickedItem.Check(false);
                        self._detailPresenter.ClearIfSelected(clickedItem.ItemId);
                        return;
                    }

                    if (!self._displayItems.TryGetValue(clickedItem.ItemId, out var item))
                    {
                        Debug.LogWarning($"[BargainItemGridPresenter] 아이템을 찾을 수 없습니다 ItemId : {clickedItem.ItemId}");
                        return;
                    }

                    self._checkedItemIds.Add(clickedItem.ItemId);
                    self._selectedAmounts[clickedItem.ItemId] = 1;
                    clickedItem.SetAmount(1);
                    clickedItem.Check(true);
                    self._detailPresenter.SetData(item).Forget();
                })
                .AddTo(_disposables);
        }
        /// <summary>
        /// 플레이어 인벤토리에서 지정한 카테고리에 해당하는 아이템을 조회해 뷰에 등록하는 함수
        /// </summary>
        /// <param name="category"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        private async UniTask LoadItemsByCategory(ItemCategory category, CancellationToken ct = default)
        {
            int requestVersion = ++_loadRequestVersion;
            _displayItems.Clear();
            _view.Clear();
            switch (category)
            {
                case ItemCategory.Weapon:
                    var weapons = _playerData.EquipmentInventory.GetAllActive();
                    foreach (var weapon in weapons)
                    {
                        if (weapon == null || !weapon.IsOwned) continue;
                        _displayItems[weapon.Id] = weapon;
                        Sprite icon = await _weaponSpriteLoader.GetSprite(weapon.WeaponId);
                        if (requestVersion != _loadRequestVersion) return;

                        var runeResult = await LoadWeaponRunesAsync(weapon, requestVersion);
                        if (!runeResult.valid || requestVersion != _loadRequestVersion) return;

                        _runeSpriteBuffer[0] = runeResult.r0;
                        _runeSpriteBuffer[1] = runeResult.r1;
                        _runeSpriteBuffer[2] = runeResult.r2;

                        SO_WeaponData weaponData = weapon.Data != null ? weapon.Data : weapon.BaseWeaponData;
                        ElementType primaryElement = GetPrimaryElement(weaponData);

                        var card = _view.CreatItem(
                            weapon.Id,
                            icon,
                            1,
                            isEquipment: true,
                            elementType: primaryElement,
                            runeImages: _runeSpriteBuffer,
                            runeSlotCount: runeResult.activeSlotCount);
                        if (_checkedItemIds.Contains(weapon.Id))
                        {
                            card.Check(true);
                        }
                    }
                    break;
                case ItemCategory.Material:
                    var materials = _playerData.MaterialInventory.GetAll();
                    foreach (var pair in materials)
                    {
                        if (pair.Key == null || pair.Value == 0) continue;
                        var item = new MaterialShopItem(pair.Key, pair.Value);
                        _displayItems[item.Id] = item;
                        Sprite icon = await _materialSpriteLoader.GetSprite(pair.Key.Id);
                        if (requestVersion != _loadRequestVersion) return;
                        var card = _view.CreatItem(pair.Key.Id, icon, pair.Value);
                        if (_checkedItemIds.Contains(item.Id))
                        {
                            uint selectedAmount = _selectedAmounts.TryGetValue(item.Id, out var amt) ? amt : pair.Value;
                            card.SetAmount(selectedAmount);
                            card.Check(true);
                        }
                    }
                    break;
                case ItemCategory.Rune:
                    var runes = _playerData.RuneInventory.GetAll();
                    foreach (var pair in runes)
                    {
                        if (pair.Key == null || pair.Value == 0) continue;
                        var item = new Rune(pair.Key, pair.Value);
                        _displayItems[item.Id] = item;
                        Sprite icon = await _runeSpriteLoader.GetSprite(pair.Key.Id);
                        if (requestVersion != _loadRequestVersion) return;
                        var card = _view.CreatItem(pair.Key.Id, icon, pair.Value);
                        if (_checkedItemIds.Contains(item.Id))
                        {
                            uint selectedAmount = _selectedAmounts.TryGetValue(item.Id, out var amt) ? amt : pair.Value;
                            card.SetAmount(selectedAmount);
                            card.Check(true);
                        }
                    }
                    break;
            }
        }

        private async UniTask<(bool valid, Sprite r0, Sprite r1, Sprite r2, int activeSlotCount)> LoadWeaponRunesAsync(
            Weapon weapon,
            int requestVersion)
        {
            int activeSlotCount = Mathf.Clamp(weapon.ActiveRuneSlotCount, 0, Weapon.MaxRuneSlotCount);
            Sprite runeSprite0 = null;
            Sprite runeSprite1 = null;
            Sprite runeSprite2 = null;

            var runes = weapon.Runes;
            if (runes != null)
            {
                int maxCount = Mathf.Min(activeSlotCount, runes.Count);
                for (int i = 0; i < maxCount; i++)
                {
                    var rune = runes[i];
                    if (rune == null || rune.ItemId == 0u) continue;

                    Sprite runeSprite = await _runeSpriteLoader.GetSprite(rune.ItemId);
                    if (requestVersion != _loadRequestVersion) return (false, null, null, null, 0);

                    switch (i)
                    {
                        case 0: runeSprite0 = runeSprite; break;
                        case 1: runeSprite1 = runeSprite; break;
                        case 2: runeSprite2 = runeSprite; break;
                    }
                }
            }

            if (requestVersion != _loadRequestVersion) return (false, null, null, null, 0);
            return (true, runeSprite0, runeSprite1, runeSprite2, activeSlotCount);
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
            LoadItemsByCategory(_currentCategory).Forget();
        }
        public void Hide()
        {
            _view.UnCheckAll();
            _checkedItemIds.Clear();
            _selectedAmounts.Clear();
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
            _disposables.Dispose();
            _disposables.Clear();
            _checkedItemIds.Clear();
            _selectedAmounts.Clear();
            _displayItems.Clear();
            _registeredBuffer.Clear();
        }
    }
}