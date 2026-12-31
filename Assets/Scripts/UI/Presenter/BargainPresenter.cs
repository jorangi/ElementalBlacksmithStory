using System;
using System.Collections.Generic;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using UnityEngine;
using VContainer;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 손님과 흥정 중인 상태에서 뜨는 UI 프레젠터
    /// </summary>
    public class BargainPresenter : IDisposable, ISession
    {
        private readonly BargainView _view;
        private readonly BargainWarningPresenter _warningPresenter;
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private readonly MaterialSpriteLoader _materialSpriteLoader;
        private readonly RuneSpriteLoader _runeSpriteLoader;
        private readonly UIBackPanelPresenter _uiBackPanelPresenter;
        private readonly TradingPostService _tradingPostService;
        private readonly BargainSimulatingService _bargainService;
        private readonly PlayerData _playerData;
        private readonly SessionNavigationService _sessionNavigationService;
        private readonly CompositeDisposable _disposables = new();
        private ulong _offeredPrice;
        private ulong _cachedOfferPrice;
        private IShopItem _itemData;
        private CustomerData _customerData;
        private readonly Sprite[] _runeSpriteBuffer = new Sprite[Weapon.MaxRuneSlotCount];
        private int _loadRequestVersion;

        public SessionType SessionType => SessionType.Bargain;
        public bool CanGoBack => true;

        [Inject]
        public BargainPresenter(
            BargainView view,
            BargainWarningPresenter warningPresenter,
            TradingPostService tradingPostService,
            PlayerData playerData,
            UIBackPanelPresenter uiBackPanelPresenter,
            WeaponSpriteLoader weaponSpriteLoader,
            MaterialSpriteLoader materialSpriteLoader,
            RuneSpriteLoader runeSpriteLoader,
            BargainSimulatingService bargainService,
            SessionNavigationService sessionNavigationService
        )
        {
            _sessionNavigationService = sessionNavigationService;
            _tradingPostService = tradingPostService;
            _bargainService = bargainService;
            _playerData = playerData;
            _uiBackPanelPresenter = uiBackPanelPresenter;
            _view = view;
            _warningPresenter = warningPresenter;
            _weaponSpriteLoader = weaponSpriteLoader;
            _materialSpriteLoader = materialSpriteLoader;
            _runeSpriteLoader = runeSpriteLoader;

            _view.OnConfirmButtonAsObservable().Subscribe(this, static (_, self) =>
            {
                if (!self._view._canBargain)
                {
                    self.CloseSession();
                    return;
                }
            }).AddTo(_disposables);
            _view.OnOfferButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (self._customerData != null && self._offeredPrice < self._customerData.CurrentPrice)
                    {
                        self.ShowWarning();
                        return;
                    }
                    self._cachedOfferPrice = self._offeredPrice;

                    string dialogue = self._bargainService.TryBargain(self._itemData, self._customerData, self._offeredPrice, out ulong customerPrice);
                    self._view.SetDialogue(dialogue);
                    if (customerPrice == 0)
                    {
                        //결렬
                        self._view.SetInteract(false);
                    }
                    else if (self._cachedOfferPrice == customerPrice)
                    {
                        self._playerData.TryPeekLatestPrice(self._itemData.ItemId, out ulong latestPrice);
                        self._view.SetRecentPrice(latestPrice);
                        //성사
                        self._view.SetInteract(false);
                    }
                    else
                    {
                        //역제시
                        self._view.SetInteract(true);
                        self.SetOfferedPrice(customerPrice);
                    }
                }).AddTo(_disposables);

            //플레이어가 거래 취소
            _view.OnCancelButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self._bargainService.CancelBargain(self._itemData.Id, self._customerData);
                    self.CloseSession();
                }).AddTo(_disposables);
            _view.OnIncreaseButtonAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(20))
                .Subscribe(this, static (_, self) =>
                {
                    ulong price = self._offeredPrice;
                    ulong step = self.GetPriceStep(price);
                    self.SetOfferedPrice(ulong.MaxValue - price >= step ? price + step : ulong.MaxValue);
                }).AddTo(_disposables);
            _view.OnDecreaseButtonAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(20))
                .Subscribe(this, static (_, self) =>
                {
                    ulong price = self._offeredPrice;
                    ulong step = self.GetPriceStep(price);
                    self.SetOfferedPrice(price > step ? price - step : 0UL);
                }).AddTo(_disposables);
            _view.OnChangedOfferPriceAsObservable()
                .Subscribe(this, static (e, self) =>
                {
                    self.SetOfferedPrice(e);
                }).AddTo(_disposables);
            _warningPresenter.OnAcceptAsObservable
                .Subscribe(this, static (_, self) =>
                {
                    self._bargainService.SettleBargain(self._itemData, self._customerData, self._offeredPrice);
                    self._view.SetInteract(false);
                    self.CloseSession();
                }).AddTo(_disposables);
        }
        /// <summary>
        /// 제시 금액을 바꾸고 금액 색상과 증감 단위를 함께 갱신
        /// </summary>
        private void SetOfferedPrice(ulong price)
        {
            _offeredPrice = price;
            bool isLower = _customerData != null && price < _customerData.CurrentPrice;
            _view.SetOfferPrice(price, isLower, (uint)_itemData.Count);
            _view.SetPriceStep(GetPriceStep(price));
        }
        public async UniTask SetData(IShopItem item, CustomerData customer)
        {
            int requestVersion = ++_loadRequestVersion;
            _itemData = item;
            _customerData = customer;
            _view.SetNPCName(customer.DisplayName);
            _view.HideWeaponBadge();
            Sprite sprite = null;

            try
            {
                switch (item.Category)
                {
                    case ShopItemCategory.Sword:
                    case ShopItemCategory.Bow:
                        sprite = await _weaponSpriteLoader.GetSprite(item.ItemId);
                        break;
                    case ShopItemCategory.Material:
                        sprite = await _materialSpriteLoader.GetSprite(item.ItemId);
                        break;
                    case ShopItemCategory.Rune:
                        sprite = await _runeSpriteLoader.GetSprite(item.ItemId);
                        break;
                    default:
                        break;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Debug.LogWarning($"[BargainPresenter] {e.Message}");
            }
            if (requestVersion != _loadRequestVersion) return;

            uint? displayAmount = item is Weapon || item.Count <= 0 ? (uint?)null : (uint)item.Count;
            _view.SetItem(item.Name, sprite, displayAmount);
            SetOfferedPrice(customer.CurrentPrice);
            _cachedOfferPrice = _offeredPrice;

            string firstOfferDialogue = _bargainService.GetFirstOfferDialogue(item, customer);
            _view.SetDialogue(firstOfferDialogue);
            var (highest, lowest, average) = _playerData.GetPriceHistory(item.ItemId);
            _playerData.TryPeekLatestPrice(item.ItemId, out ulong latestPrice);
            _view.SetRecentPrice(latestPrice);

            if (item is Weapon weapon)
            {
                await SetWeaponBadgeAsync(weapon, requestVersion);
            }
        }
        /// <summary>
        /// 무기의 대표 속성과 룬 칸 표시. 불러오는 동안 다른 손님을 열었으면 결과를 버림
        /// </summary>
        private async UniTask SetWeaponBadgeAsync(Weapon weapon, int requestVersion)
        {
            int activeSlotCount = weapon.ActiveRuneSlotCount;
            var runes = weapon.Runes;
            Array.Clear(_runeSpriteBuffer, 0, _runeSpriteBuffer.Length);

            for (int i = 0; i < activeSlotCount && runes != null && i < runes.Count; i++)
            {
                Rune rune = runes[i];
                if (rune == null || rune.ItemId == 0u) continue;

                Sprite runeSprite = null;
                try
                {
                    runeSprite = await _runeSpriteLoader.GetSprite(rune.ItemId);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[BargainPresenter] {e.Message}");
                }
                if (requestVersion != _loadRequestVersion) return;
                _runeSpriteBuffer[i] = runeSprite;
            }

            SO_WeaponData weaponData = weapon.Data != null ? weapon.Data : weapon.BaseWeaponData;
            ElementType elementType = weaponData != null && weaponData.elementTypes != null && weaponData.elementTypes.Count > 0
                ? weaponData.elementTypes[0]
                : ElementType.None;
            _view.SetWeaponBadge(elementType, _runeSpriteBuffer, activeSlotCount);
        }
        public ulong GetPriceStep(ulong price)
        {
            if (price < 10) return 1;

            int power = (int)Math.Log10(price);
            return (ulong)Math.Pow(10, Math.Max(0, power - 1));
        }
        /// <summary>
        /// 패널을 표시하고 흥정 UI 활성화. 손님 목록에서 이어지므로 목록 세션을 흥정 세션으로 교체
        /// </summary>
        public void Show()
        {
            _sessionNavigationService.ReplaceSession(this);
            _uiBackPanelPresenter.Show();
            _view.Show();
        }
        /// <summary>
        /// 패널을 숨기고 흥정 UI 비활성화
        /// </summary>
        public void Hide()
        {
            if (_warningPresenter.IsShown) _warningPresenter.Hide();
            _uiBackPanelPresenter.Hide();
            _view.Hide();
        }
        /// <summary>
        /// 세션 기록을 되돌리며 창을 닫습니다. 현재 세션이 흥정이 아니면 창만 닫습니다.
        /// </summary>
        private void CloseSession()
        {
            if (_sessionNavigationService.CurrentSessionName.CurrentValue != SessionType
                || !_sessionNavigationService.TryPopSession())
            {
                Hide();
            }
        }
        public bool OnBack()
        {
            Hide();
            return true;
        }
        /// <summary>
        /// 낮은 가격을 제시했을 때 경고창 띄우기
        /// </summary>
        public void ShowWarning()
        {
            if (_customerData == null) return;
            _warningPresenter.Show(_customerData.CurrentPrice, _offeredPrice);
        }
        /// <summary>
        /// 낮은 가격 제시 경고창 닫기
        /// </summary>
        public void HideWarning()
        {
            _warningPresenter.Hide();
        }

        public void Dispose()
        {
            _disposables.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}