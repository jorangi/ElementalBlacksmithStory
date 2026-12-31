using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using MessagePipe;
using ObservableCollections;
using R3;
using Unity.VisualScripting;
using UnityEngine;
using VContainer;

namespace ElementalBlacksmithStory.Core
{
    public class TradingPostService : IDisposable
    {
        public static readonly TimeSpan DefaultAuctionInterval = TimeSpan.FromMinutes(30);

        private readonly CompositeDisposable _disposables = new();
        private readonly PlayerData _playerData;
        private readonly Dictionary<uint, IShopItem> _auctionItems = new();
        private readonly ObservableDictionary<uint, BidContext> _highestBids = new();
        public ObservableDictionary<uint, BidContext> HighestBids => _highestBids;
        private readonly Dictionary<uint, ulong> _playerBids = new();
        private readonly List<uint> _settleBuffer = new(16);
        private readonly IPublisher<AcquireItemEvent> _acquireItemPublisher;
        private readonly Dictionary<ItemCategory, List<IShopItem>> _bargainItems = new();
        private readonly SO_MaterialDatabase _materialDatabase;
        private readonly SO_RuneDatabase _runeDatabase;
        private readonly AuctionSimulatingService _auctionSimulateService;
        private readonly BargainSimulatingService _bargainSimulateService;
        private readonly ForgeManager _forgeManager;
        public Observable<IShopItem> OnBargainItemSettledAsObservable => _bargainSimulateService.OnItemSettledAsObservable;
        public Observable<IShopItem> OnBargainItemWithdrawAsObservable => _bargainSimulateService.OnItemWithdrawAsObservable;
        public readonly List<IShopItem> _settledItemContainer = new();
        private readonly ReactiveProperty<int> _settledItemCount = new(0);
        public ReadOnlyReactiveProperty<int> SettledItemCount => _settledItemCount;

        private TimeSpan _auctionInterval = DefaultAuctionInterval;
        private float _timerScale = 1f;
        private DateTime _nextAuctionEndTime;
        private CancellationTokenSource _auctionTimerCts;
        private readonly Subject<Unit> _onAuctionExpiredSubject = new();
        private readonly Subject<Unit> _onAuctionRefreshedSubject = new();

        public DateTime NextAuctionEndTime => _nextAuctionEndTime;
        public Observable<Unit> OnAuctionExpiredAsObservable => _onAuctionExpiredSubject;
        public Observable<Unit> OnAuctionRefreshedAsObservable => _onAuctionRefreshedSubject;

        public TimeSpan RemainingAuctionTime
        {
            get
            {
                if (_nextAuctionEndTime == default) return TimeSpan.Zero;
                TimeSpan diff = _nextAuctionEndTime - DateTime.UtcNow;
                return diff > TimeSpan.Zero ? diff : TimeSpan.Zero;
            }
        }

        [Inject]
        public TradingPostService(
            PlayerData playerData,
            AuctionSimulatingService auctionSimulateService,
            BargainSimulatingService bargainSimulateService,
            IPublisher<AcquireItemEvent> acquireItemPublisher,
            SO_MaterialDatabase materialDatabase,
            SO_RuneDatabase runeDatabase,
            ForgeManager forgeManager = null,
            ISubscriber<AppResumedEvent> appResumedSubscriber = null
        )
        {
            _playerData = playerData;
            _acquireItemPublisher = acquireItemPublisher;
            _materialDatabase = materialDatabase;
            _runeDatabase = runeDatabase;
            _auctionSimulateService = auctionSimulateService;
            _bargainSimulateService = bargainSimulateService;
            _forgeManager = forgeManager;

            _auctionSimulateService.SetAuctionHandler(
                getCurerentPrice: itemId => _highestBids.TryGetValue(itemId, out var bid) ? bid.Price : 0,
                onBidAction: (itemId, bidContext) => Bid(itemId, bidContext)
            );

            _bargainItems[ItemCategory.Weapon] = new List<IShopItem>();
            _bargainItems[ItemCategory.Material] = new List<IShopItem>();
            _bargainItems[ItemCategory.Rune] = new List<IShopItem>();

            _bargainSimulateService.OnItemSettledAsObservable
                .Subscribe(this, static (item, self) =>
                {
                    self.RemoveBargainItem(item);
                }).AddTo(_disposables);
            _bargainSimulateService.OnItemWithdrawAsObservable
                .Subscribe(this, static (item, self) =>
                {
                    self.RemoveBargainItem(item);
                }).AddTo(_disposables);

            _settledItemCount.AddTo(_disposables);
            _onAuctionExpiredSubject.AddTo(_disposables);
            _onAuctionRefreshedSubject.AddTo(_disposables);

            if (appResumedSubscriber != null)
            {
                appResumedSubscriber.Subscribe(OnAppResumed).AddTo(_disposables);
            }
        }

