using Alchemy.Inspector;
using Cysharp.Text;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class OptionSlider : MonoBehaviour, ISettingOption
    {
        [LabelText("옵션명"), SerializeField]
        private TextMeshProUGUI _nameText;
        [LabelText("슬라이더"), SerializeField]
        private Slider _slider;
        [LabelText("값"), SerializeField]
        private TextMeshProUGUI _valueText;
        public Observable<float> OnSliderValueChanged()
        {
            if (_slider == null)
            {
                Debug.LogError(ZString.Format("[{0} - OptionSlider] _slider is null", this.name));
                return Observable.Empty<float>();
            }
            return _slider.OnValueChangedAsObservable();
        }
        public void Awake()
        {
            OnSliderValueChanged().Subscribe(this, static (value, self) =>
            {
                self.SetValueText(Mathf.RoundToInt(value * 100));
            }).AddTo(this);
        }
        /// <summary>
        /// 외부에서 값을 설정(설정 불러오기) 이벤트를 발생시키지 않음.
        /// </summary>
        /// <param name="value"></param>
        public void SetSliderValue(float value)
        {
            _slider.SetValueWithoutNotify(value);
            SetValueText(Mathf.RoundToInt(_slider.value * 100));
        }
        public void SetOptionTitle(string title)
        {
            _nameText.SetText(title);
        }
        public void SetValueText(int value)
        {
            _valueText.SetTextFormat("{0}%", value);
        }
    }
}