using System;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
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
        private readonly WeaponCodexPresenter _weaponCodexPresenter;
        private readonly InventoryPresenter _inventoryPresenter;

        public ForgePresenter(
            ForgeView view,
            EnhancementService service,
            ForgeManager forgeManager,
            PlayerData playerData,
            SO_WeaponDatabase weaponDB,
            ISubscriber<ChangeWeaponEvent> weaponChangeSubscriber,
            WeaponCodexPresenter weaponCodexPresenter,
            InventoryPresenter inventoryPresenter
        )
        {
            _view = view;
            _service = service;
            _forgeManager = forgeManager;
            _playerData = playerData;
            _weaponDB = weaponDB;
            _weaponCodexPresenter = weaponCodexPresenter;
            _inventoryPresenter = inventoryPresenter;

            _service.EnhanceInfo.Subscribe(
                this, static (_, self) =>
                {
                    ulong totalCost = self._forgeManager.CurrentWeapon?.TotalCost.CurrentValue ?? 0UL;
                    self.SetEnhanceInfo(self._service.EnhanceInfo.CurrentValue, totalCost);
                }).AddTo(_disposables);

            weaponChangeSubscriber.Subscribe(e =>
            {
                if (e.Weapon == null) return;
                ulong price = _playerData.TryPeekLatestPrice(e.WeaponId, out var latestPrice)
                    ? latestPrice
                    : e.Weapon.BasePrice;
                _view.SetQuickSellPriceAsync(price).Forget();
            }).AddTo(_disposables);

            _view.OnEnhanceButtonAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Subscribe(this, static (_, self) =>
                {
                    if (self._forgeManager.CurrentWeapon == null) return;
                    Debug.Log($"[ForgePresenter] {self._forgeManager.CurrentWeapon.Id}({self._forgeManager.CurrentWeapon.WeaponId})을 강화시도");
                    EnhanceResult result = self._service.TryEnhance(self._forgeManager.CurrentWeapon, null);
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
                    self._service.Sell();
                }).AddTo(_disposables);
            _view.OnInventoryButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self._inventoryPresenter.Show();
                }).AddTo(_disposables);
            _view.OnRecipeTreeButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self._weaponCodexPresenter.Toggle();
                }).AddTo(_disposables);
        }
        public void Start()
        {
            _playerData.OnTradePriceChanged
                .Prepend(_forgeManager.CurrentWeapon != null ? _forgeManager.CurrentWeapon.WeaponId : 0u)
                .Subscribe(this, static (itemId, self) =>
                {
                    if (self._forgeManager.CurrentWeapon == null || self._forgeManager.CurrentWeapon.WeaponId != itemId) return;
                    ulong price = self._playerData.TryPeekLatestPrice(itemId, out var latestPrice) ?
                        latestPrice :
                        self._forgeManager.CurrentWeapon.BasePrice;
                    self._view.SetQuickSellPriceAsync(price).Forget();
                }).AddTo(_disposables);
        }
        public void SetEnhanceInfo(EnhanceInfoPayload info, ulong accumulatedCost)
        {
            _view.SetEnhanceChanceText(info.Chance == -1 ? "??%" : ZString.Format("{0}%", info.Chance * 100));
            _view.SetEnhanceCostText(ZString.Format("<voffset=0.2em><size=40%><sprite name=\"CoinSack\"></size></voffset>{0} G<br><size=60%>누적 소요: {1} G</size>",
                CurrencyFormatHelper.FormatKoreanUnit(info.Cost),
                CurrencyFormatHelper.FormatKoreanUnit(accumulatedCost)));
        }
        public void Dispose()
        {
            _disposables.Dispose();
            _disposables.Clear();
        }
    }
}