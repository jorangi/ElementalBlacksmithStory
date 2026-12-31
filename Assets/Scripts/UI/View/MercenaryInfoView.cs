using System;
using System.Threading;
using Alchemy.Inspector;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryInfoView : MonoBehaviour
    {
        private const string BRIGHTEN_COLOR = "#FCECD4";
        private const string DARKEN_COLOR = "#7f7158";

        [BoxGroup("패널, 버튼"), LabelText("패널 색"), SerializeField]
        private Color _panelColor;
        [BoxGroup("패널, 버튼"), LabelText("패널"), SerializeField]
        private Image _panel;
        [BoxGroup("패널, 버튼"), LabelText("UI Rect"), SerializeField]
        private RectTransform _rect;
        [BoxGroup("패널, 버튼"), LabelText("왼쪽 버튼"), SerializeField]
        private Button _leftButton;
        [BoxGroup("패널, 버튼"), LabelText("오른쪽 버튼"), SerializeField]
        private Button _rightButton;

        [BoxGroup("장비 슬롯"), LabelText("무기 버튼"), SerializeField]
        private Button _weaponButton;
        [BoxGroup("장비 슬롯"), LabelText("무기 아이콘"), SerializeField]
        private Image _weaponIcon;

        [BoxGroup("장비 슬롯"), LabelText("악세사리1 버튼"), SerializeField]
        private Button _accessory1Button;
        [BoxGroup("장비 슬롯"), LabelText("악세사리1 아이콘"), SerializeField]
        private Image _accessoryIcon1;

        [BoxGroup("장비 슬롯"), LabelText("악세사리2 버튼"), SerializeField]
        private Button _accessory2Button;
        [BoxGroup("장비 슬롯"), LabelText("악세사리2 아이콘"), SerializeField]
        private Image _accessoryIcon2;

        [BoxGroup("장비 슬롯"), LabelText("악세사리3 버튼"), SerializeField]
        private Button _accessory3Button;
        [BoxGroup("장비 슬롯"), LabelText("악세사리3 아이콘"), SerializeField]
        private Image _accessory3Icon;

        [BoxGroup("장비 슬롯"), LabelText("악세사리4 버튼"), SerializeField]
        private Button _accessory4Button;
        [BoxGroup("장비 슬롯"), LabelText("악세사리4 아이콘"), SerializeField]
        private Image _accessory4Icon;

        [BoxGroup("유닛 정보"), LabelText("일러스트"), SerializeField]
        private Image _standingImage;

        [BoxGroup("유닛 정보"), LabelText("칭호"), SerializeField]
        private TextMeshProUGUI _titleText;
        [BoxGroup("유닛 정보"), LabelText("이름"), SerializeField]
        private TextMeshProUGUI _nameText;
        [BoxGroup("유닛 정보"), LabelText("레벨"), SerializeField]
        private TextMeshProUGUI _levelText;
        [BoxGroup("유닛 정보"), LabelText("작은 레벨 (시트를 올렸을 때)"), SerializeField]
        private TextMeshProUGUI _compactLevelText;

        [BoxGroup("유닛 정보"), LabelText("경험치 바"), SerializeField]
        private Image _expBar;

        [Header("애니메이션")]
        private MotionHandle _handle;
        private const float ANIM_DURATION = 0.3f;

        public void SetStandingImage(Sprite image)
        {
            _standingImage.sprite = image;
        }
        public void SetWeaponIcon(Sprite icon)
        {
            _weaponIcon.sprite = icon;
            _weaponIcon.enabled = icon != null;
        }
        public void SetAccessory1Icon(Sprite icon)
        {
            _accessoryIcon1.sprite = icon;
        }
        public void SetAccessory2Icon(Sprite icon)
        {
            _accessoryIcon2.sprite = icon;
        }
        public void SetAccessory3Icon(Sprite icon)
        {
            _accessory3Icon.sprite = icon;
        }
        public void SetAccessory4Icon(Sprite icon)
        {
            _accessory4Icon.sprite = icon;
        }
        public void SetTitle(string title)
        {
            _titleText.text = title;
        }
        public void SetNameText(string name)
        {
            _nameText.text = name;
        }
        public void SetLevelText(int level)
        {
            _levelText.SetTextFormat("<color={0}>Lv</color> <size=150%><color={1}>{2:N0}</color></color>", DARKEN_COLOR, BRIGHTEN_COLOR, level);
            if (_compactLevelText != null) _compactLevelText.SetTextFormat("Lv <size=150%>{0:N0}</size>", level);
        }
        public void SetExpBar(float exp)
        {
            _expBar.fillAmount = exp;
        }
        public Observable<Unit> OnLeftButtonClick()
        {
            if (_leftButton == null)
            {
                Debug.LogError("[MercenaryInfoView]_leftButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _leftButton.OnClickAsObservable();
        }
        public Observable<Unit> OnRightButtonClick()
        {
            if (_rightButton == null)
            {
                Debug.LogError("[MercenaryInfoView]_rightButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _rightButton.OnClickAsObservable();
        }
        public Observable<Unit> OnWeaponButtonClick()
        {
            if (_weaponButton == null)
            {
                Debug.LogError("[MercenaryInfoView]_weaponButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _weaponButton.OnClickAsObservable();
        }
        public Observable<Unit> OnAccessory1ButtonClick()
        {
            if (_accessory1Button == null)
            {
                Debug.LogError("[MercenaryInfoView]_accessory1Button 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _accessory1Button.OnClickAsObservable();
        }
        public Observable<Unit> OnAccessory2ButtonClick()
        {
            if (_accessory2Button == null)
            {
                Debug.LogError("[MercenaryInfoView]_accessory2Button 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _accessory2Button.OnClickAsObservable();
        }
        public Observable<Unit> OnAccessory3ButtonClick()
        {
            if (_accessory3Button == null)
            {
                Debug.LogError("[MercenaryInfoView]_accessory3Button이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _accessory3Button.OnClickAsObservable();
        }
        public Observable<Unit> OnAccessory4ButtonClick()
        {
            if (_accessory4Button == null)
            {
                Debug.LogError("[MercenaryInfoView]_accessory4Button이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _accessory4Button.OnClickAsObservable();
        }

        public void Show()
        {
            _panel.gameObject.SetActive(true);
            if (_handle.IsActive()) _handle.Cancel();
            _handle = LSequence.Create()
                .Append(LMotion.Create(Color.clear, _panelColor, ANIM_DURATION)
                                .WithEase(Ease.InOutBack)
                                .BindToColor(_panel))
                .Append(LMotion.Create(Vector3.zero, Vector3.one, ANIM_DURATION)
                                .WithEase(Ease.InOutBack)
                                .BindToLocalScale(_rect))
                .Run()
                .AddTo(gameObject);
        }
        public void Hide()
        {
            if (_handle.IsActive()) _handle.Cancel();
            _handle = LSequence.Create()
                .Append(LMotion.Create(Vector3.one, Vector3.zero, ANIM_DURATION)
                                .WithEase(Ease.InOutBack)
                                .BindToLocalScale(_rect))
                .Append(LMotion.Create(_panelColor, Color.clear, ANIM_DURATION)
                                .WithOnComplete(() => _panel.gameObject.SetActive(false))
                                .WithEase(Ease.InOutBack)
                                .BindToColor(_panel))
                .Run()
                .AddTo(gameObject);
            ;
        }
    }
}