using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using ElementalBlacksmithStory.UI.Strategy;
using MessagePipe;
using R3;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 상점가 진입 버튼 및 상점 세션 라이프사이클 제어 Presenter
    /// </summary>
    public class MarketPresenter : IStartable, IDisposable, ISession
    {
        private readonly MarketView _view;
        private readonly ShopCategoriesPresenter _categoriesPresenter;
        private readonly ShopItemGridPresenter _itemGridPresenter;
        private readonly ShopKeeperPresenter _shopKeeperPresenter;
        private readonly ShopTabPresenter _tabPresenter;
        private readonly SessionNavigationService _sessionNavigationService;
        private readonly CompositeDisposable _disposable = new();
        private readonly IPublisher<StartShopDialogueEvent> _shopDialoguePublisher;
        private readonly Dictionary<string, DialogueValue> _dialogueParams = new(6);
        private MarketType _currentMarketType;
        private bool _isShopOpen;

        public SessionType SessionType => _currentMarketType switch
        {
            MarketType.GENERAL => SessionType.GeneralShop,
            MarketType.WEAPON => SessionType.EquipmentShop,
            MarketType.TRADINGPOST => SessionType.TradingPost,
            _ => SessionType.Market
        };

        public bool CanGoBack => true;

        private readonly StandardShopModeStrategy _standardShopStrategy;
        private readonly BidModeStrategy _bidStrategy;
        private readonly BargainModeStrategy _bargainStrategy;

        private readonly ShopService _shopService;

        [Inject]
        public MarketPresenter(
            MarketView marketView,
            ShopCategoriesPresenter categoriesPresenter,
            ShopItemGridPresenter itemGridPresenter,
            ShopKeeperPresenter shopKeeperPresenter,
            ShopTabPresenter tabPresenter,
            IPublisher<StartShopDialogueEvent> shopDialoguePublisher,
            StandardShopModeStrategy standardShopStrategy,
            BidModeStrategy bidStrategy,
            BargainModeStrategy bargainStrategy,
            ShopService shopService,
            SessionNavigationService sessionNavigationService
            )
        {
            _view = marketView;
            _categoriesPresenter = categoriesPresenter;
            _itemGridPresenter = itemGridPresenter;
            _shopKeeperPresenter = shopKeeperPresenter;
            _tabPresenter = tabPresenter;
            _shopDialoguePublisher = shopDialoguePublisher;

            _standardShopStrategy = standardShopStrategy;
            _bidStrategy = bidStrategy;
            _bargainStrategy = bargainStrategy;
            _shopService = shopService;
            _sessionNavigationService = sessionNavigationService;


            _tabPresenter.OnTabSwitchedAsObservable()
                .Subscribe(this, static (isSellMode, self) => self.UpdateShopModeStrategy(isSellMode))
                .AddTo(_disposable);

            _view.OnGeneralShopBtnClickAsObservable
                .Subscribe(this, static (_, self) => self.OpenShop(MarketType.GENERAL))
                .AddTo(_disposable);

            _view.OnEquipmentShopBtnClickAsObservable
                .Subscribe(this, static (_, self) => self.OpenShop(MarketType.WEAPON))
                .AddTo(_disposable);

            _view.OnTradingPostBtnClickAsObservable
                .Subscribe(this, static (_, self) => self.OpenShop(MarketType.TRADINGPOST))
                .AddTo(_disposable);

            // _view.OnCloseBtnClickAsObservable
            //     .Subscribe(this, static (_, self) =>
            //     {
            //         if (self._sessionNavigationService == null || !self._sessionNavigationService.TryPopSession())
            //         {
            //             self.CloseShop();
            //         }
            //     })
            //     .AddTo(_disposable);
        }

        public void Start()
        {
            InitializeShop(MarketType.GENERAL);
            InitializeShop(MarketType.WEAPON);
            _bidStrategy.Initialize(_view.GetShopData(MarketType.TRADINGPOST));
        }
        private void InitializeShop(MarketType type)
        {
            var shopData = _view.GetShopData(type);
            if (shopData != null)
            {
                _shopService.InitializeShop(shopData);
            }
        }

        /// <summary>
        /// 특정 상점 타입에 맞는 데이터로 세션을 열고 UI를 초기화
        /// </summary>
        private void OpenShop(MarketType type)
        {
            _currentMarketType = type;
            if (!_isShopOpen)
            {
                _isShopOpen = true;
                _sessionNavigationService?.PushSession(this);
            }
            var shopData = _view.GetShopData(type);

            if (type != MarketType.TRADINGPOST && shopData != null)
            {
                _standardShopStrategy.SetShopData(shopData);
            }
            _itemGridPresenter.OpenShop();
            _shopKeeperPresenter.ClearView();
            _view.ShowShop();



            if (shopData != null)
            {
                if (shopData.NpcId > 0)
                {
                    _shopKeeperPresenter.SetNPCAsync(shopData.NpcId).Forget();
                }

                _categoriesPresenter.SetCategories(shopData.Categories);
                _tabPresenter.SetShop(shopData);

                if (shopData.BuyDialogueId > 0)
                {
                    _dialogueParams.Clear();
                    _dialogueParams["itemCount"] = 0;
                    _dialogueParams["_cartItems.Count"] = 0;
                    _dialogueParams["totalAmount"] = 0;
                    _dialogueParams["totalCost"] = "0 골드";
                    _dialogueParams["totalPrice"] = "0 골드";
                    _dialogueParams["isSellMode"] = false;
                    _shopDialoguePublisher.Publish(new StartShopDialogueEvent(shopData.BuyDialogueId, _dialogueParams));
                }
            }
            UpdateShopModeStrategy(false);
        }

        private void UpdateShopModeStrategy(bool isSellMode)
        {
            if (_currentMarketType == MarketType.TRADINGPOST)
            {
                if (isSellMode && _bargainStrategy != null)
                {
                    _itemGridPresenter.SetInteractionStrategy(_bargainStrategy);
                }
                else
                {
                    _itemGridPresenter.SetInteractionStrategy(_bidStrategy);
                }
            }
            else
            {
                _itemGridPresenter.SetInteractionStrategy(_standardShopStrategy);
            }
        }

        public bool OnBack()
        {
            CloseShop();
            return true;
        }

        private void CloseShop()
        {
            if (!_isShopOpen) return;
            _isShopOpen = false;
            _shopKeeperPresenter.ClearView();
            _itemGridPresenter.HideShop();
            _view.HideShop();
        }

        public void Dispose()
        {
            _disposable.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}