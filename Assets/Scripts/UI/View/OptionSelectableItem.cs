using System;
using Alchemy.Inspector;
using ElementalBlacksmithStory.UI;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    [RequireComponent(typeof(Button))]
    public class OptionSelectableItem : MonoBehaviour, ISettingOption
    {
        [BoxGroup("오브젝트 필드"), LabelText("텍스트"), SerializeField]
        private TextMeshProUGUI _text;
        [BoxGroup("오브젝트 필드"), LabelText("버튼"), SerializeField]
        private Button _button;

        [BoxGroup("색상"), LabelText("선택 색상"), SerializeField]
        private Color _selectedColor = Color.yellow;
        [BoxGroup("색상"), LabelText("기본 색상"), SerializeField]
        private Color _defaultColor = Color.white;

        private void Awake() => _button = GetComponent<Button>();
        public void SetOptionTitle(string title)
        {
            _text.SetText(title);
        }
        public void SetSelected(bool isSelected)
        {
            _text.color = isSelected ? _selectedColor : _defaultColor;
        }
        public Observable<Unit> OnButtonClickAsObservable()
        {
            if (_button == null)
            {
                Debug.LogErrorFormat("[{0} - OptionSelectableItem] _button is null", this.name);
                return Observable.Empty<Unit>();
            }
            return _button.OnClickAsObservable();
        }
    }
}