        private void OnAppResumed(AppResumedEvent e)
        {
            double elapsed = e.ElapsedSeconds;
            if (elapsed <= 0) return;

            if (_nextAuctionEndTime != default)
            {
                DateTime now = DateTime.UtcNow;
                DateTime pausedAt = now - TimeSpan.FromSeconds(elapsed);

                if (now >= _nextAuctionEndTime)
                {
                    double timeUntilExpiry = (_nextAuctionEndTime - pausedAt).TotalSeconds;
                    if (timeUntilExpiry > 0)
                    {
                        _auctionSimulateService.FastForward((float)timeUntilExpiry, resumeSimulation: false);
                    }
                    ExpireCurrentAuction();
                    RestartAuctionTimerLoop();
                }
                else
                {
                    _auctionSimulateService.FastForward((float)elapsed, resumeSimulation: true);
                    RestartAuctionTimerLoop();
                }
            }

            _bargainSimulateService?.FastForward(elapsed);
        }

        /// <summary>
        /// 앱 완전 종료 후 재접속 시 오프라인 경과 시간을 교역소 시스템에 적용합니다.
        /// </summary>
        public void ApplyOfflineProgress(double elapsedSeconds)
        {
            // TODO: 세이브 시스템 도입 후 저장된 경매/흥정 상태를 복원하고 경과 시간 소급 적용
        }

        /// <summary>
        /// 경매 마감 타이머를 시작합니다. 상점 UI가 닫혀 있어도 백그라운드에서 자동 마감 정산됩니다.
        /// </summary>
        public void StartAuctionTimer(TimeSpan? interval = null, float timerScale = 1f)
        {
            _timerScale = timerScale > 0f ? timerScale : 1f;
            _auctionSimulateService.SetTimerScale(_timerScale);
            _bargainSimulateService.SetTimerScale(_timerScale);

            TimeSpan baseInterval = (interval.HasValue && interval.Value > TimeSpan.Zero)
                ? interval.Value
                : DefaultAuctionInterval;
            double scaledSeconds = Math.Max(1.0, baseInterval.TotalSeconds * _timerScale);
            _auctionInterval = TimeSpan.FromSeconds(scaledSeconds);

            _nextAuctionEndTime = DateTime.UtcNow + _auctionInterval;
            RestartAuctionTimerLoop();
        }

        /// <summary>
        /// 새 경매 회차 출품 등록이 끝났음을 UI에 알립니다.
        /// </summary>
        public void NotifyAuctionRefreshed()
        {
            _onAuctionRefreshedSubject.OnNext(Unit.Default);
        }

        /// <summary>
        /// 현재 경매 회차를 정산하고 다음 회차로 넘깁니다.
        /// </summary>
        public void ExpireCurrentAuction()
        {
            ClearAuction();
            _nextAuctionEndTime = DateTime.UtcNow + _auctionInterval;
            _onAuctionExpiredSubject.OnNext(Unit.Default);
        }

        private void RestartAuctionTimerLoop()
        {
            _auctionTimerCts?.Cancel();
            _auctionTimerCts?.Dispose();
            _auctionTimerCts = new CancellationTokenSource();
            RunAuctionTimerLoopAsync(_auctionTimerCts.Token).Forget();
        }

        private async UniTaskVoid RunAuctionTimerLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TimeSpan remaining = RemainingAuctionTime;
                if (remaining > TimeSpan.Zero)
                {
                    bool isCancelled = await UniTask.Delay(remaining, DelayType.Realtime, cancellationToken: ct)
                        .SuppressCancellationThrow();
                    if (isCancelled || ct.IsCancellationRequested) return;
                }

