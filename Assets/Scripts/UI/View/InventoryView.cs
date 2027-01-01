using System;
using System.Threading;
using Alchemy.Inspector;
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
    public class InventoryView : MonoBehaviour
    {
        [Header("기본 인벤토리 열람용 ")]
        [SerializeField] private Color _backPanelColor;
        [SerializeField] private Image _backPanelImage;
        [SerializeField] private RectTransform _panel;
        // [SerializeField] private Button _closeButton;
        private MotionHandle _motionHandle;
        private MotionHandle _indicatorMotionHandle;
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

        [Serializable]
        private struct RuneSlot
        {
            [LabelText("룬 슬롯")]
            [SerializeField] private GameObject _root;
            [LabelText("룬 이미지")]
            [SerializeField] private Image _runeImage;

            public readonly GameObject Root => _root;
            public readonly Image RuneImage => _runeImage;
        }

        [Header("인벤토리 본체")]
        [SerializeField] private VirtualizedScrollView _scrollView;
        [SerializeField] private SO_ElementIconDatabase _elementIconDatabase;

        [Header("선택된 아이템 조회용")]
        [SerializeField] private Image _currentItemIcon;
        [SerializeField] private GameObject _currentItemSeparator;
        [SerializeField] private TextMeshProUGUI _currentItemName;
        [SerializeField] private TextMeshProUGUI _currentItemDesc;
        [LabelText("선택 속성 아이콘")]
        [SerializeField] private Image _currentElementIcon;
        [LabelText("선택 속성 프레임")]
        [SerializeField] private Image _currentElementalFrame;
        [LabelText("선택 속성 배경")]
        [SerializeField] private Image _currentElementalBack;
        [LabelText("선택 룬 슬롯")]
        [SerializeField] private RuneSlot[] _currentRunes = new RuneSlot[3];
        [LabelText("선택 액션 버튼")]
        [SerializeField] private Button _actionButton;
        [LabelText("선택 액션 버튼 텍스트")]
        [SerializeField] private TextMeshProUGUI _actionButtonText;

        public void InitializeGrid(IVirtualScrollAdapter adapter)
        {
            if (_scrollView == null)
            {
                Debug.LogError("[InventoryView] _scrollView가 없습니다.");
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

        public void NotifyGridItemAppended()
        {
            if (_scrollView != null)
                _scrollView.NotifyItemAppended();
        }

        public Sprite ResolveElementIcon(ElementType elementType)
        {
            return _elementIconDatabase != null ? _elementIconDatabase.GetIcon(elementType) : null;
        }

        public void ClearInventory()
        {
            if (_scrollView != null)
                _scrollView.Clear();
            SetCurrentItem(null, null, null);
        }

        public void Show()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            _backPanelImage.gameObject.SetActive(true);
            if (_scrollView != null)
                _scrollView.EnsureCapacity();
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
        }
        public void Hide()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();

            _motionHandle = LSequence.Create()
                                    .Append(
                                        LMotion.Create(Vector3.one, Vector3.zero, ANIM_DURATION)
                                                .WithEase(Ease.InOutBack)
                                                .BindToLocalScale(_panel))
                                    .Append(
                                        LMotion.Create(_backPanelColor, Color.clear, ANIM_DURATION)
                                                .WithEase(Ease.InOutBack)
                                                .WithOnComplete(() => _backPanelImage.gameObject.SetActive(false))
                                                .BindToColor(_backPanelImage))
                                    .Run().AddTo(gameObject);
        }
        public void SetAllowedTabs(InventoryTabMask allowedTabs)
        {
            if (_equipmentTabButton != null)
                _equipmentTabButton.gameObject.SetActive((allowedTabs & InventoryTabMask.Equipment) != 0);
            if (_materialTabButton != null)
                _materialTabButton.gameObject.SetActive((allowedTabs & InventoryTabMask.Material) != 0);
            if (_runeTabButton != null)
                _runeTabButton.gameObject.SetActive((allowedTabs & InventoryTabMask.Rune) != 0);
            if (_consumableTabButton != null)
                _consumableTabButton.gameObject.SetActive((allowedTabs & InventoryTabMask.Consumable) != 0);
        }

        public void SetActionButton(bool visible, string label = null)
        {
            if (_actionButton != null)
            {
                _actionButton.gameObject.SetActive(visible);
            }
            if (visible && _actionButtonText != null && !string.IsNullOrEmpty(label))
            {
                _actionButtonText.SetText(label);
            }
        }

        public Observable<Unit> OnClickActionButtonAsObservable()
        {
            if (_actionButton == null)
            {
                return Observable.Empty<Unit>();
            }
            return _actionButton.OnClickAsObservable();
        }

        private RectTransform GetTabRectTransform(InventoryType inventoryType)
        {
            return inventoryType switch
            {
                InventoryType.EQUIPMENT => _equipmentTabButton != null ? _equipmentTabButton.transform as RectTransform : null,
                InventoryType.MATERIAL => _materialTabButton != null ? _materialTabButton.transform as RectTransform : null,
                InventoryType.RUNE => _runeTabButton != null ? _runeTabButton.transform as RectTransform : null,
                InventoryType.CONSUMABLE => _consumableTabButton != null ? _consumableTabButton.transform as RectTransform : null,
                _ => null
            };
        }

        public void IndicatorAnimation(InventoryType inventoryType)
        {
            if (_indicatorMotionHandle.IsActive()) _indicatorMotionHandle.Cancel();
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

            if (_indicator == null) return;

            float targetX = _indicator.anchoredPosition.x;
            RectTransform targetTabRect = GetTabRectTransform(inventoryType);
            if (targetTabRect != null && _indicator.parent != null)
            {
                if (targetTabRect.parent is RectTransform tabParent)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(tabParent);
                }
                // 창이 닫혀 스케일이 0인 상태에서도 호출되므로 월드 좌표를 거치지 않고 계산
                if (RectTransformHelper.TryGetCenterInAncestor(targetTabRect, _indicator.parent, out Vector3 localCenter))
                {
                    targetX = localCenter.x;
                }
            }

            Vector2 pos = new(targetX, _indicator.anchoredPosition.y);
            _indicatorMotionHandle = LMotion.Create(_indicator.anchoredPosition, pos, ANIM_DURATION)
                                    .WithEase(Ease.OutQuint)
                                    .BindToAnchoredPosition(_indicator)
                                    .AddTo(_indicator.gameObject);
        }
        public void SetCurrentItem(
            Sprite Icon,
            string Name,
            string Desc,
            bool isEquipment = false,
            ElementType elementType = ElementType.None,
            Sprite[] runeImages = null,
            int runeSlotCount = 0)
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

                ApplyCurrentEquipmentExtras(isEquipment, elementType, runeImages, runeSlotCount);
            }
            else
            {
                _currentItemSeparator.SetActive(false);
                _currentItemIcon.gameObject.SetActive(false);
                _currentItemName.gameObject.SetActive(false);
                _currentItemDesc.gameObject.SetActive(false);

                ApplyCurrentEquipmentExtras(false, ElementType.None, null, 0);
            }
        }

        private void ApplyCurrentEquipmentExtras(
            bool isEquipment,
            ElementType elementType,
            Sprite[] runeImages,
            int runeSlotCount)
        {
            Sprite elementIcon = isEquipment ? ResolveElementIcon(elementType) : null;
            bool showElement = isEquipment && elementIcon != null;
            if (showElement)
            {
                ElementTypeHelper.GetBadgeColors(elementType, out Color frameColor, out Color backColor);
                if (_currentElementalFrame != null)
                {
                    _currentElementalFrame.color = frameColor;
                    _currentElementalFrame.gameObject.SetActive(true);
                }
                if (_currentElementalBack != null)
                {
                    _currentElementalBack.color = backColor;
                    _currentElementalBack.gameObject.SetActive(true);
                }
                if (_currentElementIcon != null)
                {
                    _currentElementIcon.sprite = elementIcon;
                    _currentElementIcon.gameObject.SetActive(true);
                }
            }
            else
            {
                if (_currentElementIcon != null) _currentElementIcon.gameObject.SetActive(false);
                if (_currentElementalFrame != null) _currentElementalFrame.gameObject.SetActive(false);
                if (_currentElementalBack != null) _currentElementalBack.gameObject.SetActive(false);
            }

            if (_currentRunes != null)
            {
                int visibleSlotCount = isEquipment
                    ? Mathf.Clamp(runeSlotCount, 0, _currentRunes.Length)
                    : 0;

                for (int i = 0; i < _currentRunes.Length; i++)
                {
                    GameObject slotRoot = _currentRunes[i].Root;
                    if (i >= visibleSlotCount)
                    {
                        if (slotRoot != null) slotRoot.SetActive(false);
                        continue;
                    }

                    if (slotRoot != null) slotRoot.SetActive(true);
                    Image runeImage = _currentRunes[i].RuneImage;
                    if (runeImage != null)
                    {
                        Sprite runeSprite = runeImages != null && i < runeImages.Length ? runeImages[i] : null;
                        bool hasRune = runeSprite != null;
                        runeImage.sprite = runeSprite;
                        runeImage.gameObject.SetActive(hasRune);
                    }
                }
            }
        }
        // public Observable<Unit> OnClickCloseButtonAsObservable()
        // {
        //     if (_closeButton == null)
        //     {
        //         Debug.LogError("[InventoryView]_closeButton이 없습니다.");
        //         return Observable.Empty<Unit>();
        //     }
        //     return _closeButton.OnClickAsObservable();
        // }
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
            _cts?.Cancel();
            _cts?.Dispose();
        }
    }
}
