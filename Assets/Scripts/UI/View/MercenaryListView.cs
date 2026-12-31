using Alchemy.Inspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryListView : MonoBehaviour
    {
        [BoxGroup("패널"), LabelText("패널 배경"), SerializeField]
        private Image _panel;
        [BoxGroup("패널"), LabelText("패널 색상"), SerializeField]
        private Color _panelColor;
        [BoxGroup("패널"), LabelText("UI Rect"), SerializeField]
        private RectTransform _rect;

        [BoxGroup("헤더"), LabelText("보유 현황"), SerializeField]
        private TextMeshProUGUI _ownedCountText;
        [BoxGroup("헤더"), LabelText("정렬 드롭다운"), SerializeField]
        private TMP_Dropdown _sortDropdown;

        [BoxGroup("그리드"), LabelText("가상화 그리드 스크롤뷰"), SerializeField]
        private VirtualizedGridScrollView _scrollView;

        public void Show()
        {
            gameObject.SetActive(true);
        }
        public void Hide()
        {
            gameObject.SetActive(false);
        }
        public void InitializeGrid(IVirtualScrollAdapter adapter)
        {
            if (_scrollView == null)
            {
                Debug.LogError("[MercenaryListView]_scrollView가 없습니다.");
                return;
            }
            _scrollView.Initialize(adapter);
        }
        public void RefreshGrid(bool resetScroll)
        {
            if (_scrollView != null) _scrollView.Refresh(resetScroll);
        }
    }
}
