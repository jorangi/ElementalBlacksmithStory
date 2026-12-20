using System;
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
    public class InventoryPresenter : IStartable, IDisposable, ISession
    {
        private readonly CompositeDisposable _disposables = new();
        private PlayerData _playerData;
        private readonly InventoryView _view;
        private InventoryType _currentType = InventoryType.EQUIPMENT;
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private readonly MaterialSpriteLoader _materialSpriteLoader;
        private readonly RuneSpriteLoader _runeSpriteLoader;
        private readonly SO_MaterialDatabase _materialDatabase;
        private readonly SO_RuneDatabase _runeDatabase;

        public SessionType SessionType => SessionType.Inventory;

        public bool CanGoBack => true;
        private readonly SessionNavigationService _sessionNavigationService;

        public void Start()
        {
            _currentType = InventoryType.EQUIPMENT;
            _view.SetEquipmentLayout(true);
            _view.IndicatorAnimation(_currentType);
            _view.ClearInventory();
            foreach (var weapon in _playerData.EquipmentInventory.GetAllActive())
            {
                if (weapon == null) continue;
                AddEquipmentCardAsync(weapon).Forget();
            }
        }
        [Inject]
        public InventoryPresenter(
            InventoryView view,
            PlayerData playerData,
            WeaponSpriteLoader weaponSpriteLoader,
            MaterialSpriteLoader materialSpriteLoader,
            RuneSpriteLoader runeSpriteLoader,
            SO_MaterialDatabase materialDatabase,
            SO_RuneDatabase runeDatabase,
            SessionNavigationService sessionNavigationService
        // ConsumableSpriteLoader consumableSpriteLoader

        )
        {
            _view = view;
            _playerData = playerData;
            _weaponSpriteLoader = weaponSpriteLoader;
            _materialSpriteLoader = materialSpriteLoader;
            _runeSpriteLoader = runeSpriteLoader;
            _materialDatabase = materialDatabase;
            _runeDatabase = runeDatabase;
            _sessionNavigationService = sessionNavigationService;

            _view.OnClickItem()
                .Subscribe(this, static (id, self) =>
                {
                    self.ShowItemInfoAsync(id).Forget();
                }).AddTo(_disposables);

            _view.OnClickCloseButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self._sessionNavigationService.TryPopSession();
                    self._view.Hide();
                }).AddTo(_disposables);
            _playerData.MaterialInventory.OnItemCountChangedAsObservable
                .Subscribe(this, static (data, self) =>
                {
                    if (self._currentType != InventoryType.MATERIAL) return;
                    self.UpdateMaterialCardsAsync(data.item, data.count).Forget();
                }).AddTo(_disposables);
            _playerData.EquipmentInventory.OnAddWeapon
                .Subscribe(this, static (weapon, self) =>
                {
                    if (self._currentType != InventoryType.EQUIPMENT) return;
                    self.AddEquipmentCardAsync(weapon).Forget();
                }).AddTo(_disposables);
            _playerData.EquipmentInventory.OnRemoveWeapon
                .Subscribe(this, static (id, self) =>
                {
                    if (self._currentType != InventoryType.EQUIPMENT) return;
                    self.RemoveEquipmentCardAsync(id);
                }).AddTo(_disposables);
            _playerData.RuneInventory.OnItemCountChangedAsObservable
                .Subscribe(this, static (data, self) =>
                {
                    if (self._currentType != InventoryType.RUNE) return;
                    self.UpdateRuneCardsAsync(data.item, data.count).Forget();
                }).AddTo(_disposables);
            _view.OnClickEquipmentTabButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (self._currentType == InventoryType.EQUIPMENT) return;
                    self._currentType = InventoryType.EQUIPMENT;
                    self._view.SetEquipmentLayout(true);
                    self._view.IndicatorAnimation(self._currentType);
                    self._view.ClearInventory();
                    foreach (var weapon in self._playerData.EquipmentInventory.GetAllActive())
                    {
                        if (weapon == null) continue;
                        self.AddEquipmentCardAsync(weapon).Forget();
                    }
                }).AddTo(_disposables);
            _view.OnClickMaterialTabButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (self._currentType == InventoryType.MATERIAL) return;
                    self._currentType = InventoryType.MATERIAL;
                    self._view.SetEquipmentLayout(false);
                    self._view.IndicatorAnimation(self._currentType);
                    self._view.ClearInventory();
                    foreach (var material in self._playerData.MaterialInventory.GetAll())
                    {
                        if (material.Key == null || material.Value == 0) continue;
                        self.UpdateMaterialCardsAsync(material.Key, material.Value).Forget();
                    }
                }).AddTo(_disposables);
            _view.OnClickRuneTabButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (self._currentType == InventoryType.RUNE) return;
                    self._currentType = InventoryType.RUNE;
                    self._view.SetEquipmentLayout(false);
                    self._view.IndicatorAnimation(self._currentType);
                    self._view.ClearInventory();
                    foreach (var rune in self._playerData.RuneInventory.GetAll())
                    {
                        if (rune.Key == null || rune.Value == 0) continue;
                        self.UpdateRuneCardsAsync(rune.Key, rune.Value).Forget();
                    }
                }).AddTo(_disposables);
            // _view.OnClickRuneTabButtonAsObservable()
            //     .Subscribe(this, static (_, self) =>
            //     {
            //         if (self._currentType == InventoryType.RUNE) return;
            //         self._currentType = InventoryType.RUNE;
            //         foreach (var rune in self._playerData.RuneInventory.GetAll())
            //         {
            //             if (rune.Key == null || rune.Value == 0) continue;
            //             self.UpdateRuneCardsAsync(rune.Key, rune.Value).Forget();

            //         }
            //     }).AddTo(_disposables);
        }
        private async UniTask AddEquipmentCardAsync(Weapon weapon)
        {
            if (weapon == null) return;
            var sprite = await _weaponSpriteLoader.GetSprite(weapon.WeaponId);
            if (_currentType != InventoryType.EQUIPMENT) return;
            _view.AddEquipmentCard(weapon.Id, weapon.BaseWeaponData.weaponName, sprite);
        }
        private void RemoveEquipmentCardAsync(uint id) => _view.RemoveCard(id);
        private async UniTask UpdateMaterialCardsAsync(SO_MaterialData item, uint count)
        {
            if (item == null || count == 0) return;
            var sprite = await _materialSpriteLoader.GetSprite(item.Id);
            if (_currentType != InventoryType.MATERIAL) return;
            _view.AddOrUpdateNormal(item.Id, item.materialName, sprite, count);
        }
        private async UniTask UpdateRuneCardsAsync(SO_RuneData item, uint count)
        {
            if (item == null || count == 0) return;
            var sprite = await _runeSpriteLoader.GetSprite(item.Id);
            if (_currentType != InventoryType.RUNE) return;
            _view.AddOrUpdateNormal(item.Id, item.Name, sprite, count);
        }
        private async UniTask ShowItemInfoAsync(uint id)
        {
            var tab = _currentType;
            switch (tab)
            {
                case InventoryType.EQUIPMENT:
                    Weapon targetWeapon = null;
                    foreach (var w in _playerData.EquipmentInventory.GetAllActive())
                    {
                        if (w != null && w.Id == id)
                        {
                            targetWeapon = w;
                            break;
                        }
                    }
                    if (targetWeapon == null || targetWeapon.Data == null) return;
                    var weaponSprite = await _weaponSpriteLoader.GetSprite(targetWeapon.WeaponId);
                    if (_currentType != tab) return;
                    _view.SetCurrentItem(weaponSprite, targetWeapon.Data.weaponName, string.Empty);
                    break;

                case InventoryType.MATERIAL:
                    var mat = _materialDatabase.Get(id);
                    if (mat == null) return;
                    var matSprite = await _materialSpriteLoader.GetSprite(id);
                    if (_currentType != tab) return;
                    _view.SetCurrentItem(matSprite, mat.materialName, mat.description);
                    break;

                case InventoryType.RUNE:
                    var rune = _runeDatabase.Get(id);
                    if (rune == null) return;
                    var runeSprite = await _runeSpriteLoader.GetSprite(id);
                    if (_currentType != tab) return;
                    _view.SetCurrentItem(runeSprite, rune.Name, rune.description);
                    break;
            }
        }
        public void Show()
        {
            _sessionNavigationService.PushSession(this);
            _view.Show();
        }
        public void Dispose()
        {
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