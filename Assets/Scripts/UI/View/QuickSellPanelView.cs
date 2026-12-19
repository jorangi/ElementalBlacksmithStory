using System;
using Alchemy.Inspector;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace ElementalBlacksmithStory.UI
{
    public class QuickSellPanelView : MonoBehaviour
    {
        [Serializable]
        private struct RuneSlot
        {
            [LabelText("룬 슬롯")]
            [SerializeField] private GameObject _root;
            [LabelText("룬 이미지")]
            [SerializeField] private Image _runeImage;

            public readonly GameObject Root => _root;
            public readonly Image RuneImage => _runeImage;
        }

        [LabelText("패널(배경)")]
        [SerializeField] private Image _panel;
        [LabelText("패널 색상")]
        [SerializeField] private Color _panelColor;
        [LabelText("패널(박스)")]
        [SerializeField] private RectTransform _rect;
        [LabelText("박스 숨겨짐 위치")]
        [SerializeField] private Vector2 _hidePosition;
        [LabelText("박스 보이는 위치")]
        [SerializeField] private Vector2 _showPosition;
        private const float ANIM_DUR = 0.2f;

        [BoxGroup("상단 정보")]
        [LabelText("무기 이름")]
        [SerializeField] private TextMeshProUGUI _weaponName;

        [BoxGroup("중단 정보")]
        [LabelText("판매 가격")]
        [SerializeField] private TextMeshProUGUI _sellPrice;
        [BoxGroup("중단 정보")]
        [LabelText("누적 소모 비용")]
        [SerializeField] private TextMeshProUGUI _accumulatedCost;
        [BoxGroup("중단 정보")]
        [LabelText("손익")]
        [SerializeField] private TextMeshProUGUI _profit;

        [BoxGroup("하단 정보")]
        [LabelText("무기 이미지")]
        [SerializeField] private Image _weaponImage;
        [BoxGroup("하단 정보")]
        [LabelText("룬 슬롯")]
        [SerializeField] private RuneSlot[] _runes = new RuneSlot[3];
        [BoxGroup("하단 정보")]
        [LabelText("가장 이득이던 때")]
        [SerializeField] private TextMeshProUGUI _bestProfitTime;
        [BoxGroup("하단 정보")]
        [LabelText("최고 손익")]
        [SerializeField] private TextMeshProUGUI _bestProfit;
        [BoxGroup("하단 정보")]
        [LabelText("그때 팔았더라면")]
        [SerializeField] private GameObject _ifSell;
        [BoxGroup("하단 정보")]
        [LabelText("확인 버튼")]
        [SerializeField] private Button _confirmButton;

        private MotionHandle _motionHandle;
        private Action _onHideComplete;

        private void Awake()
        {
            _onHideComplete = OnHideComplete;
        }

        private void OnHideComplete()
        {
            if (_panel != null) _panel.gameObject.SetActive(false);
        }

        public void SetData(
            string weaponName,
            Sprite weaponImage,
            Sprite[] runeImages,
            ulong sellPrice,
            ulong accumulatedCost,
            long benefit,
            uint bestEnhance,
            long bestBenefit,
            int runeCount = -1
        )
        {
            _weaponName.SetText(weaponName);
            _weaponImage.sprite = weaponImage;

            int arrayLength = runeImages != null ? runeImages.Length : 0;
            int runeImageCount = runeCount >= 0 ? Mathf.Min(runeCount, arrayLength) : arrayLength;
            for (int i = 0; i < _runes.Length; i++)
            {
                if (i >= runeImageCount)
                {
                    _runes[i].Root.SetActive(false);
                    continue;
                }
                _runes[i].Root.SetActive(true);
                if (runeImages[i] != null) _runes[i].RuneImage.sprite = runeImages[i];
                else Debug.LogError(ZString.Format("[QuickSellPanelView]runeImage[{0:N0}]가 존재하지 않습니다.", i));
            }

            _sellPrice.SetText(CurrencyFormatHelper.FormatGold(sellPrice));
            _accumulatedCost.SetText(CurrencyFormatHelper.FormatGold(accumulatedCost));
            _profit.SetText(FormatSignedGold(benefit, true));

            if (bestBenefit == benefit)
            {
                _ifSell.SetActive(false);
                _bestProfitTime.SetText(benefit > 0L ? "대단해요!" : "아쉽네요..");
                _bestProfit.SetText(FormatSignedGold(benefit, false));
            }
            else
            {
                _ifSell.SetActive(true);
                _bestProfitTime.SetText(ZString.Format(bestBenefit > 0L ? "가장 이득이던 때는 +{0:N0}" : "가장 손실이 적을 때는 +{0:N0}", bestEnhance));
                _bestProfit.SetText(FormatSignedGold(bestBenefit, false));
            }
        }

        private static string FormatSignedGold(long amount, bool highlightNegative)
        {
            ulong absAmount = amount >= 0L
                ? (ulong)amount
                : (amount == long.MinValue ? (ulong)long.MaxValue + 1UL : (ulong)(-amount));

            string formatted = CurrencyFormatHelper.FormatGold(absAmount);
            if (amount > 0L)
            {
                return ZString.Format("+{0}", formatted);
            }
            if (amount < 0L)
            {
                return highlightNegative
                    ? ZString.Format("<color=red>-{0}</color>", formatted)
                    : ZString.Format("-{0}", formatted);
            }
            return formatted;
        }

        public void Show()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            _panel.gameObject.SetActive(true);
            if (_panel != null) _panel.gameObject.SetActive(true);
            _motionHandle = LSequence.Create()
                                        .Append(LMotion
                                                .Create(Color.clear, _panelColor, ANIM_DUR)
                                                .WithEase(Ease.InOutQuint)
                                                .BindToColor(_panel))
                                        .Append(LMotion
                                                .Create(_hidePosition, _showPosition, ANIM_DUR)
                                                .WithEase(Ease.InOutQuint)
                                                .BindToAnchoredPosition(_rect))
                                        .Run()
                                        .AddTo(gameObject);
        }
        public void Hide()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            if (_onHideComplete == null) _onHideComplete = OnHideComplete;
            _motionHandle = LSequence.Create()
                                        .Append(LMotion
                                                .Create(_showPosition, _hidePosition, ANIM_DUR)
                                                .WithEase(Ease.InOutQuint)
                                                .BindToAnchoredPosition(_rect))
                                        .Append(LMotion
                                                .Create(_panelColor, Color.clear, ANIM_DUR)
                                                .WithEase(Ease.InOutQuint)
                                                .WithOnComplete(_onHideComplete)
                                                .BindToColor(_panel))
                                        .Run()
                                        .AddTo(gameObject);
            _panel.gameObject.SetActive(false);
        }
        public Observable<Unit> OnConfirmClickAsObservable()
        {
            if (_confirmButton == null)
            {
                Debug.LogError("[QuickSellPanelView]_confirmButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _confirmButton.OnClickAsObservable();
        }
    }
}