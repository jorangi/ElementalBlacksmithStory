using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class CustomerListPresenter : IStartable, IDisposable, ISession
    {
        private readonly CustomerListView _view;
        private readonly BargainSimulatingService _bargainService;
        private readonly TradingPostService _service;
        private readonly UIBackPanelPresenter _uiBackPanelPresenter;
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private readonly MaterialSpriteLoader _materialSpriteLoader;
        private readonly RuneSpriteLoader _runeSpriteLoader;
        private readonly SessionNavigationService _sessionNavigationService;
        private readonly PlayerData _playerData;
        private readonly CompositeDisposable _disposables = new();
        private IShopItem _currentItem;
        private readonly BargainPresenter _bargainPresenter;
        private readonly Sprite[] _runeSpriteBuffer = new Sprite[Weapon.MaxRuneSlotCount];
        private int _loadRequestVersion;

        public SessionType SessionType => SessionType.CustomerList;
        public bool CanGoBack => true;

        [Inject]
        public CustomerListPresenter(
            CustomerListView view,
            UIBackPanelPresenter uiBackPanelPresenter,
            TradingPostService service,
            WeaponSpriteLoader weaponSpriteLoader,
            MaterialSpriteLoader materialSpriteLoader,
            RuneSpriteLoader runeSpriteLoader,
            BargainPresenter bargainPresenter,
            BargainSimulatingService barginService,
            SessionNavigationService sessionNavigationService,
            PlayerData playerData
        )
        {
            _playerData = playerData;
            _view = view;
            _uiBackPanelPresenter = uiBackPanelPresenter;
            _service = service;
            _bargainService = barginService;
            _weaponSpriteLoader = weaponSpriteLoader;
            _materialSpriteLoader = materialSpriteLoader;
            _runeSpriteLoader = runeSpriteLoader;
            _bargainPresenter = bargainPresenter;
            _sessionNavigationService = sessionNavigationService;

            _view.OnCloseButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (self._sessionNavigationService.CurrentSessionName.CurrentValue != self.SessionType
                        || !self._sessionNavigationService.TryPopSession())
                    {
                        self.Hide();
                    }
                })
                .AddTo(_disposables);

            _view.OnWithdrawButtonAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Subscribe(this, static (_, self) =>
                {
                    if (self._currentItem != null)
                    {
                        var itemToWithdraw = self._currentItem;
                        self._currentItem = null;
                        self._bargainService.WithDraw(itemToWithdraw);
                    }
                    if (self._sessionNavigationService.CurrentSessionName.CurrentValue != self.SessionType
                        || !self._sessionNavigationService.TryPopSession())
                    {
                        self.Hide();
                    }
                }).AddTo(_disposables);
            _service.OnCustomerArrived.
                Subscribe(this, static (e, self) =>
                {
                    if (self._currentItem != null && self._currentItem.Id == e.itemId)
                    {
                        self._view.Create(e.customer);
                    }
                }).AddTo(_disposables);

            _service.OnCustomerLeft
                .Subscribe(this, static (e, self) =>
                {
                    if (self._currentItem != null && self._currentItem.Id == e.itemId)
                    {
                        self._view.Remove(e.customer);
                    }
                }).AddTo(_disposables);

            _view.OnItemClicked
                .Subscribe(this, static (e, self) =>
                {
                    self._view.HideImmediately();
                    self._bargainPresenter.SetData(e.Item, e).Forget();
                    self._bargainPresenter.Show();
                }).AddTo(_disposables);
        }
        public async UniTask SetItem(IShopItem item, CancellationToken ct = default)
        {
            if (item == null) return;
            int requestVersion = ++_loadRequestVersion;
            _currentItem = item;
            bool hasRecentPrice = _playerData.TryPeekLatestPrice(item.ItemId, out ulong recentPrice);
            _view.SetRecentPrice(hasRecentPrice, recentPrice);
            Sprite sprite = null;
            if (item is Weapon)
            {
                sprite = await _weaponSpriteLoader.GetSprite(item.ItemId, ct);
            }
            else
            {
                switch (item.Category)
                {
                    case ShopItemCategory.Sword:
                    case ShopItemCategory.Bow:
                        sprite = await _weaponSpriteLoader.GetSprite(item.ItemId, ct);
                        break;
                    case ShopItemCategory.Material:
                        sprite = await _materialSpriteLoader.GetSprite(item.ItemId, ct);
                        break;
                    case ShopItemCategory.Rune:
                        sprite = await _runeSpriteLoader.GetSprite(item.ItemId, ct);
                        break;
                    default:
                        break;
                }
            }
            if (requestVersion != _loadRequestVersion) return;

            if (item is Weapon weapon)
            {
                var runeResult = await LoadWeaponRunesAsync(weapon, requestVersion, ct);
                if (!runeResult.valid || requestVersion != _loadRequestVersion) return;

                _runeSpriteBuffer[0] = runeResult.r0;
                _runeSpriteBuffer[1] = runeResult.r1;
                _runeSpriteBuffer[2] = runeResult.r2;

                SO_WeaponData weaponData = weapon.Data != null ? weapon.Data : weapon.BaseWeaponData;
                ElementType primaryElement = GetPrimaryElement(weaponData);
                _view.SetItem(
                    item.Name,
                    sprite,
                    (uint)item.Count,
                    isEquipment: true,
                    elementType: primaryElement,
                    runeImages: _runeSpriteBuffer,
                    runeSlotCount: runeResult.activeSlotCount);
            }
            else
            {
                _view.SetItem(item.Name, sprite, (uint)item.Count, isEquipment: false);
            }
        }

        private async UniTask<(bool valid, Sprite r0, Sprite r1, Sprite r2, int activeSlotCount)> LoadWeaponRunesAsync(
            Weapon weapon,
            int requestVersion,
            CancellationToken ct = default)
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

                    Sprite runeSprite = await _runeSpriteLoader.GetSprite(rune.ItemId, ct);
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
            RefreshList();
            _uiBackPanelPresenter.Show();
            _view.Show().Forget();
        }
        public void Hide()
        {
            _uiBackPanelPresenter.Hide();
            _view.Hide().Forget();
        }
        public bool OnBack()
        {
            Hide();
            return true;
        }
        public void RefreshList()
        {
            _view.Clear();
            if (_currentItem == null || _service == null) return;

            var customers = _service.GetBargainCustomers(_currentItem.Id);
            _view.ShowNoListAlert(customers.Count == 0);
            for (int i = 0; i < customers.Count; i++)
            {
                _view.Create(customers[i]);
            }
        }
        public void RemoveCustomer(CustomerData customer)
        {
            if (_currentItem == null || customer == null || _service == null) return;
            _service.RemoveBargainCustomer(_currentItem.Id, customer);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            GC.SuppressFinalize(this);
        }

        public void Start()
        {
            _view.EnsurePool();
        }
    }
}