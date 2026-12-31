using Cysharp.Text;
using ElementalBlacksmithStory.Data;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class ShopItemGridView : MonoBehaviour
    {
        [SerializeField] private Transform _gridContainer;
        [SerializeField] private GameObject _registerBargainItemPrefab;
        [SerializeField] private GameObject _recieveBargainItemPrefab;
        [SerializeField] private VirtualizedScrollView _shopScrollView;
        [SerializeField] private VirtualizedScrollView _bargainScrollView;
        [SerializeField] private SO_ElementIconDatabase _elementIconDatabase;
        [SerializeField] private Button _refreshButton;
        [SerializeField] private TextMeshProUGUI _refreshTimer;

        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<Unit> _onRegisterCardClickedSubject = new();

        private GameObject _registerItemCardInstance;
        private RectTransform _registerItemCardRect;
        private bool _isBargain;
        private bool _isRegisterCardVisible;
        private bool _isDisposed;

        public Observable<Unit> OnRegisterCardClicked => _onRegisterCardClickedSubject.AsObservable();

        private VirtualizedScrollView ActiveScrollView => _isBargain ? _bargainScrollView : _shopScrollView;

        public void SetBargainMode(bool isBargain, IVirtualScrollAdapter adapter)
        {
            _isBargain = isBargain;

            VirtualizedScrollView active = ActiveScrollView;
            VirtualizedScrollView inactive = isBargain ? _shopScrollView : _bargainScrollView;
            if (inactive != null && inactive != active)
            {
                inactive.Deactivate();
            }

            if (active != null && adapter != null)
            {
                active.Initialize(adapter);
            }
        }

        public void Refresh(bool resetScroll = false, int trailingIndex = 0)
        {
            if (ActiveScrollView != null)
                ActiveScrollView.Refresh(resetScroll);
            if (_isRegisterCardVisible)
            {
                PositionRegisterCard(trailingIndex);
            }
        }

        public void RefreshItem(int dataIndex)
        {
            if (ActiveScrollView != null)
                ActiveScrollView.RefreshItem(dataIndex);
        }

        public void NotifyItemAppended(int trailingIndex = 0)
        {
            if (ActiveScrollView != null)
                ActiveScrollView.NotifyItemAppended();
            if (_isRegisterCardVisible)
            {
                PositionRegisterCard(trailingIndex);
            }
        }

        public void ShowRegisterCard(int trailingIndex)
        {
            if (_gridContainer == null || _registerBargainItemPrefab == null) return;

            if (_registerItemCardInstance == null)
            {
                _registerItemCardInstance = Instantiate(_registerBargainItemPrefab, _gridContainer);
                _registerItemCardInstance.name = "RegisterBargainItemCard";
                _registerItemCardRect = (RectTransform)_registerItemCardInstance.transform;

                if (_registerItemCardInstance.TryGetComponent<ShopItemView>(out var registerView))
                {
                    registerView.OnClickAsObservable()
                        .Subscribe(this, static (_, self) =>
                        {
                            self._onRegisterCardClickedSubject.OnNext(Unit.Default);
                        })
                        .AddTo(_disposables);
                }
            }

            _isRegisterCardVisible = true;
            _registerItemCardInstance.SetActive(true);

            VirtualizedScrollView active = ActiveScrollView;
            if (active != null)
            {
                active.SetTrailingExtraCount(1);
                PositionRegisterCard(trailingIndex);
            }
        }

        public void HideRegisterCard()
        {
            _isRegisterCardVisible = false;
            if (_registerItemCardInstance != null)
            {
                _registerItemCardInstance.SetActive(false);
            }
            ActiveScrollView?.SetTrailingExtraCount(0);
        }

        public void Clear()
        {
            _isRegisterCardVisible = false;
            if (_registerItemCardInstance != null)
            {
                _registerItemCardInstance.SetActive(false);
            }

            if (_shopScrollView != null)
                _shopScrollView.Clear();
            if (_bargainScrollView != null)
                _bargainScrollView.Clear();
        }

        public Sprite ResolveElementIcon(ElementType elementType)
        {
            return _elementIconDatabase != null ? _elementIconDatabase.GetIcon(elementType) : null;
        }

        private void PositionRegisterCard(int trailingIndex)
        {
            if (_registerItemCardRect == null || ActiveScrollView == null) return;
            ActiveScrollView.PositionExternalItem(_registerItemCardRect, trailingIndex);
        }

        public Observable<Unit> OnRefreshButtonAsObservable()
        {
            if (_refreshButton == null)
            {
                return Observable.Empty<Unit>();
            }
            return _refreshButton.OnClickAsObservable();
        }

        public void ShowRefreshButton()
        {
            if (_refreshButton != null) _refreshButton.gameObject.SetActive(true);
        }

        public void HideRefreshButton()
        {
            if (_refreshButton != null) _refreshButton.gameObject.SetActive(false);
        }

        public void SetRefreshButtonInteractable(bool interactable)
        {
            if (_refreshButton != null) _refreshButton.interactable = interactable;
        }

        public void ShowRefreshTimer()
        {
            if (_refreshTimer != null) _refreshTimer.gameObject.SetActive(true);
        }

        public void HideRefreshTimer()
        {
            if (_refreshTimer != null) _refreshTimer.gameObject.SetActive(false);
        }

        public void SetRefreshTimer(int min, int sec, string prefix = "재입고")
        {
            if (_refreshTimer == null) return;
            _refreshTimer.SetTextFormat("{0} ({1:00}:{2:00})", prefix, min, sec);
        }

        private void OnDestroy()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            _disposables.Dispose();
            _onRegisterCardClickedSubject.Dispose();
        }
    }
}
