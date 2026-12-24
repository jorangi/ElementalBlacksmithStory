using Alchemy.Inspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryCardView : MonoBehaviour
    {
        [BoxGroup("기본 요소"), LabelText("카드 버튼"), SerializeField]
        private Button _button;
        [BoxGroup("기본 요소"), LabelText("초상화"), SerializeField]
        private Image _portraitImage;
        [BoxGroup("기본 요소"), LabelText("이름"), SerializeField]
        private TextMeshProUGUI _nameText;
        [BoxGroup("기본 요소"), LabelText("레벨"), SerializeField]
        private TextMeshProUGUI _levelText;

        [BoxGroup("알림"), LabelText("알림 뱃지"), SerializeField]
        private GameObject _notificationBadge;
    }
}
