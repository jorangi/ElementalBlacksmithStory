using Cysharp.Text;
using TMPro;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 무기 도감 목록(그리드) 페이지 뷰
    /// </summary>
    public class WeaponCodexGridView : MonoBehaviour
    {
        [Header("페이지 및 스크롤 참조")]
        [SerializeField] private GameObject pageRoot;
        [SerializeField] private VirtualizedScrollView scrollView;
        [SerializeField] private TMP_Text progressText;

        public bool IsVisible => (pageRoot != null ? pageRoot : gameObject).activeSelf;

        public void InitializeGrid(IVirtualScrollAdapter adapter)
        {
            if (scrollView == null)
            {
                Debug.LogError("[WeaponCodexGridView] scrollView가 null입니다.");
                return;
            }
            scrollView.Initialize(adapter);
        }

        public void Show()
        {
            GameObject target = pageRoot != null ? pageRoot : gameObject;
            if (!target.activeSelf)
            {
                target.SetActive(true);
            }
            if (scrollView != null)
                scrollView.EnsureCapacity();
        }

        public void Hide()
        {
            GameObject target = pageRoot != null ? pageRoot : gameObject;
            if (target.activeSelf)
            {
                target.SetActive(false);
            }
        }

        public void SetProgress(int unlockedCount, int totalCount)
        {
            if (progressText != null)
            {
                progressText.SetTextFormat("{0} / {1}", unlockedCount, totalCount);
            }
        }

        public void RefreshGrid(bool resetScroll = false)
        {
            if (scrollView != null)
                scrollView.Refresh(resetScroll);
        }

        public void Clear()
        {
            if (scrollView != null)
                scrollView.Clear();
        }
    }
}
