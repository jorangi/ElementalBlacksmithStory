using Alchemy.Inspector;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    public class VirtualizedGridScrollView : VirtualizedScrollView
    {
        [BoxGroup("그리드")]
        [Min(1)]
        [SerializeField] private int _columnCount = 2;
        [BoxGroup("그리드")]
        [Tooltip("0일 경우 오브젝트 내장 너비를 사용")]
        [SerializeField] private float _itemWidth;
        [BoxGroup("그리드")]
        [SerializeField] private float _columnSpacing;
        [BoxGroup("그리드")]
        [SerializeField] private float _leftPadding;
        [BoxGroup("그리드")]
        [SerializeField] private float _rightPadding;
        [BoxGroup("그리드")]
        [SerializeField] private bool _centerRows = true;

        private float _resolvedItemWidth;
        private float _startX;

        protected override int ColumnCount => Mathf.Max(1, _columnCount);
        private float ItemWidth => _resolvedItemWidth > 0f ? _resolvedItemWidth : _itemWidth;

        protected override bool PrepareLayout()
        {
            if (!base.PrepareLayout()) return false;

            if (_itemWidth > 0f)
            {
                _resolvedItemWidth = _itemWidth;
            }
            else if (_resolvedItemWidth <= 0f && ItemPrefab != null)
            {
                var prefabRect = ItemPrefab.GetComponent<RectTransform>();
                if (prefabRect != null && prefabRect.rect.width > 0f)
                {
                    _resolvedItemWidth = prefabRect.rect.width;
                }
            }

            if (ItemWidth <= 0f) return false;

            float containerWidth = Content != null && Content.rect.width > 0f
                ? Content.rect.width
                : (Viewport != null ? Viewport.rect.width : 0f);

            if (_centerRows)
            {
                float innerWidth = containerWidth - _leftPadding - _rightPadding;
                float totalWidth = ColumnCount * ItemWidth + (ColumnCount - 1) * _columnSpacing;
                _startX = _leftPadding + Mathf.Max(0f, (innerWidth - totalWidth) * 0.5f);
            }
            else
            {
                _startX = _leftPadding;
            }

            return true;
        }

        protected override void ConfigureSlotRect(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(ItemWidth, ItemHeight);
        }

        protected override void PositionSlot(RectTransform rect, int dataIndex)
        {
            int columns = ColumnCount;
            int row = dataIndex / columns;
            int col = dataIndex % columns;

            rect.anchoredPosition = new Vector2(
                _startX + col * (ItemWidth + _columnSpacing),
                -(TopPadding + row * Stride));
        }
    }
}
