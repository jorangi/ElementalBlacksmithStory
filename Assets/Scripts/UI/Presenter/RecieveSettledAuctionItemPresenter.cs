using System;
using System.Collections.Generic;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using MessagePipe;
using R3;
using VContainer;

namespace ElementalBlacksmithStory.UI
{
    public class RecieveSettledAuctionItemPresenter : IDisposable
    {
        private readonly RecieveSettledAuctionItemView _view;
        private readonly TradingPostService _service;
        private readonly CompositeDisposable _disposables = new();
        private bool _isAuctionTabActive;

        [Inject]
        public RecieveSettledAuctionItemPresenter(
            RecieveSettledAuctionItemView view,
            TradingPostService service
        )
        {
            _view = view;
            _service = service;

            _service.SettledItemCount
                .Subscribe(this, static (count, self) =>
                {
                    self._view.SetItemCount(count);
                    self.RefreshVisibility(count);
                }).AddTo(_disposables);

            _view.OnButtonClickAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self._service.RecieveAllItem();
                }).AddTo(_disposables);
        }

        public void SetAuctionTabActive(bool isActive)
        {
            _isAuctionTabActive = isActive;
            RefreshVisibility(_service.SettledItemCount.CurrentValue);
        }

        private void RefreshVisibility(int count)
        {
            if (_isAuctionTabActive && count > 0) _view.Show();
            else _view.Hide();
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}