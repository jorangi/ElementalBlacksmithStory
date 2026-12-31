using Alchemy.Inspector;
using Cysharp.Text;
using ElementalBlacksmithStory.Data;
using R3;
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
        private SpriteFocusGraphic _portraitImage;
        [BoxGroup("기본 요소"), LabelText("이름"), SerializeField]
        private TextMeshProUGUI _nameText;
        [BoxGroup("기본 요소"), LabelText("레벨"), SerializeField]
        private TextMeshProUGUI _levelText;

        [BoxGroup("알림"), LabelText("알림 뱃지"), SerializeField]
        private GameObject _notificationBadge;

        public Observable<Unit> OnClickAsObservable()
        {
            if (_button == null)
            {
                Debug.LogWarning("[MercenaryCardView]_button이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _button.OnClickAsObservable();
        }

        public void SetName(string mercenaryName)
        {
            _nameText.SetText(mercenaryName);
        }

        public void SetLevel(int level)
        {
            _levelText.SetTextFormat("Lv {0}", level);
        }

        /// <summary>
        /// 용병 그림 표시, 그림이 아직 없으면 숨김
        /// </summary>
        public void SetPortrait(Sprite sprite, in SpriteFocus focus)
        {
            _portraitImage.enabled = sprite != null;
            if (sprite != null)
            {
                _portraitImage.SetSprite(sprite, focus);
            }
        }
    }
}
