using System;
using System.Collections.Generic;
using Alchemy.Inspector;
using ElementalBlacksmithStory.Data;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryPerkTabView : MonoBehaviour
    {
        private const int DEFAULT_NODE_CAPACITY = 5;

        [BoxGroup("노드 목록"), LabelText("노드 컨테이너"), SerializeField]
        private RectTransform _nodeContainer;
        [BoxGroup("노드 목록"), LabelText("특성 노드 프리팹"), SerializeField]
        private MercenaryPerkNodeView _nodePrefab;

        [BoxGroup("초기화"), LabelText("특성 초기화 버튼"), SerializeField]
        private Button _resetButton;

        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<int> _onNodeClick = new();
        private readonly Subject<Unit> _onResetClick = new();

        private MercenaryPerkNodeView[] _nodes = new MercenaryPerkNodeView[DEFAULT_NODE_CAPACITY];
        private int _activeNodeCount;
        private int _expandedSlotIndex = -1;

        public Observable<int> OnNodeClickAsObservable => _onNodeClick;
        public Observable<Unit> OnResetClickAsObservable => _onResetClick;

        private void Awake()
        {
            if (_resetButton != null)
            {
                _resetButton.OnClickAsObservable()
                    .Subscribe(this, static (_, self) => self._onResetClick.OnNext(Unit.Default))
                    .AddTo(_disposables);
            }
        }

        /// <summary>
        /// 특성 슬롯 목록 바인딩
        /// </summary>
        public void SetPerks(IReadOnlyList<PerkSlotData> slots, bool canReset)
        {
            _expandedSlotIndex = -1;
            int count = slots != null ? slots.Count : 0;
            EnsureNodeCapacity(count);

            for (int i = 0; i < count; i++)
            {
                MercenaryPerkNodeView node = GetOrCreateNode(i);
                if (node == null) continue;

                if (!node.gameObject.activeSelf)
                {
                    node.gameObject.SetActive(true);
                }

                node.SetSlotIndex(i);
                BindNode(node, slots[i], false);
            }

            for (int i = count; i < _nodes.Length; i++)
            {
                MercenaryPerkNodeView node = _nodes[i];
                if (node != null && node.gameObject.activeSelf)
                {
                    node.gameObject.SetActive(false);
                }
            }

            _activeNodeCount = count;
            KeepResetButtonAtBottom();
            SetResetInteractable(canReset);
            RebuildContainerLayout();
        }

        /// <summary>
        /// 확장할 특성 노드 인덱스 설정
        /// </summary>
        public void SetExpandedIndex(int slotIndex)
        {
            int previousIndex = _expandedSlotIndex;
            _expandedSlotIndex = slotIndex >= 0 && slotIndex < _activeNodeCount ? slotIndex : -1;

            if (previousIndex >= 0 && previousIndex < _activeNodeCount && previousIndex != _expandedSlotIndex)
            {
                MercenaryPerkNodeView previousNode = _nodes[previousIndex];
                if (previousNode != null && previousNode.gameObject.activeSelf)
                {
                    previousNode.SetExpanded(false);
                }
            }

            if (_expandedSlotIndex >= 0 && _expandedSlotIndex < _activeNodeCount)
            {
                MercenaryPerkNodeView targetNode = _nodes[_expandedSlotIndex];
                if (targetNode != null && targetNode.gameObject.activeSelf)
                {
                    targetNode.SetExpanded(true);
                }
            }

            RebuildContainerLayout();
        }

        /// <summary>
        /// 특성 초기화 버튼 활성 여부 설정
        /// </summary>
        public void SetResetInteractable(bool interactable)
        {
            if (_resetButton != null)
            {
                _resetButton.interactable = interactable;
            }
        }

        /// <summary>
        /// 특성 목록 초기화
        /// </summary>
        public void Clear()
        {
            _expandedSlotIndex = -1;
            _activeNodeCount = 0;

            for (int i = 0; i < _nodes.Length; i++)
            {
                MercenaryPerkNodeView node = _nodes[i];
                if (node != null && node.gameObject.activeSelf)
                {
                    node.gameObject.SetActive(false);
                }
            }

            SetResetInteractable(false);
            RebuildContainerLayout();
        }

        private void EnsureNodeCapacity(int requiredCount)
        {
            if (requiredCount <= _nodes.Length) return;
            Array.Resize(ref _nodes, requiredCount);
        }

        private MercenaryPerkNodeView GetOrCreateNode(int index)
        {
            MercenaryPerkNodeView node = _nodes[index];
            if (node != null) return node;

            if (_nodePrefab == null || _nodeContainer == null) return null;

            node = Instantiate(_nodePrefab, _nodeContainer);
            node.OnClickAsObservable()
                .Subscribe((self: this, node), static (_, state) =>
                {
                    if (state.node.SlotIndex >= 0)
                    {
                        state.self._onNodeClick.OnNext(state.node.SlotIndex);
                    }
                })
                .AddTo(_disposables);

            _nodes[index] = node;
            return node;
        }

        private void BindNode(MercenaryPerkNodeView node, in PerkSlotData slot, bool isExpanded)
        {
            switch (slot.State)
            {
                case PerkSlotState.Locked:
                    node.SetLocked(slot.UnlockLevel);
                    break;
                case PerkSlotState.Selectable:
                    node.SetSelectable();
                    break;
                case PerkSlotState.Selected:
                    node.SetSelected(slot.Name, slot.Description, isExpanded);
                    break;
            }
        }

        private void KeepResetButtonAtBottom()
        {
            if (_resetButton == null || _nodeContainer == null) return;

            Transform target = _resetButton.transform;
            while (target.parent != null && target.parent != _nodeContainer)
            {
                target = target.parent;
            }

            if (target.parent == _nodeContainer)
            {
                target.SetAsLastSibling();
            }
        }

        private void RebuildContainerLayout()
        {
            if (_nodeContainer != null && gameObject.activeInHierarchy)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_nodeContainer);
            }
        }

        private void OnDestroy()
        {
            _disposables.Dispose();
            _onNodeClick.Dispose();
            _onResetClick.Dispose();
        }
    }
}
