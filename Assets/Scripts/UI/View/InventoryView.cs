using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class InventoryView : MonoBehaviour
    {
        [Header("기본 인벤토리 열람용 ")]
        [SerializeField] private Color _backPanelColor;
        [SerializeField] private Image _backPanelImage;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private Button _closeButton;
        private MotionHandle _motionHandle;
        private CancellationTokenSource _cts = new();
        private const float ANIM_DURATION = 0.2f;

        [Header("인벤토리 탭")]
        [SerializeField] private Button _equipmentTabButton;
        [SerializeField] private Button _materialTabButton;
        [SerializeField] private Button _runeTabButton;
        [SerializeField] private Button _consumableTabButton;
        [SerializeField] private TextMeshProUGUI _equipmentTabText;
        [SerializeField] private TextMeshProUGUI _materialTabText;
        [SerializeField] private TextMeshProUGUI _runeTabText;
        [SerializeField] private TextMeshProUGUI _consumableTabText;
        [SerializeField] private RectTransform _indicator;
        [SerializeField] private Color TabColor;

        [Header("인벤토리 본체")]
        [SerializeField] private GameObject _normalCardPrefab;
        [SerializeField] private GameObject _equipmentCardPrefab;
        [SerializeField] private RectTransform _itemContainer;
        [SerializeField] private Vector2 _equipmentCellSize = new Vector2(620.6f, 275f);
        private FlowLayoutGroup _flowLayoutGroup;
        private Vector2 _defaultCellSize;
        private readonly Dictionary<uint, InventoryItemCardView> _itemCards = new();
        private IObjectPool<InventoryItemCardView> _normalCardPools;
        private IObjectPool<InventoryItemCardView> _equipmentCardPools;

        [Header("선택된 아이템 조회용")]
        private readonly Subject<uint> _onClickItemSubject = new();
        public Observable<uint> OnClickItem() => _onClickItemSubject;
        [SerializeField] private Image _currentItemIcon;
        [SerializeField] private GameObject _currentItemSeparator;
        [SerializeField] private TextMeshProUGUI _currentItemName;
        [SerializeField] private TextMeshProUGUI _currentItemDesc;

        public void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_normalCardPools != null && _equipmentCardPools != null) return;

            if (_itemContainer != null)
            {
                _flowLayoutGroup = _itemContainer.GetComponent<FlowLayoutGroup>();
                if (_flowLayoutGroup != null)
                {
                    _defaultCellSize = _flowLayoutGroup.CellSize;
                }
            }

            _normalCardPools = new ObjectPool<InventoryItemCardView>(
                createFunc: () =>
                {
                    var card = Instantiate(_normalCardPrefab, _itemContainer).GetComponent<InventoryItemCardView>();

                    card.OnClickButtonAsObservable()
                        .Subscribe((this, card), static (_, state) => state.Item1._onClickItemSubject.OnNext(state.card.Id)).AddTo(gameObject);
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
            _equipmentCardPools = new ObjectPool<InventoryItemCardView>(
                createFunc: () =>
                {
                    var card = Instantiate(_equipmentCardPrefab, _itemContainer).GetComponent<InventoryItemCardView>();

                    card.OnClickButtonAsObservable()
                        .Subscribe((this, card), static (_, state) => state.Item1._onClickItemSubject.OnNext(state.card.Id)).AddTo(gameObject);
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
        }
        public void AddOrUpdateNormal(uint id, string name, Sprite icon, uint count)
        {
            EnsureInitialized();
            if (count == 0)
            {
                RemoveCard(id);
                return;
            }
            if (!_itemCards.TryGetValue(id, out var card))
            {
                card = _normalCardPools.Get();
                _itemCards[id] = card;
            }
            card.SetItem(id, name, icon, false, count);
        }
        public void AddEquipmentCard(uint id, string name, Sprite icon)
        {
            EnsureInitialized();
            if (!_itemCards.TryGetValue(id, out var card))
            {
                card = _equipmentCardPools.Get();
                _itemCards[id] = card;
            }
            card.SetItem(id, name, icon, true, 1);
        }
        public void RemoveCard(uint id)
        {
            if (!_itemCards.TryGetValue(id, out var card)) return;
            _itemCards.Remove(id);
            if (card.IsEquipment) _equipmentCardPools.Release(card);
            else _normalCardPools.Release(card);
        }

        public void SetEquipmentLayout(bool isEquipment)
        {
            EnsureInitialized();
            if (_flowLayoutGroup == null) return;
            _flowLayoutGroup.CellSize = isEquipment ? _equipmentCellSize : _defaultCellSize;
        }
        public void ClearInventory()
        {
            EnsureInitialized();
            foreach (var card in _itemCards.Values)
            {
                if (card.IsEquipment)
                    _equipmentCardPools.Release(card);
                else
                    _normalCardPools.Release(card);
            }
            _itemCards.Clear();
            SetCurrentItem(null, null, null);
        }
        public async UniTask Show()
        {
            _cts?.Cancel();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            if (_motionHandle.IsPlaying())
            {
                _motionHandle.Cancel();
            }
            _backPanelImage.gameObject.SetActive(true);

            _motionHandle = LSequence.Create()
                                    .Append(
                                        LMotion.Create(Color.clear, _backPanelColor, ANIM_DURATION)
                                                .WithEase(Ease.InOutBack)
                                                .BindToColor(_backPanelImage))
                                    .Append(
                                        LMotion.Create(Vector3.zero, Vector3.one, ANIM_DURATION)
                                                .WithEase(Ease.InOutBack)
                                                .BindToLocalScale(_panel))
                                    .Run().AddTo(gameObject);

            await _motionHandle.ToUniTask(_cts.Token).SuppressCancellationThrow();
        }
        public async UniTask Hide()
        {
            _cts?.Cancel();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            if (_motionHandle.IsPlaying())
            {
                _motionHandle.Cancel();
            }

            _motionHandle = LSequence.Create()
                                    .Append(
                                        LMotion.Create(Vector3.one, Vector3.zero, ANIM_DURATION)
                                                .WithEase(Ease.InOutBack)
                                                .BindToLocalScale(_panel))
                                    .Append(
                                        LMotion.Create(_backPanelColor, Color.clear, ANIM_DURATION)
                                                .WithEase(Ease.InOutBack)
                                                .BindToColor(_backPanelImage))
                                    .Run().AddTo(gameObject);

            await _motionHandle.ToUniTask(_cts.Token).SuppressCancellationThrow();

            _backPanelImage.gameObject.SetActive(false);
        }
        public async UniTask IndicatorAnimation(InventoryType inventoryType)
        {
            _cts?.Cancel();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            if (_motionHandle.IsPlaying()) _motionHandle.Cancel();
            _equipmentTabText.fontStyle = FontStyles.Normal;
            _materialTabText.fontStyle = FontStyles.Normal;
            _runeTabText.fontStyle = FontStyles.Normal;
            _consumableTabText.fontStyle = FontStyles.Normal;
            _equipmentTabText.color = TabColor;
            _materialTabText.color = TabColor;
            _runeTabText.color = TabColor;
            _consumableTabText.color = TabColor;
            switch (inventoryType)
            {
                case InventoryType.EQUIPMENT:
                    _equipmentTabText.fontStyle = FontStyles.Bold;
                    _equipmentTabText.color = Color.white;
                    break;
                case InventoryType.MATERIAL:
                    _materialTabText.fontStyle = FontStyles.Bold;
                    _materialTabText.color = Color.white;
                    break;
                case InventoryType.RUNE:
                    _runeTabText.fontStyle = FontStyles.Bold;
                    _runeTabText.color = Color.white;
                    break;
                case InventoryType.CONSUMABLE:
                    _consumableTabText.fontStyle = FontStyles.Bold;
                    _consumableTabText.color = Color.white;
                    break;
            }
            Vector2 pos = new(-330 + 220 * (int)inventoryType, _indicator.anchoredPosition.y);
            _motionHandle = LMotion.Create(_indicator.anchoredPosition, pos, ANIM_DURATION)
                                    .WithEase(Ease.OutQuint)
                                    .BindToAnchoredPosition(_indicator)
                                    .AddTo(_indicator.gameObject);
            await _motionHandle.ToUniTask(_cts.Token).SuppressCancellationThrow();
        }
        public void SetCurrentItem(Sprite Icon, string Name, string Desc)
        {
            if (Icon != null && !string.IsNullOrEmpty(Name))
            {
                _currentItemSeparator.SetActive(true);
                _currentItemIcon.gameObject.SetActive(true);
                _currentItemName.gameObject.SetActive(true);
                _currentItemDesc.gameObject.SetActive(true);
                _currentItemIcon.sprite = Icon;
                _currentItemName.SetText(Name);
                _currentItemDesc.SetText(Desc);
            }
            else
            {
                _currentItemSeparator.SetActive(false);
                _currentItemIcon.gameObject.SetActive(false);
                _currentItemName.gameObject.SetActive(false);
                _currentItemDesc.gameObject.SetActive(false);
            }
        }
        public Observable<Unit> OnClickCloseButtonAsObservable()
        {
            if (_closeButton == null)
            {
                Debug.LogError("[InventoryView]_closeButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _closeButton.OnClickAsObservable();
        }
        public Observable<Unit> OnClickEquipmentTabButtonAsObservable()
        {
            if (_equipmentTabButton == null)
            {
                Debug.LogError("[InventoryView]_equipmentTabButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _equipmentTabButton.OnClickAsObservable();
        }
        public Observable<Unit> OnClickMaterialTabButtonAsObservable()
        {
            if (_materialTabButton == null)
            {
                Debug.LogError("[InventoryView]_materialTabButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _materialTabButton.OnClickAsObservable();
        }
        public Observable<Unit> OnClickRuneTabButtonAsObservable()
        {
            if (_runeTabButton == null)
            {
                Debug.LogError("[InventoryView]_runeTabButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _runeTabButton.OnClickAsObservable();
        }
        public Observable<Unit> OnClickConsumableTabButtonAsObservable()
        {
            if (_consumableTabButton == null)
            {
                Debug.LogError("[InventoryView]_consumableTabButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _consumableTabButton.OnClickAsObservable();
        }
        public void OnDestroy()
        {
            _onClickItemSubject.Dispose();
            _cts?.Cancel();
            _cts?.Dispose();
        }
    }
}
