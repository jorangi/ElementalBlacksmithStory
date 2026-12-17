using System.Collections.Generic;
using Cysharp.Text;
using ElementalBlacksmithStory.Core;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 무기 도감 목록(그리드) 페이지 뷰
    /// </summary>
    public class WeaponCodexGridView : MonoBehaviour
    {
        [Header("페이지 및 풀링 참조")]
        [SerializeField] private GameObject pageRoot;
        [SerializeField] private WeaponCodexGridSlotView slotPrefab;
        [SerializeField] private Transform slotContainer;
        [SerializeField] private TMP_Text progressText;
        [SerializeField] private ScrollRect scrollRect;

        private readonly List<WeaponCodexGridSlotView> _activeSlots = new(80);
        private IObjectPool<WeaponCodexGridSlotView> _slotPool;
        private readonly Subject<uint> _onSlotClicked = new();

        public bool IsVisible => (pageRoot != null ? pageRoot : gameObject).activeSelf;
        public Observable<uint> OnSlotClicked => _onSlotClicked;

        private void Awake()
        {
            EnsurePool();
        }

        private void EnsurePool()
        {
            if (_slotPool != null) return;

            _slotPool = new ObjectPool<WeaponCodexGridSlotView>(
                createFunc: () =>
                {
                    Transform parent = slotContainer != null ? slotContainer : transform;
                    WeaponCodexGridSlotView slot = Instantiate(slotPrefab, parent);
                    slot.OnClicked
                        .Subscribe(this, static (weaponId, self) => self._onSlotClicked.OnNext(weaponId))
                        .AddTo(slot);
                    return slot;
                },
                actionOnGet: slot =>
                {
                    if (slot != null) slot.gameObject.SetActive(true);
                },
                actionOnRelease: slot =>
                {
                    if (slot != null) slot.gameObject.SetActive(false);
                },
                actionOnDestroy: slot =>
                {
                    if (slot != null) Destroy(slot.gameObject);
                },
                defaultCapacity: 80,
                maxSize: 120
            );
        }

        public void Show()
        {
            GameObject target = pageRoot != null ? pageRoot : gameObject;
            if (!target.activeSelf)
            {
                target.SetActive(true);
            }
        }

        public void Hide()
        {
            GameObject target = pageRoot != null ? pageRoot : gameObject;
            if (target.activeSelf)
            {
                target.SetActive(false);
            }
        }

        public void Render(
            IReadOnlyList<CodexGridSlotEntry> entries,
            int unlockedCount,
            int totalCount,
            WeaponSpriteLoader spriteLoader)
        {
            EnsurePool();

            if (progressText != null)
            {
                progressText.SetText(ZString.Format("{0} / {1}", unlockedCount, totalCount));
            }

            if (slotPrefab == null || entries == null) return;

            int targetCount = entries.Count;

            // 넘버링 순서를 유지한 채 부족한 슬롯만 풀에서 추가하고 초과 슬롯만 반환
            while (_activeSlots.Count < targetCount)
            {
                WeaponCodexGridSlotView slot = _slotPool.Get();
                slot.transform.SetAsLastSibling();
                _activeSlots.Add(slot);
            }

            while (_activeSlots.Count > targetCount)
            {
                int lastIndex = _activeSlots.Count - 1;
                WeaponCodexGridSlotView removed = _activeSlots[lastIndex];
                _activeSlots.RemoveAt(lastIndex);
                if (removed != null)
                {
                    _slotPool.Release(removed);
                }
            }

            for (int i = 0; i < targetCount; i++)
            {
                WeaponCodexGridSlotView slot = _activeSlots[i];
                if (slot != null)
                {
                    slot.SetData(entries[i], spriteLoader);
                }
            }
        }

        public void ResetScrollPosition()
        {
            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        public void Clear()
        {
            if (_slotPool != null)
            {
                for (int i = _activeSlots.Count - 1; i >= 0; i--)
                {
                    if (_activeSlots[i] != null)
                    {
                        _slotPool.Release(_activeSlots[i]);
                    }
                }
            }
            _activeSlots.Clear();
        }

        private void OnDestroy()
        {
            _onSlotClicked.Dispose();
        }
    }
}
