using System.Collections.Generic;
using ElementalBlacksmithStory.Core;
using R3;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 도감 하단의 직계 부모-본인-직계 자식 로컬 트리 컨테이너 뷰
    /// </summary>
    public class WeaponCodexTreeView : MonoBehaviour
    {
        [Header("프리팹 및 컨테이너")]
        [SerializeField] private WeaponCodexNodeView nodePrefab;
        [SerializeField] private RectTransform nodeContainer;
        [SerializeField] private WeaponCodexLineView lineView;

        [Header("노드 크기 및 간격")]
        [SerializeField] private Vector2 fallbackNodeSize = new Vector2(110f, 110f);
        [SerializeField] private float rootVerticalSpacing = 170f;
        [SerializeField] private float rootChildHorizontalSpacing = 135f;
        [SerializeField] private float columnHorizontalSpacing = 190f;
        [SerializeField] private float rowVerticalSpacing = 125f;

        private readonly List<WeaponCodexNodeView> _nodePool = new(12);
        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<uint> _onNodeClicked = new();

        public Observable<uint> OnNodeClicked => _onNodeClicked;

        public void Render(
            CodexTreeLayoutType layoutType,
            in CodexNodeRenderInfo selfInfo,
            IReadOnlyList<CodexNodeRenderInfo> parents,
            IReadOnlyList<CodexNodeRenderInfo> children,
            WeaponSpriteLoader spriteLoader)
        {
            int activeIndex = 0;
            if (lineView != null)
            {
                lineView.ClearLines();
            }

            Vector2 nodeSize = GetNodeSize();
            float halfW = nodeSize.x * 0.5f;
            float halfH = nodeSize.y * 0.5f;

            int pCount = parents != null ? parents.Count : 0;
            int cCount = children != null ? children.Count : 0;

            switch (layoutType)
            {
                case CodexTreeLayoutType.Root:
                {
                    Vector2 selfPos = new Vector2(0f, rootVerticalSpacing * 0.5f);
                    PlaceNode(ref activeIndex, selfInfo, selfPos, spriteLoader);

                    for (int i = 0; i < cCount; i++)
                    {
                        float x = (i - (cCount - 1) * 0.5f) * rootChildHorizontalSpacing;
                        Vector2 cPos = new Vector2(x, -rootVerticalSpacing * 0.5f);
                        PlaceNode(ref activeIndex, children[i], cPos, spriteLoader);

                        if (lineView != null)
                        {
                            lineView.AddLine(
                                new Vector2(selfPos.x, selfPos.y - halfH),
                                new Vector2(cPos.x, cPos.y + halfH),
                                Vector2.down);
                        }
                    }
                    break;
                }

                case CodexTreeLayoutType.Branch:
                {
                    Vector2 selfPos = Vector2.zero;
                    PlaceNode(ref activeIndex, selfInfo, selfPos, spriteLoader);

                    for (int i = 0; i < pCount; i++)
                    {
                        float y = ((pCount - 1) * 0.5f - i) * rowVerticalSpacing;
                        Vector2 pPos = new Vector2(-columnHorizontalSpacing, y);
                        PlaceNode(ref activeIndex, parents[i], pPos, spriteLoader);

                        if (lineView != null)
                        {
                            lineView.AddLine(
                                new Vector2(pPos.x + halfW, pPos.y),
                                new Vector2(selfPos.x - halfW, selfPos.y),
                                Vector2.right);
                        }
                    }

                    for (int i = 0; i < cCount; i++)
                    {
                        float y = ((cCount - 1) * 0.5f - i) * rowVerticalSpacing;
                        Vector2 cPos = new Vector2(columnHorizontalSpacing, y);
                        PlaceNode(ref activeIndex, children[i], cPos, spriteLoader);

                        if (lineView != null)
                        {
                            lineView.AddLine(
                                new Vector2(selfPos.x + halfW, selfPos.y),
                                new Vector2(cPos.x - halfW, cPos.y),
                                Vector2.right);
                        }
                    }
                    break;
                }

                case CodexTreeLayoutType.Leaf:
                {
                    Vector2 selfPos = new Vector2(columnHorizontalSpacing * 0.5f, 0f);
                    PlaceNode(ref activeIndex, selfInfo, selfPos, spriteLoader);

                    for (int i = 0; i < pCount; i++)
                    {
                        float y = ((pCount - 1) * 0.5f - i) * rowVerticalSpacing;
                        Vector2 pPos = new Vector2(-columnHorizontalSpacing * 0.5f, y);
                        PlaceNode(ref activeIndex, parents[i], pPos, spriteLoader);

                        if (lineView != null)
                        {
                            lineView.AddLine(
                                new Vector2(pPos.x + halfW, pPos.y),
                                new Vector2(selfPos.x - halfW, selfPos.y),
                                Vector2.right);
                        }
                    }
                    break;
                }

                default:
                {
                    PlaceNode(ref activeIndex, selfInfo, Vector2.zero, spriteLoader);
                    break;
                }
            }

            for (int i = activeIndex; i < _nodePool.Count; i++)
            {
                if (_nodePool[i] != null)
                {
                    _nodePool[i].gameObject.SetActive(false);
                }
            }

            if (lineView != null)
            {
                lineView.CommitLines();
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _nodePool.Count; i++)
            {
                if (_nodePool[i] != null)
                {
                    _nodePool[i].gameObject.SetActive(false);
                }
            }

            if (lineView != null)
            {
                lineView.ClearLines();
                lineView.CommitLines();
            }
        }

        private Vector2 GetNodeSize()
        {
            if (nodePrefab != null)
            {
                Rect rect = nodePrefab.RectTransform.rect;
                if (rect.width > 0f && rect.height > 0f)
                {
                    return rect.size;
                }
            }
            return fallbackNodeSize;
        }

        private void PlaceNode(ref int activeIndex, in CodexNodeRenderInfo info, Vector2 anchoredPos, WeaponSpriteLoader spriteLoader)
        {
            WeaponCodexNodeView node = GetOrCreateNode(activeIndex);
            if (node == null) return;

            activeIndex++;
            if (!node.gameObject.activeSelf)
            {
                node.gameObject.SetActive(true);
            }
            node.RectTransform.anchoredPosition = anchoredPos;
            node.SetData(info, spriteLoader);
        }

        private WeaponCodexNodeView GetOrCreateNode(int index)
        {
            while (_nodePool.Count <= index)
            {
                if (nodePrefab == null) return null;

                Transform parent = nodeContainer != null ? nodeContainer : transform;
                WeaponCodexNodeView created = Instantiate(nodePrefab, parent);
                created.OnClicked
                    .Subscribe(this, static (weaponId, self) => self._onNodeClicked.OnNext(weaponId))
                    .AddTo(_disposables);
                _nodePool.Add(created);
            }

            return _nodePool[index];
        }

        private void OnDestroy()
        {
            _disposables.Dispose();
            _onNodeClicked.Dispose();
        }
    }
}
