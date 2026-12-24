using System.Collections.Generic;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class ShopCartView : MonoBehaviour
    {
        [SerializeField] private GameObject _container;
        [SerializeField] private GameObject _cartItemPrefab;
        [SerializeField] private Button _acceptButton;
        [SerializeField] private TextMeshProUGUI _acceptButtonText;
        [SerializeField] private Button _cancelButton;
        [SerializeField] private RectTransform amountModal;

        private readonly Stack<ShopCartItemView> _itemPool = new();
        private readonly Subject<uint> _onItemClicked = new();
        private readonly Subject<uint> _onItemLongPressed = new();
        private readonly CompositeDisposable _disposables = new();
        private bool _isDisposed;

        public Observable<uint> OnItemClicked => _onItemClicked;
        public Observable<uint> OnItemLongPressed => _onItemLongPressed;

        public void SetSellMode(bool isSellMode)
        {
            if (_acceptButtonText == null && _acceptButton != null)
            {
                _acceptButtonText = _acceptButton.GetComponentInChildren<TextMeshProUGUI>();
            }

            if (_acceptButtonText != null)
            {
                _acceptButtonText.SetText(isSellMode ? "판매" : "구매");
            }
        }

        public ShopCartItemView Rent(uint itemId, uint ea, Sprite sprite)
        {
            ShopCartItemView view;
            if (_itemPool.Count > 0)
            {
                view = _itemPool.Pop();
            }
            else
            {
                GameObject item = Instantiate(_cartItemPrefab, _container.transform);
                item.TryGetComponent<ShopCartItemView>(out view);

                view.OnClickAsObservable()
                    .Subscribe((this, view), static (_, state) =>
                    {
                        if (state.view.IsBound)
                        {
                            state.Item1._onItemClicked.OnNext(state.view.ItemId);
                        }
                    })
                    .AddTo(_disposables);

                view.OnLongPressAsObservable()
                    .Subscribe((this, view), static (_, state) =>
                    {
                        if (state.view.IsBound)
                        {
                            state.Item1._onItemLongPressed.OnNext(state.view.ItemId);
                        }
                    })
                    .AddTo(_disposables);
            }

            view.Bind(itemId, ea, sprite);
            view.transform.SetAsLastSibling();
            view.gameObject.SetActive(true);
            return view;
        }

        public void Return(ShopCartItemView view)
        {
            if (view == null) return;
            view.ResetForPool();
            view.gameObject.SetActive(false);
            _itemPool.Push(view);
        }

        public void ShowModal()
        {
            amountModal.gameObject.SetActive(true);
        }

        public Observable<Unit> OnClickAcceptAsObservable()
        {
            if (_acceptButton == null)
            {
                return Observable.Empty<Unit>();
            }
            return _acceptButton.OnClickAsObservable();
        }

        public Observable<Unit> OnClickCancelAsObservable()
        {
            if (_cancelButton == null)
            {
                return Observable.Empty<Unit>();
            }
            return _cancelButton.OnClickAsObservable();
        }

        private void OnDestroy()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            _disposables.Dispose();
            _onItemClicked.Dispose();
            _onItemLongPressed.Dispose();
        }
    }
}