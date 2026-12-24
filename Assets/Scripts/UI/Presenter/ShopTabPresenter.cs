using System;
using System.Collections.Generic;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using MessagePipe;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 상점 구매/판매 탭 전환 제어 Presenter
    /// </summary>
    public class ShopTabPresenter : IStartable, IDisposable
    {
        private readonly ShopTabView _view;
        private readonly ShopCartPresenter _cartPresenter;
        private readonly ShopItemGridPresenter _gridPresenter;
        private readonly IPublisher<PlaySoundEvent> _soundPublisher;
        private readonly IPublisher<StartShopDialogueEvent> _shopDialoguePublisher;
        private readonly Dictionary<string, DialogueValue> _dialogueParams = new(6);
        private readonly Subject<bool> _tabSwitchedSubject = new();
        private readonly CompositeDisposable _disposables = new();

        private SO_ShopData _currentShopData;
        private bool _isSellMode = false;
        public bool IsSellMode => _isSellMode;
        public Observable<bool> OnTabSwitchedAsObservable() => _tabSwitchedSubject.AsObservable();

        [Inject]
        public ShopTabPresenter(
            ShopTabView view,
            ShopCartPresenter cartPresenter,
            ShopItemGridPresenter gridPresenter,
            IPublisher<PlaySoundEvent> soundPublisher,
            IPublisher<StartShopDialogueEvent> shopDialoguePublisher)
        {
            _view = view;
            _cartPresenter = cartPresenter;
            _gridPresenter = gridPresenter;
            _soundPublisher = soundPublisher;
            _shopDialoguePublisher = shopDialoguePublisher;
        }

        public void Start()
        {
            if (_view == null) return;

            // 초기 상태: 구매 탭 활성화 (상점 입장 대사는 MarketPresenter에서 상점 오픈 시 발행)
            _isSellMode = false;
            _view.SetTabVisual(_isSellMode);
            _cartPresenter.SetSellMode(_isSellMode);
            _gridPresenter.SetSellMode(_isSellMode);

            _view.OnClickBuyTabAsObservable()
                .Subscribe(this, static (_, self) => self.SwitchTab(isSellMode: false))
                .AddTo(_disposables);

            _view.OnClickSellTabAsObservable()
                .Subscribe(this, static (_, self) => self.SwitchTab(isSellMode: true))
                .AddTo(_disposables);
        }

        /// <summary>
        /// 현재 열린 상점 데이터를 설정하고 탭을 구매 탭으로 리셋
        /// </summary>
        public void SetShop(SO_ShopData shopData)
        {
            _currentShopData = shopData;
            _isSellMode = false;
            _view?.SetTabVisual(_isSellMode);
            _cartPresenter?.SetShop(shopData);
            _cartPresenter?.SetSellMode(_isSellMode);
            _gridPresenter?.SetSellMode(_isSellMode);
            _tabSwitchedSubject.OnNext(_isSellMode);
        }

        /// <summary>
        /// 탭 전환 처리
        /// </summary>
        public void SwitchTab(bool isSellMode)
        {
            if (_isSellMode == isSellMode) return;

            _isSellMode = isSellMode;
            _view.SetTabVisual(_isSellMode);
            _cartPresenter.SetSellMode(_isSellMode);
            _gridPresenter.SetSellMode(_isSellMode);
            _tabSwitchedSubject.OnNext(_isSellMode);

            // 탭 전환 시 해당 탭(구매/판매)의 첫 입장 대사 발행
            PublishTabDialogue(_isSellMode);
        }

        private void PublishTabDialogue(bool isSellMode)
        {
            if (_currentShopData == null) return;

            uint dialogueId = isSellMode ? _currentShopData.SellDialogueId : _currentShopData.BuyDialogueId;
            if (dialogueId == 0) return;

            _dialogueParams.Clear();
            _dialogueParams["itemCount"] = 0;
            _dialogueParams["_cartItems.Count"] = 0;
            _dialogueParams["totalAmount"] = 0;
            _dialogueParams["totalCost"] = "0 골드";
            _dialogueParams["totalPrice"] = "0 골드";
            _dialogueParams["isSellMode"] = isSellMode;

            _shopDialoguePublisher.Publish(new StartShopDialogueEvent(dialogueId, _dialogueParams));
        }

        public void Dispose()
        {
            _tabSwitchedSubject.Dispose();
            _disposables.Dispose();
        }
    }
}
