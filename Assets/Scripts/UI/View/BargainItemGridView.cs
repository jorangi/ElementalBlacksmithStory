using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;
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
        [SerializeField] private GameObject _itemCardPrefab;
        [SerializeField] private Transform _container;
        [SerializeField] private SO_ElementIconDatabase _elementIconDatabase;
        [SerializeField] private CategoryTab[] _tabs;
        [SerializeField] private Button _cancelButton;
        [SerializeField] private Button _registerButton;
        [SerializeField] private Color _defaultTabColor;
        [SerializeField] private Color _selectedTabColor;
        [SerializeField] private RectTransform _indicator;
        [SerializeField] RectTransform Bubble;
        [SerializeField] TextMeshProUGUI bubbleText;
        [SerializeField] TextMeshProUGUI npcName;

        private readonly List<BargainRegisterItemView> _itemCards = new();
        private IObjectPool<BargainRegisterItemView> _itemCardPool;
        private readonly Subject<ItemCategory> _onCategory = new();
        public Observable<ItemCategory> OnCategoryAsObservable => _onCategory;
        private readonly Subject<BargainRegisterItemView> _onCardClick = new();
        public Observable<BargainRegisterItemView> OnCardClick => _onCardClick;
        private CancellationTokenSource _cts = new();
        private MotionHandle _motionHandle = new();
        private MotionHandle _indicatorMotionHandle = new();
        private const float ANIM_DURATION = 0.2f;
        private int _cachedIndex = -1;

        private void Awake()
        {
            _itemCardPool = new ObjectPool<BargainRegisterItemView>(
                createFunc: () =>
                {
                    var card = Instantiate(_itemCardPrefab, _container).GetComponent<BargainRegisterItemView>();

                    card.OnButtonAsObservable()
                        .Subscribe((this, card), static (_, state) => state.Item1._onCardClick.OnNext(state.card))
                        .AddTo(card);
                    return card;
                },
                actionOnGet: card =>
                {
                    if (card != null) card.gameObject.SetActive(true);
                },
                actionOnRelease: card =>
                {
                    if (card != null) card.gameObject.SetActive(false);
                },
                actionOnDestroy: card =>
                {
                    if (card != null) Destroy(card.gameObject);
                },
                defaultCapacity: 20,
                maxSize: 100
            );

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
            Vector3 to = new Vector3(targetX, _indicator.localPosition.y, _indicator.localPosition.z);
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
        public BargainRegisterItemView CreatItem(
            uint id,
            Sprite sprite,
            uint amount = 1,
            bool isEquipment = false,
            ElementType elementType = ElementType.None,
            Sprite[] runeImages = null,
            int runeSlotCount = 0)
        {
            var card = _itemCardPool.Get();
            Sprite elementIcon = isEquipment ? ResolveElementIcon(elementType) : null;
            card.SetData(id, sprite, amount, isEquipment, elementIcon, elementType, runeImages, runeSlotCount);
            _itemCards.Add(card);
            return card;
        }

        private Sprite ResolveElementIcon(ElementType elementType)
        {
            return _elementIconDatabase != null ? _elementIconDatabase.GetIcon(elementType) : null;
        }
        public void SetCardChecked(uint id, bool isChecked, uint amount = 1)
        {
            for (int i = 0; i < _itemCards.Count; i++)
            {
                if (_itemCards[i].ItemId == id)
                {
                    if (isChecked)
                    {
                        _itemCards[i].SetAmount(amount);
                        _itemCards[i].Check(true);
                    }
                    else
                    {
                        _itemCards[i].Check(false);
                    }
                    break;
                }
            }
        }
        public void UnCheckAll()
        {
            for (int i = 0; i < _itemCards.Count; i++)
            {
                _itemCards[i].Check(false);
            }
        }
        public void Clear()
        {
            for (int i = 0; i < _itemCards.Count; i++)
            {
                _itemCardPool.Release(_itemCards[i]);
            }
            _itemCards.Clear();
        }
        public void Show()
        {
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