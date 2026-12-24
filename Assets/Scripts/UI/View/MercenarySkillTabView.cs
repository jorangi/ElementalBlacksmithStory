using System.Collections.Generic;
using Alchemy.Inspector;
using ElementalBlacksmithStory.Data;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenarySkillTabView : MonoBehaviour, IVirtualScrollAdapter
    {
        [BoxGroup("스크롤뷰"), LabelText("가상화 스크롤뷰"), SerializeField]
        private VirtualizedScrollView _scrollView;

        [BoxGroup("확장 출처"), LabelText("출처 항목 프리팹"), SerializeField]
        private MercenarySkillSourceItemView _sourceItemPrefab;

        [BoxGroup("상태 표시"), LabelText("빈 목록 안내"), SerializeField]
        private GameObject _emptyStateObject;

        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<int> _onNodeClick = new();
        private readonly List<SkillData> _items = new(16);
        private readonly List<MercenarySkillNodeView> _slotViews = new(16);
        private readonly List<MercenarySkillSourceItemView> _sourcePool = new(8);

        private MercenarySkillNodeView _currentExpandedSlot;
        private int _expandedDataIndex = -1;
        private float _expandedExtraHeight;
        private float _sourceItemDefaultHeight;
        private bool _isInitialized;

        public Observable<int> OnNodeClickAsObservable => _onNodeClick;
        public int ItemCount => _items.Count;

        public void SetSkills(IReadOnlyList<SkillData> skills)
        {
            EnsureInitialized();

            _items.Clear();
            if (skills != null)
            {
                for (int i = 0; i < skills.Count; i++)
                {
                    if (skills[i] != null)
                    {
                        _items.Add(skills[i]);
                    }
                }
            }

            _expandedDataIndex = -1;
            _expandedExtraHeight = 0f;
            HideAllSources();

            if (_emptyStateObject != null)
            {
                _emptyStateObject.SetActive(_items.Count == 0);
            }

            if (_scrollView != null)
            {
                _scrollView.SetExpandedItem(-1, 0f, false);
                _scrollView.Refresh(true);
            }
        }

        public void SetExpandedIndex(int dataIndex)
        {
            if (dataIndex < 0 || dataIndex >= _items.Count)
            {
                _expandedDataIndex = -1;
                _expandedExtraHeight = 0f;
                HideAllSources();

                if (_scrollView != null)
                {
                    _scrollView.SetExpandedItem(-1, 0f, true);
                }
                return;
            }

            _expandedDataIndex = dataIndex;
            _expandedExtraHeight = CalculateExpandedExtraHeight(dataIndex);

            if (_scrollView != null)
            {
                _scrollView.SetExpandedItem(_expandedDataIndex, _expandedExtraHeight, true);
            }
        }

        public void Clear()
        {
            _items.Clear();
            _expandedDataIndex = -1;
            _expandedExtraHeight = 0f;
            HideAllSources();

            if (_emptyStateObject != null)
            {
                _emptyStateObject.SetActive(true);
            }

            if (_scrollView != null)
            {
                _scrollView.Clear();
            }
        }

        public void OnSlotCreated(int slotIndex, GameObject slotObject)
        {
            MercenarySkillNodeView nodeView = slotObject != null ? slotObject.GetComponent<MercenarySkillNodeView>() : null;
            if (nodeView != null)
            {
                nodeView.OnClickAsObservable()
                    .Subscribe((self: this, nodeView), static (_, state) =>
                    {
                        if (state.nodeView.DataIndex >= 0)
                        {
                            state.self._onNodeClick.OnNext(state.nodeView.DataIndex);
                        }
                    })
                    .AddTo(_disposables);
            }

            if (slotIndex < _slotViews.Count)
            {
                _slotViews[slotIndex] = nodeView;
            }
            else
            {
                while (_slotViews.Count < slotIndex)
                {
                    _slotViews.Add(null);
                }
                _slotViews.Add(nodeView);
            }
        }

        public void OnSlotBind(int slotIndex, int dataIndex)
        {
            if ((uint)slotIndex >= (uint)_slotViews.Count || (uint)dataIndex >= (uint)_items.Count) return;

            MercenarySkillNodeView nodeView = _slotViews[slotIndex];
            if (nodeView == null) return;

            if (_currentExpandedSlot == nodeView && dataIndex != _expandedDataIndex)
            {
                HideAllSources();
            }

            SkillData skill = _items[dataIndex];
            bool isExpanded = dataIndex == _expandedDataIndex;

            nodeView.SetDataIndex(dataIndex);
            nodeView.SetName(skill.Name);
            nodeView.SetLevel(skill.Level, skill.MaxLevel);
            nodeView.SetDescription(skill.Description);
            nodeView.SetExpanded(isExpanded);

            float baseHeight = _scrollView != null ? _scrollView.BaseItemHeight : 0f;
            if (isExpanded)
            {
                BindSources(nodeView, skill.Sources);
                nodeView.RebuildLayout();
                if (baseHeight > 0f)
                {
                    nodeView.SetHeight(baseHeight + _expandedExtraHeight);
                }
            }
            else
            {
                nodeView.RebuildLayout();
                if (baseHeight > 0f)
                {
                    nodeView.SetHeight(baseHeight);
                }
            }
        }

        private void EnsureInitialized()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            if (_sourceItemPrefab != null)
            {
                LayoutElement layoutElement = _sourceItemPrefab.GetComponent<LayoutElement>();
                if (layoutElement != null && layoutElement.preferredHeight > 0f)
                {
                    _sourceItemDefaultHeight = layoutElement.preferredHeight;
                }
                else if (_sourceItemPrefab.transform is RectTransform sourceRect)
                {
                    _sourceItemDefaultHeight = sourceRect.rect.height;
                }
            }

            if (_scrollView != null)
            {
                _scrollView.Initialize(this);
            }
        }

        private float CalculateExpandedExtraHeight(int dataIndex)
        {
            SkillData skill = _items[dataIndex];
            IReadOnlyList<SkillSourceData> sources = skill.Sources;
            if (sources == null || sources.Count == 0)
            {
                HideAllSources();
                return 0f;
            }

            MercenarySkillNodeView visibleSlot = FindVisibleSlot(dataIndex);
            if (visibleSlot != null && visibleSlot.SourceContainer != null)
            {
                visibleSlot.SetExpanded(true);
                BindSources(visibleSlot, sources);
                visibleSlot.RebuildLayout();

                float baseHeight = _scrollView != null ? _scrollView.BaseItemHeight : 0f;
                if (visibleSlot.Rect != null && baseHeight > 0f)
                {
                    float expandedTotalHeight = LayoutUtility.GetPreferredHeight(visibleSlot.Rect);
                    if (expandedTotalHeight <= 0f)
                    {
                        expandedTotalHeight = visibleSlot.Rect.rect.height;
                    }

                    if (expandedTotalHeight > baseHeight)
                    {
                        return expandedTotalHeight - baseHeight;
                    }
                }

                float preferredHeight = LayoutUtility.GetPreferredHeight(visibleSlot.SourceContainer);
                if (preferredHeight > 0f)
                {
                    return preferredHeight;
                }

                float rectHeight = visibleSlot.SourceContainer.rect.height;
                if (rectHeight > 0f)
                {
                    return rectHeight;
                }
            }

            return _sourceItemDefaultHeight > 0f ? sources.Count * _sourceItemDefaultHeight : 0f;
        }

        private MercenarySkillNodeView FindVisibleSlot(int dataIndex)
        {
            for (int i = 0; i < _slotViews.Count; i++)
            {
                MercenarySkillNodeView slot = _slotViews[i];
                if (slot != null && slot.gameObject.activeSelf && slot.DataIndex == dataIndex)
                {
                    return slot;
                }
            }
            return null;
        }

        private void BindSources(MercenarySkillNodeView nodeView, IReadOnlyList<SkillSourceData> sources)
        {
            HideAllSources();

            if (nodeView == null || nodeView.SourceContainer == null || _sourceItemPrefab == null || sources == null || sources.Count == 0)
            {
                return;
            }

            _currentExpandedSlot = nodeView;
            RectTransform container = nodeView.SourceContainer;

            for (int i = 0; i < sources.Count; i++)
            {
                MercenarySkillSourceItemView sourceView = GetOrCreateSourceItem(i);
                if (sourceView.transform.parent != container)
                {
                    sourceView.transform.SetParent(container, false);
                }
                sourceView.transform.SetAsLastSibling();
                sourceView.SetData(sources[i].SourceName, sources[i].BonusLevel);
                if (!sourceView.gameObject.activeSelf)
                {
                    sourceView.gameObject.SetActive(true);
                }
            }
        }

        private MercenarySkillSourceItemView GetOrCreateSourceItem(int index)
        {
            while (_sourcePool.Count <= index)
            {
                MercenarySkillSourceItemView instance = Instantiate(_sourceItemPrefab, transform);
                instance.gameObject.SetActive(false);
                _sourcePool.Add(instance);
            }
            return _sourcePool[index];
        }

        private void HideAllSources()
        {
            _currentExpandedSlot = null;
            for (int i = 0; i < _sourcePool.Count; i++)
            {
                MercenarySkillSourceItemView sourceView = _sourcePool[i];
                if (sourceView == null) continue;
                if (sourceView.gameObject.activeSelf)
                {
                    sourceView.gameObject.SetActive(false);
                }
                if (sourceView.transform.parent != transform)
                {
                    sourceView.transform.SetParent(transform, false);
                }
            }
        }

        private void OnDestroy()
        {
            _disposables.Dispose();
            _onNodeClick.Dispose();
        }
    }
}
