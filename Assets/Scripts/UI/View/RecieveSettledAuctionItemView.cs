using System.Collections.Generic;
using Cysharp.Text;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class RecieveSettledAuctionItemView : MonoBehaviour
    {
        [SerializeField] private RectTransform _rect;
        [SerializeField] private Button _button;
        [SerializeField] private TextMeshProUGUI _text;
        private const string FORMAT = "낙찰된 물품 {0:N0}개 받을 수 있습니다";
        private const string OVER_FORMAT = "낙찰된 물품 99+개 받을 수 있습니다";

        public void SetItemCount(int count)
        {
            if (_text == null) return;
            if (count > 99) _text.SetText(OVER_FORMAT);
            else _text.SetTextFormat(FORMAT, count);
        }
        public Observable<Unit> OnButtonClickAsObservable()
        {
            if (_button == null)
            {
                Debug.LogError("[RecieveSettledAuctionItemView] 버튼이 null 입니다.");
                return Observable.Empty<Unit>();
            }
            return _button.OnClickAsObservable();
        }
        public void Show()
        {
            if (_rect != null) _rect.gameObject.SetActive(true);
            else gameObject.SetActive(true);
        }
        public void Hide()
        {
            if (_rect != null) _rect.gameObject.SetActive(false);
            else gameObject.SetActive(false);
        }
    }
}