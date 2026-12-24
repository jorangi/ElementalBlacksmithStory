using System;
using System.Threading;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using ElementalBlacksmithStory.Inventory;
using MessagePipe;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class ForgePresenter : IStartable, IDisposable
    {
        private readonly CompositeDisposable _disposables = new();
        private readonly ForgeView _view;
        private readonly SO_WeaponDatabase _weaponDB;
        private readonly EnhancementService _service;
        private readonly ForgeManager _forgeManager;
        private readonly PlayerData _playerData;
        private readonly WeaponCodexGridPresenter _weaponCodexGridPresenter;
        private readonly InventoryPresenter _inventoryPresenter;
        private readonly ItemSelectInventoryStrategy _inventoryStrategy;
        private readonly MaterialInventory _materialInventory;
        private readonly MaterialSpriteLoader _materialSpriteLoader;
        private readonly SettingsService _settingsService;
        private readonly RuneSellWarningPresenter _runeSellWarningPresenter;
        private ForgeMaterialDisplayData[] _materialBuffer = new ForgeMaterialDisplayData[3];
        private CancellationTokenSource _materialLoadCts;

        public ForgePresenter(
            ForgeView view,
            EnhancementService service,
            ForgeManager forgeManager,
            PlayerData playerData,
            SO_WeaponDatabase weaponDB,
            ISubscriber<ChangeWeaponEvent> weaponChangeSubscriber,
            WeaponCodexGridPresenter weaponCodexGridPresenter,
            InventoryPresenter inventoryPresenter,
            MaterialInventory materialInventory,
            MaterialSpriteLoader materialSpriteLoader,
            SettingsService settingsService = null,
            RuneSellWarningPresenter runeSellWarningPresenter = null
        )
        {
            _view = view;
            _service = service;
            _forgeManager = forgeManager;
            _playerData = playerData;
            _weaponDB = weaponDB;
            _weaponCodexGridPresenter = weaponCodexGridPresenter;
            _inventoryPresenter = inventoryPresenter;
            _inventoryStrategy = new ItemSelectInventoryStrategy(
                OnItemSelectedFromInventory,
                InventoryTabMask.All,
                "선택",
                closeOnSelect: true,
                canSelectPredicate: static item => item is Weapon || item is SO_WeaponData,
                showStarterWeapons: true);
            _materialInventory = materialInventory;
            _materialSpriteLoader = materialSpriteLoader;
            _settingsService = settingsService;
            _runeSellWarningPresenter = runeSellWarningPresenter;

            _service.EnhanceInfo.Subscribe(
                this, static (_, self) =>
                {
                    ulong totalCost = self._forgeManager.CurrentWeapon?.TotalCost.CurrentValue ?? 0UL;
                    self.SetEnhanceInfo(self._service.EnhanceInfo.CurrentValue, totalCost);
                }).AddTo(_disposables);

            _forgeManager.CurrentWeaponObservable.Subscribe(
                this, static (weapon, self) =>
                {
                    self._runeSellWarningPresenter?.Hide();
                    self.UpdateQuickSellButtonState(weapon);
                    self.RefreshRequiredMaterialsAsync(weapon).Forget();
                }).AddTo(_disposables);

            _playerData.EquipmentInventory.OnAddWeapon.Subscribe(
                this, static (weapon, self) =>
                {
                    if (ReferenceEquals(weapon, self._forgeManager.CurrentWeapon))
                    {
                        self.UpdateQuickSellButtonState(weapon);
                    }
                }).AddTo(_disposables);

            if (_runeSellWarningPresenter != null)
            {
                _runeSellWarningPresenter.OnConfirmSellAsObservable
                    .Subscribe(this, static (_, self) =>
                    {
                        self._service.QuickSell();
                    }).AddTo(_disposables);
            }

            _materialInventory.OnItemCountChangedAsObservable.Subscribe(
                this, static (changed, self) =>
                {
                    self.OnMaterialCountChanged(changed.item);
                }).AddTo(_disposables);

            weaponChangeSubscriber.Subscribe(e =>
            {
                if (e.Weapon == null) return;
                UpdateQuickSellButtonState(e.Weapon);
                _view.SetQuickSellPriceAsync(_service.GetQuickSellPrice(e.Weapon)).Forget();
            }).AddTo(_disposables);

            _view.OnEnhanceButtonAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Subscribe(this, static (_, self) =>
                {
                    if (self._forgeManager.CurrentWeapon == null) return;
                    Debug.Log($"[ForgePresenter] {self._forgeManager.CurrentWeapon.Id}({self._forgeManager.CurrentWeapon.WeaponId})을 강화시도");
                    EnhanceResult result = self._service.TryEnhance(self._forgeManager.CurrentWeapon);
                    if (result == EnhanceResult.SUCESS)
                    {
                        Debug.Log($"[ForgePresenter] {self._forgeManager.CurrentWeapon.Id}({self._forgeManager.CurrentWeapon.WeaponId})로 강화성공");
                    }
                    else
                    {
                        Debug.LogWarning($"[ForgePresenter] {self._forgeManager.CurrentWeapon.Id}({self._forgeManager.CurrentWeapon.WeaponId})을 강화하지 못함: {result}");
                    }
                }).AddTo(_disposables);
            _view.OnQuickSellButtonAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Subscribe(this, static (_, self) =>
                {
                    self.HandleQuickSellClicked();
                }).AddTo(_disposables);
            _view.OnInventoryButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self._inventoryPresenter.Show(self._inventoryStrategy);
                }).AddTo(_disposables);
            _view.OnRecipeTreeButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self._weaponCodexGridPresenter.Toggle();
                }).AddTo(_disposables);
        }

        private void UpdateQuickSellButtonState(Weapon weapon)
        {
            _view.SetQuickSellInteractable(weapon != null && weapon.IsOwned);
        }

        private void HandleQuickSellClicked()
        {
            Weapon currentWeapon = _forgeManager.CurrentWeapon;
            if (currentWeapon == null || !currentWeapon.IsOwned) return;

            bool shouldWarn = _settingsService == null || _settingsService.IsRuneSellWarningEnabled;
            if (shouldWarn && currentWeapon.HasAnyRune() && _runeSellWarningPresenter != null && _runeSellWarningPresenter.CanShow)
            {
                string weaponName = !string.IsNullOrEmpty(currentWeapon.DisplayName)
                    ? currentWeapon.DisplayName
                    : (currentWeapon.Data != null ? currentWeapon.Data.weaponName : string.Empty);
                _runeSellWarningPresenter.Show(weaponName);
                return;
            }

            _service.QuickSell();
        }

        private void OnItemSelectedFromInventory(IIdentifiable item)
        {
            if (item is Weapon weapon)
            {
                _service.SelectWeapon(weapon);
            }
            else if (item is SO_WeaponData starterWeapon)
            {
                _service.SelectStarterWeapon(starterWeapon.Id);
            }
        }
        public void Start()
        {
            UpdateQuickSellButtonState(_forgeManager.CurrentWeapon);
            _playerData.OnTradePriceChanged
                .Prepend(_forgeManager.CurrentWeapon != null ? _forgeManager.CurrentWeapon.WeaponId : 0u)
                .Subscribe(this, static (itemId, self) =>
                {
                    Weapon currentWeapon = self._forgeManager.CurrentWeapon;
                    if (currentWeapon == null || currentWeapon.WeaponId != itemId) return;
                    self._view.SetQuickSellPriceAsync(self._service.GetQuickSellPrice(currentWeapon)).Forget();
                }).AddTo(_disposables);
        }
        public void SetEnhanceInfo(EnhanceInfoPayload info, ulong accumulatedCost)
        {
            int chancePercent = Mathf.RoundToInt(Mathf.Max(0f, info.Chance) * 100f);
            _view.SetEnhanceChanceText(ZString.Format("{0}%", chancePercent));
            _view.SetEnhanceCostText(CurrencyFormatHelper.FormatGoldWithIcon(info.Cost, CurrencyFormatHelper.COMPACT_COIN_ICON_PREFIX));
            // _view.SetAccumulatedCostText(ZString.Format("누적 소요: {0} G",
            //     CurrencyFormatHelper.FormatKoreanUnit(accumulatedCost)));
        }

        private void OnMaterialCountChanged(SO_MaterialData changedMaterial)
        {
            if (changedMaterial == null) return;
            Weapon currentWeapon = _forgeManager.CurrentWeapon;
            if (currentWeapon == null || currentWeapon.Data == null || currentWeapon.Data.enhanceMaterials == null) return;

            var enhanceMats = currentWeapon.Data.enhanceMaterials;
            for (int i = 0; i < enhanceMats.Count; i++)
            {
                var mat = enhanceMats[i].material;
                if (mat != null && mat.Id == changedMaterial.Id)
                {
                    RefreshRequiredMaterialsAsync(currentWeapon).Forget();
                    return;
                }
            }
        }

        private async UniTaskVoid RefreshRequiredMaterialsAsync(Weapon weapon)
        {
            _materialLoadCts?.Cancel();
            _materialLoadCts?.Dispose();
            _materialLoadCts = new CancellationTokenSource();
            CancellationToken ct = _materialLoadCts.Token;

            if (weapon == null || weapon.Data == null || weapon.Data.enhanceMaterials == null)
            {
                _view.SetMaterials(_materialBuffer, 0);
                return;
            }

            var enhanceMats = weapon.Data.enhanceMaterials;
            int validCount = 0;

            try
            {
                for (int i = 0; i < enhanceMats.Count; i++)
                {
                    var rm = enhanceMats[i];
                    if (rm.material == null || rm.count == 0 || RecipeKeyHelper.IsWeaponId(rm.material.Id))
                    {
                        continue;
                    }

                    if (validCount >= _materialBuffer.Length)
                    {
                        Array.Resize(ref _materialBuffer, validCount + 1);
                    }

                    var matData = rm.material as SO_MaterialData;
                    uint ownedCount = matData != null ? _materialInventory.GetCount(matData) : 0u;
                    Sprite sprite = await _materialSpriteLoader.GetSprite(rm.material.Id, ct);

                    if (ct.IsCancellationRequested) return;

                    bool isFulfilled = ownedCount >= rm.count;
                    _materialBuffer[validCount++] = new ForgeMaterialDisplayData(sprite, ownedCount, rm.count, isFulfilled);
                }

                if (ct.IsCancellationRequested) return;
                _view.SetMaterials(_materialBuffer, validCount);
            }
            catch (OperationCanceledException)
            {
            }
        }

        public void Dispose()
        {
            _materialLoadCts?.Cancel();
            _materialLoadCts?.Dispose();
            _materialLoadCts = null;
            _disposables.Dispose();
            _disposables.Clear();
        }
    }
}