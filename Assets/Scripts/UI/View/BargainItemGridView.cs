using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class BargainItemGridView : MonoBehaviour
    {
        [Serializable]
        private struct CategoryTab
        {
            public ItemCategory Category;
            public Button Button;
            public TextMeshProUGUI Label;
        }
        [SerializeField] private RectTransform _auctionUI;
        [SerializeField] private RectTransform _rect;
        [SerializeField] private RectTransform _registerUI;
        [SerializeField] private VirtualizedGridScrollView _scrollView;
        [SerializeField] private SO_ElementIconDatabase _elementIconDatabase;
        [SerializeField] private CategoryTab[] _tabs;
        [SerializeField] private Button _cancelButton;
        [SerializeField] private Button _registerButton;
        [SerializeField] private Color _defaultTabColor;
        [SerializeField] private Color _selectedTabColor;
        [SerializeField] private RectTransform _indicator;
        [SerializeField] private GameObject _equipmentShopKeeper;

        private readonly Subject<ItemCategory> _onCategory = new();
        public Observable<ItemCategory> OnCategoryAsObservable => _onCategory;
        private CancellationTokenSource _cts = new();
        private MotionHandle _motionHandle = new();
        private MotionHandle _indicatorMotionHandle = new();
        private const float ANIM_DURATION = 0.2f;
        private int _cachedIndex = -1;

        private void Awake()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                var tab = _tabs[i];
                if (tab.Button == null) continue;
                tab.Button.OnClickAsObservable().Subscribe(
                    (this, tab.Category), static (_, state) => state.Item1._onCategory.OnNext(state.Category)
                ).AddTo(this);
            }
        }
        public void SetSelectedTab(ItemCategory category)
        {
            if (_tabs == null) return;

            int index = -1;
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i].Category == category)
                {
                    index = i;
                    break;
                }
            }

            if (index < 0 || index == _cachedIndex) return;

            if (_cachedIndex >= 0 && _cachedIndex < _tabs.Length && _tabs[_cachedIndex].Label != null)
            {
                _tabs[_cachedIndex].Label.color = _defaultTabColor;
                _tabs[_cachedIndex].Label.fontStyle = FontStyles.Normal;
            }

            if (_tabs[index].Label != null)
            {
                _tabs[index].Label.color = _selectedTabColor;
                _tabs[index].Label.fontStyle = FontStyles.Bold;
            }

            _cachedIndex = index;

            if (_tabs[index].Button == null || _indicator == null) return;
            RectTransform targetRect = _tabs[index].Button.transform as RectTransform;
            if (targetRect == null) return;

            float targetX = targetRect.localPosition.x + targetRect.rect.center.x;
            Vector3 to = new(targetX, _indicator.localPosition.y, _indicator.localPosition.z);
            MoveIndicator(to);
        }
        public Observable<Unit> OnRegisterButtonAsObservable()
        {
            if (_registerButton == null)
            {
                Debug.LogWarning("[BargainItemGridView] Register Button이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _registerButton.OnClickAsObservable();
        }
        public Observable<Unit> OnCancelButtonAsObservable()
        {
            if (_cancelButton == null)
            {
                Debug.LogWarning("[BargainItemGridView] Cancel Button이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _cancelButton.OnClickAsObservable();
        }
        public void InitializeGrid(IVirtualScrollAdapter adapter)
        {
            if (_scrollView == null)
            {
                Debug.LogError("[BargainItemGridView] _scrollView가 없습니다.");
                return;
            }
            _scrollView.Initialize(adapter);
        }

        public void RefreshGrid(bool resetScroll = false)
        {
            if (_scrollView != null)
                _scrollView.Refresh(resetScroll);
        }

        public void RefreshGridItem(int dataIndex)
        {
            if (_scrollView != null)
                _scrollView.RefreshItem(dataIndex);
        }

        public Sprite ResolveElementIcon(ElementType elementType)
        {
            return _elementIconDatabase != null ? _elementIconDatabase.GetIcon(elementType) : null;
        }
        public void Show()
        {
            _equipmentShopKeeper.SetActive(false);
            _auctionUI.gameObject.SetActive(true);
            _rect.gameObject.SetActive(true);
            _registerUI.gameObject.SetActive(true);
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            _motionHandle = LMotion.Create(Vector3.zero, Vector3.one, ANIM_DURATION)
                                .WithEase(Ease.InOutBack)
                                .BindToLocalScale(_rect)
                                .AddTo(gameObject);
        }
        public void Hide()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            _motionHandle = LMotion.Create(Vector3.one, Vector3.zero, ANIM_DURATION)
                                .WithOnComplete(() =>
                                {
                                    _rect.gameObject.SetActive(false);
                                    _registerUI.gameObject.SetActive(false);
                                    _auctionUI.gameObject.SetActive(false);
                                })
                                .WithEase(Ease.InOutBack)
                                .BindToLocalScale(_rect)
                                .AddTo(gameObject);
        }
        public void MoveIndicator(Vector3 destination)
        {
            if (_indicator == null)
            {
                Debug.LogError("[BargainItemGridView] Indicator가 없습니다");
                return;
            }
            if (_indicatorMotionHandle.IsActive()) _indicatorMotionHandle.Cancel();
            _indicatorMotionHandle = LMotion.Create(_indicator.localPosition, destination, ANIM_DURATION)
                    .WithEase(Ease.OutQuint)
                    .BindToLocalPosition(_indicator)
                    .AddTo(this);
        }
    }
}