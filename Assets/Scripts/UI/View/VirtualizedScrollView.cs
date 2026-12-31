using System;
using System.Threading;
using Alchemy.Inspector;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class VirtualizedScrollView : MonoBehaviour
    {
        private struct Slot
        {
            public GameObject GameObject;
            public RectTransform Rect;
            public int DataIndex;
        }

        [BoxGroup("인스턴스")]
        [SerializeField] private RectTransform _viewport;
        [BoxGroup("인스턴스")]
        [SerializeField] private GameObject _itemPrefab;
        [BoxGroup("인스턴스")]
        [SerializeField] private ScrollRect _scrollRect;
        [BoxGroup("인스턴스")]
        [SerializeField] private RectTransform _content;

        [BoxGroup("수치")]
        [Tooltip("0일 경우 오브젝트 내장 높이를 사용")]
        [SerializeField] private float _itemHeight;
        [BoxGroup("수치")]
        [SerializeField] private float _spacing;
        [BoxGroup("수치")]
        [SerializeField] private float _topPadding;
        [BoxGroup("수치")]
        [SerializeField] private float _bottomPadding;
        [BoxGroup("수치")]
        [Min(0)]
        [Tooltip("한 프레임에 만들 카드 수. 0일 경우 한 번에 모두 생성")]
        [SerializeField] private int _slotsPerFrame;

        private IVirtualScrollAdapter _adapter;
        private Slot[] _slots;
        private int _createdSlotCount;
        private bool _isCreatingSlots;
        private int _lastFirstIndex = -1;
        private int _trailingExtraCount;
        private int _expandedDataIndex = -1;
        private float _expandedExtraHeight;
        private float _resolvedItemHeight;
        private bool _isScrollListenerRegistered;

        public float BaseItemHeight => ItemHeight;
        protected RectTransform Content => _content;
        protected RectTransform Viewport => _viewport;
        protected GameObject ItemPrefab => _itemPrefab;
        protected float TopPadding => _topPadding;
        protected float ItemHeight => _resolvedItemHeight > 0f ? _resolvedItemHeight : _itemHeight;
        protected float Stride => ItemHeight + _spacing;
        protected virtual int ColumnCount => 1;

        public void Initialize(IVirtualScrollAdapter adapter)
        {
            if (adapter == null) return;
            _adapter = adapter;

            ResolveReferences();
            if (_scrollRect != null && !_isScrollListenerRegistered)
            {
                _scrollRect.onValueChanged.AddListener(OnScrollValueChanged);
                _isScrollListenerRegistered = true;
            }

            EnsureCapacity();
        }

        public void EnsureCapacity()
        {
            ResolveReferences();
            if (_adapter == null || _content == null || _itemPrefab == null) return;

            EnsureViewportLayout();
            if (!PrepareLayout()) return;

            int columns = Mathf.Max(1, ColumnCount);
            float viewportHeight = _viewport != null ? _viewport.rect.height : 0f;
            int visibleRows = viewportHeight > 0f ? Mathf.CeilToInt(viewportHeight / Stride) : 1;
            int requiredCount = Mathf.Max(columns, (visibleRows + 2) * columns);

            if (_slots != null && _slots.Length >= requiredCount)
            {
                // 만드는 도중에 비활성화되어 멈췄다면 이어서 생성
                CreateMissingSlots();
                return;
            }

            int oldCount = _slots != null ? _slots.Length : 0;
            var newSlots = new Slot[requiredCount];
            for (int i = 0; i < oldCount; i++)
            {
                newSlots[i] = _slots[i];
                newSlots[i].DataIndex = -1;
            }

            _slots = newSlots;
            _lastFirstIndex = -1;
            CreateMissingSlots();

            if (_adapter.ItemCount > 0)
            {
                UpdateVisibleSlots(true);
            }
        }

        public void Refresh(bool resetScroll = false)
        {
            if (_adapter == null) return;

            EnsureCapacity();
            float contentHeight = UpdateContentHeight();

            if (resetScroll)
            {
                ResetScrollPosition();
            }
            else
            {
                ClampScrollPosition(contentHeight);
            }

            UpdateVisibleSlots(true);
        }

        public void NotifyItemAppended()
        {
            if (_adapter == null) return;

            EnsureCapacity();
            UpdateContentHeight();

            int count = _adapter.ItemCount;
            if (count <= 0 || _slots == null || _slots.Length == 0) return;

            int newIndex = count - 1;
            if (_lastFirstIndex < 0)
            {
                UpdateVisibleSlots(true);
            }
            else if (newIndex >= _lastFirstIndex && newIndex < _lastFirstIndex + _slots.Length)
            {
                BindSlot(newIndex);
            }
        }

        public void SetTrailingExtraCount(int extraCount)
        {
            _trailingExtraCount = Mathf.Max(0, extraCount);
            UpdateContentHeight();
        }

        public void SetExpandedItem(int dataIndex, float extraHeight, bool refresh = true)
        {
            _expandedDataIndex = dataIndex;
            _expandedExtraHeight = dataIndex >= 0 ? Mathf.Max(0f, extraHeight) : 0f;

            if (refresh && _adapter != null)
            {
                Refresh(false);
            }
        }

        public void RefreshItem(int dataIndex)
        {
            if (_adapter == null || _slots == null || _slots.Length == 0 || dataIndex < 0) return;

            int slotIndex = dataIndex % _slots.Length;
            if (_slots[slotIndex].DataIndex == dataIndex && _slots[slotIndex].GameObject != null && _slots[slotIndex].GameObject.activeSelf)
            {
                _adapter.OnSlotBind(slotIndex, dataIndex);
            }
        }

        public void PositionExternalItem(RectTransform rect, int dataIndex)
        {
            if (rect == null) return;

            ResolveReferences();
            if (!PrepareLayout()) return;

            ConfigureSlotRect(rect);
            PositionSlot(rect, dataIndex);
        }

        public void Deactivate()
        {
            if (_isScrollListenerRegistered && _scrollRect != null)
            {
                _scrollRect.onValueChanged.RemoveListener(OnScrollValueChanged);
                _isScrollListenerRegistered = false;
            }

            _adapter = null;
            Clear();
        }

        public void Clear()
        {
            _lastFirstIndex = -1;
            _trailingExtraCount = 0;
            _expandedDataIndex = -1;
            _expandedExtraHeight = 0f;

            if (_content != null)
            {
                Vector2 size = _content.sizeDelta;
                size.y = 0f;
                _content.sizeDelta = size;
            }

            ResetScrollPosition();

            if (_slots == null) return;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].GameObject != null && _slots[i].GameObject.activeSelf)
                {
                    _slots[i].GameObject.SetActive(false);
                }
                _slots[i].DataIndex = -1;
            }
        }

        protected virtual bool PrepareLayout()
        {
            return Stride > 0f;
        }

        protected virtual void ConfigureSlotRect(RectTransform rect)
        {
            rect.anchorMin = new Vector2(rect.anchorMin.x, 1f);
            rect.anchorMax = new Vector2(rect.anchorMax.x, 1f);
            rect.pivot = new Vector2(rect.pivot.x, 1f);
            if (Mathf.Approximately(rect.anchorMin.x, 0.5f) && Mathf.Approximately(rect.anchorMax.x, 0.5f))
            {
                Vector2 pos = rect.anchoredPosition;
                pos.x = 0f;
                rect.anchoredPosition = pos;
            }
        }

        protected virtual void PositionSlot(RectTransform rect, int dataIndex)
        {
            Vector2 pos = rect.anchoredPosition;
            float offsetY = _topPadding + dataIndex * Stride;
            if (ColumnCount == 1 && _expandedDataIndex >= 0 && dataIndex > _expandedDataIndex)
            {
                offsetY += _expandedExtraHeight;
            }
            pos.y = -offsetY;
            rect.anchoredPosition = pos;
        }

        private void ResolveReferences()
        {
            if (_scrollRect == null) _scrollRect = GetComponent<ScrollRect>();
            if (_content == null && _scrollRect != null) _content = _scrollRect.content;
            if (_viewport == null && _scrollRect != null) _viewport = _scrollRect.viewport;

            if (_itemHeight > 0f)
            {
                _resolvedItemHeight = _itemHeight;
            }
            else if (_resolvedItemHeight <= 0f && _itemPrefab != null)
            {
                var prefabRect = _itemPrefab.GetComponent<RectTransform>();
                if (prefabRect != null && prefabRect.rect.height > 0f)
                {
                    _resolvedItemHeight = prefabRect.rect.height;
                }
            }
        }

        /// <summary>
        /// 뷰포트 크기를 부모 LayoutGroup이나 ScrollRect가 정하는 경우, 막 활성화된 시점에는 아직 크기가 0이므로 부모부터 레이아웃을 즉시 계산
        /// </summary>
        private void EnsureViewportLayout()
        {
            if (_viewport == null || _scrollRect == null || !_scrollRect.isActiveAndEnabled) return;
            if (_viewport.rect.height > 0f && _viewport.rect.width > 0f) return;

            if (_scrollRect.transform.parent is RectTransform parentRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_scrollRect.transform);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_adapter == null || !isActiveAndEnabled) return;
            if (_viewport != null && _viewport.rect.height > 0f && _viewport.rect.width > 0f)
            {
                EnsureCapacity();
                if (_adapter.ItemCount > 0)
                {
                    UpdateVisibleSlots(true);
                }
            }
        }

        private void CreateMissingSlots()
        {
            if (_isCreatingSlots || _createdSlotCount >= _slots.Length) return;

            if (_slotsPerFrame <= 0)
            {
                CreateSlots(_slots.Length);
                return;
            }

            CreateSlotsOverFramesAsync(destroyCancellationToken).Forget();
        }

        /// <summary>
        /// 카드 생성이 한 프레임에 몰리지 않도록 나눠서 생성. 첫 묶음은 호출한 프레임에 바로 생성
        /// </summary>
        private async UniTaskVoid CreateSlotsOverFramesAsync(CancellationToken ct = default)
        {
            _isCreatingSlots = true;
            try
            {
                while (_adapter != null && _createdSlotCount < _slots.Length)
                {
                    CreateSlots(_slotsPerFrame);
                    if (_createdSlotCount >= _slots.Length) return;
                    await UniTask.Yield(PlayerLoopTiming.Update, ct);
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                _isCreatingSlots = false;
            }
        }

        private void CreateSlots(int count)
        {
            int end = Mathf.Min(_slots.Length, _createdSlotCount + count);
            while (_createdSlotCount < end)
            {
                int slotIndex = _createdSlotCount++;
                _slots[slotIndex] = CreateSlot(slotIndex);
                BindCreatedSlot(slotIndex);
            }
        }

        /// <summary>
        /// 이미 목록이 표시된 뒤에 만들어진 카드를 현재 스크롤 위치에 맞는 데이터로 표시
        /// </summary>
        private void BindCreatedSlot(int slotIndex)
        {
            if (_lastFirstIndex < 0) return;

            int offset = slotIndex - _lastFirstIndex % _slots.Length;
            if (offset < 0) offset += _slots.Length;

            int dataIndex = _lastFirstIndex + offset;
            if (dataIndex < _adapter.ItemCount) BindSlot(dataIndex);
        }

        private Slot CreateSlot(int slotIndex)
        {
            GameObject instance = Instantiate(_itemPrefab, _content);
            instance.SetActive(false);

            var rect = (RectTransform)instance.transform;
            ConfigureSlotRect(rect);
            _adapter.OnSlotCreated(slotIndex, instance);

            return new Slot
            {
                GameObject = instance,
                Rect = rect,
                DataIndex = -1
            };
        }

        private float UpdateContentHeight()
        {
            int count = (_adapter != null ? _adapter.ItemCount : 0) + _trailingExtraCount;
            int columns = Mathf.Max(1, ColumnCount);
            int rowCount = count <= 0 ? 0 : (count + columns - 1) / columns;
            float height = rowCount <= 0
                ? 0f
                : Mathf.Max(0f, _topPadding + _bottomPadding + rowCount * ItemHeight + (rowCount - 1) * _spacing);

            if (columns == 1 && _expandedDataIndex >= 0 && _expandedDataIndex < count)
            {
                height += _expandedExtraHeight;
            }

            if (_content != null)
            {
                Vector2 size = _content.sizeDelta;
                size.y = height;
                _content.sizeDelta = size;
            }

            return height;
        }

        private void ResetScrollPosition()
        {
            if (_content != null)
            {
                Vector2 pos = _content.anchoredPosition;
                pos.y = 0f;
                _content.anchoredPosition = pos;
            }

            if (_scrollRect != null)
            {
                _scrollRect.StopMovement();
            }
        }

        private void ClampScrollPosition(float contentHeight)
        {
            if (_content == null) return;

            float viewportHeight = _viewport != null ? _viewport.rect.height : 0f;
            float maxScrollY = Mathf.Max(0f, contentHeight - viewportHeight);
            Vector2 pos = _content.anchoredPosition;
            if (pos.y > maxScrollY)
            {
                pos.y = maxScrollY;
                _content.anchoredPosition = pos;
            }
            else if (pos.y < 0f)
            {
                pos.y = 0f;
                _content.anchoredPosition = pos;
            }
        }

        private void OnScrollValueChanged(Vector2 _)
        {
            UpdateVisibleSlots(false);
        }

        private void BindSlot(int dataIndex)
        {
            int slotIndex = dataIndex % _slots.Length;
            ref Slot slot = ref _slots[slotIndex];
            // 아직 만들어지지 않은 카드는 생성되는 순간에 표시됨
            if (slot.GameObject == null) return;

            if (!slot.GameObject.activeSelf)
            {
                slot.GameObject.SetActive(true);
            }

            PositionSlot(slot.Rect, dataIndex);
            _adapter.OnSlotBind(slotIndex, dataIndex);
            slot.DataIndex = dataIndex;
        }

        private void UpdateVisibleSlots(bool force)
        {
            if (_adapter == null || _slots == null || _slots.Length == 0 || Stride <= 0f) return;

            int count = _adapter.ItemCount;
            int columns = Mathf.Max(1, ColumnCount);
            int slotCount = _slots.Length;

            float scrollY = _content != null ? Mathf.Max(0f, _content.anchoredPosition.y - _topPadding) : 0f;
            int firstRow;
            if (columns == 1 && _expandedDataIndex >= 0 && _expandedExtraHeight > 0f)
            {
                float expandedTop = _expandedDataIndex * Stride;
                float expandedBottom = expandedTop + Stride + _expandedExtraHeight;
                if (scrollY <= expandedTop)
                {
                    firstRow = Mathf.FloorToInt(scrollY / Stride);
                }
                else if (scrollY < expandedBottom)
                {
                    firstRow = _expandedDataIndex;
                }
                else
                {
                    firstRow = Mathf.FloorToInt((scrollY - _expandedExtraHeight) / Stride);
                }
            }
            else
            {
                firstRow = Mathf.FloorToInt(scrollY / Stride);
            }
            int rowCount = count <= 0 ? 0 : (count + columns - 1) / columns;
            int maxFirstRow = Mathf.Max(0, rowCount - Mathf.Max(1, slotCount / columns));
            if (firstRow > maxFirstRow) firstRow = maxFirstRow;
            int firstIndex = firstRow * columns;

            if (!force && firstIndex == _lastFirstIndex) return;
            _lastFirstIndex = firstIndex;

            for (int i = 0; i < slotCount; i++)
            {
                int dataIndex = firstIndex + i;
                int slotIndex = dataIndex % slotCount;

                if (dataIndex >= count)
                {
                    if (_slots[slotIndex].GameObject != null && _slots[slotIndex].GameObject.activeSelf)
                    {
                        _slots[slotIndex].GameObject.SetActive(false);
                    }
                    _slots[slotIndex].DataIndex = -1;
                    continue;
                }

                if (!force && _slots[slotIndex].DataIndex == dataIndex) continue;
                BindSlot(dataIndex);
            }
        }

        private void OnDestroy()
        {
            if (_isScrollListenerRegistered && _scrollRect != null)
            {
                _scrollRect.onValueChanged.RemoveListener(OnScrollValueChanged);
                _isScrollListenerRegistered = false;
            }

            _adapter = null;
            _slots = null;
        }
    }
}
