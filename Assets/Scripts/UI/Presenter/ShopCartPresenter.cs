using System;
using System.Collections.Generic;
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
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class ShopCartPresenter : IAsyncStartable, IDisposable
    {
        private readonly PlayerData _playerData;
        private readonly ShopCartView _view;
        private readonly SelectShopAmountView _selectShopAmountView;
        private readonly MaterialSpriteLoader _materialSpriteLoader;
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private readonly RuneSpriteLoader _runeSpriteLoader;
        private readonly SO_MaterialDatabase _materialDatabase;
        private readonly IPublisher<PlaySoundEvent> _soundPublisher;
        private readonly ShopService _shopService;
        private readonly MaterialInventory _materialInventory;
        private readonly EquipmentInventory _equipmentInventory;
        private readonly RuneInventory _runeInventory;
        private readonly IPublisher<StartShopDialogueEvent> _shopDialoguePublisher;
        private readonly UIBackPanelPresenter _uIBackPanelPresenter;

        private bool _isSellMode = false;
        public bool IsSellMode => _isSellMode;

        private readonly Dictionary<uint, (ShopCartItemView view, IShopItem item, uint ea)> _cartItems = new();
        private readonly Dictionary<string, DialogueValue> _dialogueParams = new(16);
        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<Unit> _onCartChanged = new();

        private const int CachedItemKeyCount = 16;
        private static readonly string[] ItemNameKeys = CreateItemNameKeys(CachedItemKeyCount);
        private static readonly string[] CartItemNameKeys = CreateCartItemNameKeys(CachedItemKeyCount);

        public Observable<Unit> OnCartChanged => _onCartChanged;
        public bool ContainsCartItem(uint itemId) => _cartItems.ContainsKey(itemId);

        public ulong ExpectedRemainingMoney
        {
            get
            {
                if (_isSellMode)
                {
                    return _playerData.Money.CurrentValue + GetTotalCartCost();
                }
                ulong cartCost = GetTotalCartCost();
                return _playerData.Money.CurrentValue >= cartCost ? _playerData.Money.CurrentValue - cartCost : 0;
            }
        }

        private const uint MAX_AMOUNT = 999;
        private SO_ShopData _shopData;

        private IShopItem _currentModalItem;
        private uint _modalItemId;
        private uint _modalAmount;
        private ulong _modalUnitPrice;
        private int _modalOpenVersion;

        [Inject]
        public ShopCartPresenter(
            PlayerData playerData,
            ShopCartView view,
            UIBackPanelPresenter uIBackPanelPresenter,
            SelectShopAmountView selectShopAmountView,
            MaterialSpriteLoader materialSpriteLoader,
            WeaponSpriteLoader weaponSpriteLoader,
            SO_MaterialDatabase materialDatabase,
            RuneSpriteLoader runeSpriteLoader,
            IPublisher<PlaySoundEvent> soundPublisher,
            ShopService shopService,
            MaterialInventory materialInventory,
            EquipmentInventory equipmentInventory,
            IPublisher<StartShopDialogueEvent> shopDialoguePublisher,
            RuneInventory runeInventory = null
        )
        {
            _playerData = playerData;
            _view = view;
            _selectShopAmountView = selectShopAmountView;
            _materialSpriteLoader = materialSpriteLoader;
            _weaponSpriteLoader = weaponSpriteLoader;
            _runeSpriteLoader = runeSpriteLoader;
            _materialDatabase = materialDatabase;
            _soundPublisher = soundPublisher;
            _shopService = shopService;
            _materialInventory = materialInventory;
            _equipmentInventory = equipmentInventory;
            _runeInventory = runeInventory;
            _shopDialoguePublisher = shopDialoguePublisher;

            BindAmountModal();
            BindCartButtons();
        }

        /// <summary>
        /// 현재 열린 상점 데이터 설정
        /// </summary>
        public void SetShop(SO_ShopData shopData)
        {
            _shopData = shopData;
            ClearCart(isPurchased: false, publishDialogue: false);
        }

        public void SetSellMode(bool isSellMode)
        {
            if (_isSellMode == isSellMode) return;
            _isSellMode = isSellMode;
            _view.SetSellMode(_isSellMode);
            ClearCart(isPurchased: false, publishDialogue: false);
            _onCartChanged.OnNext(Unit.Default);
        }

        public async UniTask StartAsync(CancellationToken ct = default)
        {
            // await SetItem(30001, 1);
            // await SetItem(30001, 1);
            // await SetItem(30002, 3);
            // await SetItem(30004, 5);
            // await SetItem(30004, 5);
            // await SetItem(30004, -3);
            await UniTask.CompletedTask;
        }

        private void BindCartButtons()
        {
            _view.OnClickAcceptAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    if (self._cartItems.Count == 0) return;

                    var purchaseList = new List<(IShopItem item, uint amount)>();
                    foreach (var entry in self._cartItems.Values)
                    {
                        purchaseList.Add((entry.item, entry.ea));
                    }

                    ulong totalCost = self.GetTotalCartCost();
                    bool result = self._isSellMode
                        ? self._shopService.TrySell(purchaseList, totalCost)
                        : self._shopService.TryPurchase(purchaseList, totalCost);

                    if (result)
                    {
                        self._soundPublisher.Publish(new PlaySoundEvent(40107));
                        self.ClearCart(isPurchased: true);
                    }
                })
                .AddTo(_disposables);

            _view.OnClickCancelAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self.ClearCart(isPurchased: false);
                })
                .AddTo(_disposables);

            _view.OnItemLongPressed
                .Subscribe(this, static (itemId, self) =>
                {
                    if (self._cartItems.TryGetValue(itemId, out var entry))
                    {
                        self.RemoveItem(itemId, entry.ea);
                    }
                })
                .AddTo(_disposables);

            _view.OnItemClicked
                .ThrottleFirst(TimeSpan.FromMilliseconds(200))
                .Subscribe(this, static (itemId, self) =>
                {
                    if (self._cartItems.TryGetValue(itemId, out var entry))
                    {
                        self.OpenAmountModal(entry.item);
                    }
                })
                .AddTo(_disposables);
        }

        private void BindAmountModal()
        {
            _playerData.Money.Subscribe(this, static (e, self) =>
            {
                if (self._selectShopAmountView != null && self._selectShopAmountView.IsActivated)
                {
                    self.UpdateModalPriceAndWallet();
                }
                self._onCartChanged.OnNext(Unit.Default);
            }).AddTo(_disposables);

            _selectShopAmountView.OnIncreaseAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(20))
                .Subscribe(this, static (_, self) =>
                {
                    self.AdjustModalAmount(1);
                })
                .AddTo(_disposables);

            _selectShopAmountView.OnDecreaseAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(20))
                .Subscribe(this, static (_, self) =>
                {
                    self.AdjustModalAmount(-1);
                })
                .AddTo(_disposables);

            _selectShopAmountView.OnAddTenAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(20))
                .Subscribe(this, static (_, self) =>
                {
                    self.AdjustModalAmount(10);
                })
                .AddTo(_disposables);

            _selectShopAmountView.OnAddHundredAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(20))
                .Subscribe(this, static (_, self) =>
                {
                    self.AdjustModalAmount(100);
                })
                .AddTo(_disposables);

            _selectShopAmountView.OnMaxAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(20))
                .Subscribe(this, static (_, self) =>
                {
                    self.SetModalAmount(self.GetModalMaxAmount());
                })
                .AddTo(_disposables);

            _selectShopAmountView.OnChangedAmountAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(20))
                .Subscribe(this, static (amount, self) =>
                {
                    self.SetModalAmount(amount);
                })
                .AddTo(_disposables);

            _selectShopAmountView.OnPurchaseAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(200))
                .Subscribe(this, static (_, self) =>
                {
                    if (self._modalAmount == 0 || self._currentModalItem == null) return;

                    uint purchaseItemId = self._modalItemId;
                    uint amount = self._modalAmount;
                    ulong totalPrice = self._modalUnitPrice * (ulong)amount;

                    var singlePurchase = new List<(IShopItem item, uint amount)> { (self._currentModalItem, amount) };
                    bool result = self._isSellMode
                        ? self._shopService.TrySell(singlePurchase, totalPrice)
                        : self._shopService.TryPurchase(singlePurchase, totalPrice);

                    if (result)
                    {
                        self._soundPublisher.Publish(new PlaySoundEvent(40107));
                        if (self._shopData != null && self._shopData.PurchaseDialogueId > 0)
                        {
                            self._shopDialoguePublisher.Publish(new StartShopDialogueEvent(self._shopData.PurchaseDialogueId));
                        }
                        if (self._cartItems.ContainsKey(purchaseItemId))
                        {
                            self.RemoveItem(purchaseItemId, self._cartItems[purchaseItemId].ea);
                        }
                        self._selectShopAmountView.Hide();
                    }
                })
                .AddTo(_disposables);

            _selectShopAmountView.OnSubmitAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(200))
                .Subscribe(this, static (_, self) =>
                {
                    self.OnModalSubmit();
                })
                .AddTo(_disposables);

            _selectShopAmountView.OnCancelAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(200))
                .Subscribe(this, static (_, self) =>
                {
                    self._selectShopAmountView.Hide();
                })
                .AddTo(_disposables);
        }

        private void AdjustModalAmount(int delta)
        {
            if (_currentModalItem is Weapon) return;

            uint maxAmount = GetModalMaxAmount();
            long nextAmount = (long)_modalAmount + delta;
            uint clamped = nextAmount <= 0 ? 0u : (nextAmount >= maxAmount ? maxAmount : (uint)nextAmount);
            ApplyModalAmount(clamped);
        }

        private void SetModalAmount(uint targetAmount)
        {
            if (_currentModalItem is Weapon) return;

            uint maxAmount = GetModalMaxAmount();
            uint clamped = targetAmount > maxAmount ? maxAmount : targetAmount;
            ApplyModalAmount(clamped);
        }

        private void ApplyModalAmount(uint amount)
        {
            _modalAmount = amount;
            _selectShopAmountView.SetAmount(_modalAmount);
            UpdateModalPriceAndWallet();
        }

        private void OnModalSubmit()
        {
            if (_currentModalItem == null)
            {
                _selectShopAmountView.Hide();
                return;
            }

            if (_cartItems.TryGetValue(_modalItemId, out var entry))
            {
                if (_modalAmount == 0)
                {
                    RemoveItem(_modalItemId, entry.ea);
                }
                else
                {
                    _cartItems[_modalItemId] = (entry.view, entry.item, _modalAmount);
                    entry.view.SetEA(_modalAmount);
                    PublishCartDialogue();
                    _onCartChanged.OnNext(Unit.Default);
                }
            }
            else
            {
                if (_modalAmount > 0)
                {
                    AddItem(_currentModalItem, _modalAmount).Forget();
                }
            }

            _selectShopAmountView.Hide();
        }

        private ulong GetItemUnitPrice(uint itemId)
        {
            if (_cartItems.TryGetValue(itemId, out var entry))
            {
                return entry.item.Value;
            }

            var material = _materialDatabase.Get(itemId);
            return material != null ? material.Value : 0;
        }

        private ulong GetCartTotalCostExcept(uint excludeItemId)
        {
            ulong total = 0;
            foreach (var kvp in _cartItems)
            {
                if (kvp.Key == excludeItemId) continue;
                total += kvp.Value.item.Value * (ulong)kvp.Value.ea;
            }
            return total;
        }

        public ulong GetTotalCartCost()
        {
            ulong total = 0;
            foreach (var kvp in _cartItems)
            {
                total += kvp.Value.item.Value * (ulong)kvp.Value.ea;
            }
            return total;
        }

        private uint GetMaxAffordableAmount(uint itemId, ulong unitPrice)
        {
            if (unitPrice == 0) return MAX_AMOUNT;

            ulong otherCost = GetCartTotalCostExcept(itemId);
            if (_playerData.Money.CurrentValue <= otherCost) return 0;

            ulong availableMoney = _playerData.Money.CurrentValue - otherCost;
            ulong maxByMoney = availableMoney / unitPrice;

            return (uint)Math.Min((ulong)MAX_AMOUNT, maxByMoney);
        }

        private uint GetPocketAmount(IShopItem item)
        {
            if (item == null) return 0;
            if (_shopService != null)
            {
                return item.GetOwnedCount(_shopService);
            }
            if (item is MaterialShopItem matItem && matItem.Data != null && _materialInventory != null)
            {
                return _materialInventory.GetCount(matItem.Data);
            }
            if (item is Rune runeItem && runeItem.Data != null && _runeInventory != null)
            {
                return _runeInventory.GetCount(runeItem.Data);
            }
            if (item is Weapon weaponItem && _equipmentInventory != null)
            {
                return (uint)_equipmentInventory.GetCountByWeaponId(weaponItem.WeaponId);
            }
            return 0;
        }

        private uint GetModalMaxAmount()
        {
            if (_currentModalItem == null) return 0;
            if (_currentModalItem is Weapon) return 1;

            if (_isSellMode)
            {
                return GetPocketAmount(_currentModalItem);
            }
            else
            {
                uint maxByMoney = GetMaxAffordableAmount(_modalItemId, _modalUnitPrice);
                int stock = _currentModalItem.Count;
                return stock >= 0 && stock < maxByMoney ? (uint)stock : maxByMoney;
            }
        }

        private void UpdateModalPriceAndWallet()
        {
            ulong currentItemCost = (ulong)_modalAmount * _modalUnitPrice;
            _selectShopAmountView.SetFinalPrice(currentItemCost);

            ulong otherCost = GetCartTotalCostExcept(_modalItemId);
            ulong totalCartCost = otherCost + currentItemCost;
            if (_isSellMode)
            {
                ulong remaining = _playerData.Money.CurrentValue >= totalCartCost ? _playerData.Money.CurrentValue - totalCartCost : 0;
                _selectShopAmountView.SetRemainingWallet(remaining);
            }
            else
            {
                ulong remaining = _playerData.Money.CurrentValue >= totalCartCost ? _playerData.Money.CurrentValue - totalCartCost : 0;
                _selectShopAmountView.SetRemainingWallet(remaining);
            }
        }

        public void OpenAmountModal(IShopItem item)
        {
            if (item == null) return;
            _currentModalItem = item;
            _modalItemId = item.Id;
            int openVersion = ++_modalOpenVersion;

            bool isWeapon = item is Weapon;
            uint currentCartAmount = _cartItems.TryGetValue(item.Id, out var entry) ? entry.ea : 1;
            _modalAmount = isWeapon ? 1 : currentCartAmount;

            bool hasCachedSprite = TryGetCachedItemSprite(item.ItemId, out Sprite sprite);

            string itemName = item.Name;
            _modalUnitPrice = item.Value;

            uint pocketEA = GetPocketAmount(item);
            _selectShopAmountView.SetPocketEA(pocketEA);

            uint maxAffordable = GetModalMaxAmount();
            if (_modalAmount > maxAffordable)
            {
                _modalAmount = maxAffordable;
            }
            if (_isSellMode)
            {
                _selectShopAmountView.SetPurchaseButtonText("판매");
            }
            else
            {
                _selectShopAmountView.SetPurchaseButtonText("구매");
            }

            int stockCount = _isSellMode ? 0 : item.Count;
            _selectShopAmountView.SetData(sprite, itemName, item.Description, _modalUnitPrice, _modalAmount, maxAffordable, stockCount);
            UpdateModalPriceAndWallet();
            _selectShopAmountView.Show();

            if (!hasCachedSprite)
            {
                LoadModalIconAsync(item.ItemId, openVersion).Forget();
            }
        }

        private async UniTaskVoid LoadModalIconAsync(uint spriteId, int openVersion)
        {
            Sprite sprite = await GetItemSpriteAsync(spriteId);
            if (_modalOpenVersion != openVersion || _selectShopAmountView == null || !_selectShopAmountView.IsActivated)
            {
                return;
            }
            _selectShopAmountView.SetIcon(sprite);
        }

        private bool TryGetCachedItemSprite(uint spriteId, out Sprite sprite)
        {
            switch (ItemIdHelper.GetCategory(spriteId))
            {
                case ItemCategory.Weapon:
                    if (_weaponSpriteLoader != null) return _weaponSpriteLoader.TryGetCachedSprite(spriteId, out sprite);
                    sprite = null;
                    return false;
                case ItemCategory.Material:
                    if (_materialSpriteLoader != null) return _materialSpriteLoader.TryGetCachedSprite(spriteId, out sprite);
                    sprite = null;
                    return false;
                case ItemCategory.Rune:
                    if (_runeSpriteLoader != null) return _runeSpriteLoader.TryGetCachedSprite(spriteId, out sprite);
                    sprite = null;
                    return false;
                default:
                    sprite = null;
                    return true;
            }
        }

        public async UniTask SetItem(uint itemId, int ea)
        {
            if (ea >= 0)
            {
                var mat = _materialDatabase.Get(itemId);
                if (mat != null)
                {
                    await AddItem(new MaterialShopItem(mat, ea), (uint)ea);
                }
            }
            else
            {
                RemoveItem(itemId, (uint)(-ea));
            }
        }

        public async UniTask AddItem(IShopItem item, uint ea = 1)
        {
            if (item == null) return;

            if (_isSellMode)
            {
                uint pocketEA = GetPocketAmount(item);

                uint currentCartEA = _cartItems.TryGetValue(item.Id, out var cur) ? cur.ea : 0;
                if (currentCartEA + ea > pocketEA)
                {
                    Debug.LogWarning($"[ShopCartPresenter] 소지 수량({pocketEA}개)을 초과하여 판매 카트에 담을 수 없습니다.");
                    return;
                }
            }
            else if (item.Count >= 0)
            {
                uint currentCartEA = _cartItems.TryGetValue(item.Id, out var cur) ? cur.ea : 0;
                if (currentCartEA >= item.Count)
                {
                    return;
                }
                if (currentCartEA + ea > item.Count)
                {
                    ea = (uint)item.Count - currentCartEA;
                }
            }

            _view.gameObject.SetActive(true);

            if (_cartItems.TryGetValue(item.Id, out var existing))
            {
                if (item is Weapon)
                {
                    Debug.LogWarning($"[ShopCartPresenter] {item.Name}은(는) 이미 장바구니에 담겨 있습니다.");
                    return;
                }

                uint newEA = existing.ea + ea;
                _cartItems[item.Id] = (existing.view, existing.item, newEA);
                existing.view.SetEA(newEA);
                PublishCartDialogue();
                _onCartChanged.OnNext(Unit.Default);
                return;
            }

            Sprite sprite = await GetItemSpriteAsync(item.ItemId);

            var newItem = _view.Rent(item.Id, ea, sprite);
            _cartItems.Add(item.Id, (newItem, item, ea));
            PublishCartDialogue();
            _onCartChanged.OnNext(Unit.Default);
        }

        private async UniTask<Sprite> GetItemSpriteAsync(uint spriteId)
        {
            switch (ItemIdHelper.GetCategory(spriteId))
            {
                case ItemCategory.Weapon:
                    return await _weaponSpriteLoader.GetSprite(spriteId);
                case ItemCategory.Material:
                    return await _materialSpriteLoader.GetSprite(spriteId);
                case ItemCategory.Rune:
                    return _runeSpriteLoader != null ? await _runeSpriteLoader.GetSprite(spriteId) : null;
                default:
                    return null;
            }
        }

        /// <summary>
        /// 카트에서 아이템 제거(개수 만큼 빼기)
        /// </summary>
        public void RemoveItem(uint itemId, uint ea)
        {
            if (_cartItems.TryGetValue(itemId, out var entry))
            {
                if (entry.ea > ea)
                {
                    uint newEA = entry.ea - ea;
                    _cartItems[itemId] = (entry.view, entry.item, newEA);
                    entry.view.SetEA(newEA);
                }
                else
                {
                    var itemView = entry.view;
                    _cartItems.Remove(itemId);
                    _view.Return(itemView);
                }
                PublishCartDialogue();
                _onCartChanged.OnNext(Unit.Default);
            }

            if (_cartItems.Count == 0)
            {
                _view.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 장바구니 비우기
        /// </summary>
        /// <param name="isPurchased">구매 완료로 인한 비움 여부</param>
        /// <param name="publishDialogue">대사 발행 여부</param>
        public void ClearCart(bool isPurchased = false, bool publishDialogue = true)
        {
            foreach (var entry in _cartItems.Values)
            {
                _view.Return(entry.view);
            }
            _cartItems.Clear();

            _view.gameObject.SetActive(false);
            _onCartChanged.OnNext(Unit.Default);

            if (publishDialogue)
            {
                if (isPurchased)
                {
                    if (_shopData != null && _shopData.PurchaseDialogueId > 0)
                    {
                        _shopDialoguePublisher.Publish(new StartShopDialogueEvent(_shopData.PurchaseDialogueId));
                    }
                }
                else
                {
                    PublishCartDialogue();
                }
            }
        }
        /// <summary>
        /// 장바구니 확인 대사
        /// </summary>
        private void PublishCartDialogue()
        {
            if (_shopData == null) return;

            uint dialogueId = _isSellMode ? _shopData.SellDialogueId : _shopData.BuyDialogueId;
            if (dialogueId == 0) return;

            _dialogueParams.Clear();

            uint itemCount = (uint)_cartItems.Count;
            _dialogueParams["itemCount"] = itemCount;
            _dialogueParams["_cartItems.Count"] = itemCount;

            uint totalAmount = 0;
            ulong totalCost = 0;
            int index = 0;

            foreach (var entry in _cartItems.Values)
            {
                totalAmount += entry.ea;
                totalCost += entry.item.Value * (ulong)entry.ea;

                string itemName = entry.item.Name;
                _dialogueParams[GetItemNameKey(index)] = itemName;
                _dialogueParams[GetCartItemNameKey(index)] = itemName;
                index++;
            }

            string formattedCost = ZString.Format("{0} 골드", CurrencyFormatHelper.FormatKoreanUnit(totalCost));
            _dialogueParams["totalAmount"] = totalAmount;
            _dialogueParams["totalCost"] = formattedCost;
            _dialogueParams["totalPrice"] = formattedCost;
            _dialogueParams["isSellMode"] = _isSellMode;

            _shopDialoguePublisher.Publish(new StartShopDialogueEvent(dialogueId, _dialogueParams));
        }

        private static string[] CreateItemNameKeys(int count)
        {
            var keys = new string[count];
            for (int i = 0; i < count; i++)
            {
                keys[i] = ZString.Format("item{0}", i + 1);
            }
            return keys;
        }

        private static string[] CreateCartItemNameKeys(int count)
        {
            var keys = new string[count];
            for (int i = 0; i < count; i++)
            {
                keys[i] = ZString.Format("_cartItems[{0}].item.Name", i);
            }
            return keys;
        }

        private static string GetItemNameKey(int index)
        {
            return (uint)index < (uint)ItemNameKeys.Length
                ? ItemNameKeys[index]
                : ZString.Format("item{0}", index + 1);
        }

        private static string GetCartItemNameKey(int index)
        {
            return (uint)index < (uint)CartItemNameKeys.Length
                ? CartItemNameKeys[index]
                : ZString.Format("_cartItems[{0}].item.Name", index);
        }

        public void Dispose()
        {
            _onCartChanged.Dispose();
            _disposables.Dispose();
        }
    }
}

