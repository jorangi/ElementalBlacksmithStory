using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public enum InventoryType
    {
        EQUIPMENT,
        MATERIAL,
        RUNE,
        CONSUMABLE
    }

    public class InventoryPresenter : IStartable, IDisposable, ISession, IVirtualScrollAdapter
    {
        private readonly CompositeDisposable _disposables = new();
        private readonly PlayerData _playerData;
        private readonly InventoryView _view;
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private readonly MaterialSpriteLoader _materialSpriteLoader;
        private readonly RuneSpriteLoader _runeSpriteLoader;
        private readonly SO_WeaponDatabase _weaponDatabase;
        private readonly SO_MaterialDatabase _materialDatabase;
        private readonly SO_RuneDatabase _runeDatabase;
        private readonly SessionNavigationService _sessionNavigationService;

        private readonly List<SO_WeaponData> _displayedStarterWeapons = new(4);
        private readonly List<Weapon> _displayedWeapons = new(64);
        private readonly List<SO_MaterialData> _displayedMaterials = new(64);
        private readonly List<SO_RuneData> _displayedRunes = new(64);
        private readonly Dictionary<uint, int> _idToIndex = new(64);
        private readonly List<InventoryItemCardView> _slotViews = new(32);
        private readonly List<int> _slotBindVersions = new(32);
        private readonly List<int> _slotDataIndices = new(32);
        private readonly Sprite[] _cardRuneSpriteBuffer = new Sprite[Weapon.MaxRuneSlotCount];
        private readonly Sprite[] _detailRuneSpriteBuffer = new Sprite[Weapon.MaxRuneSlotCount];

        private InventoryType _currentType = InventoryType.EQUIPMENT;
        private int _showItemRequestVersion;
        private IInventoryModeStrategy _currentStrategy = BrowseInventoryStrategy.Instance;
        private IIdentifiable _selectedItem;

        public SessionType SessionType => SessionType.Inventory;
        public bool CanGoBack => true;

        public int ItemCount => _currentType switch
        {
            InventoryType.EQUIPMENT => _displayedStarterWeapons.Count + _displayedWeapons.Count,
            InventoryType.MATERIAL => _displayedMaterials.Count,
            InventoryType.RUNE => _displayedRunes.Count,
            _ => 0
        };

        public void Start()
        {
            _currentStrategy = BrowseInventoryStrategy.Instance;
            _view.SetAllowedTabs(_currentStrategy.AllowedTabs);
            _view.SetActionButton(false);
            _view.InitializeGrid(this);
            SwitchTab(InventoryType.EQUIPMENT);
        }

        [Inject]
        public InventoryPresenter(
            InventoryView view,
            PlayerData playerData,
            WeaponSpriteLoader weaponSpriteLoader,
            MaterialSpriteLoader materialSpriteLoader,
            RuneSpriteLoader runeSpriteLoader,
            SO_WeaponDatabase weaponDatabase,
            SO_MaterialDatabase materialDatabase,
            SO_RuneDatabase runeDatabase,
            SessionNavigationService sessionNavigationService)
        {
            _view = view;
            _playerData = playerData;
            _weaponSpriteLoader = weaponSpriteLoader;
            _materialSpriteLoader = materialSpriteLoader;
            _runeSpriteLoader = runeSpriteLoader;
            _weaponDatabase = weaponDatabase;
            _materialDatabase = materialDatabase;
            _runeDatabase = runeDatabase;
            _sessionNavigationService = sessionNavigationService;

            // _view.OnClickCloseButtonAsObservable()
            //     .Subscribe(this, static (_, self) =>
            //     {
            //         self._sessionNavigationService.TryPopSession();
            //         self._view.Hide();
            //     }).AddTo(_disposables);

            _view.OnClickActionButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (self._currentStrategy == null) return;
                    bool shouldClose = self._currentStrategy.OnActionConfirmed(self._currentType, self._selectedItem);
                    if (shouldClose)
                    {
                        self._sessionNavigationService.TryPopSession();
                        self._view.Hide();
                    }
                }).AddTo(_disposables);

            _playerData.MaterialInventory.OnItemCountChangedAsObservable
                .Subscribe(this, static (data, self) =>
                {
                    if (self._currentType != InventoryType.MATERIAL) return;
                    self.OnMaterialCountChanged(data.item, data.count);
                }).AddTo(_disposables);

            _playerData.EquipmentInventory.OnAddWeapon
                .Subscribe(this, static (weapon, self) =>
                {
                    if (self._currentType != InventoryType.EQUIPMENT) return;
                    self.OnWeaponAdded(weapon);
                }).AddTo(_disposables);

            _playerData.EquipmentInventory.OnRemoveWeapon
                .Subscribe(this, static (id, self) =>
                {
                    if (self._currentType != InventoryType.EQUIPMENT) return;
                    self.OnWeaponRemoved(id);
                }).AddTo(_disposables);

            _playerData.RuneInventory.OnItemCountChangedAsObservable
                .Subscribe(this, static (data, self) =>
                {
                    if (self._currentType != InventoryType.RUNE) return;
                    self.OnRuneCountChanged(data.item, data.count);
                }).AddTo(_disposables);

            _view.OnClickEquipmentTabButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (!self.IsTabAllowed(InventoryType.EQUIPMENT) || self._currentType == InventoryType.EQUIPMENT) return;
                    self.SwitchTab(InventoryType.EQUIPMENT);
                }).AddTo(_disposables);

            _view.OnClickMaterialTabButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (!self.IsTabAllowed(InventoryType.MATERIAL) || self._currentType == InventoryType.MATERIAL) return;
                    self.SwitchTab(InventoryType.MATERIAL);
                }).AddTo(_disposables);

            _view.OnClickRuneTabButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (!self.IsTabAllowed(InventoryType.RUNE) || self._currentType == InventoryType.RUNE) return;
                    self.SwitchTab(InventoryType.RUNE);
                }).AddTo(_disposables);
        }

        public void OnSlotCreated(int slotIndex, GameObject slotObject)
        {
            var card = slotObject != null ? slotObject.GetComponent<InventoryItemCardView>() : null;
            if (card != null)
            {
                card.OnClickButtonAsObservable()
                    .Subscribe((self: this, slotIndex), static (_, state) =>
                    {
                        state.self.ShowSlotInfoAsync(state.slotIndex).Forget();
                    })
                    .AddTo(_disposables);
            }

            while (_slotViews.Count <= slotIndex)
            {
                _slotViews.Add(null);
                _slotBindVersions.Add(0);
                _slotDataIndices.Add(-1);
            }

            _slotViews[slotIndex] = card;
            _slotBindVersions[slotIndex] = 0;
            _slotDataIndices[slotIndex] = -1;
        }

        public void OnSlotBind(int slotIndex, int dataIndex)
        {
            if ((uint)slotIndex >= (uint)_slotViews.Count) return;

            InventoryItemCardView card = _slotViews[slotIndex];
            if (card == null) return;

            int bindVersion = ++_slotBindVersions[slotIndex];
            _slotDataIndices[slotIndex] = dataIndex;

            switch (_currentType)
            {
                case InventoryType.EQUIPMENT:
                    {
                        int starterCount = _displayedStarterWeapons.Count;
                        if ((uint)dataIndex < (uint)starterCount)
                        {
                            BindStarterWeaponSlot(slotIndex, card, _displayedStarterWeapons[dataIndex], bindVersion);
                            return;
                        }
                        int weaponIndex = dataIndex - starterCount;
                        if ((uint)weaponIndex >= (uint)_displayedWeapons.Count) return;
                        BindEquipmentSlot(slotIndex, card, _displayedWeapons[weaponIndex], bindVersion);
                        break;
                    }

                case InventoryType.MATERIAL:
                    if ((uint)dataIndex >= (uint)_displayedMaterials.Count) return;
                    BindMaterialSlot(slotIndex, card, _displayedMaterials[dataIndex], bindVersion);
                    break;

                case InventoryType.RUNE:
                    if ((uint)dataIndex >= (uint)_displayedRunes.Count) return;
                    BindRuneSlot(slotIndex, card, _displayedRunes[dataIndex], bindVersion);
                    break;
            }
        }

        private void BindStarterWeaponSlot(int slotIndex, InventoryItemCardView card, SO_WeaponData weaponData, int bindVersion)
        {
            if (weaponData == null) return;

            ElementType primaryElement = GetPrimaryElement(weaponData);
            Sprite elementIcon = _view.ResolveElementIcon(primaryElement);
            string displayName = weaponData.weaponName ?? string.Empty;
            int baseRuneSlotCount = Mathf.Clamp(weaponData.baseRuneSlotCount, 0, Weapon.MaxRuneSlotCount);

            _cardRuneSpriteBuffer[0] = null;
            _cardRuneSpriteBuffer[1] = null;
            _cardRuneSpriteBuffer[2] = null;

            bool iconCached = _weaponSpriteLoader.TryGetCachedSprite(weaponData.Id, out Sprite sprite);
            card.SetItem(weaponData.Id, displayName, sprite, true, 1, elementIcon, primaryElement, _cardRuneSpriteBuffer, baseRuneSlotCount);

            if (!iconCached)
            {
                LoadMissingStarterWeaponSpriteAsync(slotIndex, card, weaponData, displayName, elementIcon, primaryElement, baseRuneSlotCount, bindVersion).Forget();
            }
        }

        private void BindEquipmentSlot(int slotIndex, InventoryItemCardView card, Weapon weapon, int bindVersion)
        {
            if (weapon == null) return;

            SO_WeaponData weaponData = weapon.Data != null ? weapon.Data : weapon.BaseWeaponData;
            ElementType primaryElement = GetPrimaryElement(weaponData);
            Sprite elementIcon = _view.ResolveElementIcon(primaryElement);
            string displayName = weapon.DisplayName;

            bool iconCached = _weaponSpriteLoader.TryGetCachedSprite(weapon.WeaponId, out Sprite sprite);
            int activeSlotCount = Mathf.Clamp(weapon.ActiveRuneSlotCount, 0, Weapon.MaxRuneSlotCount);
            bool runesCached = FillCachedWeaponRunes(weapon, activeSlotCount, _cardRuneSpriteBuffer);

            card.SetItem(weapon.Id, displayName, sprite, true, 1, elementIcon, primaryElement, _cardRuneSpriteBuffer, activeSlotCount);

            if (!iconCached || !runesCached)
            {
                LoadMissingEquipmentSpritesAsync(slotIndex, card, weapon, displayName, elementIcon, primaryElement, activeSlotCount, bindVersion).Forget();
            }
        }

        private void BindMaterialSlot(int slotIndex, InventoryItemCardView card, SO_MaterialData material, int bindVersion)
        {
            if (material == null) return;

            uint count = _playerData.MaterialInventory.GetCount(material);
            bool iconCached = _materialSpriteLoader.TryGetCachedSprite(material.Id, out Sprite sprite);
            card.SetItem(material.Id, material.materialName, sprite, false, count);

            if (!iconCached)
            {
                LoadMissingMaterialSpriteAsync(slotIndex, card, material, bindVersion).Forget();
            }
        }

        private void BindRuneSlot(int slotIndex, InventoryItemCardView card, SO_RuneData rune, int bindVersion)
        {
            if (rune == null) return;

            uint count = _playerData.RuneInventory.GetCount(rune);
            bool iconCached = _runeSpriteLoader.TryGetCachedSprite(rune.Id, out Sprite sprite);
            card.SetItem(rune.Id, rune.Name, sprite, false, count);

            if (!iconCached)
            {
                LoadMissingRuneSpriteAsync(slotIndex, card, rune, bindVersion).Forget();
            }
        }

        private bool IsCurrentBind(int slotIndex, int bindVersion)
        {
            return (uint)slotIndex < (uint)_slotBindVersions.Count && _slotBindVersions[slotIndex] == bindVersion;
        }

        private bool FillCachedWeaponRunes(Weapon weapon, int activeSlotCount, Sprite[] buffer)
        {
            buffer[0] = null;
            buffer[1] = null;
            buffer[2] = null;

            var runes = weapon.Runes;
            if (runes == null) return true;

            bool allCached = true;
            int maxCount = Mathf.Min(activeSlotCount, runes.Count);
            for (int i = 0; i < maxCount; i++)
            {
                var rune = runes[i];
                if (rune == null || rune.ItemId == 0u) continue;

                if (_runeSpriteLoader.TryGetCachedSprite(rune.ItemId, out Sprite runeSprite))
                {
                    buffer[i] = runeSprite;
                }
                else
                {
                    allCached = false;
                }
            }

            return allCached;
        }

        private async UniTaskVoid LoadMissingStarterWeaponSpriteAsync(
            int slotIndex,
            InventoryItemCardView card,
            SO_WeaponData weaponData,
            string displayName,
            Sprite elementIcon,
            ElementType primaryElement,
            int baseRuneSlotCount,
            int bindVersion)
        {
            Sprite weaponSprite = await _weaponSpriteLoader.GetSprite(weaponData.Id);
            if (_currentType != InventoryType.EQUIPMENT || !IsCurrentBind(slotIndex, bindVersion) || card == null) return;

            _cardRuneSpriteBuffer[0] = null;
            _cardRuneSpriteBuffer[1] = null;
            _cardRuneSpriteBuffer[2] = null;
            card.SetItem(weaponData.Id, displayName, weaponSprite, true, 1, elementIcon, primaryElement, _cardRuneSpriteBuffer, baseRuneSlotCount);
        }

        private async UniTaskVoid LoadMissingEquipmentSpritesAsync(
            int slotIndex,
            InventoryItemCardView card,
            Weapon weapon,
            string displayName,
            Sprite elementIcon,
            ElementType primaryElement,
            int activeSlotCount,
            int bindVersion)
        {
            Sprite weaponSprite = await _weaponSpriteLoader.GetSprite(weapon.WeaponId);
            if (_currentType != InventoryType.EQUIPMENT || !IsCurrentBind(slotIndex, bindVersion) || card == null) return;

            var runeResult = await LoadWeaponRunesAsync(weapon, InventoryType.EQUIPMENT);
            if (!runeResult.valid || !IsCurrentBind(slotIndex, bindVersion) || card == null) return;

            _cardRuneSpriteBuffer[0] = runeResult.r0;
            _cardRuneSpriteBuffer[1] = runeResult.r1;
            _cardRuneSpriteBuffer[2] = runeResult.r2;
            card.SetItem(weapon.Id, displayName, weaponSprite, true, 1, elementIcon, primaryElement, _cardRuneSpriteBuffer, activeSlotCount);
        }

        private async UniTaskVoid LoadMissingMaterialSpriteAsync(
            int slotIndex,
            InventoryItemCardView card,
            SO_MaterialData material,
            int bindVersion)
        {
            Sprite sprite = await _materialSpriteLoader.GetSprite(material.Id);
            if (_currentType != InventoryType.MATERIAL || !IsCurrentBind(slotIndex, bindVersion) || card == null) return;

            uint count = _playerData.MaterialInventory.GetCount(material);
            card.SetItem(material.Id, material.materialName, sprite, false, count);
        }

        private async UniTaskVoid LoadMissingRuneSpriteAsync(
            int slotIndex,
            InventoryItemCardView card,
            SO_RuneData rune,
            int bindVersion)
        {
            Sprite sprite = await _runeSpriteLoader.GetSprite(rune.Id);
            if (_currentType != InventoryType.RUNE || !IsCurrentBind(slotIndex, bindVersion) || card == null) return;

            uint count = _playerData.RuneInventory.GetCount(rune);
            card.SetItem(rune.Id, rune.Name, sprite, false, count);
        }

        private void OnWeaponAdded(Weapon weapon)
        {
            if (weapon == null) return;

            if (_idToIndex.TryGetValue(weapon.Id, out int existingIndex))
            {
                _displayedWeapons[existingIndex] = weapon;
                _view.RefreshGridItem(_displayedStarterWeapons.Count + existingIndex);
                return;
            }

            _idToIndex[weapon.Id] = _displayedWeapons.Count;
            _displayedWeapons.Add(weapon);
            _view.NotifyGridItemAppended();
        }

        private void OnWeaponRemoved(uint id)
        {
            if (!_idToIndex.TryGetValue(id, out int index)) return;

            _idToIndex.Remove(id);
            _displayedWeapons.RemoveAt(index);

            for (int i = index; i < _displayedWeapons.Count; i++)
            {
                _idToIndex[_displayedWeapons[i].Id] = i;
            }

            _view.RefreshGrid(resetScroll: false);
        }

        private void OnMaterialCountChanged(SO_MaterialData item, uint count)
        {
            if (item == null) return;

            if (count == 0)
            {
                if (!_idToIndex.TryGetValue(item.Id, out int index)) return;

                _idToIndex.Remove(item.Id);
                _displayedMaterials.RemoveAt(index);

                for (int i = index; i < _displayedMaterials.Count; i++)
                {
                    _idToIndex[_displayedMaterials[i].Id] = i;
                }

                _view.RefreshGrid(resetScroll: false);
                return;
            }

            if (_idToIndex.TryGetValue(item.Id, out int existingIndex))
            {
                _view.RefreshGridItem(existingIndex);
                return;
            }

            _idToIndex[item.Id] = _displayedMaterials.Count;
            _displayedMaterials.Add(item);
            _view.NotifyGridItemAppended();
        }

        private void OnRuneCountChanged(SO_RuneData item, uint count)
        {
            if (item == null) return;

            if (count == 0)
            {
                if (!_idToIndex.TryGetValue(item.Id, out int index)) return;

                _idToIndex.Remove(item.Id);
                _displayedRunes.RemoveAt(index);

                for (int i = index; i < _displayedRunes.Count; i++)
                {
                    _idToIndex[_displayedRunes[i].Id] = i;
                }

                _view.RefreshGrid(resetScroll: false);
                return;
            }

            if (_idToIndex.TryGetValue(item.Id, out int existingIndex))
            {
                _view.RefreshGridItem(existingIndex);
                return;
            }

            _idToIndex[item.Id] = _displayedRunes.Count;
            _displayedRunes.Add(item);
            _view.NotifyGridItemAppended();
        }

        private async UniTask<(bool valid, Sprite r0, Sprite r1, Sprite r2, int activeSlotCount)> LoadWeaponRunesAsync(
            Weapon weapon,
            InventoryType expectedTab)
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
                    if (_currentType != expectedTab) return (false, null, null, null, 0);

                    switch (i)
                    {
                        case 0: runeSprite0 = runeSprite; break;
                        case 1: runeSprite1 = runeSprite; break;
                        case 2: runeSprite2 = runeSprite; break;
                    }
                }
            }

            if (_currentType != expectedTab) return (false, null, null, null, 0);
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

        private async UniTask ShowSlotInfoAsync(int slotIndex)
        {
            if ((uint)slotIndex >= (uint)_slotDataIndices.Count) return;
            int dataIndex = _slotDataIndices[slotIndex];
            if (dataIndex < 0) return;

            var tab = _currentType;
            int requestVersion = ++_showItemRequestVersion;
            switch (tab)
            {
                case InventoryType.EQUIPMENT:
                    {
                        int starterCount = _displayedStarterWeapons.Count;
                        if (dataIndex < starterCount)
                        {
                            SO_WeaponData starterData = _displayedStarterWeapons[dataIndex];
                            if (starterData == null) return;

                            var starterSprite = await _weaponSpriteLoader.GetSprite(starterData.Id);
                            if (_currentType != tab || _showItemRequestVersion != requestVersion) return;

                            _detailRuneSpriteBuffer[0] = null;
                            _detailRuneSpriteBuffer[1] = null;
                            _detailRuneSpriteBuffer[2] = null;

                            ElementType starterElement = GetPrimaryElement(starterData);
                            int starterRuneSlots = Mathf.Clamp(starterData.baseRuneSlotCount, 0, Weapon.MaxRuneSlotCount);
                            _selectedItem = starterData;
                            _view.SetCurrentItem(
                                starterSprite,
                                starterData.DisplayName,
                                string.Empty,
                                isEquipment: true,
                                elementType: starterElement,
                                runeImages: _detailRuneSpriteBuffer,
                                runeSlotCount: starterRuneSlots);
                            UpdateActionButton();
                            break;
                        }

                        int weaponIndex = dataIndex - starterCount;
                        if ((uint)weaponIndex >= (uint)_displayedWeapons.Count) return;
                        Weapon targetWeapon = _displayedWeapons[weaponIndex];
                        if (targetWeapon == null) return;
                        SO_WeaponData weaponData = targetWeapon.Data != null ? targetWeapon.Data : targetWeapon.BaseWeaponData;
                        if (weaponData == null) return;

                        var weaponSprite = await _weaponSpriteLoader.GetSprite(targetWeapon.WeaponId);
                        if (_currentType != tab || _showItemRequestVersion != requestVersion) return;

                        var runeResult = await LoadWeaponRunesAsync(targetWeapon, tab);
                        if (!runeResult.valid || _currentType != tab || _showItemRequestVersion != requestVersion) return;

                        _detailRuneSpriteBuffer[0] = runeResult.r0;
                        _detailRuneSpriteBuffer[1] = runeResult.r1;
                        _detailRuneSpriteBuffer[2] = runeResult.r2;

                        ElementType primaryElement = GetPrimaryElement(weaponData);
                        _selectedItem = targetWeapon;
                        _view.SetCurrentItem(
                            weaponSprite,
                            targetWeapon.DisplayName,
                            string.Empty,
                            isEquipment: true,
                            elementType: primaryElement,
                            runeImages: _detailRuneSpriteBuffer,
                            runeSlotCount: runeResult.activeSlotCount);
                        UpdateActionButton();
                        break;
                    }

                case InventoryType.MATERIAL:
                    {
                        if ((uint)dataIndex >= (uint)_displayedMaterials.Count) return;
                        var mat = _displayedMaterials[dataIndex];
                        if (mat == null) return;
                        var matSprite = await _materialSpriteLoader.GetSprite(mat.Id);
                        if (_currentType != tab || _showItemRequestVersion != requestVersion) return;
                        _selectedItem = mat;
                        _view.SetCurrentItem(matSprite, mat.materialName, mat.description);
                        UpdateActionButton();
                        break;
                    }

                case InventoryType.RUNE:
                    {
                        if ((uint)dataIndex >= (uint)_displayedRunes.Count) return;
                        var rune = _displayedRunes[dataIndex];
                        if (rune == null) return;
                        var runeSprite = await _runeSpriteLoader.GetSprite(rune.Id);
                        if (_currentType != tab || _showItemRequestVersion != requestVersion) return;
                        _selectedItem = rune;
                        _view.SetCurrentItem(runeSprite, rune.Name, rune.description);
                        UpdateActionButton();
                        break;
                    }
            }
        }

        private void UpdateActionButton()
        {
            if (_currentStrategy == null)
            {
                _view.SetActionButton(false);
                return;
            }
            bool visible = _currentStrategy.ShowActionButton(_currentType, _selectedItem);
            string label = visible ? _currentStrategy.GetActionButtonLabel(_currentType) : null;
            _view.SetActionButton(visible, label);
        }

        private bool IsTabAllowed(InventoryType tab)
        {
            InventoryTabMask mask = _currentStrategy != null ? _currentStrategy.AllowedTabs : InventoryTabMask.All;
            return tab switch
            {
                InventoryType.EQUIPMENT => (mask & InventoryTabMask.Equipment) != 0,
                InventoryType.MATERIAL => (mask & InventoryTabMask.Material) != 0,
                InventoryType.RUNE => (mask & InventoryTabMask.Rune) != 0,
                InventoryType.CONSUMABLE => (mask & InventoryTabMask.Consumable) != 0,
                _ => false
            };
        }

        private static InventoryType GetFirstAllowedTab(InventoryTabMask mask)
        {
            if ((mask & InventoryTabMask.Equipment) != 0) return InventoryType.EQUIPMENT;
            if ((mask & InventoryTabMask.Material) != 0) return InventoryType.MATERIAL;
            if ((mask & InventoryTabMask.Rune) != 0) return InventoryType.RUNE;
            if ((mask & InventoryTabMask.Consumable) != 0) return InventoryType.CONSUMABLE;
            return InventoryType.EQUIPMENT;
        }

        private void SwitchTab(InventoryType tab)
        {
            _currentType = tab;
            _selectedItem = null;
            _displayedStarterWeapons.Clear();
            _displayedWeapons.Clear();
            _displayedMaterials.Clear();
            _displayedRunes.Clear();
            _idToIndex.Clear();

            _view.SetActionButton(false);
            _view.IndicatorAnimation(_currentType);
            _view.ClearInventory();

            switch (_currentType)
            {
                case InventoryType.EQUIPMENT:
                    if (_currentStrategy != null && _currentStrategy.ShowStarterWeapons && _weaponDatabase != null)
                    {
                        var starters = _weaponDatabase.StarterWeapons;
                        if (starters != null)
                        {
                            for (int i = 0; i < starters.Count; i++)
                            {
                                var starter = starters[i];
                                if (starter != null)
                                {
                                    _displayedStarterWeapons.Add(starter);
                                }
                            }
                        }
                    }
                    foreach (var weapon in _playerData.EquipmentInventory.GetAllActive())
                    {
                        if (weapon == null || _idToIndex.ContainsKey(weapon.Id)) continue;
                        _idToIndex[weapon.Id] = _displayedWeapons.Count;
                        _displayedWeapons.Add(weapon);
                    }
                    break;

                case InventoryType.MATERIAL:
                    foreach (var material in _playerData.MaterialInventory.GetAll())
                    {
                        if (material.Key == null || material.Value == 0 || _idToIndex.ContainsKey(material.Key.Id)) continue;
                        _idToIndex[material.Key.Id] = _displayedMaterials.Count;
                        _displayedMaterials.Add(material.Key);
                    }
                    break;

                case InventoryType.RUNE:
                    foreach (var rune in _playerData.RuneInventory.GetAll())
                    {
                        if (rune.Key == null || rune.Value == 0 || _idToIndex.ContainsKey(rune.Key.Id)) continue;
                        _idToIndex[rune.Key.Id] = _displayedRunes.Count;
                        _displayedRunes.Add(rune.Key);
                    }
                    break;
            }

            _view.RefreshGrid(resetScroll: true);
        }

        public void Show()
        {
            Show(BrowseInventoryStrategy.Instance);
        }

        public void Show(IInventoryModeStrategy strategy)
        {
            _currentStrategy = strategy ?? BrowseInventoryStrategy.Instance;
            _view.SetAllowedTabs(_currentStrategy.AllowedTabs);

            InventoryType initialTab = IsTabAllowed(_currentType)
                ? _currentType
                : GetFirstAllowedTab(_currentStrategy.AllowedTabs);
            SwitchTab(initialTab);

            _sessionNavigationService.PushSession(this);
            _view.Show();
        }

        public void Dispose()
        {
            _displayedStarterWeapons.Clear();
            _slotViews.Clear();
            _slotBindVersions.Clear();
            _slotDataIndices.Clear();
            _disposables?.Dispose();
            _disposables?.Clear();
        }

        public bool OnBack()
        {
            _view.Hide();
            return true;
        }
    }
}
