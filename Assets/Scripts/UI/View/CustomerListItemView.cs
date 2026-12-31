using Cysharp.Text;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class CustomerListItemView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private TextMeshProUGUI _textField;
        [SerializeField] private TextMeshProUGUI _priceText;
        [SerializeField] private TextMeshProUGUI _pricePerAmountText;
        [SerializeField] private TextMeshProUGUI _remainingTimeText;
        private int _displayedRemainingSeconds = -1;
        public CustomerData Data { get; private set; }

        public void SetData(CustomerData data)
        {
            Data = data;
            _textField.SetText(data.DisplayName);

            ulong price = data.CurrentPrice;
            if (_priceText != null)
            {
                _priceText.SetText(price == 0UL ? "???" : CurrencyFormatHelper.FormatGold(price));
            }

            if (_pricePerAmountText != null)
            {
                uint amount = data.Item != null ? (uint)data.Item.Count : 1u;
                bool showPerAmount = amount > 1u && price > 0UL;
                _pricePerAmountText.gameObject.SetActive(showPerAmount);
                if (showPerAmount)
                {
                    _pricePerAmountText.SetTextFormat("개당 {0}", CurrencyFormatHelper.FormatGold(price / amount));
                }
            }

            _displayedRemainingSeconds = -1;
            RefreshRemainingTime();
        }

        /// <summary>
        /// 남은 시간 표시 갱신. 표시 중인 초가 그대로면 문자열을 다시 만들지 않음
        /// </summary>
        public void RefreshRemainingTime()
        {
            if (Data == null || _remainingTimeText == null) return;

            int seconds = Data.RemainingSeconds;
            if (seconds == _displayedRemainingSeconds) return;
            _displayedRemainingSeconds = seconds;

            if (seconds >= 3600)
            {
                _remainingTimeText.SetTextFormat("남은 시간 {0}시간 {1}분", seconds / 3600, seconds % 3600 / 60);
            }
            else if (seconds >= 60)
            {
                _remainingTimeText.SetTextFormat("남은 시간 {0}분 {1}초", seconds / 60, seconds % 60);
            }
            else
            {
                _remainingTimeText.SetTextFormat("남은 시간 {0}초", seconds);
            }
        }
        public Observable<Unit> OnButtonAsObservable()
        {
            if (_button == null)
            {
                Debug.LogWarning("[CustomerListItemView] _button이 존재하지 않습니다.");
                return Observable.Empty<Unit>();
            }
            return _button.OnClickAsObservable();
        }
    }
}