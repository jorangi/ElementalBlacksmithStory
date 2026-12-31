using System;
using Alchemy.Inspector;
using Cysharp.Text;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    [RequireComponent(typeof(Toggle))]
    public class OptionToggle : MonoBehaviour, ISettingOption
    {
        private const float ANIM_DUR = 0.12f;

        private Toggle _toggle;
        // 비활성 상태에서는 Awake가 불리지 않으므로 처음 사용할 때 찾아 캐시한다.
        private Toggle CachedToggle => _toggle != null ? _toggle : _toggle = GetComponent<Toggle>();
        private RectTransform Knob => _knobGraphic.rectTransform;
        [BoxGroup("오브젝트 필드"), LabelText("내부 핸들 그래픽"), SerializeField]
        private Graphic _knobGraphic;
        [BoxGroup("오브젝트 필드"), LabelText("옵션 명"), SerializeField]
        private TextMeshProUGUI _optionNameText;
        [BoxGroup("오브젝트 필드"), LabelText("배경"), SerializeField]
        private Image _track;

        [BoxGroup("조정 값"), LabelText("핸들 위치"), SerializeField]
        private float _knobPosition = 35f;
        [BoxGroup("조정 값"), LabelText("활성화 배경 색상"), SerializeField]
        private Color _onTrackColor;
        [BoxGroup("조정 값"), LabelText("비활성화 배경 색상"), SerializeField]
        private Color _offTrackColor;
        [BoxGroup("조정 값"), LabelText("활성화 핸들 색상"), SerializeField]
        private Color _onKnobColor;
        [BoxGroup("조정 값"), LabelText("비활성화 핸들 색상"), SerializeField]
        private Color _offKnobColor;

        private MotionHandle _motionHandle;


        public Observable<bool> OnValueChangedAsObservable()
        {
            if (CachedToggle == null)
            {
                Debug.LogError(ZString.Format("[{0} - UISWitch]_toggle is null", this.name));
                return Observable.Empty<bool>();
            }
            return CachedToggle.OnValueChangedAsObservable();
        }

        private void OnEnable()
        {
            CachedToggle.onValueChanged.AddListener(OnChanged);
            Apply(CachedToggle.isOn, true);
        }
        private void OnDisable()
        {
            CachedToggle.onValueChanged.RemoveListener(OnChanged);
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
        }

        private void Apply(bool isOn, bool v)
        {
            _track.color = isOn ? _onTrackColor : _offTrackColor;
            _knobGraphic.color = isOn ? _onKnobColor : _offKnobColor;

            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            float x = isOn ? _knobPosition : -_knobPosition;
            if (v)
            {
                Knob.anchoredPosition = new(x, Knob.anchoredPosition.y);
                return;
            }
            _motionHandle = LMotion.Create(Knob.anchoredPosition, new(x, Knob.anchoredPosition.y), ANIM_DUR)
                                    .WithEase(Ease.OutCubic)
                                    .BindToAnchoredPosition(Knob)
                                    .AddTo(this);
        }

        private void OnChanged(bool isOn) => Apply(isOn, false);
        /// <summary>
        /// 외부에서 값을 설정(설정 불러오기) 이벤트를 발생시키지 않음
        /// </summary>
        /// <param name="isOn"></param>
        public void SetToggleValue(bool isOn)
        {
            CachedToggle.SetIsOnWithoutNotify(isOn);
            Apply(isOn, true);
        }
        public void SetOptionTitle(string title)
        {
            _optionNameText.SetText(title);
        }
    }
}
