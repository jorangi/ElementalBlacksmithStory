using System;
using System.Collections.ObjectModel;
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
    public class SettingsView : MonoBehaviour
    {
        [BoxGroup("패널, 버튼"), LabelText("Rect"), SerializeField]
        private RectTransform _rect;
        [BoxGroup("패널, 버튼"), LabelText("닫기 버튼"), SerializeField]
        private Button _closeButton;
        [BoxGroup("패널, 버튼"), LabelText("설정 버튼"), SerializeField]
        private Button _settingButton;
        [BoxGroup("패널, 버튼"), LabelText("선택 옵션 패널"), SerializeField]
        private OptionSelectablePanel _optionSelectablePanel;

        public bool IsActivated => _rect.gameObject.activeSelf;

        [BoxGroup("옵션 그룹 이름"), LabelText("소리"), SerializeField]
        private TextMeshProUGUI _audioTitle;
        [BoxGroup("옵션 그룹 이름"), LabelText("대장간"), SerializeField]
        private TextMeshProUGUI _forgeTitle;
        [BoxGroup("옵션 그룹 이름"), LabelText("상점"), SerializeField]
        private TextMeshProUGUI _shopTitle;
        [BoxGroup("옵션 그룹 이름"), LabelText("기타"), SerializeField]
        private TextMeshProUGUI _etcTitle;

        [BoxGroup("소리"), LabelText("배경음"), SerializeField]
        private OptionSlider _bgmSlider;
        [BoxGroup("소리"), LabelText("효과음"), SerializeField]
        private OptionSlider _sfxSlider;
        [BoxGroup("소리"), LabelText("진동"), SerializeField]
        private OptionToggle _vibToggle;
        [BoxGroup("소리"), LabelText("화면 흔들림"), SerializeField]
        private OptionToggle _screenShakeToggle;

        [BoxGroup("대장간"), LabelText("강화 연출"), SerializeField]
        private OptionSelectable _enhanceFX;
        [BoxGroup("대장간"), LabelText("룬 장착 무기 빠른 판매"), SerializeField]
        private OptionSelectable _runedWeaponQuickSell;
        [BoxGroup("대장간"), LabelText("빠른 판매 결과 표시"), SerializeField]
        private OptionToggle _quickSellResult;

        [BoxGroup("상점"), LabelText("재입고 알림"), SerializeField]
        private OptionToggle _refreshNotice;
        [BoxGroup("상점"), LabelText("상위 입찰 알림"), SerializeField]
        private OptionToggle _higherBidNotice;
        [BoxGroup("상점"), LabelText("경매 종료 알림"), SerializeField]
        private OptionToggle _auctionEndNotice;
        [BoxGroup("상점"), LabelText("거래 신청자 가득 참 알림"), SerializeField]
        private OptionToggle _customerFullNotice;

        [Header("기타")]
        [SerializeField] private Button _accountLinkButton;
        [SerializeField] private Button _termsOfUseButton;

        [Header("버전 넘버링")]
        [SerializeField] private TextMeshProUGUI _versionText;

        private const float ANIM_DUR = 0.3f;
        private MotionHandle _motionHandle;
        public void SetVersion(string version)
        {
            _versionText.SetText(version);
        }
        public void SetBGMVolume(float v) => _bgmSlider.SetSliderValue(v);
        public void SetSFXVolume(float v) => _sfxSlider.SetSliderValue(v);
        public void SetVibration(bool v) => _vibToggle.SetToggleValue(v);
        public void SetScreenShake(bool v) => _screenShakeToggle.SetToggleValue(v);
        public void SetQuickSellResult(bool v) => _quickSellResult.SetToggleValue(v);

        public void SetRefreshNotice(bool v) => _refreshNotice.SetToggleValue(v);
        public void SetHigherBidNotice(bool v) => _higherBidNotice.SetToggleValue(v);
        public void SetAuctionEndNotice(bool v) => _auctionEndNotice.SetToggleValue(v);
        public void SetCustomerFullNotice(bool v) => _customerFullNotice.SetToggleValue(v);

        public Observable<Unit> OnSettingButtonClickAsObservable()
        {
            if (_settingButton == null)
            {
                Debug.LogErrorFormat("[{0} - SettingsView] _settingButton is null", this.name);
                return Observable.Empty<Unit>();
            }
            return _settingButton.OnClickAsObservable();
        }
        public void Show()
        {
            _rect.gameObject.SetActive(true);
            if (_motionHandle.IsActive()) _motionHandle.Cancel();

            _motionHandle = LMotion.Create(new Vector3(0.0001f, 0.0001f, 1f), Vector3.one, ANIM_DUR)
                                    .WithEase(Ease.InOutQuint)
                                    .BindToLocalScale(_rect)
                                    .AddTo(this);
        }
        public Observable<Unit> OnCloseButtonClickAsObservable()
        {
            if (_closeButton == null)
            {
                Debug.LogErrorFormat("[{0} - SettingsView] _closeButton is null", this.name);
                return Observable.Empty<Unit>();
            }
            return _closeButton.OnClickAsObservable();
        }
        public void Hide()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();

            _motionHandle = LMotion.Create(Vector3.one, new Vector3(0.0001f, 0.0001f, 1f), ANIM_DUR)
                                    .WithOnComplete(() => _rect.gameObject.SetActive(false))
                                    .WithEase(Ease.InOutQuint)
                                    .BindToLocalScale(_rect)
                                    .AddTo(this);
        }

        public OptionSelectable EnhanceFX => _enhanceFX;
        public OptionSelectable RunedWeaponQuickSell => _runedWeaponQuickSell;
        public OptionSelectablePanel OptionSelectablePanel => _optionSelectablePanel;

        public Observable<float> OnBGMValueChanged => _bgmSlider.OnSliderValueChanged();
        public Observable<float> OnSFXValueChanged => _sfxSlider.OnSliderValueChanged();
        public Observable<bool> OnVibrationChanged => _vibToggle.OnValueChangedAsObservable();
        public Observable<bool> OnScreenShakeChanged => _screenShakeToggle.OnValueChangedAsObservable();

        public Observable<bool> OnQuickSellResultChanged => _quickSellResult.OnValueChangedAsObservable();

        public Observable<bool> OnRefreshNoticeChanged => _refreshNotice.OnValueChangedAsObservable();
        public Observable<bool> OnHigherBidNoticeChanged => _higherBidNotice.OnValueChangedAsObservable();
        public Observable<bool> OnAuctionEndNoticeChanged => _auctionEndNotice.OnValueChangedAsObservable();
        public Observable<bool> OnCustomerFullNoticeChanged => _customerFullNotice.OnValueChangedAsObservable();

        public Observable<Unit> OnAccountLinkClick => _accountLinkButton.OnClickAsObservable();
        public Observable<Unit> OnTermsOfUseClick => _termsOfUseButton.OnClickAsObservable();
    }
}