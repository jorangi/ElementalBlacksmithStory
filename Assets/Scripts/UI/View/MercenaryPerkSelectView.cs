using Alchemy.Inspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryPerkSelectView : MonoBehaviour
    {
        [BoxGroup("패널"), LabelText("패널 배경"), SerializeField]
        private Image _panel;
        [BoxGroup("패널"), LabelText("패널 색상"), SerializeField]
        private Color _panelColor;
        [BoxGroup("패널"), LabelText("UI Rect"), SerializeField]
        private RectTransform _rect;

        [BoxGroup("헤더"), LabelText("타이틀"), SerializeField]
        private TextMeshProUGUI _titleText;
        [BoxGroup("헤더"), LabelText("해금 레벨"), SerializeField]
        private TextMeshProUGUI _unlockLevelText;

        [BoxGroup("카드 캐러셀"), LabelText("카드 컨테이너"), SerializeField]
        private RectTransform _cardContainer;
        [BoxGroup("카드 캐러셀"), LabelText("특성 카드 프리팹"), SerializeField]
        private MercenaryPerkCardView _cardPrefab;

        [BoxGroup("인디케이터"), LabelText("인디케이터 컨테이너"), SerializeField]
        private RectTransform _indicatorContainer;
        [BoxGroup("인디케이터"), LabelText("인디케이터 프리팹"), SerializeField]
        private Image _indicatorPrefab;
        [BoxGroup("인디케이터"), LabelText("활성 색상"), SerializeField]
        private Color _activeIndicatorColor;
        [BoxGroup("인디케이터"), LabelText("비활성 색상"), SerializeField]
        private Color _inactiveIndicatorColor;

        [BoxGroup("하단 버튼"), LabelText("다시 뽑기 버튼"), SerializeField]
        private Button _rerollButton;
        [BoxGroup("하단 버튼"), LabelText("선택하기 버튼"), SerializeField]
        private Button _selectButton;
    }
}
