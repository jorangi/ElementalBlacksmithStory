using System;
using Cysharp.Text;
using ElementalBlacksmithStory.Core;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class RuneSellWarningView : MonoBehaviour
    {
        private const float ANIM_DURATION = 0.2f;

        [SerializeField] private Image _backPanelImage;
        [SerializeField] private Color _backPanelColor = new Color(0f, 0f, 0f, 0.85f);
        [SerializeField] private RectTransform _popupBox;
        [SerializeField] private TextMeshProUGUI _messageText;
        [TextArea]
        [SerializeField] private string _warningMessageFormat = "{0}에 룬이 장착되어 있습니다.\n판매하시겠습니까?";
        [SerializeField] private Button _cancelButton;
        [SerializeField] private Button _sellButton;

        private MotionHandle _motionHandle;
        private Action _onHideComplete;

        private void Awake()
        {
            _onHideComplete = () =>
            {
                if (_popupBox != null)
                {
                    _popupBox.gameObject.SetActive(false);
                }
                if (_backPanelImage != null)
                {
                    _backPanelImage.gameObject.SetActive(false);
                }
            };
            EnsureButtonSound(_cancelButton, true);
            EnsureButtonSound(_sellButton, true);
        }

        private void EnsureButtonSound(Button btn, bool autoBind)
        {
            if (btn != null && !btn.TryGetComponent<UIButtonSound>(out var sound))
            {
                sound = btn.gameObject.AddComponent<UIButtonSound>();
                sound.SetAutoBindOnClick(autoBind);
            }
        }

        public Observable<Unit> OnSellButtonAsObservable()
        {
            if (_sellButton == null)
            {
                Debug.LogWarning("[RuneSellWarningView] _sellButton이 존재하지 않습니다.");
                return Observable.Empty<Unit>();
            }
            return _sellButton.OnClickAsObservable();
        }

        public Observable<Unit> OnCancelButtonAsObservable()
        {
            if (_cancelButton == null)
            {
                Debug.LogWarning("[RuneSellWarningView] _cancelButton이 존재하지 않습니다.");
                return Observable.Empty<Unit>();
            }
            return _cancelButton.OnClickAsObservable();
        }

        public void SetWarningMessage(string weaponName)
        {
            _messageText.SetTextFormat(_warningMessageFormat, weaponName ?? string.Empty);
        }

        public void Show()
        {
            if (_motionHandle.IsActive())
            {
                _motionHandle.Cancel();
            }

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            _backPanelImage.color = Color.clear;
            _backPanelImage.gameObject.SetActive(true);
            _popupBox.localScale = Vector3.zero;
            _popupBox.gameObject.SetActive(true);

            _motionHandle = LSequence.Create()
                .Append(LMotion.Create(Color.clear, _backPanelColor, ANIM_DURATION)
                    .WithEase(Ease.InOutBack)
                    .BindToColor(_backPanelImage))
                .Append(LMotion.Create(Vector3.zero, Vector3.one, ANIM_DURATION)
                    .WithEase(Ease.InOutBack)
                    .BindToLocalScale(_popupBox))
                .Run()
                .AddTo(gameObject);
        }

        public void Hide()
        {
            if (_motionHandle.IsActive())
            {
                _motionHandle.Cancel();
            }

            if (!_backPanelImage.gameObject.activeSelf && !_popupBox.gameObject.activeSelf) return;

            _motionHandle = LSequence.Create()
                .Append(LMotion.Create(Vector3.one, Vector3.zero, ANIM_DURATION)
                    .WithEase(Ease.InOutBack)
                    .BindToLocalScale(_popupBox))
                .Append(LMotion.Create(_backPanelColor, Color.clear, ANIM_DURATION)
                    .WithEase(Ease.InOutBack)
                    .WithOnComplete(_onHideComplete)
                    .BindToColor(_backPanelImage))
                .Run()
                .AddTo(gameObject);
        }
    }
}