                ExpireCurrentAuction();
            }
        }
        /// <summary>
        /// 경매 아이템을 등록하는 함수
        /// </summary>
        /// <param name="item">등록할 아이템</param>
        /// <param name="bidContext">입찰 컨텍스트</param>
        public void RegisterBidItem(IShopItem item, BidContext bidContext)
        {
            _auctionItems[item.Id] = item;
            _highestBids[item.Id] = bidContext;
            _auctionSimulateService.InitBidSetting(item);
        }
        /// <summary>
        /// 경매에서 아이템을 등록 해제하는 함수
        /// </summary>
        /// <param name="itemId">등록 해제할 아이템 인스턴스 ID</param>
        public void UnregisterBidItem(uint itemId)
        {
            _highestBids.Remove(itemId);
            _auctionItems.Remove(itemId);
            _playerBids.Remove(itemId);
            _auctionSimulateService.RemoveBidders(itemId);
        }
        /// <summary>
        /// 경매 아이템을 모두 경매 종료 처리하는 함수
        /// </summary>
        public void ClearAuction()
        {
            _settleBuffer.Clear();
            foreach (var kvp in _auctionItems)
            {
                _settleBuffer.Add(kvp.Key);
            }

            for (int i = 0; i < _settleBuffer.Count; i++)
            {
                uint id = _settleBuffer[i];
                SettleAuction(id);
                _auctionSimulateService.RemoveBidders(id);
            }
            _settleBuffer.Clear();

            _auctionItems.Clear();
            _highestBids.Clear();
            _playerBids.Clear();
        }
        /// <summary>
        /// 특정 경매 아이템에 플레이어가 이미 예치한 누적 입찰액을 반환
        /// </summary>
        public ulong GetPlayerCommittedBid(uint targetId)
        {
            return _playerBids.TryGetValue(targetId, out ulong committed) ? committed : 0UL;
        }
        /// <summary>
        /// 아이템에 입찰하는 함수
        /// </summary>
        /// <param name="targetId"></param>
        /// <param name="bidContext"></param>
        /// <returns></returns>
        public bool Bid(uint targetId, BidContext bidContext)
        {
            if (_highestBids.TryGetValue(targetId, out var current))
            {
                bool canBid = string.IsNullOrEmpty(current.Bidder)
                    ? bidContext.Price >= current.Price
                    : bidContext.Price > current.Price;
                if (!canBid) return false;
            }
            if (bidContext.Bidder == "player")
            {
                _playerBids.TryGetValue(targetId, out ulong alreadyCommitted);
                if (bidContext.Price <= alreadyCommitted) return false;
                ulong diff = bidContext.Price - alreadyCommitted;
                if (!_playerData.TrySpend(diff))
                {
                    return false;
                }
                _playerBids[targetId] = bidContext.Price;
            }
            _highestBids[targetId] = bidContext;
            return true;
        }
        /// <summary>
        /// 경매 낙찰 함수
        /// </summary>
        /// <param name="targetId"></param>
        public void SettleAuction(uint targetId)
        {
            if (!_highestBids.TryGetValue(targetId, out var highestBid)) return;
            _playerBids.TryGetValue(targetId, out ulong playerSpent);
            if (highestBid.Bidder == "player")
            {
                if (_auctionItems.TryGetValue(targetId, out var item) && item != null)
                {
                    AddSettledItem(item);
                }
                Debug.LogWarning($"[TradingPostService] {targetId} 아이템 낙찰에 성공했습니다. 낙찰액: {playerSpent}");
            }
            else if (playerSpent > 0)
            {
                _playerData.AddMoney(playerSpent);
                Debug.LogWarning($"[TradingPostService] {targetId} 아이템 낙찰에 실패했습니다. 환불액: {playerSpent}, 낙찰자: {highestBid.Bidder}");
            }
        }
        /// <summary>
        /// 거래 아이템 등록하는 함수
        /// </summary>
        /// <param name="items"></param>
        public void RegisterBargainItems(IReadOnlyList<IShopItem> items)
        {
            if (items == null)
            {
                Debug.LogWarning("[TradingPostService] 등록할 아이템이 없습니다.");
                return;
            }
            foreach (var item in items)
            {
                if (item == null)
                {
                    Debug.LogWarning($"[TradingPostService] {item.ItemId} 아이템이 유효하지 않아 등록할 수 없습니다.");
                    continue;
                }
                IShopItem registeredItem = item;
                ItemCategory category = ItemCategory.Unknown;
                switch (item.Category)
                {
                    case ShopItemCategory.Sword:
                    case ShopItemCategory.Bow:
                        category = ItemCategory.Weapon;
                        if (item is Weapon w) _playerData.EquipmentInventory.Remove(w);
                        else _playerData.EquipmentInventory.RemoveById(item.Id);
                        break;
                    case ShopItemCategory.Material:
                        category = ItemCategory.Material;
                        if (item is MaterialShopItem mItem)
                        {
                            _playerData.MaterialInventory.Get(mItem.Data, (uint)item.Count);
                        }
                        else
                        {
                            _playerData.MaterialInventory.Get(_materialDatabase.Get(item.ItemId), (uint)item.Count);
                        }
                        if (item.Id == item.ItemId && item is MaterialShopItem matItem)
                        {
                            registeredItem = new MaterialShopItem(matItem.Data, item.Count, MaterialShopItem.GenerateInstanceId());
                        }
                        break;
                    case ShopItemCategory.Rune:
                        category = ItemCategory.Rune;
                        if (item is Rune rItem)
                        {
                            _playerData.RuneInventory.Get(rItem.Data, (uint)item.Count);
                        }
                        else
                        {
                            _playerData.RuneInventory.Get(_runeDatabase.Get(item.ItemId), (uint)item.Count);
                        }
                        if (item.Id == item.ItemId && item is Rune runeItem)
                        {
                            registeredItem = new Rune(runeItem.Data, item.Count, Rune.GenerateInstanceId());
                        }
                        break;
                    default:
                        Debug.LogWarning($"[TradingPostService] {item.ItemId} ({item.Category}) 아이템이 유효하지 않습니다.");
                        break;
                }
                if (_bargainItems.TryGetValue(category, out var list))
                {
                    list.Add(registeredItem);
                }
                _bargainSimulateService.RegisterItem(registeredItem);
            }
        }

        public IReadOnlyList<CustomerData> GetBargainCustomers(uint itemId)
        {
            return _bargainSimulateService.GetCustomers(itemId);
        }

        public int GetBargainCustomerCount(uint itemId)
        {
            return _bargainSimulateService.GetCustomerCount(itemId);
        }

        public bool RemoveBargainCustomer(uint itemId, CustomerData customer)
        {
            return _bargainSimulateService.RemoveCustomer(itemId, customer);
        }
        public Observable<(uint itemId, CustomerData customer)> OnCustomerArrived => _bargainSimulateService.OnCustomerArrived;
        public Observable<(uint itemId, CustomerData customer)> OnCustomerLeft => _bargainSimulateService.OnCustomerLeft;
        public IReadOnlyList<IShopItem> GetBargainItems(ItemCategory category)
        {
            if (_bargainItems.TryGetValue(category, out var list))
            {
                return list;
            }
            return Array.Empty<IShopItem>();
        }
        private void RemoveBargainItem(IShopItem item)
        {
            ShopItemCategory shopItemCategory = item.Category;
            var itemCategory = shopItemCategory switch
            {
                ShopItemCategory.Sword or ShopItemCategory.Bow => ItemCategory.Weapon,
                ShopItemCategory.Material => ItemCategory.Material,
                ShopItemCategory.Rune => ItemCategory.Rune,
                ShopItemCategory.Consumable => ItemCategory.Unknown,
                _ => ItemCategory.Unknown,
            };
            if (_bargainItems.TryGetValue(itemCategory, out var shopItems))
            {
                for (int i = shopItems.Count - 1; i >= 0; i--)
                {
                    if (shopItems[i].Id == item.Id)
                    {
                        shopItems.RemoveAt(i);
                        return;
                    }
                }
            }
        }
        public void AddSettledItem(IShopItem item)
        {
            _settledItemContainer.Add(item);
            _settledItemCount.OnNext(_settledItemContainer.Count);
        }
        public void RecieveAllItem()
        {
            for (int i = 0; i < _settledItemCount.Value; i++)
            {
                IShopItem item = _settledItemContainer[i];
                if (item is Weapon _weapon)
                {
                    _acquireItemPublisher.Publish(new AcquireItemEvent(
                            weapon: _weapon,
                            sender: "TradingPost",
                            target: "player",
                            reason: "AuctionSettle"
                        ));
                }
                else
                {
                    _acquireItemPublisher.Publish(new AcquireItemEvent(
                        itemId: item.ItemId,
                        amount: (uint)item.Count,
                        sender: "TradingPost",
                        target: "player",
                        reason: "AuctionSettle"
                    ));
                }
            }
            _settledItemContainer.Clear();
            _settledItemCount.OnNext(_settledItemContainer.Count);
        }

        public void Dispose()
        {
            _auctionTimerCts?.Cancel();
            _auctionTimerCts?.Dispose();
            _auctionTimerCts = null;

            _highestBids.Clear();
            _bargainSimulateService?.Clear();
            _disposables.Dispose();
        }
    }
}