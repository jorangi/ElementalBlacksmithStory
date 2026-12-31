using Alchemy.Inspector;
using Cysharp.Text;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    [RequireComponent(typeof(Button))]
    public class OptionSelectable : MonoBehaviour, ISettingOption
    {
        private Button _button;
        // 비활성 상태에서는 Awake가 불리지 않으므로 처음 사용할 때 찾아 캐시한다.
        private Button CachedButton => _button != null ? _button : _button = GetComponent<Button>();

        [LabelText("옵션명"), SerializeField]
        private TextMeshProUGUI _nameText;
        [LabelText("선택된 옵션명"), SerializeField]
        private TextMeshProUGUI _selectedOptionName;

        public Observable<Unit> OnButtonClickAsObservable()
        {
            if (CachedButton == null)
            {
                Debug.LogError(ZString.Format("[{0} - SettingOption] _button is null", this.name));
                return Observable.Empty<Unit>();
            }
            return CachedButton.OnClickAsObservable();
        }
        public void SetOptionTitle(string title)
        {
            _nameText.SetText(title);
        }
        public void SetOptionName(string optionName)
        {
            _selectedOptionName.SetText(optionName);
        }
    }
}
